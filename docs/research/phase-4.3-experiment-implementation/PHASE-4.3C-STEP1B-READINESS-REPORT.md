# PHASE 4.3C – STEP 1B: BLOCKER RESOLUTION & BUILD READINESS REPORT

**Dự án:** Adaptive Dashboard Research  
**Thời điểm thực hiện:** 2026-12-10 10:50–10:55 (UTC+7)  
**Tiếp nối từ:** `docs/research/phase-4.3-experiment-implementation/PHASE-4.3C-STEP1-DEPLOYMENT-PREFLIGHT-REPORT.md`  
**Phạm vi thực thi:** Chỉ thêm đúng 1 biến `EXPERIMENT_ACTIVE_PHASE=MAIN` vào `.env` và kiểm toán chỉ đọc các hạng mục readiness (Disk/Build Cache, DNS/Proxy, Smoke Test). Không build, không deploy, không restart container, không cleanup, không sửa Nginx/code/Compose, không ghi Live DB, không thao tác Git.

---

## A — ActivePhase (`PASS` — Blocker đã được giải quyết)

### 1. Trạng thái trước và sau
| Hạng mục | Trước Step 1B | Sau Step 1B |
| :--- | :--- | :--- |
| `.env` (`EXPERIMENT_ACTIVE_PHASE`) | `<UNSET>` (`0` dòng khớp) | **`EXPERIMENT_ACTIVE_PHASE=MAIN`** (`1` dòng khớp) |
| Kích thước file `.env` | `1,535 bytes` (`41` dòng, UTF-8 no-BOM, LF `\n`) | `1,564 bytes` (`+29 bytes` = đúng 1 dòng `EXPERIMENT_ACTIVE_PHASE=MAIN\n`) |
| Toàn vẹn các byte cũ trong `.env` | SHA-256: `fe381a28eb764b1efddadac5e40128ba4f60afdae4e68a85cd2e778005b9ccee` | SHA-256 lát cắt `[0..1534]` **khớp 100%** (`ExistingBytesIdentical = True`) |
| `docker-compose.yml` & `.env.example` | Không đổi | Không đổi |

### 2. Xác nhận `.env` chỉ thay đổi duy nhất một biến
- Thao tác thực hiện bằng chế độ append nhị phân (`FileMode.Append`) thêm đúng 29 byte UTF-8 LF (`EXPERIMENT_ACTIVE_PHASE=MAIN\n`) vào cuối file; **không đọc/in bất kỳ secret nào**, không ghi đè toàn bộ file, không thay đổi encoding hay bất kỳ biến môi trường nào khác.

### 3. Kết quả Docker Compose resolve (đã lọc chỉ xuất dòng non-secret)
Chạy `docker compose config` trong bộ nhớ và lọc nghiêm ngặt các dòng non-secret (`container_name`, `ExperimentSettings__ActivePhase`, `ASPNETCORE_*`, `VITE_*`):
- **Exit code:** `0`
- **Giá trị resolve cho `adaptive_dashboard_backend`:**
  - `ASPNETCORE_ENVIRONMENT: Production`
  - `ASPNETCORE_URLS: http://+:5000`
  - **`ExperimentSettings__ActivePhase: MAIN`** (`ACTIVE_PHASE_MATCH_COUNT=1`)
- **Xác nhận:** Giá trị mặc định `PILOT` của `${EXPERIMENT_ACTIVE_PHASE:-PILOT}` **không còn được sử dụng** khi triển khai; không có biến nào khác bị thay đổi.

### 4. Kết luận mục A: **PASS** *(BLOCKER `ActivePhase` từ Step 1 đã được gỡ bỏ hoàn toàn).*

---

## B — Disk & Build Cache (`WARNING` — Đã lập phương án cleanup, chưa thực thi)

### 1. Dung lượng ổ `C:\` hiện tại
- **Tổng dung lượng:** `455.11 GB`
- **Dung lượng trống:** **`7.45 GB` (`1.64%`)**
- **Khoảng cách tới mục tiêu trước Build:**
  - Thiếu **`~7.55 GB`** để đạt ngưỡng tối thiểu **`15 GB`**.
  - Thiếu **`~12.55 GB`** để đạt ngưỡng khuyến nghị **`20 GB`**.
- **Kích thước đĩa ảo Docker WSL2 trên `C:\`:**
  - `C:\Users\ADMIN\AppData\Local\Docker\wsl\data\ext4.vhdx`: **`46.59 GB`**
  - `C:\Users\ADMIN\AppData\Local\Docker\wsl\main\ext4.vhdx`: `0.14 GB`

### 2. Thống kê Docker Storage & Build Cache (`docker system df` + `docker buildx du`)
| Loại lưu trữ | Tổng số | Đang hoạt động | Tổng dung lượng | Có thể thu hồi |
| :--- | :---: | :---: | :---: | :---: |
| **Images** | `200` (`140` dangling `<none>:<none>`) | `28` | `21.99 GB` | `14.98 GB` (`68%`) |
| **Containers** | `32` | `25` | `1.853 MB` | `401.2 kB` (`21%`) |
| **Local Volumes** | `68` | `15` | `4.002 GB` | `3.09 GB` (`77%`) *(Cấm xóa)* |
| **Build Cache** | `698` | `0` | `14.66 GB` private (`19.86 GB` tổng gồm `5.195 GB` shared) | `14.66 GB` private |

**Phân bố Build Cache theo độ tuổi (`docker buildx du`):**
- **Cũ hơn 7 ngày (`> 168h`):** `649` mục — **`~18.80 GB`** (shared + private)
- **Từ 1 đến 6 ngày:** `24` mục — `0.11 GB`
- **Dưới 24 giờ (cache mới build ngày `2026-12-09` cho chính dự án này):** `25` mục — **`0.48 GB`** *(nên giữ lại để build Bước 2 nhanh và ổn định)*

### 3. Danh sách đối tượng PHẢI BẢO VỆ TUYỆT ĐỐI
- Hai backup rollback image:
  - `adaptivedashboardresearch-backend:pre-pilot-20261210` (`sha256:b8aeb1ca1a56...`, `268 MB`)
  - `adaptivedashboardresearch-frontend:pre-pilot-20261210` (`sha256:ab9971daaf9d...`, `63.9 MB`)
- Toàn bộ `28` active images của `25` container đang chạy (`postgres:16-alpine`, `nginx:alpine`, các stack đang chạy khác).
- Toàn bộ `68` Docker Local Volumes (đặc biệt `adaptive_dashboard_postgres_data` và `adaptive_dashboard_test_data`).
- File backup DB `backups/live_db_pre_005_20261210_074714.dump`.

### 4. Phương án giải phóng dung lượng có kiểm soát (CHƯA THỰC HIỆN — chờ phê duyệt)
> **Lưu ý kỹ thuật quan trọng trên Windows Docker Desktop (WSL2):** Lệnh dọn cache/image trong Docker giải phóng block **bên trong** `ext4.vhdx` (`46.59 GB`) giúp lần build mới tái sử dụng block nội bộ mà **không** làm phình thêm `ext4.vhdx` trên ổ `C:\`, nhưng **không tự động thu nhỏ dung lượng file `ext4.vhdx` trên NTFS `C:\`** khi Docker Desktop đang chạy (compact VHDX đòi hỏi tắt Docker Desktop → sẽ dừng container Live, không áp dụng lúc này). Do đó cần kết hợp **2 lớp độc lập**:

1. **Lớp 1 — Giải phóng không gian nội bộ Docker để build không làm phình `ext4.vhdx` (cần phê duyệt riêng):**
   - `docker builder prune --filter "until=168h"` — chỉ dọn `~649` mục Build Cache **cũ hơn 7 ngày**, **giữ nguyên** toàn bộ `25` mục cache `< 24h` (`0.48 GB`), **không xóa toàn bộ cache**, không chạm image hay volume.
   - *(Tùy chọn)* `docker image prune` (**TUYỆT ĐỐI KHÔNG dùng `-a`**) — chỉ xóa `140` image dangling untagged (`<none>:<none>`), giữ nguyên 100% mọi tagged image gồm `pre-pilot-20261210` và `:latest`.
   - Tuyệt đối **KHÔNG** chạy `docker system prune -a`, `docker image prune -a`, `docker volume prune`.
2. **Lớp 2 — Nâng dung lượng trống thực tế trên Windows NTFS `C:\` lên `≥ 15 GB` (khuyến nghị `≥ 20 GB`):**
   - Người dùng chủ động dọn **`~8–13 GB`** file ngoài dự án trên ổ `C:\` (ví dụ: Recycle Bin, `%TEMP%`, bộ cài đặt/Downloads cũ ngoài thư mục dự án, tuyệt đối không chạm `backups/` hay dữ liệu nghiên cứu) mà không cần dừng Docker Desktop.

### 5. Kết luận mục B: **WARNING** *(ổ `C:\` còn `7.45 GB` / `1.64%`, chưa đạt mục tiêu `15–20 GB`; Build Cache cũ `> 7 ngày` đang chiếm phần lớn `14.66 GB` private cache).*

---

## C — DNS/Proxy Audit (`WARNING` — Đã đề xuất unified diff, chưa áp dụng)

### 1. Cấu hình thực tế đã xác minh (READ-ONLY)
- **Container `adaptive_dashboard_frontend`:**
  - `nginx/1.31.6` (`nginx -t` PASS).
  - `/etc/resolv.conf`: **`nameserver 127.0.0.11`** (Docker embedded DNS), `options ndots:0`.
  - `getent hosts backend`: phân giải đúng về **`10.88.0.3`**.
  - File cấu hình thực tế `/etc/nginx/conf.d/default.conf` (khớp với `frontend/nginx.conf` dòng 27–28):
    ```nginx
    location /api/ {
        proxy_pass http://backend:5000/api/;
    ```
  - **Không có `resolver` directive**, đang dùng **hostname tĩnh** (`backend`).
- **Container `adaptive-tls-proxy`:**
  - `nginx/1.31.6`, `proxy_pass http://host.docker.internal:3005;` (chạy trên mạng `bridge`, đi qua host port `3005` → không phụ thuộc IP nội bộ container frontend trên `adaptive_dashboard_network`).

### 2. Phân tích kỹ thuật & rủi ro HTTP 502
1. **Vì sao chỉ thêm `resolver 127.0.0.11 valid=10s;` là KHÔNG ĐỦ:**
   - Trong Nginx Open Source, khi `proxy_pass` dùng hostname tĩnh (`proxy_pass http://backend:5000/api/;`), Nginx chỉ phân giải DNS **một lần duy nhất khi khởi động/reload** và cache IP mãi mãi — **bỏ qua hoàn toàn** chỉ thị `resolver`.
   - Để kích hoạt phân giải DNS động theo `valid=10s`, bắt buộc đưa upstream vào **biến** (`set $backend_upstream http://backend:5000; proxy_pass $backend_upstream;`).
2. **Bẫy rewrite URI cần tránh khi dùng biến trong `proxy_pass`:**
   - Nếu viết sai `proxy_pass $backend_upstream/api/;` (biến kèm phần URI tĩnh `/api/`), Nginx sẽ **thay thế toàn bộ URI** thành đúng `/api/` và làm gãy 404 mọi API endpoint con.
   - Viết đúng `set $backend_upstream http://backend:5000; proxy_pass $backend_upstream;` (không có phần URI sau biến) sẽ giữ nguyên toàn bộ `$request_uri` gốc (bao gồm `/api/...` và query string) chuyển thẳng sang `http://backend:5000` tương đương hoàn toàn với cấu hình hiện tại.
   - Bổ sung `ipv6=off` vì `adaptive_dashboard_network` là mạng IPv4-only (`10.88.0.0/24`), tránh lỗi/độ trễ truy vấn bản ghi AAAA.
3. **Kịch bản rủi ro 502 hiện tại:**
   - Khi Bước 4 recreate `adaptive_dashboard_backend` trước Bước 5: container `frontend` **đang chạy cũ** vẫn giữ cấu hình cũ (cache IP `10.88.0.3`). Nếu `backend` mới đổi IP sang `10.88.0.x`, mọi request `/api/*` qua `frontend` (và qua TLS proxy `:443`) sẽ gặp **`502 Bad Gateway`** cho đến khi Bước 5 recreate `frontend`.
   - Nếu áp dụng diff bên dưới trước Bước 2 (Build), sau Bước 5 mọi lần recreate/restart `backend` về sau sẽ tự cập nhật IP mới trong vòng tối đa `10 giây` mà không cần restart `frontend`.

### 3. Unified Diff đề xuất cho `frontend/nginx.conf` (CHƯA ÁP DỤNG)

```diff
--- a/frontend/nginx.conf
+++ b/frontend/nginx.conf
@@ -25,7 +25,9 @@ server {
 
     # Reverse proxy: forward /api/* requests to internal backend service via Docker DNS
     location /api/ {
-        proxy_pass http://backend:5000/api/;
+        resolver 127.0.0.11 valid=10s ipv6=off;
+        set $backend_upstream http://backend:5000;
+        proxy_pass $backend_upstream;
         proxy_http_version 1.1;
         proxy_set_header Upgrade $http_upgrade;
         proxy_set_header Connection 'upgrade';
```

### 4. Kết luận mục C: **WARNING** *(khuyến nghị phê duyệt áp diff 3 dòng trên vào `frontend/nginx.conf` trước Bước 2 Build; chưa sửa trong bước này).*

---

## D — Smoke Test Evaluation (`WARNING` — Khuyến nghị CHỈ chạy Read-Only Smoke Test trên Live DB)

### 1. Tài khoản sẵn có trên Live DB
- Chỉ có **`1` tài khoản thật `ACTIVE` + `EmailConfirmed = true`** (vai trò `ADMIN`); `0` tài khoản thật cho `LEADERSHIP`, `LECTURER`, `STUDENT`; toàn bộ `16` tài khoản demo đã vô hiệu (`DEMO_DISABLED`).

### 2. Phân loại Smoke Tests

#### Nhóm 1 — Read-Only Smoke Tests (KHÔNG ghi dữ liệu nghiên cứu lên Live DB)
| Kiểm tra | Endpoint / Thao tác | Tác động dữ liệu nghiên cứu |
| :--- | :--- | :--- |
| Health trực tiếp backend | `GET http://localhost:5005/api/health` | Không ghi |
| Health qua frontend proxy | `GET http://localhost:3005/api/health` | Không ghi |
| Health qua TLS proxy | `GET https://adaptive-dashboard.local/api/health` (kiểm tra HSTS / HTTPS) | Không ghi |
| Từ chối tài khoản demo | `POST /api/auth/login` bằng tài khoản demo → kỳ vọng `401` | Không ghi dữ liệu thực nghiệm |
| Đăng nhập tài khoản `ADMIN` | `POST /api/auth/login` (nếu có OTP 2FA, chỉ phát sinh dòng trong bảng `LoginOtpChallenges` thuộc auth, không thuộc bảng thực nghiệm) | Không ghi dữ liệu thực nghiệm |
| Quyền truy cập & hồ sơ | `GET /api/auth/me` (kiểm tra role `ADMIN`, cookie/JWT) | Không ghi |
| Mở Dashboard & đọc dữ liệu | Tải SPA `https://adaptive-dashboard.local/`, `GET /api/widgets`, `GET /api/dashboard/layout` | Không ghi |
| Đọc trạng thái thực nghiệm | `GET /api/experiments/tasks`, `GET /api/experiments/sessions/me/survey-status` (kiểm tra trường mới `d2LearningStartedAt`, `minLearningSeconds=180`, `controlledProtocolActive`) | Không ghi |
| Kiểm tra M10 Analytics & CSV | `GET /api/experiments/metrics?format=json&phase=MAIN`, `?format=json&phase=PILOT`, `?format=csv&dataset=results\|surveys\|feedbacks&phase=PILOT` | Không ghi |
| Kiểm tra log & env runtime | `docker logs adaptive_dashboard_backend` (0 lỗi `42703`/`500`), kiểm tra `ExperimentSettings__ActivePhase=MAIN` | Không ghi |

#### Nhóm 2 — Write Smoke Tests & Đánh giá rủi ro nhiễm dữ liệu `MAIN`
Đối chiếu trực tiếp mã nguồn `ExperimentsController.GetMetrics` (`backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`, dòng 2665–2780):

| Write Smoke Test | Bảng bị ghi trên Live DB | Có ghi vào `MAIN` không? | Có cờ đánh dấu smoke test? | Có tự loại trừ khỏi M10/export `MAIN` không? | Cần migration/sửa code để cô lập? |
| :--- | :--- | :---: | :---: | :---: | :---: |
| Tạo `ExperimentSession` (`POST /api/experiments/sessions`) | `ExperimentSessions`, `ExperimentSubjectMappings` | **CÓ** (`ExperimentPhase='MAIN'`) | **KHÔNG** (`CK_ExperimentSessions_ExperimentPhase` chỉ nhận `PILOT`/`MAIN`) | **KHÔNG** (`GetMetrics` chỉ lọc `ExperimentPhase`, **không loại `ABORTED` hay `ADMIN`**) | **CÓ** (nếu muốn tự lọc) |
| Submit task/result (`tasks/{code}/start`, `/results`) | `ExperimentResults` | **CÓ** | **KHÔNG** | **KHÔNG** (xuất hiện trực tiếp trong `GET /api/experiments/metrics?phase=MAIN` & CSV) | **CÓ** |
| Submit survey (`sessions/{id}/survey`) | `ExperimentSurveyResponses` | **CÓ** | **KHÔNG** | **KHÔNG** (xuất hiện trực tiếp trong `dataset=surveys&phase=MAIN`) | **CÓ** |
| Ghi telemetry (`POST /api/interactions`) | `UserInteractions` | **CÓ** (`IsResearchEligible=true`, không có cột phase) | **KHÔNG** | **KHÔNG** (đi vào bảng tương tác thô dùng cho đánh giá offline) | **CÓ** |
| D2 Learning / Freeze (`d2-stage/freeze`) | `ExperimentSessions` (`D2LearningStartedAt`, `D2Stage`, `IsProfileFrozen`, `ProfileFrozenAt`) | **CÓ** (và phải chờ đủ 180s thật để test `200 OK`) | **KHÔNG** | **KHÔNG** | **CÓ** |

### 3. Phương án kiểm thử an toàn đề xuất
- **Do chưa có cơ chế cô lập dữ liệu write smoke test khỏi `MAIN` (và không thêm migration/code chỉ cho mục đích smoke test), đề xuất ở Bước 6 CHỈ thực hiện Nhóm 1 — Read-Only Smoke Tests trên môi trường Live.**
- **Bằng chứng cho luồng ghi:** Toàn bộ luồng ghi Phase 4.3B (D0/D1/D2, Freeze D2 180s + Legacy Freeze Fix, Survey, Interaction linkage, M10) đã được kiểm chứng tự động bằng **`55/55 PASS`** trên isolated test DB `adaptive_dashboard_test_isolated`. Nếu cần thêm một lượt write E2E qua Docker image mới trước khi bật `PILOT`, chỉ nên trỏ container tạm tới **isolated test DB** (không bao giờ ghi vào Live DB `MAIN`).

### 4. Kết luận mục D: **WARNING** *(chốt chỉ chạy Read-Only Smoke Test trên Live DB ở Bước 6 để bảo toàn 100% tính sạch của dữ liệu `MAIN` và `PILOT`).*

---

## E — Final Readiness Matrix

| Hạng mục | Trạng thái | Bằng chứng | Hành động tiếp theo |
| :--- | :---: | :--- | :--- |
| **ActivePhase MAIN** | **PASS** | `.env` thêm đúng 1 dòng `EXPERIMENT_ACTIVE_PHASE=MAIN` (`ExistingBytesIdentical=True`); `docker compose config` (`exit code 0`) resolve `ExperimentSettings__ActivePhase: MAIN`. | Giữ nguyên `MAIN` xuyên suốt Bước 2–6; chỉ đổi sang `PILOT` sau khi được phê duyệt riêng ở Bước 7. |
| **Disk space** | **WARNING** | Ổ `C:\` còn **`7.45 GB` / `455.11 GB` (`1.64%`)**; thiếu `~7.55 GB` tới mốc tối thiểu `15 GB` và `~12.55 GB` tới mốc khuyến nghị `20 GB`; `ext4.vhdx` đang `46.59 GB`. | Người dùng giải phóng thêm `~8–13 GB` file ngoài dự án trên ổ `C:\` (không dừng Docker) trước Bước 2, hoặc xác nhận chấp nhận rủi ro build với `7.45 GB` trống. |
| **Docker Build Cache** | **WARNING** | `698` mục, `14.66 GB` private (`19.86 GB` tổng), trong đó `649` mục `> 7 ngày` (`~18.80 GB`) và `140` image dangling `<none>:<none>`. | Chờ phê duyệt riêng để chạy `docker builder prune --filter "until=168h"` (giữ cache `< 24h`) và tùy chọn `docker image prune` (không `-a`), bảo toàn 100% backup image và volume. |
| **DNS/Proxy** | **WARNING** | `frontend/nginx.conf:28` dùng `proxy_pass http://backend:5000/api/;` tĩnh, chưa có `resolver 127.0.0.11 valid=10s ipv6=off` + biến `$backend_upstream`; `adaptive-tls-proxy` gọi `host.docker.internal:3005` (`nginx -t` PASS). | Chờ phê duyệt áp dụng unified diff 3 dòng vào `frontend/nginx.conf` trước Bước 2 Build (hoặc chấp nhận cửa sổ `502` ngắn giữa Bước 4 và Bước 5). |
| **Smoke Test** | **WARNING** | `GetMetrics` (M10) không loại `ABORTED`/`ADMIN`, không có cờ `IsSmokeTest` → write smoke test dưới `MAIN` sẽ làm nhiễm tập `MAIN`; Live có `1` tài khoản `ADMIN` thật, `16` demo đã khóa. | Chờ phê duyệt chốt phương án **chỉ chạy Read-Only Smoke Test trên Live DB** ở Bước 6 (luồng ghi đã đạt `55/55 PASS` trên isolated DB). |
| **Backup images** | **PASS** | `adaptivedashboardresearch-backend:pre-pilot-20261210` (`b8aeb1ca1a56`) và `adaptivedashboardresearch-frontend:pre-pilot-20261210` (`ab9971daaf9d`) còn nguyên vẹn, khớp 100% container đang chạy. | Bảo vệ tuyệt đối; dùng làm đích rollback nếu Bước 4–5 có sự cố. |
| **Database backup** | **PASS** | `backups/live_db_pre_005_20261210_074714.dump` (`200,767 bytes`, `PGDMP`, SHA-256 `3ffb3148...a267`) nguyên vẹn, đã kiểm chứng restore thành công ở `restore_verify_20261210`. | Bảo vệ tuyệt đối; không ghi đè hoặc xóa. |

**Tổng hợp Readiness Matrix:** **`3 PASS`** (`ActivePhase MAIN`, `Backup images`, `Database backup`) | **`4 WARNING`** (`Disk space`, `Docker Build Cache`, `DNS/Proxy`, `Smoke Test`) | **`0 BLOCKER`**.

---

## F — Recommendation (Khuyến nghị)

1. **Có đủ điều kiện Build (Bước 2) hay chưa?**
   - **ĐÃ GỠ SẠCH BLOCKER (0 BLOCKER còn lại)** — điều kiện an toàn `ActivePhase=MAIN` đã đạt `PASS`.
   - **Tuy nhiên, CHƯA khuyến nghị chạy Build ngay lập tức** trước khi người dùng chốt 3 quyết định gắn với `WARNING` (đặc biệt là **Disk space `7.45 GB` / `1.64%`** và **diff `frontend/nginx.conf`**, vì sửa `frontend/nginx.conf` nếu được duyệt cần làm *trước* Bước 2 Build để có mặt trong image frontend mới).
2. **Các hành động cần người dùng phê duyệt riêng trước/cùng Bước 2:**
   - **Quyết định 1 (Disk & Build Cache — Khuyến nghị cao):**
     - (a) Phê duyệt chạy dọn có kiểm soát `docker builder prune --filter "until=168h"` (và tùy chọn `docker image prune` không `-a`) để giải phóng không gian nội bộ Docker cho lần build mới, đồng thời người dùng giải phóng thêm `~8–13 GB` trên ổ `C:\` để đạt `≥ 15–20 GB` trống; **HOẶC**
     - (b) Bỏ qua cleanup và chấp nhận rủi ro build trực tiếp với `7.45 GB` trống.
   - **Quyết định 2 (DNS/Proxy — Khuyến nghị):**
     - (a) Phê duyệt áp dụng unified diff 3 dòng (`resolver 127.0.0.11 valid=10s ipv6=off;` + `set $backend_upstream http://backend:5000;` + `proxy_pass $backend_upstream;`) vào `frontend/nginx.conf` trước Bước 2 Build; **HOẶC**
     - (b) Giữ nguyên `frontend/nginx.conf` và chấp nhận cửa sổ `502` ngắn giữa Bước 4 và Bước 5.
   - **Quyết định 3 (Smoke Test Bước 6 — Khuyến nghị):**
     - Xác nhận áp dụng phương án **Read-Only Smoke Test trên Live DB** (bằng tài khoản `ADMIN` hiện có) để không làm nhiễm dữ liệu `MAIN`.
   - **Quyết định 4 (Phê duyệt chuyển bước):**
     - Sau khi chốt Quyết định 1–3, phê duyệt rõ **GO PHASE 4.3C – STEP 2: BUILD** (chỉ build image `backend` và `frontend`, chưa thay thế container đang chạy).

---

**Trạng thái dừng:** Đã hoàn tất **PHASE 4.3C STEP 1B**. Không có thao tác build, deploy, restart/recreate container, cleanup, sửa Nginx, migration hay ghi Live DB nào được thực hiện. **Đang DỪNG chờ phê duyệt của người dùng.**
