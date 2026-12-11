# PHASE 4.3C – STEP 1: DEPLOYMENT PREFLIGHT REPORT (READ-ONLY)

**Dự án:** Adaptive Dashboard Research  
**Thời điểm thực hiện:** 2026-12-10 10:04–10:08 (UTC+7)  
**Chế độ kiểm toán:** Strict READ-ONLY (không sửa code/config, không migration, không build/deploy/restart, không dọn disk, không thao tác Git, không lộ secret).

---

## 1. Executive Summary

Kiểm tra tiền triển khai (Deployment Preflight) đã được thực hiện đầy đủ trên 9 hạng mục (`1A`–`1I`) với bằng chứng thu thập trực tiếp từ hệ thống hiện tại.

- **Tổng hợp trạng thái:** **4 PASS / 4 WARNING / 1 BLOCKER**
- **Kết luận cho Bước 2 (BUILD):** **NO-GO** *(bị chặn bởi **1 BLOCKER** tại hạng mục `ActivePhase` theo quy tắc cổng kiểm soát, kèm rủi ro dung lượng ổ đĩa `C:\` chỉ còn `7.45 GB` / `1.64%` trước khi build Docker image)*.
- **Điểm đạt chuẩn nền tảng:** Live DB (`adaptive_dashboard_db`) đã đạt Preflight SQL 100% (`exit code 0`, Blocks 8–16 PASS), hai tag rollback `pre-pilot-20261210` khớp tuyệt đối SHA-256 với container đang chạy, file backup DB nguyên vẹn SHA-256 và đọc TOC thành công, cả 4 container đang hoạt động ổn định với `RestartCount = 0`.
- **Điểm chặn bắt buộc xử lý trước khi tiếp tục:** `.env` hiện **chưa khai báo `EXPERIMENT_ACTIVE_PHASE`** (`<UNSET>`), trong khi `docker-compose.yml` đặt mặc định `${EXPERIMENT_ACTIVE_PHASE:-PILOT}`. Nếu triển khai tiếp mà không đặt rõ `EXPERIMENT_ACTIVE_PHASE=MAIN`, backend mới sẽ tự động chạy ở `PILOT` trước khi có phê duyệt Bước 7.

---

## 2. Phạm vi và giới hạn READ-ONLY

- **Đã thực hiện:** Kiểm tra Git/file scope, kiểm tra metadata + chạy lại Preflight SQL chỉ đọc trên Live DB, đối chiếu image backup & container, kiểm tra file backup DB + `pg_restore --list`, kiểm tra trạng thái/network/IP 4 container, đọc riêng biến non-secret `EXPERIMENT_ACTIVE_PHASE` / `MinLearningSeconds`, đọc cấu hình Nginx + `nginx -t` trên `adaptive-tls-proxy`, kiểm tra ổ `C:\` + `docker system df`, và đếm tổng hợp (không PII) tài khoản `ACTIVE` phục vụ kế hoạch Smoke Test.
- **Tuyệt đối không thực hiện:** Không sửa bất kỳ file source code, `.env`, `docker-compose.yml`, Nginx config hay SQL nào; không chạy migration Up/Down; không build/deploy/restart/recreate container; không xóa image/cache/backup (`prune`); không bật `PILOT`; không tạo tài khoản; không gửi request ghi dữ liệu Live DB; không commit/push/reset/checkout/stash Git; không đọc/in password, JWT secret, connection string hay SMTP credential.

---

## 3. Bước 1A – Git Diff và Source Scope

- **Branch hiện tại:** `main`
- **Commit HEAD:** `f3005bd` (`Initial commit: Adaptive Dashboard Research`, 2026-11-23)
- **Tổng số mục trong `git status --short`:** **18 mục** (khớp đúng baseline dự án):
  - **Modified (tracked — 2 file):**
    - `.gitignore` (+12 / -2 dòng: bổ sung `.dotnet_home/`, `*.tsbuildinfo`, và nhóm loại trừ backup DB `backend/backup_*.sql`, `*backup*.sql`, `*.sql.bak`, `*.dump`, `backups/`).
    - `README.md` (+69 / -16 dòng: cập nhật tài liệu kiến trúc, thuật toán, vai trò, cổng Docker Compose và cảnh báo không dùng `down -v`).
  - **Deleted / Added (staged):** `0` file.
  - **Untracked (16 mục baseline):** `.dockerignore`, `.env.example`, `AUTH-AND-ACCOUNT-MANAGEMENT-AUDIT.md`, `DOCKER-NETWORK-REMEDIATION-REPORT.md`, `FINAL-PRE-DEPLOYMENT-AUDIT.md`, `FRONTEND-UI-QUALITY-AUDIT-REPORT.md`, `UI-RESTORATION-REPORT.md`, `ai-service/`, `backend/`, `data/`, `docker-compose.yml`, `docs/`, `frontend/`, `requirements.txt`, `results/`, `scripts/`.
- **Xác minh phạm vi thay đổi sau lần build image gần nhất (`2026-12-09 19:21:39 +0700`):**
  - Toàn bộ thay đổi sau mốc build `pre-pilot-20261210` đều nằm trong phạm vi Phase 4.3B (B1–B13, migration `005`, snapshot sync markers, `000_Preflight_InspectSchemaAndData.sql` bản đã sửa Block 11f, `docker-compose.yml` bổ sung `ExperimentSettings__ActivePhase`), Legacy Freeze Bug Fix (`backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` dòng 1909–1955 + `backend/AdaptiveDashboard.Tests/Phase43B2D2LearningTests.cs` tests `B2_05`–`B2_08`), và bộ báo cáo `docs/research/phase-4.3-experiment-implementation/*.md`.
  - Ngoài ra có file biên dịch tạm `frontend/tsconfig.tsbuildinfo` (đã nằm trong `.gitignore` mục `*.tsbuildinfo`).
- **Kiểm tra secret & file nhạy cảm:**
  - `git check-ignore -v` xác nhận `.env` bị ignore bởi `.gitignore:2` và `backups/live_db_pre_005_20261210_074714.dump` bị ignore bởi `.gitignore:41`.
  - Danh sách file untracked không bị ignore chỉ có 2 file mẫu `.env.example` và `frontend/.env.example` (chỉ chứa giá trị placeholder `ChangeMe_DevOnly_2026!`, `REPLACE_WITH_...`, không chứa credential thật).
  - Quét mã nguồn `backend/AdaptiveDashboard.Backend` và `frontend/src` tìm chuỗi mật khẩu/khóa cứng cho đúng 1 kết quả tại `Security/JwtSigningKeyResolver.cs:27` — đây là hằng số trong danh sách thu hồi `CompromisedSigningKeys` dùng để **chặn fail-fast** khóa cũ bị lộ trước Phase 4.1 (không phải secret đang sử dụng). Không phát hiện dấu hiệu secret thật bị đưa vào source.
- **Đánh giá (`WARNING`):** Không có secret bị lộ, phạm vi sửa đổi hợp lý; đánh dấu `WARNING` vì toàn bộ `backend/`, `frontend/`, `docker-compose.yml` đang untracked từ sau commit đầu `f3005bd`, nên Git không cung cấp lịch sử diff tự động cho Phase 4.3B/Legacy Freeze Fix (cần theo dõi qua mốc build và báo cáo; cân nhắc commit có kiểm soát ở giai đoạn phù hợp ngoài phạm vi bước này).

---

## 4. Bước 1B – Live DB Schema và Migration Verification

Đã kiểm tra trực tiếp trên container `adaptive_dashboard_db` (chỉ đọc):

1. **Trạng thái kết nối:** `pg_isready` trả `/var/run/postgresql:5432 - accepting connections` (`exit code 0`); phiên bản `PostgreSQL 16.15` (Alpine); `current_database() = adaptive_dashboard_db`, `current_user = adaptive_user`.
2. **Migration history (`__EFMigrationsHistory`):** Đúng **1 dòng** `20261123144734_InitialAdaptiveDashboardSchema` (`ProductVersion = 10.0.0`), đúng chuẩn `DATABASE-PROVISIONING.md`.
3. **Thành phần từ migration `000_Phase1_Phase2_PrerequisiteSchema_Up.sql`:**
   - `ExperimentSessions."ExperimentPhase"`: `character varying(20)`, `is_nullable = NO`, `DEFAULT 'MAIN'::character varying`.
   - `ExperimentSessions."ShowExplanations"`: `boolean`, `is_nullable = NO`, `DEFAULT true`.
   - `CK_ExperimentSessions_ExperimentPhase`: `CHECK ((("ExperimentPhase")::text = ANY ((ARRAY['PILOT'::character varying, 'MAIN'::character varying])::text[])))`.
   - `CK_Recommendations_ModelName`: đủ **7 model** (`PopularityBased`, `RoleBased`, `HybridWeightedRanking`, `RecencyAwareRanking`, `GRU4Rec`, `SASRec`, `RoleAwareSASRec`).
4. **Thành phần từ migration `005_Phase43_D2Learning_Up.sql`:**
   - `ExperimentSessions."D2LearningStartedAt"`: `data_type = timestamp with time zone` (`timestamptz`), `is_nullable = YES`, `column_default = NULL`.
5. **Xác minh phiên bản Preflight SQL & chạy trực tiếp trên Live DB:**
   - File `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Preflight_InspectSchemaAndData.sql` đang ở đúng phiên bản đã sửa Block 11f (regex chấp nhận `>= 1` & `<= 4` của PostgreSQL 16), tăng cường Block 8b/8c và Block 16 (`is_nullable = 'YES'`).
   - Đã thực thi trực tiếp với `-v ON_ERROR_STOP=1`:
     - **Exit code:** **`0`** (0 lỗi, 0 cảnh báo).
     - **Phần 1 (Mục 1–7):** `0` dòng `EvaluatedCondition` sai domain, `0` cặp survey trùng, `521` dòng `Recommendations` hợp lệ, `3` dòng `ExperimentSurveyResponses` hợp lệ.
     - **Phần 2 (Fail-closed Blocks 8–16 — 9/9 khối `DO`):**
       - Block 8 (`000_Prerequisite`: cột + 7 model + `CK_ExperimentSessions_ExperimentPhase`): **PASS**
       - Block 9 (`000_Baseline`): **PASS**
       - Block 10 (`001_GroupA_MultiConditionSurveys`): **PASS**
       - Block 11 (`002_Phase42_ExperimentControl`, gồm Block 11f `CK_ExperimentResults_SeqIndex`): **PASS**
       - Block 12 (`003_Phase42_TaskValidation`): **PASS**
       - Block 13 (`004_Phase42_InteractionSessionLinkage`): **PASS**
       - Block 14 (Data domain integrity trên 8 cột): **PASS**
       - Block 15 (`__EFMigrationsHistory` đúng 1 dòng initial): **PASS**
       - Block 16 (`005_Phase43_D2Learning`: `D2LearningStartedAt` `timestamptz`, `is_nullable = YES`): **PASS**
- **Đánh giá (`PASS`):** Live DB sẵn sàng 100% về mặt schema cho Phase 4.3B.

---

## 5. Bước 1C – Backup Image Verification

| Dịch vụ | Tag rollback (`pre-pilot-20261210`) | Image ID của tag | Image ID container đang chạy | `RepoDigests` | Kết quả đối chiếu |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **Backend** | `adaptivedashboardresearch-backend:pre-pilot-20261210` | `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280` | `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280` | `[]` (build local) | **KHỚP 100%** |
| **Frontend** | `adaptivedashboardresearch-frontend:pre-pilot-20261210` | `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5` | `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5` | `[]` (build local) | **KHỚP 100%** |

- Cả hai tag `:latest` hiện cũng đang trỏ cùng 2 Image ID trên (`Created`: `2026-12-09T12:21:39Z` và `2026-12-09T12:21:59Z`). Khi build Bước 2, `:latest` sẽ cập nhật sang image mới trong khi `:pre-pilot-20261210` tiếp tục trỏ cố định về 2 Image ID rollback ở trên.
- **Đánh giá (`PASS`):** Đường lùi rollback image nguyên vẹn 100%.

---

## 6. Bước 1D – Database Backup Verification

- **Đường dẫn:** `C:\Users\ADMIN\Documents\AdaptiveDashboardResearch\backups\live_db_pre_005_20261210_074714.dump`
- **Tồn tại:** `True`
- **Kích thước:** `200,767 bytes` (`196.06 KB`)
- **Magic header:** `PGDMP` (PostgreSQL Custom Archive)
- **SHA-256 thực tế:** `3ffb3148a1829488e54145d0eade73a2835a7becd5dc696305bc2db8ccd2a267` (**khớp 100%** giá trị đã ghi nhận)
- **Kiểm tra `pg_restore --list`:**
  - **Exit code:** `0` (`259` dòng xuất ra)
  - **Metadata archive:** `Archive created at 2026-12-10 00:47:28 UTC`, `dbname: adaptive_dashboard_db`, `TOC Entries: 248`, `Compression: gzip`, `Dump Version: 1.15-0`, `Format: CUSTOM`, `Dumped from database version: 16.15`.
- **Giới hạn diễn giải:** `pg_restore --list` trong bước này chỉ xác minh cấu trúc header/TOC có thể đọc hợp lệ, không đồng nghĩa kiểm tra restore hoàn chỉnh *(khả năng restore thực tế đã được diễn tập riêng ở bước trước trên container test `restore_verify_20261210`, không thực hiện lại trong Bước 1 này)*.
- **Đánh giá (`PASS`):** File backup DB tồn tại, nguyên vẹn SHA-256 và đọc metadata thành công.

---

## 7. Bước 1E – Container và Network Verification

| Container | Container ID (short) | Image ID (short) | Status / Health | StartedAt (UTC) | RestartCount | Network & IP nội bộ | Cổng publish |
| :--- | :--- | :--- | :--- | :--- | :---: | :--- | :--- |
| `adaptive_dashboard_db` | `6680700bab86` | `81bd698b4594` (`postgres:16-alpine`) | `running` / `healthy` | `2026-12-09T10:55:53Z` | `0` | `adaptive_dashboard_network` (`10.88.0.2`) | `0.0.0.0:5442->5432` |
| `adaptive_dashboard_backend` | `8f214bed687a` | `b8aeb1ca1a56` | `running` / `healthy` | `2026-12-09T12:30:12Z` | `0` | `adaptive_dashboard_network` (`10.88.0.3`) | `0.0.0.0:5005->5000` |
| `adaptive_dashboard_frontend` | `d51fe305f608` | `ab9971daaf9d` | `running` / `healthy` | `2026-12-09T12:32:01Z` | `0` | `adaptive_dashboard_network` (`10.88.0.4`) | `0.0.0.0:3005->3000` |
| `adaptive-tls-proxy` | `9ac755446ffe` | `3dd08163706a` (`nginx:alpine`) | `running` / `none` *(không định nghĩa healthcheck)* | `2026-12-09T10:58:32Z` | `0` | `bridge` (`172.17.0.3`) | `0.0.0.0:443->443` |

- **Xác minh:**
  - `db`, `backend`, `frontend` đều `running (healthy)`, cùng kết nối trên `adaptive_dashboard_network` (`10.88.0.0/24`), `RestartCount = 0`.
  - `adaptive-tls-proxy` đang `running` với `RestartCount = 0`, gắn trên mạng mặc định `bridge` (`172.17.0.3`) và trỏ tới host port `3005` (`host.docker.internal:3005`).
  - Không có container bất thường hay restart loop. Bảng trên là baseline để đối chiếu sau Bước 4–5.
- **Đánh giá (`PASS`):** Hệ sinh thái container hiện tại ổn định.

---

## 8. Bước 1F – ActivePhase Safety Check

Kiểm tra riêng duy nhất khóa cấu hình non-secret `EXPERIMENT_ACTIVE_PHASE` / `ExperimentSettings__ActivePhase` (không đọc/in bất kỳ secret nào):

| Nguồn cấu hình | Giá trị thực tế |
| :--- | :--- |
| File `.env` (`EXPERIMENT_ACTIVE_PHASE`) | **`<UNSET>`** *(không có dòng khai báo)* |
| `docker-compose.yml` dòng 47 (`backend`) | `ExperimentSettings__ActivePhase: ${EXPERIMENT_ACTIVE_PHASE:-PILOT}` |
| `appsettings*.json` (`ExperimentSettings:ActivePhase`) | **`<UNSET>`** *(mặc định trong code `ExperimentsController.cs:40–42` là `MAIN` nếu env không truyền, nhưng Compose sẽ truyền `PILOT`!)* |
| Container `adaptive_dashboard_backend` đang chạy (`ExperimentSettings__ActivePhase`) | **`<UNSET>`** *(container được tạo trước khi dòng 47 được thêm vào `docker-compose.yml`)* |

- **Phân tích rủi ro:** Vì `.env` không khai báo `EXPERIMENT_ACTIVE_PHASE`, ngay khi Bước 4 chạy `docker compose up -d backend`, Docker Compose sẽ nội suy `${EXPERIMENT_ACTIVE_PHASE:-PILOT}` thành **`PILOT`** và truyền `ExperimentSettings__ActivePhase=PILOT` vào container backend mới — **tự động bật `PILOT` trước khi được phê duyệt ở Bước 7**.
- **Đánh giá (`BLOCKER`):** Đúng theo tiêu chí mục 9 (`UNSET` hoặc rỗng ⇒ **BLOCKER**). Bắt buộc phải được người dùng phê duyệt riêng việc thêm `EXPERIMENT_ACTIVE_PHASE=MAIN` vào `.env` (hoặc điều chỉnh `docker-compose.yml`) trước khi cho phép tiến hành triển khai theo kế hoạch giữ `MAIN` trong suốt Build, Deploy và Smoke Test.

---

## 9. Bước 1G – TLS Proxy Configuration Audit

Kiểm tra read-only container `adaptive-tls-proxy`:

1. **Phiên bản & kiểm tra cú pháp:** `nginx/1.31.6`; `nginx -t` báo `syntax is ok` và `test is successful` (`exit code 0`, không reload/restart).
2. **File cấu hình thực tế:** `/etc/nginx/nginx.conf` nạp `/etc/nginx/conf.d/default.conf` (bind mount read-only từ `C:/certs/adaptive-dashboard/tls-proxy.conf`, `RW=false`).
3. **Cấu hình upstream của `adaptive-tls-proxy`:**
   - `listen 443 ssl; server_name adaptive-dashboard.local;`
   - `location / { proxy_pass http://host.docker.internal:3005; ... proxy_set_header X-Forwarded-Proto https; }`
   - **Không có `resolver` directive**, không dùng biến động cho `proxy_pass`, và không nằm trên `adaptive_dashboard_network`.
4. **Phân tích rủi ro `502 Bad Gateway` khi recreate `backend` / `frontend`:**
   - **Tầng `adaptive-tls-proxy` → `frontend`:** Do `adaptive-tls-proxy` gọi qua `http://host.docker.internal:3005` (cổng host Docker Desktop ánh xạ tới `frontend:3000`) chứ **không** kết nối trực tiếp tới IP container `10.88.0.4`, nên việc recreate `adaptive_dashboard_frontend` và đổi IP nội bộ trên `adaptive_dashboard_network` **không làm vỡ** ánh xạ `host.docker.internal:3005` (rủi ro `502` từ IP cache của TLS proxy khi recreate container là **thấp**; chỉ bị ngắt tức thời trong vài giây container `frontend` dừng/khởi động lại).
   - **Tầng `frontend` (`frontend/nginx.conf:28`) → `backend` (phát hiện bổ sung quan trọng):** Trong `frontend/nginx.conf`, dòng 28 dùng `proxy_pass http://backend:5000/api/;` và **không có `resolver 127.0.0.11` hay biến động**. Do đó, trong khoảng thời gian **giữa Bước 4 (recreate `backend`) và Bước 5 (recreate `frontend`)**, nếu `adaptive_dashboard_backend` nhận IP mới khác `10.88.0.3`, container `frontend` cũ sẽ cache IP cũ và trả **`502 Bad Gateway`** cho `/api/*` cho tới khi Bước 5 recreate `adaptive_dashboard_frontend` (khi đó `frontend` mới sẽ phân giải lại DNS `backend` thành công).
   - Ngoài ra, `adaptive-tls-proxy` chưa có `resolver` directive (nếu về sau đổi sang dùng tên service Docker) và chưa có Docker `HEALTHCHECK`.
- **Đánh giá (`WARNING`):** Không chặn việc build, nhưng cần lưu ý khoảng cửa sổ có thể `502` trên `/api/*` qua `frontend` giữa Bước 4 và Bước 5 (nên chuyển sang Bước 5 sớm sau khi Bước 4 đạt healthcheck, hoặc phê duyệt bổ sung `resolver 127.0.0.11 valid=10s` vào `frontend/nginx.conf` ở một quyết định riêng trước khi build).

---

## 10. Bước 1H – Host Disk và Docker Storage Assessment

1. **Dung lượng ổ đĩa host `C:\` (thời điểm hiện tại):**
   - Tổng dung lượng: `455.11 GB`
   - Dung lượng trống: **`7.45 GB` (`1.64%`)** *(đã giảm `0.57 GB` so với mức `8.02 GB` ghi nhận đầu phiên)*
2. **Thống kê `docker system df`:**

| Loại lưu trữ | Tổng số lượng | Đang hoạt động | Tổng dung lượng | Có thể thu hồi (Reclaimable) |
| :--- | :---: | :---: | :---: | :---: |
| **Images** | `200` | `28` | `21.99 GB` | `14.98 GB` (`68%`) |
| **Containers** | `32` | `25` | `1.853 MB` | `401.2 kB` (`21%`) |
| **Local Volumes** | `68` | `15` | `3.989 GB` | `3.09 GB` (`77%`) |
| **Build Cache** | `698` | `0` | `14.66 GB` | `14.66 GB` (`100%`) |

3. **Đánh giá rủi ro cho Bước 2 (Build):**
   - Build đa tầng cho `.NET 10 SDK` backend (`~268 MB` runtime image, cộng các layer SDK/NuGet/build context) và `Node/Vite` frontend (`~64 MB` runtime image, cộng `node_modules` trong stage build) trên Docker Desktop WSL2 sẽ tăng dung lượng file đĩa ảo Docker (`ext4.vhdx` trên `C:\`) nếu cache miss hoặc tạo nhiều intermediate layers.
   - Mức trống **`7.45 GB` (`1.64%`)** trên ổ hệ thống `C:\` là **rất sát ngưỡng rủi ro** (vừa dễ gây lỗi `no space left on device` trong lúc build, vừa ảnh hưởng ổn định Windows/WSL2/PostgreSQL). Chưa đủ căn cứ chắc chắn để kết luận an toàn tuyệt đối cho quá trình build nếu không giải phóng thêm không gian.
   - **Đề xuất ngưỡng an toàn để người dùng quyết định:** Nên đảm bảo tối thiểu **`15–20 GB`** trống trên `C:\` trước khi build (có thể giải phóng dung lượng file ngoài dự án trên Windows, hoặc phê duyệt riêng thao tác dọn có chọn lọc `Build Cache` `14.66 GB` — tuyệt đối giữ nguyên backup DB `backups/` và 2 tag `pre-pilot-20261210`).
- **Đánh giá (`WARNING`):** Chưa thực hiện bất kỳ thao tác `prune`/xóa nào; chờ người dùng quyết định có giải phóng ổ đĩa trước Bước 2 hay chấp nhận rủi ro với `7.45 GB` trống.

---

## 11. Bước 1I – Smoke Test Readiness Review (Chỉ lập kế hoạch, chưa thực thi)

1. **Trạng thái tài khoản trên Live DB (chỉ đếm tổng hợp, không PII):**

| Vai trò (`RoleCode`) | Tài khoản thật `ACTIVE` + đã xác thực email | Tài khoản demo đã vô hiệu (`DEMO_DISABLED`) |
| :--- | :---: | :---: |
| `ADMIN` | **`1`** | `1` |
| `LEADERSHIP` | `0` | `1` |
| `LECTURER` | `0` | `2` |
| `STUDENT` | `0` | `12` |

   - Xác nhận toàn bộ **`16/16` tài khoản demo** đã bị vô hiệu hóa đúng thiết kế (JWT trả `401`).
   - Hiện chỉ có **`1` tài khoản thật `ACTIVE` đã xác thực email** (vai trò `ADMIN`). Không tạo tài khoản Pilot/participant mới. Trong code (`ExperimentsController.cs:2467`), `ADMIN` được ánh xạ sang `LeadershipRoleId` khi vận hành phiên thực nghiệm và có quyền truy cập `/api/experiments/metrics` (M10).
2. **Cấu hình runtime liên quan thực nghiệm:**
   - `ExperimentSettings:MinLearningSeconds`: không đặt trong `.env`, `appsettings*.json` hay container → dùng mặc định code **`180` giây** (`ExperimentsController.cs:48`).
   - `ExperimentSettings:EnforceControlledProtocol`: không đặt override → dùng mặc định code **`true`** (`ExperimentsController.cs:35`).
   - **Hệ quả cho Bước 6:** Gọi `POST /api/experiments/sessions/{id}/d2-stage/freeze` trước 180 giây sẽ bắt buộc trả **`409 Conflict`** kèm `remainingSeconds > 0`; để kiểm chứng chuyển trạng thái freeze `200 OK` trên Live (không đổi config) sẽ cần chờ đủ **180 giây thực tế**.
3. **Danh mục chức năng & endpoint cần smoke test ở Bước 6:**
   - **Read-only / không ghi dữ liệu thực nghiệm:** `GET /api/health` (qua `:5005`, `:3005/api/health`, `https://adaptive-dashboard.local/api/health`), đăng nhập `POST /api/auth/login` (tài khoản `ADMIN` thật) + kiểm tra demo account bị từ chối `401`, `GET /api/experiments/tasks`, `GET /api/experiments/sessions/me/survey-status`, `GET /api/experiments/metrics?format=json&phase=PILOT` & `phase=MAIN` (M10 JSON/CSV).
   - **Có ghi dữ liệu lên Live DB (cần kiểm soát vệ sinh dữ liệu):**
     - `POST /api/experiments/sessions` (tạo phiên controlled 4 điều kiện — ghi `ExperimentSessions` + `ExperimentSubjectMappings`).
     - Chuyển/chặn chế độ D0/D1/D2, gọi `GET/POST /api/recommendations/*` (kiểm tra khóa thuật toán `A3`, ẩn explanation ở `D2_OFF`, hiện ở `D2_ON`, Accept idempotent / Undo — ghi `Recommendations`, `RecommendationFeedbacks`).
     - `POST /api/interactions` (kiểm tra telemetry linkage `ExperimentSessionId`, `ExperimentTaskId`, `d2Stage` — ghi `UserInteractions`).
     - `POST /api/experiments/sessions/{id}/d2-stage/freeze` (kiểm tra `409` < 180s; sau ≥ 180s trả `200` `EVALUATION`).
     - `POST /api/experiments/sessions/{id}/tasks/{code}/start`, `POST /api/experiments/results`, `POST /api/experiments/sessions/{id}/survey` (ghi `ExperimentResults`, `ExperimentSurveyResponses`).
     - `POST /api/experiments/sessions/{id}/abort` (hủy sạch phiên smoke nếu chỉ chạy 1 phần để không khóa `IN_PROGRESS` cho tài khoản).
4. **Cách cô lập dữ liệu Smoke Test khỏi dữ liệu Pilot:**
   - Khi đặt `EXPERIMENT_ACTIVE_PHASE=MAIN` trong suốt Bước 4–6, phiên smoke test sẽ có `ExperimentPhase = 'MAIN'`.
   - Khi bật `PILOT` ở bước sau và trích xuất M10 bằng `?phase=PILOT` (`results`, `surveys`, `feedbacks`), toàn bộ dữ liệu smoke test (`phase=MAIN`) được **lọc tách hoàn toàn**, đồng thời nếu gọi `POST .../abort` sau smoke test, phiên đó còn bị loại khỏi bảng đếm cân bằng 12 block (`Status != 'ABORTED'` trong `ExperimentControlService.cs:175`).
- **Đánh giá (`WARNING`):** Sẵn sàng về thiết kế, nhưng cần người dùng xác nhận rõ tài khoản `ADMIN` sẽ dùng cho smoke test, chấp nhận ghi dữ liệu smoke dưới `phase=MAIN` (và abort/ghi nhận mã phiên sau test), và thống nhất có chờ đủ 180s thực tế để test freeze `200 OK` hay không.

---

## 12. Ma trận tổng hợp PASS / WARNING / BLOCKER

| Hạng mục | Trạng thái | Bằng chứng thực tế | Rủi ro |
| :--- | :---: | :--- | :--- |
| **Git scope (1A)** | **WARNING** | Branch `main` (`f3005bd`); 2 file tracked `M` (`.gitignore`, `README.md`), 16 mục untracked baseline; `.env` & `backups/` được ignore đúng; 0 secret thật trong source (`JwtSigningKeyResolver.cs:27` là denylist khóa đã thu hồi). | Không có Git commit diff tự động cho source Phase 4.3B/Legacy Freeze Fix do `backend/` & `frontend/` đang untracked. |
| **Live DB (1B)** | **PASS** | PostgreSQL `16.15` accepting connections; đúng `adaptive_dashboard_db`; `__EFMigrationsHistory = 1`; đủ cột/constraint `000` & `005`; `000_Preflight_InspectSchemaAndData.sql` chạy trực tiếp đạt **`exit code 0`**, **9/9 Blocks 8–16 PASS**. | Thấp — schema sẵn sàng cho Phase 4.3B. |
| **Backup image (1C)** | **PASS** | `pre-pilot-20261210` backend (`b8aeb1ca1a56...`) và frontend (`ab9971daaf9d...`) khớp 100% full SHA-256 với 2 container đang chạy. | Thấp — rollback image sẵn sàng. |
| **Backup DB (1D)** | **PASS** | `backups/live_db_pre_005_20261210_074714.dump` tồn tại (`200,767 bytes`), `PGDMP`, SHA-256 khớp 100% `3ffb3148...a267`, `pg_restore --list` `exit code 0` (`248` TOC entries). | Thấp *(riêng `--list` chỉ kiểm tra TOC; restore thực tế đã diễn tập trước đó ở test DB cô lập)*. |
| **Containers/network (1E)** | **PASS** | `db` (`10.88.0.2`), `backend` (`10.88.0.3`), `frontend` (`10.88.0.4`) đều `healthy` trên `adaptive_dashboard_network`; `adaptive-tls-proxy` `running` trên `bridge` (`172.17.0.3`, `:443`); tất cả `RestartCount = 0`. | Thấp — không có restart loop hay bất thường. |
| **ActivePhase (1F)** | **BLOCKER** | `.env`: `EXPERIMENT_ACTIVE_PHASE=<UNSET>`; container backend hiện tại: `<UNSET>`; `docker-compose.yml:47`: `${EXPERIMENT_ACTIVE_PHASE:-PILOT}`. | **CAO:** Deploy Bước 4 sẽ **tự động kích hoạt `PILOT`** trước khi có phê duyệt Bước 7 nếu không đặt `EXPERIMENT_ACTIVE_PHASE=MAIN`. |
| **TLS proxy (1G)** | **WARNING** | `adaptive-tls-proxy` (`nginx/1.31.6`, `nginx -t` PASS) proxy qua `http://host.docker.internal:3005`, không `resolver`, không healthcheck; `frontend/nginx.conf:28` proxy `http://backend:5000/api/` không có `resolver 127.0.0.11`. | Trung bình — TLS proxy không bị 502 do đổi IP `frontend`, nhưng `frontend` cũ có thể trả `502` trên `/api/*` trong khoảng giữa Bước 4 và Bước 5 nếu IP `backend` đổi (hết khi Bước 5 recreate `frontend`). |
| **Disk space (1H)** | **WARNING** | Ổ `C:\` còn trống **`7.45 GB` / `455.11 GB` (`1.64%`)**; Docker chiếm ~`40.6 GB` (gồm `14.66 GB` Build Cache và `14.98 GB` Images reclaimable). | Trung bình–Cao — nguy cơ cạn đĩa ổ `C:\` khi build `.NET 10` + `Node/Vite` hoặc làm phình đĩa ảo Docker Desktop. |
| **Smoke test readiness (1I)** | **WARNING** | `16` demo accounts đã vô hiệu; chỉ có `1` tài khoản thật `ACTIVE` (`ADMIN`); `MinLearningSeconds = 180`s, `EnforceControlledProtocol = true`. | Trung bình — cần chốt tài khoản `ADMIN`, quy ước cô lập/dọn dữ liệu smoke dưới `phase=MAIN`, và thời gian chờ 180s cho Freeze D2. |

**Tổng kết:** `4 PASS` | `4 WARNING` | `1 BLOCKER`

---

## 13. Kết luận GO / NO-GO cho Bước 2 (BUILD)

### **KẾT LUẬN: NO-GO** *(tạm dừng trước Bước 2 – BUILD)*

- **Lý do chặn trực tiếp (BLOCKER):** Hạng mục **1F – ActivePhase** bị `BLOCKER` do `.env` chưa khai báo `EXPERIMENT_ACTIVE_PHASE`, trong khi `docker-compose.yml` có giá trị mặc định `PILOT`. Theo quy tắc mục 13, không chuyển sang Bước 2 khi còn `BLOCKER`.
- **Rủi ro lớn thứ hai ngay ở Bước 2 (WARNING):** Dung lượng ổ `C:\` chỉ còn **`7.45 GB` (`1.64%`)**, cần người dùng quyết định có giải phóng thêm dung lượng trước khi build Docker image hay không.

---

## 14. Các quyết định cần người dùng phê duyệt trước khi chuyển sang Bước 2

1. **[BẮT BUỘC — Giải quyết BLOCKER 1F] Cấu hình `EXPERIMENT_ACTIVE_PHASE=MAIN`:**
   - Phê duyệt thêm dòng `EXPERIMENT_ACTIVE_PHASE=MAIN` vào `.env` (chỉ thêm đúng 1 biến này, không thay đổi biến khác) trước khi bước sang Build & Deploy, để đảm bảo Bước 4–6 chạy chắc chắn ở `MAIN` và chỉ bật `PILOT` sau Bước 7.
2. **[KHUYẾN NGHỊ CAO — Xử lý WARNING 1H] Dung lượng ổ đĩa `C:\` (`7.45 GB` / `1.64%` trống):**
   - Chọn một trong hai: (a) người dùng tự giải phóng thêm dung lượng trên `C:\` (hoặc phê duyệt riêng lệnh dọn `docker builder prune` để thu hồi tối đa ~`14.66 GB` build cache cũ mà không đụng bất kỳ image/tag/volume/backup nào), **hoặc** (b) chấp nhận rủi ro build với `7.45 GB` trống hiện tại.
3. **[TÙY CHỌN — Xử lý WARNING 1G] Cửa sổ `502` trên `frontend/nginx.conf` giữa Bước 4 và Bước 5:**
   - Chọn: (a) giữ nguyên `frontend/nginx.conf` và chấp nhận khả năng gián đoạn `/api/*` vài phút giữa Bước 4 và Bước 5 (sẽ hết ngay khi Bước 5 deploy `frontend` mới), **hoặc** (b) phê duyệt bổ sung `resolver 127.0.0.11 valid=10s` + biến upstream động vào `frontend/nginx.conf` trước khi build ở Bước 2.
4. **[XÁC NHẬN CHO BƯỚC 6 — WARNING 1I] Phạm vi Smoke Test trên Live:**
   - Xác nhận dùng tài khoản `ADMIN` thật hiện có dưới `EXPERIMENT_ACTIVE_PHASE=MAIN`, chấp nhận chờ đủ 180s thật để xác minh Freeze D2 `409 → 200`, và gọi `abort` (hoặc ghi nhận mã phiên smoke) sau khi hoàn tất để giữ sạch thống kê.
5. **[GHI NHẬN — WARNING 1A] Trạng thái Git untracked:**
   - Xác nhận tiếp tục giữ nguyên baseline Git hiện tại (không commit/push trong quá trình Phase 4.3C).
