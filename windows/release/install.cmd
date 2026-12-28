@echo off
taskkill /IM FroggyFin.exe /F >nul 2>&1
taskkill /IM FrogFin.exe /F >nul 2>&1
taskkill /IM Tazzfin.exe /F >nul 2>&1
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1"
pause
