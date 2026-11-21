param([string]$ProjectDir = 'C:\NTCUTrainingWeb')
$ErrorActionPreference = 'Stop'
try {
    $webroot = Join-Path $ProjectDir 'wwwroot'
    $index = Join-Path $webroot 'index.html'
    if (-not (Test-Path -LiteralPath $index -PathType Leaf)) {
        throw "找不到 $index。請確認網站路徑。"
    }
    $files = @('js\ai-assistant-widget.js', 'css\ai-assistant-widget.css')
    foreach ($relative in $files) {
        $source = Join-Path (Join-Path $PSScriptRoot 'wwwroot') $relative
        $target = Join-Path $webroot $relative
        if (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
            throw "安裝包不完整：$source (請先解壓縮 ZIP)"
        }
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
        Copy-Item -LiteralPath $source -Destination $target -Force
    }
    $icon = Join-Path $webroot 'images\ai-assistant-icon.webp'
    if (-not (Test-Path -LiteralPath $icon -PathType Leaf)) {
        throw "找不到機器人圖片 $icon，請先安裝已提供的 AI 助理圖片。"
    }
    $html = [System.IO.File]::ReadAllText($index, [System.Text.Encoding]::UTF8)
    if ($html -notmatch '(?i)</head>') { throw '無法定位 </head>。停止修改以免破壞首頁。' }
    $backup = "$index.bak_$(Get-Date -Format yyyyMMdd_HHmmss)"
    Copy-Item -LiteralPath $index -Destination $backup -Force

    # Idempotent: remove previous references to both historical names while preserving other site code.
    $patterns = @(
        '(?is)<link\b[^>]*href\s*=\s*["''](?:/)?css/(?:ai-float|ai-assistant-widget)\.css(?:\?[^"'']*)?["''][^>]*>',
        '(?is)<script\b[^>]*src\s*=\s*["''](?:/)?js/(?:ai-float|ai-assistant-widget)\.js(?:\?[^"'']*)?["''][^>]*>\s*</script>'
    )
    foreach ($pattern in $patterns) { $html = [regex]::Replace($html, $pattern, '') }
    $tags = @'
<link rel="stylesheet" href="/css/ai-assistant-widget.css?v=20261120-repair4">
<script defer src="/js/ai-assistant-widget.js?v=20261120-repair4"></script>
'@
    $html = ([regex]::new('(?i)</head>')).Replace($html, ($tags + "`r`n</head>"), 1)
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($index, $html, $utf8NoBom)
    $check = [System.IO.File]::ReadAllText($index,[System.Text.Encoding]::UTF8)
    if ($check -notmatch 'ai-assistant-widget\.js\?v=20261120-repair4' -or $check -notmatch 'ai-assistant-widget\.css\?v=20261120-repair4') {
        throw 'HTML 安裝驗證失敗。'
    }
    Write-Host '修復完成！已補齊 JS、CSS 與首頁引用。' -ForegroundColor Green
    Write-Host "備份：$backup"
    Write-Host '開啟 http://localhost:5080/ 後 Ctrl+F5。' -ForegroundColor Cyan
    Write-Host '在 Console 執行 document.querySelector("#ntcu-floating-assistant") 應不再是 null。'
    exit 0
} catch {
    Write-Host ("安裝失敗：" + $_.Exception.Message) -ForegroundColor Red
    exit 1
}
