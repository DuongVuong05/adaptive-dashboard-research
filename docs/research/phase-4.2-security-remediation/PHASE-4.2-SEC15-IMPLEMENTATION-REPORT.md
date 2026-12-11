# PHASE 4.2 – BATCH SEC-15: SQL BACKUP DATA PROTECTION — BÁO CÁO TRIỂN KHAI

**Dự án:** Adaptive Dashboard Research  
**Đề tài:** Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng  
**Batch:** SEC-15 — Ngăn 2 file SQL backup chứa dữ liệu nhạy cảm khỏi Git  
**Thời điểm thực hiện:** 2026-12-09 (UTC+7)  
**Cơ sở đối chiếu:** `docs/research/phase-4.2-security-remediation/PHASE-4.2-READ-ONLY-AUDIT-REPORT.md` (mục 3.4 — SEC-15/NV-01) và `PHASE-4.0-SECURITY-AUDIT.md` (SEC-15).  
**Nguyên tắc tuân thủ:** Không xóa/di chuyển/chỉnh sửa 2 file backup; không `git rm`; không migration; không kết nối database; không sửa `.env`/secret; không sửa source Backend/Frontend; không commit/push; không ghi đè báo cáo Phase 4.1/4.2 hiện có; bảo toàn toàn bộ thay đổi Git đang tồn tại.

---

## 1. BỐI CẢNH

Kiểm toán Phase 4.2 (READ-ONLY) xác nhận 2 file `pg_dump` thủ công nằm trong `backend/`:

| File | Kích thước | Số dòng | Trạng thái Git trước xử lý |
| :--- | :---: | :---: | :--- |
| `backend/backup_adaptive_dashboard_db.sql` | 164,794 bytes | 2,003 | Untracked (`?? backend/`) |
| `backend/backup_pre_cleanup.sql` | 173,144 bytes | 2,028 | Untracked (`?? backend/`) |

Nội dung đã được kiểm toán xác nhận (không in lại PII/hash trong báo cáo này): tổng cộng **10 password hash** Identity, email, họ tên, dữ liệu sinh viên và bảng `ExperimentSubjectMappings` (liên kết `ParticipantCode ↔ UserId` — phá vỡ tính ẩn danh của người tham gia nghiên cứu). Lỗ hổng: `.gitignore` chưa có quy tắc chặn `backend/backup_*.sql` → nguy cơ dữ liệu bị đưa vào commit đầu tiên của toàn bộ mã nguồn.

**Điều kiện an toàn đã xác minh trước khi xử lý:** 2 file backup **chưa từng được Git track** (`git ls-files -- backend/` = rỗng; commit duy nhất `f3005bd` chỉ chứa `.gitignore` + `README.md`) → **không cần `git rm`**, chỉ cần bổ sung quy tắc ignore.

---

## 2. FILE ĐÃ THAY ĐỔI

| File | Thay đổi | Phạm vi |
| :--- | :--- | :--- |
| `.gitignore` | Bổ sung nhóm quy tắc chặn database backup/dump (xem mục 3) | Duy nhất file này được sửa trong batch |

Không có bất kỳ file nào khác bị sửa, xóa, di chuyển hay đổi tên.

---

## 3. QUY TẮC ĐÃ BỔ SUNG VÀO `.gitignore`

```gitignore
# Database backups & dumps (Phase 4.2 SEC-15).
# Giữ theo dõi: backend/schema.sql và backend/AdaptiveDashboard.Backend/Data/SqlMigrations/*.sql.
backend/backup_*.sql
*backup*.sql
*.sql.bak
*.dump
backups/
```

- Quy tắc chính theo yêu cầu: `backend/backup_*.sql`.
- 4 quy tắc phòng thủ bổ sung (`*backup*.sql`, `*.sql.bak`, `*.dump`, `backups/`) theo đúng phương án "Gia cố `.gitignore`" của audit Phase 4.2 (mục 3.4.4). Cả 5 quy tắc đều **không** khớp với `backend/schema.sql` hay bất kỳ file nào trong `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/` (14 file).

---

## 4. KẾT QUẢ KIỂM TRA TỪNG FILE (git check-ignore)

| Đối tượng kiểm tra | Kỳ vọng | Kết quả thực tế | Đánh giá |
| :--- | :--- | :--- | :---: |
| `backend/backup_adaptive_dashboard_db.sql` | Bị ignore | Match `.gitignore:38` (`*backup*.sql`) | **PASS** |
| `backend/backup_pre_cleanup.sql` | Bị ignore | Match `.gitignore:38` (`*backup*.sql`) | **PASS** |
| `backend/backup_test.sql` (tên giả lập) | Bị ignore | Match `.gitignore` | **PASS** |
| `any.sql.bak` / `db/export.dump` / `backend/backups/x.sql` (giả lập) | Bị ignore | Match `.gitignore:39-41` | **PASS** |
| `backend/schema.sql` | **KHÔNG** bị ignore | `git check-ignore` rc=1 (không match) | **PASS** |
| `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/*.sql` (14 file) | **KHÔNG** bị ignore | `git check-ignore` rc=1 (không match) | **PASS** |
| `.env` / `.env.example` | `.env` ignore, `.env.example` giữ | rc=0 / rc=1 | **PASS** *(hành vi cũ bảo toàn)* |

---

## 5. KẾT QUẢ GIT STATUS

- `git status --short`: danh sách thay đổi **không phát sinh mục mới** — `M .gitignore` (nay chứa thêm nhóm SEC-15), `M README.md` và các mục untracked trước đó đều nguyên trạng; `?? backend/` vẫn hiển thị như trước (Git thu gọn thư mục untracked, không liệt kê 2 file backup).
- `git status --ignored --short`: 2 file backup xuất hiện với trạng thái `!!` (đã bị ignore) — xác nhận quy tắc có hiệu lực:
  ```
  !! backend/backup_adaptive_dashboard_db.sql
  !! backend/backup_pre_cleanup.sql
  ```
- `git ls-files -- backend/backup_*.sql` = **0** — không có file backup nào bị Git theo dõi hoặc chuẩn bị đưa vào commit.
- `git diff -- .gitignore`: chỉ chứa thay đổi SEC-15 của batch này + các thay đổi `.gitignore` đã tồn tại từ trước (giữ nguyên, không ghi đè).
- Không sử dụng `git add`, `git commit`, `git push` — đúng cam kết.

---

## 6. KẾT QUẢ KIỂM THỬ (XÁC MINH)

1. **Tính nguyên vẹn file (SHA-256, trước = sau khi xử lý):**

| File | SHA-256 |
| :--- | :--- |
| `backend/backup_adaptive_dashboard_db.sql` | `03b2a4bb36594041b2597163e4f7b2bb978dcfc28b2f64626409f81ed856f479` |
| `backend/backup_pre_cleanup.sql` | `c231a4d629a5e6a334e343004a8bc415b356b03e503af892d437e3264615d946` |
| `backend/schema.sql` | `4580554087cac92b32aea61d7c275c893b36cd1cda7f5f3c21ede5aca0316ed6` |

   → 2 file backup **nguyên vẹn 100%** (không xóa, không di chuyển, không chỉnh sửa nội dung).

2. **Mount schema.sql không bị ảnh hưởng:** `docker-compose.yml:18` vẫn trỏ `./backend/schema.sql:/docker-entrypoint-initdb.d/01_schema.sql:ro` — hợp lệ.
3. **Không ảnh hưởng source code:** 0 thay đổi ở Backend/Frontend/ai-service/scripts; 0 kết nối database; 0 migration.
4. **Không in dữ liệu nhạy cảm:** báo cáo này chỉ dẫn lại số liệu thống kê từ audit Phase 4.2 (số hash/số dòng), không in bất kỳ hash mật khẩu, email, PII hay nội dung SQL nào.

---

## 7. NHỮNG VIỆC CHƯA THỰC HIỆN (CHỜ PHÊ DUYỆT / NGOÀI PHẠM VI BATCH)

1. **Chưa xóa hoặc di chuyển 2 file backup ra khỏi `backend/`** — theo đúng giới hạn batch ("Bảo toàn file gốc, không tự ý xóa"). Audit Phase 4.2 đề xuất bước tiếp theo thuộc thao tác người vận hành: quyết định giữ (di chuyển sang lưu trữ riêng ngoài repo, mã hóa/phân quyền) hoặc xóa vĩnh viễn — **chờ quyết định của người quản lý**.
2. **Chưa xử lý các batch còn lại của Phase 4.2:** SEC-13 (DB configuration), P1-04 (HTTPS/Reverse Proxy), P1-05 (Rate Limiting), ROT-01 (xoay secret thực tế) — thực hiện tuần tự sau khi batch này được phê duyệt.
3. **Chưa commit/push/tag** — theo nguyên tắc dự án; thời điểm khóa phiên bản sẽ do người quản lý quyết định sau khi hoàn tất các batch.

---

## 8. KẾT LUẬN BATCH SEC-15

| Tiêu chí nghiệm thu | Trạng thái |
| :--- | :---: |
| 2 file backup SQL bị Git ignore (`backend/backup_*.sql`) | **PASS** |
| `backend/schema.sql` không bị ignore | **PASS** |
| `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/*.sql` (14 file) không bị ignore | **PASS** |
| 2 file backup nguyên vẹn (checksum trước = sau; không xóa/di chuyển/sửa) | **PASS** |
| Không file backup nào bị Git theo dõi (`git ls-files` = 0) | **PASS** |
| Git diff chỉ chứa thay đổi được phép; thay đổi tồn tại trước đó được bảo toàn | **PASS** |
| Không commit/push, không `git rm`, không migration, không kết nối DB, không in secret/PII | **PASS** |

**KẾT LUẬN: BATCH SEC-15 HOÀN TẤT — PASS.** Chờ phê duyệt trước khi chuyển sang Batch SEC-13.
