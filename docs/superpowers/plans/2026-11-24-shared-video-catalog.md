# 課程與共用影片教材 Implementation Plan

> Use superpowers:executing-plans; 使用者已確認三種課程型態、影片共用並要求實作。

**Goal:** 在現有 Acorn 後台分開管理課程與影片，保留舊資料及轉碼流程。
**Architecture:** Course + VideoMaterial + CourseVideo 多對多；MediaJob 可屬於獨立教材，PlaybackGrant 綁定選用課程。原課程媒體保留相容路徑，資料移轉建立教材與關聯。
**Tech Stack:** ASP.NET Core 8 / EF Core 8 / SQL Server / Acorn / HLS。
**Spec:** 本對話確認的中油參考表單及三種課程型態複選、同影片跨課程共用。

## Global Constraints
- 僅改 D:\NTCU-LMS；舊工作區保留；保留目前帳號、課程與媒體檔。
- 登入與超級管理員核准不變；沿用 Acorn shell。
- 課程與影片均為管理員草稿；這批不開放學員課程上架，管理預覽不寫學習進度。
- 媒體上傳維持 256 MiB；封面限 PNG/JPEG，教材附件限 PDF，最大 10 MiB，受驗證端點下載。
- 課程管理員可編輯自己的課程、教材；超級管理員可管理全部。共用限可存取教材。

## Review Focus
- 多課程引用同片，解除關聯後舊播放 token 失效。
- 非擁有者與匿名帳號不可修改、取得影片與附件。
- 舊課程媒體移轉不遺失，轉碼中任務仍能完成。
- 重複編號、非法型態、日期逆序不能寫入。
- 編輯表單保存三種型態、日期、小數時數及影片順序。

## Tasks
- [x] 1. 先新增整合測試；建立 metadata、關聯與 EF migration（含舊資料 backfill）。
- [x] 2. 實作課程/影片 CRUD、關聯與檔案端點；沿用 CSRF、所有權、操作稽核。
- [x] 3. 串接獨立媒體 upload/Worker/HLS 授權；驗證共用及解除關聯。
- [x] 4. Acorn 課程/教材獨立列表與完整表單、附件、選片、進度/預覽。
- [x] 5. 執行 dotnet test、node UI tests、SQL migration、瀏覽器確認並重啟背景服務。

## Ledger
- 起始：現有資料庫 3 筆示範課程及管理員帳號，全部保留；工作分支 feature/course-media-login 有既有未提交變更，不重設、不混合提交。
- Ruling: 學員端發布與多影片學習進度不在本批後台表單範圍；保留草稿狀態，不將管理員預覽當完課紀錄。

- 完成驗證：dotnet test Release 20/20、node UI 9/9、Debug build 0 warnings/errors；SQL migration 後 3 courses/3 videos/2 members 保留，Web/MediaHost/Worker 均運行。
- Review: 已修正 metadata detached Update 覆蓋 worker 的併發問題、legacy playback stale pointer，並加入 regression tests；SQLite APPLY 查詢已改為批次資料讀取。
