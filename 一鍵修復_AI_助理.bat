@echo off
chcp 65001 >nul
setlocal
set "PROJECT=C:\NTCUTrainingWeb"
if not "%~1"=="" set "PROJECT=%~1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0修復_AI_助理.ps1" -ProjectDir "%PROJECT%"
if errorlevel 1 (
  echo.
  echo Installation failed.
  pause
  exit /b 1
)
echo.
echo Please open http://localhost:5080 and press Ctrl+F5.
pause
