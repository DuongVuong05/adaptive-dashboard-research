# BÁO CÁO KHẢO SÁT TÀI LIỆU & THIẾT KẾ TRƯỚC TRIỂN KHAI (PRE-IMPLEMENTATION REPORT)
## GIAI ĐOẠN P1 – CHỨC NĂNG IMPORT DANH SÁCH NGƯỜI DÙNG TỪ EXCEL
**Dự án:** Adaptive Dashboard Research  
**Đường dẫn:** `C:\Users\ADMIN\Documents\AdaptiveDashboardResearch`  
**Ngày thực hiện:** 24/11/2026  
**Vai trò:** Senior Fullstack Engineer / Solution Architect

---

## 1. Danh Sách Tài Liệu Word (`.doc` / `.docx`) & Tài Liệu Nghiên Cứu Đã Tìm Thấy và Đã Đọc

Quá trình quét toàn bộ thư mục dự án (`C:\Users\ADMIN\Documents\AdaptiveDashboardResearch`) và các thư mục làm việc liên quan (`Documents`, `Downloads`) đã phát hiện và trích xuất nội dung toàn văn (bao gồm cả các bảng biểu XML bên trong `word/document.xml`) của các tài liệu sau:

### 1.1. Các tài liệu Word (`.docx`) đã đọc toàn văn và bảng biểu
1. **`C:\Users\ADMIN\Downloads\Danh_Sach_Sinh_Vien.docx`** (39,717 bytes):
   - **Nội dung thực tế:** Chứa bảng danh sách 41 sinh viên khóa K23 (cột `STT`, `Họ và tên`, `Ngày sinh`, `Mã sinh viên` dạng `DTC245200xxx`, `Chữ ký`).
   - **Tác động tới P1:** Đây là dữ liệu danh sách sinh viên thực tế bên ngoài. Theo Mục 7 quy định về đạo đức nghiên cứu và quyền riêng tư, hệ thống **tuyệt đối không tự ý nạp danh sách sinh viên thật này vào cơ sở dữ liệu** khi chưa có sự đồng thuận nghiên cứu (Informed Consent). Tuy nhiên, định dạng mã người dùng (ví dụ `DTC245200xxx` hoặc `SV001`, `GV001`) được tham khảo để thiết kế bộ kiểm tra chuẩn hóa `UserCode`.
2. **`C:\Users\ADMIN\Downloads\[ICTU]BM02_De_cuong_chi_tiet_Duong_Van_Vuong_Developer.docx`** (19,777 bytes) & **`[ICTU] BM03.TTCS_DuongVanVuong_Developer_Nhatkythuctap.docx`** (18,942 bytes):
   - **Nội dung thực tế:** Đề cương chi tiết và nhật ký thực tập của sinh viên Dương Văn Vương (`DTC245200671`, lớp `CNTTK23M`, Khoa CNTT - Trường ĐH CNTT & Truyền thông ICTU).
   - **Tác động tới P1:** Xác nhận bối cảnh tổ chức đào tạo gồm các đơn vị **Khoa (`FacultyCode` / `Department`)** và **Lớp hành chính (`ClassCode`)** của trường đại học.
3. **`C:\Users\ADMIN\Downloads\Bao_cao_Scrum_Duong_Van_Vuong.docx`** (37,618 bytes), **`DT20_Dương Văn Vương_DTC245200671_CNTTK23M.docx`** (7,910,923 bytes), **`Template_Muc_tieu_hoc_tap_tuan.docx`** (14,129 bytes), **`Trình bày nhóm.CNTT.K23M.docx`** (16,676 bytes):
   - **Nội dung thực tế:** Các báo cáo môn học khác của tác giả, không chứa yêu cầu xung đột với đề tài Adaptive Dashboard.

### 1.2. Các tài liệu Đề cương NCKH & Kiến trúc Markdown đã đọc
1. **`c:\Users\ADMIN\Downloads\Ke_hoach_NCKH_Adaptive_Dashboard.md`** (Tài liệu đề cương tổng thể 24 tuần, nguồn định hướng `Duong_Vuong.txt`).
2. **[LOGIN-AUTHENTICATION-AUDIT.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/LOGIN-AUTHENTICATION-AUDIT.md)** & **[LOGIN-P0-IMPLEMENTATION-REPORT.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/LOGIN-P0-IMPLEMENTATION-REPORT.md)**.
3. **[docs/architecture/database-schema.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/architecture/database-schema.md)**, **[docs/architecture/system-architecture.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/architecture/system-architecture.md)**, **[docs/architecture/api-design.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/architecture/api-design.md)**, **[docs/architecture/frontend-design.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/architecture/frontend-design.md)**.
4. **[docs/experiments/experiment-plan.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/experiments/experiment-plan.md)**.
5. **[docs/research/problem-statement.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/research/problem-statement.md)**, **[docs/research/research-questions.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/research/research-questions.md)**, **[docs/research/literature-review.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/research/literature-review.md)**, **[docs/research/behavior-data-design.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/research/behavior-data-design.md)**, **[docs/research/sequence-model-design.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/research/sequence-model-design.md)**.
6. **[README.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/README.md)**.

---

## 2. Các Yêu Cầu Quan Trọng Trích Xuất Từ Tài Liệu Nghiên Cứu

1. **Mô hình 3 vai trò nghiệp vụ + 1 vai trò quản trị hệ thống:**
   - Ba vai trò đối tượng nghiên cứu trên Dashboard: **Lãnh đạo (`LEADERSHIP` / `Leader`)**, **Giảng viên (`LECTURER` / `Lecturer`)**, **Sinh viên (`STUDENT` / `Student`)**.
   - Một vai trò quản trị kỹ thuật tách biệt: **Quản trị viên (`ADMIN`)** — chịu trách nhiệm vận hành hệ thống, quản lý tài khoản và cấu hình thực nghiệm, không tham gia làm lệch dữ liệu hành vi của 3 vai trò nghiệp vụ.
2. **Đạo đức nghiên cứu & Ẩn danh hóa dữ liệu (`ParticipantCode`):**
   - Trong `Ke_hoach_NCKH_Adaptive_Dashboard.md` (Mục IV.4 và VI.6): *"Dùng mã người tham gia ẩn danh; xin đồng ý trước khi ghi hành vi; không thu thập mật khẩu hoặc dữ liệu nhạy cảm."*
   - Phải tách biệt rõ thông tin định danh tài khoản (`UserCode`, `FullName`, `Email`) với mã người tham gia nghiên cứu (`ParticipantCode` lưu tại `AspNetUsers.AnonymizedSubjectCode`).
   - Không phải mọi tài khoản người dùng đều bắt buộc là người tham gia thực nghiệm (`ParticipantCode` có thể để trống). Khi có giá trị, `ParticipantCode` phải là duy nhất và không được suy diễn từ Email/SĐT.

---

## 3. Các Yêu Cầu Liên Quan Trực Tiếp Đến Giai Đoạn P1

1. **Luồng 2 bước bắt buộc (Preview ➔ Confirm):**
   - **Bước 1 – Preview (`POST /api/admin/users/import/preview`):** Đọc file `.xlsx`, kiểm tra định dạng, kiểm tra từng dòng dữ liệu, thống kê số dòng hợp lệ/lỗi/trùng lặp, trả về danh sách chi tiết từng dòng kèm trạng thái nhưng **tuyệt đối không ghi vào Database**.
   - **Bước 2 – Confirm (`POST /api/admin/users/import/confirm`):** Backend tự đọc và kiểm tra lại toàn bộ dữ liệu (không tin kết quả preview từ client), sử dụng `UserManager<ApplicationUser>` của ASP.NET Core Identity để tạo tài khoản và gán vai trò trong một giao dịch nhất quán (Atomic Transaction), đồng thời chống gửi trùng request (idempotency token / duplicate prevention).
2. **Chính sách mật khẩu an toàn:**
   - Không dùng chung một mật khẩu mặc định cho các tài khoản.
   - Không lưu mật khẩu dạng plain-text, không trả mật khẩu trong API response hoặc file Excel xuất ra, không ghi vào log.
   - Sinh mật khẩu ngẫu nhiên mật mã học (`RandomNumberGenerator`) đủ độ mạnh cho từng tài khoản khi gọi `UserManager.CreateAsync`, đánh dấu tài khoản cần thiết lập/kích hoạt mật khẩu lần đầu (`EmailConfirmed = false`).

---

## 4. Cấu Trúc Database Hiện Tại & Đánh Giá Tương Thích

Kiểm tra thực tế từ [IdentityEntities.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/IdentityEntities.cs), [AcademicDemoEntities.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/AcademicDemoEntities.cs) và [ApplicationDbContext.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs):

- **Bảng `AspNetUsers` (`ApplicationUser`):**
  - `Id` (`uuid`, PK)
  - `UserName` (`varchar(100)`, NOT NULL, UNIQUE Index)
  - `NormalizedUserName` (`varchar(100)`, Index)
  - `Email` (`varchar(256)`, NOT NULL, UNIQUE Index)
  - `NormalizedEmail` (`varchar(256)`, Index)
  - `FullName` (`varchar(150)`, NOT NULL)
  - `Department` (`varchar(150)`, Nullable)
  - `ActiveRoleId` (`uuid`, Nullable, FK ➔ `AspNetRoles.Id`)
  - `AnonymizedSubjectCode` (`varchar(50)`, Nullable, UNIQUE Index)
  - `ResearchConsent` (`boolean`, NOT NULL, default `false`)
  - `IsActive` (`boolean`, NOT NULL, default `true`)
  - `PasswordHash`, `SecurityStamp`, `ConcurrencyStamp`, `EmailConfirmed`, `LockoutEnabled`...
- **Bảng `AspNetRoles` (`ApplicationRole`):**
  - Đã seed 4 vai trò cố định: `ADMIN` (`Name = "Admin"`), `LEADERSHIP` (`Name = "Leadership"`), `LECTURER` (`Name = "Lecturer"`), `STUDENT` (`Name = "Student"`).
  - Ràng buộc Check Constraint: `"Code" IN ('ADMIN', 'LEADERSHIP', 'LECTURER', 'STUDENT')`.
- **Bảng `AcademicClasses` (`AcademicClass`):**
  - `Id` (`uuid`, PK), `ClassCode` (`varchar(30)`, UNIQUE Index), `ClassName`, `Department`, `CohortYear`, `AdvisorUserId`.
- **Bảng `Students` (`Student`):**
  - `Id` (`uuid`, PK), `StudentCode` (`varchar(30)`, UNIQUE Index), `UserId` (`uuid`, UNIQUE FK ➔ `AspNetUsers.Id`), `AcademicClassId` (`uuid`, FK ➔ `AcademicClasses.Id`), `Major`, `CurrentGpa`, `TotalCredits`, `AcademicStatus`.

> **Kết luận về Schema:** Cơ sở dữ liệu hiện tại **đã đáp ứng 100% các trường yêu cầu của P1**. **Không cần tạo bảng mới và không cần chạy Migration thay đổi cấu trúc DB.**

---

## 5. Bảng Mapping Giữa Cột Excel và Database

| Cột Excel | Bắt buộc? | Quy tắc kiểm tra (Validation Rules) | Mapping vào Entity / Bảng Database |
|---|:---:|---|---|
| `UserCode` | **Có** | Không rỗng, dài 3–100 ký tự, chỉ chứa chữ/số/gạch ngang/gạch dưới/chấm; không trùng trong file Excel và chưa tồn tại trong `AspNetUsers.NormalizedUserName` (hoặc `Students.StudentCode`). | `AspNetUsers.UserName` (và `Students.StudentCode` nếu là Sinh viên có `ClassCode`). |
| `FullName` | **Có** | Không rỗng, chuẩn hóa khoảng trắng thừa, tối đa 150 ký tự. | `AspNetUsers.FullName` |
| `Email` | **Có** | Không rỗng, đúng chuẩn định dạng Email (RFC), tối đa 256 ký tự; không trùng trong file Excel và chưa tồn tại trong `AspNetUsers.NormalizedEmail`. | `AspNetUsers.Email` |
| `Role` | **Có** | Chỉ chấp nhận 3 vai trò nghiệp vụ: `Leader` (hoặc `Leadership`), `Lecturer`, `Student` (không phân biệt hoa/thường). **Từ chối `Admin`** hoặc các chuỗi khác (`Role không hợp lệ`). Không tự suy đoán từ `UserCode`. | `AspNetUserRoles` & `AspNetUsers.ActiveRoleId` (Ánh xạ tới `ApplicationRole` có `Code` là `LEADERSHIP`, `LECTURER`, `STUDENT`). |
| `ClassCode` | Tùy chọn | Nếu có giá trị: bắt buộc phải tồn tại trong bảng `AcademicClasses.ClassCode` hiện có. Không tự động tạo lớp mới. Nếu không tồn tại ➔ báo lỗi `ClassCode không tồn tại`. | Nếu `Role == Student` và `ClassCode` hợp lệ: tạo bản ghi liên kết trong bảng `Students` với `AcademicClassId` tương ứng. |
| `FacultyCode` | Tùy chọn | Nếu có giá trị: tối đa 150 ký tự, chuẩn hóa khoảng trắng. | `AspNetUsers.Department` (và `Students.Major` nếu tạo hồ sơ `Student`). |
| `ParticipantCode`| Tùy chọn | Nếu có giá trị: tối đa 50 ký tự; không trùng trong file Excel và chưa tồn tại trong `AspNetUsers.AnonymizedSubjectCode`. Không tự sinh từ Email/Họ tên khi để trống. | `AspNetUsers.AnonymizedSubjectCode` |

---

## 6. Các API, Service và Component Có Thể Tái Sử Dụng

1. **Backend:**
   - Tái sử dụng thư viện `ClosedXML` (v0.105.1) đã cài đặt trong `AdaptiveDashboard.Backend.csproj`.
   - Tái sử dụng `UserManager<ApplicationUser>` và `RoleManager<ApplicationRole>` từ `AddIdentityCore<ApplicationUser>().AddRoles<ApplicationRole>().AddEntityFrameworkStores<ApplicationDbContext>()`.
   - Tái sử dụng `AuthClaimsExtensions` và chính sách `"AdminOnly"` (`[Authorize(Roles = "ADMIN")]`) đã xây dựng ở giai đoạn P0 trong [Program.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Program.cs#L140-L150).
2. **Frontend:**
   - Tái sử dụng `apiClient` ([client.ts](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/client.ts)) với cơ chế gửi `HttpOnly` cookie và in-memory Bearer token.
   - Tái sử dụng hệ thống CSS Variables / Design System ([design-system.css](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/styles/design-system.css)) và cấu trúc điều hướng của [Sidebar.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/Sidebar.tsx) / [RoleSubView.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/RoleSubView.tsx).

---

## 7. Đánh Giá Bảo Mật & Kiểm Soát Truy Cập

1. **Kiểm tra trạng thái P0:** Toàn bộ 9/9 test bảo mật P0 (`AuthAndRbacP0Tests`) đã đạt 100%, không có lỗi xác thực hay phân quyền tồn đọng.
2. **Phân quyền API Import P1:**
   - Tất cả các endpoint thuộc `/api/admin/users/import/*` (`preview`, `confirm`, `template`, `history/{id}`) đều bắt buộc gắn `[Authorize(Roles = "ADMIN")]`.
   - `STUDENT`, `LECTURER` và cả `LEADERSHIP` khi gọi vào `/api/admin/users/import/*` đều bị chặn bởi tầng Authorization Middleware với mã `403 Forbidden`.
3. **Bảo vệ Upload File:**
   - Kiểm tra phần mở rộng `.xlsx`, MIME type, kích thước tối đa (5 MB), kiểm tra chữ ký magic bytes ZIP/OpenXML (`PK\x03\x04`) trước khi mở bằng `ClosedXML`.
   - Giới hạn số dòng tối đa mỗi lần import (ví dụ: 500 dòng) để chống tấn công DoS làm cạn kiệt bộ nhớ.
   - Đọc trực tiếp trên `MemoryStream`, không lưu file tạm xuống ổ đĩa server.

---

## 8. Những Phần Còn Thiếu Cần Xây Dựng Mới Trong P1

1. **Backend:**
   - DTOs cho User Import Preview, Row Validation Detail, Confirm Request/Response và Import History (`Models/UserImportDtos.cs`).
   - Service `UserExcelImportService.cs`: xử lý tạo file mẫu `.xlsx`, đọc & validate toàn diện ở bước Preview, thực thi tạo tài khoản bằng `UserManager<ApplicationUser>` trong Transaction nguyên tử ở bước Confirm, và lưu nhật ký lịch sử phiên import.
   - Controller `AdminUserImportController.cs` tại đường dẫn `/api/admin/users/import` với 4 endpoints:
     - `POST /api/admin/users/import/preview`
     - `POST /api/admin/users/import/confirm`
     - `GET /api/admin/users/import/template`
     - `GET /api/admin/users/import/history/{id}`
2. **Frontend:**
   - Service `userImportService.ts` hỗ trợ gửi `FormData` kèm token/cookie xác thực.
   - Giao diện quản trị `AdminUserImportView.tsx`: chỉ hiển thị cho tài khoản có quyền `ADMIN`, hỗ trợ kéo thả/chọn file `.xlsx`, tải file mẫu, bảng xem trước (Preview) hiển thị rõ trạng thái từng dòng và các thẻ thống kê lỗi, nút xác nhận (Confirm) chỉ mở khi file hợp lệ, và màn hình kết quả sau import.

---

## 9. Kế Hoạch Triển Khai & Danh Sách File Dự Kiến Thay Đổi

### Các file Backend sẽ tạo/sửa:
1. `backend/AdaptiveDashboard.Backend/Models/UserImportDtos.cs` *(Tạo mới)*
2. `backend/AdaptiveDashboard.Backend/Services/UserExcelImportService.cs` *(Tạo mới)*
3. `backend/AdaptiveDashboard.Backend/Controllers/AdminUserImportController.cs` *(Tạo mới)*
4. `backend/AdaptiveDashboard.Backend/Program.cs` *(Sửa: Đăng ký `UserExcelImportService` vào DI container)*
5. `backend/AdaptiveDashboard.Tests/UserExcelImportP1Tests.cs` *(Tạo mới: Bộ >= 20 kịch bản kiểm thử tự động bao phủ toàn bộ yêu cầu Mục 8)*

### Các file Frontend sẽ tạo/sửa:
1. `frontend/src/api/services/userImportService.ts` *(Tạo mới)*
2. `frontend/src/api/index.ts` *(Sửa: Export `userImportService`)*
3. `frontend/src/views/AdminUserImportView.tsx` *(Tạo mới)*
4. `frontend/src/components/layout/Sidebar.tsx` & `frontend/src/App.tsx` *(Sửa: Bổ sung mục menu "Quản lý người dùng (Import)" chỉ hiển thị khi `user.activeRole === 'ADMIN'` hoặc `user.roles.includes('ADMIN')`)*
