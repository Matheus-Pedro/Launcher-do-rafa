@echo off
rem Publica a versao BETA (o visual novo) a partir do branch atual. So recebe quem escolheu NOVO (BETA) em PASTAS.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0publicar.ps1" -Beta %*
pause
