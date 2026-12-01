# Admin registration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** 內嵌註冊、超級管理者審核、開發 admin 登入。
**Architecture:** Members 儲存 Pending/Approved/Rejected 與核准角色，EF concurrency token 防止重複審核，既有 Cookie/CSRF/密碼雜湊沿用。
**Tech Stack:** C# .NET 8, EF Core, SQL Server, vanilla JS, xUnit/jsdom.
**Spec:** docs/superpowers/specs/2026-11-24-admin-registration-design.md

## Global Constraints
D:\NTCU-LMS 為唯一修改工作區；保留既有 UI；舊目錄不改；不得每次開機重設 admin。

## Review Focus
- Pending 即使經舊 API 指派角色或驗證信箱也不能繞過審核。
- 非 system_admin 即使獲得 roles.manage 權限也不能核准。
- 重複 Email、空白密碼、篡改角色與重複審核必須拒絕。
- 核准後實際登入、課程 API 及 MediaHost 同步接受帳號。
- 開發別名使用既有雜湊比對，正式環境不可執行簡易密碼設定。

### Task 1: 帳號資料與核准 API
Files: src/NTCU.Core/Models.cs; src/NTCUTrainingWeb/AdminSecurity.cs; AdminRegistration.cs; Program.cs; tests/NTCU.Pipeline.Tests/AdminRegistrationTests.cs.
Interfaces: POST /api/admin/auth/register {name,email,password}; GET /api/admin/registrations; POST /api/admin/registrations/{id}/review {approve,role,reason}.
- [x] Add failing API tests for Pending/approve/reject/forbidden/duplicate/CSRF/invalid input and alias login.
- [x] Implement persisted state, transaction audit, exact superadmin checks and login eligibility; generate migration.
- [x] dotnet test: all pass.

### Task 2: Dashboard UI
Files: ntcu-pipeline.js/css; tests/ui/inline-login.test.mjs.
- [x] Add failing registration UI test; implement inline registration and review list with role/reason inputs.
- [x] node --test tests/ui/inline-login.test.mjs: all pass.

### Task 3: 開發設定與驗收
Files: Pipeline/AdminSetup.cs; README.md; database/migrations/002-admin-registration.sql.
- [x] Add explicit Development-only configure CLI, set existing admin alias/password per request, keep hash-only DB.
- [x] Restart three hidden services, verify admin login and end-to-end application/review in test environment; browser verify and save screenshot.
- [x] Review changes, record checks, leave services running.
