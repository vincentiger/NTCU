# NTCU LMS｜SQL Server 2022 Schema 設計草案 v0.1

- 日期：2026-11-24
- 狀態：**DRAFT / 未核定 / 不得執行於既有 DB 或正式環境**
- 來源：`NTCU_LMS_後台完整開發計畫_六層架構_v1.2_20261124.md`；`方象國際_服務建議書(1).pdf`（第 26–50 頁，尤重第 32–45、50 頁）；後台需求表 B01–B16。
- 交付：`NTCU_LMS_SQLServer2022_Schema_DRAFT_v0.1.sql`（純 CREATE DDL，用於**新空白資料庫**內的架構審閱）。

## 1. 設計原則

1. 遵守六層分離架構：資料層儲存正式學習、考試與稽核證據；媒體層只存檔案索引與 HLS manifest 參照，不將影片本體放 SQL。
2. 沿用服務建議書指定 SQL Server 2022。應用後端 ASP.NET Core／C# 的契約合規與公司 Python 策略另以 `D-TECH-01` 決定，**本次不決定技術替換**。
3. 紀錄優先：課程／題庫／規則用版本；考試保留各次作答與快照；觀看保留原始心跳及後端驗證區間；時數人工修正另記錄不覆蓋原始紀錄。
4. 正式研習時數不等於前端影片播放秒數。第一版僅實作 **LEARN-01 個人觀看**；共同觀看、實體教室僅保留候選 ERD，不建立正式資料表。
5. 研習證明「即時下載」與「完成次日 Email」獨立建模；寄送需冪等與重試。
6. 所有時間一律 UTC `datetime2(3)`；展示／隔日寄送依經校方核定的時區（臺灣預設 Asia/Taipei）換算，不能直接以 UTC 日期代表臺灣隔日。
7. 全部採明確外鍵，**不使用 ON DELETE CASCADE**。軟刪、匿名化、實體刪除應經核可及受控程序執行。
8. SQL CHECK／UNIQUE／FOREIGN KEY 僅保障局部一致性；跨表資格、同課程範圍、有效時數聯集、角色授權、稽核防竄改仍需 Service/DB 權限/交易與測試。

## 2. 實體領域（共 53 張 CREATE TABLE）

| SQL Schema | 表格 | 支援需求 |
|---|---|---|
| `identity_core`（8） | Users、UserProfiles、AuthTokens、Roles、Permissions、RolePermissions、UserRoles、CourseRoleScopes | B08、M03、M09；五種角色、Email 驗證、課程範圍授權 |
| `catalog`（9） | Courses、CourseVersions、CourseSections、MediaAssets、MediaVariants、SubtitleTracks、SectionMedia、CourseMaterials、CoursePassingRules | B02–B06、M02；課程／章節／字幕／HLS／通過條件 |
| `study`（7） | Enrollments、EnrollmentEvents、ViewingSessions、HeartbeatEvents、ValidatedViewingIntervals、ViewingAdjustments、CourseProgress | B09–B10、M05；選課、個人有效秒數、人工更正 |
| `assessment`（8） | QuestionBanks、Questions、QuestionVersions、Exams、ExamRules、ExamAttempts、AttemptQuestions、AttemptAnswers | B07、B12、M04；題庫、版本、抽題、考次、交卷冪等 |
| `certification`（4） | CompletionEvaluations、Certificates、CertificateEvents、CertificateEmailJobs | B11、B13；雙門檻核可與次日寄信 |
| `content_core`（3） | Announcements、FAQs、Downloads | B15–B16、M07；公告、FAQ、下載區 |
| `operations`（5） | BackgroundJobs、MediaUploadSessions、MediaUploadChunks、ReportJobs、MailOutbox | 影音分塊、Worker、Excel 匯出、郵件通知 |
| `governance`（9） | AuditEvents、ExportEvents、DeletionRequests、DeletionApprovals、DeletionExecutionEvents、DataRetentionPolicies、SystemSettings、BackupRuns、SecurityEvents | B01、B14、M08–M09；刪除、稽核、設定、備份 |

> 表數已按 SQL 檔中的 `CREATE TABLE` 語句核對：8＋9＋7＋8＋4＋3＋5＋9＝53。正式版仍應以 SQL Server 系統目錄自動產生 schema inventory。

## 3. 主要 ERD 關係（文字）

```text
Users ──1:1── UserProfiles
  ├──1:N── AuthTokens
  ├──N:M── Roles ──N:M── Permissions
  └──1:N── Enrollments ──N:1── Courses ──1:N── CourseVersions
                 │                                ├──1:N── CoursePassingRules
                 │                                └──1:N── QuestionBanks / Exams
                 ├──1:N── ViewingSessions ──1:N── HeartbeatEvents
                 │                  └────────1:N── ValidatedViewingIntervals
                 ├──1:N── ExamAttempts ──1:N── AttemptQuestions ──1:0..1── AttemptAnswers
                 ├──1:1── CourseProgress
                 └──1:N── CompletionEvaluations ──1:0..1── Certificates
                                                          ├──1:N── CertificateEvents
                                                          └──1:N── CertificateEmailJobs
CourseVersions ──1:N── CourseSections ──N:M── MediaAssets
MediaAssets ──1:N── MediaVariants / SubtitleTracks
```

- `QuestionVersions` 為題目不可覆蓋版本；`AttemptQuestions` 保存該次試卷文本／選項／答對依據快照，交卷後歷史不可因題庫更改而重算。
- `ValidatedViewingIntervals` 保存「已確認區間」，**同一人對同一影片的去重聯集**仍需交易性計算；只對該表 `SUM(EndSecond-StartSecond)` 會在重疊與跨 session 時多算。
- `CourseProgress` 僅為衍生快取；權威依據是有效區間、調整紀錄、考次及規則版本。採計規則尚未簽核時，`SelectedScore` 和 `ScorePolicyVersionId` 可以為 NULL。
- `CompletionEvaluations` 留存認定當時的門檻、有效秒數、分數來源；不可在之後門檻變更時默默改寫已發證歷史。

## 4. 後台需求與 Schema 對照

| 需求 | SQL 表（核心） | 實作時注意 |
|---|---|---|
| B01 網站設定 | governance.SystemSettings / AuditEvents | 系統設定變更要留前後差異 |
| B02–B05 課程、章節、影片簡介及連結 | catalog.Courses / CourseVersions / CourseSections / MediaAssets / SectionMedia / MediaVariants / SubtitleTracks | HLS 實際影片檔應在物件儲存／媒體服務 |
| B06 課程通過條件 | catalog.CoursePassingRules / study.CourseProgress / certification.CompletionEvaluations | 門檻版本、即時學員累計時數與分數 |
| B07 題庫 | assessment.QuestionBanks / Questions / QuestionVersions | 已使用版本只封存不覆寫 |
| B08 學員 | identity_core.Users / UserProfiles / AuthTokens | `D-PII-01` 個資決議前不設身分證明文欄位 |
| B09 選課 | study.Enrollments / EnrollmentEvents | 同課程重複報名／取消重報 |
| B10 觀看時數 | study.ViewingSessions / HeartbeatEvents / ValidatedViewingIntervals / ViewingAdjustments | 防重、斷線、管理員更正循跡 |
| B11 認證 | certification.CompletionEvaluations / Certificates / CertificateEvents | 發證、撤銷、歷史版本 |
| B12 考試歷程 | assessment.Exams / ExamRules / ExamAttempts / AttemptQuestions / AttemptAnswers | request_id 冪等、作答快照 |
| B13 證明 Email | certification.CertificateEmailJobs / operations.MailOutbox | 臺灣隔日、寄送失敗重試、防重 |
| B14 MOOCs Excel | study.CourseProgress / assessment.ExamAttempts / certification.Certificates / operations.ReportJobs / governance.ExportEvents | 正式欄位模板 `D-EXPORT-01` 未核定 |
| B15 公告下載 | content_core.Announcements / Downloads | 上架／下架與附件安全 |
| B16 FAQ | content_core.FAQs | 問答 CRUD / 排序 / 匯出 |
| M10 滿意度問卷 | **不包含在 DDL** | `D-SURVEY-01` 確認後另行設計 migration |
| LEARN-02/03 共同觀看／教室 | **不包含在 DDL** | `D-LEARN-01` 書面採納後才建立 migration |

## 5. 決策項目與 Schema Freeze 阻擋

| 決策 | 目前設計 | 決策通過後再補 |
|---|---|---|
| D-TECH-01 C# 合規 | SQL DDL 與程式語言分離 | 遷移工具、資料存取架構及部署方式 |
| D-PII-01 身分證必要性 | **未建任何 ID 號欄位** | 若必要：受控加密欄位、金鑰輪替、最小化查重 token／遮蔽及刪除流程 |
| D-EXAM-01 成績採計 | `ExamRules.ScoreSelectionPolicy NULL`、考次全部保留 | 採計規則版本與同分、重考、補考、成績百分制／配分政策 |
| D-DELETE-01 刪除政策 | 無 CASCADE，刪除事件另存 | 真正的保留期限、FK 解除、匿名化、匯出與備份恢復補償計畫 |
| D-EXPORT-01 MOOCs | ReportJobs 模板版本可空 | 校方正式 Excel 欄位、來源規則、歷史去重 |
| D-SURVEY-01 問卷 | UI 候選、DDL 不建表 | 匿名／實名與題型、問卷版本、資格、答卷隔離 |
| D-LEARN-01 共同／教室研習 | **不建表** | LearningEvents、EventParticipants、AttendanceIntervals、EventPlaybackSessions、EventEvidence、LearningCreditLedger、LearningApprovals |

## 6. 核心工程風險（審查時必修，不可把草案直接部署）

1. **刪除 FK：**`DeletionRequests.SubjectUserId`、`AuditEvents.ActorUserId`、學習歷程等仍引用 Users；實體刪除前需規劃依法留存的最小紀錄、關聯解除及刪除補償，不能直接 `DELETE Users`。`DeletionExecutionEvents` 特別不含 SubjectUserId FK。
2. **Audit 不等於不可竄改：**`AuditEvents` 表本身不是 append-only 安全保證。需用資料庫權限隔離、限制 UPDATE/DELETE、外部稽核收集或具防竄改證據的機制，並處理 PII 快照遮蔽與到期刪除。
3. **觀看反作弊：**防重計時不能只靠 DB CHECK；須由服務驗證心跳時間、進度前進合理性、重播／跳轉、跨分頁、播放器事件及重疊區間，再做秒數聯集。
4. **跨表一致性：**Draft 外鍵尚未保證 `ViewingSessions.MediaId` 必屬該課、`ExamAttempts.ExamRuleId` 必屬同 Exam、`CompletionEvaluations.PassingRuleId` 必屬 Enrollment 對應課程，須在正式版增加複合 FK 或受交易保障的服務驗證和測試。
5. **發證唯一性：**目前 `Certificates.EvaluationId` 唯一，但同 Enrollment 可能有多次 PASS Evaluation。需明確定義有效證明唯一、補發、撤銷、重發與編號規則，採交易與 filtered index／適當唯一鍵實現。
6. **課程版次：**`SectionMedia` 以版本下章節關聯。轉換舊課程時應建立正式快照與發布後不可原地修改規則。
7. **重複註冊：**Email active-only unique index 只是暫行；Email 大小寫、正規化、刪除後重註冊與帳號找回需書面定義。
8. **權限：**RBAC 表不能取代資料列安全與 API scope checks。管理員的學員名冊、講師指派及稽核僅檢視權限須測試。
9. **Worker：**`BackgroundJobs` 的鎖租約與郵件 outbox 仍需實作原子認領、逾時接手、去重與 poison queue；寄信狀態與證明 Job 應交易性一致。
10. **時間與效能：**隔日證明以臺灣時區計算；500 人觀看心跳需索引／保留策略與負載測試驗證。
11. **加密：**SQL 中 `PasswordHash` 只允許存符合業界標準的單向、加鹽密碼雜湊；不得明文或可逆加密。答案快照需受權限控管，不能洩漏至學員 API。
12. **SQL 遷移：**此檔為新 DB schema 草案，非安全、可重跑的 migration。正式工作需增加 schema version、部署回滾、備份驗證、交易與測試資料腳本。

## 7. 建議 Codex 下一步（只准唯讀 + 空 DB 驗證）

1. 確認工作機器與路徑，唯讀盤點現有程式與資料庫，避免覆蓋 UI。
2. 用隔離的 SQL Server 2022 **全新空白測試 DB** 執行 DDL 語法檢查，不得對既有 DB 執行。
3. 列出 53 張表、外鍵、唯一鍵、索引、check 與全部外鍵目標；輸出 schema inventory 和 ERD。
4. 用模擬資料驗證 B01–B16、T01–T22 的主要資料閉環及負面情境，補複合 FK、發證唯一、Email 正規化等尚未完成的約束。
5. 產出 `schema_review.md`、`schema_changes.sql`（差異、不可直接上線）、`erd.mmd`、`decisions_pending.md`，待校方核定 D 決策後才凍結並建立正式 migrations。
6. 不提前建立 M10 或多人共同觀看／實體課程資料表。

## 8. 本次交付的範圍與限制

本次為 **Schema 規劃草案，不是正式建置**。未連接用戶的 SQL Server，沒有執行 DDL、沒有寫入測試／正式資料，也沒有證明此 SQL 已在 SQL Server 2022 成功執行。所有來源文件和需求僅用於規劃，與正式契約衝突時，以契約及校方核定內容為準。
