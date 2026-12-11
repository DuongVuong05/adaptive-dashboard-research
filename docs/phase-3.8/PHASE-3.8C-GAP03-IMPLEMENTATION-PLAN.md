# PHASE 3.8C – KẾ HOẠCH TRIỂN KHAI KHẮC PHỤC GAP-03 (READ-ONLY PLANNING)

**Dự án:** AdaptiveDashboardResearch  
**Mục tiêu:** Lập kế hoạch khắc phục triệt để và an toàn lỗi **metadata drift của `W12`, `W13`, `W15`** (`GAP-03`) mà không ảnh hưởng tới 15 widgets `W01–W15`, RBAC, `WidgetRolePermissions`, `UserInteractions`, `DashboardLayouts`, dữ liệu nghiên cứu, các chức năng Dashboard hay điều kiện `D0/D1/D2`.  
**Chế độ:** **STRICT READ-ONLY** — Không sửa source code, không tạo/chạy migration thật, không chạm DB. **Không mở rộng sang `GAP-02` (Pointer Drag đã 6/6 PASS).**

---

## 1. NHIỆM VỤ A – XÁC ĐỊNH METADATA CHUẨN & NGUỒN CHỨNG MINH

*(Đường dẫn thực tế của `WidgetRenderer.tsx` đã xác minh là `frontend/src/components/grid/WidgetRenderer.tsx`, không phải `frontend/src/components/dashboard/WidgetRenderer.tsx`.)*

### Bảng phân biệt `Code`, `Title`, `Description` và Nội dung Render thực tế

| Code | Title chuẩn (Kế hoạch gốc Bảng II.2 & Source Code) | Nguồn chứng minh Title | Nội dung Render thực tế (`WidgetRenderer.tsx`) | Description trong `DatabaseSeeder.cs` (Nguồn 1) | Description trong `frontend/src/mock/data.ts` (Nguồn 2) | Trạng thái Description |
|---|---|---|---|---|---|---|
| **W12** | **`Tiến độ học tập cá nhân`** | `Ke_hoach_NCKH_Adaptive_Dashboard.md:76`, `DatabaseSeeder.cs:164`, `DashboardController.cs:34`, `data.ts:15` | `WidgetRenderer.tsx:740` — Tiến độ tích lũy tín chỉ, tiến độ học tập cá nhân & GPA của Sinh viên | `"Tiến độ tích lũy tín chỉ, tiến độ chuẩn đầu ra và đồ thị GPA qua các kỳ."` (`DatabaseSeeder.cs:164`) | `"Tiến độ tích lũy tín chỉ, tỷ lệ hoàn thành học phần và GPA cá nhân."` (`data.ts:33`) | **`NEEDS DECISION`** *(Kế hoạch gốc không có cột Description; khuyến nghị chọn Nguồn 1 từ `DatabaseSeeder.cs`)* |
| **W13** | **`Lịch học`** *(Ghi chú: tên gốc là `Lịch học`; cần xác nhận nếu muốn đổi thành `Lịch học trên lớp`)* | `Ke_hoach_NCKH_Adaptive_Dashboard.md:77`, `DatabaseSeeder.cs:165`, `DashboardController.cs:35`, `data.ts:16` | `WidgetRenderer.tsx:458` — Thời khóa biểu lịch học các lớp học phần của Sinh viên (`/api/schedules/my`) | `"Thời khóa biểu các lớp học phần, phòng học và thông báo đổi lịch trong ngày."` (`DatabaseSeeder.cs:165`) | `"Thời khóa biểu các lớp học phần, phòng học và ca học trong tuần."` (`data.ts:34`) | **`NEEDS DECISION`** *(Khuyến nghị chọn Nguồn 1 từ `DatabaseSeeder.cs`)* |
| **W15** | **`Công việc ưu tiên`** *(Ghi chú: tên gốc là `Công việc ưu tiên`; cần xác nhận nếu muốn đổi thành `Nhiệm vụ ưu tiên`)* | `Ke_hoach_NCKH_Adaptive_Dashboard.md:79`, `DatabaseSeeder.cs:168`, `DashboardController.cs:37`, `data.ts:18` | `WidgetRenderer.tsx:869-1041` — Danh sách công việc ưu tiên dựng từ dữ liệu thật theo từng vai trò (Cả 3 vai trò) | `"Danh sách tác vụ cần xử lý ngay theo vai trò (duyệt điểm, nộp bài, xem lịch)."` (`DatabaseSeeder.cs:168`) | `"Danh sách công việc ưu tiên cần xử lý ngay theo vai trò."` (`data.ts:36`) | **`NEEDS DECISION`** *(Khuyến nghị chọn Nguồn 1 từ `DatabaseSeeder.cs`)* |

> **UUID cố định đã xác minh trong `DatabaseSeeder.cs:164-168`:**
> - `W12`: `30000000-0000-0000-0000-000000000012`
> - `W13`: `30000000-0000-0000-0000-000000000013`
> - `W15`: `30000000-0000-0000-0000-000000000015`

---

## 2. NHIỆM VỤ B – PHÂN TÍCH SEEDER (`AcademicP2Seeder.cs`)

1. **Vì sao `W12`, `W13`, `W15` bị ghi đè?**  
   Tại `AcademicP2Seeder.cs:747-764`, hàm `EnsureSchemaAndSeedAsync` thực thi câu lệnh SQL thô `normalizeWidgetsSql` chạy `UPDATE "Widgets"` cho cả 15 widget. Các dòng 759, 760, 762 đã được viết nhầm từ một danh mục cũ (`W12 = 'Lịch học trong tuần'`, `W13 = 'Gợi ý học tập cá nhân hóa'`, `W15 = 'Hoạt động gần đây'`), ghi đè lên dữ liệu đúng mà `DatabaseSeeder.cs:164-168` đã seed trước đó.
2. **Seeder có thể tiếp tục ghi sai khi chạy lại không?**  
   **CÓ.** `AcademicP2Seeder.EnsureSchemaAndSeedAsync` chạy không điều kiện mỗi khi Backend khởi động hoặc test fixture khởi chạy, do đó nếu chỉ chạy SQL sửa DB mà **không** sửa `AcademicP2Seeder.cs:759-762`, lần khởi động Backend kế tiếp sẽ **lập tức ghi đè sai trở lại**.
3. **Có thể sửa logic seed mà không ảnh hưởng các widget khác không?**  
   **CÓ.** Chỉ cần sửa đúng 3 câu `UPDATE "Widgets"` cho `W12`, `W13`, `W15` (dòng 759, 760, 762) trong `AcademicP2Seeder.cs` khớp với metadata chuẩn đã được phê duyệt, **giữ nguyên 100%** các dòng `W01–W11` và `W14`.
4. **Cần bảo vệ metadata đúng bằng cách nào?**  
   - Đồng bộ `AcademicP2Seeder.cs:759-762` về đúng metadata chuẩn từ `DatabaseSeeder.cs` (nguồn sự thật duy nhất).
   - Bổ sung unit/integration test kiểm tra `Widgets.Name` và `Widgets.Description` cho `W12`, `W13`, `W15` sau khi seeder chạy để chống regression.
5. **Có nguy cơ seed lại làm thay đổi dữ liệu người dùng hoặc nghiên cứu không?**  
   **KHÔNG** đối với `normalizeWidgetsSql` (chỉ `UPDATE` 2 cột text `Name` và `Description` trên bảng `"Widgets"`, không đụng `Id`, `Code`, `WidgetRolePermissions`, `DashboardLayouts`, `UserInteractions`, `ExperimentSessions`, `ExperimentResults`, `ExperimentSurveyResponses`). Tuy nhiên trên Live DB, tuyệt đối không dựa vào việc chạy lại toàn bộ Seeder để sửa DB — phải dùng script SQL migration có phạm vi cô lập chỉ 3 dòng `W12`, `W13`, `W15`.

---

## 3. NHIỆM VỤ C – PHÂN TÍCH TẤT CẢ API TRẢ WIDGET METADATA

Kết quả quét toàn bộ `backend/AdaptiveDashboard.Backend/Controllers/*.cs` và `Services/*.cs`:

| File & Endpoint / Method | Dòng | Lấy trực tiếp từ DB? | Đã dùng `CleanWidgetTitle`? | Rủi ro lệch Title / Description |
|---|---|---|---|---|
| `DashboardController.cs` — `GET /api/dashboard/widgets/catalog` | 93–95 | Có (`w.Name`, `w.Description`) | **CÓ** (chỉ `title`/`widgetName`) | `description` lấy thẳng DB → **lệch title đúng / description sai** |
| `DashboardController.cs` — `GET /api/dashboard/widgets` | 146–148 | Có (`x.Widget.Name`, `x.Widget.Description`) | **CÓ** (chỉ `title`/`widgetName`) | `description` lấy thẳng DB → **lệch title đúng / description sai** |
| `DashboardController.cs` — `GET /api/dashboard/layout` (D0 & D1/D2) | 320–321, 389 | Có | **CÓ** (chỉ `title`) | `description` lấy thẳng DB → **lệch** |
| `DashboardController.cs` — `POST /api/dashboard/layout/undo` (`UndoLayout`) | 678–679 | Có (`i.Widget?.Name`, `i.Widget?.Description`) | **CHƯA** | **Cả `title` lẫn `description` đều sai từ DB** |
| `DashboardController.cs` — `PUT /api/dashboard/layout` (`SaveLayout` error msg) | 547 | Có (`mand.Widget.Name`) | **CHƯA** | Thông báo lỗi hiển thị tên sai từ DB |
| `RecommendationsController.cs` — `history`, `preview`, `accept` | 169, 657–658, 684–685, 721–722 | Có (`Widget.Name`, `Widget.Description`) | **CHƯA** | Trả `title` & `description` sai từ DB |
| `RecommendationEngineService.cs` — `GetOrGenerateRecommendationsAsync` | 410, 475 | Có (`Widget.Name`) | **CHƯA** | Trả `WidgetTitle`/`WidgetName` sai từ DB |
| `PreferencesController.cs` — `GET /api/preferences/me` | 58 | Có (`x.Widget.Name`) | **CHƯA** | Trả `widgetName` sai từ DB |
| `InteractionsController.cs` — `history`, `me`, `admin/analytics/events` | 351, 449, 616 | Có (`Widget.Name`) | **CHƯA** | Trả `widgetName` sai từ DB |
| `ExperimentsController.cs` — `tasks`, `feedback`, `metrics` | 308, 543, 1744 | Có (`Widget.Name`) | **CHƯA** | Trả `targetWidgetName`/`widgetTitle` sai từ DB |
| `RecommendationFeedbacksController.cs` | 195, 238 | Có (`Widget.Name`) | **CHƯA** | Trả `widgetTitle` sai từ DB |

### Kiến nghị chuẩn hóa tối thiểu (không thay đổi API contract)
1. **Chuẩn hóa tại nguồn sự thật duy nhất (Single Source of Truth = bảng `"Widgets"` trong PostgreSQL):** Khi sửa `AcademicP2Seeder.cs` + chạy script SQL đồng bộ 3 dòng `W12`, `W13`, `W15` trong DB, **toàn bộ 7 controller/service trên lập tức trả đúng cả `title`/`widgetName` lẫn `description`** mà không phải nhân bản hardcode ra nhiều file và không thay đổi bất kỳ contract JSON nào.
2. **Sửa tối thiểu ở `DashboardController.cs:678` (`UndoLayout`):** Bổ sung `CleanWidgetTitle(i.Widget?.Code, i.Widget?.Name)` để nhất quán với `GetLayout`/`GetWidgets`/`GetWidgetCatalog`.

---

## 4. NHIỆM VỤ D – THIẾT KẾ SQL MIGRATION ĐỒNG BỘ `W12 / W13 / W15` (CHỈ MINH HỌA – KHÔNG TẠO/CHẠY)

### Nguyên tắc thiết kế
- **Idempotent 100%:** Chạy 1 lần hay nhiều lần đều cho đúng trạng thái chuẩn.
- **Phạm vi hẹp tuyệt đối:** Chỉ `UPDATE` 3 bản ghi khớp đồng thời `"Code"` VÀ `"Id"` (UUID cố định từ `DatabaseSeeder.cs`) — không `UPDATE` toàn bảng, không đụng `W01–W11`/`W14`, `WidgetRolePermissions`, `UserInteractions`, `DashboardLayouts` hay bảng thực nghiệm.
- **Precondition Guards:** Kiểm tra tồn tại đủ 3 bản ghi (`COUNT(*) = 3`) và không trùng `"Code"` (`GROUP BY "Code" HAVING COUNT(*) > 1` phải bằng `0`) trước khi `UPDATE`; bọc trong `BEGIN; ... COMMIT;`.

### SQL minh họa Pre-check, Migration UP & Post-check *(CHƯA TẠO FILE THẬT – CHỜ DUYỆT DESCRIPTION)*

```sql
-- PRE-CHECK (READ-ONLY)
SELECT "Id", "Code", "Name", "Description"
FROM "Widgets"
WHERE "Code" IN ('W12', 'W13', 'W15')
ORDER BY "Code";

-- MIGRATION UP MINH HỌA (Idempotent, kiểm tra Code + Id, chỉ sửa 3 widget)
-- Lưu ý: Câu chữ Description dưới đây lấy theo Nguồn 1 (DatabaseSeeder.cs:164-168) — NEEDS DECISION từ người dùng/GVHD.
BEGIN;

DO $$
DECLARE
    v_match_count integer;
    v_dup_count integer;
BEGIN
    SELECT COUNT(*) INTO v_dup_count
    FROM (
        SELECT "Code" FROM "Widgets"
        WHERE "Code" IN ('W12', 'W13', 'W15')
        GROUP BY "Code" HAVING COUNT(*) > 1
    ) d;

    IF v_dup_count > 0 THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Duplicate Code found in Widgets for W12/W13/W15.';
    END IF;

    SELECT COUNT(*) INTO v_match_count
    FROM "Widgets"
    WHERE ("Code" = 'W12' AND "Id" = '30000000-0000-0000-0000-000000000012')
       OR ("Code" = 'W13' AND "Id" = '30000000-0000-0000-0000-000000000013')
       OR ("Code" = 'W15' AND "Id" = '30000000-0000-0000-0000-000000000015');

    IF v_match_count <> 3 THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Expected 3 matching (Code, Id) rows for W12/W13/W15, found %.', v_match_count;
    END IF;
END $$;

UPDATE "Widgets"
SET "Name" = 'Tiến độ học tập cá nhân',
    "Description" = 'Tiến độ tích lũy tín chỉ, tiến độ chuẩn đầu ra và đồ thị GPA qua các kỳ.',
    "UpdatedAt" = NOW()
WHERE "Code" = 'W12' AND "Id" = '30000000-0000-0000-0000-000000000012';

UPDATE "Widgets"
SET "Name" = 'Lịch học',
    "Description" = 'Thời khóa biểu các lớp học phần, phòng học và thông báo đổi lịch trong ngày.',
    "UpdatedAt" = NOW()
WHERE "Code" = 'W13' AND "Id" = '30000000-0000-0000-0000-000000000013';

UPDATE "Widgets"
SET "Name" = 'Công việc ưu tiên',
    "Description" = 'Danh sách tác vụ cần xử lý ngay theo vai trò (duyệt điểm, nộp bài, xem lịch).',
    "UpdatedAt" = NOW()
WHERE "Code" = 'W15' AND "Id" = '30000000-0000-0000-0000-000000000015';

COMMIT;

-- POST-CHECK (READ-ONLY)
SELECT "Id", "Code", "Name", "Description"
FROM "Widgets"
WHERE "Code" IN ('W12', 'W13', 'W15')
ORDER BY "Code";
```

### Phương án Rollback
1. **Rollback tức thời khi đang chạy:** Nhờ bọc `BEGIN; ... COMMIT;` kèm precondition guards, nếu kiểm tra `Id`/`Code` không khớp (ví dụ Live DB có UUID khác `DatabaseSeeder` — trạng thái Live DB hiện là `NEEDS VERIFICATION`), PostgreSQL tự động `ROLLBACK`, 0 dòng bị thay đổi.
2. **Rollback sau khi `COMMIT`:** Lưu lại bản ghi snapshot 3 dòng (`Id`, `Code`, `Name`, `Description`) từ câu lệnh **PRE-CHECK** trước khi chạy (hoặc bản backup `pg_dump` của Live DB); nếu cần khôi phục chỉ cần chạy `UPDATE` trả lại giá trị cũ hoặc `pg_restore`.

---

## 5. NHIỆM VỤ F – DANH SÁCH FILE DỰ KIẾN SỬA Ở GIAI ĐOẠN IMPLEMENTATION

*(Không sửa `DashboardGrid.tsx` hoặc `DashboardContext.tsx` vì GAP-02 Pointer Drag đã 6/6 PASS.)*

| File | Vấn đề | Dự kiến thay đổi | Bắt buộc / Tùy chọn |
|---|---|---|---|
| `backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs` | Dòng 759, 760, 762 (`normalizeWidgetsSql`) ghi đè sai `Name` & `Description` của `W12`, `W13`, `W15` | Cập nhật 3 dòng `UPDATE "Widgets"` cho `W12`, `W13`, `W15` về đúng metadata chuẩn sau khi chốt `Description` | **Bắt buộc** |
| `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs` | Dòng 678 (`UndoLayout`) trả raw `i.Widget?.Name` không qua `CleanWidgetTitle` | Áp dụng `CleanWidgetTitle(i.Widget?.Code, i.Widget?.Name)` tại dòng 678 | **Bắt buộc** |
| `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/002_Gap03_SyncW12W13W15Metadata_Up.sql` *(tên đề xuất — chưa tạo)* | DB đã seed trước đó (`adaptive_dashboard_test_isolated`, và có thể `adaptive_dashboard_db`) đang lưu dữ liệu drift | Tạo script SQL idempotent đồng bộ đúng 3 dòng `W12`, `W13`, `W15` kèm pre/post-check & rollback plan | **Bắt buộc** |
| `backend/AdaptiveDashboard.Tests/Phase1UnitTests.cs` hoặc `Phase2GroupATests.cs` | Chưa có test chống regression metadata `W12/W13/W15` | Bổ sung 1 test xác minh `W12`, `W13`, `W15` trên DB & API catalog khớp metadata chuẩn | **Khuyến nghị (Bắt buộc trước đóng GAP-03)** |
| `frontend/src/mock/data.ts` | Dòng 33–36 có `CANONICAL_WIDGET_DESCRIPTIONS` câu chữ hơi khác `DatabaseSeeder.cs:164-168` | Đồng bộ câu chữ `Description` nếu muốn khớp 100% với Nguồn 1 | **Tùy chọn** |
