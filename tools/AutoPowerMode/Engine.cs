namespace AutoPowerMode;

/// <summary>
/// Фоновый движок: опрашивает детектор, определяет состояние «игра/простой»
/// и «сеть/батарея» и переключает режим Lenovo на переходе между состояниями.
/// </summary>
internal sealed class Engine : IDisposable
{
    private readonly string _configPath;
    private readonly object _configGate = new();
    private readonly ManualResetEventSlim _stop = new(false);
    private AppConfig _config;
    private Thread? _thread;
    private volatile bool _autoActive;
    private volatile bool _gameActive;
    private volatile bool _wmiAvailable;
    private volatile bool _reapplyRequested;
    private volatile string _status = "Запуск…";
    private volatile string _games = "нет";
    private volatile string? _lastError;
    private volatile string _modeText = "неизвестно";
    private uint? _restoreMode;
    private bool _disposed;

    public Engine(string configPath, AppConfig config)
    {
        _configPath = configPath;
        _config = config;
    }

    public AppConfig Config
    {
        get
        {
            lock (_configGate)
                return _config;
        }
    }

    public bool GameActive => _gameActive;
    public bool AutoActive => _autoActive;
    public bool WmiAvailable => _wmiAvailable;
    public string Status => _status;
    public string Games => _games;
    public string ModeText => _modeText;
    public string? LastError => _lastError;

    public void Start()
    {
        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "AutoPowerMode.Engine"
        };
        _thread.Start();
    }

    public void Stop()
    {
        _stop.Set();
        try
        {
            _thread?.Join(5000);
        }
        catch
        {
            // ignore
        }
    }

    public void SetEnabled(bool value) => Mutate(config =>
    {
        config.Enabled = value;
    }, value ? "Игровой режим включён." : "Игровой режим выключен.");

    public void SetStateMode(PowerState state, int mode)
    {
        var ac = PowerStatus.IsAcOnline() != false;
        var currentState = _gameActive
            ? (ac ? PowerState.GameAc : PowerState.GameBattery)
            : (ac ? PowerState.IdleAc : PowerState.IdleBattery);

        Mutate(config =>
        {
            config.Modes ??= new ModeMap();
            config.Modes.Set(state, mode);
        }, $"Режим для состояния «{ModeMap.Describe(state)}»: " +
           $"{PowerModeController.TargetName(mode)}.", state == currentState);
    }

    public bool ReloadConfig(out string? error)
    {
        var config = AppConfig.LoadOrCreate(_configPath, out error);
        if (error != null && error.StartsWith("Не удалось прочитать", StringComparison.Ordinal))
            return false;

        config.Normalize(out var warning);
        if (warning != null)
            Log.Warn("Настройки: " + warning);

        SaveMigratedConfig(config);

        lock (_configGate)
        {
            _config = config;
        }

        _reapplyRequested = true;
        Log.SetVerbose(config.VerboseLogging);
        Log.Info("Настройки перезагружены из config.json.");
        return true;
    }

    private void Mutate(Action<AppConfig> change, string logMessage, bool reapplyCurrentState = false)
    {
        lock (_configGate)
        {
            var next = _config.Clone();
            change(next);
            next.Normalize(out var warning);
            if (warning != null)
                Log.Warn("Настройки: " + warning);

            next.Save(_configPath);
            _config = next;
            Log.SetVerbose(next.VerboseLogging);
        }

        if (reapplyCurrentState)
            _reapplyRequested = true;

        Log.Info(logMessage);
    }

    private void SaveMigratedConfig(AppConfig config)
    {
        if (!config.WasMigrated)
            return;

        try
        {
            config.Save(_configPath);
            Log.Info("config.json переведён на новый формат (Modes).");
        }
        catch (Exception ex)
        {
            Log.Warn("Не удалось сохранить config.json: " + ex.Message);
        }
    }

    private void Run()
    {
        using var detector = new GameDetector();
        var wmi = new PowerModeController();
        var wmiOk = false;
        var lastWmiProbe = DateTime.MinValue;
        var wmiErrorLogged = false;
        DateTime? pendingAt = null;
        var pendingTarget = 0;
        var pendingReason = string.Empty;
        var pendingDelay = 0;
        var pendingDone = false;
        var lastAttempt = DateTime.MinValue;
        var lastDisplayProbe = DateTime.MinValue;
        var lastGamesText = string.Empty;
        bool? lastGame = null;
        bool? lastAc = null;
        var stateKnown = false;
        var lastAutoActive = false;

        Log.Info("Движок запущен.");

        try
        {
            while (!_stop.IsSet)
            {
                var cfg = Config;
                var now = DateTime.UtcNow;

                if (!cfg.Enabled)
                {
                    if (_autoActive
                        && (now - lastAttempt).TotalSeconds >= cfg.RetrySeconds)
                    {
                        lastAttempt = now;
                        if (TryRestore(wmi, "игровой режим выключен"))
                            lastAttempt = DateTime.MinValue;
                    }

                    detector.Reset();
                    wmiOk = false;
                    _wmiAvailable = false;
                    _gameActive = false;
                    _status = "Выключено";
                    _games = "нет";
                    stateKnown = false;
                    lastGame = null;
                    lastAc = null;
                    pendingAt = null;
                    pendingDone = false;
                    _reapplyRequested = false;
                    lastGamesText = string.Empty;
                    _stop.Wait(700);
                    continue;
                }

                if ((now - lastWmiProbe).TotalSeconds >= 20)
                {
                    lastWmiProbe = now;
                    var previous = wmiOk;
                    wmiOk = wmi.TryInitialize(out var error);
                    _wmiAvailable = wmiOk;

                    if (wmiOk && !previous)
                    {
                        Log.Info("Lenovo WMI доступен: LENOVO_GAMEZONE_DATA.");
                        wmiErrorLogged = false;
                        var mode = wmi.GetMode();
                        if (mode.HasValue)
                            _modeText = PowerModeController.ModeName(mode.Value);
                    }
                    else if (!wmiOk && (!wmiErrorLogged || previous))
                    {
                        Log.Warn("Lenovo WMI недоступен: " + error);
                        wmiErrorLogged = true;
                        _lastError = error;
                    }
                }

                if (wmiOk && (now - lastDisplayProbe).TotalSeconds >= 10)
                {
                    lastDisplayProbe = now;
                    var mode = wmi.GetMode();
                    if (mode.HasValue)
                        _modeText = PowerModeController.ModeName(mode.Value);
                }

                DetectionResult detection;
                try
                {
                    detection = detector.Poll(cfg);
                }
                catch (Exception ex)
                {
                    Log.Error("Ошибка определения игры: " + ex.Message);
                    _stop.Wait(Math.Max(500, cfg.PollIntervalMs));
                    continue;
                }

                if (!string.Equals(detection.GamesText, lastGamesText, StringComparison.Ordinal))
                {
                    if (detection.Active)
                        Log.Info("Активные игры: " + detection.GamesText + ".");
                    else
                        Log.Info("Активных игр нет.");
                    lastGamesText = detection.GamesText;
                }

                var acOnline = PowerStatus.IsAcOnline();
                var ac = acOnline != false; // null трактуем как сеть, как раньше
                var game = detection.Active;
                _gameActive = game;
                _games = detection.GamesText;

                var modes = cfg.Modes ?? new ModeMap();
                var state = game
                    ? (ac ? PowerState.GameAc : PowerState.GameBattery)
                    : (ac ? PowerState.IdleAc : PowerState.IdleBattery);
                var target = modes.Get(state);

                if (!stateKnown)
                {
                    stateKnown = true;
                    lastGame = game;
                    lastAc = ac;

                    if (game)
                    {
                        pendingAt = now;
                        pendingTarget = target;
                        pendingReason = ModeMap.Describe(state);
                        pendingDelay = cfg.StartDelaySeconds;
                        pendingDone = false;
                        Log.Info("Игра обнаружена при запуске: " + detection.GamesText + ".");
                    }
                }
                else if (lastGame != game || lastAc != ac)
                {
                    var leavingGame = lastGame == true && !game;
                    lastGame = game;
                    lastAc = ac;

                    pendingAt = now;
                    pendingTarget = target;
                    pendingReason = ModeMap.Describe(state);
                    pendingDelay = leavingGame ? cfg.EndDelaySeconds : cfg.StartDelaySeconds;
                    pendingDone = false;
                    Log.Info("Состояние: " + ModeMap.Describe(state) + ".");
                }
                else if (_reapplyRequested)
                {
                    _reapplyRequested = false;
                    pendingAt = now;
                    pendingTarget = target;
                    pendingReason = "изменены настройки";
                    pendingDelay = 0;
                    pendingDone = false;
                }

                if (pendingAt.HasValue
                    && !pendingDone
                    && (now - pendingAt.Value).TotalSeconds >= pendingDelay
                    && (now - lastAttempt).TotalSeconds >= cfg.RetrySeconds)
                {
                    if (wmiOk)
                    {
                        lastAttempt = now;
                        if (ApplyTarget(wmi, pendingTarget, pendingReason))
                        {
                            pendingDone = true;
                            pendingAt = null;
                            lastAttempt = DateTime.MinValue; // не задерживать следующее переключение

                            // Игровая сессия закончилась: режим простоя стал новым
                            // рабочим состоянием, возвращать его при выходе не нужно.
                            if (!game)
                            {
                                _autoActive = false;
                                _restoreMode = null;
                            }
                        }
                    }
                }

                if (!wmiOk)
                    _status = "Lenovo WMI недоступен";
                else if (pendingAt.HasValue && !pendingDone)
                    _status = ModeMap.Describe(state) + " · ожидание";
                else
                    _status = ModeMap.Describe(state) + " · " + _modeText;

                if (_autoActive != lastAutoActive)
                {
                    Log.Info("Состояние: " + _status + ". Игры: " + _games + ".");
                    lastAutoActive = _autoActive;
                }

                _stop.Wait(Math.Max(500, cfg.PollIntervalMs));
            }
        }
        catch (Exception ex)
        {
            Log.Error("Движок остановлен из-за ошибки: " + ex);
        }
        finally
        {
            if (_autoActive)
                TryRestore(wmi, "завершение работы AutoPowerMode");

            Log.Info("Движок остановлен.");
        }
    }

    private bool ApplyTarget(PowerModeController wmi, int target, string reason)
    {
        var current = wmi.GetMode();
        if (!current.HasValue)
        {
            _lastError = wmi.LastError ?? "WMI не вернул текущий режим.";
            Log.Warn("Не удалось прочитать текущий режим: " + _lastError);
            return false;
        }

        _modeText = PowerModeController.ModeName(current.Value);

        if (target == 0)
        {
            Log.Info($"Режим не меняю ({reason}).");
            return true;
        }

        uint desired;
        if (target == -1)
        {
            if (!_restoreMode.HasValue)
            {
                Log.Info($"Прежний режим неизвестен, возвращать нечего ({reason}).");
                return true;
            }

            desired = _restoreMode.Value;
        }
        else
        {
            desired = (uint)target;
        }

        if (!PowerModeController.IsSupportedMode(desired))
            desired = 2;

        if (current.Value == desired)
        {
            _modeText = PowerModeController.ModeName(desired);
            if (target == -1)
            {
                _autoActive = false;
                _restoreMode = null;
            }

            Log.Info($"Режим уже {PowerModeController.ModeName(desired)} ({reason}).");
            return true;
        }

        for (var attempt = 1; attempt <= 2; attempt++)
        {
            if (wmi.SetMode(desired, out var error))
            {
                if (target == -1)
                {
                    _autoActive = false;
                    _restoreMode = null;
                }
                else if (!_autoActive)
                {
                    _autoActive = true;
                    _restoreMode = current.Value;
                }

                _lastError = null;
                _modeText = PowerModeController.ModeName(desired);
                Log.Info($"Режим {PowerModeController.ModeName(current.Value)} → " +
                         $"{PowerModeController.ModeName(desired)} ({reason}).");
                return true;
            }

            _lastError = error;
            Log.Warn($"Не удалось переключить режим (попытка {attempt}): {error}");
            Thread.Sleep(300);
        }

        return false;
    }

    private bool TryRestore(PowerModeController wmi, string reason)
    {
        if (!_autoActive)
            return true;

        if (!_restoreMode.HasValue)
        {
            _autoActive = false;
            Log.Info("Прежний режим неизвестен, возврат не требуется (" + reason + ").");
            return true;
        }

        var target = _restoreMode.Value;
        if (!PowerModeController.IsSupportedMode(target))
            target = 2;

        var current = wmi.GetMode();
        if (current.HasValue && current.Value == target)
        {
            _autoActive = false;
            _restoreMode = null;
            _modeText = PowerModeController.ModeName(target);
            Log.Info($"Режим уже {PowerModeController.ModeName(target)} ({reason}).");
            return true;
        }

        for (var attempt = 1; attempt <= 2; attempt++)
        {
            if (wmi.SetMode(target, out var error))
            {
                _autoActive = false;
                _restoreMode = null;
                _lastError = null;
                _modeText = PowerModeController.ModeName(target);
                Log.Info($"Режим → {PowerModeController.ModeName(target)} ({reason}).");
                return true;
            }

            Log.Warn($"Не удалось вернуть режим {PowerModeController.ModeName(target)} " +
                     $"(попытка {attempt}): {error}");
            _lastError = error;
            Thread.Sleep(300);
        }

        return false;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Stop();
        _stop.Dispose();
    }
}
