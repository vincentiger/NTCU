param([string]$Email)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'use-dotnet10.ps1')
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if(-not $Email){$Email=Read-Host '管理員 Email'}
$password=Read-Host '設定密碼（至少 12 字元）' -AsSecureString
$oldEmail=$env:NTCU_SETUP_EMAIL;$oldPassword=$env:NTCU_SETUP_PASSWORD;$oldEnvironment=$env:ASPNETCORE_ENVIRONMENT
Push-Location (Join-Path $root 'src\NTCUTrainingWeb')
try {
 $env:NTCU_SETUP_EMAIL=$Email
 $env:NTCU_SETUP_PASSWORD=[Net.NetworkCredential]::new('',$password).Password
 $env:ASPNETCORE_ENVIRONMENT='Development'
 & dotnet run --no-launch-profile -- --create-admin true
 if($LASTEXITCODE -ne 0){throw 'Account setup failed'}
}finally{$env:NTCU_SETUP_EMAIL=$oldEmail;$env:NTCU_SETUP_PASSWORD=$oldPassword;$env:ASPNETCORE_ENVIRONMENT=$oldEnvironment;Pop-Location}
