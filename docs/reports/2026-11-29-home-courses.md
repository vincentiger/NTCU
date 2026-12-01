# 首頁課程與容量狀態預留

筆電原課程 19「11」有上架日期但 Published=false，因此公開 API 不顯示。沒有變更此課程的發佈狀態。

依使用者授權，在筆電 SQL Server 建立展示課程 20–23，代碼 DEMO_HOME_20261129_01–04。全部已發佈、共用影片 6，各自有展示章節與 watch_only 規則；02、04 的 Tag 為「推薦」。日期刻意錯開以驗證排序。資料由 scripts/seed-home-demo.sql 交易建立，重跑不會新增重複課程。這些不是正式研習課程。未變更遠端主機資料。

首頁增加最新／推薦兩個錨點按鈕與區塊。最新由公開 API 按上架日期與 ID 倒序，取前三；推薦依精確標籤「推薦」篩選，展示所有符合的公開課程。仍保留 Published、Archived、上下架日期的公開條件。

導覽下主視覺上方預留影片播放服務狀態，顯示「尚未接入監控」，不虛構流量或名額、不限制登入播放。尚未加入後台監控或播放器內狀態。

預設封面從使用者 C:/ai_erp/frontend/src/assets/img/logo.png 原樣複製為 wwwroot/images/course-default-cover.png。有封面則使用公開 cover API；該端點只提供符合公開條件的課程封面，不開放教材或影片原檔。首頁與共用 courseCard 已套用，不宣稱所有舊版行事曆與試播介面都已改造。

驗證：Web 建置成功（0 警告／0 錯誤）、JS 語法通過、首頁 DOM 測試 2 項通過（最新三筆、推薦篩選、封面與空狀態）。5081 既有 API 已回傳四筆測試資料，預設封面 HTTP 200。未完成瀏覽器視覺驗收與新 cover API 執行驗收。

自動停止／重啟 Web 被工具政策拒絕，未執行。新版 DLL 已建置在 var/home-course-build；目前服務仍使用舊 DLL，缺少推薦與封面欄位及新排序。需由使用者執行 scripts/update-home-web.ps1 才能完整驗收；腳本已做語法檢查，包含程序識別、備份、健康檢查及失敗回復。MediaHost/Worker 不重啟。

更新腳本相容性修正：移除 ConvertFrom-Json 外層陣列包裝，以相容 Windows PowerShell 5.1 的陣列輸出行為；要求唯一 Web 紀錄並將 DLL 路徑標準化。新增 -CheckOnly。Windows PowerShell 5.1 與目前 PowerShell 的唯讀預檢均通過；本次未停止或重啟程序。

更新腳本 DLL 鎖定處理：改用既有 Copy-DeploymentFile，取得獨占存取前不截斷檔案，等待最多 30 秒；與自動啟動共用 mutex；檢查 5081 所屬程序及新版 API hasCover 欄位。隔離暫存檔測試確認鎖定時舊檔未變更、解鎖後複製成功。實際新 Web PID 27684 命令列於目前權限不可見，尚未執行重啟或確認正式更新成功。

2026-11-30 首頁第一張主視覺改為 videos/home-hero.mp4（使用者提供影片原樣複製）。依使用者要求保留聲音；點擊播放按鈕啟動有聲循環播放，可暫停；切換其他輪播時暫停。未播放時沿用 entry-1.jpg。靜態資源已更新於 5081，HTTP Range 206、video/mp4 與首頁 DOM 測試通過。主機未更新。

前端會員登入新增記住我：勾選建立 7 天持久 Cookie；未勾選為 8 小時工作階段票證。AllowRefresh=false，保持期限固定；不儲存明文密碼。2 項整合測試驗證 Cookie expires 及 HttpOnly 通過；Web 建置成功，新 DLL 位於 var/home-course-build，尚待使用者執行 update-home-web.ps1 載入。

2026-11-30 最新狀態請參閱 [今日 Issue 總紀錄](2026-11-30-issues.md)。本文前段的待更新狀態屬歷史紀錄；本日查驗筆電 Web／Core 已與最新套件一致。首頁影片最終不循環播放，結束不開啟技術說明；技術說明改由頁尾連結開啟。
