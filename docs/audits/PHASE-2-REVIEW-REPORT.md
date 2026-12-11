# BÁO CÁO RÀ SOÁT & TRIỂN KHAI PHẠM VI ĐƯỢC DUYỆT – GIAI ĐOẠN 2 (PHASE 2 REVIEW & IMPLEMENTATION REPORT)

- **Dự án:** Adaptive Dashboard Research (`C:\Users\ADMIN\Documents\AdaptiveDashboardResearch`)
- **Tài liệu chuẩn đối chiếu:** [Ke_hoach_NCKH_Adaptive_Dashboard.md](file:///c:/Users/ADMIN/Downloads/Ke_hoach_NCKH_Adaptive_Dashboard.md) & [PHASE-1-IMPLEMENTATION-REPORT.md](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/audits/PHASE-1-IMPLEMENTATION-REPORT.md)
- **Phạm vi đã được người dùng phê duyệt và triển khai trong lượt này:**
  1. **Nhóm D (Frontend bổ sung KHÔNG đụng Dashboard cũ + Backend API hỗ trợ):** Tab M5 (`Hồ sơ sở thích`) & Tab `Lịch sử DB` bên trong `InteractionDrawer` hiện có; màn hình mới `ResearchDashboardView` (M10) dành cho `LEADERSHIP`/`ADMIN`; nâng cấp `GET /api/experiments/metrics` (tổng hợp thật theo `D0/D1/D2`, `PILOT/MAIN`, xuất CSV 3 tập `results`/`surveys`/`feedbacks`); sửa lỗi khởi tạo `PreferenceScore` M5 ở `InteractionsController.cs:692` và bổ sung chuẩn hóa trả về tại `GET /api/preferences/me`.
  2. **Chuẩn hóa ranh giới `D0` vs `D1` (Backend):** `D0` sắp xếp cố định theo `Widget.Code ASC` (khóa cứng) tách biệt rõ với `D1` sắp xếp theo `RolePriorityOrder ASC` (giữ nguyên tương thích các test P3 cũ).
  3. **Cờ `ShowExplanations` (RQ4/H4) & `ExperimentPhase` (`PILOT`/`MAIN`):** Bổ sung 2 cột additive mặc định (`ShowExplanations = true`, `ExperimentPhase = 'MAIN'`) trên `ExperimentSession` và API `POST /api/experiments/sessions`, `GET /api/experiments/sessions/me/survey-status`, `GET /api/experiments/metrics`.
- **Phạm vi CHƯA triển khai (do chưa nằm trong lựa chọn phê duyệt, giữ nguyên 100%):**
  - **Không sửa** `DashboardGrid.tsx`, `ExperimentModal.tsx`, `Header.tsx`, `WidgetRenderer.tsx`, 15 Widgets (`W01`–`W15`), 3 Dashboard chính (`LeadershipDashboard`, `LecturerDashboard`, `StudentDashboard`).
  - **Không sửa** Unique Index 1-1 của `ExperimentSurveyResponses` (Nhóm A), **không thêm** `GET /api/dashboard/layout/history` / `DashboardLayouts.Metadata` (Nhóm E), **không sửa** Python `ai-service/evaluation/` (Nhóm F).
  - **Không chạy** DDL/migration hay integration test lên PostgreSQL live `adaptive_dashboard_db`, **không commit/push** Git.

---

## 1. Tổng quan trạng thái Phase 2

| Hạng mục Phase 2 | Trạng thái trước triển khai | Trạng thái sau lượt được duyệt | Ghi chú |
|---|---|---|---|
| **Experiment Infrastructure** | PARTIAL | **PARTIAL** | Đã thêm `ExperimentPhase` (`PILOT`/`MAIN`) và `ShowExplanations` (RQ4/H4); vẫn còn `ConditionSequenceIndex` & `completedTasks` trong `ExperimentModal` (Nhóm B/C chưa duyệt) |
| **D0 / D1 / D2** | PARTIAL | **PARTIAL** | Đã tách thứ tự Backend `D0` (`Widget.Code ASC`) vs `D1` (`RolePriorityOrder ASC`) + Unit Test PASS; vẫn còn `DashboardGrid.tsx:877` hiện `<RecommendationCard />` ở D1 (thuộc Nhóm C chưa duyệt) |
| **Pilot Study & Main Study** | FAIL | **PARTIAL** | Đã thêm `ExperimentPhase` (`PILOT`/`MAIN`) vào Entity, `ApplicationDbContext`, additive DDL `AcademicP2Seeder`, `POST /api/experiments/sessions`, `GET /api/experiments/metrics?phase=`, và bộ lọc trên M10 UI; chưa đồng bộ Python P8.1 (Nhóm F) và `ExperimentModal` (Nhóm C) |
| **Survey & Đánh giá trải nghiệm** | PARTIAL | **PARTIAL** | Đã thêm cờ `ShowExplanations` cho RQ4/H4 và hỗ trợ xuất CSV đầy đủ 10 câu SUS + 6 chiều NASA-TLX + 5 câu Trust; chưa đổi Unique Index `(ExperimentSessionId, EvaluatedCondition)` (Nhóm A) |
| **M5 – Preference Management** | PARTIAL | **PASS (BE + Drawer UI)** | Đã sửa lỗi khởi tạo `PreferenceScore` lần đầu (`InteractionsController.ComputeCombinedPreferenceScore`), trả đầy đủ các widget của vai trò kèm `R, I, E` chuẩn hóa ở `GET /api/preferences/me`, và bổ sung tab **Sở thích (M5)** + nút đặt lại ngay trong `InteractionDrawer.tsx` |
| **M10 – Research Dashboard** | FAIL | **PASS (BE + M10 View)** | Đã nâng cấp `GET /api/experiments/metrics` tổng hợp 100% số liệu thật (ẩn danh `ParticipantCode`, không lộ PII), hỗ trợ xuất CSV 3 tập (`results`, `surveys`, `feedbacks`) có RFC-4180 escaping, và tạo màn hình `ResearchDashboardView.tsx` cho `LEADERSHIP`/`ADMIN` *(chú ý: nút Xuất CSV cũ bên trong `ExperimentModal.tsx` thuộc Nhóm C nên chưa đụng)* |
| **Widget History** | PARTIAL | **PARTIAL** | Đã bổ sung tab **Lịch sử DB** trong `InteractionDrawer.tsx` gọi `GET /api/interactions/me` (lọc theo hành vi từ PostgreSQL); chưa thêm `GET /api/dashboard/layout/history` & `AlgorithmVersion` (Nhóm E/A) |

---

## 2. Danh sách chi tiết các file đã sửa / thêm mới (Đúng phạm vi được duyệt)

| File | Loại | Thay đổi cụ thể | Ảnh hưởng FE cũ |
|---|---|---|---|
| [DomainConstants.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Models/DomainConstants.cs) | Sửa | Thêm `ExperimentPhases` (`PILOT`, `MAIN`) | Không |
| [ExperimentEntities.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs) | Sửa | Thêm `ExperimentPhase = "MAIN"` và `ShowExplanations = true` trên `ExperimentSession` | Không |
| [ApplicationDbContext.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs) | Sửa | Cấu hình `ExperimentPhase` (`CK_ExperimentSessions_ExperimentPhase`), `ShowExplanations` (default `true`) | Không |
| [AcademicP2Seeder.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs) | Sửa | Thêm DDL additive `ADD COLUMN IF NOT EXISTS` cho `ExperimentPhase` và `ShowExplanations` *(chưa chạy lên DB live)* | Không |
| [DashboardController.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs) | Sửa | Thêm `OrderWidgetsForMode`: `D0` sắp xếp cố định `Widget.Code ASC`, `D1`/`D2` sắp theo `RolePriorityOrder ASC` | Không phá vỡ layout/API contract |
| [InteractionsController.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs) | Sửa | Tách hàm thuần `ComputeCombinedPreferenceScore` và sửa lỗi dòng 692 khởi tạo `PreferenceScore` cho nhất quán `0.5*I + 0.5*E` (`E=0.5` trung lập) | Không |
| [PreferencesController.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs) | Sửa | Trả đầy đủ danh sách widget hợp lệ của vai trò (kèm `roleScore`, `implicitScoreNormalized`, `explicitScoreNormalized`), hỗ trợ `ADMIN -> LeadershipRoleId` | Additive, tương thích ngược 100% |
| [ExperimentsController.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs) | Sửa | Hỗ trợ `ExperimentPhase`, `ShowExplanations`, `EscapeCsv`, và nâng cấp `GET /api/experiments/metrics?format=json\|csv&phase=PILOT\|MAIN&dataset=results\|surveys\|feedbacks` kèm object `summary` dữ liệu thật ẩn danh | Additive, tương thích ngược 100% |
| [dtos.ts](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/types/dtos.ts), [interactionService.ts](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/interactionService.ts), [experimentService.ts](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/experimentService.ts) | Sửa | Bổ sung DTO và hàm gọi `getMyInteractions`, `getMetrics`, `downloadMetricsCsv` (dùng `getInMemoryAuthToken()` + `VITE_API_BASE_URL` + `credentials: 'include'`) | Không |
| [InteractionDrawer.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/modals/InteractionDrawer.tsx) | Sửa | Giữ nguyên tab `Phiên` hiện có; bổ sung 2 tab bên trong drawer: `Lịch sử DB` (`GET /api/interactions/me`) và `Sở thích (M5)` (`GET /api/preferences/me` + nút `Đặt lại`) | Không đụng Dashboard chính, giữ nguyên vị trí/kiểu mở drawer |
| [ResearchDashboardView.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/ResearchDashboardView.tsx) | **Thêm mới** | Màn hình M10 Research Dashboard chỉ đọc cho `LEADERSHIP`/`ADMIN`: lọc `Pilot/Main`, KPI ẩn danh, bảng so sánh `D0/D1/D2`, thống kê thuật toán & widget, 3 nút xuất CSV (`results`/`surveys`/`feedbacks`) | View mới độc lập hoàn toàn |
| [Sidebar.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/Sidebar.tsx), [App.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/App.tsx) | Sửa | Thêm đúng 1 mục menu `'Nghiên cứu (M10)'` trong nhánh `LEADERSHIP` (áp dụng cho `LEADERSHIP` & `ADMIN`) và route tới `<ResearchDashboardView />` | Giữ nguyên 100% các menu, màu sắc, Dashboard & Widget cũ |
| [Phase2UnitTests.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/Phase2UnitTests.cs) | **Thêm mới** | 4 unit test thuần không dùng DB kiểm chứng `OrderWidgetsForMode` (D0 vs D1), mặc định `ExperimentSession` (`ShowExplanations`/`ExperimentPhase`), `ComputeCombinedPreferenceScore` (M5), và `EscapeCsv` (M10) | Không |

---

## 3. Ảnh hưởng tới Backend, Frontend, Database & Phương án Rollback

- **Ảnh hưởng Backend:** Toàn bộ thay đổi API (`StartSession`, `GetMySurveyStatus`, `GetMyPreferences`, `GetMetrics`) đều là **additive** (chỉ bổ sung trường/query tùy chọn), giữ nguyên 100% tương thích ngược với các client & test cũ.
- **Ảnh hưởng Frontend:**
  - **Không chạm** `DashboardGrid`, `WidgetRenderer`, 15 Widgets, `LeadershipDashboard`, `LecturerDashboard`, `StudentDashboard`, `Header`, `ExperimentModal`.
  - **Giới hạn kiểm thử UI cần nêu rõ:** Trong lượt này mới xác minh biên dịch TypeScript strict (`tsc -b`) và đóng gói production (`vite build`) thành công (`0 errors`), **chưa chạy kiểm tra trực tiếp trên trình duyệt live** (do không khởi chạy server kết nối live PostgreSQL). Cần kiểm tra trực quan giao diện `InteractionDrawer` (3 tab) và `ResearchDashboardView` (M10) trên trình duyệt thật ở bước tiếp theo.
- **Ảnh hưởng Database:**
  - Chỉ bổ sung 2 cột additive (`ExperimentPhase`, `ShowExplanations`) vào `ApplicationDbContext.cs` và khối SQL idempotent `AcademicP2Seeder.cs`.
  - **Chưa chạy lên PostgreSQL live `adaptive_dashboard_db`** (không mất dữ liệu, không sửa bản ghi cũ). Lưu ý trước khi gọi `POST /api/experiments/sessions` hoặc `GET /api/experiments/metrics` trên môi trường PostgreSQL live, cần để Backend chạy bước `AcademicP2Seeder.EnsureSchemaAndSeedAsync` (hoặc thực thi 2 câu `ALTER TABLE "ExperimentSessions" ADD COLUMN IF NOT EXISTS ...`) để tránh lỗi thiếu cột `42703`.
- **Phương án Rollback:** Tất cả thay đổi hiện chưa commit trên Git; có thể hoàn nguyên an toàn từng file bằng `git checkout -- <file>` và xóa 2 file mới (`ResearchDashboardView.tsx`, `Phase2UnitTests.cs`) mà không ảnh hưởng dữ liệu lịch sử.

---

## 4. Kết quả Kiểm thử

| Hạng mục | Lệnh thực thi | Kết quả | Chi tiết |
|---|---|---|---|
| **Backend Build** | `dotnet build backend\AdaptiveDashboard.sln --no-restore -m:1 -nr:false -p:UseSharedCompilation=false` | **PASS** | `0 Error(s)` |
| **Frontend Build** | `npm --prefix frontend run build` (`tsc -b && vite build`) | **PASS** | `0 Error(s)` (`2231 modules transformed`) |
| **Phase 2 Unit Tests** | `Phase2UnitTests` (DB-free) | **PASS** | **4 PASS / 0 FAIL** |
| **Phase 1 & Security Regression Unit Tests** | `Phase1UnitTests` + `RealAccountAndSecurityUnitTests` (DB-free) | **PASS** | **29 PASS / 0 FAIL** (16 + 13) |
| **Tổng Unit Test đã chạy** | `dotnet test ... --no-build` | **PASS** | **33 PASS / 0 FAIL / 8 SKIPPED** (`Phase1RbacDataScopeTests` bỏ qua an toàn để bảo vệ DB live) |
| **Kiểm thử trình duyệt trực tiếp (UI/Responsive)** | *(Chưa thực thi)* | **UNVERIFIED** | Cần chạy kiểm tra trực quan khi khởi chạy stack trên môi trường có DB đã cập nhật 2 cột additive |

---

## 5. Các hạng mục Phase 2 còn lại (Chưa triển khai – chờ bạn quyết định ở lượt sau)

1. **Nhóm A (Unique Index Survey):** Đổi `IX_ExperimentSurveyResponses_ExperimentSessionId` sang `(ExperimentSessionId, EvaluatedCondition)` & `ICollection<ExperimentSurveyResponse>` để 1 phiên nộp được riêng 3 khảo sát `D0`, `D1`, `D2` + sửa `ConditionSequenceIndex` theo `ConditionOrder`.
2. **Nhóm C (Sửa tối thiểu FE `DashboardGrid` & `ExperimentModal`):** Đổi điều kiện `<RecommendationCard />` sang `dashboardMode === 'D2'` (tránh D1 lộ gợi ý D2), sửa nút `Xuất CSV` trong `ExperimentModal.tsx:404-407`, khôi phục `completedTasks` khi F5 và đếm `clickCount` thực.
3. **Nhóm E (Widget/Layout History Backend):** Thêm `GET /api/dashboard/layout/history`, ghi `recommendationId`/`batchId`/`algorithm` vào `DashboardLayouts.Metadata`, bổ sung `AlgorithmVersion` trên `UserInteractions`.
4. **Nhóm F (Đồng bộ Python P8.1):** Cập nhật `data_extractor.py`, `data_cleaner.py`, `data_validator.py` đọc `ExperimentPhase` và hỗ trợ nhiều khảo sát/phiên.
