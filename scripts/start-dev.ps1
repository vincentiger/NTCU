param([int]$Port = 5081)
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\src\NTCUTrainingWeb'))
$previousEnvironment = $env:ASPNETCORE_ENVIRONMENT
Push-Location -LiteralPath $projectRoot
try {
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    & dotnet run --project (Join-Path $projectRoot 'NTCUTrainingWeb.csproj') --no-launch-profile -- --urls "http://localhost:$Port"
    if ($LASTEXITCODE -ne 0) { throw "dotnet run failed: $LASTEXITCODE" }
}
finally {
    $env:ASPNETCORE_ENVIRONMENT = $previousEnvironment
    Pop-Location
}
