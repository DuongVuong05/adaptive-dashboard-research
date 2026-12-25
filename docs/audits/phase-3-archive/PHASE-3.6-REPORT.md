# PHASE 3.6 – BÁO CÁO TỔNG KẾT (GVHD DECISION TRACKING & PILOT PREPARATION)

**Dự án:** AdaptiveDashboardResearch (`DuongVuong05/adaptive-dashboard-research`)  
**Thời điểm cập nhật:** 2026-12-08 (UTC+7)  
**Chế độ thực hiện:** **READ-ONLY** đối với toàn bộ source code, SQL migration, live database, `.env` và Git. Chỉ tạo mới 3 file tài liệu Phase 3.6 và giữ nguyên toàn bộ tài liệu lịch sử Phase 3.1–3.5.

---

## 1. TÀI LIỆU ĐÃ TẠO TRONG PHASE 3.6

1. `docs/PHASE-3.6-GVHD-DECISION-LOG.md` — Nhật ký theo dõi 6 nhóm quyết định học thuật (`DEC-01` → `DEC-06`), mặc định `PENDING`, không tự đánh dấu `APPROVED`.
2. `docs/PHASE-3.6-PILOT-PREPARATION-CHECKLIST.md` — Checklist chuẩn bị Pilot gồm 7 nhóm (19 hạng mục chi tiết), phân định rõ trạng thái `PASS` / `PARTIAL` / `PENDING` / `NOT VERIFIED`, bằng chứng, điều kiện hoàn thành và người chịu trách nhiệm.
3. `docs/PHASE-3.6-REPORT.md` — Báo cáo tổng kết Phase 3.6 (tài liệu này).

---

## 2. THỐNG KÊ TRẠNG THÁI QUYẾT ĐỊNH CỦA GVHD

- **Số quyết định `PENDING`:** **6 / 6** (`DEC-01`, `DEC-02`, `DEC-03`, `DEC-04`, `DEC-05`, `DEC-06`).
- **Số quyết định `APPROVED`:** **0 / 6**.
- **Số quyết định `REJECTED`:** **0 / 6**.

---

## 3. PHÂN TÁCH CÔNG VIỆC ĐỘC LẬP VS BỊ CHẶN BỞI QUYẾT ĐỊNH HỌC THUẬT

### A. Công việc có thể chuẩn bị độc lập với GVHD *(trên môi trường test cô lập hoặc tài liệu nháp — không đụng live DB)*
1. **Kiểm thử Pointer Drag thực tế trên `D2` (`BS-02`)** trên môi trường test cô lập (`adaptive_dashboard_test_isolated`, `127.0.0.1:5443`) để đóng ghi chú còn thiếu từ Phase 3.3A (kéo-thả widget bằng chuột → `Save` → reload → `Undo`, và kiểm tra khóa kéo-thả ở `D0`).
2. **Soạn thảo bản nháp tài liệu hướng dẫn người tham gia & phiếu Informed Consent** (nội dung trung lập, sẵn sàng chốt con số cỡ mẫu và đề bài ngay khi GVHD ký).
3. **Chuẩn bị sẵn kịch bản kiểm tra backup/restore `pg_dump`** trên môi trường test (không chạm live DB `adaptive_dashboard_db`).
4. **Thiết kế khung script Python đánh giá offline** (`NDCG@K`, `Precision@K`, `MRR@K`) ở mức bản nháp cấu trúc chờ GVHD xác nhận phương pháp gán nhãn relevance độc lập ở `DEC-05`.

### B. Công việc bị chặn bởi quyết định học thuật của GVHD
1. **Chỉnh sửa hoặc bỏ gán trùng `SatisfactionScore = TrustScore`** (`DEC-01`).
2. **Giữ nguyên `4/2/2` hay biên soạn thêm 4 tác vụ thành `4/4/4`** (`DEC-02`).
3. **Cài đặt tự động hóa Latin Square ở Backend trước Pilot hay trước Main Study** (`DEC-03`).
4. **Chốt số lượng tài khoản nghiên cứu thật `PILOT_*` cần tạo & phân bổ `ShowExplanations ON/OFF`** (`DEC-04`).
5. **Chốt Exit Criteria, cột CSV `ConditionSequenceIndex` & quy trình nhãn relevance độc lập cho `A0–A3`** (`DEC-05`).
6. **Gỡ nhãn `PROPOSED` cho `RQ1–RQ4 / H1–H4` và dọn tham chiếu `SASRec` ở 2 tài liệu kiến trúc phụ** (`DEC-06`).
7. **Backup + Migration Live DB `adaptive_dashboard_db` và cấp phép chạy Pilot thật (`PA-01`)** (chỉ thực hiện sau khi GVHD duyệt).

---

## 4. ĐIỀU KIỆN TỐI THIỂU TRƯỚC PILOT VÀ TRƯỚC MAIN STUDY

### A. Điều kiện tối thiểu bắt buộc trước Pilot
1. **GVHD phê duyệt 6 quyết định học thuật** (`DEC-01` → `DEC-06`) và thực thi các điều chỉnh code (nếu có) kèm chạy lại `63/63` automated tests PASS.
2. **Backup `pg_dump` + kiểm tra restore + chạy 2 migration UP thủ công** (`000_Phase1_Phase2_PrerequisiteSchema_Up.sql` → `001_GroupA_MultiConditionSurveys_Up.sql`) và xác minh schema trên live DB `adaptive_dashboard_db`.
3. **Tạo tài khoản nghiên cứu thật độc lập** (không dùng demo accounts), lập bảng ánh xạ `ParticipantCode` (`PILOT_*`) ngoại tuyến và chuẩn bị Informed Consent.
4. **Hoàn tất Pre-Pilot Smoke Test (`PT-01` → `PT-09`)** trên môi trường triển khai, bao gồm **kiểm thử Pointer Drag thực tế trên `D2` (`BS-02`)** và mở kiểm tra M10 CSV trên Excel.

### B. Điều kiện tối thiểu bắt buộc trước Main Study
1. **Đạt đầy đủ Exit Criteria sau Pilot (`DEC-05`)** và thực hiện **code freeze** (khóa phiên bản phần mềm & cấu hình thuật toán).
2. **Hoàn thiện các nâng cấp phân tích & phân bổ:** bổ sung cột `ConditionSequenceIndex` vào CSV `dataset=results`, tự động hóa Latin Square ở Backend theo `RoleId` (theo `DEC-03`), xây dựng script Python tính offline `NDCG@K` / `Precision@K` / `MRR@K` với nhãn relevance độc lập (tách sạch `LIKE`/`DISLIKE` khỏi `ImplicitScore`), và hoàn thiện script kiểm định thống kê.
3. **Đồng bộ sạch toàn bộ tài liệu** (gỡ nhãn `PROPOSED` sau `DEC-06`, dọn tham chiếu `SASRec` ở `database-schema.md:101` và `frontend-design.md:10,52`).
4. **Tính *power analysis* từ dữ liệu Pilot** để chốt cỡ mẫu Main Study chính thức với GVHD.

---

## 5. XÁC NHẬN TUÂN THỦ QUY TẮC AN TOÀN

- **0 file source code bị sửa**, **0 file SQL migration bị sửa hoặc thực thi**, **0 kết nối/ghi live DB**, **0 thay đổi `.env`**, **0 tạo tài khoản**, **0 triển khai Pilot**, **0 lệnh Git commit/push/reset/checkout/clean**, **0 file Phase 3.1–3.5 bị xóa**.

---

## 6. KẾT LUẬN TRẠNG THÁI

### **`WAITING FOR GVHD`**

*(Chưa có quyết định phê duyệt chính thức từ GVHD cho 6 nhóm quyết định `DEC-01` → `DEC-06`; tuyệt đối chưa được phép triển khai Pilot Study.)*
