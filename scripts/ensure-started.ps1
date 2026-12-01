param([int]$Attempts=12,[int]$RetrySeconds=15)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'use-dotnet10.ps1')
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
. (Join-Path $PSScriptRoot 'course-media-storage.ps1')
. (Join-Path $PSScriptRoot 'check-runtime-version.ps1')
Assert-NoOtherRuntimeVersion -Root $root
$runtime=Join-Path $root 'var'
New-Item -ItemType Directory -Force -Path $runtime | Out-Null
$log=Join-Path $runtime 'autostart.log'
function Write-StartupLog([string]$Message){Add-Content -LiteralPath $log -Encoding UTF8 -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss')+' '+$Message)}
$mutex=New-Object System.Threading.Mutex($false,'Local\NTCU-LMS-AutoStart')
$locked=$false
try {
 $locked=$mutex.WaitOne(0)
 if(-not $locked){exit 0}
 $env:ASPNETCORE_ENVIRONMENT='Development';$env:DOTNET_ENVIRONMENT='Development'
 $env:Media__StorageRoot=Get-CourseMediaRoot -Root $root
 $env:Media__PublicBaseUrl='http://localhost:5082';$env:Media__WebOrigin='http://localhost:5081'
 $dotnet=(Get-Command dotnet).Source
 if(-not(Test-Path -LiteralPath $dotnet)){throw 'dotnet runtime was not found.'}
 $definitions=@(
  @{Name='web';Project='NTCUTrainingWeb';Dll='NTCUTrainingWeb.dll';Port=5081},
  @{Name='media';Project='NTCU.MediaHost';Dll='NTCU.MediaHost.dll';Port=5082},
  @{Name='worker';Project='NTCU.Worker';Dll='NTCU.Worker.dll';Port=0}
 )
 Write-StartupLog 'Checking Web, MediaHost and Worker.'
 for($attempt=1;$attempt -le $Attempts;$attempt++){
  try{
   $sql=Get-Service -Name 'MSSQL$MSSQLSERVER01'
   if($sql.Status -ne 'Running'){throw 'Waiting for SQL Server MSSQLSERVER01.'}
   $records=@()
   foreach($d in $definitions){
    $directory=Join-Path $root ('src\'+$d.Project)
    $dll=Join-Path $directory ('bin\Debug\net10.0\'+$d.Dll)
    if(-not(Test-Path -LiteralPath $dll)){throw "Missing build: $dll"}
    $running=@(Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'" | Where-Object {$_.CommandLine -and $_.CommandLine.IndexOf($dll,[StringComparison]::OrdinalIgnoreCase) -ge 0})
    if($running.Count -gt 1){throw "Multiple $($d.Name) processes found; leaving them untouched."}
    if($running.Count -eq 0){
     if($d.Port -and (Get-NetTCPConnection -LocalPort $d.Port -State Listen -ErrorAction SilentlyContinue)){throw "Port $($d.Port) is occupied by another process; leaving it untouched."}
     $arguments='"'+$dll+'"';if($d.Port){$arguments+=' --urls http://localhost:'+$d.Port}
     $process=Start-Process -FilePath $dotnet -ArgumentList $arguments -WorkingDirectory $directory -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $runtime "$($d.Name).stdout.log") -RedirectStandardError (Join-Path $runtime "$($d.Name).stderr.log")
     $processId=$process.Id
     Write-StartupLog "Started $($d.Name), PID $processId."
    }else{$processId=$running[0].ProcessId}
    $records+=@{Id=$processId;Name=$d.Name;Dll=$dll}
   }
   $records | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $runtime 'processes.json') -Encoding UTF8
   Start-Sleep -Seconds 2
   $web=Invoke-RestMethod 'http://localhost:5081/health' -TimeoutSec 5 -UseBasicParsing
   $media=Invoke-RestMethod 'http://localhost:5082/health' -TimeoutSec 5 -UseBasicParsing
   $worker=$records | Where-Object {$_.Name -eq 'worker'}
   if(-not(Get-Process -Id $worker.Id -ErrorAction SilentlyContinue)){throw 'Worker exited; check worker.stderr.log.'}
   if($web.status -ne 'ok' -or $media.service -ne 'media'){throw 'Unexpected health response.'}
   Write-StartupLog 'Ready: Web 5081, MediaHost 5082, Worker running.'
   exit 0
  }catch{
   Write-StartupLog "Attempt $attempt failed: $($_.Exception.Message)"
   if($attempt -eq $Attempts){throw}
   Start-Sleep -Seconds $RetrySeconds
  }
 }
}catch{Write-StartupLog "Startup failed: $($_.Exception.Message)";exit 1}
finally{if($locked){$mutex.ReleaseMutex()};$mutex.Dispose()}
