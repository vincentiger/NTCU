param([string]$ProjectDir = 'C:\NTCUTrainingWeb')
$ErrorActionPreference = 'Stop'
try {
    $source = Join-Path $PSScriptRoot 'wwwroot'
    $target = Join-Path $ProjectDir 'wwwroot'
    $index = Join-Path $target 'index.html'
    if (-not (Test-Path -LiteralPath $index)) { throw "找不到首頁：$index" }

    foreach ($rel in @('images\ai-assistant-icon.webp','images\ai-assistant-icon.png','css\ai-float.css','js\ai-float.js')) {
        $dst=Join-Path $target $rel
        $parent=Split-Path -Parent $dst
        if (-not (Test-Path -LiteralPath $parent)) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
        Copy-Item -LiteralPath (Join-Path $source $rel) -Destination $dst -Force
    }

    $utf8=[System.Text.UTF8Encoding]::new($false)
    $html=[System.IO.File]::ReadAllText($index,[System.Text.Encoding]::UTF8)
    if ($html -notmatch '(?i)</head>') { throw 'index.html 缺少 </head>。' }
    $stamp=Get-Date -Format 'yyyyMMdd-HHmmss'
    $backup="$index.bak_before_ai_$stamp"
    Copy-Item -LiteralPath $index -Destination $backup -Force
    # Remove any previous standalone assistant imports (regardless of attribute order, query string, whitespace).
    $html=[regex]::Replace($html,'(?is)<link\b(?=[^>]*\bhref\s*=\s*["'']/?css/ai-float\.css(?:\?[^"'']*)?["''])[^>]*>','')
    $html=[regex]::Replace($html,'(?is)<script\b(?=[^>]*\bsrc\s*=\s*["'']/?js/ai-float\.js(?:\?[^"'']*)?["''])[^>]*>\s*</script>','')
    $inject="`r`n<link rel=`"stylesheet`" href=`"/css/ai-float.css?v=20261120-visible3`">`r`n<script defer src=`"/js/ai-float.js?v=20261120-visible3`"></script>`r`n"
    $html=[regex]::Replace($html,'(?i)</head>', { param($m) $inject+'</head>' }, 1)
    [System.IO.File]::WriteAllText($index,$html,$utf8)

    # Check the exact files and links before reporting success.
    $saved=[System.IO.File]::ReadAllText($index,[System.Text.Encoding]::UTF8)
    if ($saved -notmatch '/js/ai-float\.js\?v=20261120-visible3' -or $saved -notmatch '/css/ai-float\.css\?v=20261120-visible3') {
        throw '安裝驗證未通過：首頁沒有 AI 助理程式連結。'
    }
    Write-Host 'AI 助理掛載完成。' -ForegroundColor Green
    Write-Host ('首頁備份：' + $backup)
    Write-Host '測試網址： http://localhost:5080/js/ai-float.js?v=20261120-visible3'
    Write-Host '測試網址： http://localhost:5080/images/ai-assistant-icon.webp?v=20261120-visible3'
    Write-Host '請重新整理首頁，右下角應顯示機器人按鈕。'
} catch {
    Write-Host ('安裝失敗：' + $_.Exception.Message) -ForegroundColor Red
    exit 1
}
