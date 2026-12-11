# PHASE 4.3C – STEP 4: DEPLOY BACKEND REPORT (CONTROLLED DEPLOYMENT)

**Dự án:** Adaptive Dashboard Research  
**Thời điểm triển khai:** 2026-12-10 13:49:37 (UTC+7) / `2026-12-10T06:49:37Z`  
**Phạm vi:** Promote tag `adaptivedashboardresearch-backend:phase43c-step2` → `:latest` và triển khai duy nhất container `adaptive_dashboard_backend` bằng `docker compose up -d --no-build --no-deps backend`. Không deploy Frontend, không đụng Database / TLS proxy, không chạy migration, không bật `PILOT`.  
**Kết luận:** **PASS**

---

## 1. Pre-Deploy Verification (STEP 4A)

| Hạng mục kiểm tra trước deploy | Kết quả thực tế | Trạng thái |
| :--- | :--- | :---: |
| Backend `phase43c-step2` | Tồn tại, khớp 100% `sha256:0abddadc4696e5ec1d3070a8224e5cecc6144945123da2a19b992c17a3a3f9d2` | **PASS** |
| Backend backup `pre-pilot-20261210` & `:latest` cũ | Đều khớp `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280` | **PASS** |
| Frontend (`pre-pilot-20261210` & `:latest`) | Vẫn ở image cũ `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5` | **PASS** |
| 4 container hiện tại | Đều `running`, `db`/`backend`/`frontend` đều `healthy`, `RestartCount = 0` | **PASS** |
| Live DB (`adaptive_dashboard_db`) | `pg_isready` accepting connections, `__EFMigrationsHistory = 1`, đủ 3 cột `000`+`005` (`ExperimentPhase`, `ShowExplanations`, `D2LearningStartedAt`) | **PASS** |
| Ổ `C:\` trước deploy (ngưỡng `≥ 15 GB`) | **`17.81 GB`** trống / `455.11 GB` (`3.91%`, `Meets15GB = True`) | **PASS** |

---

## 2. Backend Image ID Trước và Sau Deploy

| Thời điểm | Container ID | Image ID đang chạy | ActivePhase trong container |
| :--- | :---: | :--- | :---: |
| **Trước STEP 4** | `8f214bed687a` | `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280` (`b8aeb1ca1a56`) | `<UNSET>` |
| **Sau STEP 4** | `b2b3bb9b8e08` | **`sha256:0abddadc4696e5ec1d3070a8224e5cecc6144945123da2a19b992c17a3a3f9d2`** (`0abddadc4696`) | **`MAIN`** |

---

## 3. Image Promotion Result (STEP 4B)

- **Lệnh thực thi:** `docker tag adaptivedashboardresearch-backend:phase43c-step2 adaptivedashboardresearch-backend:latest`
- **Exit code:** **`0`**
- **Trạng thái tag sau promote:**
  - `adaptivedashboardresearch-backend:phase43c-step2` → `sha256:0abddadc4696e5ec1d3070a8224e5cecc6144945123da2a19b992c17a3a3f9d2` (**KHỚP**)
  - `adaptivedashboardresearch-backend:latest` → `sha256:0abddadc4696e5ec1d3070a8224e5cecc6144945123da2a19b992c17a3a3f9d2` (**KHỚP**)
  - `adaptivedashboardresearch-backend:pre-pilot-20261210` → `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280` (**NGUYÊN VẸN**)
  - Các tag Frontend (`:latest`, `:pre-pilot-20261210`, `:phase43c-step2`) không bị thay đổi.

---

## 4. Backup Image Integrity

- `adaptivedashboardresearch-backend:pre-pilot-20261210`: Vẫn tồn tại, giữ nguyên 100% `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280`.
- `adaptivedashboardresearch-frontend:pre-pilot-20261210`: Vẫn tồn tại, giữ nguyên 100% `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5`.

---

## 5. Docker Compose Deployment Result (STEP 4C)

- **Lệnh thực thi duy nhất:** `docker compose up -d --no-build --no-deps backend`
- **Exit code:** **`0`**
- **Output Docker Compose:**
  ```text
   Container adaptive_dashboard_backend  Recreate
   Container adaptive_dashboard_backend  Recreated
   Container adaptive_dashboard_backend  Starting
   Container adaptive_dashboard_backend  Started
  ```
- Xác nhận chỉ duy nhất `adaptive_dashboard_backend` được recreate; không build lại, không pull, không chạy `down`, không đụng `db`, `frontend`, hay `adaptive-tls-proxy`.

---

## 6. Backend Container Status (STEP 4D.1)

- **Container Name:** `adaptive_dashboard_backend`
- **Container ID:** `b2b3bb9b8e0898eca26deb94f556a06556460f6165665c1048da66e45c6cbd52` (`b2b3bb9b8e08`)
- **Image ID:** `sha256:0abddadc4696e5ec1d3070a8224e5cecc6144945123da2a19b992c17a3a3f9d2` (`0abddadc4696`)
- **Status:** `running`
- **Docker Healthcheck:** **`healthy`**
- **StartedAt (UTC):** `2026-12-10T06:49:37.6915885Z`
- **RestartCount:** **`0`**
- **Network & IP:** `adaptive_dashboard_network` (`10.88.0.3` — nhận lại đúng IP cũ `10.88.0.3`, không phát sinh lỗi `502` trên container frontend cũ)
- **Runtime `ExperimentSettings__ActivePhase`:** **`MAIN`** *(xác minh trực tiếp trong container mới — chưa bật `PILOT`)*

---

## 7. Backend Startup Logs Assessment (STEP 4D.2)

Đánh giá log khởi động từ `docker logs adaptive_dashboard_backend` (đã ẩn thông tin định danh tài khoản quản trị, không chứa secret/password/JWT/connection string):

- **Khởi động ứng dụng:** `Now listening on: http://[::]:5000` → `Application started.` (`Hosting environment: Production`, `Content root path: /app`).
- **Bootstrap DB:** `[BOOTSTRAP] Tài khoản Quản trị viên '<redacted>' đã tồn tại. Bỏ qua bootstrap — mật khẩu và trạng thái tài khoản hiện tại được giữ nguyên (không ghi đè).`
- **Lỗi khởi động / SQL / Schema / JWT:** **`0` lỗi** — không có ngoại lệ PostgreSQL, không có lỗi `42703` (thiếu cột/bảng), không có lỗi cấu hình JWT, không có lỗi dịch vụ phụ thuộc.
- **Cảnh báo ASP.NET Core thông thường (không ảnh hưởng chức năng):**
  - `DataProtection` lưu khóa vào `/root/.aspnet/DataProtection-Keys` trong container (ephemeral) và không dùng XML encryptor (hành vi tiêu chuẩn của container .NET khi chưa mount volume DataProtection; xác thực JWT dùng HMAC-SHA256 độc lập).
  - `Overriding HTTP_PORTS '8080' ... Binding to values defined by URLS instead 'http://+:5000'.`

---

## 8. API Health Check (STEP 4D.3 — Chỉ đọc `GET`)

- **Trực tiếp Backend (`GET http://localhost:5005/api/health`):**
  - **HTTP Status:** **`200 OK`**
  - **Response:** `{"status":"healthy","timestamp":"2026-12-10T06:50:05.130799+00:00","framework":".NET 10.0 (ASP.NET Core)","database":"PostgreSQL 16","features":["Authentication","RBAC","DashboardLayouts","Interactions","Preferences","Recommendations","Experiments"]}`
- **Qua proxy Frontend chưa deploy (`GET http://localhost:3005/api/health`):**
  - **HTTP Status:** **`200 OK`** (không bị gián đoạn proxy do backend giữ IP `10.88.0.3`).
- Không thực hiện bất kỳ yêu cầu `POST`/`PUT`/`PATCH`/`DELETE` nào.

---

## 9. Database Connectivity & Live DB Integrity

- **Kết nối PostgreSQL từ Backend mới:**
  - Startup seeder (`AcademicP2Seeder` / `AdminBootstrapService`) truy vấn thành công bảng người dùng trên `adaptive_dashboard_db` không lỗi.
  - Truy vấn chỉ đọc `pg_stat_activity` trên `adaptive_dashboard_db` xác nhận phiên kết nối từ `client_addr = 10.88.0.3` (`adaptive_dashboard_backend`, `usename = adaptive_user`, `state = idle` trong connection pool).
- **Toàn vẹn dữ liệu Live DB (đối chiếu trước/sau STEP 4 — không đổi 100%):**
  - `__EFMigrationsHistory`: `1` | `ExperimentSessions`: `9` | `Recommendations`: `521` | `ExperimentTasks`: `12` | `ExperimentResults`: `3` | `ExperimentSurveyResponses`: `3` | `AspNetUsers`: `17` | `UserInteractions`: `124`.

---

## 10. Trạng thái ba container không thuộc phạm vi (Khớp 100% trước & sau STEP 4)

| Container | Container ID (short) | Image ID (short) | Status / Health | StartedAt (UTC) | RestartCount | Thay đổi |
| :--- | :---: | :---: | :---: | :--- | :---: | :---: |
| `adaptive_dashboard_db` | `6680700bab86` | `81bd698b4594` | `running` / `healthy` | `2026-12-09T10:55:53.358Z` | `0` | **Không đổi** |
| `adaptive_dashboard_frontend` | `d51fe305f608` | `ab9971daaf9d` *(cũ)* | `running` / `healthy` | `2026-12-09T12:32:01.053Z` | `0` | **Không đổi** |
| `adaptive-tls-proxy` | `9ac755446ffe` | `3dd08163706a` | `running` / `none` | `2026-12-09T10:58:32.301Z` | `0` | **Không đổi** |

---

## 11. Disk Space Before / After

| Mốc đo | Ổ `C:\` Total | Ổ `C:\` Free | % Free | Đạt ngưỡng `≥ 15 GB` |
| :--- | :---: | :---: | :---: | :---: |
| Trước STEP 4 | `455.11 GB` | **`17.81 GB`** | `3.91%` | **PASS** |
| Sau STEP 4 | `455.11 GB` | **`17.79 GB`** | `3.91%` | **PASS** |

---

## 12. Warnings và Unresolved Issues

1. **Cảnh báo ASP.NET Core DataProtection ephemeral key trong container log** — không ảnh hưởng JWT authentication hoặc API vận hành; có thể cân nhắc mount persistent key ring ở giai đoạn hardening về sau nếu dùng tính năng phụ thuộc DataProtection.
2. **Frontend vẫn đang ở bản cũ (`ab9971daaf9d`, chưa có UI Phase 4.3B mới và chưa có Nginx DNS động):** Đúng theo phạm vi chỉ deploy Backend của STEP 4; sẽ được cập nhật ở **STEP 5 – DEPLOY FRONTEND** sau khi bạn phê duyệt.
3. **ActivePhase:** Đang chạy đúng ở **`MAIN`** (chưa bật `PILOT`).

---

## 13. Kết luận

### **KẾT LUẬN: PASS**

Toàn bộ 8 điều kiện nghiệm thu của **PHASE 4.3C – STEP 4 (DEPLOY BACKEND)** đều đạt:
- `adaptive_dashboard_backend` (`b2b3bb9b8e08`) chạy đúng Image ID mới `0abddadc4696` (`phase43c-step2`), trạng thái `running (healthy)`, `RestartCount = 0`, `ExperimentSettings__ActivePhase = MAIN`.
- `GET http://localhost:5005/api/health` và `GET http://localhost:3005/api/health` trả `200 OK`; kết nối PostgreSQL từ `10.88.0.3` thành công; log khởi động 0 lỗi.
- Hai backup image `pre-pilot-20261210` nguyên vẹn 100%.
- Ba container `adaptive_dashboard_db`, `adaptive_dashboard_frontend`, `adaptive-tls-proxy` không bị thay thế hay restart.
- Không chạy migration, không ghi Live DB, ổ `C:\` còn `17.79 GB` (`≥ 15 GB`), không có hành động ngoài phạm vi.

---

**STOP GATE — ĐANG DỪNG HOÀN TOÀN.** Không tự chuyển sang STEP 5, không deploy Frontend. Chờ phê duyệt riêng của người dùng cho **PHASE 4.3C – STEP 5: DEPLOY FRONTEND** (promote `adaptivedashboardresearch-frontend:phase43c-step2` → `:latest` và chạy `docker compose up -d --no-build --no-deps frontend`).
