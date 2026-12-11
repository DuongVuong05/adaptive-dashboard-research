# PHASE 3.7 – BÁO CÁO KHOẢNG TRỐNG TRIỂN KHAI (IMPLEMENTATION GAP REPORT)

**Dự án:** AdaptiveDashboardResearch  
**Mục đích:** Tổng hợp đầy đủ mọi khoảng trống (*GAP*) phát hiện khi đối chiếu kế hoạch nghiên cứu gốc (`Ke_hoach_NCKH_Adaptive_Dashboard.md`) với mã nguồn và dữ liệu thực tế hiện tại; phân loại rõ **Cần xử lý trước Pilot**, **Cần xử lý trước Main Study**, và **Cần GVHD phê duyệt**.  
**Chế độ:** **READ-ONLY** — chỉ báo cáo GAP, không sửa code hay DB.

---

## 1. BẢNG TỔNG HỢP TOÀN BỘ GAP PHÁT HIỆN

| Mã GAP | Phân loại | Mô tả GAP & Bằng chứng mã nguồn | Mức độ | Thời điểm bắt buộc xử lý |
|---|---|---|---|---|
| **GAP-01** | Database Live | 2 migration UP (`000_Phase1_Phase2_PrerequisiteSchema_Up.sql`, `001_GroupA_MultiConditionSurveys_Up.sql`) chưa áp dụng lên live DB `adaptive_dashboard_db` (chưa backup `pg_dump`). | **P0 – Critical** | **Trước Pilot** (sau khi GVHD phê duyệt) |
| **GAP-02** | Browser UX | Thao tác **Pointer Drag thực tế bằng chuột** trên `D2` (`Save` + reload + `Undo`) và xác nhận khóa kéo-thả ở `D0` chưa được kiểm thử thực tế (`NOT VERIFIED` từ Phase 3.3A). | **P0 – Critical** | **Trước Pilot** (Pre-Pilot Smoke Test `PT-05`) |
| **GAP-03** | Widget Metadata | `AcademicP2Seeder.cs:759-762` (`normalizeWidgetsSql`) ghi đè sai tên/mô tả DB cho `W12` (`Lịch học trong tuần`), `W13` (`Gợi ý học tập cá nhân hóa`), `W15` (`Hoạt động gần đây`) — lệch với kế hoạch gốc (`W12 = Tiến độ học tập cá nhân`, `W13 = Lịch học`, `W15 = Công việc ưu tiên`) và `DashboardController.cs:34-37`. | **P1 – High** | **Trước Pilot** |
| **GAP-04** | Task Seed (`4/4/4`) | Hiện DB chỉ seed `4 / 2 / 2` task (`T1–T4`, `LEAD_T1–T2`, `STU_T1–T2`); thiếu 4 task (`LEA-T2`→W02, `LEA-T3`→W03, `STU-T3`→W12, `STU-T4`→W13) nếu GVHD phê duyệt phương án `4/4/4`. | **P1 – High** | **Trước Pilot** *(nếu GVHD chọn `4/4/4`)* hoặc **Trước Main Study** |
| **GAP-05** | Dữ liệu nghiệp vụ cho tài khoản nghiên cứu & `T3`/`W08` | (a) Tài khoản `STUDENT` nghiên cứu mới tạo (`PILOT_STU_*`) phải có bản ghi `Student`/`Enrollments`/`Grades`/`AcademicClass` thì `W10–W13` mới có dữ liệu thật; tài khoản `LECTURER` mới phải được gán `LecturerUserId` cho học phần/lịch dạy (`W09`); (b) Trong `AcademicP2Seeder.cs:279-389,518`, 6 SV seed đều có điểm `5.5–9.5` & chuyên cần $\ge 88\%$ → `W08` (SV nguy cơ, tác vụ `T3`) hiện trả **0 SV nguy cơ**; (c) `DueDate` bài tập đang cố định quanh `2026-11-20`. | **P1 – High** | **Trước Pilot** |
| **GAP-06** | Xác thực đáp án tác vụ (`CorrectAnswer`) | Kế hoạch gốc (dòng 243) yêu cầu `ExperimentTasks.CorrectAnswer`, nhưng `ExperimentEntities.cs` hiện **không có cột `CorrectAnswer`** và `ExperimentsController.cs:44,393` nhận `IsSuccessful` trực tiếp từ client (mặc định `true`). | **P1 – High** | **Trước Pilot** *(hoặc tối thiểu có phiếu chấm/rubric chuẩn hóa cho Pilot và bổ sung kiểm tra đáp án trước Main Study)* |
| **GAP-07** | Khảo sát (`SatisfactionScore`) | `ExperimentsController.cs:908` gán trùng `session.SatisfactionScore = computedTrust` (vi phạm construct validity giữa Trust và Satisfaction). | **P1 – High** | **Trước Pilot** (theo `DEC-01` của GVHD) |
| **GAP-08** | Tách Learning Phase khỏi Evaluation Phase trên `D2` | Kế hoạch gốc (dòng 313) yêu cầu tách giai đoạn làm quen/thu thập tương tác khỏi giai đoạn đánh giá trên `D2`; hiện `ExperimentModal` chưa có bước Induction Phase tường minh. | **P1 – High** | **Trước Pilot** (ít nhất bằng protocol hướng dẫn 2 pha; có thể thêm UI hỗ trợ trước Main Study) |
| **GAP-09** | Offline Ablation `A0–A3` & Tách tín hiệu `LIKE`/`DISLIKE` | (a) Thư mục `scripts/` **chưa có** script Python tính `NDCG@K`, `Precision@K`, `MRR@K` với **nhãn relevance độc lập** (`NOT VERIFIED`); (b) `InteractionsController.cs:673-674` cộng `LIKE`/`DISLIKE` vào `ImplicitScore` nếu gửi qua `/api/interactions`, dễ gây trộn tín hiệu $I$ và $E$ khi chạy ablation `A1`/`A2`/`A3`. | **P1 – High** | **Trước Main Study** (để kiểm định hoàn chỉnh **RQ3/H3**) |
| **GAP-10** | M10 CSV & Latin Square tự động | (a) Header CSV `dataset=results` chưa xuất cột `ConditionSequenceIndex` (dù DB & JSON đã có); (b) `ConditionOrder` hiện chọn tay ở UI (chưa tự động gán vòng xoay Latin Square ở Backend). | **P2 – Medium** | **Trước Main Study** (theo `DEC-03` & `DEC-05`) |
| **GAP-11** | Tài liệu kiến trúc phụ | `docs/architecture/database-schema.md:101` và `docs/architecture/frontend-design.md:10,52` còn sót chữ `RoleAwareSASRec`/`SASRec`. | **P2 – Low** | **Trước Main Study** (sau `DEC-06`) |
| **GAP-12** | Module mở rộng M11–M12 | `M11` (Learning-to-Rank) và `M12` (LLM Explanation) chưa triển khai (đúng là hạng mục mở rộng tùy chọn trong kế hoạch gốc). | **Optional** | Sau Main Study (nếu còn thời gian & đủ dữ liệu gán nhãn) |

---

## 2. PHÂN NHÓM XỬ LÝ THEO MỐC

### A. Bắt buộc xử lý TRƯỚC PILOT
1. Nhận phê duyệt 6 quyết định từ GVHD (`DEC-01` → `DEC-06`).
2. Xử lý `GAP-03` (đồng bộ tên/mô tả DB `W12`, `W13`, `W15`), `GAP-07` (xử lý gán trùng `SatisfactionScore = TrustScore` theo `DEC-01`), `GAP-04` (thêm 4 task nếu GVHD duyệt `4/4/4`) và `GAP-06` (quy định rõ cách chấm `IsSuccessful` / `CorrectAnswer`).
3. Xử lý `GAP-05` (chuẩn bị dữ liệu nghiệp vụ đầy đủ cho tài khoản nghiên cứu mới, bổ sung bản ghi SV nguy cơ cho `W08`/`T3`, cập nhật hạn nộp bài tập).
4. Xử lý `GAP-01` (backup `pg_dump`, kiểm tra restore, chạy 2 migration UP lên `adaptive_dashboard_db`) và `GAP-02` (kiểm thử Pointer Drag thực tế `PT-05` + Pre-Pilot Smoke Test).
5. Áp dụng protocol 2 pha Learning → Evaluation cho `D2` (`GAP-08`).

### B. Bắt buộc xử lý TRƯỚC MAIN STUDY
1. Hoàn thiện `GAP-09`: xây dựng script Python đánh giá offline `A0–A3` (`NDCG@K`, `Precision@K`, `MRR@K`) dựa trên **nhãn relevance độc lập**, tách sạch tín hiệu `LIKE`/`DISLIKE` khỏi `ImplicitScore`, và hoàn thiện script kiểm định thống kê (Friedman/Wilcoxon/Mixed-Effects, CI 95%, effect size).
2. Hoàn thiện `GAP-10`: thêm cột `ConditionSequenceIndex` vào CSV `results` và tự động gán vòng xoay Latin Square ở Backend (theo `DEC-03` & `DEC-05`).
3. Hoàn thiện kiểm tra `CorrectAnswer` phía server (`GAP-06`, nếu Pilot dùng chấm thủ công) và dọn 2 file kiến trúc phụ (`GAP-11`).
4. Chạy *power analysis* từ dữ liệu Pilot để chốt cỡ mẫu Main Study chính thức (mục tiêu dự kiến 24–36 người).
