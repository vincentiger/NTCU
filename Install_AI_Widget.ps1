param([string]$ProjectDir = 'C:\NTCUTrainingWeb')
$ErrorActionPreference = 'Stop'
try {
    $src = Join-Path $PSScriptRoot 'wwwroot'
    $dst = Join-Path $ProjectDir 'wwwroot'
    $index = Join-Path $dst 'index.html'
    if (-not (Test-Path -LiteralPath $index -PathType Leaf)) {
        throw "找不到首頁檔案：$index"
    }
    $items = @(
        'js\ai-assistant-widget.js',
        'css\ai-assistant-widget.css',
        'images\ai-assistant-icon.webp',
        'images\ai-assistant-icon.png'
    )
    foreach ($rel in $items) {
        $from = Join-Path $src $rel
        if (-not (Test-Path -LiteralPath $from -PathType Leaf)) {
            throw "安裝包缺少檔案：$from。請完整解壓縮 ZIP。"
        }
    }
    # Important: back up first, then copy only dedicated assistant assets.
    $backup = "$index.bak_AI_$(Get-Date -Format yyyyMMdd_HHmmss)"
    Copy-Item -LiteralPath $index -Destination $backup -Force
    foreach ($rel in $items) {
        $from = Join-Path $src $rel
        $to = Join-Path $dst $rel
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $to) | Out-Null
        # The extracted installer may already be inside the live wwwroot folder.
        # PowerShell Copy-Item cannot copy a file onto itself; skip that file safely.
        $fromFull = [System.IO.Path]::GetFullPath($from).TrimEnd('\')
        $toFull = [System.IO.Path]::GetFullPath($to).TrimEnd('\')
        if ([string]::Equals($fromFull, $toFull, [System.StringComparison]::OrdinalIgnoreCase)) {
            Write-Host ("SKIP already in target: " + $rel)
        } else {
            Copy-Item -LiteralPath $from -Destination $to -Force
            Write-Host ("COPIED: " + $rel)
        }
        if (-not (Test-Path -LiteralPath $to -PathType Leaf)) { throw "Missing installed file: $to" }
    }
    $html = [System.IO.File]::ReadAllText($index, [System.Text.Encoding]::UTF8)
    if ($html -notmatch '(?i)</head>' -or $html -notmatch '(?i)</body>') { throw 'index.html 缺少 head/body 結尾標籤，已停止修改。' }
    # Remove only old floating widget references; do not touch app.js or site styles.
    $patterns = @(
      '(?is)<link\b[^>]*href\s*=\s*["''](?:/)?css/(?:ai-float|ai-assistant-widget)\.css(?:\?[^"'']*)?["''][^>]*>\s*',
      '(?is)<script\b[^>]*src\s*=\s*["''](?:/)?js/(?:ai-float|ai-assistant-widget)\.js(?:\?[^"'']*)?["''][^>]*>\s*</script>\s*'
    )
    foreach ($regex in $patterns) { $html = [regex]::Replace($html, $regex, '') }
    $css = '<link rel="stylesheet" href="/css/ai-assistant-widget.css?v=20261120-ascii6">'
    $js = '<script defer src="/js/ai-assistant-widget.js?v=20261120-ascii6"></script>'
    $html = [regex]::Replace($html, '(?i)</head>', ($css + "`r`n</head>"), 1)
    $html = [regex]::Replace($html, '(?i)</body>', ($js + "`r`n</body>"), 1)
    $encoding = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($index, $html, $encoding)
    $check = [System.IO.File]::ReadAllText($index, [System.Text.Encoding]::UTF8)
    if ($check -notlike '*ai-assistant-widget.js?v=20261120-ascii6*' -or $check -notlike '*ai-assistant-widget.css?v=20261120-ascii6*') {
        throw '安裝後 index.html 引用檢查未通過。'
    }
    Write-Host '安裝成功：已備份首頁、安裝圖片、CSS、JS 並加入載入標籤。' -ForegroundColor Green
    Write-Host "首頁備份：$backup"
    Write-Host '頁面重整後應能查詢 #ntcu-floating-assistant。'
    Write-Host '驗證網址：http://localhost:5080/js/ai-assistant-widget.js?v=20261120-ascii6'
    exit 0
} catch {
    Write-Host ('安裝失敗：' + $_.Exception.Message) -ForegroundColor Red
    exit 1
}
