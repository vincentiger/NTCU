@echo off
setlocal EnableExtensions DisableDelayedExpansion

rem Restart NTCUTrainingWeb (.NET 8) from any working directory.
set "PROJECT_DIR=C:\NTCUTrainingWeb"
set "PROJECT=%PROJECT_DIR%\NTCUTrainingWeb.csproj"

if not exist "%PROJECT%" (
  echo [ERROR] Project not found: "%PROJECT%"
  pause
  exit /b 1
)

where dotnet >nul 2>&1
if errorlevel 1 (
  echo [ERROR] dotnet SDK not found in PATH.
  pause
  exit /b 1
)

echo [1/3] Stopping the existing NTCUTrainingWeb process, if any...
rem Limit termination to the project's executable or DLL path.
powershell.exe -NoProfile -ExecutionPolicy Bypass -Command ^
  "$root = 'C:\NTCUTrainingWeb'; $p = @(Get-CimInstance Win32_Process -Filter 'Name = ''NTCUTrainingWeb.exe'' OR Name = ''dotnet.exe''' | Where-Object { ($_.ExecutablePath -and $_.ExecutablePath.StartsWith(($root + '\'), [StringComparison]::OrdinalIgnoreCase)) -or ($_.CommandLine -and $_.CommandLine.Contains(($root + '\bin\Debug\net8.0\NTCUTrainingWeb.dll'))) }); foreach ($x in $p) { Write-Host ('Stopping PID ' + $x.ProcessId); Stop-Process -Id $x.ProcessId -Force -ErrorAction SilentlyContinue }"
if errorlevel 1 (
  echo [ERROR] Failed to check existing processes.
  pause
  exit /b 1
)

rem The designated administrator must be an existing verified account.
rem This setting alone does not log in a browser or create an account.
set "NTCU_ADMIN_EMAIL=vincent@volx.com"
echo Admin email configured: %NTCU_ADMIN_EMAIL%

cd /d "%PROJECT_DIR%"
if errorlevel 1 (
  echo [ERROR] Cannot enter project directory.
  pause
  exit /b 1
)

echo.
echo [2/3] Building project...
dotnet build "%PROJECT%" --nologo
if errorlevel 1 (
  echo [ERROR] Build failed. Website will not be started.
  pause
  exit /b 1
)

echo.
echo [3/3] Starting website...
echo Frontend: http://localhost:5080/
echo Admin:    http://localhost:5080/admin/
echo Press Ctrl+C to stop the website.
echo.
dotnet run --no-build --project "%PROJECT%" --launch-profile NTCUTrainingWeb
set "EXITCODE=%ERRORLEVEL%"
echo.
echo Website process exited with code %EXITCODE%.
pause
exit /b %EXITCODE%
