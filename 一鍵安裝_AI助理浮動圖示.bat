@echo off
chcp 65001 >nul
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0安裝_AI助理浮動圖示.ps1"
set "RESULT=%ERRORLEVEL%"
echo.
if not "%RESULT%"=="0" echo 安裝失敗，請複製以上錯誤訊息。
pause
exit /b %RESULT%
