# NTCU LMS 影片處理效能：唯讀調查與待確認方案

日期：2026-11-29（Asia/Taipei）。範圍：D:\NTCU-LMS 現行程式與本機執行資料。

本次只讀取程式、SQL SELECT、程序資訊及 ffprobe 中繼資料；只新增本報告文件。沒有修改程式、資料庫、設定、說明視窗，沒有重啟服務或執行轉碼／壓力測試。以下「現況」有程式證據；「方案」尚未實作；「效能實測」尚未進行。方案確認後才能修改正式系統，此界線來自本次使用者要求。

## 1. 結論

1. 所有本機上傳影片固定依序製作 360p、720p，兩次 libx264 重新編碼；沒有依影音編碼選擇直接播放或 stream copy。
2. 30 分鐘上限涵蓋兩種畫質整個 ConvertAsync。成功前一律不能取得正式播放授權；已完成 360p 也不能單獨播放。
3. 重試使用新的 lease/output 目錄，從 360p 重做，沒有階段成果接續。已觀測到一次約 30 分鐘逾時後重新處理。
4. 學習時數透過 session + 播放位置心跳計算，不依 HLS 切片下載量計時；因此有保留既有規則並增加受授權 MP4 播放的設計空間，但尚未通過實測。
5. 本機 MP4 原檔沒有授權 Range 端點。已有外部網址直接播放能力，不等於本機原檔授權播放已完成。
6. 500 人是驗收目標，不是本次已確認的容量。此次檢查的 tests/scripts/docs 沒有找到可證明已通過 500 人混合壓測的數據。

## 2. 現況證據索引

以下路徑均為實際檔案；附錄附帶直接取自本次工作區的程式碼與行號。

| 項目 | 檔案／函式 | 核對結果 |
|---|---|---|
| 分段上傳 | [ChunkUploadEndpoints.cs](D:/NTCU-LMS/src/NTCUTrainingWeb/Pipeline/ChunkUploadEndpoints.cs:8)，MapChunkUploads | 每段 8 MiB、最大 10 GiB、MP4/MOV/WebM、7 天 session；依序上傳、分段長度與 SHA-256 校驗 |
| 合併 | 同檔 /complete，44 行起 | *.part → assembled → UploadAssembled；已有 job 則冪等返回 |
| 再複製與入列 | [PipelineEndpoints.cs](D:/NTCU-LMS/src/NTCUTrainingWeb/Pipeline/PipelineEndpoints.cs:85)，UploadCore | assembled 再 CopyToAsync 到私有 source；讀檔頭、掃全檔 SHA-256；寫 MediaJob 並回 202 |
| 初始狀態／存放 | [PipelineModels.cs](D:/NTCU-LMS/src/NTCU.Core/PipelineModels.cs:7)，MediaJob、MediaStorage | State=Queued；source/{GUID}.upload；hls/{GUID}/{leaseToken}。OriginalName 是顯示名稱，實體儲存採 GUID |
| 轉碼 | [HlsTranscoder.cs](D:/NTCU-LMS/src/NTCU.Core/HlsTranscoder.cs:8)，ConvertAsync | 所有來源都走相同兩輪轉碼，不執行 codec 探測分流 |
| Worker | [Program.cs](D:/NTCU-LMS/src/NTCU.Worker/Program.cs:10)，ExecuteAsync、Renew | 每個 Worker 程序一次 claim 一支並 await 完成；無工作每 2 秒查詢；不是全系統只能一支，多 Worker 可 claim 不同工作 |
| 逾時 | 同檔 17 行 | CancelAfter(TimeSpan.FromMinutes(30)) 硬編碼，不是設定檔選項 |
| 重試與防重 | [MediaQueue.cs](D:/NTCU-LMS/src/NTCU.Core/MediaQueue.cs:6)，ClaimAsync、RenewAsync、FinishAsync | 條件更新搶租約、租約 2 分鐘、每 15 秒續租；逾期可搶回；完成也驗證 token/期限 |
| 正式播放 | [CatalogEndpoints.cs](D:/NTCU-LMS/src/NTCUTrainingWeb/Pipeline/CatalogEndpoints.cs:159)，Playback；[LearningEndpoints.cs](D:/NTCU-LMS/src/NTCUTrainingWeb/Pipeline/LearningEndpoints.cs:45)，StartVideo | 本機影片須 Ready + OutputVersion；管理預覽 grant 15 分鐘、學員 grant 4 小時 |
| 媒體端 | [MediaHost Program.cs](D:/NTCU-LMS/src/NTCU.MediaHost/Program.cs:12)，/hls/{id}/{file} | 只接受 master、360/720 playlist、360/720 TS。TS 有 enableRangeProcessing:true；沒有 source MP4 端點 |
| 學習計時 | [LearningEndpoints.cs](D:/NTCU-LMS/src/NTCUTrainingWeb/Pipeline/LearningEndpoints.cs:54)，PingVideo | 校驗 enrollment、course、影片關聯、session、position、經過時間；合併觀看範圍去重 |
| 學員播放器 | [managed-learning.js](D:/NTCU-LMS/src/NTCUTrainingWeb/wwwroot/js/managed-learning.js:7)，sendPing、start | 每 1500ms 回報 currentTime；HLS 用 Hls.js，其他 URL 設 video.src |
| 管理員播放器 | [ntcu-pipeline.js](D:/NTCU-LMS/src/NTCUTrainingWeb/wwwroot/admin-acorn-ecommerce/js/ntcu-pipeline.js:59)，play | 目前僅 external 且非 m3u8 分支直接 video.src；未來本機 MP4 需調整，不可假冒 external 繞過授權 |
| 清理 | [MediaCleanup.cs](D:/NTCU-LMS/src/NTCU.Core/MediaCleanup.cs:7)，Sweep | DeletePending 才清 source/HLS；已刪影片 session 清理。不是一般失敗轉碼版本的定期垃圾回收 |

### FFmpeg 精確設定

| 參數 | 現值 |
|---|---|
| 輸入 | 原檔；-protocol_whitelist file,pipe；無硬體解碼參數 |
| 流選擇 | -map 0:v:0、-map 0:a:0?（第一個影像，第一個音軌可無） |
| 尺寸 | -vf scale=-2:360，之後 scale=-2:720；未判斷是否比原片大 |
| 影像 | -c:v libx264、-preset veryfast、-threads 2、-pix_fmt yuv420p |
| 碼率 | 360p: -b:v 700k；720p: -b:v 2000k；未明訂 maxrate/bufsize |
| CRF | 沒有 -crf。不能宣稱此程式使用特定 CRF |
| 影格率 | 沒有 -r 或 fps filter；不能僅由此宣稱各種輸入都維持相同時間戳 |
| GOP | -force_key_frames expr:gte(t,n_forced*4)；沒有 -g、-keyint_min、-sc_threshold，不能宣稱設定了固定幀數 GOP |
| 音訊 | -c:a aac、-b:a 96k |
| HLS | -f hls、-hls_time 4、-hls_playlist_type vod、-hls_flags independent_segments；TS segments |
| Playlist | master 宣告 BANDWIDTH=900000 / 2400000；兩輪都完成才寫 master；沒有 RESOLUTION/CODECS 宣告 |
| 完成檢查 | 讀 720p playlist 的 EXTINF 加總，ceil 成秒數；成功才由 FinishAsync 設 Ready、OutputVersion、DurationSeconds |
| 進度 | -loglevel error；只有讀完 stdout/stderr，未使用 -progress 或結構化百分比 |

「threads=2」是 FFmpeg 命令中的編碼設定，不是整個程序的 CPU 百分比上限，也不代表解碼、濾鏡與音訊合計只有兩條執行緒。程式沒有 CPU affinity 或資源硬上限設定。

### 上傳驗證與 I/O

分段暫存寫入後會再讀取做 SHA-256；合併再讀所有 part 寫 assembled；UploadCore 再讀 assembled 寫 source；再讀 source 掃全檔雜湊。完成時短暫共存 part + assembled + source，接近 3 倍來源大小，未含 HLS、重試成果與檔案系統開銷。這是程式流程推導，不是本次磁碟 I/O 實測。

檔頭檢查只讀 12 bytes，辨認 ftyp/moov/mdat/wide 或 WebM magic。SHA-256 可檢查傳輸一致性，但不能證明容器索引完整、全片可解碼或瀏覽器相容。現在沒有 ffprobe 分流；不能把已入列等同已安全可播放。

### 重試及暫存細節

- FinishAsync 失敗累計到 3 次才 Failed，否則 RetryPending；NextAttemptUtc 加 15 × failures 秒。
- Attempts 每次 claim 增加；租約回收不等同失敗數增加，因此不能把 Attempts=3 說成已失敗三次。
- 新 leaseToken 對應全新 output 目錄；ConvertAsync 從第一種畫質開始；沒有驗證並接續已完成 rendition。
- FFmpeg 遇取消時 Kill(true)。租約防止過期工作提交結果，但不能等同絕無重複計算／孤兒程序，程序中止與租約回收需實測。
- /complete 成功移除 *.part；finally 刪 assembled；*.sha 與 session metadata 保留。過期 session 的清理在開始新上傳時檢查前 100 個目錄，沒有排序及完整掃描保證；lock 空目錄也可能留下。轉碼失敗的舊 lease 目錄沒有一般 GC。

## 3. 實際影片與現場觀測（不是比較測試）

對私有 source/902055a609e44714bf9a0bbb06c64a29.upload 使用唯讀 ffprobe：

- 2,396,611,305 bytes；7370.458 秒（2 小時 2 分 50.458 秒）；平均碼率 2,601,316 bit/s。
- 唯一探測到的 stream：VP9 Profile 0、1920×1080、yuv420p、24/1 fps；沒有探測到音軌。
- 副檔／顯示名稱雖為 MP4，並不是已確認 H.264/AAC 樣本；不能拿它當作 P0/P1 這類樣本已驗證的證據。VP9/無音軌也不等於檔案損壞；瀏覽器與容器支援需獨立驗證。
- 本機 CPU：Intel Core Ultra 7 155H，16 核心／22 邏輯處理器；顯示卡 Intel Arc Graphics。只證明設備存在，未驗證硬體編碼支援或效能。
- ffmpeg -version：2022-04-25 git-f2724d2b69 full_build；與目前線上文件版本不同，任何新增選項必須對實際版本驗證。

SQL 稽核時間由 UTC 轉台北：

| 時間（2026-11-28 台北） | 記錄 |
|---|---|
| 23:18:10 | media.uploaded |
| 23:18:11 | media.processing |
| 23:20:11 | 再次 media.processing（租約重新 claim；不是成功完成） |
| 23:50:12 | media.failed → RetryPending，錯誤「轉碼逾時或工作租約失效，將重新排程。」 |
| 23:50:28 | media.processing 重試 |

23:20:11 到 23:50:12 約 30 分鐘，與逾時設定吻合。此前曾重啟服務，會影響本次觀測，不能把這段當成乾淨 benchmark。本次讀取 job 為 Processing、Attempts=3、Failures=1；這是查詢當下的快照，不是持續狀態保證。尚未量測完整 CPU、RAM、實體磁碟 I/O 或成功總時間。

## 4. 觀看時數與授權相依性

PingVideo 不讀 m3u8，也不計算 TS 下載數。維持以下規則不變：

- 播放工作階段唯一，換片使舊 session 失效。
- position 必須有限且介於 0 與 DurationSeconds+2；伺服器 elapsed 必須 0.3～30 秒。
- 必須 Playing、向前移動且 position 差不大於 elapsed×1.35+1.5；可計時量受 elapsed 預算約束。
- 合併 ranges 去重，重播不重複計時；暫停／跳轉／長間隔會重設餘額。
- 沿用 LearningRules、規則版本、完課與逐章限制；管理員預覽不計時。

相依點在 StartVideo 的 Ready/OutputVersion、可信 DurationSeconds 與授權 URL，而不是 HLS 格式本身。更換播放容器不能更動這些計時規則；必須重測 seek、暫停、斷線、重播、倍速與多分頁。

MediaHost 現有檢查包括 token hash/有效期/撤銷、登出紀錄、學員資格與 enrollment、課程可用期間、章節啟用、影片發布／適用期間、ActiveMediaId、OutputVersion、RelationKey。新增 MP4 必須共用這些驗證，不能把原片放 wwwroot 或以 external=true 當捷徑。

## 5. 修改前／待確認修改後流程

### 現況

```mermaid
flowchart LR
 A[8 MiB 分段上傳與校驗] --> B[合併 assembled]
 B --> C[複製 source／檔頭／SHA256]
 C --> D[Queued]
 D --> E[360p libx264]
 E --> F[720p libx264]
 F --> G[master／時長／Ready]
 G --> H[授權 HLS／播放心跳]
 E --> T[整體 30 分鐘逾時]
 F --> T
 T --> R[新 lease 從 360p 重做]
 R --> E
```

### 建議方案（尚未實作）

```mermaid
flowchart TD
 A[分段上傳／合併／傳輸校驗] --> V[容器與影音探測／完整性驗證]
 V --> Q{相容與有效?}
 Q -->|異常／不完整| X[拒絕或隔離／不開放播放]
 Q -->|相容 MP4| P[原畫質 MP4 授權 Range 播放 P0]
 P --> H[可獨立安排原畫質 HLS stream copy P1]
 Q -->|可無損換容器| H
 Q -->|需重新編碼| T[保持解析度的必要轉碼 P2]
 T --> H
 P --> W[既有學習心跳與授權規則]
 H --> W
 S[分階段狀態／成果接續／清理 P3] -.-> V
 S -.-> H
 S -.-> T
```

### P0：受授權的原畫質 MP4

建議「原片可播放」與「HLS 衍生檔處理」分開狀態，不能用一個 Ready 同時表示所有輸出完成。保存 codec/profile/level/pixel format/bit depth、尺寸、時長、音軌、source hash、驗證結果及媒體版本。

初版以經實際瀏覽器矩陣驗證的 MP4/H.264/AAC 為快速路徑；無音軌影片有獨立判定，不因沒有 AAC 自動拒絕。高 bit-depth、HDR、多音軌、特殊 profile/level、4K 裝置解碼能力不得只靠副檔名判斷。ffprobe 成功不保證整片正常；結構/封包檢查與全片解碼驗證的門檻應在隔離測試確立並計入等待時間，不承諾零驗證等待。

增加 MediaHost 私有 source 播放端點，共用 grant 驗證；HTTP GET/HEAD、video/mp4、Content-Length、Accept-Ranges、206/Content-Range、416、If-Range 及跨域測試。不要每個 Range 把整片讀入記憶體。moov 在尾端時量測開播與 seek；有需要可用無重新編碼 faststart 重封裝，保留原片，不將其稱為轉碼。

Range 大請求可能比 HLS 單切片持續更久：每次請求驗證不代表已開始的長連線能立即撤銷。必須定義撤銷時效、測試長請求及斷流需求，不能宣稱完全等同 HLS 撤銷粒度。

### P1：HLS stream copy

保留 HLS 為一級播放來源；舊 Ready HLS 不遷移、不失效。對合適的 H.264/AAC 串流評估 `-map 0:v:0 -map 0:a:0? -c copy -f hls -hls_time 4 -hls_playlist_type vod`，這只是候選命令，不可直接部署。

stream copy 不重新編碼，不主動縮小解析度；但容器／時間戳會改，不能宣稱輸出檔案 bytes 相同。關鍵影格不足時，`hls_time 4` 不保證每片恰好 4 秒；不能在 copy 模式硬插新關鍵影格。需量測最大切片長度、首片可解碼、音畫同步、VFR、B-frame、seek。只有確認每段可獨立解碼後才能標示 independent_segments。必要的音訊轉碼應明示為混合處理，不能仍宣稱全部無重新編碼。

現有 MediaHost 白名單只接受 360/720，需要新增明確、版本化的 original playlist/segment 規則；若採 fMP4，init.mp4、m4s 也必須逐一授權與限制路徑，不可放寬為任意檔案。

### P2：必要轉碼

相容性不足才進入重新編碼；移除固定 scale 360/720，預設保持來源尺寸／方向／合理影格時間軸。保持解析度不等於無損畫質，CRF、preset、音訊與 HDR 色彩處理需測試決定。硬體編碼僅列候選，尚未驗證 Arc/QSV。HEVC 跨瀏覽器支援不能一概假定；需按支援裝置矩陣分流。

### P3：穩定性（實作時作為 P0～P2 的共用基礎）

分別記錄 Upload/Validate/DirectReady/Packaging/Transcoding/HlsReady/RetryPending/Failed，顯示可播放來源與處理階段，避免背景 HLS 失敗讓已可播放原片變不可播放。成果鍵使用來源雜湊＋處理設定版本；完成校驗後原子發布，重試僅重做未完成階段。保留 lease fencing，允許不同工作但限制全域處理負載。逾時改為可設定的總時限與無進度 watchdog；進度用 FFmpeg `-progress`，不憑切片數假裝精確百分比。增加暫存／孤兒版本 GC、磁碟配額與重啟復原。

## 6. 500 人架構與風險

不改 Web / MediaHost / Worker 的責任劃分，影片 bytes 留在媒體層，心跳留 Web；不可在 API request 同步重新編碼。

原畫質通常提高播放頻寬；HLS copy 也不會降低來源碼率。例如 500 人同看 8 Mbps 原片，僅影片平均資料流就約 4 Gbps，未含突發、協定及其他流量。這是容量算式，並非此系統實測。500 人每 1.5 秒心跳約 333 requests/s（全部播放的假設），還有多次 DB 查詢、查課／登入／交卷與媒體 grant 查詢。必須重跑混合壓測才可承諾「不影響 500 人」。

| 風險 | 驗證／控制 |
|---|---|
| H.264 仍可能有不支援的 profile/bit depth/level | Chrome、Edge、Firefox、Safari、iOS、Android 實機矩陣；不能只以副檔名決策 |
| 壞檔／惡意媒體 | 未驗證不發布、FFmpeg 最小權限與本機協定限制、資源限制、版本安全盤點 |
| 授權繞過／原檔洩漏 | 同一 grant 驗證器、私有 GUID 路徑、禁止任意路徑、隱藏 token 日誌，測試猜 ID、跨課程、撤銷、登出與過期 |
| MP4 下載與撤銷 | 原檔可被授權瀏覽器取得，HLS 也不是 DRM；若有防下載要求須獨立定義。Range 連線撤銷粒度要驗證 |
| 時長／時間戳差異 | 可信時長入庫；保持觀看 session/ranges/effective seconds，防止 seek 或重試造成重複計時 |
| 磁碟與資料庫壓力 | 基準與新流程同機同負載量測；限制作業並行，避免先提高 threads 影響網站 |
| 舊版本／重試／刪除競態 | 舊 HLS URL 保持有效期規則，版本原子切換，刪除待租約終止清理全部輸出，授權同步撤銷 |

## 7. 效能比較與第三階段計畫

目前沒有四種流程的同條件實測，以下不得填寫假數據或改善百分比。

| 流程 | CPU／RAM／磁碟 I/O | 完成至可播時間 | 播放與計時結果 |
|---|---|---|---|
| 現行雙畫質轉碼 | 未受控量測 | 現場有約 30 分鐘逾時；非成功基準 | 尚未形成完整比較結果 |
| P0 MP4 直接播放 | 未測 | 未測 | Range／跨瀏覽器／學習紀錄未測 |
| P1 HLS copy | 未測 | 未測 | 關鍵影格／音畫同步未測 |
| P2 必要轉碼 | 未測 | 未測 | 原解析度相容性未測 |

方案確認後，在隔離測試環境及獨立儲存／資料庫進行，不對目前服務壓測：

1. 同一組樣本逐一跑四條路徑；1080p H.264/AAC、4K H.264/AAC、HEVC（含 10-bit）、截斷／錯誤容器／損壞封包至少各一；另加入目前 VP9 無音軌、moov 尾端、長 GOP、VFR 樣本。無法走 P0/P1 的列「不相容／拒絕」，不可假裝成功播放。
2. 固定影片 SHA-256、長度、影格率、GOP、碼率、磁碟、OS、FFmpeg 版本與負載；包含短片與約 2 小時長片。每種至少 3 次，冷／暖快取分列，避免清正式主機快取。
3. 計時分為最後一段收到→合併完→驗證完→授權可用→首幀；另記 upload 全程與後續 HLS 完成，不能把網路上傳與轉碼耗時混在一起。
4. 每秒採集 Web/MediaHost/Worker/FFmpeg CPU 秒與使用率（註明是否按邏輯核正規化）、RSS/private bytes/峰值、程序讀寫 bytes；另採 PhysicalDisk bytes/s、延遲與佇列。程序 I/O 不等於實體磁碟 I/O，兩者分列。記總輸出與暫存峰值。
5. Range：HEAD、完整 GET、前段／中段／尾段／無效 range、seek、重連；播放測首幀、卡頓、音畫同步、duration、播到結尾。完整影片檢查不可只看前幾秒。
6. 同一播放腳本跨格式對帳：正常播放、暫停、seek、重播、倍速、多分頁、撤銷、替換來源、重啟／重試，觀看時數和現有規則一致。
7. 500 人混合情境，依確認的比例混合登入／查課／播放／心跳／交卷；同時跑受限處理工作，記 P50/P95/P99、錯誤率、DB、網路、磁碟、首幀及卡頓。通過門檻須先定義，不能只有「500 連線成功」。

## 8. 預計修改檔案（本次未改）

- src/NTCUTrainingWeb/Pipeline/ChunkUploadEndpoints.cs、PipelineEndpoints.cs：合併／驗證入列、避免不必要複製；保留 SHA、冪等與授權。
- src/NTCU.Core/PipelineModels.cs、MediaQueue.cs、HlsTranscoder.cs、MediaCleanup.cs：媒體探測結果、輸出版本與階段狀態、分流與封裝、復原清理；必要時新增 processor/probe 類別及 EF migration。
- src/NTCU.Worker/Program.cs：階段排程、可設定逾時、進度、資源限制。
- src/NTCU.MediaHost/Program.cs：共用授權驗證、MP4 Range、HLS 明確白名單。
- src/NTCUTrainingWeb/Pipeline/CatalogEndpoints.cs、LearningEndpoints.cs、CourseManagementEndpoints.cs：播放來源、可信時長、上架就緒條件。PingVideo 與 LearningRules 的計時公式不改。
- src/NTCUTrainingWeb/wwwroot/admin-acorn-ecommerce/js/ntcu-pipeline.js、ntcu-course-management.js：狀態、播放類型、可播按鈕；wwwroot/js/managed-learning.js：明確媒體類型、錯誤與授權更新，保留心跳節奏。
- src/NTCUTrainingWeb/appsettings.json：經確認的處理設定（現在大部分是硬編碼）。
- tests/NTCU.Pipeline.Tests 的 Playback、ManagedLearning、Queue、LeaseRace、ChapterUpload、CourseMediaDeletion 等回歸；另增隔離 benchmark 與相容性矩陣。

## 9. 說明視窗同步修改清單與待採用文案

這部分依使用者要求納入交付，但正式視窗要等功能驗證完成才同步上線，避免把計畫描述為現況。

1. **「上傳影片」旁 𖦹**：src/NTCU.Notifications/index.jsx 的 uploadHelp/showTranscodeHelp。文案改為「系統分段上傳並合併，檢查影音格式與完整性；符合相容條件時以原畫質開放授權播放。HLS 可另行封裝，不必重新壓縮；只有不相容來源才進行必要轉碼。實際進度及可播放狀態以畫面為準。」續傳限制保留；目前 30 分鐘文字僅在實際替換機制後更新。
2. **刪除確認中的「轉碼檔」旁 𖦹**：同檔另一分支。解釋「原始檔、無重新編碼的串流封裝檔、必要轉碼產生的衍生檔」差別；不再聲稱每片固定產生 360p/720p。刪除警告涵蓋所有專用衍生檔，跨課程共用保留。
3. **上傳進度／成功訊息、影片預覽視窗、影片列表與管理總覽**：ntcu-course-management.js、ntcu-pipeline.js。區分「上傳完成／驗證中／原畫質可播放／HLS 封裝中／必要轉碼中／失敗」，不能一律寫「背景轉碼中」。預覽授權時效保持準確。
4. **超級管理者六層說明**：docs/architecture/six-layers.md、src/NTCUTrainingWeb/ArchitectureHelp.cs 及相關圖說核對；L4 保留授權媒體傳輸，L5 改為「驗證、封裝及必要轉碼」。圖若仍寫固定降畫質／CPU 比例，也須標示示意並更新，不能藉換圖宣稱已壓測。
5. 更新產出的 ntcu-notifications.js/css、Dashboard.html 快取版本與實作 .md，隨實作同次交付；此階段不變動正式檔案。

## 10. 官方參考（支援設計，非本專案實測）

- [FFmpeg streamcopy](https://ffmpeg.org/ffmpeg.html#Streamcopy)：copy 路徑不重新編碼；容器與串流相容性仍有限制。
- [FFmpeg HLS muxer](https://ffmpeg.org/ffmpeg-formats.html#hls-2)：切片需注意關鍵影格；目標切片時間不保證每段恰好等長。
- [HTTP Range（MDN）](https://developer.mozilla.org/en-US/docs/Web/HTTP/Guides/Range_requests)：部分內容回應及範圍請求語義。

建議確認方向：採 P0 原檔快速播放 + 保留 P1 HLS + P2 必要轉碼，P3 作為共用基礎；先於隔離環境證明功能與效能，再部署。沒有批准前不啟動第二／三階段修改或正式系統調整。


## 附錄：本次唯讀擷取的原始程式碼

以下每行前的數字為原始檔行號；內容未改寫。

### src/NTCU.Core/HlsTranscoder.cs

來源：[src/NTCU.Core/HlsTranscoder.cs](D:/NTCU-LMS/src/NTCU.Core/HlsTranscoder.cs:8)

```text
8:     public async Task<int> ConvertAsync(MediaJob job,CancellationToken ct)
9:     {
10:         var output=storage.Output(job.Id,job.LeaseToken!);Directory.CreateDirectory(output);
11:         foreach(var rendition in new[]{(Height:360,Rate:"700k"),(Height:720,Rate:"2000k")})
12:         {
13:             var args=new[]{"-nostdin","-hide_banner","-loglevel","error","-y","-protocol_whitelist","file,pipe","-i",storage.Source(job.Id),
14:                 "-map","0:v:0","-map","0:a:0?","-vf",$"scale=-2:{rendition.Height}","-c:v","libx264","-preset","veryfast","-threads","2",
15:                 "-b:v",rendition.Rate,"-pix_fmt","yuv420p","-force_key_frames","expr:gte(t,n_forced*4)","-c:a","aac","-b:a","96k",
16:                 "-f","hls","-hls_time","4","-hls_playlist_type","vod","-hls_flags","independent_segments",
17:                 "-hls_segment_filename",Path.Combine(output,$"{rendition.Height}p_%05d.ts"),Path.Combine(output,$"{rendition.Height}p.m3u8")};
18:             var start=new ProcessStartInfo(config["Media:FfmpegPath"]??"ffmpeg"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
19:             foreach(var arg in args)start.ArgumentList.Add(arg);
20:             using var process=Process.Start(start)??throw new InvalidOperationException("Unable to start FFmpeg");
21:             var errors=process.StandardError.ReadToEndAsync(ct);var stdout=process.StandardOutput.ReadToEndAsync(ct);
22:             try {await process.WaitForExitAsync(ct);}catch{if(!process.HasExited)process.Kill(true);throw;}
23:             var error=await errors;await stdout;
24:             if(process.ExitCode!=0)throw new InvalidDataException("影片轉碼失敗，請確認影片可正常播放且含有影像軌。" + (string.IsNullOrWhiteSpace(error)?"":" FFmpeg rejected the input."));
25:         }
26:         await File.WriteAllTextAsync(Path.Combine(output,"master.m3u8"),"#EXTM3U\n#EXT-X-VERSION:3\n#EXT-X-STREAM-INF:BANDWIDTH=900000\n360p.m3u8\n#EXT-X-STREAM-INF:BANDWIDTH=2400000\n720p.m3u8\n",ct);
27:         var playlist=await File.ReadAllLinesAsync(Path.Combine(output,"720p.m3u8"),ct);
28:         var seconds=playlist.Where(l=>l.StartsWith("#EXTINF:")).Sum(l=>double.Parse(l[8..].TrimEnd(','),CultureInfo.InvariantCulture));
29:         if(seconds<=0)throw new InvalidDataException("影片沒有可播放的內容。");
30:         return (int)Math.Ceiling(seconds);
```

### src/NTCU.Worker/Program.cs

來源：[src/NTCU.Worker/Program.cs](D:/NTCU-LMS/src/NTCU.Worker/Program.cs:12)

```text
12:         while(!stoppingToken.IsCancellationRequested){
13:             try {
14:                 MediaJob? job;
15:                 using(var scope=scopes.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<TrainingDb>();await MediaCleanup.Sweep(db,scope.ServiceProvider.GetRequiredService<MediaStorage>(),stoppingToken);job=await new MediaQueue(db).ClaimAsync(stoppingToken);}
16:                 if(job is null){await Task.Delay(2000,stoppingToken);continue;}
17:                 using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);timeout.CancelAfter(TimeSpan.FromMinutes(30));
18:                 using var heartbeatStop=CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
19:                 var heartbeat=Renew(job,timeout,heartbeatStop.Token);
20:                 int duration=0;string? error=null;
21:                 try {duration=await transcoder.ConvertAsync(job,timeout.Token);}
22:                 catch(OperationCanceledException) when(!stoppingToken.IsCancellationRequested){error="轉碼逾時或工作租約失效，將重新排程。";}
23:                 catch(Exception ex) when(ex is not OperationCanceledException){error=ex is System.ComponentModel.Win32Exception?"無法啟動 FFmpeg，請檢查媒體工具設定。":ex.Message;logger.LogWarning("Media job {Job} failed: {Error}",job.Id,error);}
24:                 finally {heartbeatStop.Cancel();try{await heartbeat;}catch(OperationCanceledException){}}
25:                 stoppingToken.ThrowIfCancellationRequested();
26:                 using var finishScope=scopes.CreateScope();
27:                 var accepted=await new MediaQueue(finishScope.ServiceProvider.GetRequiredService<TrainingDb>()).FinishAsync(job,duration,error,stoppingToken);
```

### src/NTCU.Core/MediaQueue.cs

來源：[src/NTCU.Core/MediaQueue.cs](D:/NTCU-LMS/src/NTCU.Core/MediaQueue.cs:34)

```text
34:     {
35:         var now=DateTime.UtcNow;
36:         var failed=error is not null;
37:         var failures=job.Failures+(failed?1:0);
38:         var state=!failed?"Ready":failures>=3?"Failed":"RetryPending";
39:         await using var tx=await db.Database.BeginTransactionAsync(ct);
40:         var changed=await db.MediaJobs.Where(j=>j.Id==job.Id && j.State=="Processing" && j.LeaseToken==job.LeaseToken && j.LeaseUntilUtc>now)
41:             .ExecuteUpdateAsync(s=>s.SetProperty(j=>j.State,state).SetProperty(j=>j.Error,error)
42:                 .SetProperty(j=>j.Failures,failures).SetProperty(j=>j.LeaseUntilUtc,(DateTime?)null)
43:                 .SetProperty(j=>j.NextAttemptUtc,now.AddSeconds(15*Math.Max(1,failures)))
44:                 .SetProperty(j=>j.OutputVersion,failed?null:job.LeaseToken).SetProperty(j=>j.UpdatedUtc,now),ct);
45:         if(changed==0){await tx.RollbackAsync(ct);return false;}
46:         if(!failed && job.VideoId!=null)await db.VideoMaterials.Where(v=>v.Id==job.VideoId && v.ActiveMediaId==job.Id).ExecuteUpdateAsync(s=>s.SetProperty(v=>v.DurationSeconds,duration),ct);
47:         if(!failed)await db.Courses.Where(c=>c.Id==job.CourseId && c.ActiveMediaId==job.Id)
48:             .ExecuteUpdateAsync(s=>s.SetProperty(c=>c.DurationSeconds,duration),ct);
49:         db.PipelineAudits.Add(new(){Action=failed?"media.failed":"media.ready",CourseId=job.CourseId,Target=job.Id.ToString(),Before="Processing",After=state,Reason=error??"HLS conversion completed",Result=failed?"failure":"success",CorrelationId=job.LeaseToken!});
```

### src/NTCUTrainingWeb/Pipeline/ChunkUploadEndpoints.cs

來源：[src/NTCUTrainingWeb/Pipeline/ChunkUploadEndpoints.cs](D:/NTCU-LMS/src/NTCUTrainingWeb/Pipeline/ChunkUploadEndpoints.cs:44)

```text
44:   g.MapPost("/{token:guid}/complete",(int id,Guid token,HttpContext h,TrainingDb db,MediaStorage storage)=>WithSession(id,token,h,db,storage,async(s,dir)=>{
45:    var existing=await db.MediaJobs.SingleOrDefaultAsync(x=>x.Id==token&&x.VideoId==id);if(existing!=null)return Results.Ok(new{existing.Id,existing.State});
46:    if(Received(dir,s)!=Count(s))return Results.BadRequest(new{error="影片尚未上傳完整。"});
47:    var merged=Path.Combine(dir,"assembled");
48:    try{await using(var output=File.Create(merged))for(int i=0;i<Count(s);i++){await using var part=File.OpenRead(Path.Combine(dir,i+".part"));await part.CopyToAsync(output,h.RequestAborted);}
49:     if(File.Exists(storage.Source(token)))File.Delete(storage.Source(token)); // Recover an uncommitted file left by a process interruption.
50:     IResult result;await using(var input=File.OpenRead(merged)){var file=new FormFile(input,0,s.Size,"file",s.Name);result=await PipelineEndpoints.UploadAssembled(id,file,token,h,db,storage);}
51:     if(result is IStatusCodeHttpResult status&&status.StatusCode<400)foreach(var part in Directory.EnumerateFiles(dir,"*.part"))File.Delete(part);
52:     return result;
53:    }finally{if(File.Exists(merged))File.Delete(merged);}
```

### src/NTCUTrainingWeb/Pipeline/PipelineEndpoints.cs

來源：[src/NTCUTrainingWeb/Pipeline/PipelineEndpoints.cs](D:/NTCU-LMS/src/NTCUTrainingWeb/Pipeline/PipelineEndpoints.cs:109)

```text
109:             await using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true)) await file.CopyToAsync(output,http.RequestAborted);
110:             await using(var input=File.OpenRead(path)){
111:                 var header=new byte[12];var count=await input.ReadAsync(header);
112:                 var iso=count>=8 && (System.Text.Encoding.ASCII.GetString(header,4,4) is "ftyp" or "moov" or "mdat" or "wide");
113:                 var webm=count>=4 && header[0]==0x1a && header[1]==0x45 && header[2]==0xdf && header[3]==0xa3;
114:                 if(!iso&&!webm)return Results.BadRequest(new{error="檔案內容不是支援的影片格式。"});
115:                 input.Position=0;job.Sha256=Convert.ToHexString(await SHA256.HashDataAsync(input,http.RequestAborted));
116:             }
117:             await using var tx=await db.Database.BeginTransactionAsync();
118:             var changed=catalog
```

### src/NTCU.MediaHost/Program.cs

來源：[src/NTCU.MediaHost/Program.cs](D:/NTCU-LMS/src/NTCU.MediaHost/Program.cs:12)

```text
12: app.MapMethods("/hls/{id:guid}/{file}",["GET","HEAD"],async(Guid id,string file,string? token,TrainingDb db,MediaStorage storage,HttpContext http)=>{
13:     http.Response.Headers.CacheControl="no-store";http.Response.Headers["Referrer-Policy"]="no-referrer";
14:     if(!GrantTokens.ValidFormat(token))return Results.Unauthorized();
15:     if(!Regex.IsMatch(file,@"\A(master\.m3u8|(360|720)p\.m3u8|(360|720)p_\d{5,}\.ts)\z"))return Results.NotFound();
16:     var hash=GrantTokens.Hash(token!);var now=DateTime.UtcNow;
17:     var grant=await db.PlaybackGrants.AsNoTracking().FirstOrDefaultAsync(g=>g.TokenHash==hash && g.MediaId==id && !g.Revoked && g.ExpiresUtc>now);
18:     if(grant is null)return Results.Unauthorized();
19:     if(await db.PipelineAudits.AnyAsync(a=>a.Action=="auth.logout" && a.Target==grant.SessionId))return Results.Unauthorized();
20:     if(grant.IsLearner){
21:         var c=await db.Courses.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==grant.CourseId);if(c==null||!LearningRules.Available(c,now)||!await db.Members.AnyAsync(x=>x.Id==grant.UserId&&x.EmailVerified)||!await db.Enrollments.AnyAsync(x=>x.MemberId==grant.UserId&&x.CourseId==c.Id))return Results.Unauthorized();
22:         var link=await db.CourseVideos.AsNoTracking().Include(x=>x.Video).FirstOrDefaultAsync(x=>x.CourseId==c.Id&&x.VideoId==grant.VideoId);
23:         if(link==null||!link.Published||link.Video.PlaybackScope!="AssignedCourses"||link.AvailableFrom>now||link.AvailableUntil?.Date.AddDays(1)<=now||link.Video.AvailableFrom>now||link.Video.AvailableUntil?.Date.AddDays(1)<=now||!await db.CourseChapters.AnyAsync(x=>x.CourseId==link.CourseId&&x.Enabled&&(link.AllChapters||x.Id==link.ChapterId||db.Set<CourseVideoChapter>().Any(a=>a.CourseId==link.CourseId&&a.VideoId==link.VideoId&&a.ChapterId==x.Id))))return Results.Unauthorized();
24:     }else if(!await AdminAccountEligibility.Members(db).AnyAsync(m=>m.Id==grant.UserId))return Results.Unauthorized();
25:     var current=await db.MediaJobs.AsNoTracking().AnyAsync(m=>m.Id==id && m.State=="Ready" && m.OutputVersion==grant.OutputVersion && ((m.VideoId!=null && m.Video!.ActiveMediaId==id)||(m.VideoId==null && m.Course!=null && m.Course.ActiveMediaId==id)));
26:     if(!current)return Results.Unauthorized();
27:     if(grant.VideoId!=null && !await db.VideoMaterials.AnyAsync(v=>v.Id==grant.VideoId&&v.ActiveMediaId==id))return Results.Unauthorized();
28:     if(grant.CourseId!=null && grant.VideoId!=null && !await db.CourseVideos.AnyAsync(x=>x.CourseId==grant.CourseId&&x.VideoId==grant.VideoId&&x.AccessKey==grant.RelationKey))return Results.Unauthorized();
29:     var path=Path.Combine(storage.Output(id,grant.OutputVersion),file);
30:     if(!File.Exists(path))return Results.NotFound();
31:     if(file.EndsWith(".m3u8")){
32:         var lines=await File.ReadAllLinesAsync(path);
33:         var rewritten=lines.Select(l=>string.IsNullOrWhiteSpace(l)||l.StartsWith('#')?l:$"{l}?token={token}");
34:         return Results.Text(string.Join('\n',rewritten)+"\n","application/vnd.apple.mpegurl");
35:     }
36:     return Results.File(path,"video/mp2t",enableRangeProcessing:true);
```

### src/NTCUTrainingWeb/Pipeline/LearningEndpoints.cs

來源：[src/NTCUTrainingWeb/Pipeline/LearningEndpoints.cs](D:/NTCU-LMS/src/NTCUTrainingWeb/Pipeline/LearningEndpoints.cs:54)

```text
54:  static async Task<IResult> PingVideo(int id,int videoId,PingInput input,TrainingDb db,HttpContext h){
55:   var e=await Enrollment(db,h,id);var c=await db.Courses.FindAsync(id);if(e==null||c==null||!LearningRules.Available(c,DateTime.UtcNow))return Results.NotFound();
56:   var l=(await Links(db,id)).FirstOrDefault(x=>x.VideoId==videoId);if(l==null)return Results.NotFound();var w=await db.VideoWatches.SingleOrDefaultAsync(x=>x.EnrollmentId==e.Id&&x.VideoId==videoId&&x.SessionId==input.Session);if(w==null||input.Session==Guid.Empty)return Results.BadRequest(new{error="播放工作階段已更換，請重新開啟影片。"});
57:   if(!double.IsFinite(input.Position)||input.Position<0||input.Position>l.Video.DurationSeconds+2)return Results.BadRequest(new{error="播放位置無效。"});var now=DateTime.UtcNow;var elapsed=(now-w.LastPingUtc).TotalSeconds;
58:   if(w.HasBaseline&&input.Playing&&elapsed>=0.3&&elapsed<=30&&input.Position>w.LastPosition&&input.Position-w.LastPosition<=elapsed*1.35+1.5){var ranges=JsonSerializer.Deserialize<List<int[]>>(w.RangesJson)!;var budget=elapsed+w.CreditRemainder;var limit=(int)Math.Floor(budget);w.CreditRemainder=budget-limit;var begin=Math.Max(0,(int)w.LastPosition);ranges.Add(new[]{begin,Math.Min(Math.Min(l.Video.DurationSeconds,(int)input.Position),begin+limit)});var merged=new List<int[]>();foreach(var a in ranges.Where(a=>a[1]>a[0]).OrderBy(a=>a[0])){if(merged.Count==0||a[0]>merged[^1][1])merged.Add(a);else merged[^1][1]=Math.Max(merged[^1][1],a[1]);}var seconds=merged.Sum(a=>a[1]-a[0]);e.WatchedSeconds+=Math.Max(0,seconds-w.Seconds);w.Seconds=seconds;w.RangesJson=JsonSerializer.Serialize(merged);}
59:   if(!input.Playing||elapsed>30||input.Position-w.LastPosition>elapsed*1.35+1.5)w.CreditRemainder=0;w.LastPosition=input.Position;w.LastPingUtc=now;w.HasBaseline=true;w.Revision++;e.Revision++;await LearningRules.Complete(db,c,e);await db.SaveChangesAsync();var rule=await LearningRules.Rule(db,c,e);return Results.Ok(new{watchedSeconds=LearningRules.EffectiveSeconds(e),requiredSeconds=rule.WatchSeconds,completed=e.PassedUtc!=null});
```

### src/NTCUTrainingWeb/wwwroot/js/managed-learning.js

來源：[src/NTCUTrainingWeb/wwwroot/js/managed-learning.js](D:/NTCU-LMS/src/NTCUTrainingWeb/wwwroot/js/managed-learning.js:7)

```text
7:  async function sendPing(){if(!session||sending||!active()||!video.isConnected)return;sending=true;try{const result=await api(`/learning/${id}/videos/${vid}/ping`,{method:'POST',body:{session,position:video.currentTime,playing:!video.seeking&&(!video.paused||video.ended)}});const counter=document.getElementById('watchedCounter');if(counter)counter.textContent=fmtTime(result.watchedSeconds);const bar=document.getElementById('watchedBar');if(bar)bar.style.width=Math.min(100,100*result.watchedSeconds/Math.max(1,result.requiredSeconds))+'%';}catch(e){if(msg)msg.textContent=e.message;}finally{sending=false;}}
8:  async function start(){clearInterval(timer);hls?.destroy();video.pause();session=null;try{vid=Number(select.value);const d=await api(`/learning/${id}/videos/${vid}/start`,{method:'POST',body:{}});if(!active()||!video.isConnected)return;session=d.session;video.querySelectorAll('track').forEach(t=>t.remove());if(d.subtitle){const track=document.createElement('track');track.kind='subtitles';track.src=d.subtitle;track.srclang='zh';track.label='中文字幕';track.default=true;video.append(track);}
9:  if(d.url.includes('.m3u8')&&window.Hls?.isSupported()){hls=new Hls();hls.loadSource(d.url);hls.attachMedia(video);}else video.src=d.url;
10:  if(msg)msg.textContent='已連接學習紀錄服務。切換影片後按播放繼續。';timer=setInterval(ping,1500);onTimer(timer);
```
