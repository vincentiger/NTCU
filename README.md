# NTCU LMS — 課程影音流程開發版

主要工作區：D:\NTCU-LMS。語言 C# / ASP.NET Core .NET 8。沿用現有前台、Acorn 模板及 V13 側欄。

## 開啟與登入

1. PowerShell 執行 `& 'D:\NTCU-LMS\scripts\start-dev.ps1'`，啟動 Web、Worker、MediaHost 三個程序。
2. 開啟 http://localhost:5081/admin-acorn-ecommerce/Dashboard.html。
3. 本機超級管理者登入帳號為 `admin`、密碼為使用者指定的暫定密碼 `admin`（Email 別名仍為 `admin@ntcu.local`）。本機設定保存在 `D:\NTCU-LMS\var\initial-admin.json`，不納入 Git。不要把此檔放進公開網站或傳送給其他人。
4. 若需另外建立管理員，執行 `scripts/setup-admin.ps1`；會互動詢問 Email 與密碼，不會覆寫既有帳號。
5. 停止本工作區服務：`scripts/stop-dev.ps1`。只處理紀錄中的本專案程序，不停止舊網站。

登入表單位於既有後台主內容區；未登入時側欄停用，登入後原地啟用，登出後原地回到表單。舊登入網址會導向後台。忘記密碼使用郵件重設通知；尚未設定郵件時會提示聯絡管理員。

## 本批可操作流程

登入 → Acorn 課程管理 → 建立課程 → 上傳 MP4/MOV/WebM（最大 256 MiB）→ 等待轉碼 → 授權預覽。

- 課程先建立為草稿；管理員可預覽，尚未提供學員正式選課播放。
- FFmpeg 由獨立 Worker 執行，產生 360p/720p HLS。原片及分段存放於 var/media，不在 wwwroot。
- Worker 任務存放資料庫，失敗最多自動嘗試 3 次，之後可手動重試。租約失效可接手；輸出按租約隔離。
- 播放分段由 http://localhost:5082 直接提供；15 分鐘授權、檔案範圍限制、過期及登出撤銷。
- 「角色與稽核」提供超級管理者審核帳號註冊，並顯示最近 200 筆真實操作紀錄。核准時選擇課程管理員、講師、稽核人員或行政承辦；退回須填寫原因。完整角色維護畫面尚未提供。
- 其他側欄入口保留，清楚標示尚未串接，沒有以假數字充當正式結果。

## 後台帳號註冊

登入區點「註冊帳號」，填姓名、Email、10～128 字元密碼及確認密碼。申請先為待核准，超級管理者核准後才可使用 Email 登入。審核狀態、角色及異動稽核存放資料庫；信箱驗證與人工核准分開。公開註冊不能取得超級管理者角色。本批按後台工作人員註冊實作，未擴展學員報名審核。

admin 別名與暫定密碼只在這次明確設定時更新，啟動服務不會再次重設密碼。

超級管理者可從側欄「說明」閱讀六層架構與簡報展示順序，或下載 Markdown。來源為 `docs/architecture/six-layers.md`；文件嵌入 Web 組件，更新後需重新建置。閱讀與下載均檢查超級管理者角色。

## 六層對應與目錄

| 層 | 實作位置 |
|---|---|
| L1 UI | src/NTCUTrainingWeb/wwwroot，既有 Acorn shell 加入 ntcu-pipeline.js/css |
| L2 API | src/NTCUTrainingWeb/Pipeline，登入、課程、上傳、授權及稽核 API |
| L3 Data | src/NTCU.Core，TrainingDb、EF migrations、課程/任務/授權/稽核 |
| L4 Media | src/NTCU.MediaHost，獨立 HTTP 程序核對授權並傳送 HLS |
| L5 Worker | src/NTCU.Worker，租約認領、FFmpeg、心跳、重試 |
| L6 Governance | API 權限、CSRF、登入限流、稽核、測試及工作區基準 |

- tests/NTCU.Pipeline.Tests：整合與併發邊界測試。
- database/drafts：原始 53 表草案，未執行。
- database/migrations/001-initial-course-media.sql：本批模型的初始 migration 腳本。
- docs/reference：原開發計畫與 UI 交接。
- docs/baseline：搬移前不可覆蓋的 SHA-256 基準。
- docs/implementation：這批修改及驗證結果。
- artifacts：測試、建置及發布輸出。
- var：本機密碼、媒體與程序日誌，不納入 Git。

## 資料庫與啟動界線

本機設定為 `.\MSSQLSERVER01` 的全新 `NTCU_LMS_DevMedia_20261124`，使用 Windows 整合驗證。
實際 SQL Server 為 17.x，資料庫 compatibility_level 160；未宣稱已在 SQL Server 2022 引擎驗收。
本批資料模型為 13 張表（不含 migration history），不是原 53 張草案的正式完整實作。
新網站啟動會套用本批 EF migration；不得把目前設定直接改指向舊 DB 或正式 DB。
舊 App_Data、原資料庫、原金鑰、D:\NTCUTrainingWeb 與 C:\NTCUTrainingWeb 未搬入或修改。
現有 App_Data 存新開發站的登入金鑰及管理員角色資料，不是原站複本。

## 驗證

    dotnet test D:\NTCU-LMS\tests\NTCU.Pipeline.Tests
    & 'D:\NTCU-LMS\scripts\verify-pipeline.ps1'

第二個命令會在新開發資料庫建立驗證課程、暫停本專案 Worker、上傳測試短片，重啟三服務並驗證 HLS 及登出撤銷。每次執行都保留一筆驗證課程與稽核證據。
首次搬移的 scripts/verify-ui-baseline.ps1 現在會列出刻意修改的 3 個 UI 檔，這是預期結果；不可覆寫原始基準。修改清單見 docs/implementation/ui-changes.json。

## 尚未完成的正式交付要求

完整五角色/課程指派、學員授權播放、大檔分塊續傳、字幕、正式發佈流程、跨主機儲存與 TLS、最小權限 SQL 帳號、稽核防竄改/保留政策、備份還原及 500 人壓測，均不在本批已驗收宣稱內。
本機 HTTP 僅供 localhost 開發展示，未部署正式環境。

## 第三方元件

HLS 播放器採本機固定版本 hls.js 1.7.4，附 Apache-2.0 LICENSE： https://github.com/video-dev/hls.js 。
轉碼使用已安裝 FFmpeg：https://ffmpeg.org/ffmpeg-formats.html#hls-2 。正式部署前仍需審核採用的 FFmpeg 發行版本及授權。

## 2026-11-24 課程及共用教材管理

- 沿用 Acorn 介面；課程支援面授、直播、線上錄影複選與日期/時數/講師等資料；影音教材獨立建檔、上傳、背景轉碼，可被多課程選用並排序。
- 封面 PNG/JPEG、教材附件 PDF，單檔 10 MiB；影片單檔 256 MiB。
- 本批為後台草稿管理與管理員預覽，學員端發布、學習進度與完課判斷尚未串接。
- Schema migration：`database/migrations/003-shared-video-catalog.sql`，包含舊課程影片回填與關聯授權代次。
- 操作方式與現況：`docs/architecture/six-layers.md`，超級管理者可於「說明」查看。

## 2026-11-25 課程管理 B02–B07

課程管理整合基本資料、章節影片、通過條件與進度、題庫四頁籤。操作與實作文件：[課程管理 B02–B07](docs/implementation/course-management-b02-b07.md)。超級管理者的「說明」同步包含功能與六層架構對應。

## 2026-11-27 Windows 登入自動啟動

已建立 `NTCU-LMS-AutoStart` 工作排程，登入 Windows 後在背景啟動 Web、MediaHost、Worker，包含 SQL Server 等待、失敗重試及防止重複啟動。操作與驗證範圍見 [Windows 自動啟動](docs/implementation/windows-autostart.md)。
