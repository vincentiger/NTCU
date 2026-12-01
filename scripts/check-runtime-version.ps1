function Assert-NoOtherRuntimeVersion {
 param([string]$Root)
 $running=@(Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'")
 foreach($project in @('NTCUTrainingWeb','NTCU.MediaHost','NTCU.Worker')){
  $prefix=Join-Path $Root ('src\'+$project+'\bin\')
  $expected=Join-Path $prefix ('Debug\net10.0\'+$project+'.dll')
  foreach($p in $running){
   if($p.CommandLine -and $p.CommandLine.IndexOf($prefix,[StringComparison]::OrdinalIgnoreCase) -ge 0 -and $p.CommandLine.IndexOf($expected,[StringComparison]::OrdinalIgnoreCase) -lt 0){
    throw "An older or different $project process is still running (PID $($p.ProcessId)). Stop it safely before starting .NET 10; no process was stopped automatically."
   }
  }
 }
}
