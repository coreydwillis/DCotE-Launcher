@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0lobby.ps1"
if errorlevel 1 pause
