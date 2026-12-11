# PHASE 3.8D – BÁO CÁO TRIỂN KHAI KHẮC PHỤC GAP-03 (W12 / W13 / W15 WIDGET METADATA)

**Dự án:** AdaptiveDashboardResearch  
**Thời điểm hoàn tất:** 2026-12-09 (07:25 UTC+7)  
**Trạng thái GAP-03:** **`PASS` (trên Source Code + Test DB cô lập `adaptive_dashboard_test_isolated`)** • *(Live DB `adaptive_dashboard_db` chưa chạm theo quy tắc an toàn — sẽ đồng bộ ở giai đoạn Migration Live DB được phê duyệt riêng).*

---

## 1. NHỮNG FILE SOURCE ĐÃ SỬA (2 FILE BACKEND – TỐI THIỂU TUYỆT ĐỐI)

1. **`backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs`** (dòng 759, 760, 762 trong `normalizeWidgetsSql`)
   - **Lý do sửa:** Khắc phục lỗi Seeder ghi đè sai `Name` và `Description` của `W12`, `W13`, `W15` (`Lịch học trong tuần`, `Gợi ý học tập cá nhân hóa`, `Hoạt động gần đây`) thành đúng metadata chuẩn đã được người dùng phê duyệt. Không chạm `W01–W11`, `W14`, `WidgetId`, `WidgetRolePermissions` hay bất kỳ logic seed học thuật nào khác.
2. **`backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs`** (dòng 678 trong `UndoLayout`)
   - **Lý do sửa:** Thay `title = i.Widget?.Name ?? string.Empty` bằng `title = CleanWidgetTitle(i.Widget?.Code, i.Widget?.Name)` để nhất quán hoàn toàn với `GetWidgetCatalog`, `GetWidgets` và `GetLayout` mà không thay đổi JSON contract hay logic khôi phục layout.

---

## 2. FILE TEST ĐÃ TẠO MỚI (1 FILE – 0 XÓA TEST CŨ)

- **`backend/AdaptiveDashboard.Tests/Gap03WidgetMetadataTests.cs`** (2 integration tests dùng `IsolatedTestDbFact` + `TestInfrastructureFixtureHelper.AssertTargetingIsolatedTestDatabase`):
  1. `Gap03_D1_D2_SeederProducesExactMetadata_AndIsIdempotent_WithoutAffectingOtherWidgets`: Chạy lặp lại `AcademicP2Seeder.EnsureSchemaAndSeedAsync` trên `adaptive_dashboard_test_isolated`, xác minh `W12/W13/W15` khớp 100% Title & Description chuẩn, đủ 15/15 active widgets không trùng `Code`, và `W01–W11`, `W14` không đổi 1 ký tự.
  2. `Gap03_D3_D4_CatalogWidgetsAndUndoLayout_ReturnConsistentCanonicalMetadata_AndPreserveRbac`: Xác minh `GET /api/dashboard/widgets/catalog`, `GET /api/dashboard/widgets` (RBAC Student chỉ thấy `W10–W15`) và chu trình `PUT /api/dashboard/layout` → `POST /api/dashboard/layout/undo?mode=D2` trả về đồng nhất `title`, `widgetName` và `description` chuẩn cho `W12`, `W13`, `W15`.

---

## 3. METADATA TRƯỚC VÀ SAU TRÊN `adaptive_dashboard_test_isolated` (`127.0.0.1:5443`)

| Code | Trước Phase 3.8D (DB Drift) | Sau Phase 3.8D (Đã xác minh `SELECT` & API) |
|---|---|---|
| **W12** | `Name`: `Lịch học trong tuần` / `Desc`: `Thời khóa biểu học tập các môn học đã đăng ký trong tuần.` | **`Name`: `Tiến độ học tập cá nhân`** / **`Desc`: `Tiến độ tích lũy tín chỉ, tiến độ chuẩn đầu ra và đồ thị GPA qua các kỳ.`** |
| **W13** | `Name`: `Gợi ý học tập cá nhân hóa` / `Desc`: `Gợi ý tài liệu, khóa học bổ trợ và lịch cố vấn học tập thích ứng.` | **`Name`: `Lịch học`** / **`Desc`: `Thời khóa biểu các lớp học phần, phòng học và thông báo đổi lịch trong ngày.`** |
| **W15** | `Name`: `Hoạt động gần đây` / `Desc`: `Nhật ký các thao tác và hoạt động học vụ mới nhất.` | **`Name`: `Công việc ưu tiên`** / **`Desc`: `Danh sách tác vụ cần xử lý ngay theo vai trò (duyệt điểm, nộp bài, xem lịch).`** |

---

## 4. KẾT QUẢ BUILD, UNIT TESTS, INTEGRATION TESTS & API

- **Backend Build (`dotnet build backend\AdaptiveDashboard.sln --no-restore -m:1 -nr:false -p:UseSharedCompilation=false`):** **PASS** — `0 Error(s)` (9 cảnh báo có sẵn từ trước, 0 cảnh báo mới, `5.86s`).
- **Toàn bộ Regression Suite trên `adaptive_dashboard_test_isolated` (`127.0.0.1:5443`):**
  - **Tổng số tests:** **65**
  - **Passed:** **65**
  - **Failed:** **0**
  - **Skipped:** **0**
  - **Thời gian:** `44.05s`
  - Chi tiết theo nhóm:
    - **Unit Tests (34/34 PASS):** `Phase1UnitTests` (16/16), `Phase2UnitTests` (4/4), `RealAccountAndSecurityUnitTests` (13/13), `ExperimentEvaluationP7Tests.Test01` (1/1).
    - **Integration & API Tests (31/31 PASS):** `Gap03WidgetMetadataTests` (**2/2 PASS** — catalog, widgets, UndoLayout, seeder idempotency, RBAC), `Phase2GroupATests` (16/16 PASS), `Phase1RbacDataScopeTests` (8/8 PASS), `ExperimentEvaluationP7Tests` Test02–06 (5/5 PASS).

---

## 5. XÁC NHẬN KHÔNG ẢNH HƯỞNG NGOÀI PHẠM VI

- **15 widgets `W01–W15`:** Đủ `15/15` active, 0 trùng `Code`, `W01–W11` và `W14` giữ nguyên 100% (`Gap03_D1_D2` PASS).
- **RBAC (`LEADERSHIP`, `LECTURER`, `STUDENT`, `ADMIN`):** Không thay đổi (`Phase1RbacDataScopeTests` 8/8 PASS + `Gap03_D3_D4` xác nhận Student chỉ thấy `W10–W15`).
- **Save / Undo & `D0/D1/D2`:** Không bị ảnh hưởng (`Gap03_D3_D4` Save → Undo PASS; `Phase2GroupATests` & `Phase2UnitTests` PASS).
- **Dữ liệu nghiên cứu trên `adaptive_dashboard_test_isolated`:** Đối chiếu `SELECT COUNT(*)` trước và sau kiểm thử xác nhận `UserInteractions = 60` (không đổi), `UserPreferences = 3` (không đổi), 0 bản ghi bị mất trên `ExperimentSessions`/`ExperimentResults`/`ExperimentSurveyResponses`.

---

## 6. NHỮNG VẤN ĐỀ CÒN TỒN TẠI (NGOÀI PHẠM VI PHASE 3.8D)

1. **Live DB `adaptive_dashboard_db`:** Chưa được kiểm tra hay đồng bộ metadata `W12/W13/W15` theo đúng giới hạn an toàn của Phase 3.8D (sẽ xử lý cùng kế hoạch backup + migration Live DB khi được phê duyệt riêng).
2. **`frontend/src/mock/data.ts:33-36`:** Giữ nguyên không sửa (vì cấm sửa frontend ở Phase 3.8D; thực tế UI nhận metadata từ Backend API).

---

## 7. ĐÁNH GIÁ GAP-03 & XÁC NHẬN AN TOÀN CUỐI CÙNG

- **Đánh giá GAP-03 (Code + Test DB cô lập + Regression 65/65):** **`PASS`** *(Live DB: `NOT VERIFIED` theo giới hạn an toàn)*.
- **Số file source đã sửa:** **2** (`AcademicP2Seeder.cs`, `DashboardController.cs`).
- **Số file test đã tạo/sửa:** **1** (`Gap03WidgetMetadataTests.cs`, tạo mới; 0 xóa test cũ).
- **Có sửa frontend không?** **KHÔNG.**
- **Có tạo migration không?** **KHÔNG.**
- **Có chạy migration không?** **KHÔNG.**
- **Có kết nối Live DB không?** **KHÔNG.**
- **Có thay đổi `.env` / secrets không?** **KHÔNG.**
- **Có thao tác Git không?** **KHÔNG.**
- **Có thay đổi dữ liệu nghiên cứu không?** **KHÔNG.**

**Kết thúc Phase 3.8D — DỪNG triển khai và CHỜ PHÊ DUYỆT bước tiếp theo.**
