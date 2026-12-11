@echo off
setlocal
title AutoPowerMode - Remove from autostart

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
    echo Put Remove-Autostart.bat next to Uninstall.ps1 or install AutoPowerMode first.
    pause
    exit /b 1
)

echo Removing AutoPowerMode from autostart...
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%" -AutostartOnly
set "RC=%ERRORLEVEL%"

echo.
if "%RC%"=="0" (
    echo Autostart removed. The program is still installed.
) else (
    echo Failed to remove autostart with code %RC%.
)
pause
exit /b %RC%
