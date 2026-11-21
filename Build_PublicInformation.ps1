$ErrorActionPreference = 'Stop'
$webRoot = Join-Path $PSScriptRoot 'wwwroot'
$footer = @'
<footer class="site-footer" aria-label="網站頁尾">
 <div class="wrap footer-columns">
  <section aria-labelledby="footer-platform"><h2 id="footer-platform">原住民族教育師資研習平台</h2><p>國立臺中教育大學<br>原住民族教育線上研習</p><p>串連文化理解、專業研習與數位學習。</p></section>
  <nav aria-labelledby="footer-services"><h3 id="footer-services">網站服務</h3><ul><li><a href="/">首頁</a></li><li><a href="/?help=news">公告資訊</a></li><li><a href="/?help=courses">選課專區</a></li><li><a href="/?help=assistant">AI 助理</a></li></ul></nav>
  <nav aria-labelledby="footer-learning"><h3 id="footer-learning">學習支援</h3><ul><li><a href="/?help=mine">我的課程</a></li><li><a href="/?help=progress">學習數據</a></li><li><a href="/?help=faq">常見問答</a></li><li><a href="/?help=downloads">下載專區</a></li></ul></nav>
  <nav aria-labelledby="footer-information"><h3 id="footer-information">網站資訊</h3><ul><li><a href="/sitemap">網站地圖</a></li><li><a href="/accessibility">無障礙使用說明</a></li><li><a href="/privacy">隱私權與個資保護政策</a></li><li><a href="/?help=contact">聯絡我們</a></li></ul></nav>
 </div>
 <div class="wrap"><div class="footer-bottom"><p class="footer-status">無障礙網頁 AA 等級設計目標</p><p>本網站尚未宣稱取得無障礙標章，相關檢測與人工驗收待完成。</p><p>承辦窗口、服務電話、電子郵件與維護單位資訊：待承辦單位確認公布。</p><p>© 國立臺中教育大學｜原住民族教育師資研習平台</p><div class="footer-top-link"><a href="#page-top" data-back-to-top>回到頁首 ↑</a></div></div></div>
</footer>
'@
$pages = @{
 'sitemap' = @{
  Title='網站導覽與無障礙服務'
  Content=@'
<p class="service-intro">請選擇要前往的服務項目，也可以使用鍵盤 Tab 鍵依序操作，按 Enter 開啟服務。</p>
<nav class="service-directory" aria-label="主要服務入口">
<a class="service-option" href="/?help=courses"><span><strong>選課專區</strong><small>查詢與報名研習課程</small></span><span aria-hidden="true">→</span></a>
<a class="service-option" href="/?help=mine"><span><strong>我的課程</strong><small>繼續研習與查看進度</small></span><span aria-hidden="true">→</span></a>
<a class="service-option" href="/?help=progress"><span><strong>學習數據</strong><small>查詢觀看時數與成果</small></span><span aria-hidden="true">→</span></a>
<a class="service-option" href="/?help=progress"><span><strong>研習證明</strong><small>查詢完成資格、查看及列印證明</small></span><span aria-hidden="true">→</span></a>
<a class="service-option" href="/?help=assistant"><span><strong>AI 助理</strong><small>網站問答與教材檢索</small></span><span aria-hidden="true">→</span></a>
<a class="service-option" href="/?help=faq"><span><strong>常見問答</strong><small>網站操作與問題解答</small></span><span aria-hidden="true">→</span></a>
<a class="service-option" href="/?help=downloads"><span><strong>下載專區</strong><small>教材與相關文件</small></span><span aria-hidden="true">→</span></a>
<a class="service-option" href="/?help=contact"><span><strong>聯絡我們</strong><small>取得服務協助</small></span><span aria-hidden="true">→</span></a>
</nav>
<section class="accessibility-service" aria-labelledby="accessibility-service-title"><h2 id="accessibility-service-title">無障礙使用說明</h2><p>提供鍵盤操作方式、網站導覽、影片字幕使用說明，以及無障礙問題回報資訊。</p><a href="/accessibility">閱讀無障礙使用說明 →</a></section>
<p class="information-notice">此導覽頁與主網站共用相同功能，並非另設功能受限的「無障礙版」。個人服務在正式使用時須登入；展示模式資料並非正式學習紀錄。研習證明由「學習數據與研習證明」查詢，符合條件後可開啟證明並透過列印另存 PDF。</p>
<h2>完整網站地圖</h2>
<div class="information-grid">
<section><h2>公開資訊與服務</h2><ul class="information-links"><li><a href="/">首頁</a></li><li><a href="/?help=news">公告資訊與搜尋</a></li><li><a href="/?help=courses">選課專區與課程資訊</a></li><li><a href="/?help=faq">常見問答</a></li><li><a href="/?help=downloads">下載專區（部分文件有資格限制）</a></li><li><a href="/?help=assistant">AI 助理</a></li><li><a href="/?help=contact">與我們聯絡</a></li></ul></section>
<section><h2>會員與個人學習</h2><p>個人資料及研習紀錄須經身分驗證。</p><ul class="information-links"><li><a href="/?help=login">會員登入</a></li><li><a href="/?help=register">註冊帳號</a></li><li><a href="/?help=forgot">忘記密碼</a></li><li><a href="/?help=mine">我的課程</a></li><li><a href="/?help=progress">學習數據與研習成果</a></li><li><a href="/?help=survey">滿意度問卷</a></li><li><a href="/?help=profile">個人資料</a></li></ul></section>
<section><h2>網站資訊</h2><ul class="information-links"><li><a href="/sitemap" aria-current="page">網站地圖（本頁）</a></li><li><a href="/accessibility">無障礙使用說明</a></li><li><a href="/privacy">隱私權與個人資料保護政策</a></li><li><a href="/sitemap.xml">XML 網站地圖</a></li></ul><p>XML 網站地圖僅提供公開資訊網址，不列會員資料、個人課程或管理後台。</p></section>
</div>
'@
 }
 'accessibility' = @{
  Title='無障礙使用說明'
  Content=@'
<p class="information-notice">本平台以無障礙 AA 等級為設計目標，目前尚未宣稱通過完整驗證或取得官方標章。本說明不等同於符合性認證。</p>
<section><h2>網站導覽與頁面結構</h2><p>頁面依序提供頁首、主要導覽、主要內容與共用頁尾。可使用頁首的「跳至主要內容」略過重複導覽，也可由<a href="/sitemap">網站地圖</a>尋找公開資訊與會員功能。當前導覽項目會提供所在頁面標示。</p></section>
<section><h2>鍵盤操作方式</h2><ul><li>按 Tab 移至下一個連結或控制項；Shift + Tab 返回上一個。焦點以外框顯示。</li><li>連結按 Enter 開啟；按鈕可按 Enter 或空白鍵操作。原生選單可使用方向鍵選擇。</li><li>手機版選單可使用「開啟選單／關閉選單」按鈕；Esc 可收合選單。</li><li>課程行事曆可逐項移至月份控制及課程按鈕，按 Enter 開啟介紹。彈窗可按 Esc 或「關閉」離開；焦點管理仍列為正式人工驗收項目。</li><li>AI 助理可由按鈕開啟與關閉；語音提供開關，文字問答不依賴語音。</li><li>頁尾「回到頁首」會將鍵盤焦點移回頁首。</li></ul></section>
<section><h2>顯示與影片</h2><p>可使用瀏覽器縮放功能調整文字與頁面大小；手機版資訊頁與頁尾以單欄呈現。啟用作業系統「減少動態效果」時，首頁標題不播放淡入動畫。</p><p>影片使用瀏覽器播放控制。字幕、逐字稿及必要的視覺內容替代說明須逐門教材檢查與補齊；目前不保證所有影片均已提供。若教材無法使用，請向承辦窗口反映所需的替代格式。</p></section>
<section><h2>已知限制與驗收狀態</h2><ul><li>選課行事曆、課程介紹彈窗、測驗、影片播放器與 AI 助理，仍須以鍵盤及實際螢幕報讀軟體逐項人工測試。</li><li>所有頁面的色彩對比、放大重排、表單錯誤提示及下載文件可及性，需完成正式稽核；新增頁面的檢查不代表全站已符合 AA。</li><li>瀏覽器可用語音不同，無法保證指定配音；平台提供文字內容。</li></ul></section>
<section><h2>障礙回報</h2><p>請至<a href="/?help=contact">聯絡我們</a>查看承辦資訊。目前正式電話及電子郵件尚待承辦單位確認，障礙回報專用管道尚未啟用，正式上線前必須補齊。</p><p>回報時建議提供頁面網址、操作步驟、瀏覽器與輔助工具名稱、遇到的問題及希望取得的替代格式；請勿附上密碼或完整身分證字號。</p></section>
<section><h2>參考規範</h2><p><a href="https://accessibility.moda.gov.tw/">數位發展部無障礙網路空間服務網</a> · <a href="https://www.w3.org/WAI/WCAG22/quickref/">W3C WCAG 檢核參考</a>。正式驗收應依申請時適用的規範辦理。</p></section>
'@
 }
 'privacy' = @{
  Title='隱私權與個人資料保護政策'
  Content=@'
<p class="information-notice">政策草案，待承辦單位核定。本頁說明目前平台功能可能涉及的資料處理；正式蒐集告知、法律依據、保存期限及聯絡窗口須完成確認後公布，不應將此草案視為已核定政策。</p>
<section><h2>適用範圍</h2><p>本說明適用於原住民族教育師資研習平台的帳號、選課及學習服務。外部連結由各網站依其政策處理資料。</p></section>
<section><h2>資料類別與用途</h2><ul><li>帳號與教師資料：註冊表單包含姓名、身分證字號、縣市、服務單位、教師類別、電子郵件與密碼，用於帳號作業及研習資格管理。身分證字號等欄位的必要性與蒐集依據須由承辦單位確認。</li><li>研習紀錄：選課、影片有效觀看時數、測驗作答與成績、完成狀態及問卷回饋，用於研習流程、成果查詢與服務管理。</li><li>服務操作：為維持登入、安全防護與操作狀態，平台使用必要的 Cookie 及瀏覽器儲存空間；展示模式亦可能在裝置儲存操作資料。</li><li>AI 助理：問題文字用於查詢網站資料；請勿輸入身分證字號、密碼及不必要的個人資訊。是否涉及外部服務、紀錄保存與委外處理，須依正式部署設定另行確認及告知。</li></ul></section>
<section><h2>利用範圍與資料保護</h2><p>正式政策須列明蒐集機關、目的與依據、利用期間、地區、對象及方式，以及不提供資料的影響。存取應依職務與權限控管；管理後台與前台登入分離。不得將個人課程、會員資料或後台網址列入公開 XML 網站地圖。</p></section>
<section><h2>保存、刪除及權利申請</h2><p>各類資料與備份的保存期限、到期處理方式，以及查詢、閱覽、複製、補充更正、停止處理利用或刪除等申請程序，均待承辦單位依適用規定核定。此頁未設定或承諾尚未核准的期限。</p><p>正式受理窗口與驗證程序將於<a href="/?help=contact">聯絡我們</a>公布。目前尚未啟用專用個資權利申請管道，正式上線前必須補齊。</p></section>
<section><h2>政策版本與待確認事項</h2><p>草案更新日期：2026 年 11 月 21 日。正式發布日期及生效日期待核定。</p><ul><li>承辦單位、個資聯絡窗口與網站維護單位。</li><li>各項資料的蒐集依據、必要性、保存期限及委外服務清單。</li><li>權利申請流程、事故通報及政策修訂公告方式。</li></ul></section>
'@
 }
}
$outputDir=Join-Path $webRoot 'information'
New-Item -ItemType Directory -Force $outputDir | Out-Null
foreach($slug in $pages.Keys){
 $page=$pages[$slug]
 $navigation=@('sitemap','accessibility','privacy') | ForEach-Object { $current=if($_ -eq $slug){' aria-current="page"'}else{''}; '<a href="/'+$_+'"'+$current+'>'+$pages[$_].Title+'</a>' }
 $html=@"
<!doctype html><html lang="zh-Hant"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>$($page.Title)｜原住民族教育師資研習平台</title><link rel="stylesheet" href="/css/site.css"><link rel="stylesheet" href="/css/public-information.css?v=20261121-services2"><script defer src="/js/public-information.js?v=20261121-1"></script></head><body>
<a class="skip" href="#main">跳至主要內容</a>
<header class="public-header" id="page-top" tabindex="-1"><div class="wrap"><a href="/" aria-label="返回首頁"><img src="/images/ntcu-cis2.png?v=20261121-restored" width="467" height="99" alt="國立臺中教育大學"></a><nav aria-label="網站資訊導覽">$($navigation -join '')</nav></div></header>
<main id="main" tabindex="-1" class="wrap information-page"><h1>$($page.Title)</h1>$($page.Content)</main>
$footer
</body></html>
"@
 [IO.File]::WriteAllText((Join-Path $outputDir ($slug+'.html')),$html)
}
$indexPath=Join-Path $webRoot 'index.html'
$index=[IO.File]::ReadAllText($indexPath)
$index=[regex]::Replace($index,'(?s)<footer\b.*?</footer>',$footer)
if(-not $index.Contains('public-information.css')){$index=$index.Replace('</head>','<link rel="stylesheet" href="/css/public-information.css?v=20261121-services2"><script defer src="/js/public-information.js?v=20261121-1"></script></head>')}
$index=$index.Replace('<header class="header">','<header class="header" id="page-top" tabindex="-1">')
[IO.File]::WriteAllText($indexPath,$index)
