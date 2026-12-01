# NTCU Sonner 通知元件

既有 Acorn 原生 JavaScript 頁面透過 `window.NtcuNotify` 呼叫官方 Sonner。React 僅管理 `#ntcu-notifications`，不接管原頁面。

## 建置

在本目錄執行 `npm ci`、`npm run build`。產物輸出到 Web 專案的 `wwwroot/admin-acorn-ecommerce/js/ntcu-notifications.js` 及 `.css`，部署時連同 LICENSE 檔一起帶入，不需 CDN 或在正式主機安裝 Node。

## 功能

- `success(text, {small, duration})`：置中成功通知；預設 1 秒，回傳 Promise 供建立課程切換流程等待。
- `message(text, isError)`、`error(text)`：Sonner 一般成功／錯誤提醒。
- `progress(text)`、`endProgress()`：更新同一個上傳通知。
- `confirmDeletion(count)`：Sonner 原生 Action／Cancel 按鈕，回傳是否確認。通知不逾時、不可滑掉，Esc 等同取消。
- `cancelConfirmation()`：模組離開時取消尚未決定的確認。

## 驗證

`node --test ../../tests/ui/course-management.test.mjs` 使用實際打包的 Sonner 執行 DOM 測試。

`npm run verify:browser` 使用本機 Chrome 無頭模式檢查桌面置中、大小差異、持續確認、取消及手機寬度；需要 localhost:5081 開啟，使用本機開發管理員登入，只操作提示，不執行資料刪除。截圖存於 artifacts/sonner。

已知原 Acorn 搜尋元件 `js/base/search.js:44` 的空 JSON 回應錯誤獨立記錄，未納入本次通知改動；驗證只豁免該明確既有錯誤，其他 JavaScript 錯誤仍使驗證失敗。
