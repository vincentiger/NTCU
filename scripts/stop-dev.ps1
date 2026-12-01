$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$record=Join-Path $root 'var\processes.json'
if(-not(Test-Path -LiteralPath $record)){Write-Host 'No recorded services.';return}
foreach($p in (Get-Content -LiteralPath $record -Raw | ConvertFrom-Json)){
 $process=Get-CimInstance Win32_Process -Filter "ProcessId = $($p.Id)" -ErrorAction SilentlyContinue
 if($process -and $process.Name -eq 'dotnet.exe' -and $process.CommandLine.Contains($p.Dll) -and $p.Dll.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){
  Stop-Process -Id $p.Id;Write-Host "Stopped $($p.Name)"
 }
}
