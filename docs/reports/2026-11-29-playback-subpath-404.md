# 正式站影片播放 404 調查與修補

正式站入口：https://www.volx.com.tw:2083/ntcu/admin-acorn-ecommerce/Dashboard.html#courses

使用者 Console 與唯讀下載的正式站 ntcu-course-management.js 都確認：

```text
錯誤：/ntcu/api/pipeline/catalog/courses/20/ntcu/videos/8/playback
正確：/ntcu/api/pipeline/catalog/courses/20/videos/8/playback
```

正式站程式在串接課程 ID 後多加了 `/ntcu`；筆電原始碼沒有此錯誤。這是取得播放授權之前的 API 路由 404，不能以此判斷影片轉碼失敗。不得透過取消授權來修復。

提供 scripts/fix-subpath-playback.ps1，只精確替換已確認的錯誤運算式，備份原檔並更新 Dashboard.html 的腳本版本。未知版本會停止，不會全域取代路徑。沒有改動資料庫、影片、學習時數或 MediaHost。

在主機上指定 IIS 實際發布的 wwwroot 執行（不是任意原始碼目錄）：

```powershell
.\fix-subpath-playback.ps1 -WebRoot '實際發布目錄\wwwroot' -CheckOnly
.\fix-subpath-playback.ps1 -WebRoot '實際發布目錄\wwwroot'
```

更新後 Ctrl+F5，確認 Network 播放授權 POST 不再包含 courses/20/ntcu/videos，且成功取得授權，再驗證 HLS 播放與跳轉。此修補不保證後續 MediaHost 配置已正確，須實站驗收。

已驗證：正式站唯讀下載副本上的 CheckOnly 不變更檔案、僅一處精確替換、重複執行不再變更、JavaScript 語法檢查；本機課程 UI 7 項測試全部通過。

本次未登入或部署正式主機；正式播放尚待主機套用後驗證。其他搜尋 JSON 404、登入 401、pattern 格式及上傳 409 應分別調查，不與本次播放 404 混為一談。

## 筆電更新
已將觀看影片 API 路徑改為單一 template literal，避免分段字串中的 /videos/ 在部署前綴取代時被誤改。Dashboard 腳本版本為 20261129-playback-path-fix。7 項 UI 測試通過；HTTP 確認 5081 回傳新版本 HTML 與完全相同的新 JavaScript。未更新 192.168.0.192；未宣稱正式站或實際媒體串流已驗收。

## 既有影片再次上傳
上傳檔案時，僅在本課程 assignedVideoIds 內依影片編號（去空白、不分大小寫）尋找既有影片；找到即沿用影片 ID 呼叫既有分段上傳端點，不呼叫新增影片、不修改影片名稱及章節關聯。其他課程的同編號不會自動覆寫。替換共用教材會影響其他引用課程，已在畫面文字提示。新增教材仍由後端保留編號唯一性檢查。斷點紀錄保存 replacement 模式以支援續傳。外部網址不適用本次檔案替換。UI 測試 8 項通過，包括替換時不新增、不重設章節與中斷續傳；5081 HTTP 檔案比對通過。主機尚未更新，未執行實際大檔端到端替換驗收。
