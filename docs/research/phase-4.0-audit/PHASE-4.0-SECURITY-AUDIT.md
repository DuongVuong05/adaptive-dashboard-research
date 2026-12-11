# PHASE 4.0 — SECURITY AUDIT

Đánh giá theo nhóm rủi ro OWASP phù hợp. Mọi phát hiện kèm file:line, điều kiện khai thác, tác động, mức độ, phương án khắc phục. **Không thực hiện khai thác thực tế.**

---

## 1. BROKEN ACCESS CONTROL / IDOR-BOLA

### 1.1 Nhận xét nền tảng (tích cực)

- Mọi request xác thực lại với DB: kiểm tra jti revoked, vai trò thực sự được gán, `EmailConfirmed`, `IsActive`, `AccountStatus`, `IsDemoAccount` — `Program.cs:141-191`. Đây là kiểm soát mạnh, chặn giả mạo role-claim ngay cả khi JWT bị sửa.
- STUDENT được ép về identity của chính mình ở toàn bộ endpoint học thuật (`AcademicController.cs`, `DashboardController.cs:890-894,1429-1586`, `StudentImportController.cs:220-229`, `SchedulesController.cs:147-208`).
- Không DTO nghiệp vụ nào nhận `UserId`/`RoleId` từ client.
- Recommendation/Layout/Survey có ownership check theo `UserId`.

### 1.2 Phát hiện IDOR/BOLA

#### SEC-01 — MEDIUM — `GET /api/schedules` fail-open: STUDENT không có profile thấy toàn bộ thời khóa biểu
- **File:** `backend/AdaptiveDashboard.Backend/Controllers/SchedulesController.cs:42-62`
- **Điều kiện:** Tài khoản có vai trò STUDENT nhưng không có bản ghi trong bảng `Students` (có thể xảy ra do import lệch, xóa profile, hoặc tài khoản được gán role STUDENT thủ công).
- **Mã lỗi:** filter `query.Where(s => s.AcademicClassId == student.AcademicClassId)` chỉ chạy trong `if (student != null)` (dòng 59-62); nhánh từ chối lớp khác cũng bị bỏ qua khi `student?.AcademicClass == null` (49-57).
- **Tác động:** Lộ toàn bộ `TeachingSchedules`: mã lớp, khóa học, tên + ID giảng viên, phòng, kỳ, giờ học.
- **Khắc phục:** khi `student == null` → trả 403/empty list; hoặc filter theo claim trước, fail-closed.

#### SEC-02 — MEDIUM — Lecturer dạy 1 khóa học đọc được toàn bộ transcript của sinh viên
- **File:** `backend/AdaptiveDashboard.Backend/Controllers/StudentImportController.cs:198-357` (kiểm tra quan hệ `:230-243`, dữ liệu trả về `:249-320`)
- **Điều kiện:** Lecturer là cố vấn lớp của sinh viên HOẶC dạy bất kỳ khóa nào sinh viên đăng ký → nhận **toàn bộ** điểm mọi khóa học (kể cả khóa của giảng viên khác), lịch lớp, thông tin cá nhân.
- **Tác động:** Over-exposure dữ liệu sinh viên (không phải cross-tenant — quan hệ là hợp lệ, phạm vi dữ liệu là quá rộng).
- **Khắc phục:** chỉ trả dữ liệu của các khóa học mà lecturer trực tiếp dạy/cố vấn; hoặc cắt transcript khi không phải advisor.

#### SEC-03 — LOW — Multi-role user: Accept/Preview recommendation không kiểm tra RoleId của recommendation khớp vai trò hiện tại
- **File:** `RecommendationsController.cs:230,317-323,524` — chỉ check `UserId`.
- **Khắc phục:** thêm điều kiện `RoleId == effectiveRoleId`.

---

## 2. AUTHENTICATION WEAKNESSES

| # | Mức | Vấn đề | File:Line | Tác động | Khắc phục |
|---|---|---|---|---|---|
| SEC-04 | **CRITICAL** | Khóa ký JWT hard-code trong repo: `appsettings.json` (khóa `Jwt:Key`) + fallback trong `docker-compose.yml:44`. Chỉ kiểm tra độ dài ≥ 32 bytes (`Program.cs:83-89`) | `appsettings.json:14`, `docker-compose.yml:44`, `AuthController.cs:911-949` | Kẻ tấn công đọc repo có thể ký JWT HS256 giả mạo bất kỳ user nào (biết GUID — lecturer ID bị lộ qua API `AcademicController.cs:340`, `SchedulesController.cs:126,193`); vượt qua cả OTP admin | Bắt buộc `JWT_SECRET` từ env; reject khi dùng giá trị mặc định; xoay khóa; xóa khóa khỏi repo |
| SEC-05 | **CRITICAL** | Mật khẩu admin mặc định hard-code + **ghi đè mỗi lần khởi động**: `AdminBootstrapService` dùng mật khẩu fallback và ghi đè hash của tài khoản admin tồn tại | `AdminBootstrapService.cs:13,33-41,66-93`; gọi từ `AcademicP2Seeder.cs:89` (mọi lần start) | Chiếm quyền admin hoàn toàn (kết hợp OTP lộ log = full chain); xoay mật khẩu thủ công bị mất sau restart | Không có mật khẩu mặc định (fail-fast khi thiếu env); chỉ bootstrap khi chưa có admin; không ghi đè mật khẩu đã tồn tại |
| SEC-06 | HIGH | OTP + link reset/invitation bị ghi ra console/log khi SMTP chưa cấu hình (cấu hình mặc định của compose để trống SMTP) | `SmtpEmailService.cs:25` (OTP nằm trong subject), `:263-282` (log toàn bộ body); `docker-compose.yml:55-56` | Ai đọc được log lấy OTP còn hiệu lực (5 phút) hoặc link reset (2h)/invitation (48h) → chiếm tài khoản | Bỏ log body; bắt buộc cấu hình SMTP ở production; không đưa OTP vào subject |
| SEC-07 | HIGH | Không ép HTTPS/HSTS/ForwardedHeaders; cookie `Secure = Request.IsHttps` → false trên HTTP; JWT cũng trả trong body JSON | `Program.cs:240-258`, `AuthController.cs:953-964`, `docker-compose.yml:41,61` | Bắt gói tin/token trên đường truyền HTTP; cookie không Secure khi sau proxy TLS | `UseHttpsRedirection` + `UseForwardedHeaders` + HSTS; cấu hình proxy đúng |
| SEC-08 | HIGH | Không rate limiting; khóa tài khoản có thể bị vũ khí hóa (5 lần sai → khóa 15 phút); các endpoint ẩn danh (forgot/reset/invitation/resend) không giới hạn | `AuthController.cs:100-126,466-770` (không có `AddRateLimiter` toàn repo) | Credential stuffing; DoS khóa tài khoản bất kỳ; email-bomb; brute-force token | `AddRateLimiter` per-IP + per-account; CAPTCHA cho login/reset |
| SEC-09 | MEDIUM | Password policy Identity bị bỏ qua ở 2 luồng công khai (accept-invitation, reset-password chỉ kiểm tra length ≥ 8) | `AuthController.cs:523-526,636-639`; policy khai ở `Program.cs:67-81` | Mật khẩu yếu (vd `aaaaaaaa`) được chấp nhận | Dùng `UserManager.ChangePasswordAsync`/validator của Identity |
| SEC-10 | MEDIUM | Revocation in-memory: mất khi restart; reset password KHÔNG revoke JWT cũ; switch-role cấp token 12h; không refresh/global logout | `TokenRevocationService.cs:16-62`, `AuthController.cs:628-669,772-803,895` | Token bị đánh cắp sống tới 8-12h sau khi đổi mật khẩu/đăng xuất/restart | Bảng revoked-token hoặc short-lived JWT + refresh; revoke theo `SecurityStamp` |
| SEC-11 | MEDIUM | Account-state enumeration: thông báo lỗi login/resend-verification phân biệt trạng thái tài khoản | `AuthController.cs:79-112,697-703` | Xác nhận email nào có tài khoản + trạng thái | Thông báo generic mọi trường hợp |
| SEC-12 | LOW | Reset/invitation token đặt trong URL query string → leak qua history/referer/log | `AuthController.cs:610-616,728-746` | Token lộ trước khi dùng | Fragment hash hoặc form POST; ghi chú trong docs |

---

## 3. SQL INJECTION / XSS / CSRF / CORS

| Nhóm | Kết quả | Bằng chứng |
|---|---|---|
| SQL Injection | **Không phát hiện** — mọi query dùng LINQ/EF hoặc parameterized `ExecuteSqlRawAsync` với hằng số (không ghép input). Raw SQL trong seeder chỉ dùng chuỗi tĩnh | `AcademicP2Seeder.cs:734-780` |
| XSS (stored) | Không phát hiện sink nguy hiểm trong frontend (React auto-escape); comment khảo sát render qua React | — |
| XSS qua upload | Không có chức năng upload file công khai (chỉ import Excel qua admin/leadership; ClosedXML parse, không render lại HTML) | `ExcelImportService.cs`, `UserExcelImportService.cs` |
| CSRF | Cookie `SameSite=Lax` + frontend Bearer; **không có anti-forgery token** — SameSite giảm thiểu phần lớn nhưng thiếu defense-in-depth; app dựa cả cookie lẫn Bearer | `AuthController.cs:953-964`; không có antiforgery middleware |
| CORS | Hard-code 3 origin localhost + `AllowCredentials` — không cấu hình theo môi trường; production same-origin qua Nginx nên ít rủi ro | `Program.cs:209-218` |

## 4. SENSITIVE DATA EXPOSURE / SECRET MANAGEMENT

| # | Vấn đề | Vị trí |
|---|---|---|
| SEC-13 | Connection string fallback hard-code kèm mật khẩu PostgreSQL khi thiếu cấu hình | `Program.cs:54-59` |
| SEC-14 | Cổng DB PostgreSQL được publish ra host (`5442`) | `docker-compose.yml:15` |
| SEC-15 | 2 file backup SQL trong cây nguồn (`backup_adaptive_dashboard_db.sql` ~165KB, `backup_pre_cleanup.sql` ~173KB) — chưa kiểm tra nội dung, có thể chứa hash mật khẩu + dữ liệu cá nhân | `backend/` |
| SEC-16 | `.env` thật tồn tại trong working tree (untracked, được `.gitignore`) — không đọc giá trị trong kiểm toán; cần xác nhận không có secret nào trong file được commit | repo root |
| SEC-17 | Survey lưu cả `UserId` lẫn `ParticipantCode` → giả danh một phần bị phá vỡ | `ExperimentsController.cs:938-939` |
| SEC-18 | `GET /api/auth/invitation-details` xác thực chỉ bằng token; token trong URL | `AuthController.cs:466-510` |

## 5. INPUT VALIDATION / MASS ASSIGNMENT / ERROR DISCLOSURE / LOGGING

| # | Kết quả |
|---|---|
| Mass assignment | Không phát hiện: DTO tường minh, không bind UserId/RoleId từ client; `RequestedRole` phải thuộc role được gán (`AuthController.cs:229-245`) |
| Input validation | Clamp geometry (`DashboardController.cs:528-531`) nhưng **không kiểm tra chồng lấn / `PosX+Width ≤ 12`**; `OccurredAt` client có thể backdate tùy ý (chỉ chặn tương lai > 5 phút, `ApplicationDbContext.cs:195-196`); không kiểm tra `DashboardMode` khớp session thực nghiệm |
| Error disclosure | `AdminUserImportController.cs:133-139` trả nguyên `ex.Message`; không global exception handler | 
| Logging | `ILogger` dùng rộng rãi; **lỗi nghiêm trọng: log body email chứa OTP/token** (SEC-06); không ghi log nhạy cảm khác |
| File upload | Không có upload công khai; import Excel chỉ qua admin/leadership — cần giới hạn kích thước file (chưa thấy validation kích thước) |

## 6. TỔNG HỢP ƯU TIÊN BẢO MẬT

1. **CRITICAL:** SEC-04 (JWT key), SEC-05 (admin bootstrap).
2. **HIGH:** SEC-06 (OTP log), SEC-07 (HTTPS), SEC-08 (rate limiting).
3. **MEDIUM:** SEC-01 (schedule IDOR), SEC-02 (lecturer over-exposure), SEC-09, SEC-10, SEC-11.
4. **LOW:** SEC-03, SEC-12, SEC-13, SEC-14, SEC-15, SEC-17, CORS, CSRF.

Danh sách đầy đủ và đánh số thống nhất: xem `PHASE-4.0-BUG-GAP-REGISTER.md`.
