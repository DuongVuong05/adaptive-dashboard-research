# BÁO CÁO AUDIT HIỆN TRẠNG HỆ THỐNG XÁC THỰC VÀ QUẢN LÝ TÀI KHOẢN (PHASE 1 AUDIT)

**Dự án:** `AdaptiveDashboardResearch`  
**Vai trò:** Senior Backend Engineer + Senior Fullstack Engineer + Security Engineer  
**Ngày thực hiện:** 26/11/2026  

---

## 1. TỔNG QUAN HIỆN TRẠNG (AS-IS STATE)

### 1.1. Backend Authentication & Token Handling
- **Framework:** ASP.NET Core Web API (.NET 10.0), ASP.NET Core Identity Core (`AddIdentityCore<ApplicationUser>`).
- **Lưu trữ Token:** JWT Bearer Token (thuật toán HMAC-SHA256, thời hạn 480 phút) kết hợp 2 kênh vận chuyển:
  1. `Authorization: Bearer <token>` Header.
  2. `HttpOnly`, `SameSite=Lax` Cookie mang tên `adaptive_access_token`.
- **Cơ chế Thu hồi Token:** Đã có `ITokenRevocationService` (InMemory) lưu các `jti` đã bị logout / switch-role.
- **Controller hiện có:** [AuthController.cs](file:///c:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs):
  - `POST /api/auth/login`: Xác thực username/email và password.
  - `POST /api/auth/logout`: Thu hồi `jti` và xóa cookie.
  - `GET /api/auth/me`: Lấy thông tin phiên đăng nhập hiện tại từ Claims + Database.
  - `POST /api/auth/switch-role`: Chuyển vai trò đang hoạt động (nếu user có nhiều role).

### 1.2. Phân quyền vai trò (RBAC)
- **Bảng Roles trong Database:**
  - `ADMIN` (Quản trị hệ thống)
  - `LEADERSHIP` (Lãnh đạo quản lý trường/khoa)
  - `LECTURER` (Giảng viên)
  - `STUDENT` (Sinh viên)
  - Check constraint trên PostgreSQL: `"Code" IN ('ADMIN', 'LEADERSHIP', 'LECTURER', 'STUDENT')`.
- **Chính sách phân quyền (`Program.cs`):**
  - `AdminOnly`: `RequireRole("ADMIN")`.
  - `LeaderOnly`: `RequireRole("LEADERSHIP", "ADMIN")`.
  - `LecturerOnly`: `RequireRole("LECTURER", "ADMIN")`.
  - `StudentOnly`: `RequireRole("STUDENT", "ADMIN")`.

### 1.3. Cơ sở dữ liệu và Entity hiện có
- `ApplicationUser`: Kế thừa `IdentityUser<Guid>`.
  - Thuộc tính sẵn có: `Id`, `UserName`, `Email`, `EmailConfirmed`, `PasswordHash`, `LockoutEnd`, `AccessFailedCount`, `FullName`, `Department`, `ActiveRoleId`, `IsActive`, `AnonymizedSubjectCode`, `ResearchConsent`.
- **Chưa có các bảng:**
  - `AdminLoginOtp` / `LoginOtpChallenge`: Quản lý mã OTP đăng nhập 6 số của Admin.
  - `AccountInvitation`: Quản lý token kích hoạt và mời thành viên qua email.
  - `PasswordResetToken`: Quản lý yêu cầu quên mật khẩu an toàn.

### 1.4. Dịch vụ Email (SMTP)
- **Hiện trạng:** Chưa có dịch vụ gửi Email (`IEmailService`) trong toàn bộ source code Backend.
- **Nhu cầu:** Cần xây dựng `IEmailService` với `SmtpClient` chuẩn của .NET, hỗ trợ template HTML chuyên nghiệp cho:
  1. Email gửi mã OTP đăng nhập cho Admin (hết hạn 5 phút).
  2. Email mời thành viên và liên kết kích hoạt thiết lập mật khẩu (hết hạn 48 giờ).
  3. Email đặt lại mật khẩu khi quên.
  4. Cơ chế dev/fallback logging khi môi trường không cấu hình SMTP thật.

### 1.5. Các tài khoản Demo đang tồn tại trong hệ thống
Các tài khoản demo được seed cố định trong `DatabaseSeeder.cs` và `AcademicP2Seeder.cs`:
1. `sysadmin` (`sysadmin@demo.edu.vn`) - Admin demo (Password: `DemoPass_sysadmin_2026!`).
2. `leader.demo` (`leader@demo.edu.vn`) - Dean Demo Account (Password: `DemoPass_leader.demo_2026!`).
3. `lecturer1.demo` (`lecturer1@demo.edu.vn`) - Lecturer Alpha Demo (Password: `DemoPass_lecturer1.demo_2026!`).
4. `lecturer2.demo` (`lecturer2@demo.edu.vn`) - Lecturer Beta Demo (Password: `DemoPass_lecturer2.demo_2026!`).
5. Các tài khoản sinh viên mẫu: `DTC245200942`, `DTC245200717`,... (Password: `DemoPass_<MSSV>_2026!`).

*Rủi ro phụ thuộc dữ liệu nghiên cứu:*  
`UserId` của các tài khoản này đang được dùng làm khóa ngoại (Foreign Key) tham chiếu trong các bảng lịch sử nghiên cứu:
- `TeachingSchedules` (`LecturerUserId`)
- `Courses` (`LecturerId`)
- `AcademicClasses` (`AdvisorUserId`)
- `UserInteractions` (`UserId`)
- `UserPreferences` (`UserId`)
- `Recommendations` (`UserId`)
- `DashboardLayouts` (`UserId`)  
$\Rightarrow$ **Giải pháp an toàn:** Không xóa cứng (`DELETE`) các bản ghi User này khỏi DB (tránh lỗi vi phạm khóa ngoại và mất dữ liệu đo lường thực nghiệm), mà **vô hiệu hóa triệt để khả năng đăng nhập**: Đặt `IsActive = false`, `LockoutEnd = DateTimeOffset.MaxValue`, xóa trắng `PasswordHash = null`, và gắn cờ `IsDemoAccount = true`. Người dùng không còn bất kỳ khả năng nào đăng nhập vào các tài khoản này.

---

## 2. KẾ HOẠCH NÂNG CẤP VÀ THIẾT KẾ KIẾN TRÚC MỚI (TO-BE ARCHITECTURE)

```mermaid
flowchart TD
    subgraph AdminAuth["Luồng Đăng Nhập Admin (2FA Email OTP)"]
        A1["Admin nhập Email + Password"] --> A2["POST /api/auth/login"]
        A2 --> A3{"Kiểm tra Password & Role ADMIN?"}
        A3 -- Không --> A4["Trả về 401 Unauthorized"]
        A3 -- Đúng --> A5["Sinh OTP 6 số (RandomNumberGenerator)"]
        A5 --> A6["Lưu Hash(OTP) + ChallengeToken vào DB (Hạn 5 phút)"]
        A6 --> A7["Gửi Email chứa OTP tới Admin"]
        A7 --> A8["Trả về requiresOtp=true + challengeToken (Chưa cấp JWT)"]
        A8 --> A9["Admin nhập OTP trên Frontend"]
        A9 --> A10["POST /api/auth/verify-otp (challengeToken, otp)"]
        A10 --> A11{"OTP đúng & chưa hết hạn & < 5 lần thử?"}
        A11 -- Sai --> A12["Tăng attempts, trả về 400 Bad Request"]
        A11 -- Đúng --> A13["Đánh dấu OTP đã dùng, Cấp JWT Access Token"]
        A13 --> A14["Điều hướng Admin Dashboard"]
    end

    subgraph MemberInvite["Luồng Tạo & Kích Hoạt Thành Viên"]
        M1["Admin tạo tài khoản thành viên"] --> M2["POST /api/admin/accounts"]
        M2 --> M3["Tạo User (IsActive=false, EmailConfirmed=false)"]
        M3 --> M4["Sinh InvitationToken ngẫu nhiên 64-char, lưu Hash vào DB"]
        M4 --> M5["Gửi Email kèm link /accept-invitation?token=..."]
        M5 --> M6["Thành viên mở link, kiểm tra token hợp lệ"]
        M6 --> M7["POST /api/auth/accept-invitation (token, password)"]
        M7 --> M8["Lưu PasswordHash, EmailConfirmed=true, IsActive=true"]
        M8 --> M9["Thành viên đăng nhập bằng tài khoản thật"]
    end
```

---

## 3. CÁC THỰC THỂ CẦN BỔ SUNG TRONG DATABASE

### 3.1. Bảng `LoginOtpChallenges`
Lưu trữ các phiên thách thức OTP đăng nhập của Admin:
- `Id`: `Guid` (Primary Key)
- `UserId`: `Guid` (Foreign Key $\rightarrow$ `AspNetUsers.Id`)
- `OtpHashed`: `varchar(128)` (SHA-256 hash của mã OTP 6 số)
- `ChallengeToken`: `varchar(64)` (Token ngẫu nhiên duy nhất cho phiên đăng nhập)
- `Purpose`: `varchar(32)` (`ADMIN_LOGIN`)
- `ExpiresAt`: `timestamptz` (Hết hạn sau 5 phút)
- `AttemptsCount`: `int` (Tối đa 5 lần thử)
- `IsUsed`: `boolean` (Default: `false`)
- `UsedAt`: `timestamptz?`
- `LastResentAt`: `timestamptz?` (Giới hạn giãn cách gửi lại 60 giây)
- `ResendCount`: `int` (Tối đa 3 lần gửi lại)
- `CreatedAt`: `timestamptz`

### 3.2. Bảng `AccountInvitations`
Lưu trữ các thư mời kích hoạt tài khoản thành viên:
- `Id`: `Guid` (Primary Key)
- `UserId`: `Guid` (Foreign Key $\rightarrow$ `AspNetUsers.Id`)
- `TokenHash`: `varchar(128)` (SHA-256 hash của invitation token)
- `InvitedByUserId`: `Guid` (Foreign Key $\rightarrow$ `AspNetUsers.Id`)
- `ExpiresAt`: `timestamptz` (Hết hạn sau 48 giờ)
- `IsAccepted`: `boolean` (Default: `false`)
- `AcceptedAt`: `timestamptz?`
- `IsRevoked`: `boolean` (Default: `false`)
- `RevokedAt`: `timestamptz?`
- `CreatedAt`: `timestamptz`

### 3.3. Bổ sung trường trong `ApplicationUser`
- `AccountStatus`: `varchar(32)` (`ACTIVE`, `PENDING_ACTIVATION`, `LOCKED`, `INVITED`, `DEMO_DISABLED`).
- `IsDemoAccount`: `boolean` (Default: `false`).
- `InvitedAt`: `timestamptz?`.
- `ActivatedAt`: `timestamptz?`.

---

## 4. DANH SÁCH API SẼ TRIỂN KHAI

### 4.1. Authentication APIs
- `POST /api/auth/login`: Nhận diện vai trò. Nếu `ADMIN` $\rightarrow$ sinh OTP và trả về `{ requiresOtp: true, challengeToken: "..." }`. Nếu thành viên thật $\rightarrow$ cấp JWT. Nếu tài khoản demo hoặc chưa kích hoạt $\rightarrow$ từ chối.
- `POST /api/auth/verify-otp`: Xác thực OTP 6 số, nếu hợp lệ cấp JWT truy cập Admin.
- `POST /api/auth/resend-otp`: Gửi lại mã OTP qua email (có cooldown 60s).
- `GET /api/auth/invitation-details?token=...`: Xem thông tin tài khoản được mời trước khi kích hoạt.
- `POST /api/auth/accept-invitation`: Thành viên thiết lập mật khẩu và kích hoạt tài khoản.
- `POST /api/auth/forgot-password`: Yêu cầu gửi email đặt lại mật khẩu.
- `POST /api/auth/reset-password`: Đặt mật khẩu mới qua token xác thực email.

### 4.2. Admin Account Management APIs (`[Authorize(Roles = "ADMIN")]`)
- `GET /api/admin/accounts`: Danh sách tài khoản (Tìm kiếm tên/email/mã, Lọc Role, Lọc Status, Phân trang).
- `POST /api/admin/accounts`: Tạo tài khoản thành viên mới và gửi email mời kích hoạt.
- `GET /api/admin/accounts/{id}`: Chi tiết tài khoản thành viên.
- `PUT /api/admin/accounts/{id}`: Chỉnh sửa thông tin thành viên (Họ tên, đơn vị/khoa).
- `PATCH /api/admin/accounts/{id}/status`: Khóa (`LOCK`) hoặc Mở khóa (`UNLOCK`) tài khoản.
- `POST /api/admin/accounts/{id}/resend-invitation`: Gửi lại email mời kích hoạt.
- `POST /api/admin/accounts/{id}/revoke-invitation`: Thu hồi lời mời chưa sử dụng.

---

## 5. KẾ HOẠCH BẢO MẬT & PHÒNG NGỪA RỦI RO
1. **Không rò rỉ trạng thái email:** Thông báo lỗi đăng nhập chung: *"Thông tin đăng nhập không hợp lệ hoặc tài khoản chưa sẵn sàng"*.
2. **Hash toàn bộ OTP và Invitation Token:** Không lưu Plaintext OTP hoặc Token vào cơ sở dữ liệu. Chỉ lưu bản băm SHA-256.
3. **Chống Brute-force OTP:** Tối đa 5 lần thử sai cho mỗi challenge $\rightarrow$ hủy challenge. Giới hạn 3 lần gửi lại OTP.
4. **Bootstrap Admin an toàn:** Lấy `ADAPTIVE_ADMIN_EMAIL` và `ADAPTIVE_ADMIN_PASSWORD` từ cấu hình/biến môi trường, kiểm tra tồn tại trước khi tạo, không có API mở cho người ngoài tự đăng ký Admin.
5. **Bảo toàn dữ liệu nghiên cứu:** Khi vô hiệu hóa các tài khoản demo, toàn bộ ID và dữ liệu thực nghiệm liên kết được giữ nguyên, chỉ tước quyền đăng nhập (`PasswordHash = null`, `IsActive = false`).
