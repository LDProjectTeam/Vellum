#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$InstallDir = '',
    [switch]$RemoveData,
    [switch]$AutostartOnly
)

$ErrorActionPreference = 'Stop'
$taskName = 'AutoPowerMode'

function Test-Admin {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Get-TaskExePath {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'SilentlyContinue'
    $raw = & schtasks.exe /Query /TN $taskName /XML 2>$null
    $code = $LASTEXITCODE
    $ErrorActionPreference = $previous
    if ($code -ne 0 -or -not $raw) { return $null }

    try {
        [xml]$xml = ($raw -join "`r`n")
        $command = [string]$xml.Task.Actions.Exec.Command
        if ([string]::IsNullOrWhiteSpace($command)) { return $null }
        return $command.Trim('"')
    }
    catch {
        return $null
    }
}

function Get-RunningExePath {
    $proc = Get-Process AutoPowerMode -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -eq $proc) { return $null }
    try {
        return $proc.Path
    }
    catch {
        return $null
    }
}

function Remove-LegacyAutostart {
    Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'AutoPowerMode' -ErrorAction SilentlyContinue
    Remove-ItemProperty -Path 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'AutoPowerMode' -ErrorAction SilentlyContinue
    Remove-Item (Join-Path ([Environment]::GetFolderPath('Startup')) 'AutoPowerMode.lnk') -Force -ErrorAction SilentlyContinue
}

if (-not (Test-Admin)) {
    $arguments = @(
        '-NoProfile',
        '-ExecutionPolicy', 'Bypass',
        '-File', "`"$PSCommandPath`""
    )
    if (-not [string]::IsNullOrWhiteSpace($InstallDir)) {
        $arguments += @('-InstallDir', "`"$InstallDir`"")
    }
    if ($RemoveData) { $arguments += '-RemoveData' }
    if ($AutostartOnly) { $arguments += '-AutostartOnly' }

    Start-Process powershell.exe -Verb RunAs -ArgumentList $arguments
    exit
}

# Если папка не задана, определяем реальную установку: задача -> процесс -> LOCALAPPDATA.
if ([string]::IsNullOrWhiteSpace($InstallDir)) {
    $taskExe = Get-TaskExePath
    if ($taskExe -and (Test-Path -LiteralPath $taskExe)) {
        $InstallDir = Split-Path -Parent $taskExe
    }
    else {
        $runningExe = Get-RunningExePath
        if ($runningExe -and (Test-Path -LiteralPath $runningExe)) {
            $InstallDir = Split-Path -Parent $runningExe
        }
        else {
            $InstallDir = Join-Path $env:LOCALAPPDATA 'AutoPowerMode'
        }
    }
}

if ($InstallDir -match '^[A-Za-z]:\\?$') {
    throw "Небезопасный путь установки: $InstallDir"
}

Write-Host "Папка установки: $InstallDir" -ForegroundColor Cyan

if ($AutostartOnly) {
    $previousEap = $ErrorActionPreference
    $ErrorActionPreference = 'SilentlyContinue'
    schtasks.exe /Delete /TN $taskName /F 2>$null | Out-Null
    $ErrorActionPreference = $previousEap
    Remove-LegacyAutostart
    Write-Host 'Автозапуск удалён. Программа оставлена.' -ForegroundColor Green
    exit 0
}

$previousEap = $ErrorActionPreference
$ErrorActionPreference = 'SilentlyContinue'
schtasks.exe /End /TN $taskName 2>$null | Out-Null
schtasks.exe /Delete /TN $taskName /F 2>$null | Out-Null
$ErrorActionPreference = $previousEap
Remove-LegacyAutostart

Get-Process AutoPowerMode -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

# Сами установочные скрипты не удаляем: из них может быть запущен этот файл.
$keepAlways = @(
    'Install.bat',
    'Uninstall.bat',
    'Remove-Autostart.bat',
    'Install.ps1',
    'Uninstall.ps1'
)

if (Test-Path -LiteralPath $InstallDir) {
    if ($RemoveData) {
        Get-ChildItem -LiteralPath $InstallDir -Force |
            Where-Object { $_.Name -notin $keepAlways } |
            Remove-Item -Recurse -Force
        Write-Host "Программа, конфиг и журнал удалены. Скрипты установки оставлены в $InstallDir" -ForegroundColor Green
    }
    else {
        Get-ChildItem -LiteralPath $InstallDir -File |
            Where-Object { $_.Name -notin $keepAlways -and $_.Name -ne 'config.json' } |
            Remove-Item -Force
        Get-ChildItem -LiteralPath $InstallDir -Directory |
            Where-Object { $_.Name -ne 'logs' } |
            Remove-Item -Recurse -Force
        Write-Host "Программа удалена. Конфиг и журнал оставлены в $InstallDir" -ForegroundColor Green
        Write-Host 'Чтобы удалить и их: Uninstall.bat -RemoveData'
    }
}
else {
    Write-Host "Папка $InstallDir не найдена — файлы уже удалены." -ForegroundColor DarkGray
}

Write-Host 'Автозапуск удалён.' -ForegroundColor Green
