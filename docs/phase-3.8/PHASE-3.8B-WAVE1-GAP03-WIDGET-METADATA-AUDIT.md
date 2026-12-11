# PHASE 3.8B – WAVE 1: GAP-03 W12 / W13 / W15 METADATA READ-ONLY AUDIT

**Dự án:** AdaptiveDashboardResearch  
**Thời điểm kiểm tra:** 2026-12-08 (22:25–22:28 UTC+7)  
**Chế độ:** **STRICT READ-ONLY AUDIT** — Chỉ đọc source code, chạy `SELECT` read-only trên `adaptive_dashboard_test_isolated` và gọi `GET` read-only API; **0 sửa code, 0 `UPDATE` DB, 0 kết nối live DB**.

---

## 1. ĐỐI CHIẾU 5 NGUỒN METADATA (`W12`, `W13`, `W15`)

| Nguồn kiểm tra | W12 | W13 | W15 | Đánh giá khớp gốc |
|---|---|---|---|---|
| **1. Kế hoạch nghiên cứu gốc** (`Ke_hoach_NCKH_Adaptive_Dashboard.md` Bảng II.2, dòng 76–79) | `Tiến độ học tập cá nhân` (Sinh viên) | `Lịch học` (Sinh viên) | `Công việc ưu tiên` (Cả ba vai trò) | **CHUẨN GỐC** |
| **2. Source code** (`DatabaseSeeder.cs:164-168`, `DashboardController.StandardWidgetTitles:34-37`, `frontend/src/mock/data.ts:15-18,33-36`, `WidgetRenderer.tsx:458,740,869`) | `Tiến độ học tập cá nhân` *(render tiến độ tín chỉ/GPA)* | `Lịch học` *(render thời khóa biểu)* | `Công việc ưu tiên` *(render danh sách việc ưu tiên theo vai trò)* | **PASS** *(ngoại trừ `DashboardController.UndoLayout:678` trả raw `i.Widget?.Name` không qua `CleanWidgetTitle`)* |
| **3. Seeder** (`AcademicP2Seeder.cs:759-762`, `normalizeWidgetsSql`) | **SAI:** `Name = 'Lịch học trong tuần'`; `Description = 'Thời khóa biểu học tập các môn học đã đăng ký trong tuần.'` | **SAI:** `Name = 'Gợi ý học tập cá nhân hóa'`; `Description = 'Gợi ý tài liệu, khóa học bổ trợ và lịch cố vấn học tập thích ứng.'` | **SAI:** `Name = 'Hoạt động gần đây'`; `Description = 'Nhật ký các thao tác và hoạt động học vụ mới nhất.'` | **FAIL (Ghi đè sai)** |
| **4. Test Database** (`adaptive_dashboard_test_isolated`, kết quả `SELECT` trực tiếp) | **SAI (DRIFT):** `Name = 'Lịch học trong tuần'`; `Description = 'Thời khóa biểu học tập các môn học đã đăng ký trong tuần.'` | **SAI (DRIFT):** `Name = 'Gợi ý học tập cá nhân hóa'`; `Description = 'Gợi ý tài liệu, khóa học bổ trợ và lịch cố vấn học tập thích ứng.'` | **SAI (DRIFT):** `Name = 'Hoạt động gần đây'`; `Description = 'Nhật ký các thao tác và hoạt động học vụ mới nhất.'` | **FAIL (DB bị drift)** |
| **5. API Metadata** (`GET /api/dashboard/widgets/catalog` & `GET /api/dashboard/widgets`, HTTP 200) | `title = "Tiến độ học tập cá nhân"` (**ĐÚNG** nhờ `CleanWidgetTitle`) **NHƯNG** `description = "Thời khóa biểu học tập các môn học đã đăng ký trong tuần."` (**SAI** từ DB) | `title = "Lịch học"` (**ĐÚNG**) **NHƯNG** `description = "Gợi ý tài liệu, khóa học bổ trợ và lịch cố vấn học tập thích ứng."` (**SAI** từ DB) | `title = "Công việc ưu tiên"` (**ĐÚNG**) **NHƯNG** `description = "Nhật ký các thao tác và hoạt động học vụ mới nhất."` (**SAI** từ DB) | **FAIL (Title đúng nhưng Description sai & lệch DB)** |

---

## 2. BẰNG CHỨNG TRUY VẤN & LOG THỰC TẾ

### A. Bằng chứng SQL `SELECT` trên `adaptive_dashboard_test_isolated` (`127.0.0.1:5443`)
```text
         current_database
----------------------------------
 adaptive_dashboard_test_isolated
(1 row)

 Code |           Name            |                            Description
------+---------------------------+-------------------------------------------------------------------
 W12  | Lịch học trong tuần       | Thời khóa biểu học tập các môn học đã đăng ký trong tuần.
 W13  | Gợi ý học tập cá nhân hóa | Gợi ý tài liệu, khóa học bổ trợ và lịch cố vấn học tập thích ứng.
 W15  | Hoạt động gần đây         | Nhật ký các thao tác và hoạt động học vụ mới nhất.
(3 rows)
```

### B. Bằng chứng API `GET /api/dashboard/widgets/catalog` & `GET /api/dashboard/widgets` (HTTP 200)
```json
[
  {
    "code": "W12",
    "title": "Tiến độ học tập cá nhân",
    "widgetName": "Tiến độ học tập cá nhân",
    "description": "Thời khóa biểu học tập các môn học đã đăng ký trong tuần."
  },
  {
    "code": "W13",
    "title": "Lịch học",
    "widgetName": "Lịch học",
    "description": "Gợi ý tài liệu, khóa học bổ trợ và lịch cố vấn học tập thích ứng."
  },
  {
    "code": "W15",
    "title": "Công việc ưu tiên",
    "widgetName": "Công việc ưu tiên",
    "description": "Nhật ký các thao tác và hoạt động học vụ mới nhất."
  }
]
```

### C. Kiểm tra SQL seed/migration khác
- Đã tìm kiếm `W12|W13|W15` trong `backend/schema.sql` và toàn bộ `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/*.sql`: **0 kết quả** (không có script SQL migration nào khác đụng vào tên/mô tả của W12/W13/W15).

---

## 3. TRẢ LỜI TRỰC TIẾP 8 CÂU HỎI XÁC MINH GAP-03

| STT | Câu hỏi xác minh | Kết quả | Trạng thái tiêu chí |
|---:|---|---|---|
| 1 | `W12` có đúng là *Tiến độ học tập cá nhân* không? | Đúng ở kế hoạch gốc, `DatabaseSeeder.cs`, `DashboardController.CleanWidgetTitle`, `WidgetRenderer.tsx`, `data.ts`; **SAI** ở `AcademicP2Seeder.cs:759`, Test DB (`Name` & `Description`) và API `description`. | **FAIL (Cần đồng bộ)** |
| 2 | `W13` có đúng là *Lịch học* không? | Đúng ở kế hoạch gốc, `DatabaseSeeder.cs`, `DashboardController.CleanWidgetTitle`, `WidgetRenderer.tsx`, `data.ts`; **SAI** ở `AcademicP2Seeder.cs:760`, Test DB (`Name` & `Description`) và API `description`. | **FAIL (Cần đồng bộ)** |
| 3 | `W15` có đúng là *Công việc ưu tiên* không? | Đúng ở kế hoạch gốc, `DatabaseSeeder.cs`, `DashboardController.CleanWidgetTitle`, `WidgetRenderer.tsx`, `data.ts`; **SAI** ở `AcademicP2Seeder.cs:762`, Test DB (`Name` & `Description`) và API `description`. | **FAIL (Cần đồng bộ)** |
| 4 | Seeder có ghi đè sai tên hoặc mô tả không? | **CÓ** — `AcademicP2Seeder.cs:759-762` (`normalizeWidgetsSql`) chạy `UPDATE "Widgets"` ghi đè sai cả `Name` và `Description` cho `W12`, `W13`, `W15` (cùng thay đổi nhẹ `W10`, `W11`, `W14`). | **FAIL (Lỗi gốc đã xác định)** |
| 5 | Database hiện tại có bị drift không? | **CÓ** — `adaptive_dashboard_test_isolated` đã bị drift 100% ở cả 3 bản ghi `W12`, `W13`, `W15`. *(Live DB `adaptive_dashboard_db` chưa truy vấn theo quy tắc an toàn — trạng thái Live DB là `NOT VERIFIED`, nhiều khả năng cũng bị drift nếu từng chạy `AcademicP2Seeder`.)* | **FAIL (Test DB drift)** |
| 6 | API catalog có trả metadata khác database không? | **CÓ** — `DashboardController.cs:93-94,146-147` dùng `CleanWidgetTitle` vá riêng `title`/`widgetName` nhưng trả nguyên `w.Description` từ DB → tạo ra tình trạng **tiêu đề một đằng, mô tả một nẻo** (ví dụ `W13` title là *"Lịch học"* nhưng description là *"Gợi ý tài liệu, khóa học bổ trợ..."*). Ngoài ra `UndoLayout` (dòng 678) không gọi `CleanWidgetTitle` nên trả `title` sai từ DB. | **FAIL (Lệch title vs description & UndoLayout)** |
| 7 | `WidgetRenderer` có ánh xạ đúng mã widget không? | **CÓ** — `WidgetRenderer.tsx:740` render `W12` là Tiến độ học tập cá nhân; dòng 458 render `W13` là Lịch học; dòng 869 render `W15` là Công việc ưu tiên. | **PASS** |
| 8 | Có ảnh hưởng tới 15 widgets hoặc RBAC không? | **KHÔNG** — Đủ 15 widgets `W01–W15`, `WidgetRolePermissions` ánh xạ theo `WidgetId` (UUID) và `WidgetRenderer` ánh xạ theo `Code`, không bị lệch quyền truy cập. | **PASS** |

**Tổng kết GAP-03:** **2 / 8 PASS** (WidgetRenderer & RBAC/15 widgets không bị ảnh hưởng) — **6 / 8 FAIL** (xác nhận lỗi metadata drift có thật ở Seeder, Test DB, API description và `UndoLayout`).

---

## 4. NGUYÊN NHÂN GỐC & ĐỀ XUẤT CÁCH SỬA Ở GIAI ĐOẠN TRIỂN KHAI

- **Nguyên nhân gốc đã có bằng chứng:** Đoạn `normalizeWidgetsSql` tại `backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs:747-764` được viết nhầm danh mục cũ (`W12 = Lịch học`, `W13 = Gợi ý học tập`, `W15 = Hoạt động gần đây`), ghi đè lên dữ liệu đúng mà `DatabaseSeeder.cs:164-168` đã seed trước đó.
- **Đề xuất cách sửa ở Phase 3.8B Implementation (chưa thực thi):**
  1. Cập nhật `AcademicP2Seeder.cs:757-762` về đúng tên và mô tả chuẩn của `DatabaseSeeder.cs:162-168` và Bảng II.2 kế hoạch gốc (`W12 = Tiến độ học tập cá nhân`, `W13 = Lịch học`, `W15 = Công việc ưu tiên`).
  2. Gọi `CleanWidgetTitle(i.Widget?.Code, i.Widget?.Name)` tại `DashboardController.cs:678` (`UndoLayout`) cho nhất quán.
  3. **Lưu ý quan trọng:** Chỉ sửa Seeder **KHÔNG** tự động sửa các DB đã seed nếu Seeder không chạy lại; do đó cần kèm 1 script SQL cập nhật dữ liệu (`UPDATE "Widgets" ... WHERE "Code" IN ('W12','W13','W15')`) chạy riêng trên Test DB (và trên Live DB trong đợt migration có phê duyệt).
- **File dự kiến bị ảnh hưởng khi sửa:**
  - `backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs` (dòng 747–764)
  - `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs` (dòng 678)
  - Script SQL đồng bộ dữ liệu `Widgets` trong `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/` (dự kiến tạo mới ở giai đoạn triển khai).
- **Rủi ro & Dependencies:** Rủi ro rất thấp (chỉ sửa text `Name`/`Description`, không đổi `Id`/`Code`/FK/RBAC); không phụ thuộc GVHD; là tiền đề cho `GAP-04` (`STU-T3`→W12, `STU-T4`→W13).
