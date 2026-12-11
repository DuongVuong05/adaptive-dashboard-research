# PHASE 4.3C – STEP 5: DEPLOY FRONTEND REPORT (CONTROLLED DEPLOYMENT)

**Dự án:** Adaptive Dashboard Research  
**Thời điểm triển khai:** 2026-12-10 13:58:38 (UTC+7) / `2026-12-10T06:58:38Z`  
**Phạm vi:** Promote tag `adaptivedashboardresearch-frontend:phase43c-step2` → `:latest` và triển khai duy nhất container `adaptive_dashboard_frontend` bằng `docker compose up -d --no-build --no-deps frontend`. Không deploy lại Backend, Database hay TLS proxy; không chạy migration; không ghi Live DB; không bật `PILOT`.  
**Kết luận:** **PASS**

---

## 1. Pre-Deploy Verification (STEP 5A)

| Hạng mục kiểm tra trước deploy | Kết quả thực tế | Trạng thái |
| :--- | :--- | :---: |
| Backend container (`adaptive_dashboard_backend`) | `b2b3bb9b8e08`, `running` / `healthy`, Image `0abddadc4696`, `RestartCount = 0`, `GET :5005/api/health` → `200 OK`, `ActivePhase = MAIN` | **PASS** |
| Frontend image mới `phase43c-step2` | Tồn tại, khớp 100% `sha256:d5b915e2652b931686035f0f76a7f3085d6e11d046444034fcc310165b126394` | **PASS** |
| Frontend backup `pre-pilot-20261210` & `:latest` cũ | Đều khớp `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5` | **PASS** |
| Nginx trong image mới (`--network none`) | `nginx -t` PASS (`syntax is ok`, `test is successful`); có đủ 3 dòng DNS động (`resolver 127.0.0.11 valid=10s ipv6=off;`, `set $backend_upstream http://backend:5000;`, `proxy_pass $backend_upstream;`), 0 static `proxy_pass` cũ | **PASS** |
| 4 container hiện tại | Đều `running`, `RestartCount = 0` | **PASS** |
| Ổ `C:\` trước deploy (ngưỡng `≥ 15 GB`) | **`17.82 GB`** trống / `455.11 GB` (`3.91%`, `Meets15GB = True`) | **PASS** |

---

## 2. Backend Health Trước và Sau Deploy Frontend

| Thời điểm | Container ID | Image ID | Status / Health | `GET :5005/api/health` | `ExperimentSettings__ActivePhase` |
| :--- | :---: | :---: | :---: | :---: | :---: |
| **Trước STEP 5** | `b2b3bb9b8e08` | `0abddadc4696` | `running` / `healthy` | `200 OK` | **`MAIN`** |
| **Sau STEP 5** | `b2b3bb9b8e08` *(không đổi)* | `0abddadc4696` *(không đổi)* | `running` / `healthy` | `200 OK` | **`MAIN`** |

---

## 3. Frontend Image ID và Tag

| Thời điểm | Container ID | Image ID đang chạy |
| :--- | :---: | :--- |
| **Trước STEP 5** | `d51fe305f608` | `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5` (`ab9971daaf9d`) |
| **Sau STEP 5** | `72399ffedcf0` | **`sha256:d5b915e2652b931686035f0f76a7f3085d6e11d046444034fcc310165b126394`** (`d5b915e2652b`) |

---

## 4. Image Promotion Result (STEP 5B)

- **Lệnh thực thi:** `docker tag adaptivedashboardresearch-frontend:phase43c-step2 adaptivedashboardresearch-frontend:latest`
- **Exit code:** **`0`**
- **Trạng thái tag sau promote:**
  - `adaptivedashboardresearch-frontend:phase43c-step2` → `sha256:d5b915e2652b931686035f0f76a7f3085d6e11d046444034fcc310165b126394` (**KHỚP**)
  - `adaptivedashboardresearch-frontend:latest` → `sha256:d5b915e2652b931686035f0f76a7f3085d6e11d046444034fcc310165b126394` (**KHỚP**)
  - `adaptivedashboardresearch-frontend:pre-pilot-20261210` → `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5` (**NGUYÊN VẸN**)

---

## 5. Backup Integrity

- `adaptivedashboardresearch-backend:pre-pilot-20261210`: Nguyên vẹn `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280`.
- `adaptivedashboardresearch-frontend:pre-pilot-20261210`: Nguyên vẹn `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5`.

---

## 6. Frontend Container Deployment (STEP 5C)

- **Lệnh thực thi duy nhất:** `docker compose up -d --no-build --no-deps frontend`
- **Exit code:** **`0`**
- **Output Docker Compose:**
  ```text
   Container adaptive_dashboard_frontend  Recreate
   Container adaptive_dashboard_frontend  Recreated
   Container adaptive_dashboard_frontend  Starting
   Container adaptive_dashboard_frontend  Started
  ```
- **Trạng thái `adaptive_dashboard_frontend` sau deploy:**
  - Container ID: `72399ffedcf0d7f2045703030310dfa99cba117d4fbf37bf16300c6c28a75439` (`72399ffedcf0`)
  - Image ID: `sha256:d5b915e2652b931686035f0f76a7f3085d6e11d046444034fcc310165b126394` (`d5b915e2652b`)
  - Status / Health: **`running` / `healthy`**
  - StartedAt (UTC): `2026-12-10T06:58:38.999603215Z`
  - RestartCount: **`0`**
  - Network & IP: `adaptive_dashboard_network` (`10.88.0.4`)

---

## 7. Nginx Configuration Verification (Trong container đang chạy — STEP 5D.2)

- `docker exec adaptive_dashboard_frontend nginx -t`: **`exit code 0`** (`syntax is ok`, `test is successful`).
- Xác minh trực tiếp trong `/etc/nginx/conf.d/default.conf` của container đang chạy:
  ```nginx
  resolver 127.0.0.11 valid=10s ipv6=off;
  set $backend_upstream http://backend:5000;
  proxy_pass $backend_upstream;
  ```
- Kiểm tra `docker logs adaptive_dashboard_frontend` trước và sau các request proxy `/api/*`: **`0` lỗi DNS resolution, `0` lỗi upstream connection, `0` lỗi `502`/`504`/`500`**; healthcheck `GET / HTTP/1.1 200 820` chạy ổn định mỗi 10s.

---

## 8. API Proxy Verification (Chỉ đọc `GET` — STEP 5D.3)

Tất cả route đã được đối chiếu trực tiếp từ mã nguồn backend trước khi kiểm tra (không thực hiện `POST`/`PUT`/`PATCH`/`DELETE`):

| Đường dẫn & Tầng kiểm tra | HTTP Status | Kết quả |
| :--- | :---: | :--- |
| `GET http://localhost:5005/api/health` (Backend trực tiếp) | **`200 OK`** | `status: "healthy"`, `.NET 10.0`, `PostgreSQL 16` |
| `GET http://localhost:3005/api/health` (Frontend Nginx proxy DNS động → Backend) | **`200 OK`** | `status: "healthy"` (trùng khớp) |
| `GET https://adaptive-dashboard.local/api/health` (TLS proxy `:443` → Frontend → Backend) | **`200 OK`** | `status: "healthy"` (trùng khớp) |
| `GET https://adaptive-dashboard.local/api/auth/me` (route có `[Authorize]`, chưa login) | **`401`** | Đúng thiết kế JWT auth gate (0 lỗi `500`/`502`/`404`) |
| `GET https://adaptive-dashboard.local/api/dashboard/widgets/catalog` (route có `[Authorize]`) | **`401`** | Đúng thiết kế JWT auth gate (0 lỗi `500`/`502`/`404`) |
| `GET https://adaptive-dashboard.local/api/experiments/tasks` (route có `[Authorize]`) | **`401`** | Đúng thiết kế JWT auth gate (0 lỗi `500`/`502`/`404`) |

---

## 9. Frontend HTTP / UI Verification (Chỉ đọc `GET` — STEP 5D.4)

| Hạng mục | Kết quả thực tế | Trạng thái |
| :--- | :--- | :---: |
| `GET http://localhost:3005/` | **`200 OK`**, phục vụ `index.html` (`820 bytes`, chứa `<div id="root"></div>`, `<script src="/assets/index-DntC42_0.js">`, `<link href="/assets/index-38ariG08.css">`) | **PASS** |
| `GET http://localhost:3005/student` (SPA fallback) | **`200 OK`** (không 404 khi F5 client route) | **PASS** |
| `GET http://localhost:3005/assets/index-DntC42_0.js` | **`200 OK`** (`643,308 bytes`); kiểm tra `HasHttp5000 = False` (không chứa URL `http://localhost:5000` gây mixed content) | **PASS** |
| `GET http://localhost:3005/assets/index-38ariG08.css` | **`200 OK`** (`9,878 bytes`) | **PASS** |
| `HEAD https://adaptive-dashboard.local/` (TLS proxy `:443`) | **`200 OK`**, `Content-Type: text/html`, đầy đủ `Strict-Transport-Security: max-age=31536000`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`, `Referrer-Policy: strict-origin-when-cross-origin` | **PASS** |

---

## 10. Container Integrity (Các container ngoài phạm vi giữ nguyên 100%)

| Container | Container ID (short) | Image ID (short) | Status / Health | StartedAt (UTC) | RestartCount | Thay đổi |
| :--- | :---: | :---: | :---: | :--- | :---: | :---: |
| `adaptive_dashboard_db` | `6680700bab86` | `81bd698b4594` | `running` / `healthy` | `2026-12-09T10:55:53.358Z` | `0` | **Không đổi** |
| `adaptive_dashboard_backend` | `b2b3bb9b8e08` | `0abddadc4696` | `running` / `healthy` | `2026-12-10T06:49:37.691Z` | `0` | **Không đổi** |
| `adaptive_dashboard_frontend` | **`72399ffedcf0`** *(mới)* | **`d5b915e2652b`** *(mới)* | `running` / `healthy` | `2026-12-10T06:58:38.999Z` | `0` | **Đã deploy đúng phạm vi** |
| `adaptive-tls-proxy` | `9ac755446ffe` | `3dd08163706a` | `running` / `none` | `2026-12-09T10:58:32.301Z` | `0` | **Không đổi** |

---

## 11. Live Database Integrity (Chỉ đọc — STEP 5D.6)

- `pg_isready`: `/var/run/postgresql:5432 - accepting connections`.
- Đối chiếu số dòng Live DB (giữ nguyên 100% trước và sau STEP 5, không có migration hay bản ghi thực nghiệm mới):
  - `__EFMigrationsHistory`: `1` | `ExperimentSessions`: `9` (**`pilot_sessions = 0`**) | `Recommendations`: `521` | `ExperimentTasks`: `12` | `ExperimentResults`: `3` | `ExperimentSurveyResponses`: `3` | `AspNetUsers`: `17` | `UserInteractions`: `124`.

---

## 12. Disk Space Before / After (STEP 5D.7)

| Mốc đo | Ổ `C:\` Total | Ổ `C:\` Free | % Free | Đạt ngưỡng `≥ 15 GB` |
| :--- | :---: | :---: | :---: | :---: |
| Trước STEP 5 | `455.11 GB` | **`17.82 GB`** | `3.91%` | **PASS** |
| Sau STEP 5 | `455.11 GB` | **`17.76 GB`** | `3.90%` | **PASS** |

---

## 13. Warnings và Unresolved Issues

1. **Duplicate security headers khi đi qua TLS proxy (mức rất thấp, không ảnh hưởng chức năng):** Cả `adaptive-tls-proxy` và `frontend/nginx.conf` đều gắn cùng giá trị `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`, `Referrer-Policy: strict-origin-when-cross-origin` (không gây xung đột trình duyệt; có thể gom về 1 tầng ở lần tinh chỉnh sau nếu muốn).
2. **Kiểm thử trình duyệt thực tế & Read-Only Smoke Test đã đăng nhập (`ADMIN`):** Thuộc phạm vi **STEP 6 – SMOKE TEST** (chưa thực hiện trong STEP 5).
3. **`ActivePhase`:** Vẫn giữ nguyên **`MAIN`** (chưa bật `PILOT`).

---

## 14. Final Assessment

### **KẾT LUẬN: PASS**

Toàn bộ 10 điều kiện nghiệm thu của **PHASE 4.3C – STEP 5 (DEPLOY FRONTEND)** đều đạt:
- `adaptive_dashboard_frontend` (`72399ffedcf0`) chạy đúng Image ID mới `d5b915e2652b`, trạng thái `running (healthy)`, `RestartCount = 0`.
- Nginx bên trong container mới vượt qua `nginx -t` (`exit code 0`), chứa đầy đủ cấu hình DNS động (`127.0.0.11 valid=10s ipv6=off` + `$backend_upstream`), 0 lỗi log.
- API proxy tới Backend trả `200 OK` qua cả `:3005/api/health` và `https://adaptive-dashboard.local/api/health`, các route bảo vệ trả `401` đúng chuẩn (0 lỗi `500`/`502`).
- HTML SPA, fallback route và toàn bộ JS/CSS bundle tải `200 OK` không lỗi mixed content.
- Backend (`b2b3bb9b8e08`, `ActivePhase=MAIN`), Database (`6680700bab86`) và TLS proxy (`9ac755446ffe`) giữ nguyên 100%, hai backup image `pre-pilot-20261210` nguyên vẹn, Live DB không thay đổi, ổ `C:\` còn `17.76 GB` (`≥ 15 GB`).

---

**STOP GATE — ĐANG DỪNG HOÀN TOÀN.** Không tự chuyển sang STEP 6, không bật `PILOT`, không tạo tài khoản thực nghiệm. Chờ phê duyệt riêng của người dùng cho **PHASE 4.3C – STEP 6: READ-ONLY SMOKE TEST**.
