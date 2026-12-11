# PHASE 3.7 – ĐỐI CHIẾU TUÂN THỦ KẾ HOẠCH NGHIÊN CỨU GỐC (ORIGINAL PLAN COMPLIANCE)

**Dự án:** AdaptiveDashboardResearch (`DuongVuong05/adaptive-dashboard-research`)  
**Tài liệu gốc đối chiếu:** `Ke_hoach_NCKH_Adaptive_Dashboard.md` (*Kế hoạch triển khai đề tài NCKH 24 tuần*, nguồn định hướng `Duong_Vuong.txt`)  
**Nguyên tắc bắt buộc:** Tài liệu gốc là nguồn yêu cầu ưu tiên cao nhất — **không tự ý cắt giảm** phạm vi vai trò, 15 widget, 3 điều kiện, 4 cấu hình ablation, Explainability ON/OFF, RQ1–RQ4/H1–H4, mục tiêu O1–O6 hay module M1–M12.  
**Chế độ:** **READ-ONLY** đối với source code và database.

---

## 1. ĐỐI CHIẾU MỤC TIÊU CỤ THỂ (O1 – O6)

| Mã | ORIGINAL REQUIREMENT (Kế hoạch gốc Mục I.3) | CURRENT IMPLEMENTATION (Thực tế hiện tại) | PROPOSED DESIGN / GAP | PENDING GVHD APPROVAL |
|---|---|---|---|---|
| **O1** | Tổng quan các phương pháp cá nhân hóa Dashboard (Tổng quan, bảng đối chiếu tài liệu) | Có `docs/research/literature-review.md`, `problem-statement.md`. | Giữ nguyên; đồng bộ hóa bỏ khẳng định đã triển khai `SASRec`. | Không (đã có tài liệu nền). |
| **O2** | Mô hình hóa vai trò và sở thích (Đặc trưng, công thức, mô hình dữ liệu) | Đã cài `WidgetRolePermissions`, `UserInteractions` (10 `ActionType`), `WidgetFeedbacks`, `UserPreferences` (`ImplicitScore`, `ExplicitScore`, `PreferenceScore`). | Tách sạch `LIKE`/`DISLIKE` khỏi `ImplicitScore` (`InteractionsController.cs:673-674`) khi chạy ablation. | Chốt cách xử lý tín hiệu ablation (`DEC-05`). |
| **O3** | Đề xuất xếp hạng widget và bố cục (Thuật toán và kiểm thử) | Đã cài `RecommendationEngineService.cs` đủ 6 thuật toán (`POPULARITY`, `A0`, `A1`, `A2`, `A3 = 0.4R+0.4I+0.2E`, `RECENCY_AWARE` half-life 7 ngày) + `ComputeD2AdaptationPreviewAsync` bảo vệ pinned/mandatory. | **GAP:** Chưa có script Python đánh giá offline `NDCG@K`/`Precision@K`/`MRR@K` với nhãn relevance độc lập. | Chốt phương pháp nhãn relevance độc lập (`DEC-05`). |
| **O4** | Xây dựng ứng dụng minh chứng (Website demo) | Hoàn thiện Modular Monolith ASP.NET Core (.NET 10) + React/TS + React Grid Layout + Recharts + PostgreSQL; `63/63` automated tests PASS, `BR-01`→`BR-05` Chrome PASS. | **GAP:** Chưa kiểm thử **Pointer Drag thực tế** trên Chrome (`PT-05`); Live DB chưa migrate. | Phê duyệt lịch migrate Live DB & Pre-Pilot Smoke Test. |
| **O5** | Thực nghiệm đánh giá (Dữ liệu, phân tích, biểu đồ) | Đã có `ExperimentModal` (D0/D1/D2, 1–N survey, reload recovery, `409`, `COMPLETED`) và M10 CSV (PASS trên Excel 16.0). | **GAP:** Chưa chạy Pilot/Main Study; thiếu `CorrectAnswer` kiểm tra đáp án phía server; thiếu script Python thống kê & offline metrics; thiếu 4 task (`LEA-T2/T3`, `STU-T3/T4`) cho phương án `4/4/4`. | Phê duyệt 6 quyết định học thuật & cấp phép Pilot. |
| **O6** | Tổng hợp đóng góp (Báo cáo, bản thảo bài báo nếu đủ kết quả) | Mới hoàn thiện bộ tài liệu nghiên cứu & kiểm định Phase 3.1–3.7. | Triển khai sau khi hoàn tất Main Study và phân tích thống kê. | Nghiệm thu sau tuần 22–24. |

---

## 2. ĐỐI CHIẾU MODULE HỆ THỐNG (M1 – M10 BẮT BUỘC & M11 – M12 MỞ RỘNG)

| Module | ORIGINAL REQUIREMENT (Mục IV.3) | Ưu tiên | CURRENT IMPLEMENTATION | Trạng thái tuân thủ |
|---|---|---|---|---|
| **M1** | Đăng nhập, phân quyền, hồ sơ (ASP.NET Core Identity, 3 vai trò nghiệp vụ + Admin) | Bắt buộc | `AuthController`, `AdminAccountController`, JWT + `[Authorize]`, `Phase1RbacDataScopeTests` 8/8 PASS, `RealAccountAndSecurityUnitTests` 13/13 PASS. | **PASS (Test DB)** |
| **M2** | Danh mục 15 widget `W01–W15` và quyền `WidgetRolePermissions` | Bắt buộc | 15 widgets & permissions đã seed (`DatabaseSeeder.cs:151-202`), render đủ trong `WidgetRenderer.tsx`. **GAP:** `AcademicP2Seeder.cs:759-762` ghi đè tên/mô tả DB của `W12`, `W13`, `W15` lệch danh mục gốc. | **PARTIAL (lệch metadata DB W12/W13/W15)** |
| **M3** | Dashboard `D0 / D1 / D2` (cùng dữ liệu nghiệp vụ, phân biệt rõ `D0` vs `D1`) | Bắt buộc | `DashboardController.OrderWidgetsForMode`: `D0` xếp cứng `Widget.Code ASC` & khóa kéo-thả; `D1` theo `RolePriorityOrder ASC`; `D2` thích ứng. | **PASS (Pointer Drag: NOT VERIFIED)** |
| **M4** | Thu thập sự kiện (`UserInteractions`) | Bắt buộc | `InteractionsController.cs` hỗ trợ 10 `ActionType`, batch, idempotency theo `ClientSequence`, dwell time. **GAP:** `LIKE`/`DISLIKE` gửi qua `/api/interactions` cộng vào `ImplicitScore`. | **PASS (lưu ý tách tín hiệu ablation)** |
| **M5** | Hồ sơ sở thích (`UserPreferences`, `WidgetFeedbacks`) | Bắt buộc | `PreferencesController.cs` + `WidgetsController.SubmitFeedback` tính `ImplicitScore`, `ExplicitScore`, `PreferenceScore`. | **PASS** |
| **M6** | Xếp hạng widget (`A0–A3`, `POPULARITY`, `RECENCY_AWARE`) | Bắt buộc | `RecommendationEngineService.cs` cài đủ 6 thuật toán đúng công thức `0.4R+0.4I+0.2E` & half-life 7 ngày. | **PASS (Backend) / Offline Eval: NOT VERIFIED** |
| **M7** | Đề xuất và xem trước bố cục (`Preview`) | Bắt buộc | `POST /api/recommendations/preview` tính bố cục đề xuất không ghi đè DB, bảo toàn pinned & mandatory (`BR-03` PASS). | **PASS** |
| **M8** | Giải thích, chấp nhận, hoàn tác (`Explanation`, `Accept`, `Reject`, `Undo`) | Bắt buộc | `ShowExplanations` ON/OFF (`BR-02` PASS), `Accept`/`Reject` lưu `RecommendationFeedbacks`, `Undo` khôi phục qua `ParentLayoutId`. | **PASS** |
| **M9** | Quản lý phiên/tác vụ thí nghiệm (`ExperimentSessions`, `Tasks`, `Results`, `Surveys`) | Bắt buộc | Within-subject `D0/D1/D2`, 1–N survey, `ConditionSequenceIndex`, `409`, `FOR UPDATE`, `ABORTED`. **GAP:** Chưa có `CorrectAnswer` kiểm tra đáp án phía server; chỉ seed `4/2/2` task; `SatisfactionScore` gán trùng `TrustScore`. | **PARTIAL** |
| **M10** | Dashboard nghiên cứu, xuất CSV | Bắt buộc | `GET /api/experiments/metrics?format=csv` xuất `results` (18 cột) & `surveys` (34 cột) có `RoleCode`, `ConditionOrder`, UTF-8 BOM — **PASS trên Excel 16.0**. **GAP:** Thiếu cột `ConditionSequenceIndex` trên header CSV `results`. | **PASS (thiếu 1 cột CSV cho Main)** |
| **M11** | Learning-to-Rank | Mở rộng | **Chưa triển khai** (tùy chọn mở rộng khi có dữ liệu gán nhãn). | **PLANNED / OPTIONAL** |
| **M12** | LLM Explanation | Mở rộng | **Chưa triển khai** (hiện dùng rule-based explanation phản ánh đúng yếu tố $R, I, E$). | **PLANNED / OPTIONAL** |

---

## 3. ĐỐI CHIẾU PHẠM VI NGHIÊN CỨU CỐT LÕI

| Hạng mục | ORIGINAL REQUIREMENT (Kế hoạch gốc) | CURRENT IMPLEMENTATION | PROPOSED DESIGN | PENDING GVHD APPROVAL |
|---|---|---|---|---|
| **3 Vai trò** | `LEADERSHIP`, `LECTURER`, `STUDENT` (+ `ADMIN` quản trị hệ thống) | Đủ 4 role trong `AspNetRoles`, RBAC 8/8 PASS. | Giữ nguyên đầy đủ 3 vai trò nghiệp vụ. | Không. |
| **15 Widget (`W01–W15`)** | W01–W04 (Lãnh đạo), W05–W09 (Giảng viên), W10–W13 (Sinh viên), W14–W15 (Cả ba) | Đủ 15 widget trong DB, `WidgetRolePermissions` và `WidgetRenderer.tsx`. | Giữ nguyên đủ 15 widget; sửa lại tên/mô tả DB của `W12/W13/W15` trong `AcademicP2Seeder.cs`. | Xác nhận sửa lỗi drift metadata `W12/W13/W15`. |
| **RQ1–RQ4 & H1–H4** | RQ1/H1 (Role vs Fixed), RQ2/H2 (Role+Behavior vs Role), RQ3/H3 (Explicit vs Implicit), RQ4/H4 (Explainability → Trust/Acceptance) | Đã chuẩn hóa đồng bộ trong `docs/research/research-questions.md` (Phase 3.5). | Đánh dấu `PROPOSED – PENDING GVHD APPROVAL`. | **DEC-06 (Bắt buộc GVHD duyệt).** |
| **Cỡ mẫu Pilot** | **5–8 người** (Kế hoạch gốc Tuần 17, dòng 384) | Hỗ trợ `ExperimentPhase = PILOT`. | Đề xuất **6–9 người** (hoặc **6 người** = 2 người/vai trò để vừa nằm trong khung **5–8 người** của kế hoạch gốc vừa chia đều 3 vai trò / 3 thứ tự Latin Square). | **DEC-04 (GVHD chốt con số chính thức).** |
| **Cỡ mẫu Main Study** | **24–36 người** (mục tiêu dự kiến, chưa thay thế *power analysis*, dòng 300) | Hỗ trợ `ExperimentPhase = MAIN`. | Giữ mục tiêu dự kiến **24–36 người** (8–12 người/vai trò), cập nhật bằng *power analysis* sau Pilot. | **DEC-04 (GVHD xác nhận).** |
| **Tách Learning Phase khỏi Evaluation Phase trên D2** | Bắt buộc tách giai đoạn làm quen/thu thập tương tác khỏi giai đoạn đánh giá (dòng 313) | Hiện tại `ExperimentModal` chưa có bước tách tường minh Learning/Induction Phase trước Evaluation Phase của `D2`. | Đề xuất quy trình 2 pha rõ ràng trong `PHASE-3.7-EXPERIMENT-PROTOCOL-PROPOSAL.md` (không sửa code ngay, chờ duyệt). | GVHD duyệt protocol 2 pha của `D2`. |
