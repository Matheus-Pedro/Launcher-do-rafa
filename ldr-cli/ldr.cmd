@echo off
rem LDR CLI pelo código (sem o ldr.exe): precisa do Python 3.11+ no PATH.
setlocal
set "PYTHONPATH=%~dp0;%PYTHONPATH%"
where py >nul 2>nul && (py -3 -m ldr %*) || (python -m ldr %*)
exit /b %ERRORLEVEL%
