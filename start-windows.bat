@echo off
chcp 65001 >nul
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
 echo [ERROR] .NET 8 SDK not found. Install .NET 8 SDK first.
 pause
 exit /b 1
)
dotnet restore
if errorlevel 1 (pause & exit /b 1)
dotnet run --launch-profile NTCUTrainingWeb
pause
