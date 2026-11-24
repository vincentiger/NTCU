# 2026-11-24 工作區建立紀錄

- 根目錄：D:\NTCU-LMS。
- 程式來源：D:\NTCUTrainingWeb。9 個 C# 檔、csproj 與 appsettings.json 共 11 檔，複本 SHA-256 與來源一致；這 11 檔與 C 槽同名檔也一致。
- Properties/launchSettings.json 原樣保留；新啟動腳本以 --no-launch-profile 指定 5081，避免沿用舊重啟腳本與 5080。
- UI：576 檔原樣複製。來源、新專案與發布包三處的路徑、大小、SHA-256 均符合建立前基準。詳見 ui-verification.json 與 wwwroot-*-sha256.csv。
- SQL 草案從 C:\NTCUTrainingWeb 複製，未執行。
- 原有 App_Data、DB、金鑰、安裝補丁、備份、bin/obj 未帶入新專案。UI 內部備份仍完整保留。
- 舊目錄未執行寫入或搬移操作。
- dotnet build：成功，0 警告、0 錯誤，詳見 build.log。
- dotnet publish：成功，輸出 artifacts/publish，詳見 publish.log。
- scripts/*.ps1：PowerShell 語法解析通過；verify-ui-baseline.ps1 實際執行通過。
- 未啟動網站、未建立新資料庫、未執行 SQL，亦未進行瀏覽器視覺或業務流程驗收。
- 沒有建立 Git 儲存庫或提交；已提供 .gitignore。

## 後續限制

原程式為展示與既有功能混合版本，本次只建立乾淨工作區，不宣稱符合完整 LMS 計畫。
舊 App_Data 的選取、備份與搬遷需另批處理。新站首次啟動會建立獨立 SQLite 展示資料。
既有 UI 必須沿用，逐模組接上正式 API；不要重做整套模板或直接套用舊安裝補丁。
