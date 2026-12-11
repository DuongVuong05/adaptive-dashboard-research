# BÁO CÁO TRIỂN KHAI P2 – ACADEMIC DATA & DASHBOARD DATA
## Dự án: Adaptive Dashboard Research
**Đường dẫn dự án:** `C:\Users\ADMIN\Documents\AdaptiveDashboardResearch`  
**Cơ sở dữ liệu:** PostgreSQL 16 (`adaptive_dashboard_db` – Môi trường Development/Test cục bộ)  
**Backend:** ASP.NET Core (.NET 10.0), Entity Framework Core, ASP.NET Core Identity, JWT + HttpOnly Cookie  
**Frontend:** React 19 + TypeScript + Vite  

> [!IMPORTANT]
> **Xác nhận phạm vi dữ liệu giả lập (Simulation Disclaimer):**  
> Toàn bộ dữ liệu lớp học (`CNTT K23M`), học phần (`IT001`–`IT005`), điểm số, bài tập, thời khóa biểu và GPA được khởi tạo trong giai đoạn P2 là **dữ liệu giả lập học thuật (simulated academic dataset)** phục vụ phát triển phần mềm, kiểm thử tích hợp và chạy thử nghiệm giao diện thích ứng (D0/D1/D2). Dữ liệu này **không phải** bảng điểm chính thức của cơ sở đào tạo và **không phải** kết quả thực nghiệm nghiên cứu cuối cùng.

---

## 1. HIỆN TRẠNG TRƯỚC TRIỂN KHAI & BẢNG ĐÁNH GIÁ KIẾN TRÚC (BƯỚC 1)

Trước khi thực hiện thay đổi, toàn bộ tài liệu (`.md`, `.docx`, `Danh_Sach_Sinh_Vien.docx`, `Ke_hoach_NCKH_Adaptive_Dashboard.md`, báo cáo P0 & P1) và mã nguồn đã được kiểm tra.

### 1.1. Bảng phân tích thành phần hệ thống trước khi sửa

| Nhóm | Thành phần đã có | Thành phần còn thiếu | Thành phần cần mở rộng / sửa | Nguy cơ ảnh hưởng chức năng cũ & Biện pháp bảo vệ |
|---|---|---|---|---|
| **Database & Entities** | `AcademicClasses`, `Students`, `Courses`, `Enrollments`, `Assignments`, `Grades` trong [`AcademicDemoEntities.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/AcademicDemoEntities.cs) và [`ApplicationDbContext.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs) | Thiếu cột `DateOfBirth`, `Gender` trên `Students`; thiếu bảng `TeachingSchedules` (lịch học/giảng dạy tuần) và `Notifications` (thông báo học vụ W14). | Mở rộng `Student` (`DateOfBirth`, `Gender`), bổ sung `TeachingSchedule` (có Unique Index chống trùng lịch lớp/phòng/giảng viên) và `Notification`. | Không xóa bảng/cột cũ; dùng DDL bổ sung (`ADD COLUMN IF NOT EXISTS`, `CREATE TABLE IF NOT EXISTS`) tương thích 100% với dữ liệu P0/P1. |
| **Seeding (Dữ liệu học vụ P2)** | [`DatabaseSeeder.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Seeding/DatabaseSeeder.cs) khởi tạo 4 Roles (`ADMIN`, `LEADERSHIP`, `LECTURER`, `STUDENT`), 4 tài khoản mẫu và 15 Widgets (`W01`–`W15`). | Chưa có seeder idempotent cho lớp `CNTTK23M`, 6 sinh viên thật từ dòng 49–54 của `Danh_Sach_Sinh_Vien.docx`, 5 học phần `IT001`–`IT005`, điểm số, bài tập và lịch học từ Thứ 2 (`T2`). | Tạo [`AcademicP2Seeder.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs) kiểm tra trùng lặp theo khóa tự nhiên (`ClassCode`, `StudentCode`, `CourseCode`, `(AcademicClassId, DayOfWeekCode, SessionPeriod, Semester)`). | Tuân thủ trigger PostgreSQL trên `AspNetUsers."ActiveRoleId"` (tạo User với `ActiveRoleId = null` → gán `AspNetUserRoles` → cập nhật `ActiveRoleId`) và Composite FK trên `Grades`. |
| **Backend APIs & RBAC** | `GET /api/students/{studentCode}/profile` trong [`StudentImportController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/StudentImportController.cs); `GET /api/dashboard/widgets`, `layout` trong [`DashboardController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs). | Thiếu `GET /api/students`, `GET /api/classes`, `GET /api/courses`, `GET /api/enrollments`, `GET /api/assignments`, `GET /api/grades`, `GET /api/schedules`, `GET /api/schedules/my`, `GET /api/dashboard/overview`, `statistics`, `grades`, `assignments`. | Mở rộng `StudentImportController.cs`, `DashboardController.cs` và tạo mới [`AcademicController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AcademicController.cs), [`SchedulesController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/SchedulesController.cs). | Giữ nguyên toàn bộ route và chữ ký API của P0 (`AuthController`), P1 (`AdminUserImportController`) và P3–P7 (`Interactions`, `Preferences`, `Recommendations`, `Experiments`). |
| **Frontend Dashboards** | [`LeadershipDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx), [`LecturerDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx), [`StudentDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/StudentDashboard.tsx) đang hiển thị trạng thái rỗng (`0 rows`) cố định. | Thiếu service gọi API học thuật/dashboard P2; chưa kết nối dữ liệu thật từ PostgreSQL lên các widget `W01`–`W15`. | Tạo [`academicDashboardService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/academicDashboardService.ts) và kết nối cả 3 Dashboard với loading, error, empty state và bộ lọc lớp/học phần/học kỳ. | Giữ nguyên giao diện Sidebar xanh dương (`#0284c7`), chế độ Sáng/Tối và cơ chế ghi nhận hành vi (`logInteraction`). |

---

## 2. DANH SÁCH FILE ĐÃ THÊM / SỬA

### 2.1. Backend (`.NET 10.0`)
1. **Sửa:** [`backend/AdaptiveDashboard.Backend/Entities/AcademicDemoEntities.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/AcademicDemoEntities.cs) — Bổ sung `DateOfBirth`, `Gender` cho `Student`; thêm entity `TeachingSchedule` và `Notification`.
2. **Sửa:** [`backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs) — Đăng ký `DbSet<TeachingSchedule>`, `DbSet<Notification>` và cấu hình Check Constraints + Unique Indexes.
3. **Thêm mới:** [`backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs) — Seeder idempotent cho schema bổ sung và toàn bộ dữ liệu học vụ P2.
4. **Sửa:** [`backend/AdaptiveDashboard.Backend/Program.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Program.cs) — Gọi `AcademicP2Seeder.EnsureSchemaAndSeedAsync(db)` an toàn khi khởi động.
5. **Sửa:** [`backend/AdaptiveDashboard.Backend/Controllers/StudentImportController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/StudentImportController.cs) — Bổ sung `GET /api/students`, `GET /api/students/{studentCode}` và mở rộng `GET /api/students/{studentCode}/profile`.
6. **Thêm mới:** [`backend/AdaptiveDashboard.Backend/Controllers/AcademicController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AcademicController.cs) — Triển khai `GET /api/classes`, `GET /api/classes/{classCode}`, `GET /api/courses`, `GET /api/enrollments`, `GET /api/assignments`, `GET /api/grades`.
7. **Thêm mới:** [`backend/AdaptiveDashboard.Backend/Controllers/SchedulesController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/SchedulesController.cs) — Triển khai `GET /api/schedules` và `GET /api/schedules/my`.
8. **Sửa:** [`backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs) — Bổ sung `GET /api/dashboard/overview`, `GET /api/dashboard/statistics`, `GET /api/dashboard/grades`, `GET /api/dashboard/assignments`.

### 2.2. Frontend (`React + TypeScript`)
9. **Thêm mới:** [`frontend/src/api/services/academicDashboardService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/academicDashboardService.ts) — Typed API client cho toàn bộ endpoint học vụ và dashboard P2.
10. **Sửa:** [`frontend/src/api/index.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/index.ts) — Export `academicDashboardService`.
11. **Sửa:** [`frontend/src/views/LeadershipDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx) — Kết nối API thật cho Lãnh đạo (`W01`–`W04`, `W14`, `W15`).
12. **Sửa:** [`frontend/src/views/LecturerDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx) — Kết nối API thật cho Giảng viên (`W05`–`W08`, `W15`).
13. **Sửa:** [`frontend/src/views/StudentDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/StudentDashboard.tsx) — Kết nối API thật cho Sinh viên (`W09`–`W15`).

### 2.3. Automated Tests (`xUnit`)
14. **Thêm mới:** [`backend/AdaptiveDashboard.Tests/AcademicDataP2Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/AcademicDataP2Tests.cs) — 15 bài kiểm thử tích hợp P2 trên PostgreSQL thật.

---

## 3. SCHEMA HỌC VỤ & SƠ ĐỒ ERD (BƯỚC 5)

```mermaid
erDiagram
    AspNetUsers ||--o| Students : "UserId (1-1)"
    AspNetUsers ||--o{ AcademicClasses : "AdvisorUserId (1-N)"
    AspNetUsers ||--o{ Courses : "LecturerUserId (1-N)"
    AspNetUsers ||--o{ TeachingSchedules : "LecturerUserId (1-N)"
    AcademicClasses ||--o{ Students : "AcademicClassId (1-N)"
    AcademicClasses ||--o{ TeachingSchedules : "AcademicClassId (1-N)"
    Students ||--o{ Enrollments : "StudentId (1-N)"
    Courses ||--o{ Enrollments : "CourseId (1-N)"
    Courses ||--o{ Assignments : "CourseId (1-N)"
    Courses ||--o{ TeachingSchedules : "CourseId (1-N)"
    Enrollments ||--o{ Grades : "(EnrollmentId, CourseId) Composite FK"
    Assignments ||--o{ Grades : "(AssignmentId, CourseId) Composite FK"

    AcademicClasses {
        uuid Id PK
        varchar ClassCode UK
        varchar ClassName
        varchar Department
        int CohortYear
        uuid AdvisorUserId FK
    }
    Students {
        uuid Id PK
        varchar StudentCode UK
        uuid UserId FK,UK
        uuid AcademicClassId FK
        varchar Major
        varchar DateOfBirth
        varchar Gender
        double CurrentGpa
        int TotalCredits
        varchar AcademicStatus
    }
    Courses {
        uuid Id PK
        varchar CourseCode UK
        varchar CourseName
        varchar Department
        int Credits
        varchar Semester
        uuid LecturerUserId FK
        varchar ScheduleInfo
    }
    Enrollments {
        uuid Id PK
        uuid StudentId FK
        uuid CourseId FK
        double AttendanceRate
        double MidtermScore
        double FinalScore
        double TotalScore
        varchar LetterGrade
        bool IsPassed
    }
    Assignments {
        uuid Id PK
        uuid CourseId FK
        varchar Title
        timestamptz DueDate
        double MaxScore
        double WeightPercent
    }
    Grades {
        uuid Id PK
        uuid EnrollmentId FK
        uuid AssignmentId FK
        uuid CourseId FK
        double Score
        varchar Status
    }
    TeachingSchedules {
        uuid Id PK
        uuid CourseId FK
        uuid AcademicClassId FK
        uuid LecturerUserId FK
        varchar DayOfWeekCode
        int DayOrder
        varchar SessionPeriod
        varchar SessionTitle
        varchar StartTime
        varchar EndTime
        varchar Room
        varchar Semester
    }
    Notifications {
        uuid Id PK
        varchar Title
        varchar Content
        varchar Category
        varchar TargetRole
        varchar TargetClassCode
        timestamptz CreatedAt
    }
```

- **Đánh giá bảng `Faculties`**: Hệ thống hiện tại lưu thông tin Khoa chuẩn hóa tại cột `Department` (`"Khoa Công nghệ thông tin"`) trên `AspNetUsers`, `AcademicClasses` và `Courses`. Để tránh tạo bảng dư thừa hoặc phá vỡ schema P0/P1, thiết kế giữ nguyên mô hình `Department` hiện có và đảm bảo liên kết nhất quán qua `AcademicClasses` và `Courses`.
- **Ràng buộc toàn vẹn nổi bật**:
  - `Grades` sử dụng **Composite Foreign Keys** `(EnrollmentId, CourseId)` và `(AssignmentId, CourseId)` đảm bảo điểm bài tập bắt buộc thuộc cùng một học phần với bản ghi đăng ký học phần.
  - `TeachingSchedules` có 3 **Unique Indexes** chống trùng lịch lớp `(AcademicClassId, DayOfWeekCode, SessionPeriod, Semester)`, chống trùng phòng `(Room, DayOfWeekCode, SessionPeriod, Semester)` và chống trùng giảng viên `(LecturerUserId, DayOfWeekCode, SessionPeriod, Semester)`.

---

## 4. DỮ LIỆU SEED ĐÃ TẠO & GIẢI THÍCH CÔNG THỨC GPA (BƯỚC 2, 3, 4)

### 4.1. Danh sách 6 sinh viên lớp `CNTT K23M` (`CNTTK23M`) và Bảng điểm 5 học phần (`IT001`–`IT005`)

Toàn bộ 6 sinh viên trích xuất chính xác từ dòng 49–54 của tài liệu `Danh_Sach_Sinh_Vien.docx`:

| Hạng | STT gốc | Mã SV (`StudentCode`) | Họ và tên | Ngày sinh | Giới tính | Lớp | IT001 (3TC) | IT002 (3TC) | IT003 (3TC) | IT004 (3TC) | IT005 (3TC) | ĐTB Hệ 10 | GPA Hệ 4.0 | Xếp loại (`AcademicStatus`) |
|---:|---:|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---|
| **#1** | 54 | **`DTC245200671`** | **Dương Văn Vương** | `21/09/2005` | Nam | `CNTTK23M` | **9.5** (A+) | **9.0** (A) | **9.5** (A+) | **9.0** (A) | **9.5** (A+) | **9.30** | **3.88** | `HONORS` (Xuất sắc) |
| **#2** | 53 | `DTC245200717` | Ma Hoàng Vũ | `01/12/2006` | Nam | `CNTTK23M` | 8.5 (A) | 8.0 (B+) | 8.5 (A) | 8.0 (B+) | 8.5 (A) | **8.30** | **3.62** | `HONORS` (Xuất sắc) |
| **#3** | 51 | `DTC245200790` | Hoàng Trí Tường | `19/05/2003` | Nam | `CNTTK23M` | 8.0 (B+) | 8.5 (A) | 7.5 (B) | 8.0 (B+) | 8.0 (B+) | **8.00** | **3.44** | `NORMAL` (Khá/Giỏi) |
| **#4** | 49 | `DTC245200672` | Nguyễn Anh Tuấn | `06/06/2006` | Nam | `CNTTK23M` | 7.5 (B) | 7.0 (B) | 7.5 (B) | 8.0 (B+) | 7.5 (B) | **7.50** | **3.10** | `NORMAL` (Khá) |
| **#5** | 52 | `DTC245200457` | Phùng Đức Việt | `29/10/2006` | Nam | `CNTTK23M` | 6.5 (C+) | 7.0 (B) | 6.0 (C) | 7.0 (B) | 6.5 (C+) | **6.60** | **2.60** | `NORMAL` (Trung bình khá - Cần củng cố IT003) |
| **#6** | 50 | `DTC245200942` | Giàng A Tùng | `01/01/2001` | Nam | `CNTTK23M` | 6.0 (C) | 6.5 (C+) | 5.5 (C) | 6.5 (C+) | 6.0 (C) | **6.10** | **2.20** | `NORMAL` (Trung bình - Cần củng cố IT003) |

### 4.2. Giải thích minh bạch công thức tính GPA của Dương Văn Vương (`DTC245200671`)

Theo đúng yêu cầu mục 4.1 (*"Không được gán trực tiếp GPA 3.85 nếu điểm học phần không thể tạo ra GPA đó theo công thức đang dùng. Nếu không thể đạt chính xác GPA mục tiêu, báo cáo sự khác biệt và lý do"*):

1. **Điểm học phần gốc của Dương Văn Vương**:
   - `IT001` (3 tín chỉ): `9.5`
   - `IT002` (3 tín chỉ): `9.0`
   - `IT003` (3 tín chỉ): `9.5`
   - `IT004` (3 tín chỉ): `9.0`
   - `IT005` (3 tín chỉ): `9.5`
2. **Điểm trung bình tích lũy hệ 10 (`Gpa10`)**:
   $$\text{GPA}_{10} = \frac{3 \times 9.5 + 3 \times 9.0 + 3 \times 9.5 + 3 \times 9.0 + 3 \times 9.5}{15} = \frac{139.5}{15} = \mathbf{9.30 / 10.00}$$
3. **Điểm trung bình tích lũy hệ 4 (`Gpa4`)**:
   - Hệ thống áp dụng thang quy đổi tín chỉ chuẩn có phân biệt mức xuất sắc `A+` ($\ge 9.5 \rightarrow 4.0$) và giỏi `A` ($8.5\text{–}9.4 \rightarrow 3.7$), `B+` ($8.0\text{–}8.4 \rightarrow 3.5$), `B` ($7.0\text{–}7.9 \rightarrow 3.0$), `C+` ($6.5\text{–}6.9 \rightarrow 2.5$), `C` ($5.5\text{–}6.4 \rightarrow 2.0$):
   $$\text{GPA}_{4} = \frac{3 \times (3 \times 4.0) + 2 \times (3 \times 3.7)}{15} = \frac{36.0 + 22.2}{15} = \mathbf{3.88 / 4.00}$$
   - **Lý do chênh lệch `0.03` so với con số minh họa `3.85`**: Với 5 học phần đồng trọng số 3 tín chỉ (mẫu số là 5), trung bình cộng của ba điểm `9.5` và hai điểm `9.0` tạo ra phân số có mẫu số 5 (`19.4 / 5 = 3.88`). Để tránh hardcode sai lệch toán học, hệ thống tính toán động hoàn toàn bằng hàm `AcademicP2Seeder.CalculateStudentGpa(...)`, cho kết quả **`3.88 / 4.00`** (và **`9.30 / 10.00`**), đảm bảo Dương Văn Vương đứng **Hạng #1 tuyệt đối** trong lớp `CNTT K23M`.

### 4.3. Thời khóa biểu tuần lớp `CNTT K23M` (Bắt đầu từ Thứ Hai `T2`)

| Thứ (`DayOfWeekCode`) | Thứ tự (`DayOrder`) | Buổi (`SessionPeriod`) | Giờ học | Mã HP | Tên học phần / Nội dung | Phòng học | Giảng viên phụ trách |
|---|---:|---|---|---|---|---|---|
| **T2** | 2 | Sáng | `07:30 – 11:00` | `IT001` | Lập trình hướng đối tượng | `Phòng A201` | ThS. Trần Thị Giảng Viên 1 (`lecturer1.demo`) |
| **T2** | 2 | Chiều | `13:30 – 17:00` | `IT002` | Cơ sở dữ liệu | `Phòng A201` | ThS. Trần Thị Giảng Viên 1 (`lecturer1.demo`) |
| **T3** | 3 | Sáng | `07:30 – 11:00` | `IT003` | Mạng máy tính | `Phòng A302` | TS. Lê Văn Giảng Viên 2 (`lecturer2.demo`) |
| **T4** | 4 | Chiều | `13:30 – 17:00` | `IT004` | Phát triển ứng dụng Web | `Lab B104` | ThS. Trần Thị Giảng Viên 1 (`lecturer1.demo`) |
| **T5** | 5 | Sáng | `07:30 – 11:00` | `IT005` | Phân tích thiết kế hệ thống | `Phòng A302` | TS. Lê Văn Giảng Viên 2 (`lecturer2.demo`) |
| **T6** | 6 | Sáng | `07:30 – 11:00` | `IT002` | Thực hành cơ sở dữ liệu | `Lab B102` | ThS. Trần Thị Giảng Viên 1 (`lecturer1.demo`) |

---

## 5. DANH SÁCH API P2 & JSON RESPONSE MẪU (BƯỚC 6)

### 5.1. Danh mục API đã triển khai

| Nhóm | HTTP Method & Endpoint | Query Params hỗ trợ | Quyền truy cập & Kiểm soát phạm vi dữ liệu |
|---|---|---|---|
| **Student** | `GET /api/students` | `classCode`, `search` | `LEADERSHIP`/`ADMIN`: toàn trường; `LECTURER`: lớp cố vấn/giảng dạy (`403` nếu truy vấn lớp không phụ trách); `STUDENT`: chỉ bản thân (`403` nếu lọc lớp khác). |
| **Student** | `GET /api/students/{studentCode}` | — | `STUDENT`: chỉ `student.UserId == userId` (`403` nếu xem mã SV khác); `LECTURER`: trong phạm vi phụ trách (`403` nếu ngoài phạm vi); `LEADERSHIP`/`ADMIN`: toàn quyền. |
| **Student** | `GET /api/students/{studentCode}/profile` | — | Như trên; trả về hồ sơ + 5 môn học + điểm thành phần + ĐTB lớp + lịch học tuần. |
| **Academic** | `GET /api/classes` | `classCode` | Lọc theo phạm vi vai trò; `403` nếu Lecturer/Student truy vấn lớp ngoài phạm vi. |
| **Academic** | `GET /api/classes/{classCode}` | — | Chi tiết lớp + danh sách sinh viên và GPA từng sinh viên trong lớp. |
| **Academic** | `GET /api/courses` | `classCode`, `semester` | `LECTURER`: chỉ môn mình dạy; `STUDENT`: chỉ môn đã đăng ký; `LEADERSHIP`: tất cả. |
| **Academic** | `GET /api/enrollments` | `studentCode`, `courseCode`, `classCode` | Kiểm tra sở hữu theo `studentCode` (`403` nếu Student xem người khác) và phạm vi giảng viên (`403` nếu Lecturer xem môn người khác dạy). |
| **Academic** | `GET /api/assignments` | `courseCode`, `classCode` | Trả về danh sách bài tập kèm thống kê nộp/chấm điểm và điểm cá nhân (đối với Student). |
| **Academic** | `GET /api/grades` | `studentCode`, `courseCode`, `classCode` | Bảng điểm học phần và điểm thành phần có kiểm tra quyền sở hữu chặt chẽ. |
| **Dashboard** | `GET /api/dashboard/overview` | `classCode`, `courseCode`, `semester` | Dữ liệu tổng hợp cho `W01`–`W15` (`kpis`, `classSummaries`, `courseSummaries`, `topStudents`, `followUpStudents`, `studentProfile`, `schedules`, `notifications`). |
| **Dashboard** | `GET /api/dashboard/statistics` | `classCode`, `semester` | Phân bố điểm chữ (`letterDistribution`), thống kê điểm từng học phần (`courseStatistics`) và xếp hạng (`studentRanking`). |
| **Dashboard** | `GET /api/dashboard/grades` | `studentCode`, `classCode`, `courseCode` | Điểm cá nhân kèm `classAverages` để vẽ biểu đồ so sánh `W13`. |
| **Dashboard** | `GET /api/dashboard/assignments` | `classCode`, `courseCode` | Tiến độ chấm điểm bài tập (`W07`) và hạn nộp bài tập cá nhân (`W11`). |
| **Schedule** | `GET /api/schedules` | `classCode`, `courseCode`, `semester` | Thời khóa biểu tuần sắp xếp `DayOrder ASC, StartTime ASC` (bắt đầu từ Thứ 2 `T2`). |
| **Schedule** | `GET /api/schedules/my` | — | Lịch học cá nhân (Student) hoặc lịch giảng dạy cá nhân (Lecturer) bắt đầu từ Thứ 2 `T2`. |

### 5.2. JSON Response mẫu (`GET /api/students/DTC245200671/profile`)

```json
{
  "studentId": "74000000-0000-0000-0000-000000000006",
  "studentCode": "DTC245200671",
  "fullName": "Dương Văn Vương",
  "dateOfBirth": "21/09/2005",
  "gender": "Nam",
  "email": "dtc245200671@ictu.edu.vn",
  "classCode": "CNTTK23M",
  "className": "CNTT K23M",
  "department": "Khoa Công nghệ thông tin",
  "major": "Công nghệ thông tin",
  "cohortYear": 2024,
  "currentGpa": 3.88,
  "gpa10": 9.3,
  "totalCredits": 15,
  "academicStatus": "HONORS",
  "enrollments": [
    {
      "courseCode": "IT001",
      "courseName": "Lập trình hướng đối tượng",
      "credits": 3,
      "totalScore": 9.5,
      "gradePoint4": 4.0,
      "classAverageScore": 7.67,
      "letterGrade": "A+",
      "isPassed": true
    }
  ],
  "schedules": [
    {
      "dayOfWeekCode": "T2",
      "dayOrder": 2,
      "sessionPeriod": "Sáng",
      "sessionTitle": "Lập trình hướng đối tượng",
      "courseCode": "IT001",
      "startTime": "07:30",
      "endTime": "11:00",
      "room": "Phòng A201"
    }
  ]
}
```

---

## 6. CƠ CHẾ PHÂN QUYỀN DỮ LIỆU BACKEND (BƯỚC 7)

Mọi endpoint đều xác thực danh tính thực tế qua `await User.GetVerifiedUserAndRoleAsync(_db, ct)` (đối chiếu JWT claim với bảng `AspNetUsers` và `AspNetUserRoles` trong PostgreSQL):

1. **Leader (`LEADERSHIP` / `ADMIN`)**:
   - Truy cập số liệu tổng hợp toàn khoa/trường, danh sách các lớp (`CNTTK23M`, `KTPMK23A`), toàn bộ 6 sinh viên, phân bố điểm chữ và điểm trung bình 5 học phần `IT001`–`IT005`.
2. **Lecturer (`LECTURER`)**:
   - Chỉ được truy cập lớp mình làm cố vấn học tập (`AdvisorUserId == userId`) hoặc lớp có học phần mình trực tiếp giảng dạy (`Course.LecturerUserId == userId`).
   - Ví dụ thực tế được kiểm chứng bằng test tự động: `lecturer2.demo` (dạy `IT003`, `IT005` của lớp `CNTTK23M`) khi truy vấn lớp `KTPMK23A` hoặc bảng điểm môn `IT001` (do `lecturer1.demo` dạy) sẽ bị Backend chặn ngay lập tức với **`403 Forbidden`**.
3. **Student (`STUDENT`)**:
   - Chỉ được xem hồ sơ, đăng ký học phần, điểm số, bài tập và lịch học của chính mình (`student.UserId == userId`).
   - Khi sinh viên `DTC245200671` thay đổi tham số trên URL/query thành `DTC245200672` (`GET /api/students/DTC245200672/profile`, `GET /api/grades?studentCode=DTC245200672`, `GET /api/dashboard/grades?studentCode=DTC245200672`), Backend trả về **`403 Forbidden`**.

---

## 7. MAPPING DỮ LIỆU 15 WIDGET W01–W15 & KẾT NỐI 3 DASHBOARD (BƯỚC 8)

| Mã Widget | Tên Widget | Vai trò | Nguồn API Backend cung cấp dữ liệu | Component hiển thị trên Frontend |
|---|---|---|---|---|
| **W01** | Tổng quan sinh viên theo khoa/lớp | Leader | `GET /api/dashboard/overview` (`kpis`, `classSummaries`) | [`LeadershipDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx) |
| **W02** | Biểu đồ / Bảng GPA trung bình | Leader | `GET /api/dashboard/overview` (`kpis.averageGpa4/10`, `topStudents`) | [`LeadershipDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx) |
| **W03** | Cảnh báo học vụ / Cần theo dõi | Leader | `GET /api/dashboard/overview` (`followUpStudents`) | [`LeadershipDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx) |
| **W04** | Phân bố kết quả học tập | Leader | `GET /api/dashboard/statistics` (`letterDistribution`, `courseStatistics`) | [`LeadershipDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx) |
| **W05** | Lịch giảng dạy tuần này (từ Thứ 2) | Lecturer | `GET /api/dashboard/overview` (`schedules`) & `GET /api/schedules/my` | [`LecturerDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx) |
| **W06** | Phổ điểm lớp học phần phụ trách | Lecturer | `GET /api/dashboard/statistics` (`courseStatistics`) | [`LecturerDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx) |
| **W07** | Tiến độ nộp và chấm bài tập | Lecturer | `GET /api/dashboard/assignments` (`items`) | [`LecturerDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx) |
| **W08** | Danh sách sinh viên cần quan tâm | Lecturer | `GET /api/dashboard/overview` (`followUpStudents`) | [`LecturerDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx) |
| **W09** | Tiến độ học tập & GPA cá nhân | Student | `GET /api/dashboard/overview` (`studentProfile`) | [`StudentDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/StudentDashboard.tsx) |
| **W10** | Điểm học phần của tôi (`IT001`–`IT005`) | Student | `GET /api/dashboard/overview` (`studentProfile.courses`) & `GET /api/dashboard/grades` | [`StudentDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/StudentDashboard.tsx) |
| **W11** | Bài tập sắp đến hạn & Điểm thành phần | Student | `GET /api/dashboard/assignments` (`items`) | [`StudentDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/StudentDashboard.tsx) |
| **W12** | Thời khóa biểu học tập (Thứ 2 – Thứ 6) | Student | `GET /api/dashboard/overview` (`schedules`) & `GET /api/schedules/my` | [`StudentDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/StudentDashboard.tsx) |
| **W13** | So sánh điểm cá nhân với ĐTB lớp | Student | `GET /api/dashboard/overview` (`courses[].classAverageScore`) | [`StudentDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/StudentDashboard.tsx) |
| **W14** | Thông báo học vụ | All Roles | `GET /api/dashboard/overview` (`notifications`) | Cả 3 Dashboard |
| **W15** | Gợi ý cá nhân hóa bố cục AI | All Roles | `GET /api/recommendations` + `RecommendationCard` | [`RecommendationCard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/RecommendationCard.tsx) |

---

## 8. KẾT QUẢ KIỂM THỬ TỰ ĐỘNG (BƯỚC 9)

Toàn bộ **44/44 bài kiểm thử tự động** (`9` test P0 + `20` test P1 + `15` test P2) và quá trình build Production của Frontend (`tsc -b && vite build`) đều **PASS 100% (0 FAIL)**:

| Bộ kiểm thử | File Test | Số lượng Test | Kết quả | Nội dung kiểm chứng |
|---|---|---:|---|---|
| **P0 – Auth & RBAC** | [`AuthAndRbacP0Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/AuthAndRbacP0Tests.cs) | 9 | **9 PASS / 0 FAIL** | Đăng nhập JWT + HttpOnly Cookie, thu hồi token khi Logout, chặn vượt quyền giữa các vai trò. |
| **P1 – Excel User Import** | [`UserExcelImportP1Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/UserExcelImportP1Tests.cs) | 20 | **20 PASS / 0 FAIL** | Tải file mẫu, preview, phát hiện lỗi/trùng mã SV/email/lớp/participantCode, import tạo Identity User. |
| **P2 – Academic & Dashboard Data** | [`AcademicDataP2Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/AcademicDataP2Tests.cs) | 15 | **15 PASS / 0 FAIL** | Kiểm chứng 15 kịch bản P2: lớp `CNTTK23M`, 6 sinh viên, liên kết lớp & Identity, 5 học phần `IT001`–`IT005`, 30 đăng ký học phần, điểm số & GPA cao nhất của Dương Văn Vương (`9.30` / `3.88`), lịch học Thứ 2–Thứ 6 không trùng phòng/giảng viên, API Leader/Lecturer/Student, chặn `403` khi Student xem điểm người khác hoặc Lecturer xem lớp/môn không phụ trách, Empty State và chống trùng lặp khi chạy seed nhiều lần. |
| **Frontend Build** | `npm --prefix frontend run build` | — | **PASS (0 errors)** | Kiểm tra chặt chẽ kiểu dữ liệu TypeScript (`tsc -b`) và đóng gói Vite production bundle. |

---

## 9. CÁC VẤN ĐỀ CÒN TỒN TẠI & LƯU Ý KỸ THUẬT

1. **Khác biệt nhỏ về GPA hệ 4.0 của Dương Văn Vương (`3.88` so với `3.85`)**: Như đã chứng minh tại Mục 4.2, từ 5 điểm học phần `[9.5, 9.0, 9.5, 9.0, 9.5]` với 3 tín chỉ/môn, công thức quy đổi tín chỉ cho ra `3.88/4.00` (và `9.30/10.00`). Hệ thống giữ nguyên giá trị tính từ công thức thật (`3.88`) thay vì gán cứng `3.85`.
2. **Tài khoản đăng nhập của 6 sinh viên lớp `CNTT K23M`**:
   - Mật khẩu mặc định trong môi trường Dev/Test tuân thủ chuẩn P0: `DemoPass_{StudentCode}_2026!` (ví dụ Dương Văn Vương: tên đăng nhập `DTC245200671`, mật khẩu `DemoPass_DTC245200671_2026!`), được băm bằng `PasswordHasher<ApplicationUser>` của ASP.NET Core Identity.

---

## 10. HƯỚNG DẪN CHẠY BACKEND, FRONTEND & KIỂM TRA POSTGRESQL

### 10.1. Chạy Backend API (tự động kiểm tra schema bổ sung & seed dữ liệu P2 idempotent)
```powershell
dotnet run --project backend/AdaptiveDashboard.Backend/AdaptiveDashboard.Backend.csproj
```

### 10.2. Chạy Frontend React + TypeScript
```powershell
npm --prefix frontend run dev
```

### 10.3. Chạy toàn bộ 44 bài kiểm thử P0 + P1 + P2
```powershell
dotnet test backend/AdaptiveDashboard.Tests/AdaptiveDashboard.Tests.csproj --filter "FullyQualifiedName~AcademicDataP2Tests|FullyQualifiedName~AuthAndRbacP0Tests|FullyQualifiedName~UserExcelImportP1Tests"
```

### 10.4. Truy vấn kiểm tra trực tiếp trên PostgreSQL
```sql
SELECT s."StudentCode", u."FullName", s."DateOfBirth", s."Gender", c."ClassCode", s."CurrentGpa", s."TotalCredits", s."AcademicStatus"
FROM "Students" s
JOIN "AspNetUsers" u ON u."Id" = s."UserId"
JOIN "AcademicClasses" c ON c."Id" = s."AcademicClassId"
WHERE c."ClassCode" = 'CNTTK23M'
ORDER BY s."CurrentGpa" DESC;
```
