function Copy-DeploymentFile {
 param([Parameter(Mandatory)][string]$Source,[Parameter(Mandatory)][string]$Destination,[int]$TimeoutSeconds=30)
 $timer=[Diagnostics.Stopwatch]::StartNew()
 do {
  $inputFile=$null;$outputFile=$null
  try {
   $inputFile=[IO.File]::OpenRead($Source)
   # Acquire exclusive access before truncating, then retain it for the whole copy.
   $outputFile=[IO.File]::Open($Destination,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::Write,[IO.FileShare]::None)
   $outputFile.SetLength(0)
   $inputFile.CopyTo($outputFile)
   $outputFile.Flush($true)
   return
  }catch [IO.IOException]{
   if($timer.Elapsed.TotalSeconds -ge $TimeoutSeconds){throw "Deployment file remained locked or could not be copied: $Destination. $($_.Exception.Message)"}
  }finally{
   if($outputFile){$outputFile.Dispose()}
   if($inputFile){$inputFile.Dispose()}
  }
  Start-Sleep -Milliseconds 250
 }while($true)
}
