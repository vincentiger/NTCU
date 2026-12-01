param([string]$BaseUrl='http://localhost:5081')
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$credential=Get-Content -LiteralPath (Join-Path $root 'var\initial-admin.json') -Raw | ConvertFrom-Json
$session=New-Object Microsoft.PowerShell.Commands.WebRequestSession
$state=Invoke-RestMethod "$BaseUrl/api/admin/auth/session" -WebSession $session
$headers=@{'X-CSRF-TOKEN'=$state.csrf}
$null=Invoke-RestMethod "$BaseUrl/api/admin/auth/login" -Method Post -WebSession $session -Headers $headers -ContentType 'application/json' -Body (@{email=$credential.email;password=$credential.password}|ConvertTo-Json)
$credential=$null
$state=Invoke-RestMethod "$BaseUrl/api/admin/auth/session" -WebSession $session
$headers=@{'X-CSRF-TOKEN'=$state.csrf}
$course=Invoke-RestMethod "$BaseUrl/api/pipeline/courses" -Method Post -WebSession $session -Headers $headers -ContentType 'application/json' -Body (@{name='六層流程驗證課程';category='開發驗證';description='系統驗證用短片，非正式研習教材。'}|ConvertTo-Json)
$processes=Get-Content (Join-Path $root 'var\processes.json') -Raw|ConvertFrom-Json
$worker=$processes|Where-Object Name -eq worker
$running=Get-CimInstance Win32_Process -Filter "ProcessId = $($worker.Id)"
if(-not $running.CommandLine.Contains($worker.Dll)){throw 'Worker identity mismatch'}
Stop-Process -Id $worker.Id
$upload=Invoke-RestMethod "$BaseUrl/api/pipeline/courses/$($course.id)/media" -Method Post -WebSession $session -Headers $headers -Form @{file=Get-Item (Join-Path $root 'src\NTCUTrainingWeb\wwwroot\media\sample_training.mp4')}
$list=Invoke-RestMethod "$BaseUrl/api/pipeline/courses" -WebSession $session
$queued=$list|Where-Object id -eq $course.id
if($queued.media.state -ne 'Queued'){throw 'Job did not persist as Queued with worker stopped'}
& (Join-Path $root 'scripts\stop-dev.ps1')
& (Join-Path $root 'scripts\start-dev.ps1') -NoBuild
$ready=$false
for($i=0;$i -lt 60;$i++){
 $list=Invoke-RestMethod "$BaseUrl/api/pipeline/courses" -WebSession $session
 $current=$list|Where-Object id -eq $course.id
 if($current.media.state -eq 'Ready'){$ready=$true;break}
 if($current.media.state -eq 'Failed'){throw "Conversion failed: $($current.media.error)"}
 Start-Sleep -Milliseconds 500
}
if(-not $ready){throw 'Conversion timed out'}
$grant=Invoke-RestMethod "$BaseUrl/api/pipeline/courses/$($course.id)/playback" -Method Post -WebSession $session -Headers $headers -ContentType 'application/json' -Body '{}'
$manifest=Invoke-WebRequest $grant.url
$manifestText=if($manifest.Content -is [byte[]]){[Text.Encoding]::UTF8.GetString($manifest.Content)}else{[string]$manifest.Content}
if($manifestText -notmatch '360p.m3u8\?token=' -or $manifestText -notmatch '720p.m3u8\?token='){throw 'Protected renditions missing'}
$anonymous=Invoke-WebRequest ($grant.url -split '\?')[0] -SkipHttpErrorCheck
if($anonymous.StatusCode -ne 401){throw 'Unprotected media is accessible'}
& ffmpeg -nostdin -hide_banner -loglevel error -i $grant.url -t 1 -f null - 2> (Join-Path $root 'artifacts\playback-decode.log')
if($LASTEXITCODE -ne 0){throw 'HLS decode failed'}
$audit=Invoke-RestMethod "$BaseUrl/api/pipeline/audit" -WebSession $session
foreach($action in @('course.created','media.uploaded','media.processing','media.ready','media.authorized')){
 if(-not($audit|Where-Object {$_.courseId -eq $course.id -and $_.action -eq $action})){throw "Missing audit: $action"}
}
$null=Invoke-RestMethod "$BaseUrl/api/admin/auth/logout" -Method Post -WebSession $session -Headers $headers -ContentType 'application/json' -Body '{}'
$revoked=Invoke-WebRequest $grant.url -SkipHttpErrorCheck
if($revoked.StatusCode -ne 401){throw 'Logout did not revoke playback'}
[pscustomobject]@{CourseId=$course.id;MediaId=$upload.id;State=$current.media.state;DurationSeconds=$current.durationSeconds;QueueSurvivedRestart=$true;HlsDecoded=$true;AnonymousDenied=$true;LogoutRevoked=$true;AuditVerified=$true;CompletedUtc=[DateTime]::UtcNow.ToString('o')} | ConvertTo-Json | Set-Content (Join-Path $root 'artifacts\pipeline-e2e-result.json')
Get-Content (Join-Path $root 'artifacts\pipeline-e2e-result.json')
