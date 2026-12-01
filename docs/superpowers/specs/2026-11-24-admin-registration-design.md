# 後台註冊與超級管理者核准

沿用 Dashboard 內嵌登入。新增姓名、Email、密碼、確認密碼的工作人員申請表，預設 Pending，無後台權限。超級管理者使用既有 system_admin 角色，開發帳號依使用者指定為 admin / admin；一次性 CLI 設定，不在啟動時重設密碼。申請者使用 Email 登入。

核准與退回入口位於角色與稽核。僅真正 system_admin 可審核；核准需選擇 course_admin/instructor/reviewer/support，不可透過公開註冊取得 system_admin。退回需原因。僅 Pending 可審核，重複或競爭審核回 409。申請、審核、角色及稽核資料存 SQL，核准與稽核同一交易；EmailVerified 不充當人工核准狀態。既有帳號照常使用。

方案：沿用 Members 增加獨立審核欄位與登入別名（採用），或另建帳號系統（重複既有登入/密碼機制，不採用）。現有 JSON 角色仍供舊帳號使用；新申請角色以資料庫核准欄位為準。未擴展至學員報名審核。正式寄信不在本批範圍。
