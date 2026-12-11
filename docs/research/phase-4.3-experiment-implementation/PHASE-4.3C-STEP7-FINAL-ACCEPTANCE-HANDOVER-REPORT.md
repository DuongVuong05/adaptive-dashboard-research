# PHASE 4.3C – STEP 7: FINAL ACCEPTANCE & HANDOVER REPORT

- **Dự án:** `AdaptiveDashboardResearch`
- **Giai đoạn:** `PHASE 4.3C – STEP 7` (Final Acceptance & Handover to Scientific Evaluation Pipeline)
- **Thời điểm lập báo cáo:** `2026-12-10 14:20 +07:00` (`07:20 UTC`)
- **Chế độ thực thi:** **STRICT READ-ONLY** — Không deploy, không migration, không sửa code/config/`.env`, không restart/recreate container, không thao tác Git, không bật `PILOT`, không tạo tài khoản người tham gia.
- **Kết luận nghiệm thu kỹ thuật Phase 4.3C:** **PASS (ĐẠT NGHIỆM THU — 0 BLOCKER)**
- **Đánh giá bàn giao sang Scientific Evaluation Pipeline:**
  - **Nhánh 1 — Pilot Study Execution (5–8 người tham gia):** **CONDITIONAL GO** *(hạ tầng & mã nguồn sẵn sàng 100%; cần phê duyệt vận hành riêng để bật `PILOT`, chạy E2E Batch G và tạo tài khoản tham gia)*
  - **Nhánh 2 — Offline Evaluation (B10 / RQ1–RQ4) & Main Study:** **HOLD / CHỜ ĐẦU VÀO GVHD & DỮ LIỆU PILOT** *(chờ G-03, M-4 và dữ liệu sau Pilot)*

---

## 1. Tóm tắt điều hành (Executive Summary)

**Phase 4.3C (Controlled Build, Deployment & Zero-Write Verification)** đã hoàn tất toàn bộ chuỗi kiểm soát có điểm dừng phê duyệt từ **STEP 1** đến **STEP 6A**, đưa toàn bộ mã nguồn **Phase 4.3B** (12 batch thực nghiệm kiểm soát + Legacy Session Freeze Bug Fix + Nginx Dynamic DNS Fix) lên môi trường Live Docker stack một cách an toàn, có bằng chứng đối chiếu đầy đủ và bảo toàn nguyên vẹn khả năng rollback:

- **Live Database (`adaptive_dashboard_db`):** Đã áp dụng thành công migration `000` và `005`, Preflight Blocks 8–16 PASS (`exit code 0`), và giữ nguyên **14/14 bộ đếm bản ghi (`Δ = 0`)** xuyên suốt toàn bộ quá trình triển khai và STEP 6A (`pilot_sessions = 0`).
- **Backend (`adaptive_dashboard_backend`):** Đang chạy image mới `phase43c-step2` / `latest` (`sha256:0abddadc4696...`), trạng thái `running` / `healthy`, `RestartCount = 0`, `ExperimentSettings__ActivePhase = MAIN`, `SECURITY_ENFORCE_HTTPS = true`, `EnforceControlledProtocol = true`, `MinLearningSeconds = 180`.
- **Frontend (`adaptive_dashboard_frontend`):** Đang chạy image mới `phase43c-step2` / `latest` (`sha256:d5b915e2652b...`), trạng thái `running` / `healthy`, `RestartCount = 0`, tích hợp cơ chế Nginx dynamic DNS (`resolver 127.0.0.11 valid=10s ipv6=off;` + `$backend_upstream`), `nginx -t` PASS.
- **TLS Proxy (`adaptive-tls-proxy`):** Đang chạy `running`, `RestartCount = 0`, phục vụ `https://adaptive-dashboard.local:443` với `HTTP 200` cho SPA/assets/health và chuyển tiếp chuẩn mã `401`/`404` từ API.
- **Backup & Rollback:** 2 tag rollback `:pre-pilot-20261210` (Backend & Frontend) và file backup Live DB trước migration `backups/live_db_pre_005_20261210_074714.dump` (`200,767 bytes`, SHA-256 khớp 100%, đã diễn tập restore thành công trên Test DB cô lập) được bảo toàn nguyên vẹn.

---

## 2. Tổng hợp kết quả STEP 1 – STEP 6A (kèm Tiền đề Triển khai)

### 2.1. Tiền đề triển khai đã hoàn tất trước Phase 4.3C

| Hạng mục tiền đề | Nội dung chính | Kết quả |
|---|---|---|
| Safety Review Bước 1 | Tag backup rollback `:pre-pilot-20261210` cho Backend (`b8aeb1ca1a56`) & Frontend (`ab9971daaf9d`) | **PASS** |
| Safety Review Bước 2 & 2A | Tạo backup `pg_dump -Fc` (`backups/live_db_pre_005_20261210_074714.dump`, `200,767 bytes`) & kiểm tra `pg_restore --list` | **PASS** |
| Isolated Restore & Migration Dry-Run | Restore backup lên `restore_verify_20261210` (`adaptive-dashboard-postgres-test:5443`), diễn tập migration `000` + `005` | **PASS** |
| Live DB Migration `000` + `005` + Preflight | Sửa lỗi Block 11f Preflight SQL, áp `000` và `005` lên Live DB, chạy Preflight Blocks 8–16 (`ON_ERROR_STOP=1`, exit `0`) | **PASS** |
| Legacy Session Freeze Bug Fix | Sửa `FreezeD2Profile` persist `D2LearningStartedAt` trong `FOR UPDATE` transaction; bổ sung `B2_05`–`B2_08` (`8/8` & `55/55` PASS; `dotnet build` 0 error) | **PASS** |

### 2.2. Chuỗi triển khai có kiểm soát Phase 4.3C (STEP 1 – STEP 6A)

| Bước | Tên bước | Loại | Kết quả | Tóm tắt bằng chứng & xử lý |
|---|---|---|---|---|
| **STEP 1** | Deployment Preflight | Read-Only | **NO-GO** *(4 PASS / 4 WARN / 1 BLOCKER)* | Phát hiện 1 BLOCKER: `.env` chưa khai báo `EXPERIMENT_ACTIVE_PHASE` (nguy cơ rơi về mặc định `PILOT` của Compose) và ổ `C:\` còn `7.45 GB`. |
| **STEP 1B** | Blocker Resolution & Build Readiness | Controlled Config | **3 PASS / 4 WARN / 0 BLOCKER** | Append duy nhất 1 dòng `EXPERIMENT_ACTIVE_PHASE=MAIN` vào `.env` (giữ nguyên 100% 1,535 byte cũ); `docker compose config` xác nhận `ExperimentSettings__ActivePhase: MAIN`. Gỡ hoàn toàn BLOCKER. |
| **STEP 1C** | Controlled Docker Build Cache Cleanup | Controlled Cleanup | **Cleanup PASS / Disk WARN** | Chạy duy nhất `docker builder prune --filter "until=168h"`, giải phóng `7.492 GB` (131 cache records cũ > 7 ngày); người dùng giải phóng thêm dung lượng Windows đưa ổ `C:\` lên `~17.8 GB` (`≥ 15 GB`). |
| **STEP 1D** | Nginx Dynamic DNS Review | Read-Only | **PASS** | Kiểm toán diff 3 dòng cho `frontend/nginx.conf`, chứng minh `nginx -t` `exit 0` trong `--network none` và `6/6` case URI/query/`X-Forwarded-Proto`/WebSocket PASS. |
| **STEP 1E** | Nginx Dynamic DNS Fix Execution | Controlled Edit | **PASS** | Áp dụng chính xác 3 dòng vào `frontend/nginx.conf`, xác minh `git diff` không có thay đổi ngoài phạm vi và `nginx -t` `exit 0` *(xác minh lại trong STEP 2 & STEP 5)*. |
| **STEP 2** | Build Backend & Frontend (No Deploy) | Build Only | **PASS** | Build thành công `adaptivedashboardresearch-backend:phase43c-step2` (`0abddadc4696`, `267.97 MB`) & `adaptivedashboardresearch-frontend:phase43c-step2` (`d5b915e2652b`, `63.90 MB`); xác minh `nginx -t` và cấu hình DNS động bên trong image mới. |
| **STEP 3** | Image Verification & Rollback Check | Read-Only | **PASS** | Xác nhận full SHA-256 của 4 image (2 mới + 2 rollback `:pre-pilot-20261210`), kiểm tra Compose config (`ActivePhase = MAIN`), lập phương án Rollback chuẩn (tách app image vs DB schema). |
| **STEP 4** | Deploy Backend | Controlled Deploy | **PASS** | Promote backend `:phase43c-step2` → `:latest`, chạy `docker compose up -d --no-build --no-deps backend`; container `b2b3bb9b8e08` `running/healthy`, `GET :5005/api/health` → `200`, `ActivePhase = MAIN`, 3 container khác nguyên vẹn. |
| **STEP 5** | Deploy Frontend | Controlled Deploy | **PASS** | Promote frontend `:phase43c-step2` → `:latest`, chạy `docker compose up -d --no-build --no-deps frontend`; container `72399ffedcf0` `running/healthy`, `nginx -t` PASS, `GET :3005/api/health` → `200`, SPA + assets OK, 3 container khác nguyên vẹn. |
| **STEP 6A** | Zero-Write Strict Read-Only Smoke Test | Read-Only | **PASS** *(9 PASS / 4 WARN / 0 BLOCKER)* | 3/3 tier health `200`, 6/6 SPA routes `200`, 2/2 HTTPS enforcement `426`, 15/15 unauthenticated API guards `401`, unknown API `404`, Backend/Frontend logs sạch 0 lỗi, 14/14 bảng Live DB `Δ = 0`. |

---

## 3. Kiểm toán Hồ sơ & Báo cáo Nghiệm thu đã tồn tại

Thư mục lưu trữ: `docs/research/phase-4.3-experiment-implementation/`

### 3.1. Bộ báo cáo chính thức của Phase 4.3C (9 file hiện có + báo cáo STEP 7 này)

| # | Tên file báo cáo | Kích thước (bytes) | Thời điểm ghi cuối | Trạng thái |
|---|---|---:|---|---|
| 1 | `PHASE-4.3C-STEP1-DEPLOYMENT-PREFLIGHT-REPORT.md` | `30,111` | `2026-12-10 10:08:59` | Tồn tại & hợp lệ |
| 2 | `PHASE-4.3C-STEP1B-READINESS-REPORT.md` | `20,936` | `2026-12-10 10:53:09` | Tồn tại & hợp lệ |
| 3 | `PHASE-4.3C-STEP1C-DOCKER-CACHE-CLEANUP-REPORT.md` | `11,426` | `2026-12-10 11:51:53` | Tồn tại & hợp lệ |
| 4 | `PHASE-4.3C-STEP1D-NGINX-DNS-REVIEW-REPORT.md` | `12,995` | `2026-12-10 13:31:59` | Tồn tại & hợp lệ |
| 5 | `PHASE-4.3C-STEP2-BUILD-REPORT.md` | `11,901` | `2026-12-10 13:42:36` | Tồn tại & hợp lệ |
| 6 | `PHASE-4.3C-STEP3-IMAGE-VERIFICATION-REPORT.md` | `17,406` | `2026-12-10 13:45:46` | Tồn tại & hợp lệ |
| 7 | `PHASE-4.3C-STEP4-BACKEND-DEPLOY-REPORT.md` | `10,369` | `2026-12-10 13:51:04` | Tồn tại & hợp lệ |
| 8 | `PHASE-4.3C-STEP5-FRONTEND-DEPLOY-REPORT.md` | `11,295` | `2026-12-10 14:00:37` | Tồn tại & hợp lệ |
| 9 | `PHASE-4.3C-STEP6A-READ-ONLY-SMOKE-TEST-REPORT.md` | `22,218` | `2026-12-10 14:14:56` | Tồn tại & hợp lệ |
| 10 | `PHASE-4.3C-STEP7-FINAL-ACCEPTANCE-HANDOVER-REPORT.md` | *(file này)* | `2026-12-10 14:20` | Đang lập |

> **Ghi chú minh bạch về STEP 1E:** Bước áp dụng diff 3 dòng `frontend/nginx.conf` (STEP 1E) không xuất file `.md` độc lập mà được nghiệm thu trực tiếp trong phiên làm việc, sau đó bằng chứng thực thi (`git diff`, nội dung file, `nginx -t` trên image build và container chạy thật) đã được xác minh đầy đủ trong `PHASE-4.3C-STEP2-BUILD-REPORT.md` và `PHASE-4.3C-STEP5-FRONTEND-DEPLOY-REPORT.md`.

### 3.2. Tài liệu nền tảng Phase 4.3A/4.3B & Vận hành Pilot đi kèm

| Tài liệu | Kích thước (bytes) | Vai trò bàn giao |
|---|---:|---|
| `PHASE-4.3B-FINAL-ACCEPTANCE-REPORT.md` | `5,820` | Tổng hợp nghiệm thu 12 batch Phase 4.3B (237 tests: 0 FAIL, 154 PASS, 83 SKIP) |
| `PHASE-4.3B-LEGACY-FREEZE-FIX-REPORT.md` | `11,207` | Bằng chứng sửa lỗi tương thích 5 phiên legacy `IN_PROGRESS` (`FreezeD2Profile`) |
| `DATABASE-PROVISIONING.md` | `6,988` | Quy trình chuẩn tạo/migration/preflight PostgreSQL |
| `PILOT-RUNBOOK.md` | `8,172` | Sổ tay vận hành Pilot Study 5–8 người tham gia |
| `PHASE-4.3B-B11-PREPARATION-REPORT.md` | `6,758` | Checklist 13 mục E2E Batch G (Chrome + Excel 16.0) |
| 14 báo cáo chi tiết khác (`4.3A`, `4.3A1`, `4.3B.1`, `B1`–`B9`, `B11`, `B13`, `IMPLEMENTATION-PLAN`) | Đầy đủ | Hồ sơ truy vết thiết kế và triển khai từng batch |

---

## 4. Xác nhận Trạng thái cuối của Hệ thống (Live Verification tại STEP 7)

### 4.1. Trạng thái 4 Container Production

| Container | Container ID (12) | Image ID (12) | Status / Health | Network & IP | StartedAt (UTC) | RestartCount |
|---|---|---|---|---|---|---:|
| `adaptive_dashboard_db` | `6680700bab86` | `81bd698b4594` | `running` / `healthy` | `adaptive_dashboard_network (10.88.0.2)` | `2026-12-09T10:55:53.358221857Z` | `0` |
| `adaptive_dashboard_backend` | `b2b3bb9b8e08` | `0abddadc4696` | `running` / `healthy` | `adaptive_dashboard_network (10.88.0.3)` | `2026-12-10T06:49:37.6915885Z` | `0` |
| `adaptive_dashboard_frontend` | `72399ffedcf0` | `d5b915e2652b` | `running` / `healthy` | `adaptive_dashboard_network (10.88.0.4)` | `2026-12-10T06:58:38.999603215Z` | `0` |
| `adaptive-tls-proxy` | `9ac755446ffe` | `3dd08163706a` | `running` / *(no healthcheck)* | `bridge (172.17.0.3)` | `2026-12-09T10:58:32.301584933Z` | `0` |

- **Kiểm tra Health 3 tầng tại STEP 7 (`14:19 +07`):**
  - `GET http://127.0.0.1:5005/api/health` → **`HTTP 200`** (`0.0030s`)
  - `GET http://127.0.0.1:3005/api/health` → **`HTTP 200`** (`0.0203s`)
  - `GET https://adaptive-dashboard.local/api/health` → **`HTTP 200`** (`0.0221s`)

### 4.2. Cấu hình Runtime & An toàn Experiment Phase (Non-Secret)

| Tham số | Nguồn | Giá trị thực tế | Ý nghĩa |
|---|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | Container env | `Production` | Chế độ vận hành Production |
| `EXPERIMENT_ACTIVE_PHASE` (`.env`) | `.env` | `MAIN` | Đã khóa tường minh, không rơi về default `PILOT` |
| `ExperimentSettings__ActivePhase` | Container env | **`MAIN`** | **Chưa bật PILOT** |
| `SECURITY_ENFORCE_HTTPS` | Container env | `true` | Chặn plain HTTP (`HTTP 426`), miễn `/api/health` |
| `ExperimentSettings:EnforceControlledProtocol` | Default code (`ExperimentsController.cs:35`) | `true` | Khóa chuyển chế độ thủ công trong phiên controlled |
| `ExperimentSettings:MinLearningSeconds` | Default code (`ExperimentsController.cs:48`) | `180` (3 phút) | Cổng tối thiểu D2 Learning Phase trước khi Freeze |

### 4.3. Trạng thái Live Database (`adaptive_dashboard_db`) & Cô lập Test DB

- **Schema Migration `000` + `005` được xác minh trực tiếp trên Live DB:**
  - `ExperimentSessions."ExperimentPhase"`: `character varying`, `NOT NULL`
  - `ExperimentSessions."ShowExplanations"`: `boolean`, `NOT NULL`
  - `ExperimentSessions."D2LearningStartedAt"`: `timestamp with time zone`, `NULL` (`is_nullable = YES`)
  - `CK_ExperimentSessions_ExperimentPhase`: `CHECK (ExperimentPhase IN ('PILOT', 'MAIN'))`
  - `CK_Recommendations_ModelName`: đủ 7 model (`PopularityBased`, `RoleBased`, `HybridWeightedRanking`, `RecencyAwareRanking`, `GRU4Rec`, `SASRec`, `RoleAwareSASRec`)
- **Phân bố `ExperimentSessions` hiện tại trên Live DB:**
  - `MAIN` / `COMPLETED`: `4` dòng
  - `MAIN` / `IN_PROGRESS`: `5` dòng *(legacy sessions pre-4.3B)*
  - `PILOT`: **`0` dòng**
- **Đối chiếu 14/14 bộ đếm bản ghi Live DB (không đổi từ trước STEP 6A đến STEP 7):**
  `__EFMigrationsHistory=1`, `AspNetUsers=17`, `LoginOtpChallenges=2`, `DashboardLayouts=136`, `DashboardLayoutItems=825`, `UserInteractions=124`, `ExperimentSubjectMappings=3`, `ExperimentSessions=9`, `pilot_sessions=0`, `ExperimentTasks=12`, `ExperimentResults=3`, `ExperimentSurveyResponses=3`, `Recommendations=521`, `RecommendationFeedbacks=29`.
- **Docker Volumes & Test DB cô lập:**
  - `adaptive_dashboard_postgres_data` (Live) và `adaptive_dashboard_test_data` (Test) tách biệt nguyên vẹn.
  - Container `adaptive-dashboard-postgres-test` đang `running`.

### 4.4. Dung lượng Ổ đĩa & Git Baseline

- **Ổ `C:\`:** Tổng `455.11 GB`, đã dùng `437.34 GB`, còn trống **`17.77 GB` (`3.9%`)** — đạt ngưỡng tối thiểu `≥ 15 GB` (dưới mức khuyến nghị `20 GB`).
- **Git:** Branch `main` (`f3005bd`), giữ nguyên 18 mục baseline (`M .gitignore`, `M README.md`, 16 mục untracked); không có bất kỳ thao tác commit/push/reset/checkout/stash nào trong Phase 4.3C.

---

## 5. Xác nhận Backup & Rollback References

### 5.1. Danh mục Image Triển khai & Image Rollback (Verified Live)

| Vai trò | Repository:Tag | Full Image ID (SHA-256) | Size (bytes) | Created (UTC) | Trạng thái |
|---|---|---|---:|---|---|
| **Backend (Rollback)** | `adaptivedashboardresearch-backend:pre-pilot-20261210` | `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280` | `267,844,181` | `2026-12-09T12:21:39Z` | **Nguyên vẹn** |
| **Frontend (Rollback)** | `adaptivedashboardresearch-frontend:pre-pilot-20261210` | `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5` | `63,900,344` | `2026-12-09T12:21:59Z` | **Nguyên vẹn** |
| **Backend (Active)** | `adaptivedashboardresearch-backend:phase43c-step2`, `:latest` | `sha256:0abddadc4696e5ec1d3070a8224e5cecc6144945123da2a19b992c17a3a3f9d2` | `267,970,853` | `2026-12-10T06:40:02Z` | **Đang chạy** |
| **Frontend (Active)** | `adaptivedashboardresearch-frontend:phase43c-step2`, `:latest` | `sha256:d5b915e2652b931686035f0f76a7f3085d6e11d046444034fcc310165b126394` | `63,904,337` | `2026-12-10T06:40:51Z` | **Đang chạy** |

### 5.2. Backup Live Database (Verified Live)

- **Đường dẫn:** `backups/live_db_pre_005_20261210_074714.dump`
- **Định dạng:** PostgreSQL custom archive (`PGDMP`, `pg_dump -Fc`)
- **Kích thước:** **`200,767 bytes`** (khớp 100% baseline)
- **SHA-256:** **`3ffb3148a1829488e54145d0eade73a2835a7becd5dc696305bc2db8ccd2a267`** (khớp 100% baseline)
- **Mức độ kiểm chứng:** Đã kiểm chứng cả `pg_restore --list` VÀ restore toàn phần bằng `pg_restore --exit-on-error --no-owner` lên database cô lập `restore_verify_20261210` (33/33 bảng khớp dòng).

### 5.3. Quy trình Rollback tham chiếu (KHÔNG thực thi — chỉ lưu hồ sơ vận hành)

- **Rollback Application Image (nếu cần sau sự cố ứng dụng):**
  - Backend: `docker tag adaptivedashboardresearch-backend:pre-pilot-20261210 adaptivedashboardresearch-backend:latest` → `docker compose up -d --no-build --no-deps backend`
  - Frontend: `docker tag adaptivedashboardresearch-frontend:pre-pilot-20261210 adaptivedashboardresearch-frontend:latest` → `docker compose up -d --no-build --no-deps frontend`
- **Nguyên tắc Database Schema khi Rollback:** **TUYỆT ĐỐI KHÔNG tự động chạy `005_Phase43_D2Learning_Down.sql` hay `000_..._Down.sql`.** Backend rollback (`b8aeb1ca1a56`) tương thích ngược hoàn toàn với schema `000` + `005` (EF Core sinh cột tường minh, bỏ qua an toàn cột nullable `D2LearningStartedAt`). Mọi thao tác restore DB hoặc chạy Down SQL chỉ được thực hiện khi có sự cố DB nghiêm trọng và **phê duyệt riêng bằng văn bản**.

---

## 6. Tổng hợp WARNING và Các vấn đề còn tồn tại

**Tổng số BLOCKER kỹ thuật cho nghiệm thu Phase 4.3C:** **`0`**

| Mã | Nhóm | Mô tả vấn đề / WARNING | Mức độ | Tác động & Hướng xử lý đề xuất |
|---|---|---|---|---|
| `W-01` | Hạ tầng / Disk | Ổ `C:\` còn `17.77 GB` trống (`3.9%`) — đạt ngưỡng tối thiểu `15 GB`, nhưng dưới mức khuyến nghị `20 GB`. | **WARNING** | Đủ an toàn cho vận hành Pilot (DB tăng rất nhỏ), nhưng cần giải phóng thêm đĩa trước bất kỳ đợt build Docker lớn hoặc xuất dataset quy mô lớn nào về sau. |
| `W-02` | Hạ tầng / TLS Proxy | `adaptive-tls-proxy` ghi log failover IPv6 (`[fdc4:f303:9324::254]:3005` `Network unreachable`) sang IPv4 khi phân giải `host.docker.internal:3005`. | **WARNING** | 0 lỗi client (`200`/`401`/`404` bình thường), chỉ nhiễu error log và tăng ~15–20ms ở request đầu chạm IPv6. Nếu muốn khử sạch về sau, cần phê duyệt riêng để cấu hình resolver `ipv6=off` hoặc IPv4 trực tiếp trên `adaptive-tls-proxy`. |
| `W-03` | UI / Headers | `/vite.svg` không có trong `dist/` (fallback `index.html`); 3 security headers (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`) lặp cùng giá trị giữa TLS proxy và Frontend Nginx. | **INFO / Minor** | Không gây lỗi chức năng hay bảo mật; có thể dọn gọn ở đợt bảo trì UI không khẩn cấp. |
| `W-04` | Container Runtime | ASP.NET Core `DataProtection-Keys` lưu trong filesystem nội bộ container (cảnh báo mặc định của .NET container). | **INFO / Minor** | Xác thực JWT của hệ thống không phụ thuộc DataProtection keys; nếu dùng thêm tính năng mã hóa phụ thuộc DataProtection về sau nên mount volume riêng. |
| `W-05` | Git Governance | Toàn bộ mã nguồn Phase 4.3B/4.3C và 29 tài liệu trong `docs/research/phase-4.3-experiment-implementation/` đang nằm ở working tree chưa commit/tag (`main @ f3005bd`). | **WARNING** | Tuân thủ đúng lệnh cấm thao tác Git trong quá trình triển khai; người dùng nên rà soát và commit/tag release sau khi phê duyệt nghiệm thu STEP 7 (lưu ý tuyệt đối không commit `.env` hay `backups/*.dump`). |
| `W-06` | Smoke Test Scope | STEP 6A chỉ thực hiện Zero-Write Read-Only: chưa đăng nhập `ADMIN` OTP, chưa mở Dashboard UI có phiên xác thực, chưa gọi `mode=D2` hay `survey-status`, và chưa chạy E2E Batch G 13 mục trên Chrome + Excel 16.0. | **WARNING** | Là phạm vi loại trừ có chủ đích để bảo vệ Live DB `Δ = 0`. Cần chạy 1 vòng E2E Batch G có kiểm soát (xem Mục 7) trước khi mời người tham gia thật. |
| `W-07` | Data Contamination Guard | `GET /api/experiments/metrics` (M10) lọc theo `ExperimentPhase` (`PILOT`/`MAIN`) nhưng không có cờ loại bỏ tài khoản `ADMIN` hay phiên test. | **WARNING** | Không chạy write smoke test dưới `MAIN`; khi chạy E2E thử nghiệm trên môi trường Live dưới `PILOT`, cần ghi nhận rõ ID phiên/tài khoản test để loại trừ hoặc chạy E2E trên môi trường tách biệt trước khi đón người tham gia thật. |
| `W-08` | Legacy Live Data | Live DB đang có 5 phiên `MAIN` trạng thái `IN_PROGRESS` từ trước Phase 4.3B (`D2LearningStartedAt IS NULL`). | **WARNING** | Đã được bảo vệ chống crash nhờ Legacy Freeze Fix (`FreezeD2Profile`), tuy nhiên cần ghi chú tách lọc rõ 9 phiên `MAIN` cũ này khi phân tích số liệu nghiên cứu chính thức. |
| `W-09` | Scientific Pipeline (B10) | Offline Evaluation Python & suy luận thống kê RQ1–RQ4 đang **BLOCKED (G-03)** chờ GVHD chốt phương pháp gán nhãn relevance độc lập và cutoff học/đánh giá. | **BLOCKER (nhánh B10)** | Không chặn Pilot Study thu thập dữ liệu, nhưng chặn hoàn tất pipeline phân tích thống kê B10. |
| `W-10` | Scientific Pipeline (M-4) | Trọng số implicit `SEARCH +1.5` / `RESIZE +1.0` đang chờ GVHD xác nhận giữ/bỏ cuối cùng. | **WARNING (nhánh phân tích)** | Không chặn Pilot Study; cần chốt trước khi đóng băng cấu hình Main Study. |
| `W-11` | Test Suite Debt | 83 legacy tests đang `SKIP` có lý do ghi rõ trong attribute (từ Phase 4.3B B11; 154 PASS / 0 FAIL trên suite hiện đại). | **INFO** | Chờ quyết định của người dùng về việc giữ skip hay dọn/phục hồi dần. |

---

## 7. Đánh giá Điều kiện Bàn giao sang Scientific Evaluation Pipeline

Để tránh nhầm lẫn giữa **sẵn sàng kỹ thuật (Deployment)**, **sẵn sàng thu thập dữ liệu Pilot**, và **sẵn sàng phân tích thống kê khoa học**, việc bàn giao được đánh giá theo **3 cổng độc lập**:

| Cổng bàn giao | Trạng thái | Điều kiện đã đạt | Điều kiện còn thiếu / Cần phê duyệt riêng |
|---|---|---|---|
| **Cổng 1 — Nghiệm thu kỹ thuật Phase 4.3C** (Infrastructure, Schema, App Deploy, Zero-Write Verification) | **GO / ĐẠT NGHIỆM THU** | 100% STEP 1–6A hoàn tất; Backend `0abddadc4696` + Frontend `d5b915e2652b` `healthy`; Schema `000`+`005` PASS; Rollback + DB Backup nguyên vẹn; `0` BLOCKER. | Không còn điều kiện kỹ thuật nào thiếu. |
| **Cổng 2 — Khởi chạy Pilot Study (5–8 người tham gia)** | **CONDITIONAL GO** | Hệ thống đã đủ chức năng kiểm soát thực nghiệm (Latin Square 12 block, khóa mode D0/D1/D2, Learning gate `≥ 180s`, `D2_OFF`/`D2_ON`, idempotent Accept/Undo, M10 CSV/JSON, legacy freeze fix, `PILOT-RUNBOOK.md`). | Cần **phê duyệt riêng của người dùng** cho 4 hành động vận hành sau STEP 7:<br>1. Chuyển `EXPERIMENT_ACTIVE_PHASE=PILOT` trong `.env` và recreate riêng `backend` (`docker compose up -d --no-build --no-deps backend`).<br>2. Xác minh `printenv ExperimentSettings__ActivePhase == PILOT`.<br>3. Thực hiện 1 vòng E2E Batch G (Chrome + mở 3 CSV M10 trên Excel 16.0 theo `PHASE-4.3B-B11-PREPARATION-REPORT.md` mục 4; tách rõ phiên thử nghiệm khỏi dữ liệu người tham gia).<br>4. Dùng tài khoản `ADMIN` tạo 5–8 tài khoản thật `ACTIVE` (đồng nhất 1 vai trò `STUDENT` hoặc `LECTURER`, email xác thực; tuyệt đối không dùng demo accounts). |
| **Cổng 3 — Offline Evaluation (B10: RQ1–RQ4) & Main Study** | **HOLD / CHƯA SẴN SÀNG** | Pipeline xuất CSV M10 (`results`, `surveys`, `feedbacks`) và cơ chế tách phase (`?phase=PILOT` / `?phase=MAIN`) đã sẵn sàng ở tầng ứng dụng. | 1. Chưa có dữ liệu từ đợt Pilot (`pilot_sessions = 0`).<br>2. Chờ GVHD chốt **G-03** (phương pháp gán nhãn relevance độc lập & điểm cắt học/đánh giá) để triển khai **B10**.<br>3. Chờ GVHD chốt **M-4** (trọng số `SEARCH +1.5` / `RESIZE +1.0`) trước khi mở **Main Study** quy mô lớn. |

---

## 8. Xác nhận Tuân thủ Giới hạn READ-ONLY tại STEP 7 & Điểm dừng (STOP GATE)

- **Không deploy / không build / không restart / không recreate** bất kỳ container nào (`StartedAt` và `RestartCount = 0` giữ nguyên 100%).
- **Không chạy migration / không ghi Live DB** (14/14 bảng Live DB giữ nguyên `Δ = 0`).
- **Không sửa source code, Dockerfile, `docker-compose.yml`, Nginx hay `.env`**.
- **Không bật `PILOT`** (`ExperimentSettings__ActivePhase` giữ nguyên **`MAIN`**, `pilot_sessions = 0`).
- **Không tạo tài khoản người tham gia**, **không thao tác Git**, **không tiết lộ secret/credential/email**.

**PHASE 4.3C HOÀN TẤT NGHIỆM THU — ĐANG DỪNG HOÀN TOÀN.**  
Mọi thao tác chuyển sang vận hành Pilot Study (chuyển `.env` sang `PILOT`, recreate `backend`, chạy E2E Batch G, tạo tài khoản tham gia) hoặc commit/tag Git đều chờ **phê duyệt riêng** của người dùng.
