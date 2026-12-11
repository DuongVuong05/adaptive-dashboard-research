# PHASE 3.8C – KẾ HOẠCH KIỂM THỬ HỒI QUY CHO GAP-03 (REGRESSION TEST PLAN)

**Dự án:** AdaptiveDashboardResearch  
**Phạm vi:** Kiểm thử hồi quy toàn diện trên môi trường test cô lập (`adaptive_dashboard_test_isolated`, `127.0.0.1:5443`) **SAU KHI** được người dùng phê duyệt và triển khai sửa `GAP-03`.  
**Chế độ hiện tại:** **READ-ONLY PLANNING** — chưa thực thi các test bên dưới.

---

## E1. KIỂM THỬ METADATA (`W12`, `W13`, `W15`)

| Mã Test | Hạng mục | Cách kiểm tra | Kết quả mong đợi |
|---|---|---|---|
| **REG-M1** | DB `W12` title & description | `SELECT "Id","Code","Name","Description" FROM "Widgets" WHERE "Code"='W12';` | `Name = 'Tiến độ học tập cá nhân'`, `Description` khớp đúng câu chữ đã được phê duyệt. |
| **REG-M2** | DB `W13` title & description | `SELECT "Id","Code","Name","Description" FROM "Widgets" WHERE "Code"='W13';` | `Name = 'Lịch học'` (hoặc tên chốt), `Description` khớp đúng câu chữ đã được phê duyệt. |
| **REG-M3** | DB `W15` title & description | `SELECT "Id","Code","Name","Description" FROM "Widgets" WHERE "Code"='W15';` | `Name = 'Công việc ưu tiên'` (hoặc tên chốt), `Description` khớp đúng câu chữ đã được phê duyệt. |
| **REG-M4** | Idempotency sau restart Backend | Khởi động lại Backend (chạy `AcademicP2Seeder`) + chạy lại script SQL UP lần 2 | 3 dòng `W12`, `W13`, `W15` giữ nguyên 100%, không bị ghi đè sai trở lại. |

---

## E2. KIỂM THỬ API TRẢ WIDGET METADATA

| Mã Test | Endpoint | Kết quả mong đợi |
|---|---|---|
| **REG-A1** | `GET /api/dashboard/widgets/catalog` | HTTP 200; `W12`, `W13`, `W15` trả đồng nhất `title`, `widgetName`, `description` khớp 100% DB. |
| **REG-A2** | `GET /api/dashboard/widgets` (tài khoản `STUDENT`, `LECTURER`, `LEADERSHIP`) | HTTP 200; chỉ trả widget thuộc quyền vai trò; `W12`/`W13`/`W15` có `title` và `description` chuẩn. |
| **REG-A3** | `POST /api/dashboard/layout/undo?mode=D2` | HTTP 200; `items[]` trả đúng `title` và `description` chuẩn cho `W12`, `W13`, `W15`. |
| **REG-A4** | Các API phụ (`GET /api/preferences/me`, `GET /api/recommendations`, `GET /api/interactions/me`, `GET /api/experiments/tasks`) | Toàn bộ `widgetName`/`widgetTitle`/`targetWidgetName` khớp 100% metadata chuẩn, không còn chuỗi drift (`Lịch học trong tuần`, `Gợi ý học tập cá nhân hóa`, `Hoạt động gần đây`). |

---

## E3. KIỂM THỬ TOÀN BỘ 15 WIDGETS (`W01–W15`)

| Mã Test | Nội dung | Kết quả mong đợi |
|---|---|---|
| **REG-W1** | Đủ số lượng & không trùng `Code` | `SELECT COUNT(*), COUNT(DISTINCT "Code") FROM "Widgets" WHERE "Status"='ACTIVE';` trả đúng `15 / 15`. |
| **REG-W2** | Không thay đổi ngoài phạm vi | `W01–W11` và `W14` giữ nguyên `Id`, `Code`, `Name`, `Description`, `Category`, `DefaultWidth`, `DefaultHeight`. |
| **REG-W3** | Ánh xạ `WidgetRenderer.tsx` | Mở Dashboard cho cả 3 vai trò xác nhận `W12` render Tiến độ học tập, `W13` render Lịch học, `W15` render Công việc ưu tiên. |

---

## E4. KIỂM THỬ RBAC (3 VAI TRÒ NGHIỆP VỤ)

| Mã Test | Vai trò | Kết quả mong đợi |
|---|---|---|
| **REG-R1** | `LEADERSHIP` | Chỉ thấy `W01–W04`, `W14`, `W15` (không thấy `W05–W13`); `Phase1RbacDataScopeTests` 8/8 PASS. |
| **REG-R2** | `LECTURER` | Chỉ thấy `W05–W09`, `W14`, `W15` (không thấy `W01–W04`, `W10–W13`). |
| **REG-R3** | `STUDENT` | Chỉ thấy `W10–W15` (không thấy `W01–W09`). |

---

## E5. KIỂM THỬ CHỨC NĂNG DASHBOARD & ĐIỀU KIỆN `D0 / D1 / D2`

| Mã Test | Hạng mục | Kết quả mong đợi |
|---|---|---|
| **REG-D1** | `D0`, `D1`, `D2` switching | `D0` khóa kéo-thả và ẩn `RecommendationCard`; `D1` xếp theo `RolePriorityOrder`; `D2` bật thích ứng. |
| **REG-D2** | Save, Undo, Preview, Pin, Hide, Like/Dislike | Tất cả thao tác trên `D2` hoạt động không lỗi JS/API (`0` console errors, `0` HTTP >= 400). |
| **REG-D3** | Automated Regression Suite | `dotnet build` (`0 Error(s)`), `tsc -b && vite build` (`0 Error(s)`), toàn bộ `63+` backend tests PASS (`0 FAIL`, `0 SKIPPED`). |

---

## E6. KIỂM THỬ BẢO TOÀN DỮ LIỆU NGHIÊN CỨU

Trước và sau khi áp dụng sửa `GAP-03` trên `adaptive_dashboard_test_isolated`, đối chiếu `SELECT COUNT(*)` trên 5 bảng nghiên cứu xác nhận **0 dòng bị mất hoặc biến đổi**:
- `"ExperimentSessions"`
- `"ExperimentResults"`
- `"ExperimentSurveyResponses"`
- `"UserInteractions"`
- `"UserPreferences"`
