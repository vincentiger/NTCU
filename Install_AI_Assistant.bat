@echo off
chcp 65001 >nul
setlocal
set "TARGET=C:\NTCUTrainingWeb"
if not "%~1"=="" set "TARGET=%~1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install_AI_Assistant.ps1" -ProjectDir "%TARGET%"
if errorlevel 1 (
  echo.
  echo Installation failed. See the message above.
  pause
  exit /b 1
)
echo.
echo Done. Open http://localhost:5080 and press Ctrl+F5.
pause
