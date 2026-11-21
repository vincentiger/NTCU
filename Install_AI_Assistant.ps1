param([string]$ProjectDir = 'C:\NTCUTrainingWeb')
$ErrorActionPreference='Stop'
try {
    $source=Join-Path $PSScriptRoot 'wwwroot'
    $target=Join-Path $ProjectDir 'wwwroot'
    $index=Join-Path $target 'index.html'
    if (-not (Test-Path $index)) { throw "Cannot find $index. Check the project path." }
    foreach ($sub in @('images','css','js')) {
        $dir=Join-Path $target $sub
        if (-not (Test-Path $dir)) { New-Item -Path $dir -ItemType Directory -Force | Out-Null }
    }
    foreach ($rel in @('images\ai-assistant-icon.webp','images\ai-assistant-icon.png','css\ai-float.css','js\ai-float.js')) {
        Copy-Item -LiteralPath (Join-Path $source $rel) -Destination (Join-Path $target $rel) -Force
    }
    $html=[System.IO.File]::ReadAllText($index,[System.Text.Encoding]::UTF8)
    if ($html -notmatch '(?i)</head>') { throw 'index.html does not contain </head>.' }
    $stamp=Get-Date -Format 'yyyyMMddHHmmss'
    $backup="$index.bak_ai_$stamp"
    Copy-Item -LiteralPath $index -Destination $backup -Force
    # Remove older declarations of this standalone assistant before inserting new versioned links.
    $html=[regex]::Replace($html,'(?im)^\s*<link\b[^>]*href="/css/ai-float\.css[^\"]*"[^>]*>\s*','')
    $html=[regex]::Replace($html,'(?im)^\s*<script\b[^>]*src="/js/ai-float\.js[^\"]*"[^>]*>\s*</script>\s*','')
    $links="<link rel=`"stylesheet`" href=`"/css/ai-float.css?v=20261120mascot2`">`r`n<script defer src=`"/js/ai-float.js?v=20261120mascot2`"></script>`r`n"
    $html=$html -replace '(?i)</head>', ($links + '</head>')
    # Use UTF-8 without BOM, preserve all other HTML and existing scripts.
    [System.IO.File]::WriteAllText($index,$html,[System.Text.UTF8Encoding]::new($false))
    Write-Host "Installed. HTML backup: $backup" -ForegroundColor Green
    Write-Host "Original homepage / calendar / RBAC files were not changed."
} catch {
    Write-Host ('INSTALL ERROR: ' + $_.Exception.Message) -ForegroundColor Red
    exit 1
}
