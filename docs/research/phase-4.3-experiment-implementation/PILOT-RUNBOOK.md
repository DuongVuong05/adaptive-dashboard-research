# PILOT RUNBOOK — VẬN HÀNH THỬ NGHIỆM CHO 5–8 NGƯỜI THAM GIA

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-10 (UTC+7) — cập nhật 2026-12-11 (migration 006, phase PILOT, exit criteria, rollback)  
**Trạng thái hệ thống:** đã hoàn tất Phase 4.3B (12 batch), full suite 0 FAIL trên isolated DB; Giai đoạn 1 (11 phase) PASS 177/0/83.  
**Mục đích:** hướng dẫn từng bước đưa 5–8 người tham gia vào thử nghiệm thật trên hệ thống live.

---

## 0. ĐIỀU KIỆN TIÊN QUYẾT (LÀM ĐÚNG THỨ TỰ — 1 LẦN)

Hệ thống hiện đang chạy (backend :5005, frontend :3005, TLS proxy :443, DB :5442). **Các việc bắt buộc trước khi người tham gia đăng nhập:**

> ✅ **TRẠNG THÁI 2026-12-11 (đã hoàn tất trên môi trường live hiện tại — chỉ chạy lại khi triển khai môi trường MỚI):**
> - Migration `005` và `006` **đã áp** lên live DB (backup trước 006: `backups/live_db_pre_006_20261211_215153.dump`, đã validate restore 100% parity).
> - `EXPERIMENT_ACTIVE_PHASE=PILOT` đã bật trong `.env` và backend đã restart để áp dụng (xác minh `docker inspect`: `ExperimentSettings__ActivePhase=PILOT`).
> - Preflight đã chạy sau migrate: exit 0, không có `PREFLIGHT … FAILED`.

### Bước A — Backup + áp migration 005 & 006 lên LIVE DB (chỉ cho triển khai MỚI)

```bash
# A1. Backup (bắt buộc, mẫu ROT-01)
docker exec adaptive_dashboard_db pg_dump -U "$(grep '^POSTGRES_USER=' .env | cut -d= -f2-)" \
  -d "$(grep '^POSTGRES_DB=' .env | cut -d= -f2-)" \
  > backups/live_db_pre_006_$(date +%Y%m%d_%H%M%S).dump

# A2. Áp migration 005 (cột D2LearningStartedAt — bắt buộc cho Learning gate B2)
docker exec -i adaptive_dashboard_db psql -U "$(grep '^POSTGRES_USER=' .env | cut -d= -f2-)" \
  -d "$(grep '^POSTGRES_DB=' .env | cut -d= -f2-)" -v ON_ERROR_STOP=1 \
  < backend/AdaptiveDashboard.Backend/Data/SqlMigrations/005_Phase43_D2Learning_Up.sql

# A2b. Áp migration 006 (cột DashboardCondition trên 4 bảng telemetry + 2 partial index —
# bắt buộc cho tách cohort D2_OFF/D2_ON ở RQ4/H4; thêm 11/12/2026)
docker exec -i adaptive_dashboard_db psql -U "$(grep '^POSTGRES_USER=' .env | cut -d= -f2-)" \
  -d "$(grep '^POSTGRES_DB=' .env | cut -d= -f2-)" -v ON_ERROR_STOP=1 \
  < backend/AdaptiveDashboard.Backend/Data/SqlMigrations/006_Phase43_TelemetryCondition_Up.sql

# A3. Preflight fail-closed (blocks 8-16; chú ý block 15: history phải có đúng migration initial —
# live DB chưa từng Migrate() nên vẫn 1 dòng)
docker exec -i adaptive_dashboard_db psql -U "$(grep '^POSTGRES_USER=' .env | cut -d= -f2-)" \
  -d "$(grep '^POSTGRES_DB=' .env | cut -d= -f2-)" -v ON_ERROR_STOP=1 \
  < backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Preflight_InspectSchemaAndData.sql
```

### Bước B — Bật campaign phase PILOT

`docker-compose.yml` đã được cấu hình sẵn `ExperimentSettings__ActivePhase: ${EXPERIMENT_ACTIVE_PHASE:-PILOT}` (mặc định PILOT). Chỉ cần **restart backend** để áp dụng:

```bash
docker compose up -d backend
```

> Nếu muốn chạy theo MAIN: thêm `EXPERIMENT_ACTIVE_PHASE=MAIN` vào `.env` rồi restart. Khuyến nghị giữ PILOT để dữ liệu 5–8 người được tách đúng phase khi phân tích (`?phase=PILOT`). Không đổi `EnforceControlledProtocol` (mặc định true = đúng thiết kế controlled).

### Bước C — Smoke test 1 vòng đầy đủ trước khi mời người thật

Dùng 1 tài khoản thử (hoặc chính tài khoản của bạn), đi đủ checklist 13 mục trong `PHASE-4.3B-B11-PREPARATION-REPORT.md` mục 4 (banner khóa mode, LEARNING đếm ngược ≥180s, D2_OFF ẩn explanation, accept/undo, abort → tạo phiên mới OK).

---

## 1. TẠO TÀI KHOẢN NGƯỜI THAM GIA (5–8 tài khoản)

- Đăng nhập bằng tài khoản **ADMIN** (email/password bootstrap trong `.env`: `ADMIN_EMAIL`/`ADMIN_PASSWORD`).
- Vào menu **"Quản lý tài khoản"** (Sidebar → ADMIN) hoặc **"Quản lý người dùng (Import)"** để tạo tài khoản thật:
  - Vai trò (khớp QD-4 `PA3-A`): tuyển **`LECTURER` và `STUDENT`** (đề xuất **3–4 Giảng viên + 3–4 Sinh viên** trong tổng 5–8 người Pilot định lượng). **Không đưa tài khoản vai trò `LEADERSHIP` chưa khóa điều kiện vào mẫu Pilot định lượng** do lỗ hổng `F3-08` (nếu có người dùng `LEADERSHIP` góp ý đề bài `LEA-T1..T4`, tổ chức riêng 1–2 buổi định tính `TASK_CLARITY_CHECK` và tách biệt hoàn toàn khỏi dữ liệu định lượng Pilot theo `E3-1`).
  - Trước phiên Pilot đầu tiên: chạy kiểm tra read-only trên Live DB xác nhận đủ **12 tác vụ active (`4/4/4`)** (`QD4-08`).
  - Bắt buộc: email thật (hoặc email nội bộ nhận được OTP kích hoạt), trạng thái **ACTIVE**, email **đã xác thực**.
  - **Bắt buộc cấp dữ liệu học vụ thực nghiệm (`P0-6`):** Sau khi tạo tài khoản `LECTURER` hoặc `STUDENT`, bấm ngay nút **`Cấp dữ liệu TN`** trên dòng tài khoản đó trong màn hình **`Quản lý tài khoản`** (gọi idempotent `POST /api/experiments/admin/provision-participant-data`) để cấp đủ 5 học phần, bài tập, lịch dạy/điểm mẫu chuẩn; nếu không bấm nút này, Dashboard người tham gia sẽ trống `0 học phần`.
  - **Tuyệt đối không dùng demo accounts** (`*.demo`, `DTC*`, `SYN*`) — đã bị vô hiệu theo thiết kế, JWT sẽ từ chối (401).
- Ghi lại ánh xạ: Họ tên ↔ tài khoản ↔ mã phiên sau khi họ bắt đầu (để theo dõi + đối chiếu CSV M10 không PII).

---

## 2. KỊCH BẢN CHO MỖI NGƯỜI THAM GIA (≈20–30 phút)

Hướng dẫn người tham gia (đọc kỹ trước khi bắt đầu):

1. **Đăng nhập** vào hệ thống bằng tài khoản được cấp.
2. Mở nút **"Thực nghiệm (T1–T4)"** trên Header.
3. Trong modal, bấm **tạo phiên** — hệ thống (server) tự gán thứ tự 4 điều kiện **D0 → D1 → D2_OFF → D2_ON** (6 hoán vị × 2 thứ tự explanation, cân bằng tự động).
4. **Ở mỗi điều kiện:** thực hiện đủ các tác vụ hiển thị (quan sát widget theo chỉ dẫn, nhập đáp án) → bấm nộp kết quả từng tác vụ → nộp **khảo sát** điều kiện đó → bấm **"Sang điều kiện tiếp"**.
5. **Khi vào D2 lần đầu:** banner **"🧪 LEARNING — còn Xs"** hiện đếm ngược; hệ thống yêu cầu **tối thiểu 3 phút tương tác tự do** trước khi nút **"Khóa hồ sơ D2 → Đánh giá"** sáng. Khuyến khích: khám phá dashboard, xem đề xuất, kéo/thả widget trong lúc chờ.
6. **D2_OFF:** mọi lời giải thích (explanation) sẽ **ẩn** — đây là thiết kế nghiên cứu (biến độc lập), **không phải lỗi**. Người tham gia vẫn dùng đề xuất bình thường.
7. **D2_ON:** lời giải thích hiện đầy đủ.
8. Sau khi hoàn tất điều kiện cuối cùng, phiên **tự chuyển COMPLETED**.
9. **Ngay sau khi kết thúc phiên (Secondary GT — `2A`):** Điều phối viên phát phiếu giấy/Google Form đánh giá mức độ hữu ích của 6–7 widget thuộc vai trò (sắp xếp theo thứ tự bảng chữ cái, thang `0–2`, không hiển thị thứ hạng hay điểm số, điền đúng `ParticipantCode` và `ExperimentSessionCode`).
10. **Lưu ý kiểm soát độ sạch cho người tham gia:**
   - Không tự đổi chế độ D0/D1/D2 bằng nút trên Header/Sidebar — đã bị khóa ("🔒 Chế độ do thực nghiệm kiểm soát").
   - **Không mở ngăn kéo `InteractionDrawer` (Tab M5 Hồ sơ sở thích) trong điều kiện `D2_OFF`** — nếu phát hiện người tham gia mở xem điểm `R/I/E` trước khi nộp khảo sát `D2_OFF`, điều phối viên bắt buộc ghi nhận vào Attrition Log để loại phiên đó khỏi RQ4 (`E3-2`).
   - Không đóng trình duyệt giữa chừng; nếu gặp sự cố kỹ thuật, bấm **"Hủy phiên"** trong modal rồi tạo phiên mới (quy định: mỗi lúc chỉ 1 phiên IN_PROGRESS).

---

## 3. GIÁM SÁT TRONG QUÁ TRÌNH CHẠY (nghiên cứu viên / LEADERSHIP)

- Theo dõi tiến độ từng người: modal của người đó hiển thị `Task x/y` mỗi điều kiện + trạng thái survey.
- Thống kê tổng: `GET /api/experiments/metrics?format=json&phase=PILOT` (tài khoản LEADERSHIP/ADMIN).
- Xuất CSV bất kỳ lúc nào: `GET /api/experiments/metrics?format=csv&dataset=results&phase=PILOT` (và `dataset=surveys`, `dataset=feedbacks`).
- Nếu ai đó bị kẹt: kiểm tra phiên ở trạng thái IN_PROGRESS cũ → cho họ bấm "Hủy phiên" (hoặc admin dùng API abort với tư cách coordinator).

---

## 4. KẾT THÚC ĐỢT THỬ NGHIỆM

1. Xuất đủ 3 CSV (results / surveys / feedbacks) với `phase=PILOT`; lưu vào `results/` với tên có timestamp.
2. Mở CSV bằng **Microsoft Excel 16.0** để kiểm tra hiển thị (BOM/UTF-8, cột `ConditionSequenceIndex`, không PII).
3. Backup lần 2: `pg_dump` toàn bộ live DB sau đợt chạy (đặt tên `live_db_post_pilot_*`).
4. Khóa tài khoản người tham gia (tùy chọn) nếu không dùng tiếp.
5. Bàn giao dữ liệu + báo cáo cho phân tích (B10 chờ phương pháp gán nhãn của GVHD).

---

## 4B. TIÊU CHÍ NGHIỆM THU PILOT (EXIT CRITERIES)

> **Nguồn:** `docs/PHASE-3.6-GVHD-DECISION-LOG.md` (DEC-05, trạng thái `PENDING GVHD`) + `PHASE-4.3-GVHD-DECISION-PACKAGE.md` (QD-4/DEC-05). **Không tự quyết định thay GVHD** — đây là bảng đối chiếu để điều phối viên báo cáo, GVHD là người chốt.

1. **0 lỗi nghiêm trọng (P0)** trong suốt đợt Pilot (không mất dữ liệu, không sai điều kiện, không 500 hàng loạt).
2. **Đạt tối thiểu `>= 5` phiên hợp lệ `COMPLETED` và tỷ lệ hoàn thành `>= 90%`** (trong nhóm không rút lui), **100% phiên hợp lệ đủ 4 điều kiện** (`D0 → D1 → D2_OFF → D2_ON`).
3. **0 orphan / duplicate** trong CSV xuất (M10): mọi dòng `results`/`feedbacks` phải có session hợp lệ, không trùng lặp idempotency.
4. **CSV sạch**: 3 file CSV (results / surveys / feedbacks) mở đúng Excel 16.0, không PII, có `ConditionSequenceIndex`.
5. **Code freeze**: không đổi trọng số thuật toán (`AlgorithmVersion`), trọng số hành vi (QD-2/M-4) và giao thức điều kiện trong suốt Pilot.

## 4C. XỬ LÝ SỰ CỐ & ROLLBACK

**Phân loại sự cố:**
- **Sự cố phiên người tham gia** (kẹt task, mất mạng): cho người đó bấm "Hủy phiên" → tạo phiên mới (quy định 1 phiên IN_PROGRESS mỗi lúc). Ghi lại lý do vào attrition log để báo cáo loại trừ.
- **Sự cố backend/frontend**: kiểm tra `docker logs adaptive_dashboard_backend` / `docker logs adaptive_dashboard_frontend`; nếu cần khởi động lại thì **dừng tuyển người mới**, backup DB trước, rồi mới restart.
- **Sự cố dữ liệu nghi ngờ**: dừng thu thập, backup ngay, chạy preflight read-only trước khi kết luận.

**Rollback database (chỉ khi migration mới gây lỗi):**

```bash
# R1. Restore từ backup gần nhất (mẫu ROT-01 — đã validate thực tế 11/12/2026 trên DB test:
#     pg_restore --no-owner --no-privileges, 33 bảng, 9 phiên legacy khớp 100%)
docker exec -i adaptive_dashboard_db pg_restore -U "$(grep '^POSTGRES_USER=' .env | cut -d= -f2-)" \
  -d "$(grep '^POSTGRES_DB=' .env | cut -d= -f2-)" --clean --if-exists --no-owner --no-privileges \
  < backups/live_db_pre_006_<timestamp>.dump

# R2. Hoặc rollback migration đơn lẻ bằng Down-script (đã có sẵn 000..006_Down.sql)
#     — chỉ dùng khi migration vừa áp chưa có dữ liệu mới phụ thuộc cột đó.

# R3. Sau rollback, bắt buộc chạy lại preflight read-only để xác nhận schema chuẩn
docker exec -i adaptive_dashboard_db psql -U "$(grep '^POSTGRES_USER=' .env | cut -d= -f2-)" \
  -d "$(grep '^POSTGRES_DB=' .env | cut -d= -f2-)" -v ON_ERROR_STOP=1 \
  < backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Preflight_InspectSchemaAndData.sql
```

## 5. TROUBLESHOOTING NHANH

| Triệu chứng | Nguyên nhân / xử lý |
| :--- | :--- |
| Không tạo được phiên (409 "IN_PROGRESS") | Đang còn phiên cũ → bấm "Hủy phiên" hoặc hoàn tất phiên cũ |
| Nút "Khóa hồ sơ D2" xám | LEARNING chưa đủ 180s — chờ đếm ngược về 0 |
| Không thấy explanation ở D2_OFF | Đúng thiết kế — không phải lỗi |
| Đổi mode bị chặn | Đúng thiết kế (D-13b/B1) — mode do server điều khiển theo điều kiện |
| Đăng nhập 401 với tài khoản demo | Demo accounts đã bị vô hiệu — dùng tài khoản thật ACTIVE |
| 409 khi nộp kết quả tác vụ | Chưa bấm bắt đầu tác vụ (StartTask) hoặc tác vụ đã khóa (hoàn thành rồi) |
| Backend không lên sau khi đổi config | Kiểm tra `docker compose up -d backend` + log container |

---

## 6. LƯU Ý NGHIÊN CỨU (NHẮC LẠI)

- Dữ liệu của 5–8 người là **PILOT** — sau khi có kết quả, mới quyết định MAIN với cỡ mẫu lớn hơn.
- Trọng số SEARCH +1.5 / RESIZE +1.0 đang **chờ GVHD chốt** (M-4) — không ảnh hưởng luồng chạy, chỉ ảnh hưởng tín hiệu implicit khi phân tích.
- Toàn bộ dữ liệu đánh giá chính (DurationMs, InteractionCount, AcceptedCount, IsCompleted) do **server tính** — không tin client.
