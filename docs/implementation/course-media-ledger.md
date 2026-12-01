# Execution ledger — course-media-login
Ruling: user approved flow and explicitly said start, then added simple login. Proceed with stated reasonable defaults without another design approval loop.
Ruling: D:\NTCU-LMS is the user-selected isolated workspace; no additional worktree directory.
Ruling: local SQL Server 17.x supports development but does not prove 2022 compatibility.
Pre-flight: Web/Worker/MediaHost share TrainingDb and job/grant models; process configuration and storage root must be identical. All grants refer to immutable attempt outputs.
Baseline: previous build clean, no automated tests existed. Git baseline created before implementation.
Tasks 1–5 implemented. Task 6 automated/API/SQL/three-process verification completed; full browser upload/playback/mobile visual pass blocked by local-browser capability becoming unavailable. Not claimed as passed.
Review: independent reviewer reported legacy GET scope leak and claim/read fencing issue. Both reproduced RED then fixed GREEN. Reviewer then hit service usage limit; full review incomplete.
Additional fix: logout/late-grant race reproduced RED and denied via persistent logout session evidence. MediaHost rejects inactive account and revoked session.
Ruling: startup process account is current Windows development identity; production DB least-privilege separation remains explicitly out of scope, not claimed secure deployment.
Ruling: build/test locally and leave code changes reviewable; do not create PR or deploy externally.
