# W08 – THIẾT KẾ DỮ LIỆU TỔNG HỢP (SYNTHETIC DATA) & ĐỒNG BỘ DỮ LIỆU NGHIỆP VỤ

**Dự án:** Adaptive Dashboard Research  
**Giai đoạn:** Phase 4.2B – Wave 2 Preparation (**STRICT READ-ONLY DESIGN – CHƯA CHẠY SEEDER HAY GHI DB**)  
**Phạm vi:** Thiết kế dữ liệu tổng hợp (100% synthetic, không thông tin cá nhân thật) để giải quyết triệt để lỗ hổng `W08` (0 SV nguy cơ), đồng thời bảo đảm tính nhất quán liên hoàn trên `W01–W15` và giải quyết nút thắt cấp phát dữ liệu cho tài khoản thí sinh `LECTURER`/`STUDENT`.

---

## 1. PHÂN TÍCH HIỆN TRẠNG LỖ HỔNG DỮ LIỆU TRONG `AcademicP2Seeder.cs`

Qua kiểm toán trực tiếp `AcademicP2Seeder.cs` và `DashboardController.cs`, tồn tại **4 lỗ hổng dữ liệu thực tế** cần xử lý đồng bộ:

1. **`W08` (Sinh viên có nguy cơ) có `0` sinh viên đạt tiêu chí nguy cơ thật:**
   - Cả 6 sinh viên seed hiện tại (`DTC245200671..942`) đều có `GPA4` từ `2.20` đến `3.88` (`0` sinh viên `WARNING` < 2.00), `AttendanceRate` từ `88%` đến `98%` (`0` sinh viên vắng > 20%), và điểm từng môn từ `5.5` đến `9.5` (`0` sinh viên điểm < 4.0, `0` môn rớt).
   - `DashboardController.cs:1274-1293` đang phải dùng heuristic nới lỏng `Gpa10 < 7.0 || LowestCourseScore <= 6.0` trả về 2 sinh viên `NORMAL` (`6.10` và `6.60`), **không khớp tiêu chí của `T3` ("vắng trên 20% và điểm quá trình dưới 4.0")** và khiến `kpis.warningCount = 0`.
2. **Lớp `KTPMK23A` đang có `0` sinh viên (`W04` suy biến):**
   - Toàn bộ 6 sinh viên hiện tại đều nằm trong `CNTTK23M`; `KTPMK23A` có `studentCount = 0`, `GPA4 = 0.00`, làm câu hỏi so sánh lớp `LEA-T4` (`W04`) mất tính phân biệt.
3. **100% bài tập đã chấm (`60/60 GRADED`) và trùng hạn nộp (`W05`, `W06`, `W11`):**
   - Cả 5 môn `IT001..IT005` đều có `gradedRate = 100%` (trừ môn rỗng `SE001` = 0 SV), và `DueDate` bị trùng ngày giữa các môn (`13/11`, `19/11`, `25/11/2026`), khiến `T1` (`W06`), `T4` (`W05`), `STU-T2` (`W11`) thiếu đáp án duy nhất có ý nghĩa nghiệp vụ.
4. **Nút thắt tài khoản thí sinh thật (`LECTURER` & `STUDENT`):**
   - Tất cả tài khoản demo (`lecturer1.demo`, `DTC245200*`) đã bị vô hiệu hóa (`DEMO_DISABLED`).
   - Một tài khoản `LECTURER` mới tạo không có `AdvisorUserId` / `LecturerUserId` sẽ gặp **`403 Forbidden`** ngay khi mở `LecturerDashboard.tsx` (vì frontend gọi `?classCode=CNTTK23M`) và thấy 0 SV/0 môn/0 lịch dạy.
   - Một tài khoản `STUDENT` mới tạo có 0 `Enrollments` và 0 `Grades` nên `W10`, `W11`, `W12` trống hoàn toàn.

---

## 2. TIÊU CHÍ XÁC ĐỊNH SINH VIÊN NGUY CƠ CHUẨN CHO `W08`

Định nghĩa tiêu chí định lượng minh bạch, đồng bộ 100% giữa Database, `DashboardController.cs`, `WidgetRenderer.tsx` và tác vụ `T3`:

| Mức độ cảnh báo | Điều kiện định lượng trên dữ liệu thật | Cờ / Nhãn hiển thị |
|---|---|---|
| **Nguy cơ cao (`AT_RISK` / `WARNING`)** *(đối tượng chính của `W08` và đáp án `T3`)* | Thỏa **ít nhất 1 điều kiện cứng**:<br>1. `AcademicStatus == "WARNING"` (`CurrentGpa < 2.00`), **HOẶC**<br>2. Có ít nhất 1 học phần có **`AttendanceRate < 80.0%` (vắng > 20%) VÀ `MidtermScore < 4.0` (hoặc `TotalScore < 4.0`)** | Badge đỏ: **`Cảnh báo nguy cơ cao`** (`isHighRisk = true`), cộng trực tiếp vào `kpis.warningCount` và `kpis.atRiskCount`. |
| **Cần theo dõi (`WATCH`)** *(tùy chọn hiển thị phụ)* | Không thuộc `AT_RISK`, nhưng có `Gpa10 < 7.0` hoặc có môn `<= 6.0` (2 SV sẵn có hiện tại). | Badge vàng: **`Cần củng cố`** (`isHighRisk = false`) — tách biệt trực quan và số đếm với nhóm `AT_RISK` để không gây hiểu nhầm khi trả lời `T3`. |

> **Tính nhất quán nghiệp vụ:** Cả 3 sinh viên nguy cơ tổng hợp bên dưới được thiết kế để **thỏa đồng thời cả 3 chỉ báo** (`AttendanceRate < 80%`, `MidtermScore/TotalScore < 4.0` ở ≥ 2 học phần, và `CurrentGpa < 2.00` → `AcademicStatus = "WARNING"`), nên **dù đánh giá theo tiêu chí `GPA < 2.0` hay tiêu chí `vắng > 20% & điểm < 4.0`, kết quả truy vấn thực tế từ PostgreSQL đều trả chính xác `3` sinh viên!**

---

## 3. ĐỀ XUẤT DỮ LIỆU TỔNG HỢP (100% SYNTHETIC, PHI CÁ NHÂN)

### 3.1 Nhóm A — 3 Sinh viên Nguy cơ cao tổng hợp vào lớp `CNTTK23M` (cho `W08` / `T3`)
- Sử dụng mã sinh viên tổng hợp tiền tố **`SYN2450`** và họ tên giả lập trung tính (tuyệt đối không dùng tên/email/ngày sinh thật của bất kỳ cá nhân nào). Tài khoản liên kết đặt `AccountStatus = 'DEMO_DISABLED'` (`IsDemoAccount = true`, không thể đăng nhập, chỉ phục vụ dữ liệu học vụ phân tích).

| StudentCode | Họ tên tổng hợp | Lớp | IT001 (Điểm / CC%) | IT002 (Điểm / CC%) | IT003 (Điểm / CC%) | IT004 (Điểm / CC%) | IT005 (Điểm / CC%) | GPA10 | GPA4 | TC Đạt | AcademicStatus | Thỏa tiêu chí W08? |
|---|---|---|---|---|---|---|---|---:|---:|---:|---|---|
| `SYN2450001` | Sinh viên Mẫu Cảnh báo 01 | `CNTTK23M` | 3.5 (F) / **72%** | 4.5 (D) / 82% | **3.0 (F) / 68%** | **3.2 (F) / 70%** | 5.0 (D+) / 84% | **3.84** | **0.50** | 6/15 | **`WARNING`** | **CÓ** (3 môn <4.0 & vắng >20%, GPA4 < 2.0) |
| `SYN2450002` | Sinh viên Mẫu Cảnh báo 02 | `CNTTK23M` | 5.0 (D+) / 85% | **3.5 (F) / 74%** | **2.8 (F) / 65%** | **3.8 (F) / 76%** | 4.5 (D) / 80% | **3.92** | **0.50** | 6/15 | **`WARNING`** | **CÓ** (3 môn <4.0 & vắng >20%, GPA4 < 2.0) |
| `SYN2450003` | Sinh viên Mẫu Cảnh báo 03 | `CNTTK23M` | 5.5 (C) / 86% | 5.0 (D+) / 82% | **3.2 (F) / 71%** | **3.5 (F) / 75%** | 4.2 (D) / 80% | **4.28** | **0.90** | 9/15 | **`WARNING`** | **CÓ** (2 môn <4.0 & vắng >20%, GPA4 < 2.0) |

*(Tất cả bản ghi điểm quá trình `MidtermScore` của các môn F đều `< 4.0`, `IsPassed = false`, và có bài tập trạng thái `PENDING` / `LATE` khớp logic thực tế.)*

### 3.2 Nhóm B — 3 Sinh viên Tổng hợp vào lớp `KTPMK23A` (cho `W04` / `LEA-T4` không suy biến)

| StudentCode | Họ tên tổng hợp | Lớp | IT001 | IT002 | IT003 | IT004 | IT005 | GPA10 | GPA4 | TC Đạt | AcademicStatus |
|---|---|---|---|---|---|---|---|---:|---:|---:|---|
| `SYN2451001` | Sinh viên Mẫu KTPM 01 | `KTPMK23A` | 8.5 (A) | 8.0 (B+) | 7.5 (B) | 8.5 (A) | 8.0 (B+) | **8.10** | **3.48** | 15/15 | `NORMAL` |
| `SYN2451002` | Sinh viên Mẫu KTPM 02 | `KTPMK23A` | 7.5 (B) | 8.0 (B+) | 7.0 (B) | 8.0 (B+) | 7.5 (B) | **7.60** | **3.20** | 15/15 | `NORMAL` |
| `SYN2451003` | Sinh viên Mẫu KTPM 03 | `KTPMK23A` | 7.0 (B) | 7.5 (B) | 6.8 (C+) | 7.5 (B) | 7.2 (B) | **7.20** | **2.90** | 15/15 | `NORMAL` |

- Bổ sung 5 ca lịch học tổng hợp (`TeachingSchedules`) cho lớp `KTPMK23A` (phòng `C201`, `C202`, `Lab B105`) để mọi sinh viên gán vào `KTPMK23A` cũng có dữ liệu `W13` đầy đủ.

### 3.3 Chuẩn hóa `DueDate` và Trạng thái Bài tập (`W05`, `W06`, `W11`)
- Tách `DueDate` của bài tập lớn (`a2`) của 5 môn thành **5 ngày khác nhau hoàn toàn** (điều chỉnh tương đối trong tương lai gần so với kỳ thực nghiệm, ví dụ `+3 ngày`, `+5 ngày`, `+7 ngày`, `+10 ngày`, `+12 ngày` kể từ mốc chuẩn, **không trùng ngày**):
  - `IT004-a2`: sớm nhất trong nhóm chưa hoàn tất → `PENDING` ở 3 SV nguy cơ (`SYN2450001..003`) → `IT004` có **tỷ lệ nộp/chấm thấp nhất duy nhất** trên `W06` (`T1`) **và** là **bài tập chưa hoàn tất gần hạn nhất duy nhất** trên `W05` (`T4`).
  - `IT003-a2`: `PENDING` ở 2 SV nguy cơ (`SYN2450001..002`), hạn nộp sau `IT004-a2` 2 ngày.
  - `IT005-a2`: `PENDING` ở 1 SV nguy cơ (`SYN2450001`), hạn nộp sau `IT003-a2` 2 ngày.
  - `IT001-a2`, `IT002-a2`: `100% GRADED` (hoặc 1 bài `SUBMITTED` chờ chấm).

---

## 4. KIỂM CHỨNG TÍNH NHẤT QUÁN LIÊN HOÀN TRÊN TOÀN BỘ WIDGET (`W01–W15`)

Khi áp dụng dữ liệu tổng hợp Mục 3, tất cả các widget truy vấn trực tiếp từ PostgreSQL tự động đồng nhất toán học (không hardcode giá trị giả vào riêng W08):

| Widget | Giá trị truy vấn thực tế sau khi thêm Synthetic Data | Khớp Tác vụ? |
|---|---|---|
| **W01** (Tổng SV) | `totalStudents = 12` (9 `CNTTK23M` + 3 `KTPMK23A`), `honorCount = 2`, `normalCount = 7`, **`warningCount = 3`** | Khớp **`LEA-T1`** (`12`) |
| **W02** (Hoàn thành HP) | Tổng `60` lượt đăng ký (`12 SV × 5 môn`), trong đó `8` lượt điểm F (`IsPassed = false`: 3+3+2 của 3 SV nguy cơ) → `passRate = 52 / 60 = 86.7%` (khác 100%, không thể đoán bừa!) | Khớp **`LEA-T2`** (`86.7% ± 0.5`) |
| **W03** (Xu hướng HP) | Điểm TB 12 SV: `IT001 = 7.00`, `IT002 = 7.04`, **`IT003 = 6.23` (thấp nhất duy nhất)**, `IT004 = 6.75`, `IT005 = 6.87` | Khớp **`LEA-T3`** (`IT003`) |
| **W04** (Khoa/Lớp) | `CNTTK23M`: 9 SV, GPA4 TB = `2.30` (do có 3 SV `WARNING`); **`KTPMK23A`: 3 SV, GPA4 TB = `3.19` (cao hơn rõ rệt!)** | Khớp **`LEA-T4`** (`KTPMK23A`) |
| **W05** (Tiến độ BT) | `[IT004] Bài tập lớn` còn 3 bài `PENDING` và có `DueDate` sớm nhất duy nhất | Khớp **`T4`** (`IT004`) |
| **W06** (Tỷ lệ nộp) | Tỷ lệ nộp/chấm (12 SV × 2 BT = 24 lượt/môn): `IT004` thấp nhất (21/24 = `87.5%`), `IT003` (22/24 = `91.7%`), `IT005` (23/24 = `95.8%`), `IT001/IT002` (`100%`) | Khớp **`T1`** (`IT004`) |
| **W07** (Phân bố điểm) | `IT003` có điểm TB thấp nhất duy nhất (`6.23`) và số điểm F cao nhất (`3` điểm F) | Khớp **`T2`** (`IT003`) |
| **W08** (SV nguy cơ) | Truy vấn thực tế trả đúng **`3` SV `WARNING` / `AT_RISK`** (`SYN2450001`, `SYN2450002`, `SYN2450003`) với đầy đủ `AttendanceRate < 80%`, `MinScore < 4.0`, `GPA4 < 2.0` | Khớp **`T3`** (`3`) |
| **W15** (Việc ưu tiên) | Tự động liệt kê cảnh báo 3 SV nguy cơ + bài tập `PENDING` mới nhất mà không cần sửa logic W15 | Nhất quán 100% |

---

## 5. GIẢI PHÁP CẤP PHÁT DỮ LIỆU CHO TÀI KHOẢN THÍ SINH THẬT (`LECTURER` & `STUDENT`)

Đây là điều kiện tiên quyết để thí sinh thật có thể thực hiện đủ 4 tác vụ trên Dashboard mà không gặp lỗi `403` hay widget trống:

1. **Đối với thí sinh vai trò `LECTURER`:**
   - **Vấn đề hiện tại:** `Course.LecturerUserId` và `AcademicClass.AdvisorUserId` chỉ lưu 1 `Guid` duy nhất (hiện trỏ vào `Lecturer1UserId` / `Lecturer2UserId` đã bị disable), nên không thể gán đồng thời nhiều thí sinh giảng viên vào cùng lớp `CNTTK23M` nếu không có quy tắc rõ ràng!
   - **Đề xuất thiết kế an toàn (chờ người dùng phê duyệt — KHÔNG phá vỡ RBAC Scenario01–08):**
     - **Phương án L1 (Khuyến nghị):** Bổ sung hỗ trợ một cờ/chính sách **Shared Research Benchmark Class** hoặc tạo 1 lớp học phần benchmark nhân bản nhẹ cho từng tài khoản thí sinh `LECTURER` khi Admin kích hoạt chế độ *"Provision Experiment Academic Data"* (ví dụ mỗi thí sinh `PILOT_LEC_01..N` được gán làm `AdvisorUserId` + `LecturerUserId` của một bộ lớp/học phần synthetic riêng mang đúng cấu trúc 5 môn + 3 SV nguy cơ, hoặc dùng bảng liên kết giảng dạy nhiều-nhiều `CourseLecturers` trong tương lai).
     - **Lưu ý bảo toàn RBAC:** Tuyệt đối **KHÔNG** nới lỏng RBAC để giảng viên A đọc lớp thật của giảng viên B (`Phase1RbacDataScopeTests` Scenario01–08 phải giữ 100% PASS!). Việc cấp phát lớp benchmark riêng (`LEC_{code}_CLASS`) cho từng tài khoản thí sinh `LECTURER` vừa bảo toàn 100% cô lập RBAC giữa các giảng viên, vừa đảm bảo `LecturerDashboard.tsx` tự động chọn lớp đầu tiên của chính giảng viên đó (bỏ hardcode `'CNTTK23M'` tại `LecturerDashboard.tsx:18`)!
2. **Đối với thí sinh vai trò `STUDENT`:**
   - Khi tạo/cấp phát tài khoản thí sinh `STUDENT` (qua script/endpoint quản trị thử nghiệm trên DB test), tự động gắn 1 hồ sơ `Student` thuộc lớp `CNTTK23M`, kèm 5 `Enrollments` với điểm phân biệt duy nhất (ví dụ `IT004=9.2, IT001=8.4, IT002=7.8, IT005=7.2, IT003=6.5` → `GPA4=3.26`) và 10 `Grades` trong đó 2 bài `PENDING` (`IT004-a2` hạn sớm nhất, `IT005-a2` hạn sau 4 ngày).
   - **Lưu ý tách biệt với `W01`/`W02`/`W04` của `LEADERSHIP`:** Để việc tạo nhiều thí sinh `STUDENT` không làm méo số liệu mẫu của `LEADERSHIP` (`W01 = 12 SV`), cần chốt hoặc (a) dùng `DYNAMIC_QUERY` chấp nhận số thực tế, hoặc (b) đánh dấu sinh viên benchmark vs sinh viên thí sinh (không khuyến nghị thêm cột phức tạp nếu `DYNAMIC_QUERY` đã xử lý sạch 100%).

---

## 6. NGUYÊN TẮC AN TOÀN DỮ LIỆU

- **100% dữ liệu tổng hợp:** Tiền tố `SYN2450*` / `SYN2451*`, email `@synthetic.adaptivedashboard.local`, không trùng thông tin sinh viên thật, không đăng nhập được (`AccountStatus = 'DEMO_DISABLED'`).
- **Idempotent Seeding:** Kiểm tra tồn tại theo `StudentCode` / `CourseCode` / `TaskCode` trước khi `INSERT` — chạy lại Seeder nhiều lần không tạo bản ghi trùng, không ghi đè dữ liệu nghiên cứu (`ExperimentSessions`, `ExperimentResults`, `UserInteractions`).
- **Phạm vi thực thi dự kiến:** Chỉ triển khai trên **database test cô lập (`adaptive_dashboard_test_isolated`)** trong Batch D sau khi người dùng phê duyệt; **tuyệt đối không đụng live database `adaptive_dashboard_db`**.
