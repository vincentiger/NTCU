# Prefer the laptop's user-local SDK; other hosts may use their installed .NET 10.
$localSdk=Join-Path $env:USERPROFILE '.dotnet10'
if(Test-Path (Join-Path $localSdk 'dotnet.exe')){
 $env:DOTNET_ROOT=$localSdk
 $env:PATH=$localSdk+';'+$env:PATH
}
$version=& dotnet --version
if($LASTEXITCODE -ne 0 -or $version -notmatch '^10\.'){
 throw 'The project requires the .NET 10 SDK specified by global.json.'
}
