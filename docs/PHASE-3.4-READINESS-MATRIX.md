# PHASE 3.4 – MA TRẬN SẴN SÀNG TRIỂN KHAI PILOT (READINESS MATRIX)

**Dự án:** AdaptiveDashboardResearch  
**Cập nhật sau:** Phase 3.1, Phase 3.2, Phase 3.3A (Retry Browser + Excel CSV) và Phase 3.4 (Academic Protocol)  
**Quy ước trạng thái:**
- **PASS:** Đã xác minh đầy đủ bằng bằng chứng thực tế.
- **PARTIAL:** Đã triển khai/xác minh một phần, còn điểm cần hoàn thiện hoặc ghi chú.
- **PENDING:** Đang chờ phê duyệt học thuật (GVHD) hoặc chờ đến bước triển khai được cấp phép.
- **NOT VERIFIED:** Chưa được kiểm thử thực tế (tuyệt đối không suy luận thành PASS).

---

## 1. TỔNG HỢP THEO NHÓM HẠNG MỤC

| Mã | Nhóm | Hạng mục kiểm tra | Trạng thái | Bằng chứng (Evidence) | Bên chịu trách nhiệm xử lý |
|---|---|---|---|---|---|
| **RM-01** | Backend & API | Build giải pháp Backend & Frontend | **PASS** | `dotnet build` (0 Error(s)); `tsc -b && vite build` (0 Error(s)) — `PHASE-3.1-IMPLEMENTATION-REPORT.md`, `PHASE-3.2-PILOT-READINESS-REPORT.md`. | Đã hoàn tất (Nhóm NC). |
| **RM-02** | Backend & API | Bộ kiểm thử tự động (Unit + Integration + RBAC + P7) | **PASS** | **63/63 PASS, 0 FAIL, 0 SKIPPED** trên PostgreSQL test cô lập `adaptive_dashboard_test_isolated` (`127.0.0.1:5443`) — `PHASE-3.2-PILOT-READINESS-REPORT.md`. | Đã hoàn tất (Nhóm NC). |
| **RM-03** | Experiment Core | Within-subject `D0/D1/D2`, 1–N survey, Mức A completion, `409`, `ABORTED`, `FOR UPDATE` | **PASS** | `Phase2GroupATests` (`Unit01–10`, `Integration01–06`) PASS + Browser `BR-05` PASS (`br05_409_missing_items.png`, `br05_completed_session.png`). | Đã hoàn tất (Nhóm NC). |
| **RM-04** | Experiment Core | `ShowExplanations` ON/OFF từ DB → API → `RecommendationCard` | **PASS** | `Integration05–06` PASS + Browser `BR-02` PASS (`br02_show_explanations_off_d2.png`, `br02_show_explanations_on_d2.png`; `D0` ẩn card; OFF giữ card & nút thao tác). | Đã hoàn tất (Nhóm NC). |
| **RM-05** | Experiment Core | `ConditionOrder` & `ConditionSequenceIndex` (tính động 1-based, từ chối lỗi `400`) | **PASS** | `Unit10`, `Integration06` PASS + Browser `BR-01` & `BR-04` PASS (`br01_session_init_off.png`, `br04_after_reload.png`). | Đã hoàn tất (Nhóm NC). |
| **RM-06** | Security & RBAC | Phân quyền 4 vai trò (`ADMIN`, `LEADERSHIP`, `LECTURER`, `STUDENT`), 403 ownership & ẩn danh `ParticipantCode` | **PASS** | `Phase1RbacDataScopeTests` (8/8 PASS), `RealAccountAndSecurityUnitTests` (13/13 PASS), `Integration02`/`Test05` PASS. | Đã hoàn tất (Nhóm NC). |
| **RM-07** | Browser E2E | Browser Dry-Run (`BR-01`→`BR-05`: Login, `D0/D1/D2`, Reload, Logout/Login, `409`, `COMPLETED`, M10) | **PASS** | Chrome 158 thật (profile cô lập `C:\Temp\ChromePilotTest`), 0 lỗi JS console, 8 ảnh chụp tại `docs/evidence/phase-3.3a/` — `PHASE-3.3A-BROWSER-CSV-VERIFICATION-REPORT.md`. | Đã hoàn tất (Nhóm NC). |
| **RM-08** | Browser E2E | Thao tác kéo-thả chuột (Pointer Drag) thực tế trên `D2` + Save + Undo | **NOT VERIFIED** | Ở `BR-03` (`PHASE-3.3A`), `Like`/`Preview` đã bấm trực tiếp và `Pin`/`Hide`/`Save` xác minh khả dụng, nhưng **pointer drag thực tế chưa được mô phỏng**. | **Nhóm NC** (kiểm tra ở bước `PT-05` trong Pre-Pilot Smoke Test). |
| **RM-09** | Data Export | M10 CSV (`dataset=results` & `dataset=surveys`) trên Microsoft Excel 16.0 thật | **PASS** | Mở bằng `EXCEL.EXE` v16.0: UTF-8 BOM `True`, 18 cột (`results`, 109/109 dòng khớp DB), 34 cột (`surveys`, 58/58 dòng khớp DB), tiếng Việt chuẩn, có `RoleCode` & `ConditionOrder` — `PHASE-3.3A`. | Đã hoàn tất (Nhóm NC). |
| **RM-10** | Data Export | Cột `ConditionSequenceIndex` trong header CSV `dataset=results` | **PARTIAL** | Đã lưu đúng trong DB và trả về trong JSON `rawResults`, nhưng **chưa xuất thành cột riêng trong header 18 cột CSV `results`** (vẫn suy ra được từ `ConditionOrder` + `Condition`). | **Nhóm NC** (bổ sung theo chỉ đạo GVHD ở Quyết định 5 trước Main Study). |
| **RM-11** | Database (Test) | Migration SQL (`000_Prerequisite_Up` & `001_GroupA_Up`) trên Test DB cô lập | **PASS** | Đã chạy thành công trên `adaptive_dashboard_test_isolated` (`COMMIT`, 0 lỗi), 0 startup DDL (`Unit01/06/07` PASS). | Đã hoàn tất (Nhóm NC). |
| **RM-12** | Database (Live) | Backup `pg_dump`, kiểm tra restore & Migration UP trên Live DB (`adaptive_dashboard_db`) | **NOT VERIFIED** | Bị cấm thực thi trong Phase 3.2, 3.3A và 3.4; đã lập quy trình đầy đủ tại `PHASE-3.4-PILOT-EXECUTION-PLAN.md` (Mục C1). | **Quản trị hệ thống / Nhóm NC** (chỉ chạy sau khi GVHD phê duyệt). |
| **RM-13** | Tài khoản Pilot | Tạo tài khoản nghiên cứu thật độc lập (không dùng demo accounts) & bảng mã `ParticipantCode` | **PENDING** | Chưa tạo tài khoản trên hệ thống thật theo quy tắc READ-ONLY; phụ thuộc cỡ mẫu Pilot do GVHD chốt. | **Nhóm NC** (sau khi GVHD chốt Quyết định 4). |
| **RM-14** | Tài liệu nghiên cứu | Đồng bộ thuật toán thực tế (`A3 = 0.4R+0.4I+0.2E` + Recency 7 ngày, không SASRec) trong `research-questions.md` & `system-architecture.md` | **PASS** | Đã bổ sung Mục 4 trong `docs/research/research-questions.md` và cập nhật Mục 2.4 trong `docs/architecture/system-architecture.md` (Phase 3.1B). | Đã hoàn tất (Nhóm NC). |
| **RM-15** | Tài liệu kiến trúc phụ | Gỡ tham chiếu `SASRec`/`RoleAwareSASRec` còn sót trong `database-schema.md` & `frontend-design.md` | **PARTIAL** | Còn sót tại `docs/architecture/database-schema.md:101` và `docs/architecture/frontend-design.md:10,52` (ghi nhận tại `VAL-16`, Phase 3.2). | **Nhóm NC** (cập nhật sau Quyết định 6 của GVHD). |
| **RM-16** | Offline Analysis | Script Python tính chỉ số xếp hạng offline (`MRR`, `NDCG@K`, `Precision@K`, `Recall@K`, `HR@K`) | **NOT VERIFIED** | Thư mục `scripts/` hiện chỉ có 3 script tiền xử lý/kiểm tra (`extract_experiment_data.py`, `prepare_experiment_dataset.py`, `validate_experiment_data.py`), chưa có script tính offline ranking metrics. | **Nhóm NC** (xây dựng trước Main Study / giai đoạn Analysis). |
| **RM-17** | Học thuật (GVHD) | Quyết định 1: `TrustScore` vs `SatisfactionScore` (`ExperimentsController.cs:908` đang gán trùng) | **PENDING** | Đã trình 3 phương án và đề xuất `1A` tại `PHASE-3.4-GVHD-DECISION-REQUEST.md`. | **GVHD phê duyệt** → Nhóm NC thực thi nếu cần sửa code. |
| **RM-18** | Học thuật (GVHD) | Quyết định 2: Số lượng tác vụ theo vai trò (`4 / 2 / 2` vs `4 / 4 / 4`) | **PENDING** | Đã trình phương án `2A`/`2B` tại `PHASE-3.4-GVHD-DECISION-REQUEST.md`. | **GVHD phê duyệt**. |
| **RM-19** | Học thuật (GVHD) | Quyết định 3: Phân bổ `ConditionOrder` (Latin Square thủ công vs tự động Backend) | **PENDING** | Đã trình phương án `3A`/`3B`/`3C` tại `PHASE-3.4-GVHD-DECISION-REQUEST.md`. | **GVHD phê duyệt**. |
| **RM-20** | Học thuật (GVHD) | Quyết định 4: Quy mô mẫu Pilot (& định hướng Main Study) | **PENDING** | Đã trình phương án tham khảo `4A`/`4B`/`4C` (không tự ấn định cứng) tại `PHASE-3.4-GVHD-DECISION-REQUEST.md`. | **GVHD phê duyệt**. |
| **RM-21** | Học thuật (GVHD) | Quyết định 5: Tiêu chí chuyển từ Pilot sang Main Study (Exit Criteria) | **PENDING** | Đã trình phương án `5A`/`5B` tại `PHASE-3.4-GVHD-DECISION-REQUEST.md`. | **GVHD phê duyệt**. |
| **RM-22** | Học thuật (GVHD) | Quyết định 6: Câu chữ `RQ2/H2` (`SASRec` vs thuật toán thực tế) & đồng bộ `H1–H4` | **PENDING** | Đã trình phương án `6A`/`6B`/`6C` (không tự sửa RQ/H) tại `PHASE-3.4-GVHD-DECISION-REQUEST.md`. | **GVHD phê duyệt**. |

---

## 2. THỐNG KÊ NHANH MA TRẬN SẴN SÀNG

| Trạng thái | Số lượng hạng mục | Ý nghĩa |
|---|---:|---|
| **PASS** | **10** | Toàn bộ năng lực kỹ thuật cốt lõi trên môi trường test cô lập (Backend, RBAC, Within-Subject, `ShowExplanations`, Chrome E2E, Excel CSV) đã được xác minh. |
| **PARTIAL** | **2** | Cột `ConditionSequenceIndex` trong CSV `results` (`RM-10`) và 2 tài liệu kiến trúc phụ còn nhắc `SASRec` (`RM-15`). |
| **PENDING** | **7** | 6 quyết định học thuật chờ GVHD (`RM-17`→`RM-22`) và tạo tài khoản Pilot sau khi chốt cỡ mẫu (`RM-13`). |
| **NOT VERIFIED** | **3** | Migration Live DB (`RM-12`), Pointer Drag thực tế trên `D2` (`RM-08`), Script Python offline metrics (`RM-16`). |
| **Tổng cộng** | **22** | **Kết luận hiện tại: `CONDITIONAL GO`** (chưa được chạy Pilot thật cho đến khi hoàn tất các hạng mục `PENDING` bắt buộc và `RM-12`, `RM-08`). |
