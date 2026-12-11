# BÁO CÁO BÀN GIAO TRIỂN KHAI GIAI ĐOẠN P1 – CHỨC NĂNG IMPORT DANH SÁCH NGƯỜI DÙNG TỪ EXCEL
**Dự án:** Adaptive Dashboard Research  
**Đường dẫn:** `C:\Users\ADMIN\Documents\AdaptiveDashboardResearch`  
**Ngày hoàn thành:** 24/11/2026  
**Vai trò thực hiện:** Senior Fullstack Engineer / Solution Architect

---

## 1. Tóm Tắt Tài Liệu Word (`.doc` / `.docx`) và Tài Liệu Nghiên Cứu Đã Đọc

Trước khi triển khai mã nguồn P1, toàn bộ tài liệu Word (`.docx`) và tài liệu đề cương nghiên cứu khoa học / kiến trúc đã được đọc toàn văn (bao gồm cả cấu trúc bảng biểu XML trong `word/document.xml`):

1. **`C:\Users\ADMIN\Downloads\Danh_Sach_Sinh_Vien.docx`** (39,717 bytes):
   - Chứa bảng danh sách 41 sinh viên thực tế khóa K23 (cột `STT`, `Họ và tên`, `Ngày sinh`, `Mã sinh viên` dạng `DTC245200xxx`, `Chữ ký`).
   - **Tuân thủ đạo đức nghiên cứu:** Tuyệt đối không tự ý import danh sách sinh viên thật này vào cơ sở dữ liệu khi chưa có sự đồng thuận nghiên cứu (Informed Consent). Định dạng mã `DTC245200xxx` / `SVxxx` được dùng để thiết kế biểu thức chính quy kiểm tra `UserCode`.
2. **`C:\Users\ADMIN\Downloads\[ICTU]BM02_De_cuong_chi_tiet_Duong_Van_Vuong_Developer.docx`** & **`[ICTU] BM03.TTCS_DuongVanVuong_Developer_Nhatkythuctap.docx`**:
   - Cung cấp ngữ cảnh đơn vị đào tạo (`ClassCode`, `FacultyCode` / `Department` thuộc Trường ĐH CNTT & Truyền thông ICTU).
3. **`c:\Users\ADMIN\Downloads\Ke_hoach_NCKH_Adaptive_Dashboard.md`** (Đề cương nghiên cứu 24 tuần, nguồn định hướng `Duong_Vuong.txt`) cùng 11 tài liệu kiến trúc/nghiên cứu trong `docs/`:
   - Quy định rõ 3 vai trò đối tượng nghiên cứu (`LEADERSHIP`, `LECTURER`, `STUDENT`) tách biệt với vai trò quản trị hệ thống (`ADMIN`), yêu cầu ẩn danh hóa đối tượng thực nghiệm qua `ParticipantCode` (`AnonymizedSubjectCode`), và nguyên tắc đồng thuận nghiên cứu (`ResearchConsent`).

*(Chi tiết khảo sát trước triển khai được lưu tại: **[P1-EXCEL-IMPORT-PRE-IMPLEMENTATION-REPORT.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/P1-EXCEL-IMPORT-PRE-IMPLEMENTATION-REPORT.md)**).*

---

## 2. Các Yêu Cầu Từ Đề Cương Đã Được Áp Dụng

1. **Phân quyền 3 vai trò nghiệp vụ chuẩn xác:** Chỉ cho phép import các tài khoản có `Role` thuộc 3 vai trò nghiên cứu: `Leader` (hoặc `Leadership`), `Lecturer`, `Student`. Mọi nỗ lực gán quyền `Admin` hoặc vai trò lạ trong file Excel đều bị từ chối ngay từ bước Preview.
2. **Tách biệt định danh cá nhân và mã ẩn danh nghiên cứu (`ParticipantCode`):**
   - Không bắt buộc mọi tài khoản import đều là đối tượng thực nghiệm (`ParticipantCode` là cột tùy chọn).
   - Khi `ParticipantCode` để trống, hệ thống giữ giá trị `NULL` (kèm cảnh báo nhẹ ở bước Preview), tuyệt đối không tự sinh mã từ Email, Họ tên hay thông tin cá nhân.
   - Khi `ParticipantCode` có giá trị, hệ thống kiểm tra không chứa ký tự `@` (chống dùng email làm mã ẩn danh) và kiểm tra tính duy nhất trên cả file Excel lẫn cột `AspNetUsers.AnonymizedSubjectCode`.
3. **Mặc định `ResearchConsent = false`:** Tài khoản mới được khởi tạo với `ResearchConsent = false` đúng chuẩn đạo đức nghiên cứu (chỉ thu thập hành vi phục vụ huấn luyện mô hình khi người dùng chủ động cấp quyền opt-in).

---

## 3. Kiến Trúc Chức Năng Import Người Dùng

```mermaid
flowchart LR
    subgraph Frontend["React 19 + TypeScript (Admin Only)"]
        UI[AdminUserImportView.tsx] -->|1. Upload .xlsx| PRE_API
        UI -->|2. Confirm .xlsx| CONF_API
        UI -->|Tải mẫu| TPL_API
    end

    subgraph Backend["ASP.NET Core (.NET 10) - [Authorize(Roles='ADMIN')]"]
        TPL_API[GET /api/admin/users/import/template]
        PRE_API[POST /api/admin/users/import/preview]
        CONF_API[POST /api/admin/users/import/confirm]
        HIST_API[GET /api/admin/users/import/history/id]
        SVC[UserExcelImportService]
        UM[ASP.NET Core Identity<br/>UserManager & PasswordHasher]
    end

    subgraph Database["PostgreSQL 16"]
        DB_U[(AspNetUsers)]
        DB_UR[(AspNetUserRoles)]
        DB_S[(Students & AcademicClasses)]
    end

    PRE_API --> SVC
    CONF_API --> SVC
    SVC -->|Re-validate & Atomic Tx| UM
    UM --> DB_U & DB_UR
    SVC --> DB_S
```

---

## 4. Luồng Xử Lý Từ Excel Đến ASP.NET Core Identity

1. **Kiểm tra tệp tải lên (File Security Gate):**
   - Kiểm tra dung lượng `<= 5 MB`, phần mở rộng `.xlsx`, MIME type hợp lệ và kiểm tra **4 byte chữ ký gốc OpenXML/ZIP (`PK\x03\x04`)** trên `MemoryStream` (không lưu file xuống đĩa cứng).
2. **Bước 1 – Preview (`PreviewAsync`):**
   - Đọc trang tính `Users` (hoặc trang tính đầu tiên) bằng `ClosedXML`.
   - Kiểm tra sự tồn tại của 4 cột bắt buộc (`UserCode`, `FullName`, `Email`, `Role`) và 3 cột tùy chọn (`ClassCode`, `FacultyCode`, `ParticipantCode`).
   - Giới hạn tối đa `500 dòng/lần`.
   - Kiểm tra từng dòng đối chiếu với cả tập dữ liệu trong file Excel và dữ liệu hiện có trong PostgreSQL (`AspNetUsers`, `Students`, `AcademicClasses`).
   - Trả về đầy đủ các bộ đếm (`totalRows`, `validRows`, `invalidRows`, `existingAccountCount`, `duplicateEmailCount`, `duplicateUserCodeCount`, `duplicateParticipantCodeCount`, `invalidRoleCount`, `missingClassCodeCount`) và danh sách trạng thái từng dòng. **Không ghi bất kỳ dữ liệu nào vào Database.**
3. **Bước 2 – Confirm (`ConfirmImportAsync`):**
   - Chặn gửi trùng request đồng thời bằng khóa `ActiveConfirmLocks` theo mã băm `SHA-256` của file.
   - Tự chạy lại toàn bộ quá trình đọc và kiểm tra file Excel tại Backend (không tin dữ liệu preview từ Frontend).
   - Mở giao dịch nguyên tử (`BeginTransactionAsync`):
     - Với mỗi dòng: sinh một mật khẩu ngẫu nhiên mật mã học 24 ký tự bằng `RandomNumberGenerator`, gọi `_userManager.CreateAsync(appUser, oneTimeRandomPassword)` để Identity băm mật khẩu chuẩn PBKDF2, sau đó hủy bỏ biến mật khẩu ngay trong bộ nhớ.
     - Gán vai trò qua `_userManager.AddToRoleAsync(appUser, roleEntity.Name!)` và cập nhật `ActiveRoleId`.
     - Nếu người dùng có vai trò `Student` và có `ClassCode` hợp lệ (đã tồn tại trong `AcademicClasses`), tạo bản ghi hồ sơ `Student` liên kết với `AcademicClassId`.
   - Commit giao dịch và lưu báo cáo lịch sử vào `ImportHistoryStore` (không chứa mật khẩu hay password hash).

---

## 5. Bảng Mapping Excel – Entity – Database

| Cột Excel | Bắt buộc | Entity Property | Bảng & Cột PostgreSQL | Ràng buộc & Xử lý |
|---|:---:|---|---|---|
| `UserCode` | Có | `ApplicationUser.UserName` | `AspNetUsers."UserName"` (`UNIQUE`) | Chuẩn hóa trim, regex `^[A-Za-z0-9._\-]{3,100}$`, kiểm tra trùng trong file & DB. |
| `FullName` | Có | `ApplicationUser.FullName` | `AspNetUsers."FullName"` | Chuẩn hóa khoảng trắng kép, tối đa 150 ký tự. |
| `Email` | Có | `ApplicationUser.Email` | `AspNetUsers."Email"` (`UNIQUE`) | Chuẩn hóa chữ thường, kiểm tra RFC email, kiểm tra trùng trong file & DB. |
| `Role` | Có | `ApplicationUserRole.RoleId` & `ActiveRoleId` | `AspNetUserRoles` & `AspNetUsers."ActiveRoleId"` | Chỉ nhận `Leader`/`Leadership` ➔ `LEADERSHIP`, `Lecturer` ➔ `LECTURER`, `Student` ➔ `STUDENT`. Từ chối `Admin`. |
| `ClassCode` | Không | `Student.AcademicClassId` | `AcademicClasses."ClassCode"` ➔ `Students."AcademicClassId"` | Nếu có giá trị, bắt buộc phải tồn tại sẵn trong `AcademicClasses` (không tự tạo lớp mới). |
| `FacultyCode` | Không | `ApplicationUser.Department` | `AspNetUsers."Department"` | Tối đa 150 ký tự. |
| `ParticipantCode`| Không | `ApplicationUser.AnonymizedSubjectCode` | `AspNetUsers."AnonymizedSubjectCode"` (`UNIQUE`) | Nếu có giá trị: không chứa `@`, tối đa 50 ký tự, không trùng trong file & DB. Nếu trống: lưu `NULL`. |

---

## 6. Danh Sách API Mới Được Bổ Sung

Triển khai tại [AdminUserImportController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AdminUserImportController.cs) với quyền `[Authorize(Roles = "ADMIN")]`:

| HTTP Method | URL Endpoint | Quyền truy cập | Chức năng |
|---|---|---|---|
| `GET` | `/api/admin/users/import/template` | `ADMIN` | Tải file mẫu `user_import_template.xlsx` chuẩn 7 cột. |
| `POST` | `/api/admin/users/import/preview` | `ADMIN` | Upload file `.xlsx` để kiểm tra lỗi từng dòng và xem trước thống kê (không ghi DB). |
| `POST` | `/api/admin/users/import/confirm` | `ADMIN` | Xác nhận thực thi tạo tài khoản Identity và gán Role trong giao dịch nguyên tử. |
| `GET` | `/api/admin/users/import/history/{id}` | `ADMIN` | Xem chi tiết báo cáo lịch sử của một phiên import theo `ImportId`. |
| `GET` | `/api/admin/users/import/history` | `ADMIN` | Lấy danh sách lịch sử các phiên import trong phiên hoạt động. |

---

## 7. Danh Sách Frontend Component Mới Hoặc Đã Sửa

1. **[frontend/src/api/services/userImportService.ts](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/userImportService.ts)** *(Tạo mới)*: Client gọi 4 API quản trị import Excel với `credentials: 'include'` và in-memory Bearer token.
2. **[frontend/src/views/AdminUserImportView.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/AdminUserImportView.tsx)** *(Tạo mới)*:
   - Giao diện kéo thả hoặc chọn file `.xlsx`, nút tải file mẫu.
   - Bảng thống kê 8 chỉ số Preview (Tổng dòng, Hợp lệ, Dòng lỗi, Đã tồn tại, Trùng Email, Trùng UserCode, Role không hợp lệ, ClassCode không tồn tại).
   - Bảng chi tiết từng dòng phân biệt rõ dòng hợp lệ, cảnh báo màu cam (`ParticipantCode` trống) và lỗi nghiêm trọng màu đỏ.
   - Nút **Xác nhận Import** bị khóa cứng (`disabled`) cho tới khi file được Preview thành công với `canConfirm === true`, kèm hộp thoại xác nhận trước khi ghi DB.
3. **[frontend/src/components/layout/Sidebar.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/Sidebar.tsx)** & **[frontend/src/App.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/App.tsx)** *(Sửa)*: Chỉ hiển thị mục menu `"Quản lý người dùng (Import)"` khi tài khoản đăng nhập có quyền `ADMIN`.

---

## 8. Danh Sách Toàn Bộ File Thay Đổi

### Tạo mới:
- [P1-EXCEL-IMPORT-PRE-IMPLEMENTATION-REPORT.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/P1-EXCEL-IMPORT-PRE-IMPLEMENTATION-REPORT.md)
- [backend/AdaptiveDashboard.Backend/Models/UserImportDtos.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Models/UserImportDtos.cs)
- [backend/AdaptiveDashboard.Backend/Services/UserExcelImportService.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Services/UserExcelImportService.cs)
- [backend/AdaptiveDashboard.Backend/Controllers/AdminUserImportController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/AdminUserImportController.cs)
- [backend/AdaptiveDashboard.Tests/UserExcelImportP1Tests.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/UserExcelImportP1Tests.cs)
- [frontend/src/api/services/userImportService.ts](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/userImportService.ts)
- [frontend/src/views/AdminUserImportView.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/AdminUserImportView.tsx)
- [P1-EXCEL-IMPORT-IMPLEMENTATION-REPORT.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/P1-EXCEL-IMPORT-IMPLEMENTATION-REPORT.md)

### Chỉnh sửa:
- [backend/AdaptiveDashboard.Backend/Program.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Program.cs) (Đăng ký `UserExcelImportService`)
- [frontend/src/api/index.ts](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/index.ts) (Export `userImportService`)
- [frontend/src/components/layout/Sidebar.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/Sidebar.tsx) (Thêm mục menu Admin)
- [frontend/src/App.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/App.tsx) (Điều hướng `AdminUserImportView`)

---

## 9. Migration & Cấu Trúc Cơ Sở Dữ Liệu

- **Số lượng Migration mới:** **0 (Không cần Migration).**
- **Lý do:** Các bảng `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AcademicClasses` và `Students` hiện có trong PostgreSQL đã có đầy đủ các cột, khóa ngoại và ràng buộc `UNIQUE` (`UserName`, `Email`, `AnonymizedSubjectCode`, `ClassCode`) đáp ứng chính xác 100% yêu cầu của P1.

---

## 10. Chính Sách Xử Lý Lỗi và Transaction (`ALL_OR_NOTHING_ATOMIC`)

- Hệ thống áp dụng chính sách **Giao dịch Nguyên tử Toàn phần (`ALL_OR_NOTHING_ATOMIC`)**:
  1. Nếu file Excel có bất kỳ dòng nào không hợp lệ (`invalidRows > 0`), bước Preview trả về `canConfirm = false` và bước Confirm từ chối thực thi (`422 UnprocessableEntity`), không tạo bất kỳ tài khoản nào.
  2. Trong quá trình Confirm, toàn bộ lệnh tạo `ApplicationUser`, gán `ApplicationUserRole`, cập nhật `ActiveRoleId` và tạo `Student` đều nằm trong một giao dịch `BeginTransactionAsync`. Nếu có lỗi phát sinh ở bất kỳ dòng nào, toàn bộ giao dịch được `RollbackAsync` về trạng thái ban đầu.

---

## 11. Các Biện Pháp Bảo Mật Đã Áp Dụng

1. **Kiểm soát quyền truy cập nghiêm ngặt (`[Authorize(Roles = "ADMIN")]`):** Chỉ Quản trị viên hệ thống (`ADMIN`) mới được gọi các API `/api/admin/users/import/*`. Các vai trò `STUDENT`, `LECTURER` và cả `LEADERSHIP` đều bị từ chối với mã `403 Forbidden`.
2. **Chống leo thang đặc quyền qua Excel:** Hàm `TryMapPermittedImportRole` chỉ chấp nhận `Leader`/`Leadership`, `Lecturer`, `Student`. Nếu file Excel chứa dòng có Role là `Admin`, hệ thống báo lỗi `Role không hợp lệ`.
3. **Bảo mật mật khẩu:** Sinh mật khẩu ngẫu nhiên 24 ký tự bằng `RandomNumberGenerator` riêng biệt cho từng tài khoản, băm qua PBKDF2 của `UserManager.CreateAsync`. Không dùng mật khẩu mặc định chung, không lưu plain-text, không trả về mật khẩu hay `PasswordHash`/`SecurityStamp` trong bất kỳ API response hoặc log nào.
4. **An toàn xử lý tệp:** Kiểm tra magic bytes `PK\x03\x04`, giới hạn 5 MB và 500 dòng, xử lý hoàn toàn trên `MemoryStream`.

---

## 12. Kết Quả Unit Test / Integration Test & Build

### 12.1. Kết quả Build
- **Backend & Test Project (`dotnet build --no-restore`):** Thành công (**0 Error(s)**).
- **Frontend (`npm --prefix frontend run build`):** Thành công (**0 Error(s)**, bundle `dist/assets/index-2PMch66N.js`).

### 12.2. Kết quả 20 Kịch bản Kiểm thử P1 + 9 Kịch bản P0 (Tổng cộng 29/29 PASSED)
Chạy lệnh:
```powershell
dotnet test --no-build --filter "AuthAndRbacP0Tests|UserExcelImportP1Tests" backend/AdaptiveDashboard.Tests/AdaptiveDashboard.Tests.csproj
```

| Mã Test | Nội dung kiểm thử | Kết quả |
|---|---|---|
| `P1_01` | Upload file Excel `.xlsx` hợp lệ | **PASSED** |
| `P1_02` | Upload file không phải Excel (`.csv` và file text đổi đuôi `.xlsx`) bị từ chối `400` | **PASSED** |
| `P1_03` | File Excel thiếu cột bắt buộc (`Email`, `Role`) bị từ chối `400` kèm danh sách cột thiếu | **PASSED** |
| `P1_04` | File Excel rỗng (không có dòng dữ liệu) bị từ chối `400` | **PASSED** |
| `P1_05` | Phát hiện `UserCode` trùng trong Database và trùng lặp ngay trong file Excel | **PASSED** |
| `P1_06` | Phát hiện `Email` trùng trong Database và trùng lặp trong file Excel | **PASSED** |
| `P1_07` | Phát hiện `Role` không tồn tại hoặc cố tình gán quyền `Admin` (`Role không hợp lệ`) | **PASSED** |
| `P1_08` | Phát hiện `ClassCode` không tồn tại trong bảng `AcademicClasses` | **PASSED** |
| `P1_09` | Phát hiện `ParticipantCode` trùng trong Database và trong file Excel | **PASSED** |
| `P1_10` | Dòng hợp lệ được preview chuẩn xác, tự chuẩn hóa khoảng trắng và email, giữ `ParticipantCode = null` khi trống | **PASSED** |
| `P1_11` | Bước Preview tuyệt đối không tạo tài khoản trong Database | **PASSED** |
| `P1_12` | Bước Confirm tạo tài khoản bằng Identity `UserManager`, gán đúng Role `Leader`/`Lecturer`/`Student`, liên kết lớp và lưu lịch sử import | **PASSED** |
| `P1_13` | Chống tạo tài khoản trùng khi gửi request Confirm nhiều lần | **PASSED** |
| `P1_14` | Tài khoản `Student` gọi API import bị từ chối `403 Forbidden` | **PASSED** |
| `P1_15` | Tài khoản `Lecturer` và `Leader` (không có quyền `Admin`) gọi API import bị từ chối `403 Forbidden` | **PASSED** |
| `P1_16` | Người dùng chưa đăng nhập gọi API import bị từ chối `401 Unauthorized` | **PASSED** |
| `P1_17` | File vượt quá dung lượng tối đa (5 MB) bị từ chối `400 BadRequest` | **PASSED** |
| `P1_18` | File có dòng lỗi khi gọi Confirm sẽ Rollback toàn bộ giao dịch (`ALL_OR_NOTHING_ATOMIC`) | **PASSED** |
| `P1_19` | Không có mật khẩu, `passwordHash` hay `securityStamp` trong bất kỳ API response nào | **PASSED** |
| `P1_20` | Toàn bộ chức năng đăng nhập và phân quyền P0 (9/9 test P0 + `P1_20`) vẫn hoạt động hoàn hảo | **PASSED** |

> **Kết quả Test Runner:** `Passed! - Failed: 0, Passed: 29, Skipped: 0, Total: 29`

---

## 13. Các Vấn Đề Chưa Giải Quyết (Ngoài Phạm Vi P1)

1. **Dịch vụ gửi Email kích hoạt / đặt mật khẩu lần đầu (SMTP / Email Provider):** Hiện tại tài khoản được tạo với mật khẩu ngẫu nhiên đã băm PBKDF2 và gắn trạng thái `PENDING_FIRST_TIME_PASSWORD_SETUP` (`EmailConfirmed = false`). Để người dùng nhận liên kết đặt mật khẩu qua email thực tế, cần tích hợp SMTP hoặc cơ chế cấp token kích hoạt ở giai đoạn tiếp theo.
2. **Import dữ liệu học vụ chi tiết (Điểm số, Môn học, Bài tập, Lịch học):** Theo đúng giới hạn phạm vi P1 (Mục 7), chức năng P1 chỉ import tài khoản người dùng và phân quyền Identity, không tự động nạp điểm số hay lịch học thật.

---

## 14. Hướng Dẫn Sử Dụng Chức Năng

1. **Đăng nhập với tài khoản Quản trị viên (`ADMIN`):**
   - Truy cập `http://localhost:5173`.
   - Đăng nhập bằng tài khoản Admin: `sysadmin` / `DemoPass_sysadmin_2026!`.
2. **Mở trang Quản lý Người dùng (Import):**
   - Trên thanh Sidebar bên trái, chọn mục **"Quản lý người dùng (Import)"**.
3. **Tải file mẫu & Chuẩn bị dữ liệu:**
   - Nhấn nút **"Tải File Excel Mẫu (.xlsx)"** để lấy file mẫu `user_import_template.xlsx`.
   - Điền danh sách người dùng vào sheet `Users` (các cột: `UserCode`, `FullName`, `Email`, `Role`, `ClassCode`, `FacultyCode`, `ParticipantCode`).
4. **Kiểm tra Xem trước (Preview) & Xác nhận (Confirm):**
   - Kéo thả file `.xlsx` vào khung tải lên và nhấn **"1. Kiểm tra & Xem trước dữ liệu (Preview)"**.
   - Xem bảng thống kê và trạng thái từng dòng. Khi 100% dòng hợp lệ, nút **"2. Xác nhận Import vào Hệ thống"** sẽ sáng lên màu xanh lá.
   - Nhấn xác nhận trong hộp thoại để hoàn tất khởi tạo tài khoản.

---

## 15. Giới Hạn, Rủi Ro Còn Lại & Xác Nhận Toàn Vẹn Database

- **Giới hạn hiện tại:** Lịch sử các phiên import (`ImportHistoryStore`) đang được lưu trên bộ nhớ in-memory của tiến trình Web API để không phải tạo thêm bảng mới làm thay đổi schema Database.
- **Xác nhận toàn vẹn Database:** Đã kiểm tra đối chiếu toàn bộ 27 bảng trong PostgreSQL sau khi chạy bộ 29 kịch bản test tự động: mọi dữ liệu test tạm đều được dọn sạch 100% trong `DisposeAsync()`, số lượng bản ghi các bảng giữ nguyên tuyệt đối (`AspNetRoles`: 4, `AspNetUsers`: 4, `AspNetUserRoles`: 4, `Widgets`: 15, `WidgetRolePermissions`: 19, các bảng học vụ: 0).
