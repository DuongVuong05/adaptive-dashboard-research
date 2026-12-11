# PHASE 3.8C – BÁO CÁO LẬP KẾ HOẠCH TRIỂN KHAI GAP-03 (READ-ONLY)

**Dự án:** AdaptiveDashboardResearch  
**Thời điểm hoàn tất:** 2026-12-09 (UTC+7)  
**Chế độ thực hiện:** **STRICT READ-ONLY PLANNING** — Không sửa source code, không tạo/chạy SQL migration thật, không chạm live DB, không sửa `.env`, không thay đổi Git, không chuyển sang triển khai.

---

## 1. TÓM TẮT PHÁT HIỆN & NGUYÊN NHÂN GỐC

- **Nguyên nhân gốc đã xác minh 100%:** `backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs:759-762` (`normalizeWidgetsSql`) chạy `UPDATE "Widgets"` ghi đè sai `Name` và `Description` cho `W12`, `W13`, `W15` lên trên dữ liệu đúng do `DatabaseSeeder.cs:164-168` tạo ra.
- **Tác động dây chuyền qua các API:** Quét toàn bộ controller/service cho thấy **7 thành phần Backend** (`DashboardController`, `RecommendationsController`, `RecommendationEngineService`, `PreferencesController`, `InteractionsController`, `ExperimentsController`, `RecommendationFeedbacksController`) đều đọc trực tiếp `Widgets.Name` / `Widgets.Description` từ DB. Chỉ riêng 4 endpoint của `DashboardController` dùng `CleanWidgetTitle` vá riêng `title`, nhưng `description` vẫn sai và `UndoLayout` (`DashboardController.cs:678`) không dùng `CleanWidgetTitle`.
- **Giải pháp tối thiểu an toàn:** Sửa nguồn gốc tại `AcademicP2Seeder.cs:759-762` + áp dụng 01 script SQL idempotent chỉ cập nhật đúng 3 dòng `W12`, `W13`, `W15` (theo cặp `Code` + `Id`) + thêm `CleanWidgetTitle` tại `DashboardController.cs:678`. Không thay đổi API contract, không sửa `DashboardGrid.tsx`/`DashboardContext.tsx` (vì `GAP-02` đã 6/6 PASS).

---

## 2. METADATA CHUẨN & CÁC ĐIỂM CẦN NGƯỜI DÙNG / GVHD XÁC NHẬN

| Widget | Title chuẩn theo Kế hoạch gốc (`Ke_hoach_NCKH_Adaptive_Dashboard.md` Bảng II.2) | Description khuyến nghị (`DatabaseSeeder.cs:164-168`) | Trạng thái |
|---|---|---|---|
| **W12** | `Tiến độ học tập cá nhân` | `"Tiến độ tích lũy tín chỉ, tiến độ chuẩn đầu ra và đồ thị GPA qua các kỳ."` | Title: **PASS** / Description: **`NEEDS DECISION`** |
| **W13** | `Lịch học` *(lưu ý: cần xác nhận giữ `Lịch học` hay đổi `Lịch học trên lớp`)* | `"Thời khóa biểu các lớp học phần, phòng học và thông báo đổi lịch trong ngày."` | Title: **PASS (xác nhận câu chữ)** / Description: **`NEEDS DECISION`** |
| **W15** | `Công việc ưu tiên` *(lưu ý: cần xác nhận giữ `Công việc ưu tiên` hay đổi `Nhiệm vụ ưu tiên`)* | `"Danh sách tác vụ cần xử lý ngay theo vai trò (duyệt điểm, nộp bài, xem lịch)."` | Title: **PASS (xác nhận câu chữ)** / Description: **`NEEDS DECISION`** |

*(Vì `Ke_hoach_NCKH_Adaptive_Dashboard.md` Bảng II.2 không có cột Description, 3 chuỗi Description ở trên được trích nguyên văn từ `DatabaseSeeder.cs:164-168` và đánh dấu `NEEDS DECISION` để người dùng/GVHD chốt giữa `DatabaseSeeder.cs` và `frontend/src/mock/data.ts:33-36`.)*

---

## 3. TÀI LIỆU ĐÃ TẠO TRONG PHASE 3.8C

1. `docs/phase-3.8/PHASE-3.8C-GAP03-IMPLEMENTATION-PLAN.md` — Phân tích metadata chuẩn, Seeder, 7 controller/service API, thiết kế SQL migration minh họa + rollback, và bảng file dự kiến sửa.
2. `docs/phase-3.8/PHASE-3.8C-GAP03-REGRESSION-TEST-PLAN.md` — Kế hoạch kiểm thử hồi quy 6 nhóm (`E1`–`E6`: Metadata, API, 15 Widgets, RBAC, Chức năng Dashboard `D0/D1/D2`, Bảo toàn 5 bảng dữ liệu nghiên cứu).
3. `docs/phase-3.8/PHASE-3.8C-REPORT.md` — Báo cáo tổng kết Phase 3.8C (tài liệu này).

---

## 4. PHÂN LOẠI TRẠNG THÁI, RỦI RO & CHƯA XÁC MINH

| Hạng mục | Trạng thái | Ghi chú |
|---|---|---|
| Xác định nguyên nhân gốc & phạm vi ảnh hưởng API (`GAP-03`) | **PASS** | Đã xác minh trực tiếp trên mã nguồn, Test DB và API. |
| Kế hoạch sửa Seeder, `UndoLayout`, SQL idempotent & Regression Test | **PASS** | Hoàn thiện đầy đủ, không đụng `GAP-02` (`DashboardGrid`/`DashboardContext`). |
| Trạng thái metadata `W12/W13/W15` & UUID thực tế trên **Live DB `adaptive_dashboard_db`** | **`NOT VERIFIED`** | Không kết nối Live DB theo quy tắc an toàn; bắt buộc chạy `PRE-CHECK` trên Live DB trước khi áp dụng migration thật. |
| Câu chữ `Description` chuẩn (và xác nhận nhỏ câu chữ title `W13`/`W15`) | **`NEEDS DECISION`** | Chờ người dùng / GVHD xác nhận chọn `DatabaseSeeder.cs` hay `data.ts`. |
| Thực thi sửa code & chạy migration trên Test DB / Live DB | **`BLOCKED` (Chờ phê duyệt)** | Dừng theo yêu cầu Phase 3.8C, chờ người dùng phê duyệt mới triển khai. |

### Rủi ro migration chính
1. **Lệch UUID trên Live DB (`NEEDS VERIFICATION`):** Nếu Live DB có `Widgets.Id` khác UUID cố định của `DatabaseSeeder.cs`, precondition guard sẽ tự động `RAISE EXCEPTION` và `ROLLBACK` an toàn (không làm hỏng dữ liệu, nhưng cần kiểm tra `PRE-CHECK` trước).
2. **Quên sửa `AcademicP2Seeder.cs` trước khi chạy SQL:** Nếu chỉ chạy SQL mà không sửa Seeder, lần khởi động Backend kế tiếp sẽ ghi đè sai trở lại.
3. **Lỗi encoding PowerShell 5.1:** Bắt buộc chạy script SQL bằng `psql -v ON_ERROR_STOP=1 -f` (UTF-8), không pipe qua `Get-Content` mặc định.

---

## 5. XÁC NHẬN AN TOÀN READ-ONLY

- **Source code Backend / Frontend:** **0 file bị sửa.**
- **SQL / Migration / Seeder:** **0 file tạo mới, 0 file bị sửa, 0 migration được chạy.**
- **Live DB (`adaptive_dashboard_db`) & Test DB:** **0 kết nối, 0 ghi dữ liệu.**
- **`.env` / secrets / Git:** **0 thay đổi.**
- **Trạng thái:** **DỪNG — CHỜ NGƯỜI DÙNG PHÊ DUYỆT TRƯỚC KHI TRIỂN KHAI.**
