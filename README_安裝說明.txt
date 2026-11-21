原住民族教育師資研習平台 — AI 助理透明機器人圖示（無太陽）

此次使用已確認的原住民族織紋機器人圖示：透明背景、保留羽飾與對話泡泡、右上角沒有太陽。
圖片輸出為 320×320 RGBA PNG 及帶透明度的 WebP；顯示大小沿用既有桌機 68px／手機 60px。

安裝方式：
1. 解壓縮整個 ZIP，保留資料夾結構。
2. 雙擊 Install_AI_Assistant.bat。安裝路徑預設 C:\NTCUTrainingWeb。
3. 安裝程式會複製圖片、浮動介面 CSS／JS，且只在前台 wwwroot\index.html 的 </head> 前更新資源引用，先備份 index.html。
4. 不覆蓋原本的 app.js、教育版型、行事曆或後台程式／權限。
5. 開啟 http://localhost:5080，按 Ctrl+F5。若仍出現舊圖，可開啟 http://localhost:5080/images/ai-assistant-icon.webp?v=20261120mascot2 確認。

注意：本更新是前台圖示與浮動對話介面；問答功能仍需先前的 /api/assistant/ask 後端 API。未接入生成式語言模型，不應視為完整 RAG。

驗收：前台首頁與其他頁面可看到右下角機器人、點擊可展開；手機寬 375px / 390px 可關閉及輸入；檢查圖片 / CSS / JS HTTP 200。
