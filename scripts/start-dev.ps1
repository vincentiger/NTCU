param([int]$Port=5081,[int]$MediaPort=5082,[switch]$NoBuild)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'use-dotnet10.ps1')
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
. (Join-Path $PSScriptRoot 'course-media-storage.ps1')
. (Join-Path $PSScriptRoot 'check-runtime-version.ps1')
Assert-NoOtherRuntimeVersion -Root $root
if(-not $NoBuild){& dotnet build (Join-Path $root 'NTCU.LMS.sln') --nologo;if($LASTEXITCODE -ne 0){throw 'Build failed'}}
foreach($p in @($Port,$MediaPort)){$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,$p);try{$listener.Start()}finally{$listener.Stop()}}
$runtime=Join-Path $root 'var';New-Item -ItemType Directory -Force $runtime | Out-Null
$old=@{};foreach($key in @('ASPNETCORE_ENVIRONMENT','DOTNET_ENVIRONMENT','Media__StorageRoot','Media__PublicBaseUrl','Media__WebOrigin')){$old[$key]=[Environment]::GetEnvironmentVariable($key,'Process')}
$env:ASPNETCORE_ENVIRONMENT='Development';$env:DOTNET_ENVIRONMENT='Development';$env:Media__StorageRoot=Get-CourseMediaRoot -Root $root;$env:Media__PublicBaseUrl="http://localhost:$MediaPort";$env:Media__WebOrigin="http://localhost:$Port"
$started=@()
try {
 $definitions=@(
  @{Name='web';Project='NTCUTrainingWeb';Dll='NTCUTrainingWeb.dll';Port=$Port},
  @{Name='media';Project='NTCU.MediaHost';Dll='NTCU.MediaHost.dll';Port=$MediaPort},
  @{Name='worker';Project='NTCU.Worker';Dll='NTCU.Worker.dll';Port=0}
 )
 foreach($d in $definitions){
  $directory=Join-Path $root ('src\'+$d.Project)
  $dll=Join-Path $directory ('bin\Debug\net10.0\'+$d.Dll)
  $arguments=@($dll);if($d.Port){$arguments+=@('--urls',"http://localhost:$($d.Port)")}
  $process=Start-Process -FilePath (Get-Command dotnet).Source -ArgumentList $arguments -WorkingDirectory $directory -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $runtime "$($d.Name).stdout.log") -RedirectStandardError (Join-Path $runtime "$($d.Name).stderr.log")
  $started+=@{Id=$process.Id;Name=$d.Name;Dll=$dll}
 }
 $started | ConvertTo-Json | Set-Content (Join-Path $runtime 'processes.json')
 $ready=$false
 for($i=0;$i -lt 30;$i++){
  try{$web=Invoke-RestMethod "http://localhost:$Port/health" -TimeoutSec 1;$media=Invoke-RestMethod "http://localhost:$MediaPort/health" -TimeoutSec 1;$ready=$true;break}catch{Start-Sleep -Milliseconds 500}
 }
 if(-not $ready){throw 'Services did not start. Inspect var/*.stderr.log.'}
 Write-Host "Login: http://localhost:$Port/admin-acorn-ecommerce/Dashboard.html"
 Write-Host "Acorn: http://localhost:$Port/admin-acorn-ecommerce/Dashboard.html"
 Write-Host "Media: http://localhost:$MediaPort/health"
} catch {foreach($p in $started){Stop-Process -Id $p.Id -ErrorAction SilentlyContinue};throw}
finally{foreach($key in $old.Keys){[Environment]::SetEnvironmentVariable($key,$old[$key],'Process')}}
