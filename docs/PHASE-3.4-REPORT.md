# PHASE 3.4 – BÁO CÁO TỔNG KẾT (ACADEMIC PROTOCOL & PILOT AUTHORIZATION)

**Dự án:** AdaptiveDashboardResearch  
**Thời điểm hoàn tất:** 2026-12-08 (UTC+7)  
**Chế độ thực hiện:** **READ-ONLY đối với source code và database** — Chỉ đọc mã nguồn, báo cáo, tài liệu nghiên cứu và tạo mới 4 file tài liệu Markdown đầu ra.

---

## 1. TỔNG KẾT CÔNG VIỆC ĐÃ THỰC HIỆN

Trong Phase 3.4, nhóm đã rà soát chéo toàn bộ hệ thống tài liệu hiện có (`PHASE-3.1-IMPLEMENTATION-REPORT.md`, `PHASE-3.2-PILOT-READINESS-REPORT.md`, `PHASE-3.3A-BROWSER-CSV-VERIFICATION-REPORT.md`, `research-questions.md`, `experiment-plan.md`, `system-architecture.md`, `database-schema.md`), các file SQL migration (`backend/AdaptiveDashboard.Backend/Data/SqlMigrations/`) và thư mục `scripts/` để xây dựng trọn bộ **4 tài liệu chuẩn hóa trình Giảng viên hướng dẫn (GVHD)** trước khi triển khai Pilot:

1. `docs/PHASE-3.4-GVHD-DECISION-REQUEST.md`: Hồ sơ trình GVHD tổng hợp chính xác **6 quyết định học thuật** từ Phase 3.2 (mỗi quyết định đủ 8 tiểu mục phân tích), bảng đánh giá thiết kế thực nghiệm (phân biệt rõ đã triển khai / mới có trong tài liệu / chưa triển khai / chờ GVHD) và biểu mẫu ký phê duyệt của GVHD.
2. `docs/PHASE-3.4-PILOT-EXECUTION-PLAN.md`: Kế hoạch triển khai Pilot đầy đủ 4 nhóm (`C1` Database backup/migration/verify/rollback, `C2` Tài khoản nghiên cứu & mã ẩn danh `ParticipantCode`, `C3` Pre-Pilot Smoke Test 9 hạng mục gồm kiểm thử Pointer Drag thực tế, `C4` Quy trình vận hành nghiên cứu Trước – Trong – Sau Pilot).
3. `docs/PHASE-3.4-READINESS-MATRIX.md`: Ma trận sẵn sàng 22 hạng mục phân loại minh bạch `PASS` (10) / `PARTIAL` (2) / `PENDING` (7) / `NOT VERIFIED` (3), gắn đầy đủ bằng chứng (Evidence) và bên chịu trách nhiệm.
4. `docs/PHASE-3.4-REPORT.md`: Báo cáo tổng kết Phase 3.4 (tài liệu này).

---

## 2. NHỮNG GÌ ĐÃ XÁC MINH (CÓ BẰNG CHỨNG)

- **Kỹ thuật Backend/API/RBAC trên Test DB cô lập (`adaptive_dashboard_test_isolated`):** **63/63 tests PASS, 0 FAIL, 0 SKIPPED**; Backend & Frontend build **PASS (0 Error(s))**.
- **Browser Technical Dry-Run (`BR-01` → `BR-05`) trên Chrome 158 thật (profile cô lập):** **5/5 PASS**, 0 lỗi JS console, 8 ảnh bằng chứng tại `docs/evidence/phase-3.3a/`.
- **M10 CSV Verification trên Microsoft Excel 16.0 thật:** **PASS** cho cả `dataset=results` (18 cột, 109/109 dòng) và `dataset=surveys` (34 cột, 58/58 dòng), UTF-8 BOM, tiếng Việt chuẩn.
- **Chuỗi Migration SQL thủ công & cơ chế tự vệ Rollback:** Đã đối chiếu trực tiếp 5 script trong `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/` (`000_Preflight`, `000_Prerequisite_Up/Down`, `001_GroupA_Up/Down`), xác nhận đầy đủ precondition guards và `RAISE EXCEPTION` chống mất dữ liệu khi rollback.
- **Minh bạch thuật toán thực tế:** Xác nhận mã nguồn hiện tại triển khai **Role-aware Hybrid Weighted Ranking `A0–A3` (`A3 = 0.4R + 0.4I + 0.2E`)** + **Recency-aware Decay (half-life 7 ngày)**; **chưa triển khai** `SASRec`, `Transformer`, hay `Deep Learning`.
- **Phát hiện độ vênh tài liệu (trình GVHD, không tự sửa):**
  - `docs/research/research-questions.md` (`H1–H3`, RQ2/H2 nhắc `Role-aware SASRec`) và `docs/experiments/experiment-plan.md` (`H1–H4`, có thêm `H4` về Explanation) đang lệch cách đánh số và nội dung giả thuyết.
  - `docs/architecture/database-schema.md:101` và `docs/architecture/frontend-design.md:10,52` còn tham chiếu `RoleAwareSASRec`/`SASRec`.

---

## 3. NHỮNG GÌ CHƯA THỂ XÁC MINH (`NOT VERIFIED`)

1. **Migration UP & kiểm tra schema trên Live DB (`adaptive_dashboard_db`):** `NOT VERIFIED` (chưa chạy theo quy tắc an toàn; chỉ chạy sau khi GVHD phê duyệt và có bản backup `pg_dump` đã xác minh restore).
2. **Thao tác kéo-thả chuột (Pointer Drag) thực tế trên lưới `D2`:** `NOT VERIFIED` (đã đưa vào hạng mục bắt buộc `PT-05` trong Pre-Pilot Smoke Test).
3. **Tính toán chỉ số xếp hạng offline (`MRR`, `NDCG@K`, `Precision@K`, `Recall@K`, `HR@K`):** `NOT VERIFIED` (thư mục `scripts/` chưa có script Python tính các chỉ số này).

---

## 4. 6 QUYẾT ĐỊNH CÒN CHỜ GVHD PHÊ DUYỆT

1. **Quyết định 1:** Tách/bỏ gán trùng `TrustScore` vs `SatisfactionScore` (`ExperimentsController.cs:908`).
2. **Quyết định 2:** Cơ cấu số lượng tác vụ theo vai trò (`4 / 2 / 2` cho Pilot hay cân bằng `4 / 4 / 4`).
3. **Quyết định 3:** Cơ chế phân bổ thứ tự điều kiện `ConditionOrder` (Latin Square thủ công có giám sát vs tự động ở Backend; 3 thứ tự vs 6 hoán vị).
4. **Quyết định 4:** Quy mô mẫu chính thức cho Pilot (và định hướng cỡ mẫu Main Study).
5. **Quyết định 5:** Tiêu chí chuyển giai đoạn từ Pilot sang Main Study (Exit Criteria & code freeze).
6. **Quyết định 6:** Phê duyệt chỉnh sửa nguyên văn `RQ2/H2` sang thuật toán thực tế (`HybridWeightedRanking A3` + `RecencyAwareRanking`), chính thức hóa `RQ4/H4` về Explainability và đồng bộ đánh số giữa `research-questions.md` và `experiment-plan.md`.

---

## 5. XÁC NHẬN TUÂN THỦ QUY TẮC AN TOÀN READ-ONLY

- **Sửa source code Backend/Frontend:** **0 file** (không thay đổi).
- **Sửa migration SQL / chạy migration UP hoặc DOWN:** **0 thao tác**.
- **Kết nối hoặc ghi dữ liệu vào live DB `adaptive_dashboard_db`:** **0 kết nối, 0 thao tác**.
- **Sửa `.env` / cấu hình môi trường / tạo tài khoản thật:** **0 thao tác**.
- **Sửa nguyên văn RQ/Hypothesis hoặc tự quyết định thay GVHD:** **0 thao tác**.
- **Git commit / push / checkout / reset / clean / xóa file cũ:** **0 thao tác**.

---

## 6. KẾT LUẬN GO / CONDITIONAL GO / NO-GO

### Kết luận: **`CONDITIONAL GO`**

- Hệ thống **đạt mức sẵn sàng kỹ thuật trên môi trường kiểm thử cô lập**, nhưng **CHƯA được phép triển khai Pilot thật** cho đến khi hoàn tất đầy đủ **4 điều kiện bắt buộc**:
  1. **GVHD ký phê duyệt 6 quyết định học thuật** trong `docs/PHASE-3.4-GVHD-DECISION-REQUEST.md` (và thực thi điều chỉnh kỹ thuật nếu GVHD chọn phương án yêu cầu sửa code như `1B`, `2B`, `3B`).
  2. **Backup `pg_dump` + kiểm tra restore + chạy 2 migration UP thủ công** (`000_Phase1_Phase2_PrerequisiteSchema_Up.sql` → `001_GroupA_MultiConditionSurveys_Up.sql`) và kiểm tra schema trên live DB `adaptive_dashboard_db`.
  3. **Tạo tài khoản nghiên cứu độc lập** theo cỡ mẫu GVHD duyệt (không dùng tài khoản demo) và thiết lập bảng mã ẩn danh `ParticipantCode`.
  4. **Hoàn tất 1 lượt Pre-Pilot Smoke Test (`PT-01` → `PT-09`)** trên môi trường triển khai, bao gồm **kiểm thử thao tác Pointer Drag thực tế trên `D2` (`PT-05`)**.
