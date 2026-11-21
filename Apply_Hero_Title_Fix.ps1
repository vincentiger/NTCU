param([string]$Root = 'C:\NTCUTrainingWeb')
$ErrorActionPreference = 'Stop'
try {
    $www = Join-Path $Root 'wwwroot'
    $htmlPath = Join-Path $www 'index.html'
    $cssPath = Join-Path $www 'css\hero-title-no-frame.css'
    $sourceCss = Join-Path $PSScriptRoot 'hero-title-no-frame.css'
    if (!(Test-Path -LiteralPath $htmlPath)) { throw "Missing index.html: $htmlPath" }
    if (!(Test-Path -LiteralPath $sourceCss)) { throw "Missing CSS: $sourceCss" }
    $stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
    Copy-Item -LiteralPath $htmlPath -Destination "$htmlPath.before_title_fix_$stamp.bak"
    Copy-Item -LiteralPath $sourceCss -Destination $cssPath -Force
    $content = [System.IO.File]::ReadAllText($htmlPath, [System.Text.Encoding]::UTF8)
    # Remove any previous version of this specific stylesheet and insert only once.
    $content = [regex]::Replace($content, '<link\b[^>]*href=["''][^"'']*hero-title-no-frame\.css[^"'']*["''][^>]*>\s*', '', 'IgnoreCase')
    $entry = '<link rel="stylesheet" href="/css/hero-title-no-frame.css?v=' + $stamp + '">' 
    if ($content -notmatch '(?i)</head\s*>') { throw 'Unable to locate closing head element.' }
    $content = [regex]::Replace($content, '(?i)</head\s*>', $entry + "`r`n</head>", 1)
    [System.IO.File]::WriteAllText($htmlPath, $content, (New-Object System.Text.UTF8Encoding($false)))
    Write-Host "SUCCESS: Patched $htmlPath"
    Write-Host "SUCCESS: Added $cssPath"
    Write-Host 'Existing app.js, calendar, backend, database, and AI assistant are unchanged.'
} catch {
    Write-Host ('INSTALL ERROR: ' + $_.Exception.Message)
    exit 1
}
