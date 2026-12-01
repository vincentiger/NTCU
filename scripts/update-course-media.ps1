param([switch]$CheckOnly)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
. (Join-Path $PSScriptRoot 'course-media-storage.ps1')
. (Join-Path $PSScriptRoot 'deployment-files.ps1')
$records=Get-Content (Join-Path $root 'var/processes.json') -Raw|ConvertFrom-Json
$webRecords=@($records|Where-Object Name -eq 'media')
if($webRecords.Count -ne 1){throw 'Expected exactly one MediaHost process record. No changes made.'}
$web=$webRecords[0]
$expected=[IO.Path]::GetFullPath((Join-Path $root 'src/NTCU.MediaHost/bin/Debug/net10.0/NTCU.MediaHost.dll'))
if(!$web.Dll -or [IO.Path]::GetFullPath($web.Dll) -ne $expected){throw 'Unexpected MediaHost executable. No changes made.'}
# Resolve the actual service instead of trusting an old/reused PID.
$matches=@(Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'" | Where-Object {$_.CommandLine -and $_.CommandLine.IndexOf($expected,[StringComparison]::OrdinalIgnoreCase) -ge 0})
if($matches.Count -gt 1){throw 'Multiple matching service processes found. No changes made.'}
$process=$null
if($matches.Count -eq 1){$process=$matches[0];$web.Id=$process.ProcessId}
$portOwners=@(Get-NetTCPConnection -LocalPort 5082 -State Listen -ErrorAction SilentlyContinue | Select-Object -ExpandProperty OwningProcess -Unique)
if(!$process -and $portOwners.Count -eq 1){$process=Get-CimInstance Win32_Process -Filter "ProcessId=$($portOwners[0])"}
if($portOwners.Count -gt 1){throw 'Multiple port owners found. No changes made.'}
if($process -and !$process.CommandLine){
 $identity=[Security.Principal.WindowsIdentity]::GetCurrent()
 $principal=New-Object Security.Principal.WindowsPrincipal($identity)
 if($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
  throw 'MediaHost process information is still unavailable as administrator. No changes made.'
 }
 if($CheckOnly){throw 'Preflight requires an administrator PowerShell to inspect this MediaHost process. No changes made.'}
 Write-Output 'Windows administrator permission is required to inspect and update the running MediaHost. Please accept the UAC prompt.'
 $log=Join-Path $root ('var/web-update-'+[Guid]::NewGuid().ToString('N')+'.log')
 $scriptLiteral=$PSCommandPath.Replace("'","''")
 $logLiteral=$log.Replace("'","''")
 $command="try { & '$scriptLiteral' *> '$logLiteral'; exit 0 } catch { `$_ | Out-String | Add-Content -LiteralPath '$logLiteral'; exit 1 }"
 $encoded=[Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
 $shell=Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'
 try{$elevated=Start-Process -FilePath $shell -Verb RunAs -WindowStyle Hidden -ArgumentList @('-NoProfile','-EncodedCommand',$encoded) -Wait -PassThru}
 catch{throw 'Administrator authorization was cancelled or could not be obtained. No changes made by this invocation.'}
 if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log | Write-Output}
 if($elevated.ExitCode -ne 0){throw "MediaHost update did not complete. Details: $log"}
 return
}
if($process -and $process.CommandLine.IndexOf($expected,[StringComparison]::OrdinalIgnoreCase) -lt 0){throw 'MediaHost process identity mismatch. No changes made.'}
$release=Join-Path $root 'var/media-playback-build/NTCU.MediaHost.dll'
$deploymentNames=@('NTCU.MediaHost.dll','NTCU.Core.dll')
$releaseDir=Split-Path $release
$destinationDir=Split-Path $expected
foreach($name in $deploymentNames){if(!(Test-Path -LiteralPath (Join-Path $releaseDir $name))){throw "Build output missing: $name"}}

if($CheckOnly){Write-Output "Preflight passed: MediaHost running=$([bool]$process), $expected. No files or processes changed.";return}
$backup=Join-Path $root ('var/media-playback-backup/'+(Get-Date -Format yyyyMMdd-HHmmss))
New-Item -ItemType Directory -Force $backup|Out-Null
foreach($name in $deploymentNames){Copy-Item -LiteralPath (Join-Path $destinationDir $name) -Destination $backup}
if($process){$dotnet=$process.ExecutablePath}else{
 . (Join-Path $PSScriptRoot 'use-dotnet10.ps1')
 $dotnet=(Get-Command dotnet).Source
}
if(!$dotnet){throw 'Cannot determine runtime executable.'}
$old=@{}
foreach($key in @('ASPNETCORE_ENVIRONMENT','DOTNET_ENVIRONMENT','Media__StorageRoot','Media__PublicBaseUrl','Media__WebOrigin')){$old[$key]=[Environment]::GetEnvironmentVariable($key,'Process')}
function Start-MediaHost {
 $started=Start-Process -FilePath $dotnet -ArgumentList @($expected,'--urls','http://localhost:5082') -WorkingDirectory (Join-Path $root 'src/NTCU.MediaHost') -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $root 'var/media.stdout.log') -RedirectStandardError (Join-Path $root 'var/media.stderr.log')
 $web.Id=$started.Id
 $records|ConvertTo-Json|Set-Content (Join-Path $root 'var/processes.json')
 return $started
}
$mutex=New-Object System.Threading.Mutex($false,'Local\NTCU-LMS-AutoStart')
$locked=$false
$copiedNames=New-Object System.Collections.Generic.List[string]
$started=$null
try {
 $locked=$mutex.WaitOne(0)
 if(!$locked){throw 'Startup or update is already running. No processes stopped.'}
 $listeners=@(Get-NetTCPConnection -LocalPort 5082 -State Listen -ErrorAction SilentlyContinue)
 if((!$process -and $listeners.Count) -or @($listeners|Where-Object OwningProcess -ne $web.Id).Count){throw 'Port 5082 belongs to another process. No processes stopped.'}
 $env:ASPNETCORE_ENVIRONMENT='Development';$env:DOTNET_ENVIRONMENT='Development'
 $env:Media__StorageRoot=Get-CourseMediaRoot -Root $root
 $env:Media__PublicBaseUrl='http://localhost:5082';$env:Media__WebOrigin='http://localhost:5081'
 if($process){
  $current=Get-CimInstance Win32_Process -Filter "ProcessId=$($web.Id)"
  if($current -and (!$current.CommandLine -or $current.CommandLine.IndexOf($expected,[StringComparison]::OrdinalIgnoreCase) -lt 0 -or $current.CreationDate -ne $process.CreationDate)){throw 'Process identity changed. No processes stopped.'}
  if($current){Stop-Process -Id $web.Id;Wait-Process -Id $web.Id -ErrorAction SilentlyContinue}
 }
 try {
  # Wait for Windows to release the image mapping. Open exclusively BEFORE
  # truncating, so a lock timeout cannot damage the existing executable.
  foreach($name in $deploymentNames){
   $copiedNames.Add($name)
   Copy-DeploymentFile -Source (Join-Path $releaseDir $name) -Destination (Join-Path $destinationDir $name) -TimeoutSeconds 30
  }
  $started=Start-MediaHost
  $ready=$false
  for($i=0;$i -lt 30;$i++){try{Invoke-RestMethod 'http://localhost:5082/health' -TimeoutSec 1|Out-Null;$ready=$true;break}catch{Start-Sleep -Milliseconds 500}}
  if(!$ready){throw 'Updated MediaHost did not become healthy.'}
  Write-Output 'Updated laptop MediaHost on 5082; health verified.'
 } catch {
  if($started -and !$started.HasExited){Stop-Process -Id $started.Id;Wait-Process -Id $started.Id -ErrorAction SilentlyContinue}
  $updateError=$_
  foreach($name in $copiedNames){Copy-DeploymentFile -Source (Join-Path $backup $name) -Destination (Join-Path $destinationDir $name) -TimeoutSeconds 30}
  if(!(Get-NetTCPConnection -LocalPort 5082 -State Listen -ErrorAction SilentlyContinue)){Start-MediaHost|Out-Null}
  Write-Warning "Update failed; original MediaHost was retained or restored. Backup: $backup"
  throw $updateError
 }
} finally {if($locked){$mutex.ReleaseMutex()};$mutex.Dispose();foreach($key in $old.Keys){[Environment]::SetEnvironmentVariable($key,$old[$key],'Process')}}
