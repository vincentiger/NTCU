@echo off
setlocal
set "ROOT=C:\NTCUTrainingWeb"
if not exist "%ROOT%\wwwroot\index.html" (
  echo ERROR: Website index.html not found.
  pause
  exit /b 1
)
if not exist "%~dp0Apply_Hero_Title_Fix.ps1" (
  echo ERROR: PowerShell installer is missing.
  pause
  exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Apply_Hero_Title_Fix.ps1" -Root "%ROOT%"
if errorlevel 1 (
  echo ERROR: Installation failed.
  pause
  exit /b 1
)
echo.
echo SUCCESS. Open http://localhost:5080 and press Ctrl+F5.
pause
