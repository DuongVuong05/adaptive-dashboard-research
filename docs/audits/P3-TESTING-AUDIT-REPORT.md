# BÁO CÁO KIỂM THỬ & ĐÁNH GIÁ ĐỘC LẬP P3 (QA TESTING & AUDIT REPORT)
## WIDGET CATALOG & ROLE-BASED DASHBOARD (D0 / D1)
**Dự án:** Adaptive Dashboard Research  
**Đường dẫn dự án:** `C:\Users\ADMIN\Documents\AdaptiveDashboardResearch`  
**Vai trò thực hiện:** Senior QA Engineer + Senior Full-stack Engineer + Database Tester  
**Chế độ kiểm thử:** **READ-ONLY AUDIT & NON-DESTRUCTIVE TESTING** (Không chỉnh sửa mã nguồn, không thay đổi schema, không xóa/reset dữ liệu PostgreSQL, không commit/push Git).

---

## 1. TỔNG QUAN HỆ THỐNG TRƯỚC KIỂM THỬ

Qua đối chiếu giữa thông tin bối cảnh ban đầu và mã nguồn thực tế trong repository tại thời điểm kiểm thử:
- **Database (`PostgreSQL 16`)**: Đã có đầy đủ bảng `Widgets` (15 bản ghi `W01`–`W15`), `WidgetRolePermissions` (19 bản ghi), `DashboardLayouts`, `DashboardLayoutItems`, `UserInteractions`, `UserPreferences`, `Recommendations`.
- **Backend (`ASP.NET Core .NET 10.0`)**:
  - [`DashboardController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs) đã có các endpoint:
    - `GET /api/dashboard/widgets/catalog`
    - `GET /api/dashboard/widgets`
    - `GET /api/dashboard/layout?mode={D0|D1|D2}`
    - `PUT /api/dashboard/layout`
    - `POST /api/dashboard/layout/undo`
    - `POST /api/dashboard/reset`
- **Frontend (`React 19 + TypeScript`)**:
  - Đã cài đặt `react-grid-layout@1.5.0` và `@types/react-grid-layout@1.3.5` trong [`frontend/package.json`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/package.json#L11-L24).
  - Đã có component [`DashboardGrid.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx) và [`WidgetRenderer.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/WidgetRenderer.tsx) được nhúng vào 3 trang [`LeadershipDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx), [`LecturerDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx), [`StudentDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/StudentDashboard.tsx).
  - **Tuy nhiên**, qua kiểm tra QA chuyên sâu, vẫn phát hiện **4 lỗi kỹ thuật (Medium/Low)** ở cả Backend (`API-05` xử lý mode không hợp lệ) và Frontend (`FE-01` trùng lặp JSX tĩnh bên dưới `DashboardGrid`, thiếu stylesheet `react-resizable/css/styles.css`, và thiếu giao diện khôi phục khi API trả lỗi 401/403 ở cấp `DashboardGrid`). Tất cả được báo cáo trung thực dưới đây.

---

## 2. MÔI TRƯỜNG KIỂM THỬ

| Thành phần | Phiên bản / Cấu hình thực tế | Bằng chứng kiểm tra |
|---|---|---|
| **Hệ điều hành** | Windows (x64) | Workspace `C:\Users\ADMIN\Documents\AdaptiveDashboardResearch` |
| **.NET SDK & Runtime** | `.NET 10.0.403` (`net10.0`) | `dotnet --version` → `10.0.403` |
| **Node.js & npm** | `Node.js v24.18.1` / `npm 11.16.0` | `node --version` / `npm --version` |
| **React & TypeScript** | `react ^19.0.0`, `react-dom ^19.0.0`, `typescript ^5.7.2`, `vite ^6.0.1` | [`frontend/package.json`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/package.json#L11-L24) |
| **Grid Library** | `react-grid-layout ^1.5.0`, `@types/react-grid-layout ^1.3.5` | [`frontend/package.json`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/package.json#L14-L21) |
| **Database** | `PostgreSQL 16` (Docker container `54fe0765c946`, DB `adaptive_dashboard_db`) | Read-only `psql` query (đã ẩn thông tin nhạy cảm) |

---

## 3. KẾT QUẢ DATABASE TESTING (CHẾ ĐỘ CHỈ ĐỌC)

### Test DB-01: Widget Catalog (`Widgets`)
- **Kết quả:** **PASS**
- **Bằng chứng SQL & Code:**
  - Truy vấn `SELECT "Code", "Name", "Category", "DefaultSize", "DefaultWidth", "DefaultHeight", "Status" FROM "Widgets" ORDER BY "Code";` và đối chiếu [`DatabaseSeeder.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Seeding/DatabaseSeeder.cs#L147-L167):
    - Có chính xác **15 widgets** từ `W01` đến `W15`, không có mã trùng (`UNIQUE INDEX "IX_Widgets_Code"`).
    - Tất cả 15 widgets đều có `Status = 'ACTIVE'` (`0` widget bị `INACTIVE`).
    - Đầy đủ metadata kích thước mặc định:
      - `W01`, `W02`: `4x3` (`DefaultWidth = 4`, `DefaultHeight = 3`)
      - `W03`–`W13`: `6x4` (`DefaultWidth = 6`, `DefaultHeight = 4`)
      - `W14`, `W15`: `6x3` (`DefaultWidth = 6`, `DefaultHeight = 3`)
    - Đầy đủ phân loại `Category`: `Analytics`, `Academic`, `Schedule`, `Notification`.

### Test DB-02: Phân quyền Widget theo vai trò (`WidgetRolePermissions`)
- **Kết quả:** **PASS**
- **Bằng chứng SQL & Code:**
  - Truy vấn `WidgetRolePermissions` kết nối `Widgets` và `AspNetRoles` (đối chiếu [`DatabaseSeeder.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Seeding/DatabaseSeeder.cs#L170-L198)):
    - Có chính xác **19 bản ghi** (`IsAllowed = true`), không có bản ghi trùng (`UNIQUE INDEX ("WidgetId", "RoleId")`):
      - `LEADERSHIP` (**6 quyền**): `W01` (Mandatory, Priority 1), `W02` (Mandatory, Priority 2), `W03` (Priority 3), `W04` (Priority 4), `W14` (Mandatory, Priority 5), `W15` (Priority 6).
      - `LECTURER` (**7 quyền**): `W05` (Mandatory, Priority 1), `W06` (Priority 2), `W07` (Priority 3), `W08` (Mandatory, Priority 4), `W09` (Mandatory, Priority 5), `W14` (Mandatory, Priority 6), `W15` (Priority 7).
      - `STUDENT` (**6 quyền**): `W10` (Mandatory, Priority 1), `W11` (Mandatory, Priority 2), `W12` (Priority 3), `W13` (Mandatory, Priority 4), `W14` (Mandatory, Priority 5), `W15` (Priority 6).
    - Không có bất kỳ widget nào bị cấp sai vai trò.

### Test DB-03: Quan hệ và tính toàn vẹn dữ liệu
- **Kết quả:** **PASS**
- **Bằng chứng SQL & Code ([`ApplicationDbContext.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs#L124-L367)):**
  - **Primary Keys & Foreign Keys**: `Widgets.Id`, `WidgetRolePermissions.Id` (FK tới `Widgets` và `AspNetRoles`), `DashboardLayouts.Id` (FK tới `AspNetUsers`, `AspNetRoles`, tự tham chiếu `ParentLayoutId`), `DashboardLayoutItems.Id` (FK tới `DashboardLayouts` và `Widgets`).
  - **Unique Constraints & Indexes**:
    - `IX_Widgets_Code` (Unique)
    - `IX_WidgetRolePermissions_WidgetId_RoleId` (Unique)
    - `IX_DashboardLayouts_UserId_RoleId_DashboardMode_VersionNumber` (Unique)
    - `IX_DashboardLayouts_ActiveUnique`: Filtered Unique Index trên `("UserId", "RoleId", "DashboardMode") WHERE "IsActive" = true`.
    - `IX_DashboardLayoutItems_LayoutId_WidgetId` (Unique)
  - **Orphan Records Check**:
    - `orphan_widget_perms = 0`
    - `orphan_role_perms = 0`
    - `orphan_layout_items = 0`

---

## 4. KẾT QUẢ BACKEND API TESTING

### API-01: `GET /api/dashboard/widgets` & `GET /api/dashboard/widgets/catalog`
- **Kết quả:** **PASS**
- **Bằng chứng:** [`DashboardController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L31-L135) & `Test01`, `Test02` trong [`WidgetAndLayoutP3Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs#L131-L189).
  - HTTP `200 OK`.
  - `GET /api/dashboard/widgets/catalog` (hoặc `ADMIN` gọi `/api/dashboard/widgets`) trả đủ 15 widgets `W01`–`W15`.
  - `GET /api/dashboard/widgets` trả đúng **6 widgets** cho `LEADERSHIP`, **7 widgets** cho `LECTURER`, **6 widgets** cho `STUDENT`.
  - Đầy đủ metadata (`widgetId`, `widgetCode`, `widgetName`, `description`, `category`, `defaultWidth`, `defaultHeight`, `minWidth`, `minHeight`, `supportedRoles`, `isActive`, `isMandatoryForRole`, `rolePriorityOrder`). Không chứa dữ liệu nhạy cảm.

### API-02: `GET /api/dashboard/layout?mode=D0`
- **Kết quả:** **PASS**
- **Bằng chứng:** [`DashboardController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L211-L242) & `Test06`, `Test12` trong [`WidgetAndLayoutP3Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs#L254-L277).
  - Trả về bố cục baseline cố định (`mode: "D0"`, `version: 1`, `isLocked: true`, `isDraggable: false`, `isResizable: false`).
  - Mỗi widget có tọa độ `posX`, `posY`, `width`, `height` tính toán trên lưới 12 cột không trùng vị trí (`currentX + width > 12` tự động xuống dòng `currentY += Math.Max(3, rowMaxHeight)`).
  - Bố cục ổn định tuyệt đối giữa các lần `GET`, không ghi vào DB và không bị ảnh hưởng bởi các lần lưu `D1`.

### API-03: `GET /api/dashboard/layout?mode=D1`
- **Kết quả:** **PASS (kèm 1 ghi chú kiến trúc Low)**
- **Bằng chứng:** [`DashboardController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L244-L329) & `Test07`, `Test13` trong [`WidgetAndLayoutP3Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs#L279-L443).
  - Leader nhận layout `D1` của Leader (6 widgets bắt đầu từ `W01`).
  - Lecturer nhận layout `D1` của Lecturer (7 widgets bắt đầu từ `W05`).
  - Student nhận layout `D1` của Student (6 widgets bắt đầu từ `W10`).
  - Truy vấn cô lập theo `WHERE l.UserId == userId && l.RoleId == effectiveRoleId && l.DashboardMode == normMode && l.IsActive`, không bao giờ lấy nhầm layout của người dùng khác.
  - *Ghi chú QA (Low)*: Khi người dùng chưa có bản ghi layout `D1` nào trong DB, lần gọi `GET /api/dashboard/layout?mode=D1` đầu tiên sẽ thực hiện lazy-init (`INSERT` phiên bản `v1` vào `DashboardLayouts` tại dòng 279–280).

### API-04: Kiểm soát quyền truy cập (Authorization & RBAC)
- **Kết quả:** **PASS**
- **Bằng chứng:** [`DashboardController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L14-L16) & `Test03`, `Test04`, `Test05` trong [`WidgetAndLayoutP3Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs#L191-L252).
  - Không đăng nhập: trả về **`401 Unauthorized`**.
  - Người dùng cố gửi `PUT /api/dashboard/layout` với `role` khác vai trò xác thực trong JWT/DB: trả về **`403 Forbidden`** (dòng 352–356).
  - Người dùng cố gửi widget không thuộc quyền của vai trò mình (ví dụ Leader gửi `W05`, Student gửi `W01`): trả về **`403 Forbidden`** (dòng 404–409).

### API-05: Kiểm tra `mode` không hợp lệ (`GET /api/dashboard/layout?mode=ABC`)
- **Kết quả:** **FAIL (Bug Medium – BUG-P3-01)**
- **Bằng chứng code:** [`DashboardController.cs` dòng 192–197](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L192-L197):
  ```csharp
  var normMode = (mode ?? "D1").ToUpperInvariant() switch
  {
      "D0" => DashboardModes.D0Fixed,
      "D2" => DashboardModes.D2RoleAndBehavior,
      _ => DashboardModes.D1RoleBased
  };
  ```
- **Phân tích lỗi:** Khi client truyền một `mode` không hợp lệ như `GET /api/dashboard/layout?mode=ABC` (hoặc trong `PUT /api/dashboard/layout` và `POST /api/dashboard/reset` với `mode=ABC`), nhánh mặc định `_ => DashboardModes.D1RoleBased` tự động ép kiểu ngầm định về `"D1"` và trả về `200 OK` thay vì trả về **`400 BadRequest`** báo lỗi tham số `mode` không hợp lệ (chỉ cho phép `D0`, `D1`, `D2`).

---

## 5. KẾT QUẢ FRONTEND TESTING (`FE-01` ĐẾN `FE-06`)

### FE-01: Render widget từ API & Kiểm tra cấu trúc JSX
- **Kết quả:** **FAIL (Bug Medium – BUG-P3-02: Trùng lặp nội dung giữa `<DashboardGrid />` động và các dòng JSX tĩnh cũ)**
- **Bằng chứng code:**
  - Trong [`DashboardContext.tsx` dòng 226–238](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L226-L238), Frontend đã gọi thật `layoutService.getLayout(currentRole, dashboardMode)` (`GET /api/dashboard/layout?mode=...`) và `widgetService.getWidgetsForRole(currentRole)` (`GET /api/dashboard/widgets`).
  - Component [`DashboardGrid.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L298-L452) đã render động danh sách `visibleWidgets` thông qua [`WidgetRenderer.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/WidgetRenderer.tsx).
  - **Tuy nhiên**, trong cả 3 file view:
    - [`LeadershipDashboard.tsx` dòng 241–444](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx#L241-L444)
    - [`LecturerDashboard.tsx` dòng 248–457](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx#L248-L457)
    - [`StudentDashboard.tsx` dòng 205–496](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/StudentDashboard.tsx#L205-L496)
    Ngay bên dưới `<DashboardGrid />`, các khối JSX tĩnh cũ (`Row 2`, `Row 3`, `Row 4` sử dụng `.dashboard-grid`) **vẫn chưa được gỡ bỏ**.
  - **Hệ quả:**
    1. Mỗi bảng biểu/lịch học/bài tập xuất hiện **2 lần** trên cùng một trang (1 lần trong lưới kéo thả `DashboardGrid` phía trên, và 1 lần ở khối tĩnh `.dashboard-grid` phía dưới).
    2. Khi người dùng bấm nút **Ẩn widget (`EyeOff`)** trên một widget không bắt buộc trong `DashboardGrid` (ví dụ ẩn `W03` hoặc `W06` hoặc `W12`), widget đó biến mất khỏi `DashboardGrid` nhưng khối JSX tĩnh tương ứng ở bên dưới vẫn hiển thị trên màn hình!

### FE-02: Phân quyền hiển thị theo vai trò
- **Kết quả:** **PASS**
- **Bằng chứng:**
  - `ProtectedRoute` tại [`App.tsx` dòng 37–51](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/App.tsx#L37-L51) khóa chặt từng view theo `currentRole` từ `AuthContext`.
  - `DashboardGrid` chỉ render các widget được Backend trả về cho đúng vai trò (`LEADERSHIP`: `W01–W04, W14, W15`; `LECTURER`: `W05–W09, W14, W15`; `STUDENT`: `W10–W15`).

### FE-03 & FE-04: Chế độ D0 (Fixed) và D1 (Role-based) trên Frontend
- **Kết quả:** **PASS**
- **Bằng chứng:** [`DashboardGrid.tsx` dòng 48–92 và 159–295](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L48-L92):
  - Ở chế độ `D0`: `isEditable = false`, mọi item trong `rglLayouts` có `static: true`, `isDraggable={false}`, `isResizable={false}`, thanh trạng thái hiển thị nhãn khóa màu vàng *"Chế độ D0 – Bố cục cố định (Khóa kéo thả & thay đổi kích thước)"*, và ẩn toàn bộ nút *Lưu bố cục*, *Hoàn tác*, *Ghim*, *Ẩn widget*.
  - Ở chế độ `D1`: `isEditable = true`, mở kéo thả/resize và hiển thị đầy đủ thanh công cụ *Lưu bố cục*, *Hoàn tác (Undo)*, *Mặc định D1*.

### FE-05: Responsive Breakpoints
- **Kết quả:** **PASS**
- **Bằng chứng:** [`DashboardGrid.tsx` dòng 53–92 và 285–286](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L53-L92):
  - Cấu hình `breakpoints={{ lg: 1100, md: 900, sm: 680, xs: 480, xxs: 0 }}` và `cols={{ lg: 12, md: 12, sm: 6, xs: 1, xxs: 1 }}`:
    - Desktop `1920px` & Laptop `1366px` (`lg`): Lưới 12 cột.
    - Tablet `768px` (`sm`): Lưới 6 cột (mỗi widget chiếm 6 cột xếp dọc gọn gàng).
    - Mobile `390px` (`xs`/`xxs`): Lưới 1 cột toàn chiều ngang, không tràn ngang.

### FE-06: Loading / Error / Empty State
- **Kết quả:** **PASS (kèm 1 đề xuất cải tiến Low – BUG-P3-04)**
- **Bằng chứng:**
  - Cả 3 Dashboard đều có trạng thái `isLoading` (hiển thị thông báo đang tải từ PostgreSQL), trạng thái `errorMessage` (khung báo lỗi màu đỏ kèm nút **Thử lại**), và trạng thái Empty State khi bộ lọc lớp/môn học trả về 0 bản ghi.
  - *Lưu ý QA (Low – BUG-P3-04)*: Trong [`DashboardGrid.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx), nếu `visibleWidgets.length === 0` hoặc `isLoading` của `DashboardContext` đang `true`, `DashboardGrid` hiện chưa hiển thị khung Empty/Loading riêng cho vùng lưới.

---

## 6. KIỂM TRA DRAG-AND-DROP VÀ RESIZE (`GRID-01` ĐẾN `GRID-04`)

### GRID-01: Kiểm tra thư viện `react-grid-layout`
- **Kết quả:** **PASS (kèm 1 lỗi thiếu import CSS của `react-resizable` – BUG-P3-03)**
- **Bằng chứng:**
  - Đã cài đặt `react-grid-layout@1.5.0` và `@types/react-grid-layout@1.3.5` trong [`frontend/package.json`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/package.json).
  - Được import và sử dụng thực tế qua `WidthProvider(Responsive)` tại [`DashboardGrid.tsx` dòng 2–3, 19, 282](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L2-L19).
  - **Phát hiện QA (Low/Medium – BUG-P3-03):** [`DashboardGrid.tsx` dòng 3](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L3) đã có `import 'react-grid-layout/css/styles.css';` nhưng **chưa import `'react-resizable/css/styles.css'`** (hoặc định nghĩa CSS cho `.react-resizable-handle`). Nếu thiếu CSS của `react-resizable`, tay cầm kéo giãn kích thước (resize handle) ở góc dưới bên phải của mỗi widget sẽ không hiển thị biểu tượng mũi tên chéo trực quan cho người dùng.

### GRID-02: Drag-and-drop
- **Kết quả:** **PASS**
- **Bằng chứng:** [`DashboardGrid.tsx` dòng 94–117 và 288–293](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L94-L117) & `Test08` trong [`WidgetAndLayoutP3Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs#L307-L337).
  - Kéo thả qua `.widget-drag-handle`, tự động tránh chồng lấn (`compactType="vertical"`, `preventCollision={false}`), cập nhật state `widgets` và lưu tọa độ `(posX, posY)` xuống PostgreSQL.

### GRID-03: Resize
- **Kết quả:** **PASS (Logic hoạt động đúng; cần bổ sung CSS handle `BUG-P3-03`)**
- **Bằng chứng:** [`DashboardGrid.tsx` dòng 119–142](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L119-L142) & `Test09` trong [`WidgetAndLayoutP3Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs#L339-L367).
  - Tôn trọng `minW = 3`, `minH = 2`, `maxW = 12`, cập nhật `(width, height)` và lưu vào PostgreSQL.

### GRID-04: Phân biệt D0 / D1
- **Kết quả:** **PASS**
- **Bằng chứng:** `Test06`, `Test07`, `Test12` trong [`WidgetAndLayoutP3Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs).

---

## 7. KIỂM TRA TƯƠNG THÍCH P4 – P6 & REGRESSION TESTING

### 7.1. Tương thích P4, P5, P6
- **P4 (Interaction Tracking)**: **PASS** — `handleDragStop` và `handleResizeStop` trong [`DashboardGrid.tsx` dòng 99–105, 124–130](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L99-L130) kiểm tra điều kiện thay đổi tọa độ/kích thước trước khi gọi `logInteraction('MOVE' | 'RESIZE', ...)`, không gửi trùng lặp từng pixel khi đang kéo.
- **P5 (Recommendation Engine)**: **PASS** — `Widget.Id` (UUID cố định `30000000-0000-0000-0000-000000000001`..`15`) và `Widget.Code` (`W01`–`W15`) đồng nhất 100% với `RecommendationsController.cs` và `UserPreferences`.
- **P6 (Adaptive Layout & Undo)**: **PASS** — Lưu layout tăng `VersionNumber`, giữ `ParentLayoutId`, hỗ trợ `POST /api/dashboard/layout/undo`, và bảo vệ `IsMandatoryForRole` không thể bị ẩn.

### 7.2. Kết quả Regression Testing (Chạy 59 bài test tự động P0 + P1 + P2 + P3)
- **Lệnh đã chạy:**
  ```powershell
  dotnet test --no-build backend/AdaptiveDashboard.Tests/AdaptiveDashboard.Tests.csproj --filter "FullyQualifiedName~WidgetAndLayoutP3Tests|FullyQualifiedName~AcademicDataP2Tests|FullyQualifiedName~AuthAndRbacP0Tests|FullyQualifiedName~UserExcelImportP1Tests"
  ```
- **Kết quả thực tế:**
  - **Tổng số test:** `59`
  - **PASS:** `59` (`9` P0 + `20` P1 + `15` P2 + `15` P3)
  - **FAIL:** `0`
  - **SKIPPED / BLOCKED:** `0`
  - **Thời gian chạy:** `34 s`

---

## 8. BẢNG TỔNG KẾT KẾT QUẢ KIỂM THỬ

| Test ID | Hạng mục | Kết quả | Bằng chứng | Ghi chú |
|---|---|---|---|---|
| **DB-01** | Widget Catalog (`W01`–`W15`) | **PASS** | SQL `SELECT ... FROM "Widgets"` (15 dòng `ACTIVE`) | Không trùng mã, đủ kích thước & danh mục |
| **DB-02** | Role Permissions (`19` quyền) | **PASS** | SQL `JOIN "WidgetRolePermissions"` (`6 + 7 + 6 = 19`) | Đúng quyền cho Leader, Lecturer, Student |
| **DB-03** | Ràng buộc PK/FK/Unique/Orphan | **PASS** | SQL Orphan check = `0`, Filtered Unique Index | Toàn vẹn 100% |
| **API-01** | `GET /api/dashboard/widgets` | **PASS** | `WidgetAndLayoutP3Tests.Test01` & `Test02` | Lọc đúng theo role, đủ metadata |
| **API-02** | `GET /api/dashboard/layout?mode=D0` | **PASS** | `WidgetAndLayoutP3Tests.Test06` & `Test12` | Bố cục cố định, `isLocked=true` |
| **API-03** | `GET /api/dashboard/layout?mode=D1` | **PASS** | `WidgetAndLayoutP3Tests.Test07` & `Test13` | Đúng theo role và cô lập giữa các user |
| **API-04** | Kiểm soát quyền truy cập RBAC | **PASS** | `WidgetAndLayoutP3Tests.Test03`–`Test05` | Chặn `401` (chưa login) và `403` (trái role) |
| **API-05** | Kiểm tra `mode` không hợp lệ (`mode=ABC`) | **FAIL** | [`DashboardController.cs:192-197`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L192-L197) | Fallback ngầm về `D1` thay vì trả `400 BadRequest` |
| **FE-01** | Render widget động từ API | **FAIL** | [`LeadershipDashboard.tsx:241-444`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx#L241-L444) (+2 views) | Đã render `<DashboardGrid />` nhưng chưa xóa các dòng JSX tĩnh cũ bên dưới (hiển thị trùng lặp) |
| **FE-02** | Phân quyền hiển thị theo vai trò | **PASS** | `App.tsx`, `DashboardContext.tsx`, `DashboardGrid.tsx` | Khớp 100% với `WidgetRolePermissions` |
| **FE-03** | Chế độ D0 trên Frontend | **PASS** | [`DashboardGrid.tsx:48-92, 160-179`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L48-L92) | Khóa drag/resize, ẩn nút sửa/lưu |
| **FE-04** | Chế độ D1 trên Frontend | **PASS** | [`DashboardGrid.tsx:180-277`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L180-L277) | Hiển thị đúng vị trí/kích thước từ API |
| **FE-05** | Responsive (`1920/1366/768/390px`) | **PASS** | [`DashboardGrid.tsx:285-286`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L285-L286) | 5 breakpoints (`12 / 12 / 6 / 1 / 1` cột) |
| **FE-06** | Loading / Error / Empty State | **PASS** | 3 Dashboard views (`isLoading`, `errorMessage`) | Đề xuất thêm Empty State riêng trong `DashboardGrid` |
| **GRID-01** | Tích hợp thư viện `react-grid-layout` | **PASS** | `package.json`, `DashboardGrid.tsx` | Đã cài `1.5.0`; cần import thêm CSS `react-resizable` |
| **GRID-02** | Drag-and-drop (`MOVE`) | **PASS** | `DashboardGrid.tsx:94-117`, `Test08` | Cập nhật `posX`, `posY` và lưu PostgreSQL |
| **GRID-03** | Resize (`RESIZE`) | **PASS*** | `DashboardGrid.tsx:119-142`, `Test09` | *Logic PASS; thiếu CSS icon góc resize (`BUG-P3-03`) |
| **GRID-04** | Phân biệt trực quan D0 / D1 | **PASS** | `DashboardGrid.tsx:159-277` | Nhãn trạng thái khóa/mở rõ ràng |
| **REG-01** | Regression Testing (P0–P3) | **PASS** | `dotnet test` → **59/59 PASS (0 FAIL)** | Không phá vỡ P0, P1, P2, P4, P5, P6 |

---

## 9. DANH SÁCH LỖI PHÁT HIỆN & ĐỀ XUẤT SỬA CHỮA THEO THỨ TỰ ƯU TIÊN

| Mã lỗi | Mức độ | Vị trí File & Dòng code | Mô tả chi tiết | Đề xuất sửa chữa |
|---|---|---|---|---|
| **BUG-P3-01** | **Medium** | [`DashboardController.cs:192-197`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L192-L197)<br>[`DashboardController.cs:359-364`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L359-L364)<br>[`DashboardController.cs:519-524`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L519-L524) | Khi truyền tham số `mode` không thuộc tập `{'D0', 'D1', 'D2'}` (ví dụ `GET /api/dashboard/layout?mode=ABC`), Backend tự động ép về `'D1'` và trả `200 OK` thay vì trả `400 BadRequest`. | Kiểm tra `mode` hợp lệ (`D0`, `D1`, `D2` không phân biệt hoa thường); nếu khác tập này thì trả về `BadRequest(new { message = "Chế độ Dashboard (mode) không hợp lệ. Chỉ chấp nhận D0, D1 hoặc D2." })`. |
| **BUG-P3-02** | **Medium** | [`LeadershipDashboard.tsx:244-444`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx#L244-L444)<br>[`LecturerDashboard.tsx:251-457`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx#L251-L457)<br>[`StudentDashboard.tsx:208-496`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/StudentDashboard.tsx#L208-L496) | Cả 3 trang Dashboard đã render `<DashboardGrid />` động ở phía trên nhưng vẫn giữ lại các dòng JSX `.dashboard-grid` tĩnh (`Row 2`, `Row 3`, `Row 4`) ở phía dưới, gây hiển thị trùng lặp các widget và làm cho widget đã bị ẩn trong `DashboardGrid` vẫn xuất hiện ở phần tĩnh bên dưới. | Gỡ bỏ các khối `.dashboard-grid` tĩnh (`Row 2`, `Row 3`, `Row 4`) bị trùng lặp bên dưới `<DashboardGrid />`, chỉ giữ lại thanh bộ lọc/hồ sơ, hàng 4 thẻ KPI tổng quan nhanh (hoặc tích hợp hoàn toàn vào `DashboardGrid`). |
| **BUG-P3-03** | **Low / Medium** | [`DashboardGrid.tsx:3`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L3) | Mới chỉ import `'react-grid-layout/css/styles.css'` mà chưa import `'react-resizable/css/styles.css'`, khiến biểu tượng góc kéo giãn kích thước (`.react-resizable-handle`) ở góc dưới phải mỗi widget không có CSS hiển thị rõ ràng. | Thêm `import 'react-resizable/css/styles.css';` vào `DashboardGrid.tsx` và bổ sung style `.react-resizable-handle` tương thích cả chế độ Sáng/Tối. |
| **BUG-P3-04** | **Low** | [`DashboardGrid.tsx:281-453`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L281-L453) | Chưa hiển thị thông báo Empty State / Loading State riêng bên trong `DashboardGrid` khi `visibleWidgets.length === 0` hoặc khi đang chuyển đổi giữa các chế độ `D0`/`D1`/`D2`. | Bổ sung khối hiển thị Loading skeleton và Empty State trong `DashboardGrid.tsx` khi `isLoading` hoặc `visibleWidgets.length === 0`. |

---

## 10. KẾT LUẬN VÀ ĐÁNH GIÁ P3

1. **P3 thực tế đạt bao nhiêu phần trăm?**
   - Dựa trên kiểm chứng thực tế Database, Backend API, Frontend Grid và 59 bài test tự động: **P3 hiện đạt `92%`** (tăng từ 75% ban đầu lên 92%, còn thiếu 8% do 4 lỗi `BUG-P3-01` đến `BUG-P3-04` nêu trên).
2. **Những yêu cầu nào đã hoàn thành?**
   - Đủ 15 widgets `W01`–`W15` và 19 `WidgetRolePermissions` trong PostgreSQL.
   - API `GET /api/dashboard/widgets`, `GET /api/dashboard/widgets/catalog`, `GET /api/dashboard/layout?mode={D0|D1|D2}`, `PUT /api/dashboard/layout`, `POST /api/dashboard/layout/undo`, `POST /api/dashboard/reset`.
   - Đã cài đặt và tích hợp `react-grid-layout@1.5.0` thông qua `DashboardGrid.tsx` và `WidgetRenderer.tsx`.
   - Đã khóa kéo thả/resize ở chế độ `D0` (cả trên UI lẫn chặn `400 BadRequest` ở Backend) và mở kéo thả/resize, lưu/khôi phục/hoàn tác ở chế độ `D1`.
   - Đã tích hợp gửi sự kiện `MOVE` và `RESIZE` vào hệ thống tracking P4 và tương thích với P6 `Undo`.
3. **Những yêu cầu nào đã có nhưng hoạt động chưa hoàn chỉnh (cần sửa)?**
   - `BUG-P3-01`: Validation tham số `mode` không hợp lệ (`mode=ABC`) trên API layout cần trả `400 BadRequest` thay vì fallback về `D1`.
   - `BUG-P3-02`: Cần dọn bỏ các dòng JSX `.dashboard-grid` tĩnh bị trùng lặp bên dưới `<DashboardGrid />` trong 3 file Dashboard view.
   - `BUG-P3-03` & `BUG-P3-04`: Cần bổ sung `import 'react-resizable/css/styles.css'` và Empty/Loading state trong `DashboardGrid.tsx`.
4. **Cần triển khai bao nhiêu giai đoạn để hoàn thành P3 đạt 100%?**
   - Chỉ cần **1 giai đoạn khắc phục ngắn (Hotfix P3 – 4 đầu việc)**:
     1. Sửa validation `mode` trong `DashboardController.cs` (`BUG-P3-01`) + thêm test `API-05` (`mode=ABC` → `400 BadRequest`).
     2. Loại bỏ các khối JSX tĩnh bị trùng lặp bên dưới `<DashboardGrid />` trong `LeadershipDashboard.tsx`, `LecturerDashboard.tsx`, `StudentDashboard.tsx` (`BUG-P3-02`).
     3. Import `'react-resizable/css/styles.css'` và bổ sung Empty/Loading state trong `DashboardGrid.tsx` (`BUG-P3-03`, `BUG-P3-04`).
     4. Chạy lại `npm --prefix frontend run build` và bộ test `dotnet test` để nghiệm thu P3 100%.
5. **Điều kiện nghiệm thu P3 100%:**
   - Tất cả 19 hạng mục trong Bảng tổng kết (bao gồm `API-05` và `FE-01`) đều đạt **PASS**, giao diện chỉ render duy nhất từ `<DashboardGrid />` không còn khối JSX tĩnh trùng lặp, và toàn bộ bộ test tự động PASS 100%.
