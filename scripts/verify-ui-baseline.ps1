$ErrorActionPreference = 'Stop'
$workspaceRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$uiRoot = Join-Path $workspaceRoot 'src\NTCUTrainingWeb\wwwroot'
$baseline = @(Import-Csv -LiteralPath (Join-Path $workspaceRoot 'docs\baseline\wwwroot-source-sha256.csv'))
$current = @(Get-ChildItem -LiteralPath $uiRoot -Recurse -File -Force | ForEach-Object {
    [pscustomobject]@{
        RelativePath = $_.FullName.Substring($uiRoot.Length + 1)
        Length = [string]$_.Length
        SHA256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
    }
})
$changes = @(Compare-Object -ReferenceObject $baseline -DifferenceObject $current -Property RelativePath,Length,SHA256)
if ($changes.Count -gt 0) {
    $changes | Format-Table -AutoSize
    throw "UI differs from baseline: $($changes.Count) comparison entries."
}
Write-Output "PASS: $($current.Count) UI files match the original SHA-256 baseline."
