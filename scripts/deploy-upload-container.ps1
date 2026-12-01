# Manual deployment entry point. Run only when ready to briefly restart Web 5081.
$ErrorActionPreference='Stop'
throw 'Historical .NET 8 hotfix script is retired. Publish the complete .NET 10 applications; do not copy .NET 8 DLLs into .NET 10.'
$root='D:\NTCU-LMS'
. (Join-Path $PSScriptRoot 'deployment-files.ps1')
$target=Join-Path $root 'src\NTCUTrainingWeb\bin\Debug\net8.0'
$release=Join-Path $root 'var\upload-container-release\bin\NTCUTrainingWeb\debug'
$dll=Join-Path $target 'NTCUTrainingWeb.dll'
$names=@('NTCUTrainingWeb.dll','NTCUTrainingWeb.pdb','NTCU.Core.dll','NTCU.Core.pdb')
foreach($name in $names){if(-not(Test-Path -LiteralPath (Join-Path $release $name))){throw "Missing release: $name"}}
$processes=@(Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'" | Where-Object {$_.CommandLine -and $_.CommandLine.Contains($dll)})
if($processes.Count -ne 1){throw 'Expected exactly one matching production Web process.'}
$webPid=$processes[0].ProcessId
$listener=Get-NetTCPConnection -LocalPort 5081 -State Listen | Select-Object -First 1
if($listener.OwningProcess -ne $webPid){throw 'Port 5081 belongs to a different process.'}
$backup=Join-Path $root ('var\backups\upload-deploy-'+(Get-Date -Format yyyyMMdd-HHmmss))
New-Item -ItemType Directory -Path $backup | Out-Null
foreach($name in $names){Copy-Item -LiteralPath (Join-Path $target $name) -Destination $backup}
Stop-Process -Id $webPid
if(Get-Process -Id $webPid -ErrorAction SilentlyContinue){Wait-Process -Id $webPid -Timeout 30 -ErrorAction Stop}
function Start-Web {
 $env:ASPNETCORE_ENVIRONMENT='Development';$env:DOTNET_ENVIRONMENT='Development'
 $env:Media__StorageRoot=Join-Path $root 'var\media'
 $env:Media__PublicBaseUrl='http://localhost:5082';$env:Media__WebOrigin='http://localhost:5081'
 Start-Process -FilePath (Get-Command dotnet).Source -ArgumentList @($dll,'--urls','http://localhost:5081') -WorkingDirectory (Join-Path $root 'src\NTCUTrainingWeb') -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $root 'var\web.stdout.log') -RedirectStandardError (Join-Path $root 'var\web.stderr.log')
}
try {
 foreach($name in $names){Copy-DeploymentFile -Source (Join-Path $release $name) -Destination (Join-Path $target $name)}
 $newWeb=Start-Web
 $healthy=$false
 for($i=0;$i -lt 30;$i++){
  try{if((Invoke-RestMethod 'http://localhost:5081/health' -TimeoutSec 2).status -eq 'ok'){$healthy=$true;break}}catch{}
  Start-Sleep -Milliseconds 500
 }
 if(-not $healthy){throw 'Web did not become healthy.'}
}catch{
 if($newWeb -and -not $newWeb.HasExited){Stop-Process -Id $newWeb.Id;Wait-Process -Id $newWeb.Id -ErrorAction SilentlyContinue}
 foreach($name in $names){Copy-DeploymentFile -Source (Join-Path $backup $name) -Destination (Join-Path $target $name)}
 $restored=Start-Web
 $records=Get-Content (Join-Path $root 'var\processes.json') -Raw | ConvertFrom-Json
 ($records | Where-Object Name -eq web).Id=$restored.Id
 $records | ConvertTo-Json | Set-Content (Join-Path $root 'var\processes.json')
 throw
}
$records=Get-Content (Join-Path $root 'var\processes.json') -Raw | ConvertFrom-Json
($records | Where-Object Name -eq web).Id=$newWeb.Id
$records | ConvertTo-Json | Set-Content (Join-Path $root 'var\processes.json')
Write-Host 'Upload container fix deployed to http://localhost:5081'
Write-Host "Backup: $backup"
