param([switch]$CheckOnly)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$source=[IO.Path]::GetFullPath((Join-Path $root 'var/media'))
$destination=[IO.Path]::GetFullPath((Join-Path $root 'videos/course'))
$marker=Join-Path $root 'var/course-media-migrated.json'
if(Test-Path -LiteralPath $marker){Write-Output "Already migrated: $destination";return}
$files=@(Get-ChildItem -LiteralPath $source -File -Recurse)
if(@(Get-ChildItem -LiteralPath $source -Recurse -Force|Where-Object {$_.Attributes -band [IO.FileAttributes]::ReparsePoint}).Count){throw 'Source contains reparse points; migration stopped.'}
foreach($path in @($source,$destination)){
 if(!$path.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Storage path is outside the project.'}
 if((Test-Path -LiteralPath $path) -and ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Storage root must not be a reparse point.'}
}
if((Test-Path -LiteralPath $destination) -and @(Get-ChildItem -LiteralPath $destination -Recurse -Force|Where-Object {$_.Attributes -band [IO.FileAttributes]::ReparsePoint}).Count){throw 'Destination contains reparse points; migration stopped.'}
if($CheckOnly){[pscustomobject]@{Source=$source;Destination=$destination;Files=$files.Count;Bytes=($files|Measure-Object Length -Sum).Sum;Action='Read-only; source retained, destination existing files preserved'};return}
$principal=New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if(!$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
 $log=Join-Path $root ('var/media-migration-'+[Guid]::NewGuid().ToString('N')+'.log')
 $command="try { & '$($PSCommandPath.Replace("'","''"))' *> '$($log.Replace("'","''"))'; exit 0 } catch { `$_ | Out-String | Add-Content -LiteralPath '$($log.Replace("'","''"))'; exit 1 }"
 $encoded=[Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
 Write-Output 'Please accept Windows UAC to stop and restart the three project services for migration.'
 $p=Start-Process -FilePath (Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe') -Verb RunAs -WindowStyle Hidden -ArgumentList @('-NoProfile','-EncodedCommand',$encoded) -Wait -PassThru
 if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log|Write-Output}
 if($p.ExitCode -ne 0){throw "Migration failed; see $log"};return
}
$mutex=New-Object System.Threading.Mutex($false,'Local\NTCU-LMS-AutoStart')
$locked=$false;$stopped=$false
try{
 $locked=$mutex.WaitOne(0);if(!$locked){throw 'Another start/update is running.'}
 $records=@(Get-Content (Join-Path $root 'var/processes.json') -Raw|ConvertFrom-Json)
 if($records.Count -ne 3){throw 'Expected Web, MediaHost and Worker records.'}
 $expected=@{web='NTCUTrainingWeb';media='NTCU.MediaHost';worker='NTCU.Worker'}
 $processes=@()
 foreach($r in $records){
  if(!$expected.ContainsKey($r.Name)){throw 'Unexpected process record.'}
  $dll=Join-Path $root ('src\'+$expected[$r.Name]+'\bin\Debug\net10.0\'+$expected[$r.Name]+'.dll')
  if([IO.Path]::GetFullPath($r.Dll) -ne $dll){throw 'Unexpected process DLL.'}
  $p=Get-CimInstance Win32_Process -Filter "ProcessId=$($r.Id)"
  if($p){if(!$p.CommandLine -or $p.CommandLine.IndexOf($dll,[StringComparison]::OrdinalIgnoreCase) -lt 0){throw 'Cannot verify process identity.'};$processes+=$p}
 }
 if(@($records.Name|Select-Object -Unique).Count -ne 3){throw 'Duplicate service names.'}
 foreach($port in @(5081,5082)){
  $listeners=@(Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue)
  if(@($listeners|Where-Object {$_.OwningProcess -notin $records.Id}).Count){throw 'Port belongs to an unexpected process.'}
 }
 $stopped=$true
 foreach($p in $processes){Stop-Process -Id $p.ProcessId;Wait-Process -Id $p.ProcessId -ErrorAction SilentlyContinue}
 $manifest=@()
 New-Item -ItemType Directory -Path $destination -Force|Out-Null
 foreach($file in Get-ChildItem -LiteralPath $source -File -Recurse){
  $relative=$file.FullName.Substring($source.Length+1)
  $target=[IO.Path]::GetFullPath((Join-Path $destination $relative))
  if(!$target.StartsWith($destination+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Invalid target path.'}
  $parent=Split-Path $target
  while($parent.Length -ge $destination.Length){if((Test-Path -LiteralPath $parent) -and ((Get-Item -LiteralPath $parent).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Target contains reparse point.'};$parent=Split-Path $parent}
  $hash=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
  if(Test-Path -LiteralPath $target){if((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $hash){throw "Existing destination file differs; not overwritten: $target"}}
  else{New-Item -ItemType Directory -Path (Split-Path $target) -Force|Out-Null;Copy-Item -LiteralPath $file.FullName -Destination $target}
  if((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $hash){throw "Checksum mismatch: $relative"}
  $manifest+=@{Path=$relative;Length=$file.Length;SHA256=$hash}
 }
 $manifestPath=Join-Path $root ('var/course-media-manifest-'+(Get-Date -Format yyyyMMdd-HHmmss)+'.json')
 ConvertTo-Json -InputObject $manifest -Depth 4|Set-Content -LiteralPath $manifestPath -Encoding UTF8
 @{Root=$destination;Source=$source;Manifest=$manifestPath;MigratedUtc=[DateTime]::UtcNow.ToString('o')}|ConvertTo-Json|Set-Content -LiteralPath $marker -Encoding UTF8
 Write-Output "Verified $($manifest.Count) files. New storage: $destination. Old source retained as migration baseline."
}finally{
 if($locked){$mutex.ReleaseMutex()};$mutex.Dispose()
 if($stopped){
  $shell=Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'
  & $shell -NoProfile -File (Join-Path $PSScriptRoot 'ensure-started.ps1')
  if($LASTEXITCODE -ne 0){throw 'Service restart needs attention; inspect var/autostart.log. Verified files and storage marker were retained.'}
 }
}
