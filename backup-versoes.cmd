@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0backup-versoes.ps1" %*
pause
