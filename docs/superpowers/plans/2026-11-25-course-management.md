# Course Management B02–B07 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Deliver the supplied course management design with persistent, authorized APIs, replacing demonstration operations with real behavior.
**Architecture:** Extend existing Core/EF data models, add focused course-management and learner services, integrate four sections into Acorn. Existing shared materials remain reusable.
**Tech Stack:** .NET 8, EF Core, SQL Server, vanilla JS and Acorn CSS.
**Spec:** docs/reference/NTCU_LMS_Course_Management_B02_B07.html plus user instructions in this chat.

## Global Constraints
- All changes in D:/NTCU-LMS. Preserve original D:/NTCUTrainingWeb.
- Keep existing Acorn shell, authentication and ownership/role authorization.
- Inline course creation/editing, fixed top navigation and bottom right actions.
- No fabricated learners, progress, audit or successful imports.
- Existing course/video data must survive migration.
- Rule changes preserve completed outcomes and support new-enrollments-only or all-unpassed scope.
- CSV import atomic and validated; exports neutralize spreadsheet formula injection.

## Review Focus
- Cross-course references and unauthorized access: test foreign chapter/video IDs and course ownership.
- Concurrent edits: version token must reject stale whole-course changes.
- Rule scope changes: existing enrollment snapshot remains for new-only; completed enrollment stays frozen.
- Question edits after exam started: grading uses immutable paper, never current bank.
- Invalid CSV, insufficient question pool and unpublished media: reject atomically without success message.

### Task 1: Persistent management APIs and model
Files: Core/CourseManagementModels.cs, Core/Models.cs, Core/CatalogModels.cs, Pipeline/CourseManagementEndpoints.cs, tests/NTCU.Pipeline.Tests/CourseManagementTests.cs.
Interfaces: /api/pipeline/management/courses/{id} GET and POST subresources (basic, chapters, rules, questions, exam-settings, publish, archive, progress, audit-log).
- [ ] Write API tests for persistent metadata, chapters, invalid cross-course links, stale versions, scope, question validation and publication guard; run RED.
- [ ] Implement models with version concurrency and transactional audit, service rules and endpoints; run GREEN.

### Task 2: Learner enforcement and real progress
Files: Pipeline/LearningEndpoints.cs, Core/LearningRules.cs, Program.cs, MediaHost/Program.cs.
Interfaces: enrolled learner chapter playback/watch heartbeat, immutable randomized exam paper and timed submission; progress read from real enrollment/watch/exam records.
- [ ] Test paper snapshot grading, attempts/time limit, watch interval deduplication and rule snapshots.
- [ ] Implement shared completion evaluation for progress, exams and certificates, sequential access and scoped rule updates.

### Task 3: Integrated management interface
Files: wwwroot/admin-acorn-ecommerce/js/ntcu-course-management.js and css/ntcu-course-management.css, Dashboard.html, ntcu-pipeline.js.
- [ ] Build four local sections following supplied HTML: basic KPIs/forms, chapter/video cards, rule/progress table, question bank and CSV tools.
- [ ] Connect every available control to real endpoints; inline editors; owner restrictions; confirmations for destructive actions and dirty form navigation.
- [ ] Verify UI tests, syntax and browser flows, including fixed bars during scrolling.

### Task 4: Migration and running services
Files: Core/Migrations/*, database/migrations/005-course-management.sql, docs/implementation/course-management-b02-b07.md.
- [ ] Generate migration/backfill existing associations to default chapter; back up SQL database before applying.
- [ ] Run complete .NET/UI suites and review; resolve important findings.
- [ ] Restart the three hidden local services and verify live health and UI persistence.

## 執行紀錄
2026-11-25：管理 API 3 項、學員規則與試卷 2 項加入後，.NET 全套 25 項通過；新增介面測試後 UI 10 項通過。接續驗證遷移、權限、播放及瀏覽器操作。

2026-11-25 完成紀錄：Task 1/2/3 API、資料模型、學員流程與四頁籤已完成；Task 4 遷移、備份、測試及背景服務已完成。獨立 reviewer 發現的舊端點越權、計時上限、規則／證明一致性等已修正並補測試。未完成項：瀏覽器控制工具失聯後的最終視覺／捲動驗收。詳見 docs/implementation/course-management-b02-b07.md。
