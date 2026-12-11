# PHASE 4.3C – STEP 6A: ZERO-WRITE STRICT READ-ONLY SMOKE TEST REPORT

- **Dự án:** `AdaptiveDashboardResearch`
- **Giai đoạn:** `PHASE 4.3C – STEP 6A` (Zero-Write Strict Read-Only Smoke Test)
- **Thời điểm thực hiện:** `2026-12-10 14:10–14:13 +07:00` (`07:10–07:13 UTC`)
- **Môi trường kiểm thử:** Live Docker stack (`adaptive_dashboard_db`, `adaptive_dashboard_backend`, `adaptive_dashboard_frontend`, `adaptive-tls-proxy`)
- **Chế độ thực thi:** **STRICT ZERO-WRITE / READ-ONLY** — Không đăng nhập, không kích hoạt OTP/SMTP, không mở Dashboard UI đã xác thực, không gọi GET lazy-init, không ghi dữ liệu Live DB, không sửa code/config, không migration, không restart/recreate container, không bật `PILOT`.
- **Kết luận tổng thể:** **PASS (với các WARNING về phạm vi loại trừ có chủ đích và quan sát hạ tầng không chặn)** — **0 BLOCKER**

---

## 1. Tóm tắt điều hành (Executive Summary)

Toàn bộ các bài kiểm tra khói chỉ đọc tuyệt đối (Zero-Write Strict Read-Only Smoke Test) trên hệ thống mới deploy ở **STEP 4 (Backend)** và **STEP 5 (Frontend)** đã **ĐẠT (PASS)**:

- **Health 3 tầng (`:5005` → `:3005` → `https://adaptive-dashboard.local:443`):** **3/3 HTTP 200**, trả về trạng thái `healthy`, `.NET 10.0 (ASP.NET Core)`, `PostgreSQL 16`, đủ 7 nhóm tính năng.
- **SPA, Client Routes & Static Assets qua TLS (`:443`):** **6/6 route SPA** (`/`, `/login`, `/leadership`, `/lecturer`, `/student`, `/admin/accounts`) trả về `HTTP 200` (`820 bytes`, `text/html`); bundle chính `index-DntC42_0.js` (`643,308 bytes`) và `index-38ariG08.css` (`9,878 bytes`) tải thành công `HTTP 200`; các TLS security headers (`Strict-Transport-Security`, `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`) được áp dụng đầy đủ.
- **HTTPS Enforcement Guard (`SECURITY_ENFORCE_HTTPS=true`):** Plain HTTP tới endpoint bảo vệ (`/api/auth/me`) bị chặn đúng bằng **`HTTP 426 Upgrade Required`** ở cả cổng backend (`:5005`) và frontend proxy (`:3005`).
- **Unauthenticated Authorization Guards qua TLS (`:443`):** **15/15 endpoint GET được bảo vệ** trả về đúng **`HTTP 401 Unauthorized`**, không rò rỉ dữ liệu, không lỗi `500`/`502`.
- **Unknown API Route Guard:** `GET /api/non-existent-smoke-probe` trả về đúng **`HTTP 404 Not Found`** (không lỗi `500`/`502`).
- **Chứng minh Zero-Write Live DB:** Đối chiếu **14/14 bộ đếm bản ghi** trên Live DB `adaptive_dashboard_db` **TRƯỚC và SAU** kiểm thử khớp **100% (Δ = 0 trên toàn bộ các bảng)**, `pilot_sessions = 0`, `LoginOtpChallenges = 2`, `UserInteractions = 124`, `ExperimentSessions = 9`.
- **Tính toàn vẹn runtime & bảo toàn rollback:** `ExperimentSettings__ActivePhase = MAIN`; 4/4 container giữ nguyên Container ID, Image ID, `StartedAt`, `RestartCount = 0`; 2 backup image `:pre-pilot-20261210` và file backup DB (`200,767 bytes`, SHA-256 khớp tuyệt đối) nguyên vẹn; ổ `C:\` còn `17.77 GB` trống (`≥ 15 GB`).

---

## 2. Phạm vi & Rào chắn Zero-Write đã tuân thủ

| Quy tắc bảo vệ | Trạng thái tuân thủ | Bằng chứng |
|---|---|---|
| Không đăng nhập tài khoản `ADMIN`, không kích hoạt OTP/SMTP | **TUÂN THỦ** | `LoginOtpChallenges` giữ nguyên `2 → 2`; Backend logs không có sự kiện login/OTP/SMTP |
| Không mở Dashboard UI bằng phiên đã xác thực | **TUÂN THỦ** | `UserInteractions` giữ nguyên `124 → 124` (tránh auto-fire `POST /api/interactions` khi mount `DashboardContext`) |
| Không gọi GET endpoint có lazy-init DB | **TUÂN THỦ** | Đã loại trừ rõ `GET /api/dashboard/layout?mode=D2` và `GET /api/experiments/sessions/me/survey-status` (`DashboardLayouts = 136`, `ExperimentSubjectMappings = 3` giữ nguyên) |
| Không gọi bất kỳ endpoint `POST`/`PUT`/`PATCH`/`DELETE` nào | **TUÂN THỦ** | Access logs của Frontend và TLS proxy chỉ ghi nhận `GET` và `HEAD` |
| Không thay đổi Live DB, schema hoặc migration | **TUÂN THỦ** | 14/14 bộ đếm bảng Live DB `Δ = 0`; `__EFMigrationsHistory = 1` |
| Không sửa code, config, `.env`, `docker-compose.yml`, Nginx | **TUÂN THỦ** | `git status --short` giữ nguyên baseline |
| Không restart/recreate container, không thao tác Git | **TUÂN THỦ** | 4/4 container giữ nguyên ID, `StartedAt`, `RestartCount = 0` |
| Giữ `ActivePhase = MAIN`, tuyệt đối không bật `PILOT` | **TUÂN THỦ** | `printenv ExperimentSettings__ActivePhase` = `MAIN` trước & sau; `pilot_sessions = 0` |
| Không tiết lộ secret, password, JWT, connection string, email | **TUÂN THỦ** | Email admin trong bootstrap log được ẩn (`[REDACTED_EMAIL]`); không đọc/in `.env` hay secret |

---

## 3. Kết quả kiểm thử HTTP GET Zero-Write (Nhóm A – E)

Thời điểm thực thi: `2026-12-10 14:10:55 – 14:11:22 +07:00` (`07:10:55 – 07:11:22 UTC`).

### 3.1. Nhóm A — Health Check qua đủ 3 tầng (Backend → Frontend Nginx Dynamic DNS → TLS Proxy)

| Mã | Request | HTTP Status | Latency | Kết quả payload | Trạng thái |
|---|---|---|---|---|---|
| `A1` | `GET http://127.0.0.1:5005/api/health` | `200 OK` | `0.0047s` | `status: "healthy"`, `.NET 10.0 (ASP.NET Core)`, `PostgreSQL 16`, 7 features | **PASS** |
| `A2` | `GET http://127.0.0.1:3005/api/health` | `200 OK` | `0.0047s` | Payload khớp 100% qua Frontend Nginx dynamic DNS (`$backend_upstream`) | **PASS** |
| `A3` | `GET https://adaptive-dashboard.local/api/health` | `200 OK` | `0.0238s` | Payload khớp 100% qua `adaptive-tls-proxy` (`:443`) → Frontend → Backend | **PASS** |

Danh sách 7 features trả về từ `/api/health`: `Authentication`, `RBAC`, `DashboardLayouts`, `Interactions`, `Preferences`, `Recommendations`, `Experiments`.

### 3.2. Nhóm B — SPA Routes, Static Assets & TLS Security Headers qua `https://adaptive-dashboard.local`

| Route / Asset | HTTP Status | Size (bytes) | Content-Type | Ghi chú | Trạng thái |
|---|---|---|---|---|---|
| `GET /` | `200` | `820` | `text/html` | SPA shell (`index.html`) | **PASS** |
| `GET /login` | `200` | `820` | `text/html` | Client-side SPA fallback | **PASS** |
| `GET /leadership` | `200` | `820` | `text/html` | Client-side SPA fallback | **PASS** |
| `GET /lecturer` | `200` | `820` | `text/html` | Client-side SPA fallback | **PASS** |
| `GET /student` | `200` | `820` | `text/html` | Client-side SPA fallback | **PASS** |
| `GET /admin/accounts` | `200` | `820` | `text/html` | Client-side SPA fallback | **PASS** |
| `GET /assets/index-DntC42_0.js` | `200` | `643,308` | `application/javascript` | Vite production JS bundle | **PASS** |
| `GET /assets/index-38ariG08.css` | `200` | `9,878` | `text/css` | Vite production CSS bundle | **PASS** |
| `GET /vite.svg` | `200` | `820` | `text/html` | File `vite.svg` không có trong `dist/`, fallback về `index.html` (xem Mục 4.2) | **WARNING (Minor)** |

**Kiểm tra Security Headers (`HEAD https://adaptive-dashboard.local/`):**
- `HTTP/1.1 200 OK`
- `Content-Type: text/html`
- `Strict-Transport-Security: max-age=31536000`
- `X-Content-Type-Options: nosniff` *(xuất hiện 2 lần với cùng giá trị — từ cả `adaptive-tls-proxy` và `frontend/nginx.conf`)*
- `X-Frame-Options: SAMEORIGIN` *(xuất hiện 2 lần với cùng giá trị)*
- `Referrer-Policy: strict-origin-when-cross-origin` *(xuất hiện 2 lần với cùng giá trị)*

### 3.3. Nhóm C — HTTPS Enforcement Guard (`SECURITY_ENFORCE_HTTPS=true`)

| Mã | Request (Plain HTTP) | Kỳ vọng | Thực tế | Nội dung phản hồi | Trạng thái |
|---|---|---|---|---|---|
| `C1` | `GET http://127.0.0.1:5005/api/auth/me` | `426` | **`426`** | Thông báo yêu cầu kết nối HTTPS | **PASS** |
| `C2` | `GET http://127.0.0.1:3005/api/auth/me` | `426` | **`426`** | Thông báo yêu cầu kết nối HTTPS (proxy chuyển nguyên trạng thái `426` từ Backend) | **PASS** |

### 3.4. Nhóm D — Unauthenticated Authorization Guards qua TLS (`:443`)

Toàn bộ **15/15 endpoint GET** yêu cầu xác thực đã từ chối truy cập ẩn danh đúng chuẩn **`HTTP 401 Unauthorized`** (không rò rỉ dữ liệu, không lỗi `500`/`502`):

| # | Endpoint (`https://adaptive-dashboard.local`) | HTTP Status | Kết quả |
|---|---|---|---|
| 1 | `GET /api/auth/me` | `401` | **PASS** |
| 2 | `GET /api/admin/accounts` | `401` | **PASS** |
| 3 | `GET /api/admin/users/import/history` | `401` | **PASS** |
| 4 | `GET /api/dashboard/widgets/catalog` | `401` | **PASS** |
| 5 | `GET /api/dashboard/widgets` | `401` | **PASS** |
| 6 | `GET /api/dashboard/layout?mode=D0` | `401` | **PASS** |
| 7 | `GET /api/dashboard/layout?mode=D1` | `401` | **PASS** |
| 8 | `GET /api/dashboard/overview` | `401` | **PASS** |
| 9 | `GET /api/dashboard/leadership/overview` | `401` | **PASS** |
| 10 | `GET /api/classes` | `401` | **PASS** |
| 11 | `GET /api/courses` | `401` | **PASS** |
| 12 | `GET /api/experiments/tasks` | `401` | **PASS** |
| 13 | `GET /api/experiments/metrics?format=json&phase=MAIN` | `401` | **PASS** |
| 14 | `GET /api/experiments/metrics?format=json&phase=PILOT` | `401` | **PASS** |
| 15 | `GET /api/interactions/history` | `401` | **PASS** |

### 3.5. Nhóm E — Unknown API Route Handling

| Mã | Request (`https://adaptive-dashboard.local`) | Kỳ vọng | Thực tế | Trạng thái |
|---|---|---|---|---|
| `E1` | `GET /api/non-existent-smoke-probe` | `404` (không `500`/`502`) | **`404`** | **PASS** |

---

## 4. Các Endpoint/Hạng mục bị loại trừ có chủ đích & Quan sát kỹ thuật (WARNING)

### 4.1. Các kiểm thử bị bỏ qua để bảo đảm Zero-Write tuyệt đối (WARNING — Scope Exclusion)

Theo yêu cầu bắt buộc của STEP 6A, các endpoint/luồng sau **KHÔNG được gọi thật** vì có tác dụng phụ ghi vào Live DB hoặc kích hoạt gửi email SMTP:

| Hạng mục / Endpoint | Nguyên nhân có tác dụng phụ ghi DB / bên ngoài | Phân loại |
|---|---|---|
| `GET /api/dashboard/layout?mode=D2` | Lazy-init (`DashboardController.cs:380–413`): tự `INSERT` bản ghi `DashboardLayouts` và `DashboardLayoutItems` nếu user chưa có layout D2 | **SKIPPED / WARNING** |
| `GET /api/experiments/sessions/me/survey-status` | Lazy-init (`ExperimentsController.cs:2459` → `EnsureUserSubjectMappingAsync:226–234`): tự `INSERT` `ExperimentSubjectMappings` và cập nhật `ResearchConsent` nếu chưa có | **SKIPPED / WARNING** |
| Đăng nhập `ADMIN` (`POST /api/auth/login`) | Tài khoản `ADMIN` bật 2FA OTP (`AuthController.cs:180–225`): ghi `LoginOtpChallenges` và gửi email thật qua Gmail SMTP | **SKIPPED / WARNING** |
| Mở Dashboard UI với phiên đã đăng nhập | `DashboardContext.tsx:551–555` tự động gọi `POST /api/interactions` (`VIEW`) khi mount | **SKIPPED / WARNING** |
| Kiểm tra RBAC & dữ liệu API GET sau đăng nhập | Do chỉ có 1 tài khoản thực đang hoạt động (`ADMIN`, 16 tài khoản demo đã bị vô hiệu theo thiết kế) và chưa được phép đăng nhập OTP trong STEP 6A | **SKIPPED / WARNING** |

> **Lưu ý:** Toàn bộ nghiệp vụ sau xác thực (`FreezeD2Profile`, legacy session persistence, D0/D1/D2, Latin Square, M10 metrics) đã được kiểm chứng trên Test DB cô lập ở Phase 4.3B (`8/8` regression tests + `55/55` experiment tests PASS). Trong STEP 6A, việc loại trừ các luồng trên là **chủ đích bắt buộc** để giữ Live DB `0` bản ghi phát sinh.

### 4.2. Các quan sát kỹ thuật không chặn (Non-Blocking Observations)

1. **`adaptive-tls-proxy` IPv6 upstream retry (`WARNING` — hạ tầng ngoài phạm vi sửa của Phase 4.3C):**
   - Trong log của `adaptive-tls-proxy`, xuất hiện 4 cặp dòng `[error]`/`[warn]`:
     `connect() to [fdc4:f303:9324::254]:3005 failed (101: Network unreachable) while connecting to upstream` → `upstream server temporarily disabled`.
   - **Nguyên nhân:** `host.docker.internal` trong Docker Desktop WSL2 phân giải ra cả địa chỉ IPv4 và IPv6 (`fdc4:f303:9324::254`), nhưng mạng `bridge` của `adaptive-tls-proxy` không định tuyến IPv6. Khi Nginx xoay vòng trúng IPv6, nó thất bại tức thời (`ENETUNREACH`), vô hiệu hóa tạm IPv6 và failover ngay sang IPv4 (`3005`).
   - **Tác động:** **0 lỗi phía client** (mọi request qua `:443` vẫn trả `200`/`401`/`404` bình thường), chỉ phát sinh log nhiễu và tăng nhẹ độ trễ ở request đầu chạm IPv6 (`0.0238s` so với `0.0047s`). Lưu ý `frontend/nginx.conf` đã có `ipv6=off` nên hoàn toàn không bị hiện tượng này giữa Frontend và Backend. Không sửa `adaptive-tls-proxy` trong bước này.
2. **Duplicate identical Security Headers (`INFO`):**
   - `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`, và `Referrer-Policy: strict-origin-when-cross-origin` xuất hiện 2 lần với giá trị giống hệt nhau trên response qua `:443` do cả `adaptive-tls-proxy` và `frontend/nginx.conf` cùng thêm header. Không gây xung đột trình duyệt.
3. **`/vite.svg` SPA fallback (`INFO`):**
   - `GET /vite.svg` trả `HTTP 200` với `text/html` (`820 bytes`, tức `index.html`) vì file `vite.svg` không có trong thư mục `dist/`. Không ảnh hưởng chức năng.

---

## 5. Đánh giá Logs (Backend, Frontend, TLS Proxy)

### 5.1. `adaptive_dashboard_backend` (`since 2026-12-10T06:48:00Z`)
- **Kết quả:** **PASS (Sạch hoàn toàn)**
- Chỉ chứa các dòng khởi động chuẩn từ STEP 4 (`[BOOTSTRAP] Tài khoản Quản trị viên '[REDACTED_EMAIL]' đã tồn tại...`, `Now listening on: http://[::]:5000`, `Application started`, `Hosting environment: Production`) và 3 cảnh báo chuẩn của ASP.NET Core container (`DataProtection-Keys`, `No XML encryptor`, `Overriding HTTP_PORTS`).
- **0** lỗi `500`, **0** unhandled exception, **0** lỗi PostgreSQL (`42703` / schema / connection), **0** sự kiện Login/OTP/SMTP hoặc ghi DB trong toàn bộ STEP 6A.

### 5.2. `adaptive_dashboard_frontend` (`since 2026-12-10T06:58:00Z`)
- **Kết quả:** **PASS (Sạch hoàn toàn)**
- Ghi nhận đầy đủ các request STEP 6A (Nhóm A, B, C, D, E) với đúng mã trạng thái `200`, `426`, `401`, `404` và healthcheck định kỳ `Wget` trả `200`.
- **0** dòng `error`, **0** dòng `warn`, **0** mã `500`/`502`/`504`, **0** lỗi DNS resolution (xác nhận dynamic DNS `resolver 127.0.0.11 valid=10s ipv6=off;` + `$backend_upstream` hoạt động ổn định).

### 5.3. `adaptive-tls-proxy` (`since 2026-12-10T07:05:00Z`)
- **Kết quả:** **PASS có WARNING không chặn**
- Access log ghi nhận đầy đủ toàn bộ request HTTPS (`200`, `401`, `404`), **0** mã `500`/`502`/`504` trả về client, **0** lỗi chứng chỉ/TLS handshake.
- Error log có 4 cặp `[error]`/`[warn]` failover IPv6 → IPv4 đối với `host.docker.internal:3005` như đã phân tích ở Mục 4.2.

---

## 6. Đối chiếu Live Database TRƯỚC và SAU STEP 6A (Chứng minh Zero-Write)

Database mục tiêu: `adaptive_dashboard_db` (container `adaptive_dashboard_db`).

| # | Bảng / Bộ đếm | TRƯỚC 6A (`14:10:43 +07`) | SAU 6A (`14:13 +07`) | Sai lệch (Δ) | Trạng thái |
|---|---|---|---|---|---|
| 1 | `__EFMigrationsHistory` | `1` | `1` | `0` | **PASS** |
| 2 | `AspNetUsers` | `17` | `17` | `0` | **PASS** |
| 3 | `LoginOtpChallenges` | `2` | `2` | `0` | **PASS** |
| 4 | `DashboardLayouts` | `136` | `136` | `0` | **PASS** |
| 5 | `DashboardLayoutItems` | `825` | `825` | `0` | **PASS** |
| 6 | `UserInteractions` | `124` | `124` | `0` | **PASS** |
| 7 | `ExperimentSubjectMappings` | `3` | `3` | `0` | **PASS** |
| 8 | `ExperimentSessions` (tổng) | `9` | `9` | `0` | **PASS** |
| 9 | `ExperimentSessions` (`ExperimentPhase = 'PILOT'`) | `0` | `0` | `0` | **PASS** |
| 10 | `ExperimentTasks` | `12` | `12` | `0` | **PASS** |
| 11 | `ExperimentResults` | `3` | `3` | `0` | **PASS** |
| 12 | `ExperimentSurveyResponses` | `3` | `3` | `0` | **PASS** |
| 13 | `Recommendations` | `521` | `521` | `0` | **PASS** |
| 14 | `RecommendationFeedbacks` | `29` | `29` | `0` | **PASS** |

**Kết luận DB:** **14/14 bộ đếm khớp tuyệt đối (Δ = 0).** Chứng minh **ZERO-WRITE** hoàn toàn trên Live DB.

---

## 7. Xác minh Tính toàn vẹn Container, ActivePhase, Backup, Disk & Git

### 7.1. Runtime ActivePhase
- `docker exec adaptive_dashboard_backend printenv ExperimentSettings__ActivePhase` → **`MAIN`** (trước và sau STEP 6A không đổi; `PILOT` chưa được bật).

### 7.2. Trạng thái 4 Container (TRƯỚC == SAU, không restart/recreate)

| Container | Container ID (12) | Image ID (12) | Status / Health | StartedAt (UTC) | RestartCount | Thay đổi |
|---|---|---|---|---|---|---|
| `adaptive_dashboard_db` | `6680700bab86` | `81bd698b4594` | `running` / `healthy` | `2026-12-09T10:55:53.358221857Z` | `0` | Không |
| `adaptive_dashboard_backend` | `b2b3bb9b8e08` | `0abddadc4696` | `running` / `healthy` | `2026-12-10T06:49:37.6915885Z` | `0` | Không |
| `adaptive_dashboard_frontend` | `72399ffedcf0` | `d5b915e2652b` | `running` / `healthy` | `2026-12-10T06:58:38.999603215Z` | `0` | Không |
| `adaptive-tls-proxy` | `9ac755446ffe` | `3dd08163706a` | `running` / *(n/a)* | `2026-12-09T10:58:32.301584933Z` | `0` | Không |

### 7.3. Tính toàn vẹn Backup Images & DB Backup
- `adaptivedashboardresearch-backend:pre-pilot-20261210` → `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280` (**PASS**)
- `adaptivedashboardresearch-frontend:pre-pilot-20261210` → `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5` (**PASS**)
- `adaptivedashboardresearch-backend:latest` & `:phase43c-step2` → `sha256:0abddadc4696e5ec1d3070a8224e5cecc6144945123da2a19b992c17a3a3f9d2` (**PASS**)
- `adaptivedashboardresearch-frontend:latest` & `:phase43c-step2` → `sha256:d5b915e2652b931686035f0f76a7f3085d6e11d046444034fcc310165b126394` (**PASS**)
- `backups/live_db_pre_005_20261210_074714.dump` → `200,767 bytes`, SHA-256 `3ffb3148a1829488e54145d0eade73a2835a7becd5dc696305bc2db8ccd2a267` (**PASS**)

### 7.4. Dung lượng ổ đĩa `C:\` & Git Baseline
- **Ổ `C:\`:** Tổng `455.11 GB`, đã dùng `437.34 GB`, còn trống **`17.77 GB` (`3.9%`)** — duy trì trên ngưỡng tối thiểu `15 GB` (**PASS**, dưới mốc khuyến nghị `20 GB` → `WARNING` nhẹ như các bước trước).
- **Git:** Branch `main`, working tree giữ nguyên baseline (`M .gitignore`, `M README.md`, các mục untracked cũ + duy nhất file báo cáo này trong `docs/`); không thực hiện bất kỳ thao tác ghi Git nào.

---

## 8. Ma trận tổng hợp kết quả STEP 6A

| Hạng mục | Trạng thái | Tóm tắt bằng chứng |
|---|---|---|
| Health Check 3 tầng (`:5005` / `:3005` / `:443`) | **PASS** | 3/3 `HTTP 200`, `status: "healthy"`, `.NET 10.0`, `PostgreSQL 16` |
| SPA Routes & Static Assets (`:443`) | **PASS** | 6/6 SPA routes `200` (`820 B`), JS (`643,308 B`) & CSS (`9,878 B`) `200`, TLS headers có mặt |
| HTTPS Enforcement Guard (`:5005` & `:3005`) | **PASS** | 2/2 plain HTTP tới `/api/auth/me` bị chặn đúng bằng `HTTP 426` |
| Unauthenticated Authorization Guards (`:443`) | **PASS** | 15/15 protected GET endpoints trả đúng `HTTP 401` |
| Unknown API Route (`:443`) | **PASS** | `/api/non-existent-smoke-probe` trả đúng `HTTP 404` |
| Backend & Frontend Logs | **PASS** | 0 lỗi `500`/`502`/`504`, 0 lỗi DB/schema/DNS, 0 sự kiện OTP/SMTP |
| Live DB Zero-Write Verification | **PASS** | 14/14 bảng/bộ đếm TRƯỚC == SAU (`Δ = 0`), `pilot_sessions = 0` |
| ActivePhase & Container Integrity | **PASS** | `ActivePhase = MAIN`; 4/4 container giữ nguyên ID, `StartedAt`, `RestartCount = 0` |
| Rollback Images & DB Backup Integrity | **PASS** | `:pre-pilot-20261210` (Backend + Frontend) & `.dump` SHA-256 khớp 100% |
| Excluded Authenticated / Lazy-Init Checks | **WARNING** | Bỏ qua có chủ đích (`mode=D2`, `survey-status`, `ADMIN` OTP login, authenticated UI) để bảo đảm Zero-Write |
| `adaptive-tls-proxy` IPv6 Retry Noise | **WARNING** | 4 cặp log IPv6 `ENETUNREACH` rồi failover IPv4 (0 lỗi client; hạ tầng ngoài phạm vi Phase 4.3C) |
| Minor UI/Header Observations | **WARNING** | `/vite.svg` fallback `index.html`; 3 security headers lặp trùng giá trị qua 2 tầng Nginx |
| Host Disk (`C:\`) | **WARNING** | `17.77 GB` trống (`≥ 15 GB` tối thiểu, `< 20 GB` khuyến nghị) |

- **Tổng hợp:** **9 PASS / 4 WARNING (không chặn) / 0 BLOCKER**

---

## 9. Kết luận & Điểm dừng (STOP GATE)

- **Kết luận STEP 6A:** **PASS** cho bài kiểm thử **Zero-Write Strict Read-Only Smoke Test**. Hệ thống sau deploy Phase 4.3C (Backend `0abddadc4696` + Frontend `d5b915e2652b` với Nginx dynamic DNS) hoạt động ổn định qua đủ 3 tầng TLS/Nginx/Backend/PostgreSQL, thực thi đúng bảo vệ HTTPS (`426`) và xác thực (`401`), giữ nguyên `ActivePhase = MAIN` và chứng minh **0 byte/bản ghi ghi vào Live DB**.
- **Đề xuất bước tiếp theo (chờ người dùng phê duyệt riêng):**
  1. Nếu muốn kiểm tra trực quan màn hình đăng nhập/Dashboard với phiên `ADMIN` thật, cần có phê duyệt riêng (lưu ý sẽ phát sinh 1 dòng `LoginOtpChallenges` + 1 email OTP + log `UserInteractions` `VIEW` nếu mở Dashboard).
  2. Hoặc chuyển sang **STEP 7 — Lập Báo cáo Nghiệm thu Phase 4.3C** (vẫn giữ `ActivePhase = MAIN`), chờ phê duyệt riêng trước bất kỳ quyết định nào liên quan đến bật `PILOT` hay tạo tài khoản người tham gia.

**STOP GATE:** Đã dừng hoàn toàn sau khi lập báo cáo STEP 6A. Không tự chuyển bước tiếp theo, không bật `PILOT`, không tạo tài khoản người tham gia.
