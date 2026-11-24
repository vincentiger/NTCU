# NTCU LMS 開發工作區

本工作區從 D:\NTCUTrainingWeb 建立，舊目錄保持原狀，作為還原基準。
技術為 C# / ASP.NET Core .NET 8；既有 UI 必須沿用。

## 目錄

- src/NTCUTrainingWeb：既有 C# 專案、設定、Properties，以及完整原樣 wwwroot。
- tests：後續自動化測試；目前尚無測試專案。
- database/drafts：SQL Server 2022 schema 草案，尚未執行。
- database/migrations：未來經審查的版本化資料庫遷移。
- docs/reference：原開發計畫、UI 交接及 SQL 設計文件。
- docs/baseline：來源與複本 SHA-256 清單、盤點及驗證結果。
- scripts：本工作區的啟動與 UI 基準校驗腳本。
- artifacts：建置、發布等可重新產生的檔案，不納入版本控制。

## 啟動

在 PowerShell 執行：

    & 'D:\NTCU-LMS\scripts\start-dev.ps1'

預設網址：http://localhost:5081/
Acorn 後台：http://localhost:5081/admin-acorn-ecommerce/Dashboard.html
原後台登入：http://localhost:5081/admin/login.html

啟動腳本會切換至新 Web 專案，使用 Development 環境及 5081 埠。
不停止舊服務、不使用舊 C 槽重啟腳本，也不設定管理員帳號。
管理員設定沿用原程式的 NTCU_ADMIN_EMAIL 機制，需由開發者另行設定。

## 資料界線

這次只整理程式、UI 及文件，不搬移既有 App_Data、資料庫、金鑰或真實學員資料。
原資料留在 D:\NTCUTrainingWeb\App_Data，後續需另做受控遷移。
新專案原 appsettings.json 仍為 SQLite；首次啟動會依既有程式建立自己的
App_Data/training.db 並執行 Seed。這不是原資料庫複本，也不是已建置的 SQL Server 正式系統。
不要將 SQL 草案直接執行於既有資料庫。

## UI 基準

完整 UI 位於 src/NTCUTrainingWeb/wwwroot，包含現有前台、三套後台、圖片、影片及備份檔。
此批不刪除 UI 內的任何檔案。主要後台視覺基準為 admin-acorn-ecommerce/Dashboard.html。
頁面仍含展示資料，搬移不代表功能完成。

校驗原樣基準：

    & 'D:\NTCU-LMS\scripts\verify-ui-baseline.ps1'

未來刻意修改 UI 後，該校驗會指出相對於搬移基準的差異；不應直接覆蓋基準清單。
