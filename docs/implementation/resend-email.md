# Resend API 發信與忘記密碼

2026-11-27：MailService 由 SMTP 改為 Resend HTTPS API，其他共用 MailService 的信件亦使用 Resend。

## 部署設定

在 Web 程序的伺服器環境變數或祕密設定中提供：

- `Resend__ApiKey`：Resend 寄信 API 金鑰（不要提交至 Git 或放入前端）。
- `Email__From`：已在 Resend 驗證網域的寄件地址，可使用 `研習平台 <noreply@your-domain>` 格式。
- `Email__PublicBaseUrl`：網站對外 HTTPS 網址，例如 `https://lms.example.org`。本機 Development 可用 `http://localhost:5081`。
- `AllowedHosts`：加入實際部署網域。

設定後重新啟動 Web；IIS、服務或工作排程必須能讀取這些設定。伺服器需能對外連線至 `https://api.resend.com` 的 TCP 443。依 Resend 後台提供的 DNS 記錄完成寄件網域驗證。

程式使用 `POST https://api.resend.com/emails`，伺服器端加上 Bearer 金鑰，JSON 內容為 from、to、subject、text。呼叫逾時 15 秒。API 錯誤、連線失敗與逾時均在後台忘記密碼 API 回傳一般寄信失敗提示，不洩漏金鑰或上游錯誤內容；不自動重試，避免重複寄送。

忘記密碼查詢符合資格的帳戶後產生 30 分鐘有效的重設連結，採設定的公開網址而非使用者送入的 Host。未設定金鑰、寄件地址或有效網址時回傳 503；不實際寄信。Resend 接受請求僅代表接受寄送，不代表收件者已收到；目前未串接送達／退信 webhook。

## 說明小視窗

「忘記密碼」標題旁的 𖦹 說明由網站後端透過 Resend API 寄信、租用主機無需自建郵件伺服器、30 分鐘重設期限、金鑰只保留伺服器端，以及正式寄信所需設定。可用關閉、Esc 或點擊外側關閉。

## 驗證

模擬 HTTP 測試涵蓋送信格式、Bearer 授權、成功、401、429、500、逾時；另執行既有忘記密碼未設定測試。未設定實際 API 金鑰與寄件地址，尚未驗證真實信件送達。

官方文件：https://resend.com/docs/api-reference/emails/send-email
寄件網域：https://resend.com/docs/dashboard/domains/introduction
