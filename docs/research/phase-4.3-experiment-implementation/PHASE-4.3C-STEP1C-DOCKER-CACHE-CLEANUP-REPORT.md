# PHASE 4.3C – STEP 1C: CONTROLLED DOCKER BUILD CACHE CLEANUP REPORT

**Dự án:** Adaptive Dashboard Research  
**Thời điểm thực thi cleanup:** `2026-12-10T11:50:23+07:00`  
**Lệnh duy nhất được phê duyệt & thực thi:** `docker builder prune --filter "until=168h"`  
**Trạng thái tổng thể:** **Cleanup PASS / Disk space WARNING** *(đã giải phóng `7.492 GB` Build Cache nội bộ Docker; ổ `C:\` trên Windows NTFS còn `7.46 GB` do cơ chế đĩa ảo WSL2 `ext4.vhdx` không tự co lại khi Docker đang chạy — chưa đạt mốc `15 GB` / `20 GB`)*.

---

## A. Pre-Cleanup Inspection (Giai đoạn A)

### A1. Dung lượng ổ `C:\` trước cleanup
- **Tổng dung lượng:** `455.11 GB`
- **Đã sử dụng:** `447.62 GB`
- **Còn trống:** **`7.49 GB` (`1.65%`)**
- **Mục tiêu trước Build:** tối thiểu `15 GB`, khuyến nghị `20 GB`

### A2. Docker Build Cache & Docker Disk Usage trước cleanup
- **`docker system df` (Pre):**
  - `Images`: `200` total, `28` active, `21.99 GB` (`14.98 GB` / 68% reclaimable)
  - `Containers`: `32` total, `25` active, `1.853 MB` (`401.2 kB` / 21% reclaimable)
  - `Local Volumes`: `68` total, `15` active, `4.017 GB` (`3.09 GB` / 76% reclaimable)
  - `Build Cache`: **`698` total**, `0` active, **`14.66 GB`** (`14.66 GB` reclaimable)
- **`docker builder du` (Pre):**
  - Tổng dòng output: `703` (`698` cache records)
  - `Shared`: `5.195 GB` | `Private`: `14.66 GB` | `Reclaimable`: `19.86 GB` | `Total`: `19.86 GB`

### A3. Backup Images trước cleanup (khớp 100% baseline)
| Tag backup | Full Image ID | Short ID | Khớp baseline |
| :--- | :--- | :---: | :---: |
| `adaptivedashboardresearch-backend:pre-pilot-20261210` | `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280` | `b8aeb1ca1a56` | **KHỚP** |
| `adaptivedashboardresearch-frontend:pre-pilot-20261210` | `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5` | `ab9971daaf9d` | **KHỚP** |

### A4. Database Backup trước cleanup (khớp 100% baseline)
- **File:** `backups/live_db_pre_005_20261210_074714.dump`
- **Tồn tại:** `True`
- **Kích thước:** `200,767 bytes` (`SizeMatches = True`)
- **SHA-256:** `3ffb3148a1829488e54145d0eade73a2835a7becd5dc696305bc2db8ccd2a267` (`SHA256Matches = True`)

### A5. Containers & Docker Volumes trước cleanup
| Container | Container ID (short) | Status | StartedAt (UTC) | RestartCount |
| :--- | :--- | :---: | :--- | :---: |
| `adaptive_dashboard_db` | `6680700bab86` | `running` | `2026-12-09T10:55:53.358221857Z` | `0` |
| `adaptive_dashboard_backend` | `8f214bed687a` | `running` | `2026-12-09T12:30:12.572371892Z` | `0` |
| `adaptive_dashboard_frontend` | `d51fe305f608` | `running` | `2026-12-09T12:32:01.053904498Z` | `0` |
| `adaptive-tls-proxy` | `9ac755446ffe` | `running` | `2026-12-09T10:58:32.301584933Z` | `0` |

- **Docker Volumes (Pre):** **`68` volumes** (bao gồm `adaptive_dashboard_postgres_data`, `adaptive_dashboard_test_data`, `booking-tour_*`, `smartstay_*`, `dbms-lab_*`, `restaurant-*`, `mssv-de32-chat-system_*`, `eventpulse_test_*`, `supportsystem_sqlserver-data`, `ttcs_*`, `wordpress-docker-lab_*`, `docker-kt1_db-data`, `docker-php-mysql_db_data`, `th6_*`, `mysql_data`, `s55_verify_pg18_vol` và 27 anonymous hash volumes).

---

## B. Cleanup Execution (Giai đoạn B)

- **Lệnh thực thi chính xác:** `docker builder prune --filter "until=168h"` *(không thêm bất kỳ flag nào khác, xác nhận tương tác `y` sau khi kiểm tra lời nhắc chỉ đề cập `dangling build cache`)*.
- **Thời điểm chạy:** `2026-12-10T11:50:23+07:00` (thời gian hoàn tất: `21s`).
- **Exit code:** **`0`** (Thành công).
- **Dung lượng Build Cache đã giải phóng:** **`7.492 GB`** (`131` cache records cũ từ `13 days ago` đến `2 months ago`).
- **Tóm tắt output Docker trả về:**
  ```text
  WARNING! This will remove all dangling build cache. Are you sure you want to continue? [y/N] y
  ID                                        RECLAIMABLE  SIZE       LAST ACCESSED
  5icwvbzst4xxoh52lnfv1vkoi*                true         435.1kB    3 weeks ago
  wth991s5ryiap8nofwvl0ww7h*                true         395.4kB    3 weeks ago
  ... (tổng cộng 131 cache records cũ > 168h đã xóa; 0 cảnh báo xóa dữ liệu ngoài Build Cache) ...
  b56sw4s0f2thcb6oua5u55mzz*                true         2.88MB     2 months ago
  b8lqnkvcuh68bojudklblwnf1*                true         81.51MB    2 months ago
  Total: 7.492GB
  ```

---

## C. Post-Cleanup Verification (Giai đoạn C)

### 1. So sánh Disk Space & WSL2 VHDX trước / sau
| Chỉ số | Trước cleanup | Sau cleanup | Chênh lệch |
| :--- | :---: | :---: | :---: |
| Ổ `C:\` Total | `455.11 GB` | `455.11 GB` | `0.00 GB` |
| Ổ `C:\` Used | `447.62 GB` | `447.64 GB` | `+0.02 GB` *(dao động hệ điều hành)* |
| Ổ `C:\` Free | **`7.49 GB` (`1.65%`)** | **`7.46 GB` (`1.64%`)** | `-0.03 GB` |
| `Docker\wsl\data\ext4.vhdx` | `46.59 GB` | `46.59 GB` | `0.00 GB` |

- **Khoảng cách tới mục tiêu dung lượng ổ `C:\`:**
  - Còn thiếu **`7.54 GB`** để đạt mốc tối thiểu **`15 GB`**.
  - Còn thiếu **`12.54 GB`** để đạt mốc khuyến nghị **`20 GB`**.
- **Giải thích kỹ thuật:** `docker builder prune --filter "until=168h"` đã giải phóng thành công **`7.492 GB` không gian nội bộ bên trong `ext4.vhdx`** (giúp bước Build sắp tới tái sử dụng ngay `7.492 GB` block trống bên trong đĩa ảo Docker mà không cần mở rộng `ext4.vhdx` trên `C:\`). Tuy nhiên, trên Windows Docker Desktop (WSL2), file `ext4.vhdx` không tự động thu nhỏ dung lượng vật lý trên phân vùng NTFS `C:\` khi Docker Desktop đang chạy.

### 2. So sánh Docker Build Cache & `docker system df` trước / sau
| Hạng mục | Trước cleanup | Sau cleanup | Đã giải phóng / Thay đổi |
| :--- | :---: | :---: | :---: |
| Build Cache Records (`docker system df`) | `698` | **`567`** | **`-131` records** |
| Build Cache Private (`docker system df`) | `14.66 GB` | **`7.169 GB`** | **`-7.491 GB` (`7.492 GB` reported)** |
| Build Cache Total (`docker builder du`) | `19.86 GB` (`5.195 GB` shared + `14.66 GB` private) | **`12.36 GB`** (`5.195 GB` shared + `7.169 GB` private) | **`-7.50 GB`** |
| Images (`docker system df`) | `200` (`28` active, `21.99 GB`) | `200` (`28` active, `21.99 GB`) | **Không đổi** |
| Containers (`docker system df`) | `32` (`25` active, `1.853 MB`) | `32` (`25` active, `1.853 MB`) | **Không đổi** |
| Local Volumes (`docker system df`) | `68` (`15` active, `4.017 GB`) | `68` (`15` active, `4.018 GB`) | **Số lượng không đổi (`68/68`)** |

### 3. Toàn vẹn Backup Images, Database Backup, Volumes, Containers & Live DB
- **Backup images:** Cả `adaptivedashboardresearch-backend:pre-pilot-20261210` (`sha256:b8aeb1ca1a56...`) và `adaptivedashboardresearch-frontend:pre-pilot-20261210` (`sha256:ab9971daaf9d...`) vẫn tồn tại và giữ nguyên Image ID 100%.
- **Database backup:** `backups/live_db_pre_005_20261210_074714.dump` còn tồn tại, đúng `200,767 bytes`, SHA-256 giữ nguyên `3ffb3148a1829488e54145d0eade73a2835a7becd5dc696305bc2db8ccd2a267`.
- **Docker volumes:** Giữ nguyên đúng `68/68` volumes (`VOLUMES_LIST_SHA256 = 3c7ed711cf1f5a0428280d93df4e1338bbbfecb7108ab3aacea957f14c53017e`), toàn bộ `adaptive_dashboard_postgres_data` và `adaptive_dashboard_test_data` nguyên vẹn.
- **Running containers:** Cả 4 container (`adaptive_dashboard_db`, `adaptive_dashboard_backend`, `adaptive_dashboard_frontend`, `adaptive-tls-proxy`) giữ nguyên Container ID, `Status = running`, `StartedAt`, `RestartCount = 0`.
- **Live DB (`adaptive_dashboard_db`):** Kiểm tra read-only xác nhận vẫn `33` bảng `public`, `22` cột `ExperimentSessions`, `1` dòng `__EFMigrationsHistory`, số dòng giữ nguyên (`9 / 521 / 12 / 3 / 3 / 17 / 124`), không có migration hay thao tác ghi.

---

## D. Final Status

| Hạng mục | Trạng thái | Bằng chứng |
| :--- | :---: | :--- |
| **Build Cache cleanup** | **PASS** | `docker builder prune --filter "until=168h"` trả `exit code 0`, giải phóng **`7.492 GB`** (`131` cache records cũ > 7 ngày); cache mới `< 24h` vẫn được bảo toàn. |
| **Disk space** | **WARNING** | Ổ `C:\` hiện còn **`7.46 GB` (`1.64%`)** trống (do `ext4.vhdx` `46.59 GB` không tự co trên NTFS khi Docker đang chạy); còn thiếu `7.54 GB` để đạt `15 GB` và `12.54 GB` để đạt `20 GB`. |
| **Backend backup image** | **PASS** | `adaptivedashboardresearch-backend:pre-pilot-20261210` nguyên vẹn `sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280`. |
| **Frontend backup image** | **PASS** | `adaptivedashboardresearch-frontend:pre-pilot-20261210` nguyên vẹn `sha256:ab9971daaf9d7dc5a2a76d1aa31ae58bc7d223e3cc18753622207a3d412158f5`. |
| **Database backup** | **PASS** | `backups/live_db_pre_005_20261210_074714.dump` tồn tại, `200,767 bytes`, SHA-256 `3ffb3148a1829488e54145d0eade73a2835a7becd5dc696305bc2db8ccd2a267`. |
| **Docker volumes** | **PASS** | Đủ `68/68` volumes nguyên vẹn trước và sau cleanup (`adaptive_dashboard_postgres_data`, `adaptive_dashboard_test_data` không bị tác động). |
| **Running containers** | **PASS** | Cả 4 container `running`, `RestartCount = 0`, `ContainerID` và `StartedAt` không đổi. |
| **Live DB** | **PASS** | Không migration, không ghi dữ liệu; schema & số dòng giữ nguyên 100%. |

---

## E. Recommendation

1. **Ổ `C:\` đã đạt `15 GB` chưa?** **CHƯA** — hiện còn `7.46 GB` trống (**thiếu `7.54 GB`**).
2. **Ổ `C:\` đã đạt mức khuyến nghị `20 GB` chưa?** **CHƯA** — còn **thiếu `12.54 GB`**.
3. **Có đủ điều kiện xem xét STEP 2 – BUILD không?**
   - **Về không gian nội bộ Docker:** Đã giải phóng được **`7.492 GB`** bên trong `ext4.vhdx` trong khi vẫn giữ lại cache `< 24h` của dự án → đủ rộng rãi về mặt nội bộ Docker để build `.NET 10` backend (`~268 MB` final image) + `Node/Vite` frontend (`~64 MB` final image) mà **gần như không làm phình `ext4.vhdx`** trên `C:\`.
   - **Về biên an toàn ổ hệ thống Windows `C:\` (`7.46 GB` / `1.64%` trống):** Vẫn là **WARNING**. Khuyến nghị người dùng chủ động giải phóng thêm `~8–13 GB` file ngoài dự án trên Windows (Recycle Bin, Downloads/installer cũ, `%TEMP%`) để đưa `C:\` lên `≥ 15–20 GB` trống trước khi phê duyệt **STEP 2 – BUILD** (hoặc xác nhận rõ chấp nhận build với `7.46 GB` trống trên `C:\` + `7.492 GB` không gian nội bộ vừa giải phóng trong `ext4.vhdx`).
   - Đồng thời cần chốt lại quyết định trước STEP 2 đối với: (a) áp dụng unified diff 3 dòng cho `frontend/nginx.conf` trước khi build hay giữ nguyên, và (b) xác nhận phạm vi Read-Only Smoke Test cho STEP 6.

---

**Trạng thái dừng:** Đã hoàn tất **PHASE 4.3C STEP 1C**. Không chạy thêm lệnh prune khác, không tự dọn ổ `C:\`, không sửa `frontend/nginx.conf`, không build/deploy/restart, không migration hay ghi Live DB, không thao tác Git. **Đang DỪNG chờ phê duyệt của người dùng.**
