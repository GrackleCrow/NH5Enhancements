@echo off
rem NH5Enhancements_Heat5 (H5 Core package) - uninstall (asks for admin rights: the game may be under Program Files)
rem Another game folder:  uninstall.bat -GamePath "D:\NASCAR Heat 5 modded copy"
net session >nul 2>&1
if %errorlevel% neq 0 (
  powershell -NoProfile -Command "Start-Process -Verb RunAs -FilePath cmd.exe -ArgumentList '/c \"\"%~f0\" %*\"'"
  exit /b
)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1" %*
echo.
pause
