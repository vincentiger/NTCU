@echo off
chcp 65001 >nul
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0安裝修復.ps1"
if errorlevel 1 (echo 修復失敗) else (echo 修復程序已完成)
pause
