# WAVE 2 READINESS REPORT (PHASE 4.2B – PREPARATION SUMMARY)

**Dự án:** Adaptive Dashboard Research  
**Giai đoạn:** Phase 4.2B – Wave 2 Preparation (**STRICT READ-ONLY – CHƯA TRIỂN KHAI BATCH C, D, E**)  
**Trạng thái:** **`READY FOR USER APPROVAL – AWAITING CONFIRMATION ON 4 DESIGN CHECKPOINTS BEFORE BATCH C`**

---

## 1. XÁC NHẬN AN TOÀN & HOÀN TẤT BỘ HỒ SƠ CHUẨN BỊ ĐỢT 2

- **Chế độ READ-ONLY được tuân thủ 100%:**
  - `0` dòng source code backend/frontend bị sửa.
  - `0` file migration SQL được tạo hoặc thực thi.
  - `0` thao tác ghi lên database test hoặc live database `adaptive_dashboard_db`.
  - `0` lệnh Git ghi (`commit`, `push`, `tag`, `reset`, `checkout`, `stash`).
  - `0` báo cáo cũ bị ghi đè; bảo toàn toàn bộ kết quả Wave 1 (**79/79 PASS**).
- **Đã hoàn tất đủ 9/9 tài liệu bàn giao tại `docs/research/phase-4.2-wave2-preparation/`:**
  1. `DEC-03-TASK-SPECIFICATION.md` — Đặc tả 12 tác vụ (4/4/4) với đủ 14 thuộc tính, quy tắc chấm và phân tích chống ghi nhớ giữa các condition.
  2. `CORRECT-ANSWER-VALIDATION-DESIGN.md` — Thiết kế Hybrid Evaluator (`STATIC` + `DYNAMIC_QUERY`), 4 kiểu đáp án, bảo mật không lộ `CorrectAnswer`, khóa `HTTP 409` và chống race đồng thời.
  3. `W08-SYNTHETIC-DATA-DESIGN.md` — Thiết kế 3 SV nguy cơ cao tổng hợp (`SYN2450001..003`) + 3 SV `KTPMK23A` (`SYN2451001..003`) + phân hóa `DueDate`/`PENDING` + phân tích cấp phát dữ liệu cho tài khoản thí sinh `LECTURER`/`STUDENT`.
  4. `BATCH-C-IMPLEMENTATION-PLAN.md` — Kế hoạch chi tiết Batch C (6 hoán vị × 2 ON/OFF, khóa pha, `D2` 2-phase freeze, tách `SatisfactionScore`).
  5. `BATCH-D-IMPLEMENTATION-PLAN.md` — Kế hoạch chi tiết Batch D (`CorrectAnswer`, server validation, `409`, 4/4/4 tasks, W08 synthetic data).
  6. `BATCH-E-IMPLEMENTATION-PLAN.md` — Kế hoạch chi tiết Batch E (`UserInteractions.ExperimentSessionId`/`ExperimentTaskId`, partial unique index, M10 phase filter, CSV `ConditionSequenceIndex`).
  7. `WAVE2-MIGRATION-PLAN.md` — Đặc tả DDL & Rollback an toàn cho 3 migration thủ công (`002`, `003`, `004`) chỉ chạy trên `adaptive_dashboard_test_isolated`.
  8. `WAVE2-TEST-PLAN.md` — Ma trận kiểm thử tự động (~18 test mới + 79 regression tests cũ) và E2E Batch G.
  9. `WAVE2-READINESS-REPORT.md` — Báo cáo tổng hợp & danh sách quyết định chờ phê duyệt.

---

## 2. THỨ TỰ TRIỂN KHAI KHUYẾN NGHỊ CHO ĐỢT 2 (TUẦN TỰ, KHÔNG CHỒNG LẤN)

```text
[Phê duyệt của Người dùng trên 4 điểm chốt bên dưới]
        ↓
  1. BATCH C + Migration 002 (trên isolated test DB)
     → Backend build + Frontend build + Regression Suite (~85 tests PASS)
        ↓
  2. BATCH D + Migration 003 + W08/4-4-4 Seeder (trên isolated test DB)
     → Backend build + Frontend build + Regression Suite (~92 tests PASS)
        ↓
  3. BATCH E + Migration 004 (trên isolated test DB)
     → Backend build + Frontend build + Regression Suite (~97 tests PASS)
        ↓
  4. Báo cáo nghiệm thu Wave 2 → DỪNG chờ duyệt chạy BATCH G (Browser E2E + Excel CSV)
```

---

## 3. BỐN QUYẾT ĐỊNH CẦN NGƯỜI DÙNG PHÊ DUYỆT TRƯỚC KHI CHẠY BATCH C/D/E

Mặc dù **DEC-01 → DEC-06** đã chốt định hướng tổng thể, quá trình kiểm toán sâu mã nguồn thực tế phát hiện **4 điểm chi tiết kỹ thuật–thực nghiệm** cần bạn xác nhận rõ để triển khai chính xác 100% ngay từ lần đầu:

### Điểm chốt W2-Q1 — Cơ chế chống ghi nhớ giữa các condition (`D0`, `D1`, `D2_OFF`, `D2_ON`) (liên quan DEC-03 & DEC-05)
- **Vấn đề:** Nếu 1 thí sinh trả lời đúng 1 câu hỏi giống hệt nhau trên cả 4 condition (`D0`, `D1`, `D2_OFF`, `D2_ON`), họ sẽ thuộc đáp án ngay sau condition đầu tiên (đặc biệt giữa `D2_OFF` và `D2_ON` chạy kế tiếp nhau).
- **2 phương án:**
  - **Phương án M1 (Khuyến nghị):** Giữ đúng 12 tác vụ (4/4/4 trên 4 widget của mỗi vai trò), bổ sung **biến thể tham số tương đương theo từng condition** (`ConditionVariantsJson` — cùng widget, cùng thao tác, cùng độ khó, chỉ khác đối tượng hỏi như phòng `IT004`/`IT003`/`IT002`/`IT001` hoặc môn cao nhất/thấp nhất).
  - **Phương án M2:** Giữ nguyên 4 câu hỏi ở `D0` và `D1`; riêng `D2_OFF` và `D2_ON` chia đôi đối xứng `2 + 2` task tương đương để không lặp câu hỏi giữa `D2_OFF` và `D2_ON`.

### Điểm chốt W2-Q2 — Phản hồi đúng/sai ngay sau khi nộp task (`IsSuccessful` visibility)
- **Vấn đề:** Khi thí sinh nộp `submittedAnswer` ở `POST /api/experiments/results`, Backend luôn chấm và lưu `IsSuccessful` thật trong DB. Tuy nhiên có nên hiển thị ngay `"Đúng / Sai"` trên `ExperimentModal` trong lúc đang thi không?
- **2 phương án:**
  - **Phương án V1 (Khuyến nghị cho nghiên cứu):** Khi nộp xong chỉ hiển thị *"Đã ghi nhận kết quả & khóa tác vụ"* (ẩn đúng/sai chi tiết để tránh gây hiệu ứng tâm lý hoặc dò đáp án cho condition sau); giảng viên/nhà nghiên cứu xem đầy đủ `IsSuccessful` trên M10 & CSV.
  - **Phương án V2:** Hiển thị trực tiếp `"Đúng / Chưa chính xác"` (nhưng tuyệt đối không hiển thị `CorrectAnswer`).

### Điểm chốt W2-Q3 — Cấp phát dữ liệu học vụ cho tài khoản thí sinh thật (`LECTURER` & `STUDENT`)
- **Vấn đề thực tế từ source code:** Tài khoản demo (`lecturer1.demo`, `DTC245200*`) đã bị vô hiệu hóa (`DEMO_DISABLED`). Khi tạo tài khoản thí sinh mới qua Admin:
  - `LECTURER` mới bị **`403 Forbidden`** (do `LecturerDashboard.tsx:18` hardcode `classCode=CNTTK23M` và chưa có lớp/học phần gán cho `LecturerUserId`).
  - `STUDENT` mới có `0` học phần và `0` điểm (W10, W11, W12 trống).
- **Đề xuất (Khuyến nghị):**
  1. Sửa `LecturerDashboard.tsx:18` bỏ hardcode `'CNTTK23M'` (tự chọn lớp đầu tiên thuộc phạm vi giảng viên).
  2. Bổ sung 1 cơ chế quản trị thử nghiệm (helper/endpoint chỉ dành cho `ADMIN`, dùng trên môi trường test/Pilot) để cấp phát **bộ dữ liệu học vụ synthetic chuẩn** cho từng tài khoản thí sinh `LECTURER` (lớp benchmark riêng mang cùng cấu trúc 5 môn + 3 SV nguy cơ, bảo toàn 100% RBAC cô lập giữa các giảng viên) và từng tài khoản thí sinh `STUDENT` (gắn lớp `CNTTK23M`, 5 môn có điểm phân biệt không đồng hạng, 2 bài tập `PENDING`).

### Điểm chốt W2-Q4 — Quy ước mã TaskCode cho `LEADERSHIP` & `STUDENT`
- **Hiện trạng DB:** Đang có `LEAD_T1`, `LEAD_T2`, `STU_T1`, `STU_T2` (dấu `_`) và `T1..T4` cho `LECTURER`.
- **2 phương án:**
  - **Phương án C1 (Khuyến nghị – giữ tương thích ngược cao nhất cho test & dữ liệu cũ):** Chuẩn hóa sang mã mới `LEA-T1..LEA-T4` và `STU-T1..STU-T4` nhưng giữ nguyên UUID gốc cho 4 bản ghi cũ (và cho phép `SubmitResult` tìm theo cả mã mới lẫn alias cũ trong giai đoạn chuyển tiếp).
  - **Phương án C2:** Giữ nguyên tiền tố gạch dưới `LEAD_T1..LEAD_T4` và `STU_T1..STU_T4` (chỉ thêm `LEAD_T3`, `LEAD_T4`, `STU_T3`, `STU_T4`, không đổi tên bản ghi cũ).

---

## 4. KẾT LUẬN

Toàn bộ cơ sở kỹ thuật, dữ liệu tổng hợp `W08`, thiết kế xác thực `CorrectAnswer`, lược đồ 3 migration additive (`002`, `003`, `004`) và kế hoạch kiểm thử cho **Đợt 2 (Batch C → Batch D → Batch E)** đã sẵn sàng.

**Đề nghị dừng tại đây và chờ bạn phê duyệt 4 điểm chốt (`W2-Q1` → `W2-Q4`) cùng lệnh triển khai Đợt 2.**
