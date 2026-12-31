@echo off
if exist "%~dp0TrasferisciOvunque.exe" (
    start "" "%~dp0TrasferisciOvunque.exe" %*
    exit /b 0
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0compila.ps1"
if exist "%~dp0TrasferisciOvunque.exe" (
    start "" "%~dp0TrasferisciOvunque.exe" %*
)
