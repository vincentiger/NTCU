param(
    [Parameter(Mandatory = $true)][string]$WebRoot,
    [switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $WebRoot).Path
$js = Join-Path $root 'admin-acorn-ecommerce/js/ntcu-course-management.js'
$html = Join-Path $root 'admin-acorn-ecommerce/Dashboard.html'
$encoding = New-Object System.Text.UTF8Encoding($false)
$source = [IO.File]::ReadAllText($js)
$page = [IO.File]::ReadAllText($html)
# Match only the observed broken expression; never globally replace /videos/.
$broken = "'/ntcu/api/pipeline/catalog/courses/'+id+'/ntcu/videos/'"
$correct = "'/ntcu/api/pipeline/catalog/courses/'+id+'/videos/'"
$count = [regex]::Matches($source, [regex]::Escape($broken)).Count
if ($count -eq 0 -and $source.Contains($correct)) {
    Write-Output 'Playback route is already corrected. No files changed.'
    return
}
if ($count -ne 1) { throw "Expected exactly one known broken route; found $count. No files changed." }
$pattern = 'js/ntcu-course-management\.js(?:\?[^"\s<>]*)?'
if ([regex]::Matches($page, $pattern).Count -ne 1) {
    throw 'Expected exactly one course script reference in Dashboard.html. No files changed.'
}
$updated = $source.Replace($broken, $correct)
$newPage = [regex]::Replace($page, $pattern, 'js/ntcu-course-management.js?v=20261129-playback-path-fix')
if ($CheckOnly) { Write-Output 'Known broken playback route found; patch and cache refresh validated. No files changed.'; return }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-ffff'
$jsBackup = "$js.$stamp.bak"
$htmlBackup = "$html.$stamp.bak"
Copy-Item -LiteralPath $js -Destination $jsBackup
Copy-Item -LiteralPath $html -Destination $htmlBackup
try {
    [IO.File]::WriteAllText($js, $updated, $encoding)
    [IO.File]::WriteAllText($html, $newPage, $encoding)
    if ([IO.File]::ReadAllText($js) -ne $updated -or [IO.File]::ReadAllText($html) -ne $newPage) { throw 'Readback verification failed.' }
} catch {
    Copy-Item -LiteralPath $jsBackup -Destination $js -Force
    Copy-Item -LiteralPath $htmlBackup -Destination $html -Force
    throw
}
Write-Output "Playback route corrected. Backups: $jsBackup ; $htmlBackup"
Write-Output 'Reload Dashboard with Ctrl+F5. No service restart is required.'
