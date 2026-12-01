# Windows 自動啟動（2026-11-27）

網站入口：http://localhost:5081/admin-acorn-ecommerce/Dashboard.html

## 本次處理

檢查時 Web 5081 與 MediaHost 5082 均未監聽，沒有本專案的工作排程或啟動資料夾項目。已恢復 Web、MediaHost、Worker，並建立工作排程 `NTCU-LMS-AutoStart`。

- 觸發條件：使用者 `VINCENT\vince` 登入 Windows；不是尚未登入時就啟動的 Windows 服務。
- 以目前使用者的一般權限執行，不儲存密碼；SQL Server 使用 Windows 整合驗證。
- 執行 `D:\NTCU-LMS\scripts\ensure-started.ps1`，背景隱藏視窗。
- 等待 SQL Server `MSSQL$MSSQLSERVER01` 啟動；每次失敗等待 15 秒，最多 12 次。排程另有失敗重試（每分鐘一次，最多 3 次）。
- 重用現有程序，使用互斥鎖與排程 IgnoreNew 避免重複啟動；遇到其他程序占用連接埠會記錄錯誤，不強制關閉。
- 使用現有 `bin\Debug\net8.0` 建置，不在登入時自動編譯。
- 啟動時檢查 Web、MediaHost 健康端點與 Worker 程序。這不是持續監控服務；登入後若程序異常退出，需重新執行啟動排程。

## 操作與記錄

手動啟動／補啟動：

```powershell
Start-ScheduledTask -TaskName 'NTCU-LMS-AutoStart'
```

檢查排程結果（LastTaskResult 為 0 表示執行成功）：

```powershell
Get-ScheduledTaskInfo -TaskName 'NTCU-LMS-AutoStart'
Get-Content 'D:\NTCU-LMS\var\autostart.log' -Tail 20
```

暫停登入自動啟動：

```powershell
Disable-ScheduledTask -TaskName 'NTCU-LMS-AutoStart'
```

恢復：`Enable-ScheduledTask -TaskName 'NTCU-LMS-AutoStart'`。
停止目前三個程序：`& 'D:\NTCU-LMS\scripts\stop-dev.ps1'`。
程式更新後可使用既有 `start-dev.ps1` 建置與啟動；若程序仍在執行，先停止再建置。

啟動記錄：`var\autostart.log`；各程序輸出：`var\web.stdout.log`、`var\media.stdout.log`、`var\worker.stdout.log`，以及對應的 `.stderr.log`。

## 驗證範圍

已確認指定 Dashboard 回應 HTTP 200、兩個健康端點正常、三個程序均存在。直接執行工作排程並重複觸發，確認成功且未重複建立程序。未實際重新開機或登出測試；下次登入會依排程觸發。
