# 本批驗證及限制（2026-11-24）

## 已取得證據
- 功能不存在時 4 項 API 測試失敗，實作後通過。
- 9 項自動化測試全數通過，含真實 FFmpeg 轉碼、HLS manifest/segment、錯誤 token、過期、跨媒體、登出撤銷與登出競態。
- Worker 測試包含單一認領、失效接手、舊租約無法完成、讀取期間被接手不能取得別人的租約、失敗重試上限。
- 獨立審查指出舊清單 API 洩漏新課程範圍、認領後讀取租約競態，均以失敗測試重現並修正。
- 本機 SQL migration 成功，只新增 NTCU_LMS_DevMedia_20261124；compatibility_level=160。
- 真實 Web/Worker/MediaHost 三程序流程通過：關閉 Worker 後上傳 → 重新啟動 → Ready → FFmpeg 解碼受保護 HLS → 核對稽核 → 登出後 401。結果見 artifacts/pipeline-e2e-result.json。
- 原 D:\NTCUTrainingWeb 的 576 個 UI 檔雜湊仍符合原基準；新工作區只改 3 個既有 UI 檔，加上新功能資源。V13 側欄 CSS 未改。
- 透過瀏覽器確認原登入畫面、實際帳密登入成功、跳至 Acorn 管理總覽、課程入口和空狀態。

## 未完成的驗證
- 瀏覽器工具在繼續操作時失去本聊天的本機存取能力，未完成表單上傳點擊、瀏覽器影片播放及桌機/手機完整視覺驗收。
- 獨立 reviewer 在回報上述兩項後因服務使用額度中止；未宣稱完整獨立審查已通過。其後登出競態由主實作者補測修正。
- SQL Server 2022 引擎相容性、正式資安/無障礙/壓測與備份還原，均未驗收。
- 本批具備應用層稽核記錄，尚無正式資料庫防竄改隔離及 retention 策略。

## 回復

舊目錄不受影響，可停止本工作區服務後使用原站啟動方式。
新工作區 Git baseline a50d3c5 保存搬移後基準。回復程式不代表回復資料庫，勿用舊程式直接接新 DB。
本批初始 migration 只適用新 DB；正式資料移轉與可保留資料的 rollback 必須另外設計。不要刪除資料庫作為一般回復手段。
Release solution build: 0 warnings, 0 errors. Published Web/MediaHost/Worker under artifacts/current. Browser verification limitations remain as above.

## 2026-11-24：後台內嵌登入

依使用者示意，登入移入 Acorn Dashboard 主內容區，保留原有側欄。匿名可讀取 UI shell，資料 API 仍需授權。未登入時選單停用且移出鍵盤 Tab 順序；登入、登出與逾時原地切換。Acorn 在響應式斷點重建選單時同步登入狀態。

驗證：.NET 整合測試 10 項通過；Node/jsdom 前端行為測試 3 項通過，涵蓋登入失敗、成功、登出、逾時、忘記密碼及重建選單。Chrome 實際確認已登入選單正常、登出後側欄 disabled，主內容顯示 Email、密碼及忘記密碼；畫面證據 inline-login.png。

郵件尚未設定時，忘記密碼回傳 503 並提示聯絡管理員，不回傳重設連結。尚未實測 SMTP 寄送。

前端驗證命令：`node --test tests/ui/inline-login.test.mjs`（首次需在 tests/ui 執行 npm ci）。

## 2026-11-24：註冊與超級管理者核准

- Dashboard 原版面加入註冊表單。新申請 Pending，只有 system_admin 可核准／退回；核准指定一般工作角色，公開表單無法自選權限。
- Members 新增 LoginName、AdminApprovalStatus、AdminApprovedRole、AdminReviewedBy/Utc/Note；migration AdminRegistrationApproval 已套用本機開發資料庫。EmailVerified 維持信箱驗證語意，人工核准不偽造驗證結果。
- 審核與 PipelineAudit 一起提交，狀態為 concurrency token；重複審核回 409。舊角色指派不能繞過 Pending 或 Rejected。
- 既有超級管理者依使用者指定，一次性配置 admin 登入別名及暫定密碼。開發設定 CLI 限 Development；一般啟動不修改密碼。
- xUnit 15 項通過（包含核准帳號的真實 FFmpeg/HLS 授權與登出撤銷）；Node/jsdom 6 項通過（表單確認密碼、待核准訊息、審核角色、退回必填、一般帳號不可見審核）。
- 瀏覽器實測註冊表單可見、admin 登入成功、超級管理者選單及帳號註冊審核入口可見。表單截圖 registration-form.jpg。
- 獨立程式審查發現舊角色指派端點的大小寫／尾斜線可繞過新 superadmin 檢查，已改為依所需權限執行檢查並補上兩種路徑的回歸測試。
- 測試帳號與核准流程使用隔離 SQLite 測試庫；本機 SQL 執行新增欄位 migration 及既有超級管理者設定，未新增示範申請者。

## 2026-11-24：超級管理者專用六層說明

- 側欄新增「說明」，僅 session.isSuperAdmin 時顯示；一般帳號直接輸入 #help 也不請求文件。
- Markdown 唯一來源：docs/architecture/six-layers.md，含 L1～L6、存放位置、密碼雜湊、五分鐘展示順序與未完成範圍。編入 Web 組件資源，未放入 wwwroot；修改文件後需重新建置。
- /api/admin/help/architecture 與 /architecture.md 都驗證有效登入及真正 system_admin 角色，並標記 Cache-Control: no-store。單有 roles.manage 權限不能讀取。
- 測試：xUnit 16 項、Node/jsdom 7 項通過；建置 0 警告／0 錯誤。包含未登入、非超級管理者、路徑大小寫／尾斜線、Markdown 下載一致性、HTML 跳脫與登出後選單移除。
- 實際瀏覽器確認「說明」選單、六層表格與 Markdown 下載；畫面證據 architecture-help.jpg。三個服務已重新啟動。

## 2026-11-24 shared-video catalog
- Scope: Acorn course/video editors, three course types, ordered many-to-many shared videos, private cover/PDF, durable video jobs and relation-aware admin grants.
- Migrated existing SQL database: Courses 3, Members 2, MediaJobs 3 preserved; VideoMaterials 3 and CourseVideos 3 backfilled; all 3 active jobs Ready.
- COPY_ONLY + CHECKSUM backup before migration: C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER01\MSSQL\Backup\NTCU_before_catalog_20261124_1630.bak.
- Browser: course editor and video editor rendered in existing Acorn shell; migrated video duration 15.083332s, readyState=4, no media error. Screenshots: course-catalog.jpg and video-catalog.jpg.
- Review fixed detached metadata save overwriting worker updates, and legacy course playback following stale media. Attachment download setting can be changed without re-upload. Relation generation prevents late grants surviving detach/re-add.
- Limits: draft/admin preview only; student publication/progress/completion still pending. No deletion endpoint. Video256MiB, PNG/JPEG/PDF10MiB. Backup is SQL-only; retain var/media for recovery. Downgrade after new catalog uploads is not a supported data-preserving rollback; restore backup into separate recovery database and preserve media instead.
- Final verification: dotnet test Release 20/20, UI node tests9/9, Debug build0 warnings/errors, git diff --check clean. Live SQL-backed legacy/course/video lists all return3; help markdown updated; all3 processes running.
