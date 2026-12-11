# BÁO CÁO TRIỂN KHAI GIAI ĐOẠN 1 (PHASE 1 IMPLEMENTATION REPORT)

- **Đề tài:** Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng
- **Repository:** `C:\Users\ADMIN\Documents\AdaptiveDashboardResearch`
- **Tài liệu đối chiếu chuẩn:** [Ke_hoach_NCKH_Adaptive_Dashboard.md](file:///c:/Users/ADMIN/Downloads/Ke_hoach_NCKH_Adaptive_Dashboard.md)
- **Phạm vi thực hiện:** Chỉ triển khai 3 nhiệm vụ thuộc Giai đoạn 1 (Nhiệm vụ 1: Chuẩn hóa thuật toán & loại bỏ nhãn SASRec sai; Nhiệm vụ 2: Khắc phục lỗ hổng RBAC & data-scope `STUDENT`; Nhiệm vụ 3: Đồng bộ 15 Widget `W01`–`W15` & loại bỏ dữ liệu tĩnh mặc định). Không triển khai Giai đoạn 2/3, không chạy migration/integration test lên PostgreSQL live, không commit/push Git.

---

## 1. Tổng quan

### 1.1. Các vấn đề đã xác minh từ mã nguồn trước khi sửa
| ID | Nhóm | Vấn đề xác minh thực tế | File & dòng code gốc | Mức độ | Trạng thái sau Giai đoạn 1 |
|---|---|---|---|---|---|
| **P1-01** | Nhiệm vụ 1 | `RECENCY_AWARE` ghi `ModelName = "RoleAwareSASRec"`; các alias giả `SASREC`, `ROLE_AWARE_SASREC`, `ROLEAWARESASREC` trỏ sang `RECENCY_AWARE` | `RecommendationEngineService.cs:122-130`, `DomainConstants.cs:86-99` | CRITICAL | **Đã sửa & xác minh Unit Test** |
| **P1-02** | Nhiệm vụ 1 | Giá trị mặc định `ExperimentSession.ModelEvaluated` và `Recommendation.ModelName` trỏ sang `RoleAwareSasRec`; Frontend DTO/UI còn nhãn `SASRec` | `ExperimentEntities.cs:30`, `LayoutAndRecommendationEntities.cs:65`, `dtos.ts:244-245`, `Header.tsx:249`, `InteractionDrawer.tsx:66,87` | CRITICAL | **Đã sửa & xác minh Unit Test** |
| **P1-03** | Nhiệm vụ 2 | `GET /api/dashboard/overview` và `GET /api/dashboard/statistics` không lọc theo `UserId` khi `STUDENT` không truyền `classCode` $\rightarrow$ lộ dữ liệu toàn bộ sinh viên | `DashboardController.cs:839-865, 1248-1276` | HIGH | **Đã sửa trong code** *(chờ chạy Isolated DB Integration Test)* |
| **P1-04** | Nhiệm vụ 2 | `GET /api/dashboard/grades` bỏ qua điều kiện lọc nếu `ownStudent == null`; `GET /api/dashboard/assignments`, `GET /api/classes/{classCode}`, `GET /api/courses`, `GET /api/students` còn khe hở data-scope cho `STUDENT` | `DashboardController.cs:1361-1440, 1492-1545`, `AcademicController.cs:105-232, 246-352, 461-560`, `StudentImportController.cs:32-63, 259-268` | HIGH | **Đã sửa trong code** *(chờ chạy Isolated DB Integration Test)* |
| **P1-05** | Nhiệm vụ 3 | Tiêu đề `W10`–`W15` bị ghi đè sai (`W12`, `W13`, `W15`); `W15` đang render `RecommendationCard` thay vì chức năng **Công việc ưu tiên** | `DashboardController.cs:21-38`, `mock/data.ts:3-37`, `WidgetRenderer.tsx:851-853`, `DashboardGrid.tsx:708` | HIGH | **Đã sửa & xác minh Build/Unit Test** |
| **P1-06** | Nhiệm vụ 3 | Dữ liệu mặc định giả/tĩnh ở `W02`, `W03`, `W04`, `W06`, `W12`, `W14` (`ActivityListWidget`, `AnnouncementWidget`) và `passRate = 100.0`, `completionRate = 100.0` hard-code ở Backend + StatCards | `BarChartWidget.tsx`, `LineChartWidget.tsx`, `DonutChartWidget.tsx`, `WidgetRenderer.tsx:735-849`, `AnnouncementWidget.tsx`, `ActivityListWidget.tsx`, `DashboardController.cs:1018, 1191-1192`, `LeadershipDashboard.tsx`, `LecturerDashboard.tsx`, `StudentDashboard.tsx` | HIGH | **Đã sửa & xác minh Build** |

### 1.2. Tiến độ Giai đoạn 1
- **Code & Build:** Hoàn thành 100% phạm vi 3 nhiệm vụ; cả Backend (.NET 10) và Frontend (React 19 + TypeScript + Vite) build thành công **0 errors**.
- **Kiểm thử tự động:** **29/29 Unit Tests PASS** (16 `Phase1UnitTests` + 13 `RealAccountAndSecurityUnitTests` regression); **8/8 HTTP Integration Tests (`Phase1RbacDataScopeTests`) SKIPPED an toàn** vì môi trường không có PostgreSQL test DB tách biệt (tuyệt đối bảo vệ DB live `adaptive_dashboard_db`).
- **Chưa thực hiện (đúng quy tắc an toàn / ngoài phạm vi):** Chưa chạy DDL/migration lên PostgreSQL live; chưa chạy `data_cleaner.py` bằng Python do máy cục bộ chưa cài Python CLI (`python` / `py -3` không có trong PATH); chưa triển khai các hạng mục Giai đoạn 2/3.

---

## 2. Chi tiết thay đổi

| File | Nội dung trước sửa | Nội dung sau sửa | Lý do |
|---|---|---|---|
| [DomainConstants.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Models/DomainConstants.cs) | `RecommendationModels` chỉ có `PopularityBased, RoleBased, HybridWeightedRanking, Gru4Rec, SasRec, RoleAwareSasRec` | Thêm `RecencyAwareRanking = "RecencyAwareRanking"` và tập `Active` (loại bỏ SASRec/GRU4Rec); giữ các hằng số cũ trong `All` cho tương thích đọc dữ liệu lịch sử | Chuẩn hóa tên mô hình, không dùng `RoleAwareSASRec` cho thuật toán mới |
| [RecommendationEngineService.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs) | `TryNormalizeAlgorithm` gán `SASREC`, `ROLE_AWARE_SASREC`, `ROLEAWARESASREC` $\rightarrow$ `RoleAwareSASRec` | Loại bỏ các alias SASRec giả; ánh xạ `RECENCY_AWARE` / `RECENCY` / `RECENCY_AWARE_RANKING` $\rightarrow$ `RecencyAwareRanking` (`RECENCY_AWARE-v1`). Giữ nguyên 100% công thức `A0`–`A3`, `POPULARITY`, `RECENCY_AWARE` | Đảm bảo trung thực học thuật, không đổi công thức tính điểm |
| [ExperimentEntities.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs) | `ExperimentSession.ModelEvaluated` mặc định là `RoleAwareSasRec` | Đổi mặc định thành `HybridWeightedRanking` | Phản ánh đúng thuật toán nghiên cứu cốt lõi đang chạy |
| [LayoutAndRecommendationEntities.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/LayoutAndRecommendationEntities.cs) | `Recommendation.ModelName` mặc định là `RoleAwareSasRec` | Đổi mặc định thành `HybridWeightedRanking` | Tránh ghi nhầm nhãn SASRec cho bản ghi mới |
| [ApplicationDbContext.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs) | `CK_Recommendations_ModelName` không có `'RecencyAwareRanking'` | Bổ sung `'RecencyAwareRanking'` vào `CK_Recommendations_ModelName` (vẫn giữ `'GRU4Rec', 'SASRec', 'RoleAwareSASRec'` để đọc dữ liệu cũ an toàn) | Cho phép lưu `RecencyAwareRanking` mà không phá vỡ dữ liệu lịch sử |
| [AcademicP2Seeder.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs) | Chưa cập nhật `CK_Recommendations_ModelName` trong DDL bổ sung | Thêm lệnh `ALTER TABLE ... DROP CONSTRAINT IF EXISTS / ADD CONSTRAINT` idempotent không phá hủy dữ liệu (chưa thực thi lên DB live) | Đồng bộ schema an toàn khi khởi chạy trên DB mới hoặc DB đã sao lưu |
| [data_cleaner.py](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/ai-service/evaluation/data_cleaner.py) | Chỉ ánh xạ `ROLEAWARESASREC` $\rightarrow$ `RECENCY_AWARE` | Ánh xạ cả `RECENCYAWARERANKING` (mới) và `ROLEAWARESASREC` (dữ liệu lịch sử) $\rightarrow$ `RECENCY_AWARE` | Đảm bảo tương thích ngược khi trích xuất dữ liệu cũ & mới |
| [DashboardController.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs) | 1. `overview`/`statistics`/`grades`/`assignments` rò rỉ dữ liệu SV khác cho `STUDENT`.<br>2. `passRate = 100.0`, `completionRate = 100.0`, `targetCredits = 15` hard-code.<br>3. `StandardWidgetTitles` sai tên `W10`–`W15` | 1. Bắt buộc lọc theo `UserId` cho `STUDENT` trên cả 4 endpoint + chặn `classCode`/`courseCode` ngoài quyền bằng `403`.<br>2. Tính động `passRate`, `completionRate`, `targetCredits` từ `Enrollments`.<br>3. Đồng bộ `StandardWidgetTitles` 15/15 theo Bảng II.2 | Đóng lỗ hổng RBAC `STUDENT`, loại bỏ số liệu hard-code, chuẩn hóa tên 15 widget |
| [AcademicController.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AcademicController.cs) | `GET /api/classes/{classCode}` trả toàn bộ SV cùng lớp cho `STUDENT`; `classes`/`courses`/`enrollments`/`assignments`/`grades` chưa chặn hết `classCode` lạ & điểm bạn học | Giới hạn tuyệt đối dữ liệu trả về cho `STUDENT` chỉ gồm bản ghi của chính mình và trả `403` khi truyền `classCode` khác | Đảm bảo không còn đường API nào để `STUDENT` đọc điểm/thống kê SV khác |
| [StudentImportController.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/StudentImportController.cs) | `GET /api/students` cho phép `STUDENT`; `GetStudentProfile` tính `classCourseAverages` trên cả lớp | Đổi `[Authorize(Roles = "LECTURER,LEADERSHIP,ADMIN")]` trên `GET /api/students` (trả `403` cho `STUDENT`); giới hạn `avgQuery` trong `GetStudentProfile` cho `STUDENT` | Đáp ứng quy tắc chặn `STUDENT` gọi danh sách SV toàn hệ thống |
| [DatabaseSeeder.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Seeding/DatabaseSeeder.cs) | `W14` tên `"Thông báo học vụ"` và endpoint config không tồn tại | Chuẩn hóa `W14.Name = "Thông báo"` khớp Bảng II.2 | Đồng bộ tên hiển thị giữa Seeder, Backend và Kế hoạch NCKH |
| [dtos.ts](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/types/dtos.ts), [types/index.ts](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/types/index.ts), [Header.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/Header.tsx), [InteractionDrawer.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/modals/InteractionDrawer.tsx) | Còn type `'SASREC' \| 'ROLE_AWARE_SASREC'` và nhãn UI `(SASRec)` | Loại bỏ alias SASRec trong DTO, bổ sung `'RecencyAwareRanking'`, sửa nhãn UI sang "Luồng thu thập hành vi tương tác" | Đồng nhất thuật ngữ trên Frontend |
| [mock/data.ts](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/mock/data.ts) | `CANONICAL_WIDGET_TITLES` sai tên `W10`–`W15`; `ROLE_RECOMMENDATIONS` ghi `source: 'RoleAwareSASRec'` | Đồng bộ 15/15 tiêu đề & mô tả theo Bảng II.2; đổi `source` sang `'HybridWeightedRanking'` | Loại bỏ nguồn ghi đè sai tên widget |
| [BarChartWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/BarChartWidget.tsx) | Mặc định render mảng tĩnh 4 khoa (`CNTT 82, Kinh tế 78...`) và fallback `?? 100` | Render mặc định từ `statistics.courseStatistics` / `overview.classSummaries` (PostgreSQL), có empty state khi rỗng | Loại bỏ dữ liệu tĩnh ở `W02` |
| [LineChartWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/LineChartWidget.tsx) | Mặc định render mảng tĩnh `HK1-2023..HK2-2025` / `HK1-22..HK2-24` | Render mặc định từ dữ liệu thật (`courseStatistics`, `courseSummaries`, `classSummaries`, `assignmentsData`), xử lý empty state & 1 điểm dữ liệu | Loại bỏ dữ liệu tĩnh ở `W03` và `W06` |
| [DonutChartWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/DonutChartWidget.tsx) | Mặc định render `'12,450'` và tỷ lệ 4 khoa giả (`32.5%, 28.1%...`) | Render mặc định phân bố sinh viên thật theo `overview.classSummaries`, xếp loại học lực (`kpis`), và điểm chữ (`letterDistribution`), có empty state | Loại bỏ dữ liệu tĩnh ở `W04` |
| [AnnouncementWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/AnnouncementWidget.tsx), [ActivityListWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/ActivityListWidget.tsx) | Fallback mảng thông báo giả và hoạt động tĩnh `"2 phút trước • 6 SV lớp CNTTK23M"` | Xóa fallback giả, hiển thị ngày tạo thật từ DB và empty state sạch khi không có dữ liệu | Loại bỏ dữ liệu tĩnh ở `W14` |
| [WidgetRenderer.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/WidgetRenderer.tsx), [DashboardGrid.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx), [RecommendationCard.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/RecommendationCard.tsx) | 1. `W12` cứng 4 khối kiến thức (`100%, 100%, 85%, 100%`) và `"Chuẩn Ngoại ngữ & Tin học: ✓ Đạt"`.<br>2. `W14` gộp thêm `ActivityListWidget` tĩnh.<br>3. `W15` render `RecommendationCard`.<br>4. `DashboardGrid` ưu tiên `CANONICAL_WIDGET_TITLES` đè lên `widget.title` | 1. `W12` tính donut tín chỉ & tiến độ học phần từ `profile.courses` thật.<br>2. `W14` chỉ render `AnnouncementWidget`.<br>3. `W15` triển khai chức năng **Công việc ưu tiên** từ dữ liệu thật của từng vai trò.<br>4. Tách `<RecommendationCard />` thành panel đề xuất thích ứng độc lập trong `DashboardGrid` (khi `dashboardMode !== 'D0'`).<br>5. Ưu tiên `widget.title` từ Backend | Đảm bảo mỗi `WidgetCode` chỉ ánh xạ đúng 1 chức năng theo Bảng II.2 mà vẫn giữ đầy đủ luồng đề xuất P5–P7 |
| [LeadershipDashboard.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx), [LecturerDashboard.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx), [StudentDashboard.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/StudentDashboard.tsx) | Chuỗi xu hướng tĩnh (`↑ +5.2%`, `↑ +1.3%`, `'CNTT • Kinh tế • Ngoại ngữ'`), `'100.0%'` cứng, nhãn sai `GPA - W09` | Thay bằng số liệu thật từ API (`passRate`, `completionRate`, `courses.filter(c => c.isPassed)`), sửa nhãn `GPA - W10` | Loại bỏ số liệu/nhãn tĩnh trên thanh KPI đầu trang |
| [Phase1UnitTests.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/Phase1UnitTests.cs) *(Thêm mới)* | Chưa có unit test riêng cho chuẩn hóa tên Giai đoạn 1 & danh mục 15 widget | 16 unit test thuần không chạm DB cho Nhiệm vụ 1, 2, 3 | Xác minh tự động không gây tác động DB live |
| [Phase1RbacDataScopeTests.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/Phase1RbacDataScopeTests.cs) *(Thêm mới)* | Chưa có test kiểm tra nội dung payload của 8 kịch bản RBAC Bảng 2.4 | 8 HTTP integration test kiểm tra cả status code và payload JSON, gắn `IsolatedTestDbFactAttribute` bảo vệ tuyệt đối DB live | Đủ bộ test nghiệm thu cho Nhiệm vụ 2 khi có isolated test DB |

---

## 3. Kết quả Nhiệm vụ 1 – Chuẩn hóa tên gọi thuật toán

- **Tên thuật toán đã chuẩn hóa:**
  - Weighted Ranking (A1, A2, A3): `ModelName = "HybridWeightedRanking"` (`A1-ROLE_IMPLICIT`, `A2-ROLE_EXPLICIT`, `A3-HYBRID_WEIGHTED`).
  - Role-only Baseline (A0): `ModelName = "RoleBased"` (`A0-ROLE_ONLY`).
  - Popularity-based: `ModelName = "PopularityBased"` (`POPULARITY-v1`).
  - Recency-aware Ranking: **`ModelName = "RecencyAwareRanking"`** (`RECENCY_AWARE-v1`).
- **Các alias đã xử lý:**
  - Loại bỏ hoàn toàn các alias giả `"SASREC"`, `"ROLE_AWARE_SASREC"`, `"ROLEAWARESASREC"` khỏi `RecommendationEngineService.TryNormalizeAlgorithm` (trả về `false` $\rightarrow$ API trả `400 Bad Request` nếu client cố truyền vào).
  - Hỗ trợ các alias hợp lệ: `"RECENCY_AWARE"`, `"RECENCY"`, `"RECENCY_AWARE_RANKING"`, `"RECENCYAWARERANKING"`.
  - Cập nhật giá trị mặc định của `ExperimentSession.ModelEvaluated` và `Recommendation.ModelName` từ `RoleAwareSasRec` sang `HybridWeightedRanking`.
- **Giữ nguyên công thức toán học:**
  - **Weighted Ranking (A3):** $S(u,w) = 0.4 R(u,w) + 0.4 I(u,w) + 0.2 E(u,w)$ — **giữ nguyên 100%**.
  - **Recency-aware Ranking:** $S_{\text{rec}}(u,w) = 0.4 R(u,w) + 0.4 (I(u,w) \cdot e^{-\lambda \Delta t}) + 0.2 E(u,w)$ với $\lambda = \frac{\ln 2}{7}$ — **giữ nguyên 100%**.
  - **Ablation A0–A3:** A0 ($R$), A1 ($0.5R+0.5I$), A2 ($0.5R+0.5E$), A3 ($0.4R+0.4I+0.2E$) — **giữ nguyên 100%**.
- **Kết quả kiểm thử:** 14/14 Unit Tests cho Nhiệm vụ 1 trong `Phase1UnitTests` **PASS** (xác minh ánh xạ alias, từ chối alias SASRec giả, công thức A0–A3, suy giảm bán rã 7 ngày tại $\Delta t = 0, 7, 14$, giá trị default entity, và phân tách `RecommendationModels.Active` vs `All`).
- **Tương thích dữ liệu lịch sử:** `CK_Recommendations_ModelName` vẫn giữ `'GRU4Rec', 'SASRec', 'RoleAwareSASRec'` song song với `'RecencyAwareRanking'`, `RecommendationEngineService` truy vấn tái sử dụng batch theo `ModelVersion = "RECENCY_AWARE-v1"`, và `ai-service/evaluation/data_cleaner.py` đọc được cả `"RecencyAwareRanking"` lẫn `"RoleAwareSASRec"` cũ mà không sửa bất kỳ dòng dữ liệu live nào.

---

## 4. Kết quả Nhiệm vụ 2 – Khắc phục lỗ hổng Data-Scope RBAC của STUDENT

- **Các API đã kiểm tra & gia cố:**
  1. `GET /api/dashboard/overview` ([DashboardController.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L786-L1240)): Bắt buộc lọc `studentsQuery` theo `s.UserId == userId`, lọc `courseSummaries` & `allGrades` theo `userId`, chặn `classCode`/`courseCode` ngoài quyền với `403`, và xử lý an toàn trường hợp `myStudent == null` cho `schedulesQuery`.
  2. `GET /api/dashboard/statistics` ([DashboardController.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L1250-L1385)): Bắt buộc lọc `enrollmentsQuery` theo `e.Student.UserId == userId` kể cả khi không truyền `classCode`.
  3. `GET /api/dashboard/grades` ([DashboardController.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L1390-L1525)): Chặn `classCode` lạ bằng `403`, luôn áp dụng `query = query.Where(e => e.Student.UserId == userId)` (xử lý lỗi bypass khi `ownStudent == null`), và giới hạn `classAverages` theo phạm vi người gọi.
  4. `GET /api/dashboard/assignments` ([DashboardController.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L1530-L1630)): Chặn `classCode` lạ cho `STUDENT` và `courseCode` lạ cho `LECTURER` bằng `403`, chỉ trả `scopedGrades` của chính `STUDENT`.
  5. `GET /api/classes`, `GET /api/classes/{classCode}`, `GET /api/courses`, `GET /api/enrollments`, `GET /api/assignments`, `GET /api/grades` ([AcademicController.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AcademicController.cs)): Lọc sạch danh sách sinh viên/điểm/thống kê bạn cùng lớp khi `roleCode == STUDENT` và chặn `classCode` ngoài quyền bằng `403`.
  6. `GET /api/students` và `GET /api/students/{studentCode}/profile` ([StudentImportController.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/StudentImportController.cs)): Chặn hoàn toàn `STUDENT` khỏi `GET /api/students` ngay tại `[Authorize(Roles = "LECTURER,LEADERSHIP,ADMIN")]` + guard trong method; giới hạn `classCourseAverages` trong `GetStudentProfile`.
- **Kết quả kiểm thử từng vai trò:**
  - **Unit Test kiểm chứng Attribute RBAC (`Task2_SystemWideStudentsListEndpoint_BlocksStudentRoleAtAuthorizeAttribute`):** **PASS**.
  - **8 Kịch bản HTTP Integration Test (`Phase1RbacDataScopeTests.cs`):** Đã viết đầy đủ cho 8/8 tình huống (kiểm tra cả status code và JSON body), hiện **SKIPPED (8/8)** do chưa cấu hình PostgreSQL test DB tách biệt (`ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION`) nhằm bảo vệ tuyệt đối DB live.
- **Đánh giá nguy cơ rò rỉ dữ liệu:** Về mặt phân tích tĩnh toàn bộ các controller liên quan đến dữ liệu sinh viên/điểm/lớp, không còn nhánh truy vấn nào bỏ qua bộ lọc `UserId` đối với `STUDENT`. Cần chạy `Phase1RbacDataScopeTests` trên một PostgreSQL test DB tách biệt để xác nhận end-to-end ở runtime.

---

## 5. Kết quả Nhiệm vụ 3 – Đồng bộ 15 Widget & Dữ liệu thật

### 5.1. Bảng đối chiếu W01–W15 sau khi đồng bộ
| Mã | Tên chuẩn (Bảng II.2) | Vai trò | Bắt buộc (`IsMandatory`) | Component hiển thị | Nguồn dữ liệu API thực tế | Còn dữ liệu tĩnh mặc định? |
|---|---|---|---|---|---|---|
| **W01** | Tổng số sinh viên | LEADERSHIP | Có | `WidgetRenderer` (W01) | `GET /api/dashboard/overview` (`kpis`, `topStudents`, `followUpStudents`) | Không |
| **W02** | Tỷ lệ hoàn thành học phần | LEADERSHIP | Có | `BarChartWidget` | `GET /api/dashboard/statistics` (`courseStatistics`, `letterDistribution`) & `overview` (`classSummaries`, `kpis`) | **Không** (đã xóa mảng 4 khoa giả) |
| **W03** | Xu hướng kết quả học tập | LEADERSHIP | Không | `LineChartWidget (LEADERSHIP)` | `GET /api/dashboard/statistics` (`courseStatistics`) & `overview` (`courseSummaries`, `classSummaries`) | **Không** (đã xóa mảng 6/12 kỳ giả) |
| **W04** | Thống kê theo khoa/lớp | LEADERSHIP | Không | `DonutChartWidget` + `WidgetRenderer` (W04) | `GET /api/dashboard/overview` (`classSummaries`, `kpis`) & `statistics` (`letterDistribution`, `courseStatistics`) | **Không** (đã xóa `'12,450'` & 4 khoa giả) |
| **W05** | Tiến độ bài tập | LECTURER | Có | `WidgetRenderer` (W05) | `GET /api/dashboard/assignments` (`items`) | Không |
| **W06** | Tỷ lệ nộp bài | LECTURER | Không | `LineChartWidget (LECTURER)` + `WidgetRenderer` (W06) | `GET /api/dashboard/overview` (`courseSummaries`) & `assignments` (`items`) | **Không** (đã xóa mảng học kỳ giả) |
| **W07** | Phân bố điểm lớp | LECTURER | Không | `WidgetRenderer` (W07) | `GET /api/dashboard/statistics` (`courseStatistics`, `letterDistribution`) | Không |
| **W08** | Sinh viên có nguy cơ | LECTURER | Có | `WidgetRenderer` (W08) | `GET /api/dashboard/overview` (`followUpStudents`) | Không |
| **W09** | Lịch giảng dạy | LECTURER | Có | `WidgetRenderer` (W09) | `GET /api/dashboard/overview` (`schedules`) | Không |
| **W10** | Điểm học tập cá nhân | STUDENT | Có | `WidgetRenderer` (W10) | `GET /api/dashboard/overview` (`studentProfile.courses`) | Không |
| **W11** | Bài tập sắp đến hạn | STUDENT | Có | `WidgetRenderer` (W11) | `GET /api/dashboard/assignments` (`items`) | Không |
| **W12** | Tiến độ học tập cá nhân | STUDENT | Không | `WidgetRenderer` (W12) | `GET /api/dashboard/overview` (`studentProfile`, `studentProfile.courses`) | **Không** (đã xóa 4 khối cứng & chuẩn đầu ra giả) |
| **W13** | Lịch học | STUDENT | Có | `WidgetRenderer` (W13) | `GET /api/dashboard/overview` (`schedules`) | Không |
| **W14** | Thông báo | Cả 3 vai trò | Có | `AnnouncementWidget` | `GET /api/dashboard/overview` (`notifications`) | **Không** (đã xóa `defaultAnnouncements` và tách `ActivityListWidget`) |
| **W15** | Công việc ưu tiên | Cả 3 vai trò | Không | `WidgetRenderer` (W15 – Priority Tasks) | Tổng hợp động theo vai trò từ `overview` (`followUpStudents`, `courseSummaries`, `schedules`, `notifications`, `studentProfile.courses`) & `assignments` (`items`) | **Không** (đã tách `RecommendationCard` ra panel độc lập trong `DashboardGrid`) |

### 5.2. Ghi chú về dữ liệu tĩnh ngoài phạm vi 15 Widget
- `frontend/src/views/RoleSubView.tsx` (các mục menu phụ trên Sidebar như Khóa học/Sinh viên/Báo cáo) vẫn là trang tĩnh và nằm ngoài phạm vi 15 Widget Dashboard của Giai đoạn 1.
- Không cần bổ sung thêm API mới ở Backend cho 15 Widget vì bộ API hiện có (`/api/dashboard/overview`, `/statistics`, `/assignments`, `/grades`, `/recommendations`) đã cung cấp đủ dữ liệu nghiệp vụ cho cả `W01`–`W15` (sau khi sửa công thức động cho `passRate`, `completionRate`, `targetCredits`).

---

## 6. Kiểm thử

| Hạng mục kiểm thử | Lệnh thực thi | Kết quả | Chi tiết (PASS / FAIL / SKIPPED) | Lý do / Ghi chú |
|---|---|---|---|---|
| **Backend Build** | `dotnet build backend\AdaptiveDashboard.sln --no-restore -m:1 -nr:false -p:UseSharedCompilation=false` | **PASS** | `0 Error(s)`, `4 Warning(s)` (cảnh báo NU1902/NU1903 có sẵn từ gói NuGet cũ) | Biên dịch sạch cả `AdaptiveDashboard.Backend` và `AdaptiveDashboard.Tests` |
| **Frontend Build** | `npm --prefix frontend run build` (`tsc -b && vite build`) | **PASS** | `0 Error(s)` (`2230 modules transformed`) | Kiểm tra TypeScript strict & bundle production thành công |
| **Phase 1 Unit Tests** | `dotnet test ... --filter "FullyQualifiedName~Phase1UnitTests"` | **PASS** | **16 PASS / 0 FAIL / 0 SKIPPED** | Xác minh Nhiệm vụ 1 (14 tests), Nhiệm vụ 2 policy (1 test), Nhiệm vụ 3 canonical 15 titles (1 test) |
| **Security Regression Unit Tests** | `dotnet test ... --filter "FullyQualifiedName~RealAccountAndSecurityUnitTests"` | **PASS** | **13 PASS / 0 FAIL / 0 SKIPPED** | Không phá vỡ các quy tắc xác thực/OTP/RBAC P0 |
| **Phase 1 RBAC Integration Tests** | `dotnet test ... --filter "FullyQualifiedName~Phase1RbacDataScopeTests"` | **SKIPPED** | **0 PASS / 0 FAIL / 8 SKIPPED** | Bỏ qua có chủ đích qua `IsolatedTestDbFactAttribute` do chưa có biến môi trường `ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION` trỏ tới PostgreSQL test DB tách biệt (bảo vệ DB live `adaptive_dashboard_db`) |
| **Legacy DB Integration Tests (`P0`–`P7`)** | *(Không chạy)* | **SKIPPED** | *(Không thực thi)* | Các file test cũ mặc định kết nối thẳng `Database=adaptive_dashboard_db` (live DB); không chạy để tuân thủ tuyệt đối quy tắc an toàn dữ liệu |
| **Python `data_cleaner.py` Verification** | `python` / `py -3` | **SKIPPED** | *(Không thực thi)* | Máy cục bộ không cài Python trong PATH (môi trường Python chạy qua Docker container `ai-service`) |

---

## 7. Database và Migration

- **Thay đổi schema:** Chỉ mở rộng **1 ràng buộc kiểm tra (Check Constraint)** theo hướng bổ sung không phá hủy: `CK_Recommendations_ModelName` bổ sung thêm giá trị `'RecencyAwareRanking'` trong [ApplicationDbContext.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs#L381-L383) và [AcademicP2Seeder.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs#L145-L148).
- **Tạo migration mới:** **Không** tạo file EF Core Migration mới và **không** xóa migration cũ; tuân thủ đúng mô hình additive DDL nhất quán với P2, P7.1, P7.2 và Security trong `AcademicP2Seeder.EnsureSchemaAndSeedAsync`.
- **Thực thi lên DB live:** **KHÔNG thực thi** bất kỳ lệnh migration, DDL hay `UPDATE` nào lên database đang sử dụng `adaptive_dashboard_db`.
- **Tác động tới dữ liệu cũ:** **Không có tác động phá hủy**. Các giá trị lịch sử (`'GRU4Rec'`, `'SASRec'`, `'RoleAwareSASRec'`) vẫn được giữ trong `CK_Recommendations_ModelName` và được hỗ trợ đọc lại trong `data_cleaner.py`. *(Lưu ý triển khai: trước khi gọi thuật toán `RECENCY_AWARE` trên môi trường PostgreSQL live hiện tại, cần chạy khối `ALTER TABLE "Recommendations" DROP CONSTRAINT IF EXISTS "CK_Recommendations_ModelName"; ALTER TABLE "Recommendations" ADD CONSTRAINT ...` — thao tác này cũng sẽ tự chạy an toàn khi khởi động lại Backend với `AcademicP2Seeder.EnsureSchemaAndSeedAsync`.)*

---

## 8. Vấn đề còn tồn tại

| Mức độ | Mã | Mô tả | Bằng chứng / Ghi chú |
|---|---|---|---|
| **HIGH** | **REM-01** | 8 kịch bản HTTP Integration Test của Nhiệm vụ 2 (`Phase1RbacDataScopeTests`) chưa được chạy thực tế trên một PostgreSQL test DB tách biệt | Cần cấp DB test (ví dụ `adaptive_dashboard_test_db`) và chạy `ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION="..." dotnet test --filter Phase1RbacDataScopeTests` |
| **HIGH** | **REM-02** | Check constraint `CK_Recommendations_ModelName` trên PostgreSQL live chưa được cập nhật trong đợt này (do quy tắc không sửa DB live) | Nếu gọi `RECENCY_AWARE` trước khi cập nhật constraint trên live DB, PostgreSQL sẽ báo lỗi `23514` cho đến khi constraint được mở rộng |
| **MEDIUM** | **REM-03** | Tài liệu nghiên cứu cũ (`README.md`, `docs/research/research-questions.md`, `literature-review.md`, `sequence-model-design.md`, `behavior-data-design.md`) vẫn còn nhắc tới SASRec và định nghĩa D0/D1/D2, A0–A3 cũ | Thuộc nhóm cập nhật tài liệu / Giai đoạn 2, cố tình không sửa để giữ phạm vi Giai đoạn 1 |
| **MEDIUM** | **REM-04** | Các bài test cũ (`AcademicDataP2Tests.cs`, `RecommendationEngineP5Tests.cs`...) vẫn chứa fallback mặc định trỏ vào `adaptive_dashboard_db` và tài khoản demo hiện bị khóa theo P0 | Cần tách hẳn connection string test riêng biệt khi chạy full regression suite |
| **LOW** | **REM-05** | `RoleSubView.tsx` (các mục menu phụ không thuộc 15 Widget) vẫn dùng mảng dữ liệu mẫu tĩnh; Frontend vẫn dùng inline SVG thay vì thư viện `recharts` | Không ảnh hưởng 15 Widget chính; cân nhắc cập nhật tài liệu kiến trúc hoặc chuyển sang Recharts ở giai đoạn sau |

---

## 9. Kết luận nghiệm thu

| Hạng mục | Đánh giá | Căn cứ xác minh |
|---|---|---|
| **Nhiệm vụ 1 (Chuẩn hóa thuật toán & bỏ nhãn SASRec sai)** | **PASS** | Đã loại bỏ toàn bộ alias SASRec giả, chuẩn hóa `RecencyAwareRanking`, giữ nguyên 100% công thức A0–A3 & Recency-aware 7 ngày, giữ tương thích dữ liệu lịch sử; **14/14 unit test PASS**, Backend & Frontend Build PASS. *(Lưu ý áp dụng constraint bổ sung trước khi chạy `RECENCY_AWARE` trên live DB.)* |
| **Nhiệm vụ 2 (Khắc phục RBAC & data-scope STUDENT)** | **PARTIAL** | Đã sửa toàn bộ mã nguồn trên `DashboardController`, `AcademicController`, `StudentImportController`, viết đủ 8 kịch bản test payload JSON + 1 unit test `[Authorize]` **PASS** + Build PASS. Đánh giá **PARTIAL** do 8 integration test đang `SKIPPED` vì chưa có isolated PostgreSQL test DB để xác minh runtime end-to-end. |
| **Nhiệm vụ 3 (Đồng bộ 15 Widget & dữ liệu thật)** | **PASS** | 15/15 widget khớp hoàn toàn Bảng II.2 (`W01`–`W15`), tách riêng `RecommendationCard` khỏi `W15`, loại bỏ toàn bộ mock mặc định ở `W02`, `W03`, `W04`, `W06`, `W12`, `W14` và hard-code `100.0` ở Backend; **1/1 canonical title unit test PASS**, Backend & Frontend Build PASS (`0 errors`). |
| **Đánh giá tổng thể Giai đoạn 1** | **PARTIAL** | Đạt **100% về triển khai mã nguồn, build và unit test thuần (29/29 PASS)**; chỉ còn bước chạy `Phase1RbacDataScopeTests` trên một PostgreSQL test DB tách biệt để chốt **PASS 100%** cho toàn bộ Giai đoạn 1. |

---

## 10. Đề xuất bước tiếp theo (Giai đoạn 2 – KHÔNG triển khai trong lần này)

1. **Xác minh hoàn tất Giai đoạn 1 trên Isolated Test DB:** Tạo database test tách biệt (`adaptive_dashboard_test_db`), chạy `Phase1RbacDataScopeTests` (8/8 kịch bản) và áp dụng constraint `CK_Recommendations_ModelName` không phá hủy khi bảo trì DB.
2. **Hoàn thiện hạ tầng thực nghiệm khoa học:**
   - Mở rộng Unique Index của `ExperimentSurveyResponses` sang `(ExperimentSessionId, EvaluatedCondition)` để nộp khảo sát riêng cho D0, D1, D2 trong cùng 1 phiên.
   - Bổ sung trường phân biệt `PILOT` vs `MAIN` và cờ bật/tắt Explanation cho D2 (kiểm định RQ4/H4).
   - Phân tách rõ cơ chế giao diện D0 vs D1 theo đúng protocol và ghi `recommendationId`/`batchId`/`algorithm` vào `DashboardLayouts.Metadata`.
3. **Hoàn thiện Tracking & Giao diện nghiên cứu (M5 UI & M10):**
   - Bổ sung `AlgorithmVersion` vào `UserInteractions`, cap `DwellTimeMs` bất thường, lọc nhiễu `VIEW` ngắn, sửa dòng 692 `InteractionsController.cs`, bổ sung `RATING 1–5` cho widget.
   - Sửa lỗi nút `Xuất CSV` trên Frontend (`ExperimentModal.tsx`) và xây dựng trang M10 Research Dashboard + tab xem Hồ sơ sở thích (`GET /api/preferences/me`).
4. **Hoàn thiện Pipeline Đánh giá & Thống kê Python (P8.2 & P8.3):**
   - Tách Ground Truth độc lập (tránh circularity với `ImplicitScore`/`ExplicitScore`).
   - Triển khai tính `NDCG@k`, `Precision@k`, `Acceptance Rate`, `Mean ± SD`, `95% CI`, `Effect Size` (Cohen's $d$), kiểm định `Wilcoxon signed-rank` / `Paired t-test` và xuất biểu đồ `matplotlib`.
5. **Đồng bộ tài liệu nghiên cứu:** Cập nhật `README.md`, `docs/research/*`, và bổ sung tài liệu đặc tả Chương 3 thống nhất với [Ke_hoach_NCKH_Adaptive_Dashboard.md](file:///c:/Users/ADMIN/Downloads/Ke_hoach_NCKH_Adaptive_Dashboard.md).
