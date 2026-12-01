# 資料庫遷移

001-initial-course-media.sql 為本批 EF Core SQL Server 初始 migration 的 idempotent 腳本，對應 src/NTCU.Core/Migrations。
已在新開發 DB NTCU_LMS_DevMedia_20261124 驗證；非原 53 表草案，不可直接套用舊或正式資料庫。
新 Web 啟動預設呼叫 Database.MigrateAsync；測試才使用隔離 SQLite EnsureCreated。
詳見 README.md 與 docs/implementation/verification.md。

### 005 課程管理 B02–B07

`005-course-management.sql` 含 CourseManagementB02B07、WatchCreditBudget 兩個 EF 遷移的冪等腳本。更新前先備份；保留既有影片關聯至預設章節，並為已符合舊門檻的選課保存核定時數快照。詳見 docs/implementation/course-management-b02-b07.md。
