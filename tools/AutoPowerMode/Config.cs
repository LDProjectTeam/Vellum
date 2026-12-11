using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Encodings.Web;

namespace AutoPowerMode;

/// <summary>Состояние, для которого задаётся режим питания.</summary>
internal enum PowerState
{
    GameAc,
    GameBattery,
    IdleAc,
    IdleBattery
}

/// <summary>
/// Режимы для четырёх состояний. Значения:
/// 1 = тихий, 2 = сбалансированный, 3 = производительность, 255 = пользовательский,
/// 0 = не менять, -1 = вернуть режим, который был до первого автопереключения.
/// </summary>
internal sealed class ModeMap
{
    public int GameAc { get; set; } = 3;
    public int GameBattery { get; set; } = 2;
    public int IdleAc { get; set; } = 2;
    public int IdleBattery { get; set; } = 2;

    public int Get(PowerState state) => state switch
    {
        PowerState.GameAc => GameAc,
        PowerState.GameBattery => GameBattery,
        PowerState.IdleAc => IdleAc,
        PowerState.IdleBattery => IdleBattery,
        _ => 0
    };

    public void Set(PowerState state, int value)
    {
        switch (state)
        {
            case PowerState.GameAc:
                GameAc = value;
                break;
            case PowerState.GameBattery:
                GameBattery = value;
                break;
            case PowerState.IdleAc:
                IdleAc = value;
                break;
            case PowerState.IdleBattery:
                IdleBattery = value;
                break;
        }
    }

    public static string Describe(PowerState state) => state switch
    {
        PowerState.GameAc => "Игра · от сети",
        PowerState.GameBattery => "Игра · от батареи",
        PowerState.IdleAc => "Без игры · от сети",
        PowerState.IdleBattery => "Без игры · от батареи",
        _ => state.ToString()
    };

    public static bool IsSupportedValue(int value) => value is -1 or 0 or 1 or 2 or 3 or 255;

    /// <summary>Перенос старых настроек GameMode/ExitMode/RequireAcPower.</summary>
    public static ModeMap FromLegacy(int? gameMode, int? exitMode, bool? requireAcPower)
    {
        var game = gameMode ?? 3;
        var exit = exitMode ?? 2;
        var acOnly = requireAcPower ?? true;
        var idle = exit == 0 ? -1 : exit;

        return new ModeMap
        {
            GameAc = game,
            // Старое «только от розетки» означало: на батарее режим не навязываем.
            GameBattery = acOnly ? 0 : game,
            IdleAc = idle,
            IdleBattery = idle
        };
    }
}

internal sealed class AppConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>Режимы для игры/простоя и питания от сети/батареи.</summary>
    public ModeMap? Modes { get; set; }

    // Старые поля нужны только для чтения конфигов версии 1.x.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? GameMode { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ExitMode { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? RequireAcPower { get; set; }

    public int StartDelaySeconds { get; set; } = 3;
    public int EndDelaySeconds { get; set; } = 6;
    public int PollIntervalMs { get; set; } = 2000;

    /// <summary>Порог загрузки 3D-движка GPU конкретным процессом, %.</summary>
    public double GpuThresholdPercent { get; set; } = 7.0;

    /// <summary>Какую часть экрана должно занимать окно игры, %.</summary>
    public double MinWindowCoveragePercent { get; set; } = 60.0;

    public int RetrySeconds { get; set; } = 30;
    public bool VerboseLogging { get; set; }

    /// <summary>Процессы, которые всегда считаются игрой (имена без .exe).</summary>
    public List<string> ExtraGameProcesses { get; set; } = new();

    /// <summary>Процессы, которые никогда не считаются игрой (имена без .exe).</summary>
    public List<string> ExcludeProcesses { get; set; } = new();

    /// <summary>Старый конфиг был переведён в новый формат и требует сохранения.</summary>
    [JsonIgnore]
    public bool WasMigrated { get; private set; }

    [JsonIgnore]
    public static JsonSerializerOptions JsonOptions { get; } = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static AppConfig LoadOrCreate(string path, out string? error)
    {
        error = null;
        if (!File.Exists(path))
        {
            var defaults = CreateDefault();
            defaults.Save(path);
            return defaults;
        }

        try
        {
            var json = File.ReadAllText(path);
            var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? CreateDefault();
            config.Normalize(out var warning);
            error = warning;
            return config;
        }
        catch (Exception ex)
        {
            error = $"Не удалось прочитать {Path.GetFileName(path)}: {ex.Message}. Используются настройки по умолчанию.";
            return CreateDefault();
        }
    }

    public void Save(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(this, JsonOptions);
        File.WriteAllText(path, json);
    }

    public AppConfig Clone()
    {
        var json = JsonSerializer.Serialize(this, JsonOptions);
        return JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? CreateDefault();
    }

    public void Normalize(out string? warning)
    {
        var warnings = new List<string>();

        if (Modes == null)
        {
            var hasLegacySettings = GameMode.HasValue || ExitMode.HasValue || RequireAcPower.HasValue;
            Modes = hasLegacySettings
                ? ModeMap.FromLegacy(GameMode, ExitMode, RequireAcPower)
                : new ModeMap();
            WasMigrated = true;
        }
        else if (GameMode.HasValue || ExitMode.HasValue || RequireAcPower.HasValue)
        {
            // В конфиге смешаны старый и новый форматы — старые ключи больше не нужны.
            WasMigrated = true;
        }

        GameMode = null;
        ExitMode = null;
        RequireAcPower = null;

        Modes.GameAc = ValidateMode(Modes.GameAc, 3, "Modes.GameAc", warnings);
        Modes.GameBattery = ValidateMode(Modes.GameBattery, 2, "Modes.GameBattery", warnings);
        Modes.IdleAc = ValidateMode(Modes.IdleAc, 2, "Modes.IdleAc", warnings);
        Modes.IdleBattery = ValidateMode(Modes.IdleBattery, 2, "Modes.IdleBattery", warnings);

        var clamped = PollIntervalMs;
        PollIntervalMs = Math.Clamp(PollIntervalMs, 1000, 15000);
        if (clamped != PollIntervalMs)
            warnings.Add($"PollIntervalMs скорректирован до {PollIntervalMs}.");

        clamped = StartDelaySeconds;
        StartDelaySeconds = Math.Clamp(StartDelaySeconds, 0, 120);
        if (clamped != StartDelaySeconds)
            warnings.Add($"StartDelaySeconds скорректирован до {StartDelaySeconds}.");

        clamped = EndDelaySeconds;
        EndDelaySeconds = Math.Clamp(EndDelaySeconds, 0, 120);
        if (clamped != EndDelaySeconds)
            warnings.Add($"EndDelaySeconds скорректирован до {EndDelaySeconds}.");

        var clampedGpu = GpuThresholdPercent;
        GpuThresholdPercent = Math.Clamp(GpuThresholdPercent, 0.5, 100);
        if (Math.Abs(clampedGpu - GpuThresholdPercent) > 0.001)
            warnings.Add($"GpuThresholdPercent скорректирован до {GpuThresholdPercent}.");

        clampedGpu = MinWindowCoveragePercent;
        MinWindowCoveragePercent = Math.Clamp(MinWindowCoveragePercent, 10, 100);
        if (Math.Abs(clampedGpu - MinWindowCoveragePercent) > 0.001)
            warnings.Add($"MinWindowCoveragePercent скорректирован до {MinWindowCoveragePercent}.");

        clamped = RetrySeconds;
        RetrySeconds = Math.Clamp(RetrySeconds, 5, 600);
        if (clamped != RetrySeconds)
            warnings.Add($"RetrySeconds скорректирован до {RetrySeconds}.");

        ExcludeProcesses = NormalizeNames(ExcludeProcesses);
        ExtraGameProcesses = NormalizeNames(ExtraGameProcesses);

        // Свой процесс и системные оболочки исключаем всегда.
        foreach (var mandatory in new[] { "autopowermode", "explorer" })
        {
            if (!ExcludeProcesses.Contains(mandatory, StringComparer.OrdinalIgnoreCase))
                ExcludeProcesses.Add(mandatory);
        }

        warning = warnings.Count == 0 ? null : string.Join(" ", warnings);
    }

    private static int ValidateMode(int value, int fallback, string name, List<string> warnings)
    {
        if (ModeMap.IsSupportedValue(value))
            return value;

        warnings.Add($"{name}={value} не поддерживается, использую {fallback}.");
        return fallback;
    }

    public static string NormalizeName(string name)
    {
        name = name.Trim();
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            name = name[..^4];
        return name.Trim();
    }

    private static List<string> NormalizeNames(List<string>? names)
    {
        var result = new List<string>();
        foreach (var raw in names ?? new List<string>())
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;
            var name = NormalizeName(raw);
            if (name.Length == 0 || result.Contains(name, StringComparer.OrdinalIgnoreCase))
                continue;
            result.Add(name);
        }
        return result;
    }

    private static AppConfig CreateDefault()
    {
        var config = new AppConfig { Modes = new ModeMap() };
        config.ExcludeProcesses = DefaultExclusions();
        config.Normalize(out _);
        return config;
    }

    private static List<string> DefaultExclusions() => new()
    {
        "SearchHost", "StartMenuExperienceHost", "ShellExperienceHost", "TextInputHost",
        "ApplicationFrameHost", "SystemSettings", "LockApp", "LogonUI", "Taskmgr",
        "chrome", "msedge", "firefox", "opera", "opera_gx", "brave", "vivaldi", "yandex", "chromium", "arc",
        "vlc", "mpv", "mpc-hc64", "mpc-be64", "potplayermini64", "potplayermini", "kmplayer", "wmplayer", "spotify",
        "steam", "steamwebhelper", "epicgameslauncher", "battle.net", "agent", "origin", "eaapp", "eadesktop",
        "ubisoftconnect", "upc", "uplay", "rgl", "galaxylauncher", "goggalaxy", "playnite",
        "vellum", "vellum.torrentengine",
        "discord", "telegram", "whatsapp", "zoom", "teams", "ms-teams", "slack",
        "code", "devenv", "idea64", "pycharm64", "rider64", "webstorm64",
        "obs64", "obs32", "photoshop", "illustrator", "afterfx", "adobe premiere pro", "resolve", "blender",
        "winword", "excel", "powerpnt", "acrobat", "acrord32",
        "autopowermode"
    };
}
