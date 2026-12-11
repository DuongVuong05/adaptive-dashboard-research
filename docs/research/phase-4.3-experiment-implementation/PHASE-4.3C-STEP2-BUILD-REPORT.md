# PHASE 4.3C – STEP 2: BUILD BACKEND & FRONTEND REPORT (NO DEPLOY)

**Dự án:** Adaptive Dashboard Research  
**Thời điểm thực hiện:** 2026-12-10 13:39–13:42 (UTC+7)  
**Phạm vi:** Chỉ build 2 image mới (`adaptivedashboardresearch-backend:phase43c-step2` và `adaptivedashboardresearch-frontend:phase43c-step2`) từ source hiện tại, kiểm tra toàn vẹn sau build, **tuyệt đối chưa deploy hay thay thế container đang chạy**.  
**Kết luận:** **PASS**

---

## 1. Pre-Build Verification

| Hạng mục kiểm tra trước build | Kết quả thực tế | Trạng thái |
| :--- | :--- | :---: |
| Ổ `C:\` trước build (ngưỡng bắt buộc `≥ 15 GB`) | **`17.82 GB`** trống / `455.11 GB` (`3.92%`, `Meets15GB = True`) | **PASS** |
| Git branch & baseline | Branch `main`, 18 mục baseline (`M .gitignore`, `M README.md`, 16 mục untracked) | **PASS** |
| `frontend/nginx.conf` (STEP 1E fix) | Chứa chính xác `resolver 127.0.0.11 valid=10s ipv6=off;`, `set $backend_upstream http://backend:5000;`, `proxy_pass $backend_upstream;` | **PASS** |
| Backup image `pre-pilot-20261210` (backend & frontend) | Đều tồn tại, khớp 100% `b8aeb1ca1a56` và `ab9971daaf9d` | **PASS** |
| Tag mới `phase43c-step2` | Chưa tồn tại trước build (không ghi đè tag nào) | **PASS** |
| 4 container hiện tại | Đều `running`, `RestartCount = 0`, giữ nguyên `StartedAt` và `ImageID` | **PASS** |

---

## 2. Git Baseline và Source Scope

- **Branch:** `main` (`HEAD f3005bd`)
- **Working tree (`git status --short`):** Bảo toàn nguyên vẹn 18 mục baseline trước và sau build (`M .gitignore`, `M README.md`, và 16 mục untracked gồm `backend/`, `frontend/`, `docker-compose.yml`, `docs/`, ...).
- **Source đưa vào build:**
  - **Backend (`backend/AdaptiveDashboard.Backend`):** Toàn bộ Phase 4.3B (B1–B13) + Legacy Session Freeze Bug Fix (`ExperimentsController.FreezeD2Profile`). File `.dockerignore` loại trừ `bin/`, `obj/`, `.dotnet_home/`, `appsettings.Development.json`.
  - **Frontend (`frontend`):** Toàn bộ Phase 4.3B UI + `frontend/nginx.conf` đã cập nhật DNS động (STEP 1E). File `.dockerignore` loại trừ `node_modules/`, `dist/`, `.vite/`, `.env.development`, `.env.local`, `*.tsbuildinfo`.
- Không sửa bất kỳ file source, Dockerfile, `.env`, `docker-compose.yml` nào; không thao tác Git.

---

## 3. Backend Build Result

- **Lệnh build:** `docker build --progress=plain -f backend/AdaptiveDashboard.Backend/Dockerfile -t adaptivedashboardresearch-backend:phase43c-step2 backend/AdaptiveDashboard.Backend`
- **Build context / Dockerfile:** Khớp đúng cấu hình `docker-compose.yml` (`context: ./backend/AdaptiveDashboard.Backend`, `dockerfile: Dockerfile`).
- **Exit code:** **`0`** (thời gian build: `25s`; `dotnet restore` và `apt-get install curl` tái sử dụng cache).
- **Repository & Tag:** `adaptivedashboardresearch-backend:phase43c-step2`
- **Image ID:** `sha256:0abddadc4696e5ec1d3070a8224e5cecc6144945123da2a19b992c17a3a3f9d2` (short: `0abddadc4696`)
- **Created (UTC):** `2026-12-10T06:40:02.382542519Z` (`2026-12-10 13:40:02 +0700`)
- **Size:** `268 MB` (`267,970,853 bytes`)
- **Xác minh binary bên trong image mới (`--network none`):**
  - `/app/AdaptiveDashboard.Backend.dll`: `1,881,600 bytes` (`Dec 10 06:40 UTC`, so với bản cũ `1,769,984 bytes` ngày `Dec 9 12:21 UTC`).
  - Xác nhận có các symbol Phase 4.3B mới biên dịch trong metadata assembly: `get_D2LearningStartedAt=1`, `MinLearningSeconds=1`, `AbortSession=2`, `get_ExperimentPhase=1`, `get_ShowExplanations=1`.
- **Cảnh báo build đáng chú ý (không lỗi, đều là warning có sẵn từ trước):**
  - `NU1902` / `NU1903`: cảnh báo lỗ hổng đã biết của package `System.Security.Cryptography.Pkcs 10.0.0` (dependency gián tiếp có sẵn).
  - `ASPDEPR005` (`IPNetwork` / `KnownNetworks`), `CS8602` / `CS8604` / `CS8629` tại một số file có sẵn; **0 Error(s)**.
- **Kiểm tra ổ `C:\` giữa 2 lần build:** `17.80 GB` trống (`Meets15GB = True`).

---

## 4. Frontend Build Result

- **Lệnh build:** `docker build --progress=plain -f frontend/Dockerfile --build-arg VITE_API_BASE_URL=/api --build-arg VITE_USE_MOCK_API=false -t adaptivedashboardresearch-frontend:phase43c-step2 frontend`
- **Build context / Dockerfile / Args:** Khớp đúng cấu hình `docker-compose.yml` (`context: ./frontend`, `dockerfile: Dockerfile`, `VITE_API_BASE_URL=/api`, `VITE_USE_MOCK_API=false`).
- **Exit code:** **`0`** (thời gian build: `18s`; `npm ci` tái sử dụng cache; `tsc -b && vite build` biến đổi `2,231` modules thành công trong `4.38s`).
- **Repository & Tag:** `adaptivedashboardresearch-frontend:phase43c-step2`
- **Image ID:** `sha256:d5b915e2652b931686035f0f76a7f3085d6e11d046444034fcc310165b126394` (short: `d5b915e2652b`)
- **Created (UTC):** `2026-12-10T06:40:51.561269103Z` (`2026-12-10 13:40:51 +0700`)
- **Size:** `63.9 MB` (`63,904,337 bytes`)
- **Bundle tĩnh trong image:** `dist/index.html` (`0.82 kB`), `dist/assets/index-38ariG08.css` (`9.88 kB`), `dist/assets/index-DntC42_0.js` (`643.31 kB` / gzip `167.95 kB`).
- **Cảnh báo build đáng chú ý (không lỗi):**
  - Cảnh báo Vite về chunk JS > 500 kB (`643.31 kB` trước gzip) — bình thường với bundle SPA hiện tại; `npm notice` có bản npm mới.

---

## 5. Nginx Configuration Verification (Bên trong Frontend Image mới)

Kiểm tra bằng container tạm cô lập `docker run --rm --network none adaptivedashboardresearch-frontend:phase43c-step2 ...` (không kết nối mạng, không ảnh hưởng container đang chạy):

| Tiêu chí kiểm tra | Kết quả thực tế | Trạng thái |
| :--- | :--- | :---: |
| `nginx -t` | `syntax is ok` / `test is successful` (`FRONTEND_NGINX_T_EXIT_CODE=0`) | **PASS** |
| Có `resolver 127.0.0.11 valid=10s ipv6=off;` | Tồn tại tại dòng `28` của `/etc/nginx/conf.d/default.conf` | **PASS** |
| Có `set $backend_upstream http://backend:5000;` | Tồn tại tại dòng `29` của `/etc/nginx/conf.d/default.conf` | **PASS** |
| Có `proxy_pass $backend_upstream;` | Tồn tại tại dòng `30` của `/etc/nginx/conf.d/default.conf` | **PASS** |
| Không còn static `proxy_pass http://backend:5000/api/;` | Số dòng khớp = **`0`** | **PASS** |
| SPA assets `/usr/share/nginx/html/index.html` | Tồn tại (`820 bytes`, `Dec 10 06:40 UTC`) cùng thư mục `assets/` & `images/` | **PASS** |

---

## 6. Tổng hợp New Image IDs, Tags và Sizes

| Repository | Tag | Short ID | Full Image ID | Created (+07:00) | Size | Vai trò |
| :--- | :--- | :---: | :--- | :--- | :---: | :--- |
| `adaptivedashboardresearch-backend` | **`phase43c-step2`** | `0abddadc4696` | `sha256:0abddadc4696e5ec1d3070a8224e5cecc6144945123da2a19b992c17a3a3f9d2` | `2026-12-10 13:40:02` | `268 MB` | Image mới (chưa deploy) |
| `adaptivedashboardresearch-frontend` | **`phase43c-step2`** | `d5b915e2652b` | `sha256:d5b915e2652b931686035f0f76a7f3085d6e11d046444034fcc310165b126394` | `2026-12-10 13:40:51` | `63.9 MB` | Image mới (chưa deploy) |
| `adaptivedashboardresearch-backend` | `pre-pilot-20261210` & `latest` | `b8aeb1ca1a56` | `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280` | `2026-12-09 19:21:39` | `268 MB` | Backup rollback & đang chạy |
| `adaptivedashboardresearch-frontend` | `pre-pilot-20261210` & `latest` | `ab9971daaf9d` | `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5` | `2026-12-09 19:21:59` | `63.9 MB` | Backup rollback & đang chạy |

---

## 7. Backup Image Integrity

- `adaptivedashboardresearch-backend:pre-pilot-20261210`: Vẫn tồn tại, giữ nguyên 100% `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280`.
- `adaptivedashboardresearch-frontend:pre-pilot-20261210`: Vẫn tồn tại, giữ nguyên 100% `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5`.
- Cả hai tag `:latest` hiện tại cũng chưa bị ghi đè trong STEP 2 (đảm bảo tách bạch hoàn toàn giữa image ứng viên `phase43c-step2` và image đang chạy).

---

## 8. Container Integrity (Trước & Sau Build khớp 100%)

| Container | Container ID (short) | Image ID đang chạy (short) | Status | StartedAt (UTC) | RestartCount | Thay đổi |
| :--- | :---: | :---: | :---: | :--- | :---: | :---: |
| `adaptive_dashboard_db` | `6680700bab86` | `81bd698b4594` | `running` | `2026-12-09T10:55:53.358221857Z` | `0` | **Không đổi** |
| `adaptive_dashboard_backend` | `8f214bed687a` | `b8aeb1ca1a56` | `running` | `2026-12-09T12:30:12.572371892Z` | `0` | **Không đổi** |
| `adaptive_dashboard_frontend` | `d51fe305f608` | `ab9971daaf9d` | `running` | `2026-12-09T12:32:01.053904498Z` | `0` | **Không đổi** |
| `adaptive-tls-proxy` | `9ac755446ffe` | `3dd08163706a` | `running` | `2026-12-09T10:58:32.301584933Z` | `0` | **Không đổi** |

---

## 9. Disk Space Before / After

| Mốc đo | Ổ `C:\` Total | Ổ `C:\` Used | Ổ `C:\` Free | % Free | Đạt ngưỡng `≥ 15 GB` |
| :--- | :---: | :---: | :---: | :---: | :---: |
| Trước build | `455.11 GB` | `437.29 GB` | **`17.82 GB`** | `3.92%` | **PASS** |
| Sau build Backend | `455.11 GB` | `437.31 GB` | **`17.80 GB`** | `3.91%` | **PASS** |
| Sau build Frontend | `455.11 GB` | `437.32 GB` | **`17.78 GB`** | `3.91%` | **PASS** |

- **Mức tiêu hao ổ `C:\` của toàn bộ STEP 2:** Chỉ **`0.04 GB`** (`17.82` → `17.78 GB`), nhờ tái sử dụng không gian nội bộ `7.492 GB` đã giải phóng trong `ext4.vhdx` ở STEP 1C.
- **`docker system df` sau build:** `Images: 202` (`22.02 GB`), `Containers: 32` (`25` active), `Local Volumes: 68` (`4.027 GB`), `Build Cache: 574` (`7.254 GB`).

---

## 10. Warnings và Unresolved Issues (Không phải lỗi chặn build)

1. **Dependency vulnerability warnings (`NU1902` / `NU1903`)** trên `System.Security.Cryptography.Pkcs 10.0.0` (đã tồn tại từ trước; ghi nhận để theo dõi nâng cấp ở phase bảo trì sau, không sửa source trong STEP 2).
2. **Vite chunk size warning (`643.31 kB` > `500 kB`)** trên `index-DntC42_0.js` — cảnh báo tối ưu hiệu năng có sẵn của SPA, không ảnh hưởng chức năng.
3. **Lưu ý cho STEP 3 & STEP 4–5 (Tag promotion):** `docker-compose.yml` mặc định khởi chạy image `:latest` (build context của Compose). Vì STEP 2 giữ nguyên `:latest` trỏ về bản cũ và gắn tag mới `phase43c-step2`, ở **STEP 3 (Image Verification)** hoặc trước **STEP 4 (Deploy)** sẽ cần quyết định cách promote/tag `phase43c-step2` → `:latest` (khi được phê duyệt) trong khi luôn giữ cố định tag rollback `pre-pilot-20261210`.
4. **Live DB:** Không có bất kỳ thao tác ghi hoặc migration nào trong STEP 2.

---

## 11. Kết luận

### **KẾT LUẬN: PASS**

Toàn bộ 9 điều kiện nghiệm thu của **PHASE 4.3C – STEP 2 (BUILD)** đều đạt:
- Backend image `adaptivedashboardresearch-backend:phase43c-step2` (`0abddadc4696`) build thành công (`exit code 0`, 0 errors).
- Frontend image `adaptivedashboardresearch-frontend:phase43c-step2` (`d5b915e2652b`) build thành công (`exit code 0`, 0 errors).
- Nginx dynamic DNS fix tồn tại đầy đủ trong frontend image mới và `nginx -t` đạt `exit code 0`.
- Hai tag backup `pre-pilot-20261210` và cả 2 tag `:latest` nguyên vẹn 100%.
- Bốn container đang chạy hoàn toàn không bị restart/recreate.
- Ổ `C:\` còn **`17.78 GB`** (`≥ 15 GB`).
- Live DB và Git baseline được bảo toàn tuyệt đối.

---

**STOP GATE — ĐANG DỪNG HOÀN TOÀN.** Chờ phê duyệt của người dùng trước khi tiến hành **PHASE 4.3C – STEP 3: IMAGE VERIFICATION & ROLLBACK CHECK**.
