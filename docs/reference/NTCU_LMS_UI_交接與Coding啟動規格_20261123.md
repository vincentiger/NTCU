# 原住民族教育師資研習平台｜UI 交接與 Coding 啟動規格

> 版本：2026-11-23 / UI handoff v1  
> 用途：下一次 ChatGPT 對話、Codex 與開發人員接手。  
> **原則：先完成並驗收 UI，再進入真正的功能 Coding。不得把 UI 展示資料誤認成後端已完成。**

## 1. 目前結論與階段定位

- 本次檢視的主要素材為 `wwwroot(1).zip`（原始前端）、`wwwroot_sidebar_fixed.zip`（調整後前端）、`sidebar_vincent_patch.zip`（最小修正補丁）、`Install_Acorn_Sidebar_V10.ps1` 與同名 `.bat`。
- 本次最新 **側欄 UI 基準建議以 `wwwroot_sidebar_fixed.zip` 為準**；其中補丁的兩個檔案與 `sidebar_vincent_patch.zip` 逐位元一致。
- 已在封存檔中檢查及比對差異，**尚未在真實瀏覽器與正式站台完成視覺驗收，也未執行部署**。因此「UI 完成」應以使用者實際畫面驗收為準。
- 管理後台目前是 **UI 展示版**：清單、統計、圖表與編輯提示主要由前端 JS 的假資料產生；**不能當成已接通資料庫或 API 的功能**。
- 使用者已明確表示：**這個 UI 完成後，立刻進入 Coding 階段**。下一步不是無限修改樣式，而是完成 UI 驗收後展開功能開發。

## 2. 專案及網站定位

- 專案：原住民族教育師資線上研習課程管理平台（NTCU LMS／原住民族教育師資研習平台）。
- 現有 `wwwroot` 包含對外頁面、學習相關 CSS/JS、`admin`、`admin-acorn` 和 `admin-acorn-ecommerce` 等多個區域；**不要誤將管理員示範頁視為整個 LMS 的唯一程式入口**。
- 本次側欄修改的目標頁：`wwwroot/admin-acorn-ecommerce/Dashboard.html`。
- 使用現有 Acorn 模板的側欄、圖示及 Bootstrap 類別，另用 `ntcu-*` CSS/JS 局部客製化。開發時應延用現有視覺設計，不先全面重構模板。
- 先前系統規劃（需再以正式需求與原始程式驗證）：500 人同時在線；課程、影片、觀看時數、線上測驗、問卷、研習證明、統計報表、權限、資安及雲端維運等。這是**待開發範圍及需求背景**，不是已完成清單。

## 3. 已展示的管理後台導航

`Dashboard.html` 的 `#menu a[data-panel]` 目前有九個入口：

| 代碼 | 畫面名稱 | 當前狀態 |
|---|---|---|
| `dashboard` | 管理總覽 | 統計卡、活動、圖表，展示資料 |
| `courses` | 課程管理 | 前端示範清單 |
| `videos` | 影音教材 | 前端示範清單 |
| `students` | 學員管理 | 前端示範清單 |
| `exams` | 線上測驗 | 前端示範清單 |
| `surveys` | 滿意度問卷 | 前端示範清單 |
| `certificates` | 學習成果與證明 | 前端示範清單 |
| `reports` | 統計報表 | 前端示範清單 |
| `roles` | 角色與稽核 | 前端示範清單 |

展示版由 `js/ntcu-ecommerce-adapt.js` 控制：`labels`、`rows`、`headers`、`paintDashboard()`、`paintList()`、`navigate()`。透過 URL `#dashboard`、`#courses` 等 hash 切換內容，並非獨立後端路由。列表的「查看／編輯」目前是 `alert()` 示範；「新增」同樣為提示，並未寫入資料。首頁數字及近期活動、趨勢柱狀圖均為示範數據，勿據此推論實際業務統計。

## 4. Vincent 側欄 UI 的已確認修改

### 4.1 使用者要求

- 將 **Vincent** 固定在左側選單底部、四個工具圖示的**正上方**，靠左對齊。
- 底部四個圖示保持原位置，常駐可見；不必移入滑鼠才能顯示。
- 不影響其他側欄項目、原 Acorn 工具功能及 Vincent 帳號下拉功能。
- 移除帳號名稱上方多餘分隔線，保留圖示列上方適當分隔線。
- 窄版及手機版保留適當收合行為，不強迫顯示完整底部區塊。

### 4.2 實作方式（最新 V13）

**CSS**：`wwwroot/admin-acorn-ecommerce/css/ntcu-sidebar-brand.css`

- 原本已有 `NTCU_VINCENT_LEFT_V11`、`NTCU_ACORN_FOOTER_V12` 規則；修正版在檔案尾新增 `NTCU_BOTTOM_ACCOUNT_V13`，以最後宣告及 `!important` 修正舊樣式。
- `.ntcu-sidebar-footer`：採正常 flex 佈局，`margin:auto 0 0` 將底部區塊推到底部。
- `.ntcu-sidebar-userbar`：高度 **48px**，Vincent 使用者名稱位於工具列上方。
- `.ntcu-bottom-user > a.user`：最小高度 **42px**，保留可點選帳號選單。
- `.ntcu-bottom-tools`：設定 `position:static`、`display:flex`、高度 **68px**、`opacity:1`、`visibility:visible`、`pointer-events:auto`、`transform:none`，避免舊版 hover-only 規則影響顯示。
- 收合與手機情境：`data-behaviour=unpinned` 且非 `data-menu-animate=show`，或 `data-dimension=mobile` 時，使用者列與底部工具列隱藏。這些分支要做實際瀏覽器測試。

**HTML**：`wwwroot/admin-acorn-ecommerce/Dashboard.html`

- CSS 引用改為：`css/ntcu-sidebar-brand.css?v=20261123-v13`（刷新快取）。
- JS 仍引用：`js/ntcu-bottom-tools.js?v=20261123-v12`（**未改成 V13**）。

**JS**：`wwwroot/admin-acorn-ecommerce/js/ntcu-bottom-tools.js`

- 載入時取得 `#nav .nav-content`、`ul.menu-icons`、`.user-container`、`.menu-container`。
- 在 menu 後建立 `.ntcu-sidebar-footer`，內建立 `.ntcu-sidebar-userbar`；把原帳號 DOM 搬到 userbar，把原 `ul.menu-icons` 搬進 footer 並設為 `.ntcu-bottom-tools`。
- 目前使用 `name.textContent='Vincent'` **硬編碼**。進入 Coding 後應改為登入使用者的顯示名稱，並處理 XSS、安全與無資料時的預設值。
- JS 開頭註解仍稱「hover/focus 才顯示工具列」，屬 **V12 過時描述**；最終顯示行為以 V13 CSS 為準。後續修改時應同步更新註解，勿依舊註解恢復 hover-only。
- 四個圖示在 JS 加上操作名稱，依序：搜尋、固定或收合側欄、切換外觀、通知。務必保留原模板 click 行為。

### 4.3 檔案差異比對（已由封存檔核對）

| 比對 | 結果 |
|---|---|
| `wwwroot(1).zip` → `wwwroot_sidebar_fixed.zip` | 恰好 **2** 個內容不同的檔案 |
| `Dashboard.html` | CSS 版本字串 `v12` → `v13` |
| `css/ntcu-sidebar-brand.css` | 檔尾新增 V13 樣式規則 |
| `sidebar_vincent_patch.zip` | 只含以上兩檔，且與 fixed 封存內對應檔案內容一致 |
| `js/ntcu-bottom-tools.js` | 兩個整包封存檔之間**無差異** |

## 5. 安裝腳本的重要注意事項

使用者提供：

- `Install_Acorn_Sidebar_V10.ps1`
- `Install_Acorn_Sidebar_V10.bat`

**重要：這是 V10 安裝腳本，不是 V13 補丁專用腳本，不能當成最新 UI 的唯一安裝方法。**

腳本實際行為：

1. 寫死目標根目錄 `C:\NTCUTrainingWeb`，嘗試更新 `wwwroot\admin-acorn-ecommerce` 與 `acorn_admin_payload` 下存在的 `Dashboard.html`。
2. 從腳本同層 `assets` 資料夾讀取 `ntcu-education-logo.png`、`ntcu-sidebar-brand.css`、`ntcu-bottom-tools.js`；檔案缺一就報錯。
3. 要求 HTML 具有 `menu-icons` 與 `ntcu-brand-block` 才繼續。
4. 先備份 HTML，重新注入 **v10 CSS 與 JS** 標籤，再複製資源、覆寫 HTML。
5. 只對檔案存在與版本文字進行簡單驗證，不能取代視覺與功能測試。

**風險**：直接再執行 V10 可能覆蓋 V13 的 CSS/JS，退回舊版 footer 行為；且這次附件中並未提供腳本要求的獨立 `assets` 目錄。BAT 是 V10 的執行包裝，亦不應直接視為 V13 安裝器。

**安全套用 V13 的原則**：

1. 先確認真實部署主機、實際 `wwwroot` 位置與正在被站台使用的 Dashboard 路徑，不假設 `C:\NTCUTrainingWeb` 就是線上路徑。
2. 備份現有 `Dashboard.html`、`css/ntcu-sidebar-brand.css`，並記錄雜湊及檔案時間。
3. 先 `diff` 正式現況與補丁，確認沒有覆蓋其他人後續修改；必要時人工合併 V13 CSS 規則與版本引用，而不是直接整檔覆蓋。
4. 僅在確認檔案來源和部署目標後套用，避免動到公開站、正式學習流程或其他 Acorn 目錄。
5. 若已有 V13，**不重複安裝**；先測試，必要時只做最小修改。
6. 套用後實測桌機、收合、手機、下拉選單、四工具圖示及重新整理後的 CSS 快取。
7. 失敗時用同批備份還原兩個檔案，清掉錯誤快取後再次驗證。

## 6. UI 驗收清單（開啟 Coding 前的關卡）

- [ ] 寬螢幕固定側欄：Vincent 位於四個工具圖示正上方、靠左，不與圖示重疊。
- [ ] Vincent 上方沒有多餘分隔線；圖示列上方保有分隔，底部無多餘空白。
- [ ] 四個圖示常駐且可按：搜尋、固定／收合、切換外觀、通知。
- [ ] Vincent 可點開並操作原有帳號下拉選單。
- [ ] 側欄捲動及長選單時，帳號與工具列不遮擋主要選單或主內容。
- [ ] 視窗窄版、側欄 unpinned、手機版各情境顯示正常。
- [ ] 重新整理、清除快取後仍載入 V13 CSS。
- [ ] Dashboard 九個選單入口仍可切換，搜尋、篩選及示範彈窗正常。
- [ ] 完成 UI 的使用者截圖驗收，保留桌機、手機及展開／收合畫面。

> 上述項目尚未從檔案比對中證實「全部 PASS」，需瀏覽器實測；切勿寫成已完成驗收。

## 7. 進入 Coding：建議的工作分期

### Phase 0 — 程式現況盤點（**先做，唯讀**）

1. 釐清實際 solution／後端程式入口、執行方式、資料庫引擎、Migration、認證方式、API 對應、影片儲存方式、部署流程。
2. 區分對外網站、學員端、管理端，整理哪些既有 API 與資料表已可重用，哪些只是 demo。
3. 查明登入 / Session / 身分 / RBAC / 資料隔離與現有測試；未釐清前不直接修改正式 DB。
4. 盤點目前九個前端選單對應的資料模型、API 與可驗收的最小工作流。
5. 產出「現有／缺少／衝突／風險」表、DB 變更草案、API 契約及第一個 coding PR 範圍。

### Phase 1 — 認證、權限與最小真實後台

- 登入與管理員身分驗證；Vincent 改為登入者名稱，不再硬編碼。
- 完成真正的角色權限（系統管理員、課程管理員等；實際角色需業主確認），前後端雙重授權及稽核紀錄。
- 先挑**課程管理**做一條完整端到端流程：清單、分頁／查詢、建立、編輯、上下架、資料驗證、錯誤處理、存取權限、操作記錄。
- 將 `ntcu-ecommerce-adapt.js` 的假資料逐步接成 API，但**保留已驗收 UI 的結構與樣式**。

### Phase 2 — 核心 LMS 工作流

- 課程／單元／章節／影音教材管理、上傳驗證與安全儲存。
- 學員、選課／研習紀錄、學習進度及觀看時數（伺服器端核實，不單信任前端心跳）。
- 線上測驗、題庫、作答、評分及補考規則；滿意度問卷。
- 完訓條件、證明核發及查驗；統計報表與匯出。

### Phase 3 — 效能、資安與正式交付

- 依需求驗證 **500 人同時在線**：登入、影片播放、觀看心跳、考試交卷等混合負載。
- 媒體與 API 負載分離，視需求評估 HLS、字幕、分段處理及儲存/CDN。
- 補齊備份復原、日誌、監控、弱點掃描、權限測試、AA 無障礙與驗收證據。
- AI 輔助搜尋／字幕定位若納入正式範圍，獨立建立資料來源、授權、安全與可追溯規格；不應與首輪 CRUD 混做。

**技術約束待核實**：使用者公司目前新開發以 Python 為方向；若本案正式契約強制指定 C#/.NET 8/SQL Server 2022，須先做「契約合規 vs 技術策略」差異評估，不可因原始 UI 封存使用 HTML/JS 就推定後端應採哪一種語言。AI 模型選型亦須遵循來源限制，不採用 Qwen。

## 8. Codex 的工作紀律

- **先唯讀盤點、提出修改計畫，後開始小範圍實作**；不要直接把 UI 一次改造成全面重寫的系統。
- 保持 `#nav`、`.ntcu-sidebar-footer`、`.ntcu-sidebar-userbar`、`.ntcu-bottom-tools`、`#menu a[data-panel]` 等已驗收 DOM/API 接點，除非有明確理由和對應回歸測試。
- 不要用已過時的 V10／V12 hover-only 邏輯覆蓋 V13。
- 不要將 UI 展示版的統計數字、課程、學員、證明資料匯入正式 DB。
- 每次變更應附檔案清單、差異、測試結果、尚未驗證項目與回復方式。
- 正式部署、DB schema 變更及資料回填需先核對環境、備份、遷移與復原能力；不可直接以壓縮檔覆蓋正式站台。
- 若已存在 Git 專案，先確認實際工作樹、分支與未提交修改，不以這次 zip 當成完整最新 source of truth。

## 9. 可直接交給 Codex 的第一輪 Prompt

```text
專案：原住民族教育師資研習平台（NTCU LMS）。
請先閱讀《NTCU_LMS_UI_交接與Coding啟動規格_20261123.md》及現有程式碼。

當前目標：UI 將完成驗收，接下來進入真正功能 Coding；第一輪先執行唯讀盤點，不修改任何來源檔、資料庫或正式站台。

UI 基準：以 wwwroot_sidebar_fixed.zip 的 admin-acorn-ecommerce/Dashboard.html 與 css/ntcu-sidebar-brand.css V13 為最近一次 UI 版本；sidebar_vincent_patch.zip 只含這兩個檔案。V10 安裝腳本過時，不能直接跑。

請完成：
1. 找出實際 solution、前後端入口、語言框架、API、資料庫、登入與權限實作。
2. 整理管理後台九個選單哪些是展示資料、哪些已有真實後端；不要猜測。
3. 確認 Vincent 及四個底部工具圖示的 DOM、CSS、JS 機制與 V13 行為。
4. 列出正式功能 MVP 的第一階段（登入／權限／課程管理）實際要動的檔案、資料表與 API。
5. 提出測試、備份／回復及環境隔離計畫，指出任何技術規格或契約衝突。
6. 本輪只輸出唯讀盤點報告與精準實作建議，不提交、不部署、不動 DB。

注意：保留既有 UI，不重做設計，不使用展示假資料作正式業務資料。
```

## 10. 交接附件一覽

| 檔名 | 用途 | 注意事項 |
|---|---|---|
| `wwwroot(1).zip` | 本次上傳之原始 wwwroot 快照 | 不是可證實的正式主機最新版本 |
| `wwwroot_sidebar_fixed.zip` | 本次 V13 側欄調整後 wwwroot 快照 | 優先用於 UI 差異比對 |
| `sidebar_vincent_patch.zip` | V13 的兩檔最小補丁 | 勿不比對即覆蓋正式檔案 |
| `Install_Acorn_Sidebar_V10.ps1` | 舊 V10 安裝程序 | **不是 V13 安裝器**；依賴獨立 assets |
| `Install_Acorn_Sidebar_V10.bat` | 啟動上述 PowerShell | 直接執行可能退版 |
| `image(20261123-144243).png`、`logo_01.png` | 使用者提供的 UI／圖像參考 | 維持現有品牌視覺，不因程式改造而擅自換圖 |

---

**交接時的一句話**：目前管理端 Acorn UI 已有 V13 的 Vincent 底部定位修正，封存檔差異確認只有 CSS 與 HTML 兩處；先以實際畫面完成 UI 驗收，再從既有系統唯讀盤點開始 Coding，優先打通登入、權限及課程管理的真實 DB/API 工作流，不得把前端 Demo 視為已完成功能。
