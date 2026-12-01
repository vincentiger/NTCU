# 自動化測試

執行 `dotnet test D:\NTCU-LMS\tests\NTCU.Pipeline.Tests`。
目前 9 項測試涵蓋登入、CSRF、權限、課程、上傳、Worker 租約/重試與真實 FFmpeg HLS 播放授權。
測試使用獨立暫存 SQLite 資料庫，不寫入開發 SQL Server。實際 SQL Server 與三程序驗證使用 scripts/verify-pipeline.ps1，會保留驗證課程。
