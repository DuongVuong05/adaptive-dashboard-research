# BÁO CÁO TRIỂN KHAI P3 – WIDGET CATALOG & ROLE-BASED DASHBOARD (D0 / D1)
## Dự án: Adaptive Dashboard Research
**Đường dẫn dự án:** `C:\Users\ADMIN\Documents\AdaptiveDashboardResearch`  
**Cơ sở dữ liệu:** PostgreSQL 16 (`adaptive_dashboard_db`)  
**Backend:** ASP.NET Core (.NET 10.0), Entity Framework Core, JWT + HttpOnly Cookie RBAC  
**Frontend:** React 19.0.0 + TypeScript 5.7.2 + Vite 6.0.1 + `react-grid-layout`  

---

## 1. KẾT QUẢ AUDIT TRƯỚC TRIỂN KHAI (GIAI ĐOẠN A)

Toàn bộ kết quả kiểm tra hiện trạng trước khi sửa code được lưu tại [`P3-AUDIT-REPORT.md`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/P3-AUDIT-REPORT.md). Các phát hiện và xử lý cốt lõi gồm:
1. **Đồng bộ Endpoint giữa Frontend và Backend**:
   - Chuẩn hóa [`layoutService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/layoutService.ts) gọi đúng `/api/dashboard/layout`, `/api/dashboard/layout/undo`, `/api/dashboard/reset`.
   - Chuẩn hóa [`widgetService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/widgetService.ts) gọi đúng `/api/dashboard/widgets` và `/api/dashboard/widgets/catalog`.
   - Chuẩn hóa [`interactionService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/interactionService.ts) và [`InteractionsController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs) hỗ trợ cả `POST /api/interactions` và `POST /api/interactions/events`.
2. **Bảo toàn Ràng buộc PostgreSQL khi Lưu/Hoàn tác Layout**:
   - Đảm bảo `DisplayOrder >= 1` (thỏa mãn `CK_DashboardLayoutItems_DisplayOrder`).
   - Hủy kích hoạt (`IsActive = false`) phiên bản layout cũ và `SaveChangesAsync()` trước khi thêm phiên bản mới (`IsActive = true`), tuân thủ tuyệt đối Filtered Unique Index `IX_DashboardLayouts_ActiveUnique` trên `(UserId, RoleId, DashboardMode)`.

---

## 2. DEPENDENCY ĐÃ CÀI ĐẶT & PHIÊN BẢN

Đã kiểm tra tương thích với `react@19.0.0`, `react-dom@19.0.0`, `typescript@5.7.2` và cài đặt tối thiểu, không nâng cấp tràn lan các thư viện khác:
- `react-grid-layout`: `1.5.0`
- `@types/react-grid-layout`: `1.3.5`

---

## 3. DANH SÁCH FILE ĐÃ THÊM / SỬA

### 3.1. Backend (`.NET 10.0`)
1. **Sửa:** [`backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs)
   - Bổ sung `GET /api/dashboard/widgets/catalog` trả về đủ 15 widgets `W01`–`W15` kèm metadata đầy đủ (`widgetId`, `widgetCode`, `widgetName`, `description`, `category`, `defaultWidth`, `defaultHeight`, `minWidth`, `minHeight`, `supportedRoles`, `isActive`, `isMandatoryForRole`).
   - Hoàn thiện `GET /api/dashboard/widgets` lọc nghiêm ngặt theo vai trò đã xác thực (`LEADERSHIP`: 6 widgets, `LECTURER`: 7 widgets, `STUDENT`: 6 widgets, `ADMIN`: 15 widgets).
   - Hoàn thiện `GET /api/dashboard/layout?mode={D0|D1|D2}`, `PUT /api/dashboard/layout`, `POST /api/dashboard/layout/undo`, `POST /api/dashboard/reset`.
2. **Sửa:** [`backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs)
   - Ghi nhận sự kiện `MOVE` và `RESIZE` kèm `DashboardMode` (`D0`/`D1`/`D2`) và cập nhật điểm ưu tiên `UserPreferences`.

### 3.2. Frontend (`React + TypeScript`)
3. **Sửa:** [`frontend/package.json`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/package.json) — Thêm `react-grid-layout` và `@types/react-grid-layout`.
4. **Sửa:** [`frontend/src/types/index.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/types/index.ts) & [`frontend/src/api/types/dtos.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/types/dtos.ts) — Bổ sung kiểu dữ liệu tọa độ grid (`posX`, `posY`, `width`, `height`, `minWidth`, `minHeight`, `isLocked`, `canUndo`).
5. **Sửa:** [`frontend/src/api/services/layoutService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/layoutService.ts), [`frontend/src/api/services/widgetService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/widgetService.ts), [`frontend/src/api/services/interactionService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/interactionService.ts).
6. **Sửa:** [`frontend/src/context/DashboardContext.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx) — Quản lý đồng bộ layout từ API, trạng thái `layoutVersion`, `canUndoLayout`, `isLayoutLocked`, `updateGridLayout`, `saveCurrentLayout`, `undoLayout`, `resetLayout`.
7. **Thêm mới:** [`frontend/src/components/grid/WidgetRenderer.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/WidgetRenderer.tsx) — Component dùng chung render dữ liệu PostgreSQL thật cho từng widget `W01`–`W15`.
8. **Thêm mới:** [`frontend/src/components/grid/DashboardGrid.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx) — Component Grid 12 cột dùng chung tích hợp `ResponsiveGridLayout` (`react-grid-layout`), hỗ trợ kéo thả (`MOVE`), đổi kích thước (`RESIZE`), khóa cố định ở chế độ `D0`, ghim (`PIN`), ẩn/hiện widget không bắt buộc (`HIDE`/`SHOW`), lưu/hoàn tác/khôi phục mặc định.
9. **Sửa:** [`frontend/src/views/LeadershipDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx), [`frontend/src/views/LecturerDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx), [`frontend/src/views/StudentDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/StudentDashboard.tsx) — Tích hợp `DashboardGrid` dùng chung.

### 3.3. Kiểm thử tự động (`xUnit`)
10. **Thêm mới:** [`backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs) — 15 bài kiểm thử tích hợp P3 bao phủ toàn bộ 18 yêu cầu kiểm thử trong mục 9.

---

## 4. DANH MỤC 15 WIDGET W01–W15 & 19 PHÂN QUYỀN VAI TRÒ (GIAI ĐOẠN B)

| Mã Widget | Tên Widget | Danh mục (`Category`) | Kích thước mặc định (`W×H`) | Kích thước tối thiểu (`MinW×MinH`) | Vai trò được cấp quyền (`SupportedRoles`) | Bắt buộc (`IsMandatoryForRole`) |
|---|---|---|---|---|---|---|
| **W01** | Tổng số sinh viên | `ANALYTICS` | `4×3` | `3×2` | `LEADERSHIP` | Có (`true`) |
| **W02** | Tỷ lệ hoàn thành học phần | `ACADEMIC` | `4×3` | `3×2` | `LEADERSHIP` | Có (`true`) |
| **W03** | Xu hướng kết quả học tập | `ANALYTICS` | `6×4` | `3×2` | `LEADERSHIP` | Không (`false`) |
| **W04** | Thống kê theo khoa/lớp | `ANALYTICS` | `6×4` | `3×2` | `LEADERSHIP` | Không (`false`) |
| **W05** | Tiến độ bài tập | `ACADEMIC` | `6×4` | `3×2` | `LECTURER` | Có (`true`) |
| **W06** | Tỷ lệ nộp bài | `ANALYTICS` | `6×4` | `3×2` | `LECTURER` | Không (`false`) |
| **W07** | Phân bố điểm lớp | `ANALYTICS` | `6×4` | `3×2` | `LECTURER` | Không (`false`) |
| **W08** | Sinh viên có nguy cơ | `ACADEMIC` | `6×4` | `3×2` | `LECTURER` | Có (`true`) |
| **W09** | Lịch giảng dạy | `SCHEDULE` | `6×4` | `3×2` | `LECTURER` | Có (`true`) |
| **W10** | Điểm học tập cá nhân | `ACADEMIC` | `6×4` | `3×2` | `STUDENT` | Có (`true`) |
| **W11** | Bài tập sắp đến hạn | `SCHEDULE` | `6×4` | `3×2` | `STUDENT` | Có (`true`) |
| **W12** | Tiến độ học tập cá nhân | `ACADEMIC` | `6×4` | `3×2` | `STUDENT` | Không (`false`) |
| **W13** | Lịch học | `SCHEDULE` | `6×4` | `3×2` | `STUDENT` | Có (`true`) |
| **W14** | Thông báo học vụ | `NOTIFICATION` | `6×3` | `3×2` | `LEADERSHIP`, `LECTURER`, `STUDENT` | Có (`true` cho cả 3 vai trò) |
| **W15** | Công việc ưu tiên | `ACADEMIC` | `6×3` | `3×2` | `LEADERSHIP`, `LECTURER`, `STUDENT` | Không (`false` cho cả 3 vai trò) |

- Tổng số bản ghi trong `WidgetRolePermissions`: **`6 (Leadership) + 7 (Lecturer) + 6 (Student) = 19`** bản ghi.

---

## 5. KIẾN TRÚC GRID, LOGIC D0 / D1, LƯU & KHÔI PHỤC LAYOUT (GIAI ĐOẠN C, D, E)

1. **Kiến trúc `DashboardGrid` & `WidgetRenderer`**:
   - Sử dụng `WidthProvider(Responsive)` của `react-grid-layout` với 5 breakpoints (`lg: 1100px/12 cột`, `md: 900px/12 cột`, `sm: 680px/6 cột`, `xs: 480px/1 cột`, `xxs: 0px/1 cột`).
   - Bật `compactType="vertical"` và `preventCollision={false}` để các widget tự động sắp xếp khít, không bao giờ chồng lấn lên nhau.
   - Giới hạn kéo thả qua thanh tiêu đề `.widget-drag-handle` để các thao tác click/cuộn bên trong nội dung widget không kích hoạt nhầm sự kiện kéo.
2. **Logic phân biệt D0 và D1**:
   - **Chế độ D0 (Fixed Baseline Dashboard)**:
     - API `GET /api/dashboard/layout?mode=D0` luôn trả về cấu hình baseline bất biến (`isLocked: true`, `isDraggable: false`, `isResizable: false`).
     - UI đặt `static: true`, `isDraggable: false`, `isResizable: false` và ẩn các nút Lưu/Hoàn tác/Ẩn widget.
     - API `PUT /api/dashboard/layout` với `mode = "D0"` bị từ chối với **`400 BadRequest`**.
     - Mọi thay đổi trên `D1` hoặc `D2` không bao giờ làm thay đổi cấu hình baseline `D0`.
   - **Chế độ D1 (Role-based Customizable Dashboard)**:
     - Khởi tạo từ template mặc định của từng vai trò (`LEADERSHIP` bắt đầu từ `W01`, `LECTURER` từ `W05`, `STUDENT` từ `W10`).
     - Cho phép kéo thả (`MOVE`), đổi kích thước (`RESIZE`), ghim (`PIN`), ẩn/hiện widget không bắt buộc (`HIDE`/`SHOW`).
     - Lưu độc lập theo từng `(UserId, RoleId, DashboardMode = 'D1')` trong bảng `DashboardLayouts` và `DashboardLayoutItems`. Hai người dùng cùng vai trò (ví dụ `DTC245200671` và `DTC245200672`) có bố cục hoàn toàn tách biệt, không ghi đè nhau.

---

## 6. TÍCH HỢP P4 (BEHAVIOR TRACKING) & TƯƠNG THÍCH P6 (ADAPTIVE & UNDO) (GIAI ĐOẠN F, G)

- **Tích hợp P4 (`MOVE` & `RESIZE`)**:
  - Sự kiện chỉ được gửi tại `onDragStop` (khi `oldItem.x !== newItem.x || oldItem.y !== newItem.y`) và `onResizeStop` (khi `oldItem.w !== newItem.w || oldItem.h !== newItem.h`), tuyệt đối không gửi liên tục từng pixel khi đang kéo.
  - Payload gửi qua `DashboardContext.logInteraction('MOVE' | 'RESIZE', widgetCode, { from, to, mode })` xuống `POST /api/interactions/events`, lưu vào bảng `UserInteractions` và cộng điểm `ImplicitScore` trong `UserPreferences`.
- **Tương thích P6**:
  - Mỗi lần lưu layout tạo phiên bản mới (`VersionNumber = maxVersion + 1`) liên kết với phiên bản trước qua `ParentLayoutId`.
  - Nút **Hoàn tác (Undo)** gọi `POST /api/dashboard/layout/undo?mode=D1` khôi phục chính xác phiên bản cha.
  - Các widget có `IsMandatoryForRole == true` luôn được bảo vệ (`IsVisible = true`), không thể bị ẩn hoặc xóa khỏi layout.

---

## 7. KẾT QUẢ KIỂM THỬ TỰ ĐỘNG (`59/59 PASS`)

| Bộ kiểm thử | File Test | Số lượng Test | Kết quả | Nội dung kiểm chứng |
|---|---|---:|---|---|
| **P0 – Auth & RBAC** | [`AuthAndRbacP0Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/AuthAndRbacP0Tests.cs) | 9 | **9 PASS / 0 FAIL** | Đăng nhập JWT + HttpOnly Cookie, Logout thu hồi token, RBAC. |
| **P1 – Excel User Import** | [`UserExcelImportP1Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/UserExcelImportP1Tests.cs) | 20 | **20 PASS / 0 FAIL** | Import người dùng từ Excel, preview, phát hiện trùng, gán role. |
| **P2 – Academic & Dashboard Data** | [`AcademicDataP2Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/AcademicDataP2Tests.cs) | 15 | **15 PASS / 0 FAIL** | Lớp `CNTTK23M`, 6 sinh viên, 5 môn học, GPA Dương Văn Vương cao nhất lớp, lịch học từ Thứ 2, RBAC dữ liệu. |
| **P3 – Widget Catalog & Grid Layout D0/D1** | [`WidgetAndLayoutP3Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs) | 15 | **15 PASS / 0 FAIL** | Đủ 15 widgets `W01`–`W15` & 19 permissions; lọc đúng widget cho Leader (6), Lecturer (7), Student (6); chặn `403` khi lưu widget trái quyền; `D0` cố định và chặn sửa (`400`); `D1` theo vai trò; Drag (`posX/posY`) & Resize (`width/height`); lưu & khôi phục sau khi đăng nhập lại; `D0` không bị ảnh hưởng bởi `D1`; cô lập layout giữa 2 người dùng; ghi nhận `MOVE`/`RESIZE` vào P4; tương thích P6 `Undo` & `Recommendations`. |
| **Frontend Production Build** | `npm --prefix frontend run build` | — | **PASS (0 errors)** | `tsc -b && vite build` thành công (`2222 modules transformed`). |
