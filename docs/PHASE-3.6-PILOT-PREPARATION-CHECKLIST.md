# PHASE 3.6 – CHECKLIST CHUẨN BỊ TRIỂN KHAI PILOT (PILOT PREPARATION CHECKLIST)

**Dự án:** AdaptiveDashboardResearch  
**Mục đích:** Theo dõi chi tiết 7 nhóm hạng mục chuẩn bị trước khi triển khai Pilot thật.  
**Quy tắc bắt buộc:** Tuyệt đối **không đánh dấu `PASS`** khi chưa có bằng chứng thực tế. Không thực thi migration, không tạo tài khoản thật và không chạy Pilot khi chưa có phê duyệt chính thức của GVHD.

---

## 1. ACADEMIC APPROVAL (PHÊ DUYỆT HỌC THUẬT)

| Mã | Hạng mục | Trạng thái hiện tại | Bằng chứng | Điều kiện hoàn thành | Người chịu trách nhiệm |
|---|---|---|---|---|---|
| **AC-01** | Hoàn thiện hồ sơ 6 quyết định trình GVHD (kèm RQ3/H3) | **PASS** | `docs/PHASE-3.5-GVHD-FINAL-DECISION-REQUEST.md`, `docs/PHASE-3.6-GVHD-DECISION-LOG.md` | Đã hoàn tất tài liệu trình duyệt. | Nhóm nghiên cứu |
| **AC-02** | Phê duyệt chính thức 6 quyết định (`DEC-01` → `DEC-06`) | **PENDING** | Chưa có phản hồi ký duyệt từ GVHD (`0/6 APPROVED`). | GVHD xác nhận đủ 6 quyết định và cập nhật ngày xác nhận vào `PHASE-3.6-GVHD-DECISION-LOG.md`. | **GVHD** |
| **AC-03** | Đồng bộ tài liệu nghiên cứu & 2 file kiến trúc phụ sau duyệt | **PENDING** | `research-questions.md` còn nhãn `PROPOSED`; `database-schema.md:101` & `frontend-design.md:10,52` còn nhắc `SASRec`. | Gỡ nhãn `PROPOSED` và cập nhật theo đúng nội dung GVHD phê duyệt ở `DEC-06`. | Nhóm nghiên cứu |

---

## 2. BACKEND / FRONTEND READINESS (SẴN SÀNG MÃ NGUỒN)

| Mã | Hạng mục | Trạng thái hiện tại | Bằng chứng | Điều kiện hoàn thành | Người chịu trách nhiệm |
|---|---|---|---|---|---|
| **BF-01** | Build Backend & Frontend (`0 Error(s)`) | **PASS** | `dotnet build` (`0 Error(s)`); `tsc -b && vite build` (`0 Error(s)`) — `PHASE-3.1`, `PHASE-3.2`. | Đã đạt. | Nhóm nghiên cứu |
| **BF-02** | Automated Tests trên Isolated Test DB (`5443`) | **PASS** | **63/63 PASS, 0 FAIL, 0 SKIPPED** (`PHASE-3.2-PILOT-READINESS-REPORT.md`). | Đã đạt (phải chạy lại nếu có sửa code theo quyết định GVHD). | Nhóm nghiên cứu |
| **BF-03** | Điều chỉnh mã nguồn theo quyết định GVHD (nếu có) | **PENDING** | `ExperimentsController.cs:908` đang gán trùng `SatisfactionScore = computedTrust` (`DEC-01`); Latin Square chọn tay (`DEC-03`). | Thực thi đúng phạm vi GVHD phê duyệt và chạy lại `63/63` tests đạt 100% PASS. | Nhóm nghiên cứu |

---

## 3. DATABASE BACKUP AND MIGRATION (CSDL LIVE `adaptive_dashboard_db`)

| Mã | Hạng mục | Trạng thái hiện tại | Bằng chứng | Điều kiện hoàn thành | Người chịu trách nhiệm |
|---|---|---|---|---|---|
| **DB-01** | Xác minh 2 script Migration UP trên Test DB cô lập (`5443`) | **PASS** | `000_Phase1_Phase2_PrerequisiteSchema_Up.sql` & `001_GroupA_MultiConditionSurveys_Up.sql` chạy `COMMIT` (0 lỗi) trên `adaptive_dashboard_test_isolated`. | Đã đạt. | Nhóm nghiên cứu |
| **DB-02** | Backup Live DB bằng `pg_dump -F c` & kiểm tra `pg_restore --list` | **NOT VERIFIED** | Chưa thực thi theo quy tắc READ-ONLY (`PHASE-3.4-PILOT-EXECUTION-PLAN.md` Mục C1). | Có file `.dump` hợp lệ (> 0 bytes), kiểm tra `pg_restore --list` PASS, lưu bản sao thứ 2 kèm SHA-256. | Quản trị hệ thống / Nhóm NC |
| **DB-03** | Chạy Preflight read-only & 2 Migration UP trên Live DB (`5442`) | **NOT VERIFIED** | Chưa chạy theo quy tắc an toàn. | Preflight 0 lỗi/0 trùng → `000_Prerequisite_Up` → `001_GroupA_Up` bằng `psql -v ON_ERROR_STOP=1 -f` (UTF-8) → Post-check đủ cột, constraint và unique index. | Quản trị hệ thống / Nhóm NC |

---

## 4. RESEARCH ACCOUNTS AND PARTICIPANT ANONYMIZATION

| Mã | Hạng mục | Trạng thái hiện tại | Bằng chứng | Điều kiện hoàn thành | Người chịu trách nhiệm |
|---|---|---|---|---|---|
| **RA-01** | Cơ chế RBAC 4 vai trò & ẩn danh hóa `ParticipantCode` | **PASS** | `Phase1RbacDataScopeTests` (8/8 PASS), `RealAccountAndSecurityUnitTests` (13/13 PASS), `ExperimentSubjectMappings`. | Đã đạt ở tầng hệ thống. | Nhóm nghiên cứu |
| **RA-02** | Tạo tài khoản nghiên cứu thật độc lập (không dùng demo) | **PENDING** | Chưa tạo tài khoản trên hệ thống thật; bị chặn bởi cỡ mẫu Pilot (`DEC-04`). | Tạo đủ tài khoản active/verified theo cỡ mẫu GVHD chốt, cô lập/vô hiệu hóa demo accounts. | Quản trị hệ thống / Nhóm NC |
| **RA-03** | Bảng ánh xạ `ParticipantCode` (`PILOT_*`) & Informed Consent | **PENDING** | Quy ước đã mô tả trong `PHASE-3.4-PILOT-EXECUTION-PLAN.md` Mục C2 & C4; chưa phát hành danh sách thực tế. | Lập bảng ánh xạ ngoại tuyến có mật khẩu bảo vệ + chuẩn bị phiếu Informed Consent & hướng dẫn trung lập. | Nhóm nghiên cứu |

---

## 5. BROWSER SMOKE TESTS (KIỂM THỬ TRÌNH DUYỆT THẬT)

| Mã | Hạng mục | Trạng thái hiện tại | Bằng chứng | Điều kiện hoàn thành | Người chịu trách nhiệm |
|---|---|---|---|---|---|
| **BS-01** | Technical Dry-Run `BR-01` → `BR-05` trên Test DB cô lập | **PASS** | Chrome 158 thật (profile cô lập), 0 lỗi JS console, 8 ảnh bằng chứng tại `docs/evidence/phase-3.3a/` (`PHASE-3.3A`). | Đã đạt trên môi trường test cô lập. | Nhóm nghiên cứu |
| **BS-02** | Kiểm thử **Pointer Drag thực tế bằng chuột** trên `D2` (`Save` + `Undo`) | **NOT VERIFIED** | Đã ghi nhận thiếu ở `BR-03` (`PHASE-3.3A`). | Kéo-thả trực tiếp widget trên `D2`, lưu, reload xác nhận giữ vị trí, bấm `Undo` khôi phục đúng; xác nhận `D0` khóa kéo-thả. | Nhóm nghiên cứu |
| **BS-03** | Pre-Pilot Smoke Test (`PT-01` → `PT-09`) trên môi trường triển khai | **NOT VERIFIED** | Chưa chạy vì Live DB chưa migrate. | Chạy trọn 9 bước `PT-01`→`PT-09` bằng tài khoản smoke test riêng trên môi trường Pilot sau khi migrate Live DB. | Nhóm nghiên cứu |

---

## 6. DATA COLLECTION AND CSV VERIFICATION

| Mã | Hạng mục | Trạng thái hiện tại | Bằng chứng | Điều kiện hoàn thành | Người chịu trách nhiệm |
|---|---|---|---|---|---|
| **DC-01** | Xác minh M10 CSV (`results` & `surveys`) trên Microsoft Excel 16.0 | **PASS** | Mở bằng `EXCEL.EXE` v16.0: UTF-8 BOM `True`, 18 cột (`results`, 109/109 dòng), 34 cột (`surveys`, 58/58 dòng), tiếng Việt chuẩn (`PHASE-3.3A`). | Đã đạt trên Test DB cô lập; lặp lại bước kiểm tra `PT-09` sau khi migrate Live DB. | Nhóm nghiên cứu |
| **DC-02** | Bổ sung cột `ConditionSequenceIndex` vào header CSV `results` *(cho Main Study)* | **PARTIAL** | Đã có trong DB & JSON `rawResults`; chưa xuất thành cột riêng trong header 18 cột CSV `results`. | Bổ sung theo quyết định `DEC-05` của GVHD trước khi mở Main Study. | Nhóm nghiên cứu |
| **DC-03** | Script Python đánh giá Offline Ablation `A0–A3` (`NDCG@K`, `Precision@K`, `MRR@K`) | **NOT VERIFIED** | `scripts/` hiện chỉ có 3 script tiền xử lý/validate (`extract_*`, `prepare_*`, `validate_*`). | Hoàn thiện script Python + quy trình nhãn relevance độc lập + tách sạch `LIKE`/`DISLIKE` khỏi `ImplicitScore` trước Main Study (`DEC-05`). | Nhóm nghiên cứu |

---

## 7. PILOT EXECUTION AUTHORIZATION (CẤP PHÉP CHẠY PILOT)

| Mã | Hạng mục | Trạng thái hiện tại | Bằng chứng | Điều kiện hoàn thành | Người chịu trách nhiệm |
|---|---|---|---|---|---|
| **PA-01** | Cấp phép chính thức triển khai Pilot Study | **PENDING** | Chưa có chữ ký/xác nhận của GVHD (`0/6` quyết định được duyệt); `DB-02`, `DB-03`, `BS-02`, `BS-03` còn `NOT VERIFIED`. | Đạt đồng thời: `AC-02` = `APPROVED`, `DB-02`/`DB-03` = `PASS`, `RA-02`/`RA-03` = `PASS`, `BS-02`/`BS-03` = `PASS` và có lệnh cấp phép từ GVHD. | **GVHD** (phê duyệt) & Nhóm NC (triển khai) |
