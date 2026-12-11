# BÁO CÁO TOÀN DIỆN AUDIT & REFACTORING GIAO DIỆN FRONTEND (UI/UX QUALITY AUDIT REPORT)

**Dự án:** `AdaptiveDashboardResearch`  
**Vai trò:** Senior Frontend Engineer, UI/UX Engineer & Frontend Architect  
**Ngày thực hiện:** 25/11/2026  
**Mục tiêu:** Rà soát toàn bộ Frontend, triệt tiêu lỗi font chữ, encoding tiếng Việt (Mojibake), kiểm tra hình ảnh, icon, bố cục và tính nhất quán trực quan đa vai trò (Leadership, Lecturer, Student).

---

## 1. TỔNG QUAN TÌNH TRẠNG FRONTEND

- **Stack công nghệ:** React 18, TypeScript, Vite, CSS Design Tokens (`design-system.css`), Lucide React Icons.
- **Trạng thái môi trường:**
  - Ứng dụng chạy trên Nginx Reverse Proxy container `adaptive_dashboard_frontend` tại cổng **`3005`** (`http://localhost:3005`).
  - Backend ASP.NET Core .NET 10 tại cổng **`5005`** (`http://localhost:5005`).
  - PostgreSQL 16 tại cổng **`5442`**.
- **Kết quả kiểm toán chung:**
  - Phát hiện và xử lý dứt điểm lỗi lệch font diacritics tiếng Việt (mất thẩm mỹ dạng "ransom-note").
  - Phát hiện và sửa tận gốc lỗi **Mojibake double-encoding UTF-8/Windows-1252** làm biến dạng tiêu đề Widget (`Tá»•ng sá»‘ sinh viÃªn` $\rightarrow$ `Tổng số sinh viên`).
  - Đã chuẩn hóa hệ thống Typography Token toàn diện.
  - Đã bổ sung cơ chế fallback ảnh thông minh (Inline SVG & OnError) chống vỡ ảnh khi hệ thống chạy môi trường cô lập / không có internet.
  - Bảo toàn 100% các biểu đồ SVG, KPI StatCards, tính năng kéo thả (RGL), phân quyền vai trò và luồng thu thập dữ liệu nghiên cứu (Implicit/Explicit feedback, D0/D1/D2 modes).

---

## 2. CÁC LỖI FONT CHỮ ĐÃ PHÁT HIỆN & KHẮC PHỤC

| Hiện tượng lỗi | Nguyên nhân gốc (Root Cause) | Giải pháp khắc phục |
|---|---|---|
| **Ký tự tiếng Việt bị lệch chiều cao và độ đậm** | `index.html` trước đây nạp Google Font `'Inter'` chỉ có weights `400;500;600;700` và thiếu font face diacritics đầy đủ trên một số máy trạm Windows, khiến các ký tự có dấu (`ồ`, `ữ`, `ệ`, `đ`, `ạ`, `ử`, `ể`, `ị`, `ấ`, `ượ`) bị Windows fallback sang font hệ thống khác, gây chênh lệch baseline và độ dày nét chữ. | Đã chuyển sang Google Font **`Be Vietnam Pro`** (thiết kế chuyên biệt cho tiếng Việt với đầy đủ các dấu phụ ở tất cả các weights 400, 500, 600, 700, 800) kết hợp fallback Windows `'Segoe UI'`. |
| **Input / Select / Textarea bị lệch font so với Body** | Trong CSS trước đó, chỉ có `button` có `font-family: inherit`, trong khi các thẻ `select`, `input`, `textarea` dùng font mặc định của trình duyệt (`Arial` hoặc `MS Shell Dlg`). | Bổ sung quy tắc: `button, input, select, textarea { font-family: inherit; }` trong `design-system.css`. |
| **Văn bản SVG Charts không đồng bộ font** | Thẻ `<text>` bên trong các biểu đồ SVG (`LineChartWidget`, `BarChartWidget`, `DonutChartWidget`) chưa được ép chuẩn font kế thừa từ hệ thống Design Tokens. | Bổ sung quy tắc toàn cục: `svg text { font-family: var(--font-family) !important; }`. |

---

## 3. CÁC LỖI ENCODING TIẾNG VIỆT (MOJIBAKE) ĐÃ XỬ LÝ TẬN GỐC

### 3.1. Bằng chứng lỗi thực tế
Người dùng chụp ảnh phản ánh tiêu đề Widget:  
$$\text{W01} \quad \text{Tá»•ng sá»‘ sinh viÃªn}$$

### 3.2. Điều tra nguyên nhân
- Chuỗi byte UTF-8 của từ `Tổng số sinh viên` (`0xE1 0xBB 0x95 ...`) khi bị đọc và ghi lại dưới bảng mã **Windows-1252 / ISO-8859-1** đã biến thành các ký tự: `Tá»•ng sá»‘ sinh viÃªn`.
- Quét toàn bộ hệ thống cơ sở dữ liệu `adaptive_dashboard_db`:
  - Bảng `"Widgets"`: **15/15 bản ghi** bị lưu tên và mô tả ở dạng Mojibake.
  - Bảng `"ExperimentTasks"`: **4/4 bản ghi** bị lưu tiêu đề và hướng dẫn ở dạng Mojibake.
  - Các bảng khác (`Notifications`, `AcademicClasses`, `AspNetUsers`, `Courses`, `Students`, `DashboardLayouts`): Chuẩn UTF-8, không bị lỗi.

### 3.3. Hành động khắc phục
1. **Cơ sở dữ liệu:** Thực thi lệnh SQL chuẩn hóa lại toàn bộ 15 Widgets (`W01` đến `W15`) và 4 ExperimentTasks (`T1` đến `T4`) về đúng chữ tiếng Việt có dấu chuẩn Unicode UTF-8.
2. **Backend API:** Endpoint `/api/dashboard/layout?mode=D1` trả về kết quả chuẩn:
   - `W01`: **Tổng số sinh viên**
   - `W02`: **Tỷ lệ hoàn thành học phần**
   - `W03`: **Xu hướng kết quả học tập**
   - `W04`: **Thống kê theo khoa/lớp**
   - `W14`: **Thông báo học vụ**
   - `W15`: **Công việc ưu tiên**
3. **Frontend Fallback:** Khai báo danh mục `ALL_WIDGET_DEFINITIONS` trong `frontend/src/mock/data.ts` đồng bộ chuẩn 100% tiếng Việt UTF-8.

---

## 4. CHUẨN HÓA HỆ THỐNG TYPOGRAPHY

Đã bổ sung bộ Token Typography chuẩn hóa trong `frontend/src/styles/design-system.css`:

```css
:root {
  /* Font Family thống nhất hỗ trợ tiếng Việt hoàn hảo */
  --font-family: 'Be Vietnam Pro', 'Segoe UI', Roboto, Helvetica, Arial, sans-serif;

  /* Typography Scale Tokens */
  --font-size-page-title: 24px;
  --font-size-section-heading: 18px;
  --font-size-card-title: 15px;
  --font-size-body: 14px;
  --font-size-table: 13px;
  --font-size-caption: 12px;
  --font-size-button: 14px;

  --line-height-tight: 1.25;
  --line-height-normal: 1.5;
  --line-height-relaxed: 1.625;
}

body {
  font-family: var(--font-family);
  background-color: var(--bg-body);
  color: var(--text-body);
  line-height: var(--line-height-normal, 1.5);
  -webkit-font-smoothing: antialiased;
  -moz-osx-font-smoothing: grayscale;
  text-rendering: optimizeLegibility;
}

svg text {
  font-family: var(--font-family) !important;
}
```

---

## 5. KIỂM TRA VÀ KHẮC PHỤC HÌNH ẢNH

| Hình ảnh | Đường dẫn / Nguồn | Rủi ro phát hiện | Giải pháp khắc phục |
|---|---|---|---|
| **Ảnh đại diện Sidebar** (`currentUser.avatarUrl`) | `Sidebar.tsx` (Unsplash CDN) | Khi container hoặc máy tính chạy offline không kết nối Internet, ảnh Unsplash sẽ lỗi và hiện icon gãy ảnh. | Đã bổ sung sự kiện `onError` tự động chuyển đổi sang data URI SVG vector User avatar sắc nét, không bao giờ bị vỡ ảnh. |
| **Ảnh đại diện Hồ sơ** (`data.avatarUrl`) | `UserProfileDesk.tsx` | Nguy cơ tương tự khi offline. | Bổ sung fallback `onError` với Avatar SVG vector tròn tiêu chuẩn. |
| **Ảnh khuôn viên trường** (`campus-ictu.jpg`) | `public/images/campus-ictu.jpg` | File tĩnh tồn tại trong `public/images/` dung lượng 306 KB, hiển thị chuẩn `object-position: center 98%`. | Giữ nguyên tệp gốc trong `public/images/campus-ictu.jpg`, đã kiểm tra hiển thị đúng tỷ lệ và sắc nét. |

---

## 6. CHUẨN HÓA ICON VÀ BỐ CỤC

- **Hệ thống Icon:** 100% dùng thống nhất thư viện **`lucide-react`** (phiên bản `0.344.0`), không pha trộn icon library khác.
- **Tính nhất quán Icon:**
  - Thao tác Ghim: `<Pin size={16} />`
  - Thao tác Ẩn: `<EyeOff size={16} />`
  - Đánh giá thích/không thích: `<ThumbsUp size={14} />`, `<ThumbsDown size={14} />`
  - Kéo thả di chuyển: `<GripVertical size={15} />`
  - Bộ chọn & dropdown: `<ChevronDown size={14} />`
  - Xuất báo cáo: `<Download size={15} strokeWidth={2.4} />`
- **Thanh Banner rườm rà phía trên:**
  - Đã loại bỏ các khối giới thiệu data seed dài dòng không cần thiết ở cả 3 vai trò (`LeadershipDashboard`, `LecturerDashboard`, `StudentDashboard`).
  - Giữ lại thanh điều hướng tinh gọn ở góc phải gồm **Bộ chọn học kỳ** và nút **Xuất báo cáo** theo đúng yêu cầu người dùng (`"chi de lai xuat bao cao"`).

---

## 7. RÀ SOÁT CÁC VAI TRÒ & BẢO TOÀN NGHIÊN CỨU

1. **Lãnh đạo (Leadership):**
   - Giữ nguyên 4 StatCards vĩ mô (Tổng SV, Tỷ lệ hoàn thành, GPA trung bình, Top sinh viên).
   - Đầy đủ các biểu đồ thống kê:
     - `W01` Tổng số sinh viên (StatCard Widget).
     - `W02` Tỷ lệ hoàn thành học phần (Donut/Progress).
     - `W03` Xu hướng kết quả học tập (`LineChartWidget` với 2 đường xu hướng điểm và tỷ lệ đạt).
     - `W04` Thống kê theo khoa/lớp (`BarChartWidget` phổ điểm và xếp loại đào tạo).
     - `W14` Thông báo học vụ (`AnnouncementWidget`).
     - `W15` Công việc ưu tiên (`ActivityListWidget`).
2. **Giảng viên (Lecturer):**
   - 4 Teaching StatCards + Grid Widget phục vụ giảng dạy (`W05`, `W06`, `W07`, `W08`, `W09`).
3. **Sinh viên (Student):**
   - 4 Academic StatCards + Bảng điểm, tiến độ tích lũy tín chỉ và lịch học (`W10`, `W11`, `W12`, `W13`).
4. **Bảo toàn cơ chế Nghiên cứu:**
   - Thu thập tương tác người dùng (`logInteraction` / `interactionService`).
   - Các chế độ thích ứng: **D0** (Cố định), **D1** (Theo vai trò), **D2** (Thích ứng theo AI/Behavior).
   - Thao tác ghim / ẩn / kéo thả / đổi kích thước widget qua React-Grid-Layout.

---

## 8. DANH SÁCH FILE ĐÃ THAY ĐỔI

1. `frontend/index.html`: Cập nhật Google Font sang `Be Vietnam Pro` (weights 400, 500, 600, 700, 800).
2. `frontend/src/styles/design-system.css`: Cập nhật `--font-family`, typography scale tokens, `svg text`, kế thừa font cho form controls.
3. `frontend/src/components/layout/RoleHeaderBanner.tsx`: Tinh gọn thanh banner, ẩn khối profile rườm rà, chỉ giữ lại bộ chọn học kỳ và nút hành động xuất báo cáo.
4. `frontend/src/components/layout/Sidebar.tsx`: Bổ sung `onError` SVG data-URI fallback cho ảnh đại diện.
5. `frontend/src/components/widgets/UserProfileDesk.tsx`: Bổ sung `onError` fallback cho ảnh đại diện.
6. `frontend/src/views/LeadershipDashboard.tsx`: Loại bỏ banner thông tin cơ sở dữ liệu xanh rườm rà; giữ bố cục 4 StatCards và DashboardGrid.
7. `frontend/src/views/LecturerDashboard.tsx`: Tinh gọn phần header, loại bỏ banner thông tin thừa.
8. `frontend/src/views/StudentDashboard.tsx`: Tinh gọn phần header, loại bỏ banner thông tin thừa.
9. Database PostgreSQL (`adaptive_dashboard_db`): Chuẩn hóa 15 dòng bảng `"Widgets"` và 4 dòng bảng `"ExperimentTasks"` từ Mojibake về UTF-8 chuẩn.

---

## 9. KẾT QUẢ KIỂM THỬ THỰC TẾ

1. **Build Frontend:**
   - Lệnh: `npm --prefix frontend run build`
   - Kết quả: **Exit code 0**, 2228 modules transformed, hoàn thành không lỗi TypeScript.
2. **Kiểm tra Docker Container:**
   - Container `adaptive_dashboard_frontend` đang chạy healthy trên cổng `3005`.
   - Đã đồng bộ toàn bộ file `dist/` mới nhất vào container Nginx.
3. **Kiểm tra API Thực tế qua Nginx Proxy:**
   - `GET /api/health`: 200 OK.
   - `POST /api/auth/login` (leader.demo): Đăng nhập thành công, phát hành JWT token.
   - `GET /api/dashboard/layout?mode=D1`: Trả về danh sách widget với tiêu đề tiếng Việt chuẩn xác 100%:
     - `W01` $\rightarrow$ **Tổng số sinh viên**
     - `W02` $\rightarrow$ **Tỷ lệ hoàn thành học phần**
     - `W03` $\rightarrow$ **Xu hướng kết quả học tập**
     - `W04` $\rightarrow$ **Thống kê theo khoa/lớp**
     - `W14` $\rightarrow$ **Thông báo học vụ**
     - `W15` $\rightarrow$ **Công việc ưu tiên**

---

## 10. KẾT LUẬN & NGHIỆM THU

- Toàn bộ lỗi font chữ, lỗi lệch dấu tiếng Việt, lỗi hiển thị Mojibake (`Tá»•ng sá»‘ sinh viÃªn`) đã được giải quyết dứt điểm cả ở tầng Database, Backend API và Frontend UI.
- Giao diện Dashboard của Lãnh đạo và các vai trò khác đã trở nên gọn gàng, sạch đẹp, đúng chuẩn thẩm mỹ và đầy đủ biểu đồ trực quan hóa dữ liệu.
- Hệ thống hoạt động ổn định và sẵn sàng phục vụ thực nghiệm.
