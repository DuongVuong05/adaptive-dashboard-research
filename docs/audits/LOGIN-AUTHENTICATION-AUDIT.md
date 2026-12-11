# BÁO CÁO KIỂM TRA TOÀN DIỆN CHỨC NĂNG LOGIN, AUTHENTICATION & PHÂN QUYỀN
**Dự án:** Adaptive Dashboard Research  
**Ngày thực hiện:** 24/11/2026  
**Chuyên gia thực hiện:** Senior Fullstack & Security Engineer  
**Phương pháp:** Static Code Analysis, Architecture Inspection & Database Schema Verification (Read-Only)

---

## 1. Executive Summary (Tóm tắt điều hành)

Hệ thống **Adaptive Dashboard Research** hiện tại là một giải pháp nghiên cứu giao diện thích ứng kết hợp giữa **ASP.NET Core (.NET 10)** ở Backend và **React 19 + TypeScript (Vite)** ở Frontend, lưu trữ dữ liệu trên **PostgreSQL 16**.

Qua kiểm tra toàn diện mã nguồn và cơ sở dữ liệu:
1. **Tầng Database & Data Model:** Đã thiết kế rất bài bản với **ASP.NET Core Identity**, bảng `ApplicationUser` và `ApplicationRole` kế thừa đầy đủ chuẩn bảo mật, hỗ trợ 4 vai trò hệ thống (`ADMIN`, `LEADERSHIP`, `LECTURER`, `STUDENT`), có sẵn trường ẩn danh mã đối tượng nghiên cứu (`AnonymizedSubjectCode` có ràng buộc UNIQUE) và cam kết nghiên cứu (`ResearchConsent`).
2. **Tầng Backend API:** Đã có `AuthController.cs` hỗ trợ `POST /api/auth/login` (kiểm tra tài khoản active, xác thực mật khẩu hash và cấp JWT Token thời hạn 7 ngày), `GET /api/auth/me` và `POST /api/auth/switch-role`. **Tuy nhiên, toàn bộ các Controller nghiệp vụ khác (Dashboard, Interactions, Preferences, Recommendations, Experiments, StudentImport) đều CHƯA đặt thuộc tính `[Authorize]`.** Đồng thời, Backend đang tồn tại cơ chế bypass phát triển qua Header `X-Dev-User-Id` và fallback về một UserId mặc định (`20000000-0000-0000-0000-000000000003`) khi không có Token.
3. **Tầng Frontend:** **Hoàn toàn CHƯA CÓ trang Đăng nhập (Login Page) và Route Guards.** Ứng dụng hiện đang hoạt động ở chế độ client-mock/dev: tự động tải thẳng vào Dashboard, người dùng có thể tùy ý bấm đổi giữa 3 vai trò (Lãnh đạo, Giảng viên, Sinh viên) trên thanh công cụ mà không cần nhập mật khẩu hay gửi token xác thực.
4. **Khả năng nhập người dùng từ Excel:** Backend đã cài đặt sẵn thư viện `ClosedXML` (0.105.1) và có service `ExcelImportService.cs` nhập sinh viên/học phần. Hệ thống hoàn toàn sẵn sàng mở rộng để nhập danh sách người dùng (`Users`) đa vai trò từ Excel vào Identity với các cột theo yêu cầu.

---

## 2. Kiến trúc Authentication hiện tại (Xác thực)

### 2.1. Nền tảng Identity & Cấu hình dịch vụ
- **Thư viện sử dụng:** ASP.NET Core Identity Core kết hợp Entity Framework Core trên PostgreSQL (`Npgsql.EntityFrameworkCore.PostgreSQL`).
- **File triển khai:** [Program.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Program.cs#L24-L36)
  ```csharp
  builder.Services
      .AddIdentityCore<ApplicationUser>(options =>
      {
          options.Password.RequireDigit = true;
          options.Password.RequiredLength = 8;
          options.Password.RequireNonAlphanumeric = true;
          options.Password.RequireUppercase = true;
          options.Password.RequireLowercase = true;
          options.User.RequireUniqueEmail = true;
      })
      .AddRoles<ApplicationRole>()
      .AddEntityFrameworkStores<ApplicationDbContext>();
  ```
- **Đánh giá cấu hình mật khẩu:** Đạt chuẩn độ phức tạp (tối thiểu 8 ký tự, chữ hoa, chữ thường, số, ký tự đặc biệt, email duy nhất).

### 2.2. Cơ chế Xác thực: JWT (JSON Web Token)
- **Phương thức:** Bearer Token. Không sử dụng Cookie hay Session lưu trên RAM server.
- **File triển khai:** [Program.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Program.cs#L37-L55)
  - `DefaultAuthenticateScheme`: `JwtBearerDefaults.AuthenticationScheme`
  - Khóa bí mật JWT: Đang đọc từ cấu hình `_config["Jwt:Key"]`. Nếu thiếu, tự fallback về chuỗi bí mật hardcode `AuthController.SecretKeyDefault` (*Nguy cơ bảo mật cần khắc phục*).
  - Thời hạn Token: **7 ngày** (`DateTime.UtcNow.AddDays(7)` tại [AuthController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs#L80)).
  - Token Claims gồm: `ClaimTypes.NameIdentifier` (UserId), `ClaimTypes.Name`, `ClaimTypes.Email`, `ClaimTypes.Role` (activeRole), và custom claim `activeRole`.

### 2.3. Cơ chế Băm mật khẩu (Password Hashing)
- Sử dụng `IPasswordHasher<ApplicationUser>` (chuẩn PBKDF2 with HMAC-SHA512 / ASP.NET Core Identity Version 3).
- Mật khẩu không lưu dạng plain-text trong cơ sở dữ liệu.

### 2.4. Điểm thiếu sót trong Authentication
1. **Thiếu API Đăng xuất (Logout):** Không có endpoint hủy token phía server (blacklist token hoặc refresh token revocation).
2. **Thiếu API Refresh Token:** Sau 7 ngày, người dùng buộc phải đăng nhập lại, không có cơ chế gia hạn tự động qua refresh token xoay vòng.
3. **Thiếu Khóa tài khoản khi nhập sai nhiều lần:** `AddIdentityCore` không tự động kích hoạt tính năng `LockoutOnFailure`. `AuthController.cs` (dòng 51-56) chỉ so sánh mật khẩu qua `_hasher.VerifyHashedPassword`, không tăng `AccessFailedCount` và không kiểm tra `LockoutEnd`.
4. **Thiếu Đổi/Đặt lại mật khẩu:** Chưa có endpoint `change-password` hoặc `reset-password`.

---

## 3. Kiến trúc Authorization hiện tại (Phân quyền)

### 3.1. Các vai trò được hỗ trợ
Hệ thống định nghĩa 4 mã vai trò trong cơ sở dữ liệu ([IdentityEntities.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/IdentityEntities.cs#L5-L14) và [ApplicationDbContext.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs#L70-L73)):
- **`ADMIN` (Quản trị hệ thống):** Quản lý cấu hình, người dùng, phân quyền widget, xuất dữ liệu nghiên cứu.
- **`LEADERSHIP` (Lãnh đạo Quản lý):** Theo dõi KPI toàn trường, tỷ lệ hoàn thành học phần, thống kê khoa/lớp.
- **`LECTURER` (Giảng viên):** Quản lý lớp phụ trách, tiến độ chấm bài, cảnh báo chuyên cần, lịch giảng dạy.
- **`STUDENT` (Sinh viên):** Điểm cá nhân, tiến độ học tập, bài tập cần nộp, lịch học.

Database có ràng buộc Check Constraint cứng bảo vệ:
```sql
"Code" IN ('ADMIN', 'LEADERSHIP', 'LECTURER', 'STUDENT')
```

### 3.2. Lưu trữ vai trò
- Vai trò được lưu trong bảng `AspNetRoles` (`ApplicationRole`), liên kết với người dùng qua bảng trung gian nhiều-nhiều `AspNetUserRoles` (`ApplicationUserRole`).
- Trường `ActiveRoleId` trên bảng `AspNetUsers` cho phép người dùng có nhiều vai trò chọn vai trò đang hoạt động.

### 3.3. Lỗ hổng Phân quyền nghiêm trọng ở Backend
- Mặc dù `Program.cs` có gọi `builder.Services.AddAuthorization()` và `app.UseAuthorization()`, **NHƯNG KHÔNG CÓ BẤT KỲ CONTROLLER HAY ACTION NÀO ĐƯỢC GẮN THUỘC TÍNH `[Authorize]` hoặc `[Authorize(Roles = "...")]`**.
- Tại tất cả các Controller (`DashboardController`, `InteractionsController`, `PreferencesController`, `RecommendationsController`, `ExperimentsController`):
  Hàm lấy UserId nội bộ được viết như sau:
  ```csharp
  private Guid GetUserId()
  {
      var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
      if (!string.IsNullOrEmpty(claim) && Guid.TryParse(claim, out var uid)) return uid;

      if (Request.Headers.TryGetValue("X-Dev-User-Id", out var devUid) && Guid.TryParse(devUid, out uid))
          return uid;

      return Guid.Parse("20000000-0000-0000-0000-000000000003"); // Hardcoded Lecturer!
  }
  ```
  **Hệ quả:**
  - Bất kỳ ai không cần đăng nhập cũng có thể gửi request đến các API này và mặc nhiên được hệ thống gán danh tính là Giảng viên (`Lecturer Alpha Demo`).
  - Kẻ tấn công có thể chèn Header `X-Dev-User-Id: <Guid-bất-kỳ>` để mạo danh bất kỳ ai trong hệ thống (IDOR / Broken Access Control mức độ CRITICAL).

---

## 4. Database Audit (Cơ sở dữ liệu)

### 4.1. Cấu trúc các bảng liên quan đến Định danh & Phân quyền
Cơ sở dữ liệu PostgreSQL thực tế sử dụng các bảng chuẩn của ASP.NET Core Identity:

| Tên bảng | Số lượng bản ghi hiện tại | Khóa chính (PK) | Khóa ngoại (FK) | Ràng buộc Unique / Constraint |
|---|---:|---|---|---|
| `AspNetRoles` | **4** | `Id (uuid)` | Không | `Code` (UNIQUE), `Name` (UNIQUE), Check Code hợp lệ |
| `AspNetUsers` | **4** | `Id (uuid)` | `ActiveRoleId` -> `AspNetRoles.Id` | `UserName` (UNIQUE), `Email` (UNIQUE), `AnonymizedSubjectCode` (UNIQUE) |
| `AspNetUserRoles` | **4** | `(UserId, RoleId)` | `UserId` -> `AspNetUsers.Id`<br>`RoleId` -> `AspNetRoles.Id` | Khóa chính phức hợp đảm bảo 1 user không bị gán trùng 1 role |
| `AspNetUserClaims` | 0 | `Id (int)` | `UserId` -> `AspNetUsers.Id` | Không |
| `AspNetRoleClaims` | 0 | `Id (int)` | `RoleId` -> `AspNetRoles.Id` | Không |
| `AspNetUserLogins` | 0 | `(LoginProvider, ProviderKey)` | `UserId` -> `AspNetUsers.Id` | Không |
| `AspNetUserTokens` | 0 | `(UserId, LoginProvider, Name)` | `UserId` -> `AspNetUsers.Id` | Không |

### 4.2. Hiện trạng các tài khoản đang có trong Database
Kiểm tra thực tế từ [DatabaseSeeder.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Seeding/DatabaseSeeder.cs#L121-L128) và bảng `AspNetUsers`:
1. `sysadmin` (Mật khẩu: `DemoPass_sysadmin_2026!`) — Role: `Admin`
2. `leader.demo` (Mật khẩu: `DemoPass_leader.demo_2026!`) — Role: `Leadership`
3. `lecturer1.demo` (Mật khẩu: `DemoPass_lecturer1.demo_2026!`) — Role: `Lecturer`
4. `lecturer2.demo` (Mật khẩu: `DemoPass_lecturer2.demo_2026!`) — Role: `Lecturer`

> **Lưu ý quan trọng:** Hiện tại **CHƯA CÓ tài khoản Sinh viên (Student) nào** được lưu trong bảng `AspNetUsers`. Hai biến `Student1UserId` và `Student2UserId` được khai báo nhưng chưa được khởi tạo tài khoản trong DB seed.

### 4.3. Trường quản lý đối tượng nghiên cứu (Participant Management)
- Bảng `AspNetUsers` đã có sẵn:
  - `AnonymizedSubjectCode` (`varchar(50)`, UNIQUE): Dùng để lưu mã ẩn danh (ví dụ `P-STU-001`, `SUBJ_LEAD_01`), đảm bảo tuân thủ đạo đức nghiên cứu HCI/AI, không để lộ thông tin sinh viên thật trong nhật ký tương tác (`UserInteractions`).
  - `ResearchConsent` (`boolean`, NOT NULL, default `false`): Ghi nhận đồng thuận tham gia nghiên cứu.
  - `ResearchConsentAt` (`timestamp with time zone`): Thời điểm cấp quyền thu thập dữ liệu hành vi.
- Có bảng `ExperimentSubjectMappings`: Ánh xạ an toàn giữa `UserId` thật và `ParticipantCode` ẩn danh.

---

## 5. API Audit (Chi tiết các Endpoints liên quan đến Auth & Users)

| HTTP | URL | Request DTO | Response | Auth Req. | Role Req. | File & Dòng |
|---|---|---|---|---|---|---|
| `POST` | `/api/auth/login` | `{ usernameOrEmail, password, requestedRole? }` | `{ token, expiresAt, user: { id, email, fullName, activeRole, roles, researchConsent, participantCode } }` | Anonymous | Mọi user | [AuthController.cs:35](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs#L35) |
| `GET` | `/api/auth/me` | None (Bearer Header hoặc X-Dev-User-Id) | `{ id, email, fullName, activeRole, roles, researchConsent, participantCode }` | Bearer (Có bypass header) | Bất kỳ | [AuthController.cs:116](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs#L116) |
| `POST` | `/api/auth/switch-role` | `{ roleId }` | `{ success: true, activeRoleId }` | Bearer | Role được gán | [AuthController.cs:159](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs#L159) |
| `POST` | `/api/students/import` | `multipart/form-data` (`file`, `dryRun`) | `{ success, dryRun, message, summary, errors, importedStudentCodes }` | **Không có (Anonymous!)** | **Không kiểm tra!** | [StudentImportController.cs:40](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/StudentImportController.cs#L40) |
| `GET` | `/api/students/import/template` | None | File stream `student_import.xlsx` | Anonymous | Bất kỳ | [StudentImportController.cs:25](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/StudentImportController.cs#L25) |
| `POST` | `/api/auth/logout` | — | — | **Chưa triển khai** | — | — |
| `POST` | `/api/auth/register` | — | — | **Chưa triển khai** | — | — |
| `POST` | `/api/auth/refresh-token`| — | — | **Chưa triển khai** | — | — |
| `POST` | `/api/auth/change-password`| — | — | **Chưa triển khai** | — | — |
| `GET/POST`| `/api/users (CRUD)` | — | — | **Chưa triển khai** | — | — |

---

## 6. Frontend Login Audit (Giao diện & Quản lý phiên)

### 6.1. Hiện trạng Trang Đăng nhập (Login Page)
- **Kiểm tra file:** Trong toàn bộ thư mục `frontend/src/` **CHƯA CÓ trang `LoginPage.tsx` hay Form đăng nhập**.
- **Luồng khởi chạy:** [App.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/App.tsx#L12-L42) trực tiếp render `<AppContent />` gồm `<Sidebar />`, `<Header />` và các view Dashboard.
- **Không có Route Guard:** Không sử dụng thư viện định tuyến như `react-router-dom` để tạo `<ProtectedRoute>` hay kiểm tra token trước khi tải trang.

### 6.2. Quản lý Trạng thái Đăng nhập & Vai trò trên Frontend
- File [authService.ts](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/authService.ts): Đã viết sẵn hàm `login(request)`, `logout()`, `getCurrentUser()`.
  Tuy nhiên, do biến môi trường [`.env.development`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/.env.development#L5) đang để `VITE_USE_MOCK_API=true`, nên `isMockMode()` luôn trả về `true`. Hàm `login()` không hề gọi lên Backend mà trả về token giả lập deterministic (`mock_jwt_token_for_...`).
- File [DashboardContext.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L47-L80):
  - State `currentRole` được lưu trong React State: `useState<UserRole>('LEADERSHIP')`.
  - Đối tượng `currentUser` lấy trực tiếp từ từ điển tĩnh `USER_PROFILES[currentRole]` trong file `mock/data.ts`.
  - Khi người dùng click vào nút đổi vai trò trên thanh Header ([Header.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/Header.tsx#L140-L165)) hoặc Sidebar ([Sidebar.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/Sidebar.tsx#L67-L72)), hàm `setCurrentRole(next)` được gọi và giao diện lập tức đổi sang vai trò khác **mà không có bất kỳ rào cản xác thực nào**.

### 6.3. Xử lý Token & Hết hạn phiên
- File [client.ts](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/client.ts#L72-L78): Đã bắt mã lỗi HTTP `401` và xóa `localStorage.removeItem('adaptive_dashboard_token')` đồng thời kích hoạt sự kiện `window.dispatchEvent(new CustomEvent('auth:unauthorized'))`.
- Tuy nhiên, ở tầng UI không có component nào lắng nghe sự kiện này để chuyển hướng người dùng về màn hình đăng nhập.

---

## 7. Security Audit (Đánh giá Nguy cơ An toàn Thông tin)

Dưới đây là các lỗ hổng an ninh được phát hiện trong mã nguồn hiện tại:

| Mã | Mức độ | Phân loại | Mô tả chi tiết lỗ hổng | Bằng chứng mã nguồn |
|---|---|---|---|---|
| **SEC-01** | **CRITICAL** | Broken Access Control / Auth Bypass | **Thiếu hoàn toàn `[Authorize]` trên tất cả các API nghiệp vụ.** Mọi endpoint đều cho phép truy cập nặc danh. | Toàn bộ `DashboardController.cs`, `InteractionsController.cs`, `PreferencesController.cs`, `RecommendationsController.cs`, `ExperimentsController.cs`, `StudentImportController.cs` |
| **SEC-02** | **CRITICAL** | Privilege Escalation / Impersonation | **Cơ chế Backdoor Debug qua Header `X-Dev-User-Id` và Fallback UserId mặc định.** Bất kỳ ai chỉ cần thêm Header `X-Dev-User-Id: <Guid>` là có thể mạo danh bất kỳ tài khoản nào mà không cần mật khẩu. Nếu không truyền token, hệ thống tự động nhận danh tính là Giảng viên `20000000-0000-0000-0000-000000000003`. | [DashboardController.cs:32-37](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L32-L37), [AuthController.cs:123](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs#L123) |
| **SEC-03** | **HIGH** | Insecure Configuration / Key Exposure | **JWT Secret Key được hardcode làm giá trị mặc định trong source code.** Kẻ tấn công có mã nguồn có thể tự tạo và ký JWT token hợp lệ với bất kỳ quyền nào. | [AuthController.cs:23](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs#L23), [Program.cs:37](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Program.cs#L37) |
| **SEC-04** | **HIGH** | Lack of Brute-force Protection | **Không có Rate Limiting và Lockout khi thử sai mật khẩu.** Kẻ tấn công có thể thực hiện tấn công từ điển / brute-force không giới hạn vào endpoint `/api/auth/login`. | [AuthController.cs:35-56](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs#L35-L56) |
| **SEC-05** | **MEDIUM** | Client-Side Role Manipulation | **Vai trò hiển thị được quản lý hoàn toàn ở State trình duyệt.** Người dùng có thể tự sửa Role từ UI để xem các dashboard mà không cần quyền hạn tương ứng. | [DashboardContext.tsx:47-79](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L47-L79), [App.tsx:26-36](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/App.tsx#L26-L36) |
| **SEC-06** | **MEDIUM** | Insecure Token Storage | **Lưu JWT Token trong `localStorage`**, có nguy cơ bị đánh cắp nếu ứng dụng bị dính lỗi XSS (Cross-Site Scripting). | [client.ts:39](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/client.ts#L39) |
| **SEC-07** | **LOW** | Missing HTTPS Enforcement | `RequireHttpsMetadata = false` trong cấu hình JwtBearer. | [Program.cs:45](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Program.cs#L45) |

---

## 8. Excel Import Readiness (Đánh giá Khả năng Nhập Tài khoản từ Excel)

Mô hình dự kiến: **Quản trị viên tải file `.xlsx` lên → Hệ thống kiểm tra hợp lệ → Tạo tài khoản Identity → Gán vai trò → Lưu cơ sở dữ liệu.**

### 8.1. Các cột dữ liệu theo yêu cầu và khả năng tiếp nhận
Bảng đối chiếu cấu trúc dữ liệu dự kiến:

| Cột trong Excel | Kiểu dữ liệu | Trường tương ứng trong Database (`AspNetUsers` / Identity) | Khả năng tiếp nhận hiện tại | Ghi chú kỹ thuật |
|---|---|---|---|---|
| `UserCode` | String | `UserName` / `NormalizedUserName` | **Có sẵn 100%** | Có index Unique, map trực tiếp vào `ApplicationUser.UserName`. |
| `FullName` | String | `FullName` | **Có sẵn 100%** | Cột `FullName` kiểu `varchar(150)` bắt buộc trong `ApplicationUser`. |
| `Email` | String | `Email` / `NormalizedEmail` | **Có sẵn 100%** | Có index Unique, kiểm tra chuẩn định dạng RFC email. |
| `Role` | String | `AspNetRoles.Name` (`ApplicationRole`) | **Có sẵn 100%** | Chuẩn hóa ánh xạ: `Leader` -> `LEADERSHIP`, `Lecturer` -> `LECTURER`, `Student` -> `STUDENT`. |
| `ClassCode` | String | Bảng `AcademicClasses` | **Có sẵn** | Bảng `AcademicClasses` đã có cột `ClassCode` (UNIQUE). Nếu user là Student, gán vào lớp tương ứng. |
| `FacultyCode` | String | `Department` trong `AspNetUsers` | **Có sẵn** | Lưu mã/tên khoa vào trường `Department` hoặc mở rộng bảng `Faculties`. |
| `ParticipantCode` | String | `AnonymizedSubjectCode` | **Có sẵn 100%** | Cột `AnonymizedSubjectCode` đã có sẵn index Unique trong `ApplicationUser`. |

### 8.2. Đánh giá hạ tầng kỹ thuật Backend
- **Thư viện Excel:** Đã có sẵn thư viện mã nguồn mở chất lượng cao `ClosedXML` (v0.105.1), xử lý mượt mà file `.xlsx`, streaming đọc theo ô (cell-by-cell) tiết kiệm bộ nhớ.
- **Giao dịch nguyên tử (Atomic Transaction):** Service đã có kinh nghiệm sử dụng `_db.Database.CreateExecutionStrategy()` và `BeginTransactionAsync` (tương tự như trong `ExcelImportService.cs`), đảm bảo nếu có bất kỳ dòng nào bị lỗi cấu trúc, toàn bộ quá trình sẽ được Rollback an toàn mà không làm rách dữ liệu.
- **Cơ chế tạo mật khẩu khởi tạo an toàn:**
  - Không hardcode mật khẩu giống nhau cho mọi tài khoản.
  - Sinh mật khẩu ngẫu nhiên an toàn cho từng user (ví dụ `Pass@` + 6 ký tự ngẫu nhiên mã hóa Cryptographic) và xuất kèm file kết quả cho Quản trị viên bàn giao cho người dùng.
  - Thêm cờ `MustChangePasswordOnFirstLogin` (bắt buộc đổi mật khẩu ở lần đăng nhập đầu tiên).

---

## 9. Research Participant Management Readiness (Quản lý Đối tượng Nghiên cứu)

Hệ thống có mức độ sẵn sàng rất cao cho đề tài nghiên cứu khoa học:
1. **Bảo mật danh tính đối tượng nghiên cứu:** Có cột `AnonymizedSubjectCode` (Mã đối tượng ẩn danh). Mọi nhật ký hành vi trong bảng `UserInteractions` có thể liên kết qua mã ẩn danh thay vì tên thật của sinh viên/giảng viên.
2. **Quyền đồng thuận tham gia nghiên cứu (Informed Consent):** Trường `ResearchConsent` kiểu boolean trên `ApplicationUser` cho phép kiểm soát chặt chẽ: chỉ ghi nhận dữ liệu hành vi (`UserInteractions`) nếu người tham gia đã tích chọn đồng ý.
3. **Mô hình thực nghiệm D0 / D1 / D2:** Bảng `ExperimentSessions` và `ExperimentTasks` đã liên kết trực tiếp với `UserId` và `ParticipantCode` để phục vụ thực nghiệm so sánh 3 điều kiện giao diện.

---

## 10. Danh sách Phát hiện & Vấn đề (Findings F-01 đến F-08)

| Mã ID | Mức độ | Tên vấn đề | Vị trí File:Line | Ảnh hưởng | Hướng khắc phục | Ưu tiên |
|---|---|---|---|---|---|---|
| **F-01** | **CRITICAL** | Thiếu thuộc tính `[Authorize]` trên các API nghiệp vụ | `Controllers/*.cs` | Người ngoài không cần đăng nhập vẫn gọi được API dữ liệu. | Thêm `[Authorize]` trên cấp Controller, kết hợp Policy phân quyền theo Role. | **P0** |
| **F-02** | **CRITICAL** | Header `X-Dev-User-Id` cho phép mạo danh bất kỳ tài khoản nào | `AuthController.cs:123`, `DashboardController.cs:32` | Bất kỳ ai cũng có thể giả mạo làm Lãnh đạo hoặc Giảng viên khác để xem/sửa dữ liệu. | Gỡ bỏ hoàn toàn logic đọc `X-Dev-User-Id` trên môi trường chuẩn; chỉ lấy UserId từ `User.FindFirst(ClaimTypes.NameIdentifier)`. | **P0** |
| **F-03** | **CRITICAL** | Chưa có giao diện Đăng nhập (Login Page) trên Frontend | `frontend/src/App.tsx:1-48` | Người dùng thật và giảng viên không có chỗ để nhập tài khoản/mật khẩu. | Xây dựng component `LoginPage.tsx`, tích hợp Form validation và lưu JWT token vào state. | **P0** |
| **F-04** | **HIGH** | Chưa có Route Guard và kiểm soát vai trò ở Frontend | `frontend/src/context/DashboardContext.tsx` | Khách truy cập tùy ý bấm chuyển đổi vai trò mà không cần đăng nhập. | Cài đặt `react-router-dom`, tạo `<ProtectedRoute allowedRoles={[...]} />`. | **P0** |
| **F-05** | **HIGH** | JWT Secret Key có fallback hardcode trong source code | `AuthController.cs:23`, `Program.cs:37` | Nguy cơ bị giả mạo chữ ký Token nếu lộ source code. | Đưa Secret Key vào biến môi trường / `appsettings.json`, ném Exception nếu key không được cấu hình hoặc ngắn hơn 32 ký tự. | **P1** |
| **F-06** | **HIGH** | Chưa có tài khoản Sinh viên trong Database Seeder | `DatabaseSeeder.cs:121-128` | Không có sẵn tài khoản mẫu để test vai trò Sinh viên qua API Login. | Bổ sung tài khoản sinh viên mẫu (`student.demo`) vào `DatabaseSeeder.cs`. | **P1** |
| **F-07** | **MEDIUM** | Thiếu cơ chế giới hạn số lần thử mật khẩu sai (Lockout) | `AuthController.cs:51-56` | Dễ bị tấn công vét cạn (brute-force) mật khẩu tài khoản. | Cấu hình `LockoutOptions` trong Identity và sử dụng `UserManager.AccessFailedAsync`. | **P1** |
| **F-08** | **MEDIUM** | Chưa có module Import danh sách Người dùng tổng quát từ Excel | `Services/ExcelImportService.cs` | Hiện tại mới chỉ import được bảng điểm sinh viên, chưa import được tài khoản cán bộ/giảng viên/lãnh đạo từ file Excel người dùng. | Xây dựng thêm endpoint `POST /api/users/import-excel` tiếp nhận danh sách user đa vai trò. | **P2** |

---

## 11. Bảng Chấm Điểm Mức Độ Hoàn Thiện (Scale 0–5)

| Hạng mục | Điểm | Lý do đánh giá |
|---|---:|---|
| **Authentication (Backend)** | **3.0 / 5** | Đã có ASP.NET Core Identity, PasswordHasher chuẩn, API `/api/auth/login` cấp JWT Token 7 ngày. Bị trừ điểm do thiếu Logout, Refresh Token, Rate Limiting và còn fallback secret key. |
| **Authorization (Backend)** | **2.0 / 5** | Database có 4 Roles chuẩn và bảng liên kết `ApplicationUserRole`. Bị trừ điểm nặng do thiếu `[Authorize]` trên các Controller và tồn tại backdoor `X-Dev-User-Id`. |
| **Role Management** | **3.5 / 5** | Phân chia rõ 3 vai trò nghiên cứu (`LEADERSHIP`, `LECTURER`, `STUDENT`) + 1 vai trò hệ thống (`ADMIN`), có Check Constraint chặt chẽ trong PostgreSQL. |
| **Database Design** | **4.5 / 5** | Thiết kế chuẩn mực, quan hệ FK/PK rõ ràng, hỗ trợ UUID, có sẵn các trường nghiên cứu (`AnonymizedSubjectCode`, `ResearchConsent`), schema tách bạch. |
| **Frontend Login** | **1.0 / 5** | Đã viết sẵn file service `authService.ts`, nhưng **chưa có bất kỳ màn hình Login UI hay Form nhập liệu nào**, chưa có cơ chế chặn trang (Route Guards). |
| **API Security** | **1.5 / 5** | Thiếu xác thực bắt buộc trên các endpoint chính, CORS đang mở cho localhost, có nguy cơ IDOR và bypass token. |
| **Excel Import Readiness** | **4.0 / 5** | Đã cài đặt `ClosedXML`, có cấu trúc DTO validation, xử lý transaction nguyên tử tốt. Chỉ cần viết thêm hàm đọc sheet `Users`. |
| **Research Participant Management** | **4.5 / 5** | Có sẵn `AnonymizedSubjectCode`, cờ cam kết nghiên cứu `ResearchConsent`, liên kết an toàn giữa tài khoản và session thực nghiệm. |
| **TỔNG THỂ HỆ THỐNG** | **3.0 / 5** | **Khung nền tảng Database & Model đạt chất lượng cao; Phần kết nối Login UI ở Frontend và siết chặt bảo mật Backend cần được hoàn thiện.** |

---

## 12. Đề xuất Kiến trúc Mục tiêu (Target Architecture)

Áp dụng mô hình **Modular Monolith** an toàn, hiệu quả, không làm phức tạp hóa hệ thống nghiên cứu:

```mermaid
flowchart TD
    subgraph Frontend["Frontend React 19 + TypeScript"]
        LP[Màn hình Đăng nhập<br/>LoginPage.tsx] -->|POST Credentials| AS[authService.ts]
        AS -->|Lưu JWT Token| LS[(Auth Context / Secure Storage)]
        LS --> RG{Route Guard<br/>RoleProtectedRoute}
        RG -->|Role = LEADERSHIP| VD1[LeadershipDashboard]
        RG -->|Role = LECTURER| VD2[LecturerDashboard]
        RG -->|Role = STUDENT| VD3[StudentDashboard]
        RG -->|Role = ADMIN| VDA[AdminUserManagement & Excel Import]
    end

    subgraph Backend["ASP.NET Core Web API"]
        JWT[JwtBearer Middleware] -->|Xác thực Token| SEC[Role-Based Authorization Policy]
        SEC --> C1[DashboardController<br/>[Authorize]]
        SEC --> C2[InteractionsController<br/>[Authorize]]
        SEC --> C3[StudentImportController<br/>[Authorize(Roles='Admin')]]
        SEC --> C4[UserImportController<br/>[Authorize(Roles='Admin')]]
    end

    subgraph Database["PostgreSQL 16"]
        C3 & C4 -->|Atomic Transaction| DB[(AspNetUsers & AspNetRoles)]
        C1 & C2 --> DB
    end

    AS -->|API Request + Bearer Token| JWT
```

---

## 13. Lộ trình Khắc phục và Triển khai (P0 / P1 / P2)

### Giai đoạn P0 – Khắc phục Bảo mật Cốt lõi & Xây dựng Login (Cần làm ngay)
1. **Backend:** 
   - Loại bỏ hoàn toàn header `X-Dev-User-Id` và fallback UserId hardcode trong tất cả các controller.
   - Thêm thuộc tính `[Authorize]` trên `DashboardController`, `InteractionsController`, `PreferencesController`, `RecommendationsController`, `ExperimentsController`.
   - Bảo vệ endpoint Import dữ liệu bằng quyền `[Authorize(Roles = "Admin,Leadership")]`.
2. **Frontend:**
   - Xây dựng component `LoginPage.tsx`: Form nhập Username/Email và Password, nút hiện/ẩn mật khẩu, hiển thị thông báo lỗi khi sai thông tin.
   - Xây dựng `AuthContext`: Quản lý trạng thái `isAuthenticated`, `currentUser`, `activeRole`, token và hàm `logout()`.
   - Thêm cơ chế bảo vệ giao diện: Khi chưa đăng nhập, tự động chuyển về trang Login; đăng nhập xong tự chuyển đến đúng Dashboard theo vai trò.

### Giai đoạn P1 – Hoàn thiện Quản lý Tài khoản & Phân quyền
1. Thêm tài khoản Sinh viên mẫu (`student.demo` / mật khẩu an toàn) vào `DatabaseSeeder.cs` để phục vụ demo đăng nhập tức thì cho cả 3 vai trò.
2. Thêm endpoint `POST /api/auth/logout` và `POST /api/auth/change-password`.
3. Bổ sung cơ chế khóa tài khoản tạm thời nếu đăng nhập sai quá 5 lần liên tiếp.

### Giai đoạn P2 – Mở rộng Module Nhập Người dùng từ Excel
1. Xây dựng endpoint `POST /api/users/import-excel` và `GET /api/users/import-template`.
2. Hỗ trợ import danh sách cán bộ, giảng viên, sinh viên hàng loạt với các cột: `UserCode`, `FullName`, `Email`, `Role`, `ClassCode`, `FacultyCode`, `ParticipantCode`.
3. Tự động sinh mật khẩu khởi tạo an toàn và xuất file báo cáo kết quả kèm mật khẩu cho quản trị viên.

---

## 14. Danh sách File Cần Sửa ở Giai đoạn Triển khai Tiếp theo

### Backend:
1. `backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs`: Bổ sung endpoint logout, change-password, gỡ bỏ `X-Dev-User-Id`.
2. `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs`: Thêm `[Authorize]`, chuẩn hóa `GetUserId()`.
3. `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs`: Thêm `[Authorize]`, chuẩn hóa `GetUserId()`.
4. `backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs`: Thêm `[Authorize]`, chuẩn hóa `GetUserId()`.
5. `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs`: Thêm `[Authorize]`, chuẩn hóa `GetUserId()`.
6. `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`: Thêm `[Authorize]`, chuẩn hóa `GetUserId()`.
7. `backend/AdaptiveDashboard.Backend/Controllers/StudentImportController.cs`: Thêm `[Authorize(Roles = "Admin,Leadership")]`.
8. `backend/AdaptiveDashboard.Backend/Services/ExcelImportService.cs`: Bổ sung logic import đa vai trò (`Users`).
9. `backend/AdaptiveDashboard.Backend/Seeding/DatabaseSeeder.cs`: Bổ sung tài khoản sinh viên mẫu.

### Frontend:
1. `frontend/src/views/LoginPage.tsx` *(Tạo mới)*: Giao diện form đăng nhập chuyên nghiệp.
2. `frontend/src/context/AuthContext.tsx` *(Tạo mới)*: Quản lý đăng nhập, lưu token thật từ Backend.
3. `frontend/src/components/auth/ProtectedRoute.tsx` *(Tạo mới)*: Kiểm tra quyền truy cập theo vai trò.
4. `frontend/src/App.tsx`: Tích hợp màn hình Login và điều hướng Dashboard theo phiên đăng nhập thật.
5. `frontend/src/components/layout/Header.tsx` & `Sidebar.tsx`: Chuyển nút Đăng xuất thành chức năng đăng xuất thật, vô hiệu hóa việc tùy tiện đổi vai trò khi chưa đăng nhập đúng quyền.

---

## 15. Kết luận Bắt buộc (Trả lời 6 Câu hỏi Trọng tâm)

### Câu 1: Hệ thống hiện tại đã có chức năng Login hoàn chỉnh chưa?
> **Trả lời: CHƯA HOÀN CHỈNH.**  
> Backend đã có API `POST /api/auth/login` kiểm tra mật khẩu hash và cấp JWT Token, nhưng **Frontend hoàn toàn chưa có trang Đăng nhập (Login Page)**. Ứng dụng hiện đang bỏ qua bước xác thực và hiển thị Dashboard tự do.

### Câu 2: Đã phân quyền chính xác ba vai trò chưa?
> **Trả lời: CHƯA ĐẠT CHUẨN BẢO MẬT.**  
> Trong Database, 3 vai trò (`LEADERSHIP`, `LECTURER`, `STUDENT`) đã được định nghĩa chuẩn xác với Check Constraint. Tuy nhiên, ở tầng Backend API **chưa có thuộc tính `[Authorize]` nào**, và ở tầng Frontend người dùng có thể tự ý chuyển đổi qua lại giữa cả 3 vai trò chỉ bằng 1 cú click mà không cần quyền hạn.

### Câu 3: Có thể dùng tài khoản do giảng viên cung cấp để đăng nhập không?
> **Trả lời: CÓ THỂ Ở TẦNG BACKEND, NHƯNG CHƯA THỂ TRÊN GIAO DIỆN WEB.**  
> Nếu tài khoản của giảng viên được tạo trong Database PostgreSQL, API `/api/auth/login` sẽ xác thực thành công. Nhưng vì Frontend chưa có form đăng nhập, giảng viên hiện tại **không có ô nhập tài khoản và mật khẩu trên trình duyệt**.

### Câu 4: Có thể nhập danh sách người dùng từ Excel không?
> **Trả lời: HOÀN TOÀN KHẢ THI VÀ RẤT DỄ TRIỂN KHAI.**  
> Dự án đã cài sẵn thư viện `ClosedXML` và có sẵn kiến trúc Import nguyên tử trong `ExcelImportService.cs`. Các trường dữ liệu yêu cầu (`UserCode`, `FullName`, `Email`, `Role`, `ClassCode`, `FacultyCode`, `ParticipantCode`) đều đã có bảng/cột tương ứng 100% trong Database. Chỉ cần xây dựng thêm module đọc file Excel người dùng.

### Câu 5: Cần sửa hoặc bổ sung những module nào?
> **Trả lời:**
> 1. Bổ sung **Màn hình Đăng nhập (`LoginPage.tsx`)** và **Route Guard (`ProtectedRoute.tsx`)** ở Frontend.
> 2. Bổ sung thuộc tính **`[Authorize]`** trên toàn bộ 6 Controller của Backend.
> 3. Xóa bỏ lỗ hổng **`X-Dev-User-Id`** và cơ chế fallback ID hardcode.
> 4. Bổ sung module **Import Users từ Excel** (`UserImportController.cs` & `ImportUsersFromExcelAsync`).

### Câu 6: Nên triển khai phần Login, Role và Excel Import theo thứ tự nào?
> **Thứ tự triển khai tối ưu nhất:**
> 1. **Bước 1 (Ưu tiên số 1 - Khóa bảo mật Backend):** Gỡ bỏ `X-Dev-User-Id`, gắn `[Authorize]` cho các API Backend để đảm bảo dữ liệu nghiên cứu không bị truy cập trái phép.
> 2. **Bước 2 (Ưu tiên số 2 - Xây dựng Giao diện Login & Auth State Frontend):** Tạo trang `LoginPage.tsx`, kết nối với API `/api/auth/login`, lưu token thật và điều hướng đúng Dashboard theo vai trò của người đăng nhập.
> 3. **Bước 3 (Ưu tiên số 3 - Hoàn thiện Excel Import Users):** Xây dựng trang Quản trị viên tải file Excel để nạp hàng loạt tài khoản Giảng viên và Sinh viên, tự động sinh mã `ParticipantCode` và mật khẩu bàn giao.
