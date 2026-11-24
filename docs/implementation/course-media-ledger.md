# Execution ledger — course-media-login
Ruling: user approved flow and explicitly said start, then added simple login. Proceed with stated reasonable defaults without another design approval loop.
Ruling: D:\NTCU-LMS is the user-selected isolated workspace; no additional worktree directory.
Ruling: local SQL Server 17.x supports development but does not prove 2022 compatibility.
Pre-flight: Web/Worker/MediaHost share TrainingDb and job/grant models; process configuration and storage root must be identical. All grants refer to immutable attempt outputs.
Baseline: previous build clean, no automated tests existed. Git baseline created before implementation.
