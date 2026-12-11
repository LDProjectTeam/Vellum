@echo off
setlocal EnableDelayedExpansion
title AutoPowerMode - Uninstall

fltmc >nul 2>&1
if errorlevel 1 (
    powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

set "HERE=%~dp0"
if "%HERE:~-1%"=="\" set "HERE=%HERE:~0,-1%"

set "SCRIPT=%HERE%\Uninstall.ps1"
if not exist "%SCRIPT%" set "SCRIPT=%LOCALAPPDATA%\AutoPowerMode\Uninstall.ps1"
if not exist "%SCRIPT%" (
    echo Uninstall.ps1 was not found.
    echo Put Uninstall.bat next to Uninstall.ps1 or install AutoPowerMode first.
    pause
    exit /b 1
)

set "EXTRA=%*"
if "%EXTRA%"=="" (
    echo Removing AutoPowerMode from autostart and deleting program files.
    echo Config and log are kept by default.
    set /p "FULL=Delete config and log too? [y/N]: "
    if /i "!FULL!"=="y" set "EXTRA=-RemoveData"
)

echo.
if exist "%HERE%\AutoPowerMode.exe" (
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%" -InstallDir "%HERE%" %EXTRA%
) else (
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%" %EXTRA%
)
set "RC=%ERRORLEVEL%"

echo.
if "%RC%"=="0" (
    echo Uninstall finished.
) else (
    echo Uninstall failed with code %RC%.
)
pause
exit /b %RC%
