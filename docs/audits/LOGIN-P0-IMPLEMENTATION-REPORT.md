# BÁO CÁO BÀN GIAO TRIỂN KHAI GIAI ĐOẠN P0 – AUTHENTICATION & AUTHORIZATION
**Dự án:** Adaptive Dashboard Research  
**Đường dẫn:** `C:\Users\ADMIN\Documents\AdaptiveDashboardResearch`  
**Ngày hoàn thành:** 24/11/2026  
**Phạm vi:** Giai đoạn P0 (Khắc phục bảo mật Backend, JWT + HttpOnly Cookie, RBAC, Màn hình Login, Bảo vệ Dashboard & Kiểm thử tích hợp)

---

## 1. Các File Đã Tạo Mới

| STT | Đường dẫn File | Mô tả chức năng |
|---:|---|---|
| 1 | [backend/AdaptiveDashboard.Backend/Security/TokenRevocationService.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Security/TokenRevocationService.cs) | Dịch vụ thu hồi JWT token theo claim `jti` khi Logout (`ITokenRevocationService`, `InMemoryTokenRevocationService`) và bộ helper xác thực định danh + vai trò thực tế từ PostgreSQL (`AuthClaimsExtensions`). |
| 2 | [frontend/src/context/AuthContext.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/AuthContext.tsx) | Quản lý phiên đăng nhập trên Frontend (`user`, `isAuthenticated`, `isInitializing`, `login`, `logout`, xử lý sự kiện `401` và hẹn giờ hết hạn token). |
| 3 | [frontend/src/views/LoginPage.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LoginPage.tsx) | Giao diện đăng nhập bằng `UserCode / Tên đăng nhập hoặc Email` và `Password`, tích hợp kiểm tra dữ liệu đầu vào (validation), trạng thái loading, hiển thị/ẩn mật khẩu và thông báo lỗi. |
| 4 | [frontend/src/components/auth/ProtectedRoute.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/auth/ProtectedRoute.tsx) | Component bảo vệ tuyến/vùng giao diện: chặn người dùng chưa đăng nhập (hiển thị `LoginPage`) và chặn truy cập chéo vai trò (`403 Forbidden`). |
| 5 | [backend/AdaptiveDashboard.Tests/AuthAndRbacP0Tests.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/AuthAndRbacP0Tests.cs) | Bộ 9 kịch bản kiểm thử tích hợp tự động (xUnit) kiểm tra toàn bộ yêu cầu bảo mật P0 trên HTTP pipeline thực tế. |

---

## 2. Các File Đã Sửa

| STT | Đường dẫn File | Nội dung chỉnh sửa chính |
|---:|---|---|
| 1 | [backend/AdaptiveDashboard.Backend/appsettings.json](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/appsettings.json) | Bổ sung cấu hình `Jwt` (`Key`, `Issuer`, `Audience`, `ExpireMinutes`). |
| 2 | [backend/AdaptiveDashboard.Backend/Program.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Program.cs) | Cấu hình `JwtBearer` kiểm tra đầy đủ `Issuer`, `Audience`, `Lifetime`, `IssuerSigningKey`, `ClockSkew = TimeSpan.Zero`; hỗ trợ đọc token từ cả `Authorization: Bearer` và Cookie `HttpOnly`; kiểm tra thu hồi token và trạng thái active/role trong `OnTokenValidated`. |
| 3 | [backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs) | Loại bỏ khóa bí mật hardcode `SecretKeyDefault` và header `X-Dev-User-Id`; bổ sung `POST /api/auth/logout`, kiểm tra khóa tài khoản khi sai mật khẩu 5 lần (`AccessFailedCount`/`LockoutEnd`), đính kèm Cookie `HttpOnly; SameSite=Lax`. |
| 4 | [backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs) | Gỡ bỏ `X-Dev-User-Id` và fallback UserId mặc định; gắn `[Authorize]`; kiểm tra quyền sở hữu layout và thẩm quyền widget theo vai trò; bổ sung endpoint phân tách quyền `GET /api/dashboard/leadership/overview` và `GET /api/dashboard/lecturer/courses/{courseId}`. |
| 5 | [backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs) | Gắn `[Authorize]`, gỡ bỏ `X-Dev-User-Id` & fallback UserId; kiểm tra quyền tương tác widget theo `WidgetRolePermissions`; lọc lịch sử theo đúng `userId` đăng nhập. |
| 6 | [backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs) | Gắn `[Authorize]` cho `PreferencesController` và `WidgetsController`; kiểm tra quyền đánh giá widget theo `WidgetRolePermissions`. |
| 7 | [backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs) | Gắn `[Authorize]`, gỡ bỏ `X-Dev-User-Id` & fallback UserId; kiểm tra quyền sở hữu khi `accept`/`reject` đề xuất. |
| 8 | [backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs) | Gắn `[Authorize]`; giới hạn `GET /api/experiments/metrics` chỉ cho `LEADERSHIP` và `ADMIN`; kiểm tra `RoleId` của phiên thực nghiệm khi nộp kết quả. |
| 9 | [backend/AdaptiveDashboard.Backend/Controllers/StudentImportController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/StudentImportController.cs) | Gắn `[Authorize(Roles = "ADMIN,LEADERSHIP")]` cho các API import Excel; bổ sung kiểm tra quyền sở hữu (`STUDENT` chỉ xem hồ sơ chính mình) và phạm vi phụ trách (`LECTURER` chỉ xem sinh viên thuộc lớp cố vấn hoặc học phần giảng dạy) tại `GET /api/students/{studentCode}/profile`. |
| 10 | [frontend/.env.development](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/.env.development) | Chuyển `VITE_USE_MOCK_API=false` để kết nối trực tiếp với hệ thống xác thực JWT của Backend. |
| 11 | [frontend/src/api/client.ts](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/client.ts) | Loại bỏ việc lưu JWT trong `localStorage`; chuyển sang lưu token trong bộ nhớ RAM (in-memory closure) kết hợp `credentials: 'include'` cho Cookie `HttpOnly`; tự động phát sự kiện `auth:unauthorized` khi gặp HTTP `401` hoặc hết hạn. |
| 12 | [frontend/src/api/services/authService.ts](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/authService.ts) | Kết nối trực tiếp `POST /api/auth/login`, `POST /api/auth/logout`, `GET /api/auth/me`; loại bỏ hoàn toàn cơ chế tự động fallback sang tài khoản giả lập khi đăng nhập lỗi. |
| 13 | [frontend/src/api/types/dtos.ts](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/types/dtos.ts) | Bổ sung trường `userName` và `department` vào `UserProfileDto`. |
| 14 | [frontend/src/context/DashboardContext.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx) | Khóa `currentRole` theo vai trò xác thực từ Backend (`authenticatedDashboardRole`), chặn việc thay đổi role từ phía Client. |
| 15 | [frontend/src/components/layout/Header.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/Header.tsx) | Loại bỏ cụm 3 nút chuyển đổi vai trò tự do trên Header; thay bằng huy hiệu hiển thị vai trò đã xác thực và nút **Đăng xuất**. |
| 16 | [frontend/src/components/layout/Sidebar.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/Sidebar.tsx) | Loại bỏ thao tác click đổi vai trò (`cycleRole`) trên thẻ hồ sơ Sidebar; kết nối nút **Đăng xuất** ở chân Sidebar với `useAuth().logout()`. |
| 17 | [frontend/src/components/layout/RoleHeaderBanner.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/RoleHeaderBanner.tsx) | Hiển thị thông tin định danh của tài khoản thực tế đang đăng nhập từ `AuthContext`. |
| 18 | [frontend/src/App.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/App.tsx) & [frontend/src/main.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/main.tsx) | Bọc ứng dụng trong `<AuthProvider>` và `<ProtectedRoute>`, phân tách 3 khu vực Dashboard theo đúng vai trò `LEADERSHIP`, `LECTURER`, `STUDENT`. |

---

## 3. Các Thay Đổi Bảo Mật Backend

1. **Xóa bỏ hoàn toàn Backdoor `X-Dev-User-Id` và Fallback UserId mặc định:**
   - Đã loại bỏ mọi đoạn đọc `Request.Headers["X-Dev-User-Id"]` và `Guid.Parse("20000000-0000-0000-0000-000000000003")` trên toàn bộ 7 Controllers.
   - Mọi request bắt buộc phải đi qua `User.GetVerifiedUserAndRoleAsync(_db, ct)` để đối chiếu `UserId`, trạng thái `IsActive` và bảng `AspNetUserRoles` trong PostgreSQL.
2. **Xác thực JWT toàn diện:**
   - Kiểm tra đầy đủ 4 yếu tố: `ValidateIssuer = true`, `ValidateAudience = true`, `ValidateLifetime = true`, `ValidateIssuerSigningKey = true` với `ClockSkew = TimeSpan.Zero`.
   - Không ghi mật khẩu hoặc JWT token ra console/log.
3. **Cơ chế chống Brute-force:**
   - Khi đăng nhập sai mật khẩu, hệ thống tăng `AccessFailedCount`. Nếu sai liên tiếp từ 5 lần trở lên, tài khoản bị tạm khóa 15 phút (`LockoutEnd`). Khi đăng nhập đúng, bộ đếm được đặt lại về 0.
4. **Thu hồi Token khi Logout:**
   - Mỗi JWT được gắn mã định danh duy nhất `jti`. Khi gọi `POST /api/auth/logout`, `jti` bị đưa vào danh sách thu hồi của `ITokenRevocationService` và Cookie `adaptive_access_token` bị xóa ngay lập tức.

---

## 4. Các Thay Đổi Frontend & Đánh Giá Lưu Trữ JWT

### Đánh giá & Giải pháp Lưu trữ JWT chống XSS:
- **Rủi ro của `localStorage`:** Lưu JWT cố định trong `localStorage` khiến token dễ bị đọc bởi bất kỳ đoạn mã JavaScript nào nếu xảy ra lỗi XSS.
- **Giải pháp kết hợp đã triển khai:**
  1. **Cookie `HttpOnly`, `SameSite=Lax`, `Secure` (khi chạy HTTPS):** Backend tự động đính kèm cookie `adaptive_access_token` với cờ `HttpOnly = true` (JavaScript không thể đọc qua `document.cookie`). Frontend gửi request với `credentials: 'include'`, giúp duy trì phiên đăng nhập an toàn ngay cả khi tải lại trang (`F5`).
  2. **In-Memory Bearer Token:** Đối với phiên làm việc hiện tại trên RAM, token chỉ được giữ trong biến closure riêng tư `inMemoryAccessToken` bên trong [client.ts](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/client.ts#L32-L60) và tự động xóa sạch mọi khóa `adaptive_dashboard_token` cũ trong `localStorage`.

---

## 5. Cấu Hình Authentication / Authorization & Ma Trận Phân Quyền API

| Controller | Endpoint | HTTP | Quyền truy cập (`[Authorize]`) | Kiểm tra Quyền sở hữu / Phạm vi dữ liệu |
|---|---|---|---|---|
| `Health` | `/api/health` | `GET` | `[AllowAnonymous]` | Endpoint kiểm tra trạng thái hệ thống công khai. |
| `AuthController` | `/api/auth/login` | `POST` | `[AllowAnonymous]` | Kiểm tra `IsActive`, `LockoutEnd`, `PasswordHash` và vai trò trong `AspNetUserRoles`. |
| `AuthController` | `/api/auth/logout` | `POST` | `[Authorize]` | Thu hồi `jti` của token hiện tại và xóa `HttpOnly` cookie. |
| `AuthController` | `/api/auth/me` | `GET` | `[Authorize]` | Chỉ trả về hồ sơ của chính `userId` trong JWT hợp lệ. |
| `AuthController` | `/api/auth/switch-role` | `POST` | `[Authorize]` | Chỉ cho phép chuyển sang Role mà `userId` thực sự sở hữu trong `AspNetUserRoles`. |
| `DashboardController` | `/api/dashboard/widgets` | `GET` | `LEADERSHIP,LECTURER,STUDENT,ADMIN` | Chỉ trả về danh sách Widget được cấp quyền (`IsAllowed`) cho `RoleId` xác thực. |
| `DashboardController` | `/api/dashboard/layout` | `GET` | `LEADERSHIP,LECTURER,STUDENT,ADMIN` | Chỉ đọc bố cục thuộc sở hữu của `UserId` và `RoleId` trong token. |
| `DashboardController` | `/api/dashboard/layout` | `PUT` | `LEADERSHIP,LECTURER,STUDENT,ADMIN` | Chặn (`403`) nếu client gửi `Role` khác với JWT hoặc gửi Widget không thuộc quyền của vai trò. |
| `DashboardController` | `/api/dashboard/layout/undo` | `POST` | `LEADERSHIP,LECTURER,STUDENT,ADMIN` | Chỉ hoàn tác layout thuộc sở hữu của chính `UserId`. |
| `DashboardController` | `/api/dashboard/reset` | `POST` | `LEADERSHIP,LECTURER,STUDENT,ADMIN` | Chỉ đặt lại layout của chính `UserId`. |
| `DashboardController` | `/api/dashboard/leadership/overview` | `GET` | `LEADERSHIP,ADMIN` | **Chỉ dành cho Lãnh đạo / Admin.** Sinh viên & Giảng viên gọi sẽ bị từ chối (`403`). |
| `DashboardController` | `/api/dashboard/lecturer/courses/{id}` | `GET` | `LECTURER,ADMIN` | **Kiểm tra phạm vi:** Giảng viên chỉ xem được học phần do chính mình phụ trách (`LecturerUserId == userId`). |
| `InteractionsController` | `/api/interactions/events` & `/batch` | `POST` | `LEADERSHIP,LECTURER,STUDENT,ADMIN` | Chặn (`403`) nếu ghi nhận tương tác lên Widget không thuộc quyền của vai trò. |
| `InteractionsController` | `/api/interactions/history` | `GET` | `LEADERSHIP,LECTURER,STUDENT,ADMIN` | Chỉ xem lịch sử tương tác của chính `UserId`. |
| `PreferencesController` | `/api/preferences/me` | `GET` | `LEADERSHIP,LECTURER,STUDENT,ADMIN` | Chỉ xem điểm sở thích (`UserPreferences`) của chính `UserId` & `RoleId`. |
| `WidgetsController` | `/api/widgets/{code}/feedback` | `POST` | `LEADERSHIP,LECTURER,STUDENT,ADMIN` | Chặn (`403`) nếu gửi phản hồi cho Widget ngoài phạm vi vai trò. |
| `RecommendationsController` | `/api/recommendations` | `GET` | `LEADERSHIP,LECTURER,STUDENT,ADMIN` | Chỉ tính toán gợi ý cho `UserId` và các Widget được phép của `RoleId`. |
| `RecommendationsController` | `/api/recommendations/{id}/accept\|reject` | `POST` | `LEADERSHIP,LECTURER,STUDENT,ADMIN` | Kiểm tra `rec.UserId == userId` nếu bản ghi gợi ý tồn tại trong DB. |
| `ExperimentsController` | `/api/experiments/sessions\|tasks\|results`| `POST/GET`| `LEADERSHIP,LECTURER,STUDENT,ADMIN` | Lọc tác vụ theo đúng `RoleId`; kiểm tra `session.RoleId == roleId` khi nộp kết quả. |
| `ExperimentsController` | `/api/experiments/metrics` | `GET` | `LEADERSHIP,ADMIN` | **Chỉ dành cho Lãnh đạo / Admin** để xuất dữ liệu thực nghiệm toàn hệ thống. |
| `StudentImportController` | `/api/students/import` & `/template` | `POST/GET`| `ADMIN,LEADERSHIP` | **Chỉ dành cho Admin / Lãnh đạo.** Giảng viên và Sinh viên bị chặn (`403`). |
| `StudentImportController` | `/api/students/{studentCode}/profile` | `GET` | `STUDENT,LECTURER,LEADERSHIP,ADMIN` | **Kiểm tra sở hữu & phạm vi:**<br>• `STUDENT`: Chỉ xem được hồ sơ khi `student.UserId == userId` (`403` nếu xem người khác).<br>• `LECTURER`: Chỉ xem được sinh viên thuộc lớp mình cố vấn (`AdvisorUserId == userId`) hoặc học phần mình dạy (`LecturerUserId == userId`). |

---

## 6. Kết Quả Kiểm Thử (Build & Automated Integration Tests)

### 6.1. Kết quả Build
- **Backend (`dotnet build --no-restore`):** Thành công (**0 Error(s)**).
- **Frontend (`npm --prefix frontend run build`):** Thành công (**0 Error(s)**, bundle `dist/assets/index-B_0rKLLX.js`).

### 6.2. Kết quả 9 Kịch bản Kiểm thử Bảo mật P0 (`AuthAndRbacP0Tests`)
Chạy lệnh: `dotnet test --no-build --filter AuthAndRbacP0Tests backend/AdaptiveDashboard.Tests/AdaptiveDashboard.Tests.csproj`

| Mã Test | Kịch bản kiểm thử | Kỳ vọng | Kết quả thực tế |
|---|---|---|---|
| `P0_01` | Chưa đăng nhập gọi API bảo vệ (`/api/dashboard/widgets`, `/api/auth/me`) và thử truyền header `X-Dev-User-Id` | Bị từ chối `401 Unauthorized` | **PASSED** |
| `P0_02` | Đăng nhập hợp lệ (`POST /api/auth/login`) | `200 OK`, trả về JWT + `HttpOnly` Cookie + đúng Role | **PASSED** |
| `P0_03` | Đăng nhập sai mật khẩu | Bị từ chối `401 Unauthorized` | **PASSED** |
| `P0_04` | Gọi API bằng JWT đã hết hạn (`Expires < UtcNow`) | Bị từ chối `401 Unauthorized` | **PASSED** |
| `P0_05` | Tài khoản `STUDENT` gọi các API chỉ dành cho `LEADERSHIP` (`/leadership/overview`, `/experiments/metrics`, `/students/import/template`) | Bị từ chối `403 Forbidden` | **PASSED** |
| `P0_06` | Tài khoản `LECTURER` (`lecturer2.demo`) truy cập hồ sơ sinh viên không thuộc lớp cố vấn hoặc học phần giảng dạy của mình | Bị từ chối `403 Forbidden` (Trong khi giảng viên cố vấn `lecturer1.demo` truy cập được `200 OK`) | **PASSED** |
| `P0_07` | Người dùng tự sửa `role = "LEADERSHIP"` trong body `PUT /api/dashboard/layout`, gọi `/api/auth/switch-role` trái phép, hoặc tương tác widget `W01` của Lãnh đạo | Bị từ chối `403 Forbidden`, quyền thực tế không đổi | **PASSED** |
| `P0_08` | Gọi `POST /api/auth/logout` rồi dùng lại JWT token cũ để gọi `/api/auth/me` | Token bị thu hồi, trả về `401 Unauthorized` | **PASSED** |
| `P0_09` | Người dùng đã đăng nhập gọi các API nghiệp vụ hợp lệ (`/auth/me`, `/dashboard/widgets`, `/dashboard/layout`, `/recommendations`, `/preferences/me`, `/experiments/tasks`) | Hoạt động bình thường `200 OK` | **PASSED** |

> **Tổng kết Test Runner:** `Passed! - Failed: 0, Passed: 9, Skipped: 0, Total: 9`

---

## 7. Các Vấn Đề Còn Tồn Tại (Dành cho Giai đoạn P1 / P2)

1. **Chưa có bản ghi tài khoản Sinh viên thật trong bảng `AspNetUsers` hiện tại:** Sau đợt làm sạch dữ liệu demo trước đó, bảng `AspNetUsers` hiện giữ 4 tài khoản (`sysadmin`, `leader.demo`, `lecturer1.demo`, `lecturer2.demo`). Tài khoản Sinh viên sẽ được nạp từ file Excel hoặc tạo trong giai đoạn P1/P2.
2. **Danh sách thu hồi Token (`InMemoryTokenRevocationService`) đang lưu trên RAM:** Phù hợp với kiến trúc Modular Monolith 1 instance hiện tại; nếu triển khai multi-instance hoặc cần bền vững qua các lần khởi động lại server ở P1/P2, có thể chuyển sang bảng `RevokedTokens` hoặc Redis.
3. **Tính năng Đổi mật khẩu (`change-password`) và Quản lý người dùng từ Excel:** Sẽ được triển khai ở giai đoạn P1 và P2 theo lộ trình.

---

## 8. Hướng Dẫn Chạy và Kiểm Tra Login

### Bước 1: Khởi động Backend API
```powershell
cd C:\Users\ADMIN\Documents\AdaptiveDashboardResearch\backend\AdaptiveDashboard.Backend
dotnet run --urls "http://localhost:5000"
```

### Bước 2: Khởi động Frontend React
```powershell
cd C:\Users\ADMIN\Documents\AdaptiveDashboardResearch\frontend
npm run dev
```

### Bước 3: Kiểm tra trên trình duyệt (`http://localhost:5173`)
1. Khi truy cập `http://localhost:5173`, hệ thống tự động chặn truy cập Dashboard và hiển thị trang **Đăng nhập (`LoginPage`)**.
2. Kiểm tra đăng nhập với các tài khoản hiện có trong Database:
   - **Vai trò Lãnh đạo (`LEADERSHIP`):**
     - Tài khoản: `leader.demo` (hoặc `leader@demo.edu.vn`)
     - Mật khẩu: `DemoPass_leader.demo_2026!`
     - Kết quả: Tự động điều hướng vào **Leadership Dashboard**, thanh Header hiển thị `Vai trò: Lãnh đạo` (đã khóa chuyển đổi vai trò).
   - **Vai trò Giảng viên (`LECTURER`):**
     - Tài khoản: `lecturer1.demo` (hoặc `lecturer1@demo.edu.vn`)
     - Mật khẩu: `DemoPass_lecturer1.demo_2026!`
     - Kết quả: Tự động điều hướng vào **Lecturer Dashboard**, thanh Header hiển thị `Vai trò: Giảng viên`.
3. Nhấn nút **Đăng xuất** ở góc phải Header hoặc chân Sidebar: Phiên đăng nhập bị hủy ngay lập tức và quay về màn hình Login.

---

## 9. Xác Nhận Toàn Vẹn Dữ Liệu Cơ Sở Dữ Liệu

Đã kiểm tra đối chiếu số lượng bản ghi của toàn bộ **27 bảng** trong PostgreSQL (`adaptive_dashboard_db`) trước và sau quá trình triển khai + kiểm thử:
- Không chạy bất kỳ migration nào làm thay đổi schema.
- Không xóa hoặc reset bất kỳ dữ liệu nào trong Database.
- Mọi dữ liệu tạm phục vụ quá trình chạy test tự động (`AuthAndRbacP0Tests`) đều được dọn sạch hoàn toàn trong `DisposeAsync()`.
- Số lượng bản ghi giữ nguyên tuyệt đối: `AspNetRoles` (4), `AspNetUsers` (4), `AspNetUserRoles` (4), `Widgets` (15), `WidgetRolePermissions` (19), `ExperimentTasks` (4), các bảng học vụ sạch (0).
