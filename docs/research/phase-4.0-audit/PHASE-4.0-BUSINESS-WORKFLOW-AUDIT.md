# PHASE 4.0 — BUSINESS WORKFLOW AUDIT

Truy vết từng luồng: Frontend → API → Service → Database → Response → Frontend.

---

## 1. AUTHENTICATION — ĐĂNG NHẬP (B1)

| Bước | File:Line | Nội dung thực tế |
|---|---|---|
| Đăng ký tự phục vụ | — | **KHÔNG CÓ** endpoint register công khai. Tài khoản chỉ tạo qua: (1) admin tạo + gửi invitation `AdminAccountController.cs:187-335`; (2) import Excel admin `UserExcelImportService.cs:451-640` (mật khẩu ngẫu nhiên bị vứt bỏ, KHÔNG gửi email kích hoạt — khoảng trống quy trình); (3) import Excel học thuật cũ `ExcelImportService.cs:178` (mật khẩu dùng chung hard-code); (4) bootstrap admin mỗi lần khởi động |
| Đăng nhập | `LoginPage.tsx:22,139-173` → `authService.ts:23` → `POST /auth/login` → `AuthController.cs:60-283` | Tra user theo email/username, verify PBKDF2 (`_hasher.VerifyHashedPassword`, dòng 114), khóa 5 lần sai/15 phút (115-123). Non-admin bắt buộc `EmailConfirmed=true` + `AccountStatus=ACTIVE` (149-168). **Admin bắt buộc OTP qua email** trước khi nhận JWT (170-226) |
| Verify OTP | `LoginPage.tsx:152-173` → `POST /auth/verify-otp` → `AuthController.cs:290-392` | OTP 6 số, SHA-256 (không salt), hết hạn 5 phút, tối đa 5 lần thử; resend cooldown 60s, tối đa 3 lần (398-461) |
| JWT | `AuthController.cs:911-949` | HS256, claims gồm `jti`, `sub`, `Name`, `Email`, `Role` + `activeRole`, `email_verified`, `account_status`; hết hạn `Jwt:ExpireMinutes` = **480 phút** (`appsettings.json:17`). Trả cả cookie HttpOnly lẫn body JSON |
| Refresh token | — | **KHÔNG CÓ**. Không có refresh, không có SignInManager, không có session table |
| Đăng xuất | `Sidebar.tsx:381-385` / `Header.tsx:302-303` → `POST /auth/logout` → `AuthController.cs:772-803` | Revoke jti trong **bộ nhớ process** (`TokenRevocationService.cs:16-62`) — mất khi restart, không chia sẻ đa instance |
| Quên/đặt lại mật khẩu | `LoginPage.tsx:214,235` → `POST /auth/forgot-password` (`AuthController.cs:581-623`), `POST /auth/reset-password` (628-669) | Token 32 byte ngẫu nhiên, lưu hash SHA-256, hết hạn 2h. Reset **không revoke JWT cũ**, chỉ kiểm tra độ dài ≥ 8 (bỏ qua policy Identity) |
| Invitation/kích hoạt | `POST /auth/accept-invitation` (515-576); `GET /auth/invitation-details` (466-510); `POST /auth/resend-verification` (675-760) | Hash token; accept đặt `EmailConfirmed=true`, `AccountStatus=ACTIVE`. Invitation 48h |
| Xác thực lại mỗi request | `Program.cs:119-191` | Lấy token từ Bearer hoặc cookie; kiểm tra jti revoked, join DB vai trò, `EmailConfirmed`, `IsActive`, `AccountStatus`, `IsDemoAccount` → từ chối mọi token giả vai trò (trừ khi lộ khóa ký — B-01) |

**Các câu hỏi đặc biệt:**

| Câu hỏi | Kết quả | Bằng chứng |
|---|---|---|
| Có hard-code tài khoản/mật khẩu không? | **CÓ** — mật khẩu admin mặc định `AdminSecure_2026!@#`; mật khẩu dùng chung import; mật khẩu demo sinh viên dự đoán được | `AdminBootstrapService.cs:39`, `ExcelImportService.cs:178`, `AcademicP2Seeder.cs:438,449` |
| Có tài khoản demo mặc định không? | Có nhưng bị vô hiệu hóa mỗi lần khởi động (`DEMO_DISABLED`, `PasswordHash=NULL`) | `DatabaseSeeder.cs:84-148`, `AcademicP2Seeder.cs:766-780` |
| Đăng nhập khi chưa kích hoạt? | **KHÔNG** — chặn cho non-admin; admin đi qua OTP | `AuthController.cs:149-168,170-226` |
| Giả mạo Role từ frontend? | **KHÔNG** — role lấy từ JWT đã ký + re-verify DB mỗi request | `Program.cs:141-191`, `AuthController.cs:229-245` |
| Lộ token trong response/log? | JWT trả trong body JSON (bình thường với Bearer); OTP/link email **bị ghi ra log khi SMTP thiếu** | `AuthController.cs:267-283`; `SmtpEmailService.cs:263-282` (B-03) |
| Brute force? | Khóa 5 lần/15 phút mỗi tài khoản; **không có rate limiting IP**, có thể DoS khóa tài khoản người khác | `AuthController.cs:100-126` (B-05) |

## 2. AUTHORIZATION — PHÂN QUYỀN RBAC (B2)

Ma trận đầy đủ ở `PHASE-4.0-SECURITY-AUDIT.md`. Tóm tắt:

1. **API:** role attribute ở class/method đầy đủ cho 12 controller. Riêng 5 controller ngoài danh sách chuẩn đã kiểm class-level + một số method-level (Experiments: metrics chỉ LEADERSHIP/ADMIN).
2. **Service:** `GetVerifiedUserAndRoleAsync` (`TokenRevocationService.cs:128-157`) xác thực lại user+vai trò từ DB.
3. **Query database:** STUDENT bị ép về identity của chính mình ở AcademicController, DashboardController (overview/statistics/grades/assignments), StudentImportController (profile), SchedulesController (`/my`).
4. **Widget hiển thị:** lọc theo `WidgetRolePermissions` (`DashboardController.cs:113-273`); frontend chỉ render widget từ API.
5. **Dữ liệu nghiệp vụ:** lecturer bị giới hạn theo lớp cố vấn/khóa học được phân công.
6. **Recommendation/Layout/Preference/History:** ownership check theo `UserId` (recommendation/layout/survey); preference theo `(UserId, RoleId, WidgetId)`.
7. **Experiment/Research Dashboard:** metrics chỉ LEADERSHIP/ADMIN.

**Kết quả kiểm tra IDOR/BOLA:**

| Kịch bản | Kết quả | Bằng chứng |
|---|---|---|
| User A xem dữ liệu User B | Chặn (ownership theo claims) | `RecommendationsController.cs:230,317-323,524`, `DashboardController.cs:638-652` |
| Student A xem dữ liệu Student B | **Chặn** ở mọi endpoint học thuật (ép `Students.UserId == userId`) | `AcademicController.cs`, `DashboardController.cs:890-894,1429-1586`, `StudentImportController.cs:220-229` |
| Student đổi UserId trên request | Không thể — request DTO không nhận UserId | Toàn bộ DTO nghiệp vụ |
| **Student không có profile xem toàn bộ thời khóa biểu** | **LỖ HỔNG** — filter chỉ áp khi `student != null` | `SchedulesController.cs:42-62` (B-16) |
| **Lecturer dạy 1 môn xem toàn bộ bảng điểm sinh viên** | **Over-exposure** — trả toàn bộ transcript khi chỉ có quan hệ 1 khóa học | `StudentImportController.cs:230-320` (B-17) |
| Leadership xem ngoài phạm vi | Theo thiết kế là không giới hạn (vai trò quản lý) — không có phát hiện |
| Thay RoleId/WidgetId để vượt quyền | RoleId không nhận từ client; WidgetId kiểm tra quyền (403) trong interaction | `InteractionsController.cs:139-147` |

**Kết luận RBAC:** nền tảng chắc chắn; 2 lỗi IDOR/over-exposure còn tồn tại (B-16, B-17).

## 3. BUSINESS DATA VÀ DỮ LIỆU THẬT (B3)

### 3.1 Phân loại nguồn dữ liệu

| Loại | Nơi xuất hiện |
|---|---|
| **Live database data** | Mọi endpoint học thuật (overview/statistics/assignments/grades/schedules/students/classes/courses/enrollments) — truy vấn LINQ thật qua `ApplicationDbContext` |
| **Seeded demo data** | `DatabaseSeeder` (15 widget, 4 role, 4 user demo, task T1–T4) + `AcademicP2Seeder` (2 lớp, 6 khóa học, 6 sinh viên + điểm + lịch + thông báo) — **chạy mỗi lần khởi động**; các bản ghi học thuật giả này được API trả như dữ liệu thật, không phân biệt được |
| **Static mock data (frontend)** | `mock/data.ts` (`USER_PROFILES`, `ALL_WIDGET_DEFINITIONS` — chỉ dùng offline fallback); `RoleSubView.tsx` (toàn bộ trang con tĩnh); `TipsBanner`; trend "100% bài nộp đã chấm" (`LecturerDashboard.tsx:126`); nút Export giả (`RoleHeaderBanner.tsx:31-34`) |
| **Derived/calculated data** | W15 (frontend tự tổng hợp từ notifications/assignments/schedules); thống kê `GET /api/dashboard/statistics` (LINQ aggregate) |

### 3.2 Truy vết nguồn dữ liệu 15 widget

| Widget | API → Service → Query | Bảng | Loại |
|---|---|---|---|
| W01 Tổng số sinh viên | `GET /dashboard/overview` (`DashboardController.cs:807-1278`) | `Students, Courses, AcademicClasses` | Live DB (seeded) |
| W02 Tỷ lệ hoàn thành | overview + `GET /dashboard/statistics` (1284-1423) | `Enrollments, Courses, Grades` | Live DB |
| W03 Xu hướng kết quả | overview + statistics | như trên — **chỉ 1 điểm dữ liệu hiện tại, không có chuỗi thời gian** | Derived |
| W04 Thống kê theo khoa/lớp | overview + statistics | `Students, AcademicClasses, Grades` | Live DB |
| W05 Tiến độ bài tập | `GET /dashboard/assignments` (1592-1719) | `Assignments, Courses, Grades` | Live DB |
| W06 Tỷ lệ nộp bài | overview + statistics + assignments | như trên — **không có historical trend** | Derived |
| W07 Phân bố điểm lớp | statistics | `Grades, Enrollments` | Live DB |
| W08 Sinh viên có nguy cơ | overview (`followUpStudents`) | `Students, Enrollments, Grades` | Live DB |
| W09 Lịch giảng dạy | overview (`schedules`) | `TeachingSchedules` | Live DB |
| W10 Điểm học tập cá nhân | overview (`studentProfile.courses`) | `Students, Enrollments, Grades` (ép theo claims) | Live DB |
| W11 Bài tập sắp đến hạn | assignments | `Assignments` | Live DB |
| W12 Tiến độ học tập cá nhân | overview (`studentProfile`) | `Students, Enrollments` | Live DB |
| W13 Lịch học | overview (`schedules`) — **dùng chung component W09** | `TeachingSchedules` | Live DB |
| W14 Thông báo | overview (`notifications`) | `Notifications` | Live DB |
| W15 Công việc ưu tiên | **Không có endpoint backend** — frontend tự tổng hợp | — | Derived (client-side) |

### 3.3 Các bất thường nghiệp vụ

| # | Phát hiện | Bằng chứng |
|---|---|---|
| BW-01 | `GET /api/schedules` của STUDENT thiếu profile → trả toàn bộ thời khóa biểu (lỗi logic + bảo mật) | `SchedulesController.cs:42-62` |
| BW-02 | Class average trong student profile được tính từ query đã lọc về đúng 1 sinh viên → "điểm TB lớp" thực chất là điểm của chính sinh viên đó | `StudentImportController.cs:251-267` |
| BW-03 | Import Excel học thuật fallback gán giảng viên mặc định `lecturer1.demo` (đã bị vô hiệu hóa) | `ExcelImportService.cs:121-124` |
| BW-04 | Semester dropdown (`RoleHeaderBanner.tsx:51-54`) không nối với API — dashboard luôn dùng giá trị cố định (`LeadershipDashboard.tsx:18` = '2024-2', `LecturerDashboard.tsx:18` = 'CNTTK23M') |
| BW-05 | `interactionService.logEvent` trả `success: true` giả khi backend lỗi → UI nghĩ event đã lưu trong khi mất dữ liệu nghiên cứu | `interactionService.ts:10-23` |
| BW-06 | `layoutService.getLayout` trả `null` khi lỗi → dashboard âm thầm chuyển sang fallback mock widget (rỗng) mà không báo lỗi | `layoutService.ts:11-20`, `DashboardContext.tsx:402-436` |
| BW-07 | Admin import không gửi email kích hoạt cho user mới (không gọi `IEmailService`) → tài khoản bị kẹt ở trạng thái chưa xác thực | `UserExcelImportService.cs:526,541-542` |
| BW-08 | Import history admin lưu in-memory, mất khi restart | `UserExcelImportService.cs:26-27` |
| BW-09 | `isSuccessful: true` luôn đúng ở frontend; `clickCount` chỉ tăng khi gõ vào ô ghi chú | `ExperimentModal.tsx:418,440-448,1022-1025` |
| BW-10 | Accept/Reject recommendation không cập nhật preference; Reject sau Accept không hoàn tác layout đã áp dụng | `RecommendationsController.cs:351-376,501-574` |
| BW-11 | `AdminBootstrapService` ghi đè mật khẩu admin mỗi lần khởi động → mất mọi thay đổi mật khẩu thủ công | `AdminBootstrapService.cs:66-93` |

## 4. LUỒNG NGHIỆP VỤ CHÍNH (END-TO-END)

1. **Login → Authorization:** `LoginPage` → `POST /auth/login` → PBKDF2 verify → JWT (cookie + body) → `AuthContext` lưu in-memory → mọi request: `client.ts:84-86` gắn Bearer → `Program.cs:141-191` re-verify DB.
2. **Dashboard → Widget:** `DashboardContext.initRoleLayout` (`DashboardContext.tsx:343-445`) → song song `GET /dashboard/layout` + `GET /dashboard/widgets` → `DashboardGrid` render theo `isVisible` → mỗi widget nhận data từ view cha (overview/statistics/assignments).
3. **Interaction:** `DashboardContext.logInteraction` (`DashboardContext.tsx:240-291`) → `POST /interactions/events` → `InteractionsController` (claims → user, kiểm quyền widget 403) → `UserInteractions` + `UpdatePreferenceScoreAsync` (`InteractionsController.cs:656-728`).
4. **Preference:** `GET /preferences/me` (`PreferencesController.cs`) → `UserPreferences` theo `(UserId, RoleId, WidgetId)`; feedback LIKE/DISLIKE/RATING qua `POST /widgets/{code}/feedback` (clamp explicit [-3,3]).
5. **Ranking:** `GET /recommendations` → `RecommendationEngineService.GetOrGenerateRecommendationsAsync` (lọc quyền role trước, tính R/I/E, xếp hạng, persist `Recommendations` với ModelName/ModelVersion/Reason).
6. **Recommendation:** `POST /recommendations/preview` → `ComputeD2AdaptationPreviewAsync` (`RecommendationsController.cs:583-903`; giữ pin/mandatory, xếp theo score) → Accept tạo `DashboardLayouts` version mới `AI_ADAPTATION` (`:439-468`) → Reject chỉ đổi status.
7. **Layout:** `PUT /dashboard/layout` (clamp geometry, chặn ẩn mandatory) → version mới; Undo reactivate `ParentLayoutId`; Reset tạo baseline role template.
8. **Experiment:** `POST /experiments/sessions` (client chọn phase/order/condition!) → tasks → results → survey (unique index) → complete khi đủ 3 condition.

---

## 5. KẾT LUẬN PHẦN B

- **Hoạt động thật:** login + OTP admin, RBAC, dữ liệu học thuật, 15 widget, interaction/preference/ranking/layout, experiment CRUD, survey, CSV export.
- **Chỉ có giao diện chưa hoàn chỉnh:** RoleSubView (trang con tĩnh), nút Export (alert giả), dropdown semester (không kết nối).
- **Dữ liệu giả/tĩnh:** seeded academic data được trả như dữ liệu thật (không phân biệt); fallback mock âm thầm khi API lỗi; W15 tổng hợp client-side; 3 trend widget (W03/W06) thiếu chuỗi thời gian.
- **Lỗi nghiệp vụ:** BW-01, BW-02, BW-04, BW-05, BW-09, BW-10 (chi tiết trong Bug Register).
