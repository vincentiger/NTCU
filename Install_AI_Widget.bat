@echo off
setlocal EnableExtensions
cd /d "%~dp0"
echo ============================================
echo NTCU AI Assistant Installer (ASCII BAT)
echo ============================================
if not exist "%~dp0Install_AI_Widget.ps1" (
  echo ERROR: Install_AI_Widget.ps1 is missing. Extract the complete ZIP first.
  pause
  exit /b 2
)
%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install_AI_Widget.ps1" -ProjectDir "C:\NTCUTrainingWeb"
set "RESULT=%ERRORLEVEL%"
if not "%RESULT%"=="0" (
  echo ERROR: Installation failed, code %RESULT%.
) else (
  echo SUCCESS: Files and HTML references installed.
  echo Open http://localhost:5080/ and press Ctrl+F5.
)
pause
exit /b %RESULT%
