@echo off
setlocal
title AutoPowerMode - Install

fltmc >nul 2>&1
if errorlevel 1 (
    powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

set "HERE=%~dp0"
if "%HERE:~-1%"=="\" set "HERE=%HERE:~0,-1%"

set "SCRIPT=%HERE%\Install.ps1"
if not exist "%SCRIPT%" set "SCRIPT=%LOCALAPPDATA%\AutoPowerMode\Install.ps1"
if not exist "%SCRIPT%" (
    echo Install.ps1 was not found.
    echo Put Install.bat next to Install.ps1 or install AutoPowerMode first.
    pause
    exit /b 1
)

echo Installing AutoPowerMode...
echo.

if exist "%HERE%\AutoPowerMode.exe" (
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%" -InstallDir "%HERE%"
) else (
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%"
)
set "RC=%ERRORLEVEL%"

echo.
if "%RC%"=="0" (
    echo Installation finished.
) else (
    echo Installation failed with code %RC%.
)
pause
exit /b %RC%
