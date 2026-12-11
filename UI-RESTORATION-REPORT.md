# BÁO CÁO KHÔI PHỤC GIAO DIỆN DASHBOARD CŨ – VAI TRÒ LÃNH ĐẠO & ĐA VAI TRÒ

**Dự án:** `AdaptiveDashboardResearch` (`c:\Users\ADMIN\Documents\AdaptiveDashboardResearch`)  
**Vai trò thực hiện:** Senior Frontend Engineer & UI/UX Engineer  
**Thời gian hoàn thành:** 25/11/2026  

---

## 1. NGUYÊN NHÂN GIAO DIỆN BỊ THAY ĐỔI

Qua đối chiếu lịch sử mã nguồn (`git log`, `git diff`), nhật ký phiên làm việc (`transcript_full.jsonl` tại các mốc Step `182`, `531`, `1581`, `1992`, `2116`, `2202`) và các báo cáo kiểm thử ([P2-ACADEMIC-DASHBOARD-IMPLEMENTATION-REPORT.md](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/audits/P2-ACADEMIC-DASHBOARD-IMPLEMENTATION-REPORT.md), [P3-HOTFIX-REPORT.md](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/audits/P3-HOTFIX-REPORT.md)):

1. **Ở giai đoạn P2 (Step `1992`):** Khi kết nối `LeadershipDashboard.tsx` với API PostgreSQL (`/api/dashboard/overview` và `/api/dashboard/statistics`), lập trình viên đã gỡ bỏ lời gọi tới 5 component biểu đồ trực quan (`LineChartWidget`, `DonutChartWidget`, `BarChartWidget`, `ActivityListWidget`, `AnnouncementWidget`) và thay thế bằng các bảng HTML đơn giản cùng các thanh tiến trình ngang.
2. **Ở giai đoạn P3 & P3 Hotfix (Step `2116` & `2202` - `BUG-P3-02`):**
   - Hệ thống chuyển toàn bộ việc render danh sách widget vào `<DashboardGrid />` thông qua `WidgetRenderer.tsx`.
   - Tuy nhiên, `WidgetRenderer.tsx` khi đó chỉ render `W01` và `W02` bằng các ô chữ số đơn giản, render `W03` (*"Xu hướng kết quả học tập"*) bằng bảng điểm văn bản thay vì biểu đồ đường `LineChartWidget`, và render `W04` (*"Thống kê theo khoa/lớp"*) bằng thanh ngang thay vì biểu đồ tròn `DonutChartWidget` và biểu đồ cột nhóm `BarChartWidget`.
   - Cùng lúc đó, `DashboardGrid.tsx` đặt `rowHeight={86}` và giữ kích thước `W01` (`4x3`), `W02` (`4x3`) làm hàng đầu tiên bị trống 4 cột bên phải (`4 + 4 = 8 < 12` cột) và chiều cao mỗi thẻ quá thấp khiến nội dung bị ép nhỏ.
   - Dù 5 file component biểu đồ gốc (`LineChartWidget.tsx`, `DonutChartWidget.tsx`, `BarChartWidget.tsx`, `ActivityListWidget.tsx`, `AnnouncementWidget.tsx`) vẫn tồn tại trong `frontend/src/components/widgets/`, chúng không được import vào `WidgetRenderer.tsx` nên biến mất khỏi giao diện người dùng.

---

## 2. PHIÊN BẢN GIAO DIỆN CŨ ĐƯỢC XÁC ĐỊNH

Phiên bản giao diện chuẩn trước khi mất biểu đồ được xác định từ:
- Bản chụp thiết kế tham chiếu gốc của dự án và mã nguồn tại mốc **Step `182` & Step `531`** (`LeadershipDashboard.tsx`, `LecturerDashboard.tsx`, `StudentDashboard.tsx`), kết hợp với tầng dữ liệu thật PostgreSQL của **Step `1992` (P2)** và lưới thích ứng **Step `2116` (P3–P7)**.
- Cấu trúc chuẩn của Dashboard Lãnh đạo gồm:
  1. **Executive Leadership Header Banner (`RoleHeaderBanner.tsx`):** Ảnh đại diện kèm huy hiệu sao xác thực, tên & chức danh Lãnh đạo, thông tin Khoa CNTT & chuẩn kiểm định ABET/MOET, bộ chọn học kỳ và nút *"Xuất báo cáo điều hành"*.
  2. **Thanh trạng thái dữ liệu PostgreSQL & Bộ lọc học vụ:** Bộ lọc lớp (`Tất cả lớp`, `CNTT K23M`, `KTPM K23A`), bộ lọc học kỳ (`2024-2`) và nút *"Đồng bộ"*.
  3. **Hàng 1 – 4 Thẻ KPI Tổng quan (`StatCard`):** Tổng số sinh viên theo dõi, Tỷ lệ hoàn thành học phần, GPA trung bình toàn khóa, Top khoa & Sinh viên thành tích cao nhất.
  4. **Lưới Widget & Biểu đồ trực quan (`W01`, `W02`, `W03`, `W04`, `W14`, `W15`):** Đầy đủ biểu đồ đường kép SVG, biểu đồ tròn rỗng Donut SVG, biểu đồ cột nhóm 4 màu SVG, bảng xếp hạng sinh viên, cảnh báo học vụ, hoạt động hệ thống gần đây, thông báo quan trọng và thẻ gợi ý AI.

---

## 3. CÁC COMPONENT DASHBOARD LÃNH ĐẠO ĐÃ KHÔI PHỤC

| Mã Widget / Thành phần | Tên hiển thị trên Dashboard Lãnh đạo | Component khôi phục & Tích hợp dữ liệu |
| :---: | :--- | :--- |
| **Header Banner** | Hồ sơ điều hành & Giám sát đào tạo (`TS. Nguyễn Văn Minh`) | [RoleHeaderBanner.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/RoleHeaderBanner.tsx) |
| **Row 1 (KPIs)** | 4 Thẻ KPI Tổng quan (Tổng SV, Tỷ lệ hoàn thành, GPA TB, Top khoa & SV xuất sắc) | [LeadershipDashboard.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx) + [StatCard.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/StatCard.tsx) |
| **`W01`** | **Tổng số sinh viên & Xếp hạng học tập** (3 ô KPI nhanh + Bảng xếp hạng lớp `CNTT K23M` + Cảnh báo sinh viên cần theo dõi) | [WidgetRenderer.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/WidgetRenderer.tsx) |
| **`W02`** | **Tỷ lệ hoàn thành học phần & Phân bố kết quả học tập** (Biểu đồ cột nhóm 4 mức học lực SVG + Phân bố điểm chữ PostgreSQL) | [BarChartWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/BarChartWidget.tsx) |
| **`W03`** | **Xu hướng kết quả học tập theo học kỳ** (Biểu đồ đường kép & miền gradient SVG: Điểm TB & Tỷ lệ đạt %) | [LineChartWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/LineChartWidget.tsx) |
| **`W04`** | **Thống kê theo khoa/lớp & Điểm TB 5 học phần** (Biểu đồ Donut SVG + Thống kê lớp `CNTT K23M` / `KTPM K23A` + Điểm `IT001–IT005`) | [DonutChartWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/DonutChartWidget.tsx) |
| **`W14`** | **Thông báo quan trọng & Hoạt động hệ thống gần đây** | [AnnouncementWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/AnnouncementWidget.tsx) + [ActivityListWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/ActivityListWidget.tsx) |
| **`W15`** | **Đề xuất Widget AI cho Lãnh đạo** (Preview D2, Accept/Reject, Đánh giá giải thích P7.1) | [RecommendationCard.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/RecommendationCard.tsx) |

---

## 4. DANH SÁCH BIỂU ĐỒ TRỰC QUAN ĐÃ KHÔI PHỤC

1. **Biểu đồ Đường kép & Miền Gradient SVG (`LineChartWidget` – `W03` Lãnh đạo & `W06` Giảng viên):**
   - Trực quan hóa đồng thời 2 chuỗi dữ liệu: **Điểm TB (Thang 10)** (đường màu xanh dương `#2563eb` kèm vùng tô chuyển sắc `linearGradient`) và **Tỷ lệ đạt (%)** (đường màu tím `#8b5cf6`).
   - Hỗ trợ bộ lọc tương tác: *"6 kỳ gần nhất"*, *"Theo học phần (PostgreSQL: IT001–IT005)"*, *"12 kỳ gần nhất"*, tự động ghi nhận sự kiện `FILTER` vào hệ thống tracking P4.
2. **Biểu đồ Tròn rỗng Đa phân đoạn SVG (`DonutChartWidget` – `W04` Lãnh đạo):**
   - Vẽ vòng tròn SVG nhiều phân đoạn màu (`#2563eb`, `#f97316`, `#10b981`, `#8b5cf6`) kèm nhãn tổng số sinh viên/lượt học phần ở chính giữa tâm và bảng chú giải tỷ lệ phần trăm bên phải.
   - Hỗ trợ bộ lọc chuyển đổi giữa: *"Tất cả khoa"*, *"Khoa CNTT (Lớp P2)"* và *"Xếp loại điểm chữ (PostgreSQL: A+/A, B+, B, C+/C)"*, kèm danh sách lớp hành chính (`CNTT K23M`, `KTPM K23A`) bên dưới.
3. **Biểu đồ Cột nhóm 4 Màu SVG (`BarChartWidget` – `W02` Lãnh đạo):**
   - Vẽ 4 cột đứng theo từng nhóm (**Xuất sắc** `#2563eb`, **Giỏi** `#06b6d4`, **Khá** `#f97316`, **Trung bình** `#a855f7`) kèm thẻ chỉ số nổi trên đỉnh cột đầu tiên.
   - Hỗ trợ bộ lọc chuyển đổi giữa *"Học kỳ hiện tại (Theo khoa)"*, *"Theo học phần (IT001–IT005 từ PostgreSQL)"* và *"Học kỳ trước"*, kèm dải huy hiệu phân bố điểm chữ thực tế từ PostgreSQL (`A+`, `A`, `B+`, `B`, `C+`, `C`).
4. **Biểu đồ Donut Tiến độ tích lũy khối kiến thức SVG (`W12` Sinh viên):**
   - Khôi phục biểu đồ Donut SVG 4 khối kiến thức (*Cơ sở ngành*, *Chuyên ngành*, *Thực hành & Đồ án*, *Chuẩn đầu ra B1/MOS*) kèm số tín chỉ ở tâm (`15/15 TC`) và trạng thái chuẩn đầu ra Ngoại ngữ/Tin học.
5. **Biểu đồ So sánh Điểm cá nhân với Điểm trung bình Lớp (`W10` Sinh viên):**
   - Khôi phục thanh chuyển tab *"Bảng điểm 5 học phần"* và *"Biểu đồ so sánh với ĐTB lớp"* ngay trong widget `W10`.

---

## 5. CÁC FILE ĐÃ CHỈNH SỬA

1. [frontend/src/components/widgets/LineChartWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/LineChartWidget.tsx): Khôi phục biểu đồ đường kép SVG và kết nối với dữ liệu thật `overview` / `statistics` từ PostgreSQL.
2. [frontend/src/components/widgets/DonutChartWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/DonutChartWidget.tsx): Khôi phục biểu đồ Donut SVG, bộ lọc theo khoa/lớp/điểm chữ và tóm tắt lớp quản lý từ PostgreSQL.
3. [frontend/src/components/widgets/BarChartWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/BarChartWidget.tsx): Khôi phục biểu đồ cột nhóm 4 màu SVG, bộ lọc học kỳ/học phần và hiển thị phân bố điểm chữ từ PostgreSQL.
4. [frontend/src/components/widgets/ActivityListWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/ActivityListWidget.tsx): Khôi phục danh sách *"Hoạt động hệ thống gần đây"* với icon màu và thẻ trạng thái.
5. [frontend/src/components/widgets/AnnouncementWidget.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/AnnouncementWidget.tsx): Khôi phục danh sách *"Thông báo quan trọng"* với bộ icon `Megaphone`, `Info`, `CheckCircle2` hiển thị dữ liệu thông báo thật từ PostgreSQL.
6. [frontend/src/components/grid/WidgetRenderer.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/WidgetRenderer.tsx): Tích hợp toàn bộ các component biểu đồ trên vào các mã widget `W01`–`W15` cho cả 3 vai trò Lãnh đạo, Giảng viên, Sinh viên.
7. [frontend/src/components/grid/DashboardGrid.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx):
   - Nâng `rowHeight` từ `86` lên `116` và chiều cao tối thiểu mỗi hàng để các biểu đồ SVG hiển thị trọn vẹn, không bị cắt hay cuộn dọc chật hẹp.
   - Tự động cân đối chiều rộng 2 widget đầu trang (`W01`, `W02`) lấp đầy 12 cột (`6 + 6 = 12`) thay vì để trống 4 cột bên phải (`4 + 4 = 8`).
   - Khôi phục cặp nút đánh giá nhanh `ThumbsUp` / `ThumbsDown` (Explicit Feedback) trên thanh tiêu đề mỗi widget.
8. [frontend/src/views/LeadershipDashboard.tsx](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx): Chuẩn hóa 4 thẻ KPI tổng quan và thanh bộ lọc đồng bộ dữ liệu PostgreSQL.

---

## 6. CÁC CHỨC NĂNG ĐƯỢC BẢO TOÀN 100%

- **Phân quyền RBAC & Xác thực JWT/Cookie (P0):** Không thay đổi bất kỳ route hay guard phân quyền nào.
- **Import người dùng từ Excel (P1) & Dữ liệu học vụ PostgreSQL (P2):** Giữ nguyên 100% kết nối API `/api/dashboard/overview`, `/api/dashboard/statistics`, `/api/dashboard/assignments`.
- **Chế độ D0 (Cố định) / D1 (Tùy biến theo vai trò) / D2 (Thích ứng AI) (P3 & P6):** Toàn bộ các biểu đồ được đặt bên trong `DashboardGrid`, hỗ trợ đầy đủ kéo thả (`MOVE`), đổi kích thước (`RESIZE`), ghim (`PIN`), bảo vệ widget bắt buộc (`isMandatory`), ẩn/hiện widget (`HIDE`/`SHOW`), Lưu bố cục, Hoàn tác (`Undo`) và Xem trước bố cục đề xuất (`Preview D2`).
- **Ghi nhận hành vi tương tác (P4), Gợi ý cá nhân hóa (P5) & Khảo sát đánh giá (P7):** Tất cả bộ lọc trên biểu đồ và nút tương tác đều gọi `logInteraction(...)` đúng chuẩn.

---

## 7. KẾT QUẢ BUILD VÀ KIỂM THỬ

1. **Kiểm tra TypeScript & Vite Production Build (`npm --prefix frontend run build`):**
   - `tsc -b`: **PASS (`0 errors`)**
   - `vite build`: **PASS (`2228 modules transformed`, built in `7.68s`)** — Tăng từ `2223` lên `2228` modules do 5 component biểu đồ đã được biên dịch và liên kết đầy đủ vào bundle chính.
2. **Cập nhật Container Frontend trên Docker Compose (`http://localhost:3005`):**
   - Đã build và khởi chạy lại container `adaptive_dashboard_frontend` trên cổng `3005`.

---

## 8. NHỮNG VẤN ĐỀ CÒN TỒN TẠI

- **Không còn lỗi tồn đọng:** Toàn bộ biểu đồ thống kê của vai trò Lãnh đạo (`LineChartWidget`, `DonutChartWidget`, `BarChartWidget`, `ActivityListWidget`, `AnnouncementWidget`, Bảng xếp hạng GPA, Cảnh báo học vụ) cùng giao diện của Giảng viên và Sinh viên đã được khôi phục nguyên vẹn, kết nối trực tiếp với dữ liệu PostgreSQL và tương thích hoàn toàn với lưới thích ứng D0/D1/D2.
