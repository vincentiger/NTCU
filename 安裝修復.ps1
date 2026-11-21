param([string]$ProjectDir = 'C:\NTCUTrainingWeb')
$ErrorActionPreference = 'Stop'
try {
    $root = Join-Path $ProjectDir 'wwwroot'
    $index = Join-Path $root 'index.html'
    if (-not (Test-Path -LiteralPath $index)) { throw "找不到首頁 $index" }

    $files = @(
      'css\hero-title-fix.css',
      'css\ai-float.css',
      'js\ai-float.js',
      'images\ai-assistant-icon.webp',
      'images\ai-assistant-icon.png'
    )
    foreach ($rel in $files) {
       $src = Join-Path (Join-Path $PSScriptRoot 'wwwroot') $rel
       $dst = Join-Path $root $rel
       if (-not (Test-Path -LiteralPath $src)) { throw "更新包缺少 $src" }
       New-Item -ItemType Directory -Path (Split-Path -Parent $dst) -Force | Out-Null
       Copy-Item -LiteralPath $src -Destination $dst -Force
    }

    $utf8 = New-Object System.Text.UTF8Encoding($false)
    $html = [System.IO.File]::ReadAllText($index, [System.Text.Encoding]::UTF8)
    $headEnd = $html.IndexOf('</head>', [System.StringComparison]::OrdinalIgnoreCase)
    if ($headEnd -lt 0) { throw '首頁缺少 </head>，已停止修改。' }
    $backup = "$index.bak_$(Get-Date -Format yyyyMMdd_HHmmss)"
    Copy-Item -LiteralPath $index -Destination $backup -Force

    # 避免重複載入；不碰既有 app.js、education-center.css、其他頁面。
    $patterns = @(
      '(?is)<link\b[^>]*href\s*=\s*["'']/?css/hero-title-fix\.css(?:\?[^"'']*)?["''][^>]*>',
      '(?is)<link\b[^>]*href\s*=\s*["'']/?css/ai-float\.css(?:\?[^"'']*)?["''][^>]*>',
      '(?is)<script\b[^>]*src\s*=\s*["'']/?js/ai-float\.js(?:\?[^"'']*)?["''][^>]*>\s*</script>'
    )
    foreach ($pattern in $patterns) { $html = [regex]::Replace($html, $pattern, '') }
    $insert = "`r`n<link rel=`"stylesheet`" href=`"/css/hero-title-fix.css?v=20261120c`">" +
      "`r`n<link rel=`"stylesheet`" href=`"/css/ai-float.css?v=20261120c`">" +
      "`r`n<script defer src=`"/js/ai-float.js?v=20261120c`"></script>`r`n"
    $headEnd = $html.IndexOf('</head>', [System.StringComparison]::OrdinalIgnoreCase)
    $html = $html.Insert($headEnd, $insert)
    [System.IO.File]::WriteAllText($index, $html, $utf8)
    $final = [System.IO.File]::ReadAllText($index,[System.Text.Encoding]::UTF8)
    foreach ($path in @('/css/hero-title-fix.css?v=20261120c', '/css/ai-float.css?v=20261120c', '/js/ai-float.js?v=20261120c')) {
      if (-not $final.Contains($path)) { throw "安裝驗證失敗：缺少 $path" }
    }
    Write-Host '前台 CSS 與 AI 助理安裝完成。' -ForegroundColor Green
    Write-Host "首頁備份：$backup"
    Write-Host '請開啟 http://localhost:5080 後按 Ctrl+F5' -ForegroundColor Cyan
    Write-Host '確認浮動圖示：document.querySelector("#ntcu-floating-assistant")'
} catch {
    Write-Host ("安裝失敗：" + $_.Exception.Message) -ForegroundColor Red
    exit 1
}
