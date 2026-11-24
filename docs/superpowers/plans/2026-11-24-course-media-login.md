# Login and course media pipeline implementation plan

Goal: existing Acorn UI supports admin login, course creation, video upload, durable background HLS conversion, short-lived authorized playback, and audit records.
Architecture: existing ASP.NET Core Web (L1/L2), shared EF Core data/model services (L3), separate MediaHost (L4), separate Worker process running FFmpeg (L5), permissions/audit/test evidence (L6). Keep original UI shell and V13 sidebar.
Spec: user-approved flow and simple login; reference v1.2 plan is context, not authorization to implement unrelated modules.

## Constraints and decisions
- Work only in D:\NTCU-LMS, the already-authorized isolated clean copy. Old directories remain untouched.
- Initialize Git baseline locally, no remote push. Native inline execution; requesting-code-review supplies final independent review.
- New development database NTCU_LMS_DevMedia_20261124 only. Installed SQL Server is 17.x, not SQL Server 2022; use compatibility 160 and record remaining SQL Server 2022 acceptance.
- Migrate new schema using EF Core initial migration; never execute supplied 53-table draft or modify old databases.
- Shared TrainingDb retains existing accounts/course models; add media job state, owner, playback grant and audit evidence. Existing demo courses are not used as proof of the new workflow.
- Login: existing secure cookie + CSRF + rate limit, admin provisioned explicitly by local CLI, no default password. Redirect to Acorn dashboard. Protect dashboard server-side. Log success/failure/logout.
- New course starts unpublished; upload MP4/MOV/WebM, maximum 256 MiB. Source outside wwwroot with server-assigned name, SHA-256. FFmpeg validates content; no remote protocol input.
- Worker claims durable jobs atomically, lease/heartbeat and bounded retries; distinct per-attempt HLS directory. Two HLS renditions; failed/ready status and manual retry. No public raw-file hosting.
- MediaHost validates opaque short-lived grants on playlists and segments; scope to media ID/attempt, revoke on logout, deny expired/tampered grants. Browser fetches bytes directly from media host, exact-origin CORS.
- First slice grants administrator preview only. Learner enrollment delivery, resumable/chunk upload, captions, full five-role matrix and production operations remain separate work.

## Tasks
- [ ] 1. Tests first: HTTP login/CSRF/access boundaries, create course/upload/status/grant/audit; token tampering/expiry; worker claim/lease/retry; real FFmpeg media fixture.
- [ ] 2. Shared core + migration: move Models.cs into NTCU.Core preserving namespace; new media entities, append audit records, shared configuration.
- [ ] 3. Web API/login: atomic course/audit creation, bounded validated uploads, grant issuance/retry, explicit ownership and permissions, first admin CLI.
- [ ] 4. Worker/MediaHost: durable job claim + FFmpeg HLS, attempt fencing, direct protected media delivery.
- [ ] 5. Acorn integration: real dashboard/courses/videos/audit panels, simple forms/status/errors, account and logout, HLS preview. Preserve other UI entries as explicitly not-connected.
- [ ] 6. Verify: unit/integration negatives, SQL migration/build, real 3-process end-to-end including worker interruption recovery, desktop/mobile browser check, independent review and fixes.

## Review focus
- Anonymous/unauthorized/CSRF and cross-course access are denied.
- Concurrent workers and retries cannot publish another attempt or duplicate jobs.
- Malformed uploads and missing FFmpeg yield bounded actionable failures.
- HLS playlists cannot leak unprotected paths; grants expire and logout revokes.
- UI maintains V13 shell and displays real empty/error states instead of demo results.
