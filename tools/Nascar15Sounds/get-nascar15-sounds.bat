@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0get-nascar15-sounds.ps1" %*
set "rc=%errorlevel%"
pause
exit /b %rc%
