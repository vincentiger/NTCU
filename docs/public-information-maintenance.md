# 公開資訊頁與頁尾維護

- 共用頁尾與三個資訊頁由 `Build_PublicInformation.ps1` 產生；修改此檔後執行 `powershell -File .\Build_PublicInformation.ps1`，會同步更新前台 index.html 與 information/*.html。
- ASP.NET 路由：/sitemap、/accessibility、/privacy、/sitemap.xml，由 PublicInformation.cs 註冊。後台路由與權限未修改。
- 正式部署請設定 Site:PublicBaseUrl（環境變數 Site__PublicBaseUrl）為實際 HTTPS 網站網址；未設定時 XML 使用請求來源，供本機預覽。
- 新增後端路由需要重啟網站。可執行既有 Restart_NTCUTrainingWeb.bat。

## 本次驗證
- 獨立目錄建置：0 警告、0 錯誤。
- 測試服務 http://localhost:5081：三個 HTML 頁、XML 與 10 個公開連結均 HTTP 200。
- XML 排除 mine、profile、progress、survey、admin 與 certificate。
- 未登入 /admin/ 仍導向 /admin/login.html。
- 320px 網站地圖與頁尾單欄，無整頁水平溢出。
- Enter 啟動回到頁首後焦點回到 page-top；頁尾聯絡連結成功開啟對應頁。

## 正式上線前需確認
- 承辦窗口、電話、電子郵件、維護單位與障礙回報管道。
- 隱私政策、蒐集依據、資料必要性、保存期限、委外與 AI 服務設定、個資權利受理程序。
- 全站鍵盤及螢幕報讀人工測試，行事曆與彈窗焦點、表單錯誤、對比與縮放重排、所有影片字幕與下載文件替代格式。
- 目前僅宣告 AA 設計目標，未取得或展示官方標章。

本次自動重啟被政策審查阻擋，原 5080 程序未停止；新路由在 5081 驗證服務可查看，5080 必須手動重啟才能啟用。
