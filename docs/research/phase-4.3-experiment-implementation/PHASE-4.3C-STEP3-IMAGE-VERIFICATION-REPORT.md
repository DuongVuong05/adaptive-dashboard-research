# PHASE 4.3C – STEP 3: IMAGE VERIFICATION & ROLLBACK CHECK REPORT (READ-ONLY)

**Dự án:** Adaptive Dashboard Research  
**Thời điểm kiểm toán:** 2026-12-10 13:44–13:47 (UTC+7)  
**Chế độ:** Strict READ-ONLY (không deploy, không rollback thật, không đổi tag, không sửa Compose/`.env`/code, không restart container, không ghi Live DB, không thao tác Git).  
**Kết luận tổng thể:** **PASS** *(đủ điều kiện trình phê duyệt STEP 4 – DEPLOY BACKEND, lưu ý bước promote tag `:phase43c-step2` → `:latest` đã nêu rõ ở Mục 6)*.

---

## 1. Image Identity Verification (STEP 3A)

Xác minh trực tiếp từ Docker thực tế (`docker images --no-trunc`, `docker image ls`, `docker image inspect`):

| Repository | Tag | Full Image ID | Created (UTC) | Size | Arch / OS | RepoDigests | Đối chiếu báo cáo STEP 2 |
| :--- | :--- | :--- | :--- | :---: | :---: | :---: | :---: |
| `adaptivedashboardresearch-backend` | `phase43c-step2` | `sha256:0abddadc4696e5ec1d3070a8224e5cecc6144945123da2a19b992c17a3a3f9d2` | `2026-12-10T06:40:02.382Z` | `268 MB` (`267,970,853 B`) | `amd64 / linux` | `[]` (local) | **KHỚP 100%** |
| `adaptivedashboardresearch-frontend` | `phase43c-step2` | `sha256:d5b915e2652b931686035f0f76a7f3085d6e11d046444034fcc310165b126394` | `2026-12-10T06:40:51.561Z` | `63.9 MB` (`63,904,337 B`) | `amd64 / linux` | `[]` (local) | **KHỚP 100%** |
| `adaptivedashboardresearch-backend` | `pre-pilot-20261210` & `latest` | `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280` | `2026-12-09T12:21:39.000Z` | `268 MB` (`267,844,181 B`) | `amd64 / linux` | `[]` (local) | **KHỚP 100%** |
| `adaptivedashboardresearch-frontend` | `pre-pilot-20261210` & `latest` | `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5` | `2026-12-09T12:21:59.781Z` | `63.9 MB` (`63,900,344 B`) | `amd64 / linux` | `[]` (local) | **KHỚP 100%** |

---

## 2. New Backend Image Verification

- **Tag:** `adaptivedashboardresearch-backend:phase43c-step2`
- **Image ID:** `sha256:0abddadc4696e5ec1d3070a8224e5cecc6144945123da2a19b992c17a3a3f9d2` (`0abddadc4696`)
- **Platform:** `linux/amd64`, kích thước `267,970,853 bytes` (`268 MB`), tạo lúc `2026-12-10T06:40:02Z`.
- **Khác biệt với image đang chạy (`b8aeb1ca1a56`):** Image ID hoàn toàn mới, build từ source Phase 4.3B + Legacy Session Freeze Bug Fix (đã xác minh ở STEP 2: `/app/AdaptiveDashboard.Backend.dll` `1,881,600 bytes`, chứa các symbol mới `get_D2LearningStartedAt`, `MinLearningSeconds`, `AbortSession`).
- **Trạng thái:** **PASS**

---

## 3. New Frontend Image Verification

- **Tag:** `adaptivedashboardresearch-frontend:phase43c-step2`
- **Image ID:** `sha256:d5b915e2652b931686035f0f76a7f3085d6e11d046444034fcc310165b126394` (`d5b915e2652b`)
- **Platform:** `linux/amd64`, kích thước `63,904,337 bytes` (`63.9 MB`), tạo lúc `2026-12-10T06:40:51Z`.
- **Khác biệt với image đang chạy (`ab9971daaf9d`):** Image ID hoàn toàn mới, build với `VITE_API_BASE_URL=/api`, `VITE_USE_MOCK_API=false`, và chứa cấu hình Nginx DNS động đã kiểm chứng `nginx -t` `exit code 0` ở STEP 2 (`resolver 127.0.0.11 valid=10s ipv6=off;`, `set $backend_upstream http://backend:5000;`, `proxy_pass $backend_upstream;`).
- **Trạng thái:** **PASS**

---

## 4. Backup Image Integrity (STEP 3B)

| Kiểm tra | Kết quả thực tế | Trạng thái |
| :--- | :--- | :---: |
| `adaptivedashboardresearch-backend:pre-pilot-20261210` tồn tại & inspect được | `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280` (nguyên vẹn) | **PASS** |
| `adaptivedashboardresearch-frontend:pre-pilot-20261210` tồn tại & inspect được | `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5` (nguyên vẹn) | **PASS** |
| `adaptivedashboardresearch-backend:latest` không bị thay đổi | Vẫn trỏ cùng `sha256:b8aeb1ca1a56...` | **PASS** |
| `adaptivedashboardresearch-frontend:latest` không bị thay đổi | Vẫn trỏ cùng `sha256:ab9971daaf9d...` | **PASS** |
| Không chạy image backup trên môi trường production | Đã tuân thủ | **PASS** |

---

## 5. Running Container Comparison (STEP 3C)

Đối chiếu trực tiếp 4 container đang chạy với trạng thái trước STEP 2 — **khớp 100%, không có container nào bị thay thế/restart**:

| Container | Container ID (short) | Running Image ID (short) | Configured Image | Status / RestartCount | StartedAt (UTC) | Network & IP | Mounts |
| :--- | :---: | :---: | :--- | :---: | :--- | :--- | :--- |
| `adaptive_dashboard_db` | `6680700bab86` | `81bd698b4594` | `postgres:16-alpine` | `running` / `0` | `2026-12-09T10:55:53.358Z` | `adaptive_dashboard_network` (`10.88.0.2`) | Volume `adaptive_dashboard_postgres_data` (RW) + bind `backend/schema.sql` (RO) |
| `adaptive_dashboard_backend` | `8f214bed687a` | **`b8aeb1ca1a56`** *(cũ)* | `adaptivedashboardresearch-backend` | `running` / `0` | `2026-12-09T12:30:12.572Z` | `adaptive_dashboard_network` (`10.88.0.3`) | *(không có mount)* |
| `adaptive_dashboard_frontend` | `d51fe305f608` | **`ab9971daaf9d`** *(cũ)* | `adaptivedashboardresearch-frontend` | `running` / `0` | `2026-12-09T12:32:01.053Z` | `adaptive_dashboard_network` (`10.88.0.4`) | *(không có mount)* |
| `adaptive-tls-proxy` | `9ac755446ffe` | `3dd08163706a` | `nginx:alpine` | `running` / `0` | `2026-12-09T10:58:32.301Z` | `bridge` (`172.17.0.3`) | Bind `C:/certs/adaptive-dashboard/tls-proxy.conf` (RO) + `C:/certs/adaptive-dashboard` (RO) |

---

## 6. Docker Compose Configuration Review (STEP 3D)

Xác minh qua `docker compose config` (`COMPOSE_EXIT=0`, lọc nghiêm ngặt các dòng non-secret, không in password/JWT/connection string):

| Service | Build Context & Dockerfile | Image tham chiếu mặc định bởi Compose | Ports | Depends On | Non-secret Env / Build Args đã resolve | Network / Volumes |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **`backend`** (`adaptive_dashboard_backend`) | `backend/AdaptiveDashboard.Backend` / `Dockerfile` | **`adaptivedashboardresearch-backend:latest`** *(không có dòng `image:` riêng)* | `5005->5000` | `db` (`service_healthy`) | `ASPNETCORE_ENVIRONMENT: Production`, `ASPNETCORE_URLS: http://+:5000`, **`ExperimentSettings__ActivePhase: MAIN`**, `FRONTEND_BASE_URL: https://adaptive-dashboard.local`, `SECURITY_ENFORCE_HTTPS: "true"`, `SECURITY_ENABLE_HSTS: "true"`, `SECURITY_TRUSTED_NETWORKS: 10.88.0.0/24` | `adaptive_dashboard_network` (`10.88.0.0/24`), không mount volume |
| **`frontend`** (`adaptive_dashboard_frontend`) | `frontend` / `Dockerfile` | **`adaptivedashboardresearch-frontend:latest`** *(không có dòng `image:` riêng)* | `3005->3000` | `backend` (`service_healthy`) | `VITE_API_BASE_URL: /api`, `VITE_USE_MOCK_API: "false"` | `adaptive_dashboard_network` (`10.88.0.0/24`), không mount volume |
| **`db`** (`adaptive_dashboard_db`) | — | `postgres:16-alpine` | `5442->5432` | — | *(không chạm)* | `adaptive_dashboard_network`, volume `adaptive_dashboard_postgres_data` + `schema.sql` (RO) |

### Cách Compose tham chiếu 2 image mới ở bước Deploy (PHÁT HIỆN QUAN TRỌNG)
- Vì `docker-compose.yml` **không** khai báo trường `image:` tường minh cho `backend` và `frontend`, Docker Compose V2 mặc định tìm image theo quy ước `<project>-<service>:latest`:
  - `adaptivedashboardresearch-backend:latest`
  - `adaptivedashboardresearch-frontend:latest`
- Hiện tại hai tag `:latest` vẫn đang trỏ vào **image cũ** (`b8aeb1ca1a56` & `ab9971daaf9d`), còn 2 image mới đang mang tag `phase43c-step2` (`0abddadc4696` & `d5b915e2652b`).
- **Nếu ở STEP 4 chạy trực tiếp `docker compose up -d --no-build backend` mà chưa promote tag**, Compose sẽ vẫn dùng image cũ (`b8aeb1ca1a56`)!
- **Cơ chế triển khai chuẩn (không cần sửa `docker-compose.yml` — chỉ thực thi khi được phê duyệt STEP 4 và STEP 5):**
  - **Tại STEP 4 (Backend):**
    1. Promote tag: `docker tag adaptivedashboardresearch-backend:phase43c-step2 adaptivedashboardresearch-backend:latest` *(tag rollback `pre-pilot-20261210` vẫn giữ nguyên `b8aeb1ca1a56`!)*.
    2. Deploy không build lại và không đụng service khác: `docker compose up -d --no-build --no-deps backend`.
  - **Tại STEP 5 (Frontend):**
    1. Promote tag: `docker tag adaptivedashboardresearch-frontend:phase43c-step2 adaptivedashboardresearch-frontend:latest` *(tag rollback `pre-pilot-20261210` vẫn giữ nguyên `ab9971daaf9d`!)*.
    2. Deploy không build lại và không đụng service khác: `docker compose up -d --no-build --no-deps frontend`.
- *(Ghi chú bổ sung về HTTPS: vì `SECURITY_ENFORCE_HTTPS="true"`, kiểm tra `/api/health` trực tiếp trên `:5005` vẫn dùng plain HTTP như thiết kế `Program.cs:255`, còn mọi endpoint API khác phải kiểm tra qua HTTPS `https://adaptive-dashboard.local/api/...` hoặc có `X-Forwarded-Proto: https` từ mạng tin cậy `10.88.0.0/24`.)*

---

## 7. Rollback Plan (Trên giấy — KHÔNG thực thi trong STEP 3)

Phân tách rõ **Rollback Application Image** và **Rollback Database Schema**:

### 7.1. Thông tin đích Rollback (Application Images)
| Service | Tag Backup Rollback | Full Image ID Rollback |
| :--- | :--- | :--- |
| **Backend** | `adaptivedashboardresearch-backend:pre-pilot-20261210` | `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280` (`b8aeb1ca1a56`) |
| **Frontend** | `adaptivedashboardresearch-frontend:pre-pilot-20261210` | `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5` (`ab9971daaf9d`) |

### 7.2. Quy trình Rollback Backend (chỉ khi STEP 4 gặp sự cố)
```powershell
# 1. Trỏ lại tag :latest về đúng backup image pre-pilot-20261210
docker tag adaptivedashboardresearch-backend:pre-pilot-20261210 adaptivedashboardresearch-backend:latest

# 2. Recreate chỉ container backend từ image backup (không build, không đụng db/frontend)
docker compose up -d --no-build --no-deps backend
```

### 7.3. Quy trình Rollback Frontend (chỉ khi STEP 5 gặp sự cố)
```powershell
# 1. Trỏ lại tag :latest về đúng backup image pre-pilot-20261210
docker tag adaptivedashboardresearch-frontend:pre-pilot-20261210 adaptivedashboardresearch-frontend:latest

# 2. Recreate chỉ container frontend từ image backup (không build, không đụng db/backend)
docker compose up -d --no-build --no-deps frontend
```

### 7.4. Xác minh bắt buộc sau Rollback (nếu phải thực thi)
1. `docker inspect --format '{{.Name}} | Image={{.Image}} | Status={{.State.Status}} | Health={{.State.Health.Status}}' adaptive_dashboard_backend adaptive_dashboard_frontend` → xác nhận container đã quay về đúng `sha256:b8aeb1ca1a56...` (backend) / `sha256:ab9971daaf9d...` (frontend) và đạt `healthy`.
2. Kiểm tra `GET http://localhost:5005/api/health`, `GET http://localhost:3005/api/health`, `GET https://adaptive-dashboard.local/api/health` trả `200 OK`.
3. Kiểm tra `docker logs --tail 50 adaptive_dashboard_backend` không có lỗi khởi động hay ngoại lệ SQL (`42703` / `500`).

### 7.5. Rollback Database Schema (PHÂN TÁCH RIÊNG — KHÔNG TỰ ĐỘNG CHẠY DOWN MIGRATION)
- **Không cần chạy migration Down (`005_Phase43_D2Learning_Down.sql` hay `000_..._Down.sql`) khi rollback application image.**
- File backup DB toàn phần trước migration vẫn được bảo toàn nguyên vẹn tại `backups/live_db_pre_005_20261210_074714.dump` (`200,767 bytes`, SHA-256 `3ffb3148a1829488e54145d0eade73a2835a7becd5dc696305bc2db8ccd2a267`) và đã kiểm chứng restore thành công ở `restore_verify_20261210`. Mọi thao tác restore DB hoặc chạy Down SQL chỉ được xem xét trong sự cố nghiêm trọng và **bắt buộc có phê duyệt riêng bằng văn bản của người dùng**.

---

## 8. Database Compatibility Risks (Khi Deploy hoặc Rollback)

| Tình huống | Phân tích tương thích với Live DB hiện tại (đã có `000` + `005`) | Mức rủi ro |
| :--- | :--- | :---: |
| **Deploy Backend mới (`0abddadc4696`)** | Khớp 100% với Live DB (đủ 349 cột và 71 check constraint, Preflight Blocks 8–16 PASS). Lỗi `42703` trên container cũ đã được giải quyết hoàn toàn ở mức schema. | **Thấp** |
| **Rollback về Backend cũ (`b8aeb1ca1a56`) mà GIỮ nguyên schema `000` + `005`** | **Tương thích hoàn toàn:** image `b8aeb1ca1a56` đã map sẵn `ExperimentPhase` & `ShowExplanations` (vốn từng bị thiếu trước khi chạy `000`), và EF Core sinh danh sách cột tường minh (không dùng `SELECT *`) nên **bỏ qua an toàn** cột nullable `ExperimentSessions."D2LearningStartedAt"`. Không cần và **không nên** chạy `005_Down`. | **Thấp** |
| **Nếu chạy `005_Down` không cần thiết** | Sẽ xóa mất dữ liệu cột `D2LearningStartedAt` nếu đã phát sinh, và khiến mọi nỗ lực deploy lại backend mới thất bại. Do đó **cấm tự động chạy Down migration**. | **Cao (tránh bằng cách không chạy Down)** |

---

## 9. Disk Space (STEP 3F)

- **`Get-PSDrive C` & `DriveInfo`:**
  - Tổng dung lượng: `455.11 GB`
  - Đã sử dụng: `437.30 GB`
  - **Còn trống:** **`17.81 GB` (`3.91%`, đạt ngưỡng `≥ 15 GB` — `Meets15GB = True`)**
- **`docker system df` (chỉ đọc, không cleanup):**
  - `Images`: `202` total, `28` active, `22.02 GB` (`15.24 GB` / 69% reclaimable)
  - `Containers`: `32` total, `25` active, `1.853 MB` (`401.2 kB` / 21% reclaimable)
  - `Local Volumes`: `68` total, `15` active, `4.028 GB` (`3.09 GB` / 76% reclaimable)
  - `Build Cache`: `574` total, `0` active, `7.254 GB` (`7.254 GB` reclaimable)
- **Đánh giá:** **PASS** (ổ `C:\` duy trì ổn định `17.81 GB` > `15 GB`; STEP 4 & STEP 5 chỉ recreate container từ image đã build sẵn nên hầu như không tiêu thụ thêm đĩa).

---

## 10. Git Baseline

- **Branch:** `main`
- **Working tree (`git status --short`):** Bảo toàn nguyên vẹn 18 mục baseline (`M .gitignore`, `M README.md`, 16 mục untracked). Không có thao tác Git nào.

---

## 11. Warnings / Blockers

- **BLOCKERS:** **`0`** (không có blocker nào chặn STEP 4).
- **Operational Warnings cần lưu ý khi thực thi STEP 4 & STEP 5:**
  1. **Promote tag `:latest` trước `docker compose up`:** Vì `docker-compose.yml` dùng tag `:latest` ngầm định, tại STEP 4 (backend) và STEP 5 (frontend) cần chạy `docker tag ...:phase43c-step2 ...:latest` ngay trước `docker compose up -d --no-build --no-deps <service>` để Compose chắc chắn nạp đúng image mới (`0abddadc4696` / `d5b915e2652b`), đồng thời giữ nguyên tag `pre-pilot-20261210` làm mốc rollback.
  2. **Cửa sổ chuyển tiếp `502` ngắn giữa STEP 4 và STEP 5:** Container `frontend` hiện đang chạy (`ab9971daaf9d`) vẫn dùng `nginx.conf` tĩnh cũ; nếu container `backend` mới ở STEP 4 đổi IP nội bộ khác `10.88.0.3`, `/api/*` qua `frontend` cũ có thể trả `502` cho đến khi STEP 5 deploy `frontend` mới (`d5b915e2652b`, có DNS động `valid=10s`). Do đó nên kiểm tra trực tiếp healthcheck `backend` tại STEP 4 rồi sớm tiến hành STEP 5.
  3. **`SECURITY_ENFORCE_HTTPS="true"`:** Trong STEP 4 kiểm tra health backend dùng plain HTTP `GET http://localhost:5005/api/health` (miễn HTTPS), còn kiểm tra các API nghiệp vụ ở STEP 6 thực hiện qua `https://adaptive-dashboard.local/api/...` (sau TLS proxy).

---

## 12. Final Assessment (PASS / WARNING / BLOCKER)

| Hạng mục | Trạng thái | Tóm tắt |
| :--- | :---: | :--- |
| Image identity (`phase43c-step2` backend & frontend) | **PASS** | Đúng full SHA-256 (`0abddadc4696`, `d5b915e2652b`), `linux/amd64`, khớp 100% STEP 2. |
| Backup image integrity (`pre-pilot-20261210` & `:latest`) | **PASS** | Nguyên vẹn `b8aeb1ca1a56` và `ab9971daaf9d`, không bị ghi đè hay xóa. |
| Running container comparison (4 container) | **PASS** | Tất cả vẫn chạy image cũ, `RestartCount = 0`, `StartedAt` không đổi. |
| Docker Compose configuration | **PASS** *(kèm lưu ý promote `:latest`)* | `docker compose config` `exit code 0`, **`ExperimentSettings__ActivePhase: MAIN`**, mạng/port/depends_on hợp lệ. |
| Rollback plan & DB compatibility | **PASS** | Phương án rollback từng service rõ ràng; rollback app image không cần chạy Down migration. |
| Disk space (`C:\`) | **PASS** | `17.81 GB` trống (`3.91%`, đạt `≥ 15 GB`). |
| Live DB & Git baseline | **PASS** | Không tác động Live DB; Git baseline 18 mục giữ nguyên. |

### **KẾT LUẬN TỔNG THỂ: PASS — ĐỦ ĐIỀU KIỆN CHUYỂN SANG STEP 4 (DEPLOY BACKEND) SAU KHI ĐƯỢC PHÊ DUYỆT**

---

**STOP GATE — ĐANG DỪNG HOÀN TOÀN.** Không thực hiện Deploy, không đổi tag, không rollback thật, không restart/recreate container. Chờ phê duyệt riêng của người dùng cho **PHASE 4.3C – STEP 4: DEPLOY BACKEND** (gồm promote tag `adaptivedashboardresearch-backend:phase43c-step2` → `:latest` và chạy `docker compose up -d --no-build --no-deps backend`).
