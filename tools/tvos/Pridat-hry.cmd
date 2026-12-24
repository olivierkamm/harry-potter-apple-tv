@echo off
chcp 65001 >nul
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Pridat-hry.ps1" %*
echo.
pause
