# PHASE 4.0 — WIDGET AUDIT (W01–W15)

Nguồn so sánh: `DatabaseSeeder.cs:151-171` (seed gốc), `AcademicP2Seeder.cs:750-764` (UPDATE tên sau), `DashboardController.cs:21-38` (StandardWidgetTitles override khi trả API), `WidgetRenderer.tsx` (render thực tế).

---

## 1. BẢNG TỔNG HỢP 15 WIDGET

| Widget | Metadata (DB tên / canonical API tên) | API | Database | Frontend | RBAC | Dữ liệu thật | Kết luận |
|---|---|---|---|---|---|---|---|
| W01 Tổng số sinh viên | DB="Tổng số sinh viên" = API ✓ | `GET /dashboard/overview` | `Students, Courses, AcademicClasses` | StatCard + WidgetRenderer:56-172 | LEADERSHIP, P1, Mandatory | ✓ (seeded) | **PASS** |
| W02 Tỷ lệ hoàn thành học phần | Khớp ✓ | overview + statistics | `Enrollments, Courses, Grades` | BarChartWidget:21-63 | LEADERSHIP, P2, Mandatory | ✓ | **PASS** |
| W03 Xu hướng kết quả học tập | Khớp ✓ | overview + statistics | aggregates — **không có chuỗi thời gian** | LineChartWidget:68-89 | LEADERSHIP, P3 | ⚠ Derived 1 điểm | **PARTIAL** (tên "xu hướng" nhưng không có time-series) |
| W04 Thống kê theo khoa/lớp | Khớp ✓ | overview + statistics | `AcademicClasses, Grades` | DonutChartWidget | LEADERSHIP, P4 | ✓ | **PASS** |
| W05 Tiến độ bài tập | Khớp ✓ | `GET /dashboard/assignments` | `Assignments` | WidgetRenderer:223-292 | LECTURER, P1, Mandatory | ✓ | **PASS** |
| W06 Tỷ lệ nộp bài | Khớp ✓ | overview + statistics + assignments | aggregates | LineChartWidget LECTURER:294-335 | LECTURER, P2 | ⚠ Derived | **PARTIAL** (không historical) |
| W07 Phân bố điểm lớp | Khớp ✓ | statistics | `Grades` | WidgetRenderer:337-397 | LECTURER, P3 | ✓ | **PASS** |
| W08 Sinh viên có nguy cơ | Khớp ✓ | overview (`followUpStudents`) | `Students, Enrollments, Grades` | WidgetRenderer:399-455 | LECTURER, P4, Mandatory | ✓ | **PASS** (nút "Gửi nhắc nhở" chỉ log, không gửi gì) |
| W09 Lịch giảng dạy | Khớp ✓ | overview (`schedules`) | `TeachingSchedules` | WidgetRenderer:457-563 | LECTURER, P5, Mandatory | ✓ | **PASS** |
| W10 Điểm học tập cá nhân | DB="Kết quả học tập cá nhân" ≠ API="Điểm học tập cá nhân" ⚠ | overview (`studentProfile.courses`) | `Students, Enrollments, Grades` (ép claims) | WidgetRenderer:568-693 (bảng điểm môn + so sánh TB lớp) | STUDENT, P1, Mandatory | ✓ | **PARTIAL** — trôi metadata; description DB nói GPA/học phí/học bổng nhưng UI chỉ có bảng điểm |
| W11 Bài tập sắp đến hạn | DB="Tiến độ bài tập cá nhân" ≠ API="Bài tập sắp đến hạn" ⚠ | `GET /dashboard/assignments` | `Assignments` | WidgetRenderer:695-738 | STUDENT, P2, Mandatory | ✓ | **PARTIAL** — trôi metadata; description DB nói có nhận xét GV nhưng UI không hiển thị |
| W12 Tiến độ học tập cá nhân | Khớp ✓ (đã sửa Phase 3.8D) | overview (`studentProfile`) | `Students, Enrollments` | WidgetRenderer:740-861 (tín chỉ/GPA/chuyên cần) | STUDENT, P3 | ✓ | **PASS** (description nói chuẩn đầu ra + đồ thị GPA qua kỳ — UI chưa có: PARTIAL nhẹ) |
| W13 Lịch học | Khớp ✓ (đã sửa Phase 3.8D) | overview (`schedules`) — **chung component với W09** | `TeachingSchedules` | WidgetRenderer:457-563 | STUDENT, P4, Mandatory | ✓ | **PASS** |
| W14 Thông báo | DB="Thông báo & Tin tức" ≠ API="Thông báo" ⚠ | overview (`notifications`) | `Notifications` | AnnouncementWidget:10-28 | 3 role, Mandatory | ✓ | **PARTIAL** — trôi metadata |
| W15 Công việc ưu tiên | Khớp ✓ (đã sửa Phase 3.8D) | **Không có endpoint backend** | — | WidgetRenderer:869-1040 (tự tổng hợp client-side) | 3 role, Default (không mandatory) | ⚠ Derived client-side | **PARTIAL** — không có dữ liệu backend; không có logic ưu tiên thật |

## 2. CÁC PHÁT HIỆN CHÍNH

### 2.1 Metadata drift (đã biết từ Phase 3.8, xác nhận lại)

- W10/W11/W14: DB `Name`/`Description` (ghi bởi `AcademicP2Seeder.cs:758-761`) **khác** với canonical title trả về API (`DashboardController.cs:21-38`) và khác với nội dung thực tế frontend render. Hậu quả: preview layout dùng DB Name (`RecommendationsController.cs:657`) hiển thị tên khác với dashboard.
- W12/W13/W15: đã đồng bộ trong source + test DB cô lập (Phase 3.8D, 65/65 test PASS). **Live DB chưa xác minh.**

### 2.2 Endpoint widget cấu hình là metadata chết

- 14/15 widget có cột `Configuration` trỏ tới `/api/widgets/...` nhưng **không tồn tại handler** — controller widget chỉ có `POST /api/widgets/{widgetCode}/feedback`. Dữ liệu thực tế đến từ 3 endpoint: overview, statistics, assignments.

### 2.3 Các vấn đề chức năng

| # | Widget | Vấn đề |
|---|---|---|
| W-01 | W03, W06 | Tên là "Xu hướng"/biểu đồ đường nhưng chỉ có 1 điểm dữ liệu (không có time-series trong API) — biểu đồ gây hiểu nhầm khoa học |
| W-02 | W09/W13 | Dùng chung component + cùng nguồn `overview.schedules` — W13 (SV) render đúng dữ liệu sinh viên (backend lọc theo claims) nên không sai dữ liệu, chỉ trùng giao diện |
| W-03 | W15 | Không có bảng `Tasks` hay endpoint ưu tiên — frontend tự "đoán" task từ notifications/assignments/schedules; không có thuật toán ưu tiên (không phải dữ liệu cố định nhưng không phải dữ liệu nghiệp vụ thật) |
| W-04 | W08 | Nút "Gửi nhắc nhở" chỉ log interaction, không gửi email/thông báo gì (`WidgetRenderer.tsx:431`) |
| W-05 | W05 | Nút "Vào sổ điểm" chỉ log (`WidgetRenderer.tsx:269`) |
| W-06 | W10 | "TB lớp" tính sai cho sinh viên (BW-02: query đã lọc về 1 người → TB = điểm chính mình) |
| W-07 | Tất cả | Fallback offline: nếu API layout/widgets lỗi, dashboard render `ALL_WIDGET_DEFINITIONS` (mock) với body rỗng, không báo lỗi — UI tưởng hoạt động (`DashboardContext.tsx:402-436`) |
| W-08 | Tất cả | `errorMessage` của DashboardContext không được component nào hiển thị (`DashboardContext.tsx:789`) |

### 2.4 Empty/Loading/Error state

- **Loading:** có (grid loader card `DashboardGrid.tsx:562-583`; view-level `isLoading`).
- **Error:** view-level có (red card + retry ở 3 dashboard chính); **lỗi layout/preference/recommendation bị nuốt** (silent).
- **Empty:** đa số widget có empty text (W02/W03/W04/W05/W08/W09/W12/W14/W15); W11 render rỗng khi không có assignment.

## 3. KẾT LUẬN WIDGET

- 15/15 widget tồn tại, có RBAC đúng vai trò, có dữ liệu từ DB thật (trừ W15 tự tổng hợp).
- Không widget nào dùng dữ liệu hoàn toàn cố định (mock chỉ là fallback khi API chết).
- Cần sửa: metadata drift W10/W11/W14 + live DB; time-series cho W03/W06; backend cho W15; TB lớp ở W10.
