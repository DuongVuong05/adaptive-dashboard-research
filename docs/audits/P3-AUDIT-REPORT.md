# BÁO CÁO KIỂM TRA HIỆN TRẠNG GIAI ĐOẠN A (P3 AUDIT REPORT)
## WIDGET CATALOG & ROLE-BASED DASHBOARD (D0 / D1)
**Dự án:** Adaptive Dashboard Research  
**Đường dẫn:** `C:\Users\ADMIN\Documents\AdaptiveDashboardResearch`  
**Thời điểm Audit:** Giai đoạn P3 (sau khi hoàn tất P0, P1, P2)

---

## 1. TỔNG QUAN HIỆN TRẠNG MÃ NGUỒN THỰC TẾ

Qua kiểm tra trực tiếp mã nguồn Backend (`ASP.NET Core .NET 10.0`), Database (`PostgreSQL 16`) và Frontend (`React 19.0.0 + TypeScript 5.7.2 + Vite 6.0.1`), hiện trạng thực tế của các thành phần P3 như sau:

### 1.1. Những thành phần đã hoàn thành
1. **Database & Seeding (`W01`–`W15` & 19 `WidgetRolePermissions`)**:
   - Bảng `Widgets` trong [`ApplicationDbContext.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs#L124-L144) và [`DatabaseSeeder.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Seeding/DatabaseSeeder.cs#L147-L198) đã khởi tạo đủ **15 widgets (`W01`–`W15`)** và **19 bản ghi phân quyền `WidgetRolePermissions`**:
     - `LEADERSHIP` (6 widgets): `W01` (bắt buộc), `W02` (bắt buộc), `W03`, `W04`, `W14` (bắt buộc), `W15`.
     - `LECTURER` (7 widgets): `W05` (bắt buộc), `W06`, `W07`, `W08` (bắt buộc), `W09` (bắt buộc), `W14` (bắt buộc), `W15`.
     - `STUDENT` (6 widgets): `W10` (bắt buộc), `W11` (bắt buộc), `W12`, `W13` (bắt buộc), `W14` (bắt buộc), `W15`.
2. **Schema Lưu trữ Layout (`DashboardLayouts` & `DashboardLayoutItems`)**:
   - Đã có bảng `DashboardLayouts` (hỗ trợ `UserId`, `RoleId`, `DashboardMode` (`D0`/`D1`/`D2`), `VersionNumber`, `ParentLayoutId`, `IsActive`, `TriggerSource`, `GridColumns = 12`) kèm Filtered Unique Index `IX_DashboardLayouts_ActiveUnique` đảm bảo mỗi `(UserId, RoleId, DashboardMode)` chỉ có tối đa 1 layout đang active.
   - Đã có bảng `DashboardLayoutItems` lưu tọa độ và kích thước từng widget (`WidgetId`, `PositionX`, `PositionY`, `Width`, `Height`, `DisplayOrder`, `IsVisible`, `IsPinned`).
3. **Dữ liệu học vụ thực tế cho W01–W15 (từ P2)**:
   - Đã có đầy đủ dữ liệu PostgreSQL cho lớp `CNTT K23M` (6 sinh viên, trong đó Dương Văn Vương `DTC245200671` đứng hạng #1 với GPA `3.88/4.00` – `9.30/10.00`), 5 học phần `IT001`–`IT005`, 10 bài tập, 30 đăng ký học phần, 6 buổi lịch học từ Thứ 2 (`T2`) đến Thứ 6 (`T6`), và 3 thông báo học vụ.

---

### 1.2. Những thành phần còn thiếu hoặc chưa đồng bộ (Gaps Found)

| STT | Hạng mục | Hiện trạng phát hiện trong mã nguồn | Giải pháp khắc phục trong P3 |
|---:|---|---|---|
| 1 | **Thư viện Grid Layout động** | [`frontend/package.json`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/package.json) mới chỉ cài `react`, `react-dom`, `lucide-react`, `clsx`. Chưa cài `react-grid-layout`. Các trang dashboard đang dùng CSS Grid tĩnh (`.dashboard-grid`). | Cài đặt `react-grid-layout` và `@types/react-grid-layout` tương thích với React 19; xây dựng hạ tầng dùng chung `DashboardGrid.tsx` và `WidgetRenderer.tsx`. |
| 2 | **Lệch đường dẫn API giữa Frontend Services và Backend Controllers** | - [`layoutService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/layoutService.ts) gọi `/layouts`, trong khi [`DashboardController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs) định nghĩa `/api/dashboard/layout`.<br>- [`widgetService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/widgetService.ts) gọi `/widgets`, trong khi Backend là `/api/dashboard/widgets`.<br>- [`interactionService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/interactionService.ts) gọi `POST /interactions`, trong khi [`InteractionsController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs) chỉ gắn `[HttpPost("events")]`. | Đồng bộ `layoutService.ts` (`/dashboard/layout`), `widgetService.ts` (`/dashboard/widgets`), và hỗ trợ cả `[HttpPost]` lẫn `[HttpPost("events")]` trên `InteractionsController`. |
| 3 | **Ràng buộc `CK_DashboardLayoutItems_DisplayOrder` và `IX_DashboardLayouts_ActiveUnique` khi Lưu Layout** | - Bảng `DashboardLayoutItems` có Check Constraint `"DisplayOrder" >= 1`, nhưng Frontend [`DashboardContext.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L245) truyền `displayOrder: idx` (bắt đầu từ `0`).<br>- Khi lưu phiên bản layout mới hoặc Undo, cần `SaveChangesAsync` bước hủy `IsActive = false` trước khi insert bản ghi mới `IsActive = true` để không xung đột Filtered Unique Index `IX_DashboardLayouts_ActiveUnique`. | Chuẩn hóa `DisplayOrder = Math.Max(1, item.DisplayOrder)` tại Backend & Frontend; tách bước cập nhật `IsActive = false` trong transaction an toàn tại `SaveLayout` và `UndoLayout`. |
| 4 | **Enforce bất biến cho chế độ D0 (Fixed Baseline)** | Hiện tại `GET /api/dashboard/layout?mode=D0` vẫn lưu bản ghi vào `DashboardLayouts`. Cần đảm bảo `D0` luôn trả về cấu hình baseline cố định (`isLocked = true`, `isDraggable = false`, `isResizable = false`), không bị ghi đè bởi `D1`/`D2`. | Cố định thuật toán sinh tọa độ baseline cho `D0`, trả cờ `isLocked: true`, chặn mọi thao tác kéo thả/resize trên UI ở chế độ `D0` và từ chối `PUT /api/dashboard/layout` khi `mode == "D0"` với `400 BadRequest`. |
| 5 | **Tích hợp sự kiện `MOVE` & `RESIZE` với P4** | `InteractionsController.UpdatePreferenceScoreAsync` đã có `"MOVE" => 1.0` nhưng chưa có nhánh `"RESIZE" => 1.0` và chưa nhận `dashboardMode` động từ request. | Bổ sung `DashboardMode` vào `LogEventRequest`, thêm trọng số `"RESIZE" => 1.0`, và chỉ bắn sự kiện `MOVE`/`RESIZE` trong `onDragStop`/`onResizeStop` khi tọa độ `(x, y)` hoặc kích thước `(w, h)` thực sự thay đổi. |

---

## 2. DANH SÁCH FILE CẦN THÊM / SỬA

### 2.1. Backend
1. **Sửa:** [`backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs)
   - Bổ sung `GET /api/dashboard/widgets/catalog` (và hỗ trợ `ADMIN` xem đủ 15 widgets tại `GET /api/dashboard/widgets`) với đầy đủ metadata (`widgetId`, `widgetCode`, `widgetName`, `description`, `category`, `defaultWidth`, `defaultHeight`, `minWidth`, `minHeight`, `supportedRoles`, `isActive`, `isMandatoryForRole`).
   - Hoàn thiện `GET /api/dashboard/layout?mode={D0|D1|D2}`, `PUT /api/dashboard/layout`, `POST /api/dashboard/layout/undo`, `POST /api/dashboard/reset`.
2. **Sửa:** [`backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs)
   - Hỗ trợ `[HttpPost]` và `[HttpPost("events")]`, ghi nhận đúng `DashboardMode` (`D0`/`D1`/`D2`) và cập nhật điểm ưu tiên cho cả `MOVE` và `RESIZE`.

### 2.2. Frontend
3. **Sửa:** [`frontend/package.json`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/package.json) — Cài đặt `react-grid-layout` và `@types/react-grid-layout`.
4. **Sửa:** [`frontend/src/api/types/dtos.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/types/dtos.ts), [`frontend/src/api/services/widgetService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/widgetService.ts), [`frontend/src/api/services/layoutService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/layoutService.ts), [`frontend/src/api/services/interactionService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/interactionService.ts).
5. **Sửa:** [`frontend/src/context/DashboardContext.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx) — Tải danh mục widget và layout thực tế từ API Backend (`GET /api/dashboard/widgets`, `GET /api/dashboard/layout?mode=...`), quản lý trạng thái `layoutItems`, `layoutVersion`, `updateGridLayout`, `saveCurrentLayout`, `undoLayout`, `resetLayout`.
6. **Thêm mới:** [`frontend/src/components/grid/WidgetRenderer.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/WidgetRenderer.tsx) — Render động nội dung thực tế từ PostgreSQL cho toàn bộ 15 widgets `W01`–`W15` theo mã `widgetCode`.
7. **Thêm mới:** [`frontend/src/components/grid/DashboardGrid.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx) — Component Grid dùng chung tích hợp `react-grid-layout`, hỗ trợ kéo thả (`MOVE`), thay đổi kích thước (`RESIZE`), khóa cố định ở chế độ `D0`, thanh công cụ lưu/hoàn tác/khôi phục layout, và responsive breakpoints.
8. **Sửa:** [`frontend/src/views/LeadershipDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx), [`frontend/src/views/LecturerDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx), [`frontend/src/views/StudentDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/StudentDashboard.tsx) — Sử dụng `DashboardGrid` dùng chung kết hợp dữ liệu học vụ P2.

### 2.3. Kiểm thử tự động
9. **Thêm mới:** [`backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs) — Bộ 18 test P3 kiểm chứng toàn diện Catalog, RBAC, D0/D1, Drag/Resize persistence, User isolation, P4 MOVE/RESIZE tracking và P6 Undo.

---

## 3. ĐÁNH GIÁ RỦI RO TƯƠNG THÍCH & KẾ HOẠCH TRIỂN KHAI

- **Tương thích P0/P1/P2**: Không thay đổi bất kỳ bảng hay dữ liệu nào của P0, P1, P2. Toàn bộ 44 bài test P0–P2 hiện có được giữ nguyên và chạy kiểm thử hồi quy.
- **Tương thích P4 (Behavior Tracking)**: Sử dụng duy nhất hàm `logInteraction` trong `DashboardContext`, chỉ kích hoạt khi kết thúc thao tác (`onDragStop`, `onResizeStop`) và tọa độ/kích thước thực sự thay đổi.
- **Tương thích P6 (Adaptive Layout & Undo)**: Lưu layout qua `PUT /api/dashboard/layout` giữ nguyên cơ chế đánh số phiên bản (`VersionNumber + 1`) và liên kết `ParentLayoutId`, đảm bảo `POST /api/dashboard/layout/undo` hoạt động chính xác.
