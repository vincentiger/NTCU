# 原住民族教育師資線上研習平台｜ASP.NET Core 8 前台展示系統

本專案依照使用者提供的兩張「前台功能需求表」製作，可在 Windows 10/11 / Windows Server 上以 .NET 8 執行。前台採 Vanilla JavaScript + CSS，伺服器使用 C# Minimal API + Entity Framework Core；預設 SQLite 開箱可用，也支援改成 SQL Server 2022。

## 快速啟動（Windows）

1. 安裝 **.NET 8 SDK**（需能執行 `dotnet --version`）。
2. 解壓縮此檔案，在專案資料夾執行 `start-windows.bat`；或者在 PowerShell 執行：

```powershell
cd NTCUTrainingWeb
dotnet restore
dotnet run --launch-profile NTCUTrainingWeb
```

3. 在 Chrome / Edge 打開 `http://localhost:5080`。
4. 進入「會員註冊」輸入**虛構測試資料**，完成註冊。開發模式且未設定 SMTP 時，頁面會顯示**僅供本機開發**的驗證連結。完成驗證並登入。
5. 進入「選課專區」，選修「原住民族教育入門（互動展示）」；該課內建本機產生的 15 秒展示影片，有效觀看達 10 秒、測驗達 60 分即可產生展示版研習證明。

## 功能對照

| 需求 | 對應實作 |
|---|---|
| 公告區 | 公告列表、查詢公告內容 |
| 會員登入 / 忘記密碼 | 登入與 Cookie 驗證、透過註冊信箱重設密碼 |
| 會員註冊 | 姓名、身分證字號、縣市、服務單位、教師類別、電子郵件、註冊日期；驗證信流程 |
| 會員功能－個人資料 | 查詢、更新縣市 / 服務單位 / 教師類別及異動紀錄 |
| 會員功能－我的課程 | 查看已選修與進度 |
| 會員功能－選課專區 | 課程清單、選修 |
| 會員功能－學習數據 | 每門課有效觀看秒數、最高成績、完成狀態、展示證明 |
| 每門課程累計觀看時數 | 伺服器端觀看工作階段、連續播放增量檢查、已觀看區間合併去重 |
| 查詢上課時數與通過狀態 | 學習數據表 |
| 即時線上考試 | 題庫作答、交卷、即時評分、重複施測及歷次成績儲存 |
| 使用滿意度問卷 | 依課程填答與更新 |
| 問答集 | 可展開式常見問答 |
| 下載區 | 展示版文件下載 |
| 與我們聯絡 | 顯示待機關確認的承辦資訊，不造假真實承辦人聯絡方式 |

## SQL Server 2022 模式

編輯 `appsettings.json`：

```json
{
  "Database": {
    "Provider": "SqlServer",
    "ConnectionString": "Server=localhost;Database=NTCUTraining;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

正式環境使用正式 CA 憑證與最小權限的服務帳號，不建議把正式密碼寫入版控。連線資訊可用環境變數覆寫：

```powershell
$env:Database__Provider='SqlServer'
$env:Database__ConnectionString='Server=...;Database=...;...'
```

本版首次啟動採 `EnsureCreated()` 建立初始資料表。**正式部署應改由 EF Core Migrations / 經審核的 SQL DDL 管理版本**，不可將 `EnsureCreated()` 當成正式環境資料庫升級方案。

## 電子郵件設定

`appsettings.json` 的 `Email` 區塊需填入 Host、Port、EnableSsl、User、Password、From。請使用 Secret Manager 或環境變數存放帳密。

- **Development 且無 SMTP**：只在頁面展示開發用途的驗證與重設連結。
- **Production 且無 SMTP**：停用會員註冊與重設密碼寄信，不會假裝成功。
- **Production 且有 SMTP**：實際寄出驗證信／重設信。

## 資安與驗收界線

- 密碼使用 PBKDF2-SHA256（隨機 Salt）儲存；身分證字號使用 ASP.NET Core Data Protection 加密，金鑰存放在 `App_Data/keys`；部署時須保護該資料夾並另外備份金鑰。
- Cookie 驗證、Anti-forgery CSRF Token、伺服器端會員資料隔離；未認證不能查閱別人學習資料。
- 觀看時數採「順序播放增量」與「已觀看時間區間合併」示範，防止簡單的播放器拖曳快轉及重複區間灌水；**不能宣稱已完全防止進階自動化偽造，正式案需追加完整防弊設計與測試**。
- 附帶的 15 秒影片為本專案自行生成的無版權示範素材，不是正式研習影片。其他課程以尚待教材標示，不假設已有正式內容。
- 研習證明可列印或另存 PDF，但標示為「展示版」，**不是正式核發的研習證明**。
- **尚未完成 500 人同時在線實測**；須按招標文件以正式部署架構、SQL Server 2022、HLS/CDN 與 500 人混合負載壓測後再主張符合。
- 這是依「前台功能表」完成的可操作開發原型，非完整管理後台；正式案尚需管理端、正式教材、郵件網域、完整稽核、防護基準 GCB、資安檢測、AA 標章以及備份演練等工作。

## 專案結構

- `Program.cs`：ASP.NET Core API、身分驗證、學習秒數驗證、測驗、問卷、下載。
- `Models.cs`：Entity Framework Core 資料模型。
- `SecurityServices.cs`：密碼雜湊、限時驗證 Token、郵件。
- `Seed.cs`：展示公告、課程、題庫、FAQ。
- `wwwroot`：網站操作畫面 CSS / JavaScript、15 秒原創示範影片。
- `start-windows.bat`：Windows 啟動指令。

## 已檢查／未檢查

已使用 `node --check` 驗證前端 JavaScript 語法及檢查所需的專案檔案。產製環境**沒有安裝 .NET SDK**，因此無法在此執行 `dotnet restore/build/run`，不能聲稱已完成 C# 編譯與端到端驗證。請在具備 .NET 8 SDK 的 Windows 主機執行並進一步驗收。

## EduCamp Home Style Two 版型調整（2026-11-17）

本版依使用者提供的單一 HTML 模板，重新設計網站首頁與課程卡片版面：上方資訊列、品牌標誌區、深色導覽列、大型主視覺、課程搜尋入口、服務介紹、精選課程、註冊宣傳及最新公告。登入、註冊、課程、計時、測驗、報表等原有 ASP.NET Core API 及前端流程保留。

注意：上傳模板只包含已儲存的 HTML，沒有其相依的 `_files` 資料夾（原版 CSS、JavaScript、圖片及字型）。因此本版提供**獨立設計、風格相近且不依賴 EduCamp 外部資產**的 HTML/CSS，並非原商用模板逐像素複製。日後若持有合法模板素材與授權，可再整合原始資產。

### 更新既有 `C:\NTCUTrainingWeb`

1. 先備份原本的 `C:\NTCUTrainingWeb`。
2. 解壓縮 ZIP，將 `NTCUTrainingWeb` 目錄的檔案覆蓋到 `C:\NTCUTrainingWeb`；保留原本 `app.db` 等資料檔案。
3. 在 PowerShell 執行：

```powershell
dotnet restore "C:\NTCUTrainingWeb\NTCUTrainingWeb.csproj"
dotnet build "C:\NTCUTrainingWeb\NTCUTrainingWeb.csproj"
dotnet run --project "C:\NTCUTrainingWeb\NTCUTrainingWeb.csproj" --launch-profile NTCUTrainingWeb
```

4. 使用 Chrome/Edge 開啟 `http://localhost:5080`；若看見舊 CSS，按 Ctrl+F5 重新整理。

本環境已通過 JavaScript 語法檢查。執行環境沒有 .NET SDK，因此未實際編譯 C#；本環境的瀏覽器也封鎖了 localhost 網路存取，尚未完成真實端到端互動測試，請以本機 `dotnet build` 與實際操作確認。
