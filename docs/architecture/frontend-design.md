# Frontend Design System & Architecture – Adaptive Dashboard Research

## 1. Tổng quan

Hệ thống Frontend được thiết kế và chuẩn hóa bởi Senior Frontend / UI-UX Engineer theo đúng 3 ảnh mẫu thực tế cho 3 vai trò:
1. **Leadership Dashboard (Lãnh đạo)**: TS. Nguyễn Văn Minh.
2. **Lecturer Dashboard (Giảng viên)**: Thầy Nguyễn Văn Minh.
3. **Student Dashboard (Sinh viên)**: Trần Thị Mai Anh.

Toàn bộ ứng dụng sử dụng chung một **Design System** thống nhất, nhất quán về bảng màu, typography, thẻ card, lưới 12 cột, cơ chế tương tác và thu thập sự kiện hành vi phục vụ thuật toán xếp hạng thích ứng **Role-aware Hybrid Weighted Ranking (`A3`)**.

---

## 2. Design System Tokens (`src/styles/design-system.css`)

### 2.1. Bảng màu chủ đạo (Color Palette)
- **Sidebar Navy**: `#0f172a` (Dark Slate/Navy), active pill `#2563eb`, border `#1e293b`.
- **Nền chính (Body Background)**: `#f4f7fc` (xanh nhạt pastel, êm dịu, không gây chói mắt).
- **Thẻ Card**: Nền `#ffffff`, viền `#e2e8f0`, bo góc `18px`, bóng `0 2px 6px rgba(15, 23, 42, 0.04)`.
- **Thẻ Đề xuất thích ứng (Recommendation Card)**: Nền gradient `linear-gradient(180deg, #ffffff 0%, #faf8ff 100%)`, viền tím `#e0e7ff`, tiêu đề gradient `#7c3aed` ➔ `#2563eb`, nút [Thêm] màu tím `#6366f1`. *(Đề xuất do thuật toán Role-aware Hybrid Weighted Ranking (A3) sinh ra — không phải mô hình AI/học sâu.)*
- **Màu dữ liệu & Trạng thái**:
  - Xanh dương (`#2563eb` / `#eff6ff`): Điểm TB, Số sinh viên, Học phần chính.
  - Tím (`#8b5cf6` / `#faf5ff`): Tỷ lệ đạt, Hoàn thành.
  - Xanh lục (`#10b981` / `#ecfdf5`): Chỉ số tăng trưởng, Tỷ lệ tốt nghiệp, Trạng thái đạt.
  - Cam (`#f97316` / `#fff7ed`): Top khoa, cảnh báo hạn nộp.
  - Vàng badge (`#fef9c3` / `#854d0e`): Tag vai trò Lãnh đạo.

### 2.2. Lưới bố cục Responsive (12-Column Grid)
- Desktop (> 1200px): Lưới 12 cột linh hoạt (`col-3`, `col-4`, `col-5`, `col-6`, `col-12`).
- Tablet (768px – 1200px): Tự động co dãn thành 2 cột (`col-6`).
- Mobile (< 768px): Toàn màn hình 1 cột (`col-12`), Sidebar chuyển sang dạng Drawer trượt ngang.

---

## 3. Kiến trúc Component Tái sử dụng

| Component | Đường dẫn | Chức năng & Phạm vi tái sử dụng |
| :--- | :--- | :--- |
| `Header` | `src/components/layout/Header.tsx` | Thanh tìm kiếm bo tròn (`rounded-full`), Chuông thông báo có badge đỏ, Toggle sáng/tối, Dropdown hồ sơ & chuyển vai trò nhanh, nút bật Luồng sự kiện hành vi. |
| `Sidebar` | `src/components/layout/Sidebar.tsx` | Logo tốt nghiệp, Hồ sơ người dùng tại Sidebar (ảnh 1), Menu điều hướng từng vai trò, **Hộp chọn chế độ nghiên cứu D0/D1/D2**, **Hộp chọn vai trò hiện tại**, Đăng xuất & Trợ giúp. |
| `WelcomeBanner` | `src/components/widgets/WelcomeBanner.tsx` | Khung chào mừng 👋 kèm ảnh nền trường đại học mờ, ngày học kỳ hiện tại (`Thứ Hai, 28/04/2025 - HK2 2024-2025`). |
| `StatCard` | `src/components/widgets/StatCard.tsx` | Thẻ thống kê chuẩn hóa với icon màu trong hộp bo tròn, giá trị lớn và badge tăng trưởng `↑ +X%`. |
| `WidgetWrapper` | `src/components/widgets/WidgetWrapper.tsx` | Khung bao bọc mọi widget: hỗ trợ Ghim (`PIN`), Ẩn (`HIDE`), Thích/Không thích (`LIKE`/`DISLIKE`), lọc thời gian (`FILTER`). |
| `RecommendationCard` | `src/components/widgets/RecommendationCard.tsx` | Khung đề xuất Widget thích ứng (Role-aware Hybrid Weighted Ranking A3): hiển thị lý do, độ tương thích `★ 95%`, nút [Thêm] để đưa widget trực tiếp vào Dashboard. |
| `LineChartWidget` | `src/components/widgets/LineChartWidget.tsx` | Biểu đồ đường SVG tương tác với vùng gradient, hiển thị xu hướng điểm học kỳ (Lãnh đạo) hoặc thống kê khóa học (Giảng viên). |
| `DonutChartWidget` | `src/components/widgets/DonutChartWidget.tsx` | Biểu đồ tròn Donut SVG phân bố theo khoa (CNTT, Kinh tế, Ngoại ngữ, Khoa khác). |
| `BarChartWidget` | `src/components/widgets/BarChartWidget.tsx` | Biểu đồ cột nhóm SVG phân bố kết quả Xuất sắc, Giỏi, Khá, Trung bình. |
| `ActivityListWidget` | `src/components/widgets/ActivityListWidget.tsx` | Danh sách hoạt động gần đây với icon màu, mốc thời gian và tag phân loại. |
| `ScheduleWidget` | `src/components/widgets/ScheduleWidget.tsx` | Lịch học tuần này với thẻ ngày T2, T3, T4, thời gian, tên môn học và số phòng. |
| `AnnouncementWidget` | `src/components/widgets/AnnouncementWidget.tsx` | Thông báo học vụ quan trọng với icon loa phát thanh. |
| `TipsBanner` | `src/components/widgets/TipsBanner.tsx` | Banner gợi ý học tập 💡 cho sinh viên. |
| `InteractionDrawer` | `src/components/modals/InteractionDrawer.tsx` | Cửa sổ kiểm tra luồng sự kiện hành vi thời gian thực `(UserId, RoleId, WidgetId, ActionType, OccurredAt)` và hồ sơ sở thích phục vụ thuật toán **Role-aware Hybrid Weighted Ranking (`A3`)** và đánh giá offline. |

---

## 4. Thể hiện Cơ chế Nghiên cứu Thích ứng (D0, D1, D2)

1. **D0 – Fixed Dashboard (Cố định)**:
   - Các widget hiển thị theo vị trí mặc định không cá nhân hóa.
2. **D1 – Role-based Dashboard (Theo vai trò)**:
   - Tự động kích hoạt bộ widget tương ứng với vai trò, các widget bắt buộc (`IsMandatoryForRole`) được ghim mặc định.
3. **D2 – Adaptive Dashboard (Theo vai trò & hành vi ✨)**:
   - Áp dụng lịch sử tương tác: tự động sắp xếp ưu tiên các widget người dùng quan tâm, bảo vệ vị trí các widget đã ghim (`IsPinned`), và hiển thị đề xuất thích ứng (Role-aware Hybrid Weighted Ranking A3) với độ tương thích cao.
4. **Hệ thống theo dõi tương tác (Interaction Tracking)**:
   - Mọi thao tác người dùng (`VIEW`, `CLICK`, `FILTER`, `SEARCH`, `PIN`, `HIDE`, `LIKE`, `DISLIKE`, `ACCEPT_RECOMMENDATION`) đều phát sinh sự kiện kèm `OccurredAt` và `ClientSequence`, sẵn sàng đồng bộ trực tiếp tới Web API `POST /api/interactions` của Backend.
