# BÁO CÁO KIỂM THỬ & AUDIT ĐỘC LẬP P4 (P4 INTERACTION TRACKING AUDIT REPORT)
## THU THẬP HÀNH VI TƯƠNG TÁC NGƯỜI DÙNG (BEHAVIOR & INTERACTION TRACKING)
**Dự án:** Adaptive Dashboard Research  
**Đường dẫn dự án:** `C:\Users\ADMIN\Documents\AdaptiveDashboardResearch`  
**Vai trò thực hiện:** Senior QA Engineer (ASP.NET Core + React TypeScript + PostgreSQL)  
**Chế độ thực hiện:** **READ-ONLY AUDIT & TESTING** (Không chỉnh sửa mã nguồn, không thay đổi schema, không tạo/xóa dữ liệu trên PostgreSQL, không commit/push Git).

---

## 1. TỔNG QUAN HỆ THỐNG P4

Giai đoạn **P4 – Thu thập hành vi tương tác người dùng** đóng vai trò cầu nối dữ liệu giữa giao diện lưới động **P3 (Widget Catalog & Grid Layout D0/D1)** và **P5/P6 (User Preference Model, Weighted Ranking / Role-aware SASRec & Adaptive Dashboard D2)**.

Qua kiểm tra toàn diện mã nguồn Backend, Frontend và schema/dữ liệu thực tế trong PostgreSQL 16:
- **Nền tảng đã có (~78%)**:
  - Schema bảng `UserInteractions`, `UserPreferences`, `WidgetFeedbacks` được thiết kế rất chặt chẽ (có `SequenceNumber` tự tăng, `ClientSequence`, `SessionId`, `DwellTimeMs`, `IsResearchEligible`, `Metadata` JSONB, `OccurredAt`, `ReceivedAt`, 5 Check Constraints và 6 Indexes chuyên biệt cho trích xuất chuỗi SASRec).
  - Backend đã có `POST /api/interactions/events`, `POST /api/interactions/batch`, `GET /api/interactions/history` kèm kiểm tra phân quyền widget theo vai trò (`403 Forbidden` nếu ghi sự kiện lên widget không thuộc quyền).
  - Frontend đã có `logInteraction` trong `DashboardContext.tsx`, ghi nhận thực tế `VIEW`, `CLICK`, `PIN`, `HIDE`, `LIKE`, `DISLIKE`, `MOVE` (khi dừng kéo widget) và `RESIZE` (khi dừng đổi kích thước widget) kèm tọa độ cũ/mới trong `Metadata`, cùng bảng theo dõi thời gian thực `InteractionDrawer.tsx` (hỗ trợ xuất CSV).
- **Những lỗ hổng kỹ thuật phát hiện qua QA Audit (~22% còn thiếu/lỗi)**:
  - Phát hiện **6 lỗi/thiếu sót kỹ thuật (`BUG-P4-01` đến `BUG-P4-06`)**, trong đó có **2 lỗi High** và **3 lỗi Medium** ảnh hưởng trực tiếp đến chất lượng chuỗi dữ liệu đầu vào của P5/P6 (đặc biệt là lỗi lệch định dạng `SessionId` khiến mỗi sự kiện sinh một UUID `SessionId` ngẫu nhiên mới, thiếu đo `DwellTimeMs` tự động có loại trừ thời gian ẩn tab, thiếu chống ghi trùng khi retry, không tăng `ViewCount`/`MeaningfulInteractionCount`, và thiếu API `GET /api/admin/analytics/events` & `GET /api/interactions/me`).

---

## 2. DANH SÁCH FILE ĐÃ KIỂM TRA

### 2.1. Backend (`.NET 10.0`)
1. [`backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs) (Dòng 1–109)
2. [`backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs) (Dòng 169–296)
3. [`backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs) (Dòng 1–236)
4. [`backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs) (Dòng 1–127)
5. [`backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs) (Dòng 115–174, 374–410)
6. [`backend/AdaptiveDashboard.Backend/Program.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Program.cs) (Dòng 136–146)

### 2.2. Frontend (`React + TypeScript`)
7. [`frontend/src/context/DashboardContext.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx) (Dòng 108–178, 305–465)
8. [`frontend/src/components/grid/DashboardGrid.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx) (Dòng 102–154)
9. [`frontend/src/components/grid/WidgetRenderer.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/WidgetRenderer.tsx) (Dòng 305–325)
10. [`frontend/src/components/modals/InteractionDrawer.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/modals/InteractionDrawer.tsx) (Dòng 1–144)
11. [`frontend/src/components/layout/Header.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/Header.tsx) (Dòng 51–103, 168–198)
12. [`frontend/src/views/LeadershipDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx), [`LecturerDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx), [`StudentDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/StudentDashboard.tsx)
13. [`frontend/src/api/services/interactionService.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/interactionService.ts) (Dòng 1–52)

---

## 3. KIỂM TRA BACKEND & CÁC API HIỆN CÓ

| STT | Hạng mục kiểm tra Backend | Trạng thái | Bằng chứng File & Dòng code | Nhận xét chi tiết |
|---:|---|---|---|---|
| 1 | Bảng `UserInteractions` có đầy đủ trường cần thiết | **PASS** | [`BehaviorAndPreferenceEntities.cs:8-54`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs#L8-L54)<br>[`ApplicationDbContext.cs:171-233`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs#L171-L233) | Có đủ 14 cột: `Id`, `SequenceNumber` (Identity Always), `UserId`, `RoleId`, `WidgetId`, `ActionType`, `SessionId`, `DashboardMode`, `DwellTimeMs`, `ClientSequence`, `IsResearchEligible`, `Metadata` (JSONB), `OccurredAt`, `ReceivedAt`. |
| 2 | `POST /api/interactions/events` (và `POST /api/interactions`) | **PASS** | [`InteractionsController.cs:40-97`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs#L40-L97) | Hoạt động tốt; xác thực JWT, kiểm tra quyền widget theo `RoleId` (`403` nếu không được phép), lưu `UserInteractions` và cập nhật `UserPreferences`. |
| 3 | `POST /api/interactions/batch` | **PARTIAL / FAIL** | [`InteractionsController.cs:99-164`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs#L99-L164) | Endpoint hoạt động nhưng tại **dòng 142** đang gán cứng `dashboardMode: DashboardModes.D2RoleAndBehavior` thay vì lấy `ev.DashboardMode` từ từng sự kiện trong batch (`BUG-P4-05`). |
| 4 | `GET /api/interactions/history` | **PASS** | [`InteractionsController.cs:166-189`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs#L166-L189) | Trả về tối đa `limit` (1–200) sự kiện gần nhất của người dùng đang đăng nhập. |
| 5 | `GET /api/interactions/me` | **NOT IMPLEMENTED** | [`InteractionsController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs) | Chưa có route `GET /api/interactions/me` hỗ trợ lọc (`actionType`, `widgetCode`, `dashboardMode`, `from`, `to`) và phân trang (`page`, `pageSize`) cho người dùng hiện tại (`BUG-P4-01`). |
| 6 | `GET /api/admin/analytics/events` | **NOT IMPLEMENTED** | Toàn bộ thư mục `Controllers/` | Chưa có API `GET /api/admin/analytics/events` dành cho Admin/Researcher để truy vấn, lọc, phân trang và thống kê sự kiện hành vi toàn hệ thống (`BUG-P4-01`). |
| 7 | Kiểm tra quyền Admin/Researcher trên API Analytics | **NOT IMPLEMENTED** | [`Program.cs:136-146`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Program.cs#L136-L146) | Policy `AdminOnly` và `LeaderOnly` đã có trong `Program.cs`, nhưng chưa có endpoint `/api/admin/analytics/events` gắn `[Authorize(Roles = "ADMIN,LEADERSHIP")]`. |
| 8 | Lọc theo `UserId`, `RoleId`, `WidgetId`, `ActionType` và thời gian | **NOT IMPLEMENTED** | [`InteractionsController.cs:166-189`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs#L166-L189) | `GetHistory` mới chỉ lọc cố định theo `i.UserId == userId` và `Take(limit)`. Chưa có bộ lọc theo `roleId`, `widgetId`/`widgetCode`, `actionType`, `dashboardMode`, `fromDate`, `toDate`. |
| 9 | Phân trang, giới hạn dữ liệu và thống kê tổng hợp | **NOT IMPLEMENTED** | [`InteractionsController.cs:166-189`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs#L166-L189) | Mới có `Math.Clamp(limit, 1, 200)` trên `GetHistory`, chưa có `page`, `pageSize`, `totalCount` và thống kê tổng hợp theo `ActionType` / `WidgetCode` / `Role`. |
| 10 | Chống ghi trùng (Idempotency) khi Client retry | **FAIL** | [`InteractionsController.cs:72-90`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs#L72-L90)<br>[`ApplicationDbContext.cs:216-217`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs#L216-L217) | Database chỉ có non-unique index `IX_UserInteractions_Session_Order` trên `(SessionId, OccurredAt, ClientSequence)`. Khi client retry gửi lại cùng `(UserId, SessionId, ClientSequence)`, Backend vẫn insert bản ghi trùng và cộng điểm `ImplicitScore` 2 lần (`BUG-P4-03`). |
| 11 | Xử lý nhất quán `SessionId` và `ClientSequence` | **FAIL** | [`DashboardContext.tsx:108`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L108)<br>[`InteractionsController.cs:62,112`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs#L62) | **Lỗi nghiêm trọng (`BUG-P4-02`)**: Frontend sinh `sessionIdRef = "sess-" + Date.now()` (không phải định dạng UUID), trong khi Backend dùng `Guid.TryParse(request.SessionId, out var s) ? s : Guid.NewGuid()`. Vì `"sess-..."` không parse được ra `Guid`, Backend sinh một `Guid.NewGuid()` **khác nhau cho từng sự kiện**, làm mất hoàn toàn liên kết phiên `SessionId` giữa các sự kiện trong cùng một phiên làm việc! |

---

## 4. KẾT QUẢ KIỂM TRA FRONTEND

| STT | Hạng mục kiểm tra Frontend | Trạng thái | Bằng chứng File & Dòng code | Nhận xét chi tiết |
|---:|---|---|---|---|
| 1 | `logInteraction` hoạt động thực tế | **PASS** | [`DashboardContext.tsx:136-177`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L136-L177) | Gửi bất đồng bộ qua `interactionService.logEvent(apiPayload)` tới `POST /api/interactions/events` và cập nhật `interactionLogs` trên UI. |
| 2 | `VIEW` được ghi nhận đúng | **PASS** | [`DashboardContext.tsx:314-319`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L314-L319) | Ghi nhận `VIEW` khi người dùng đăng nhập hoặc chuyển đổi chế độ `D0`/`D1`/`D2`, có chốt `lastLoggedViewRef` chống bắn trùng khi re-render. |
| 3 | `CLICK`, `FILTER`, `SEARCH`, `PIN`, `HIDE` được ghi nhận đúng | **PARTIAL / FAIL** | [`LeadershipDashboard.tsx:118`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx#L118)<br>[`LecturerDashboard.tsx:122,143`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx#L122)<br>[`Header.tsx:97-102`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/Header.tsx#L97-L102) | - `PIN`, `HIDE`, `CLICK` ghi nhận đúng.<br>- **Tuy nhiên (`BUG-P4-06`)**: Bộ lọc lớp/học phần tại `LeadershipDashboard.tsx` (dòng 118) và `LecturerDashboard.tsx` (dòng 122, 143) đang gọi `logInteraction('CLICK', ...)` thay vì `'FILTER'` (làm mất trọng số `+2.0` của hành vi lọc dữ liệu).<br>- Ô tìm kiếm tại `Header.tsx` (dòng 99–101) bắn sự kiện `'SEARCH'` trên từng phím gõ (`onChange`) mà chưa có debounce. |
| 4 | `MOVE` được ghi nhận sau khi kéo widget | **PASS** | [`DashboardGrid.tsx:102-126`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L102-L126) | Chỉ ghi nhận tại `onDragStop` khi `oldItem.x !== newItem.x || oldItem.y !== newItem.y`. |
| 5 | `RESIZE` được ghi nhận sau khi đổi kích thước | **PASS** | [`DashboardGrid.tsx:128-152`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L128-L152) | Chỉ ghi nhận tại `onResizeStop` khi `oldItem.w !== newItem.w || oldItem.h !== newItem.h`. |
| 6 | `MOVE`/`RESIZE` lưu vị trí và kích thước cũ/mới trong `Metadata` | **PASS** | [`DashboardGrid.tsx:110-114, 136-140`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L110-L140) | Lưu đầy đủ `{ from: { x, y, w, h }, to: { x, y, w, h }, mode: dashboardMode }`. |
| 7 | Đo `DwellTimeMs` tự động | **NOT IMPLEMENTED** | [`DashboardContext.tsx:160-169`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L160-L169) | `LogInteractionRequestDto` và `logInteraction` chưa có tham số hoặc bộ đếm thời gian dừng (`dwellTimeMs`), nên toàn bộ bản ghi trong DB đều có `DwellTimeMs = NULL` (`BUG-P4-04`). |
| 8 | `DwellTimeMs` loại trừ thời gian tab bị ẩn (`visibilitychange`) | **NOT IMPLEMENTED** | Toàn bộ `frontend/src/` | Chưa có listener `document.addEventListener('visibilitychange', ...)` để tạm dừng bộ đếm `DwellTimeMs` khi `document.hidden === true` (`BUG-P4-04`). |
| 9 | Tránh ghi nhận liên tục khi người dùng thao tác | **PARTIAL** | [`DashboardGrid.tsx:102-152`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L102-L152)<br>[`Header.tsx:97-102`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/Header.tsx#L97-L102) | Drag/Resize đã chống spam (chỉ gửi khi `onDragStop`/`onResizeStop`), nhưng ô `SEARCH` trên `Header.tsx` chưa debounce khi gõ phím (`BUG-P4-06`). |
| 10 | Xử lý unmount, chuyển trang/chế độ và kết thúc phiên xem | **NOT IMPLEMENTED** | [`DashboardContext.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx) | Chưa có cơ chế flush `VIEW` kèm `dwellTimeMs` thực tế khi người dùng chuyển tab menu, đổi chế độ `D0`/`D1`/`D2`, đăng xuất hoặc đóng trang (`BUG-P4-04`). |

---

## 5. KẾT QUẢ KIỂM TRA DATABASE & CHẤT LƯỢNG DỮ LIỆU (READ-ONLY SQL)

Kết quả truy vấn chỉ đọc trên PostgreSQL 16 (`adaptive_dashboard_db`):

1. **Cấu trúc bảng `UserInteractions`**:
   - 14 cột khớp 100% với thiết kế: `Id (uuid)`, `SequenceNumber (bigint, identity)`, `UserId (uuid)`, `RoleId (uuid)`, `WidgetId (uuid, nullable)`, `ActionType (varchar)`, `SessionId (uuid)`, `DashboardMode (varchar)`, `DwellTimeMs (integer, nullable)`, `ClientSequence (integer, nullable)`, `IsResearchEligible (boolean)`, `Metadata (jsonb)`, `OccurredAt (timestamptz)`, `ReceivedAt (timestamptz)`.
2. **Thống kê dữ liệu thực tế đang lưu trong `UserInteractions`**:
   - `total_interactions = 4`, `distinct_sessions = 2` (`MOVE: 2`, `RESIZE: 2` ở chế độ `D1`).
   - Tất cả `ActionType` hợp lệ theo Check Constraint `CK_UserInteractions_ActionType` (`VIEW, CLICK, FILTER, SEARCH, PIN, HIDE, MOVE, RESIZE, LIKE, DISLIKE`).
   - `OccurredAt` và `ReceivedAt` đều chuẩn UTC (`timestamptz`), thỏa mãn `CK_UserInteractions_OccurredAt_Valid` (`"OccurredAt" <= "ReceivedAt" + INTERVAL '5 minutes'`).
3. **Vấn đề chất lượng dữ liệu phát hiện trong bảng `UserPreferences`**:
   - Trong [`InteractionsController.cs:191-236`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs#L191-L236), hàm `UpdatePreferenceScoreAsync` cập nhật `ImplicitScore` và `PreferenceScore`, nhưng **bỏ quên không tăng `ViewCount` và `MeaningfulInteractionCount`** (`BUG-P4-05`), dẫn tới hai cột thống kê quan trọng này trong bảng `UserPreferences` luôn bằng `0`!

---

## 6. DANH SÁCH LỖI THEO MỨC ĐỘ NGHIÊM TRỌNG (CRITICAL / HIGH / MEDIUM / LOW)

| Mã lỗi | Mức độ | Vị trí File & Dòng code | Mô tả lỗi & Hệ quả |
|---|---|---|---|
| **BUG-P4-01** | **High** | [`InteractionsController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs) | **Thiếu 2 API bắt buộc**: `GET /api/interactions/me` (lịch sử cá nhân có filter & phân trang) và `GET /api/admin/analytics/events` (API phân tích hành vi toàn hệ thống cho Admin/Researcher có kiểm tra quyền `[Authorize(Roles = "ADMIN,LEADERSHIP")]`, lọc theo `userId`, `roleId`, `widgetCode`, `actionType`, `dashboardMode`, khoảng thời gian `from`–`to`, phân trang và thống kê tổng hợp). |
| **BUG-P4-02** | **High** | [`DashboardContext.tsx:108`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L108)<br>[`InteractionsController.cs:62,112`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs#L62) | **Đứt gãy định danh phiên `SessionId`**: Frontend tạo `sessionIdRef = "sess-" + Date.now()` (chuỗi không phải UUID), còn Backend gọi `Guid.TryParse(request.SessionId, out var s) ? s : Guid.NewGuid()`. Hệ quả là mọi sự kiện từ Frontend bị gán một UUID ngẫu nhiên mới ở Backend (hoặc nếu chuỗi bất kỳ không parse được thì không gom chung được vào 1 phiên). Cần sinh UUID v4 hợp lệ ở Frontend (hoặc băm/chuyển đổi deterministic UUID tại Backend khi chuỗi không phải UUID). |
| **BUG-P4-03** | **Medium** | [`InteractionsController.cs:72-160`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs#L72-L160) | **Chưa chống ghi trùng (Idempotency) khi Client retry**: Nếu cùng một `(UserId, SessionId, ClientSequence)` (khi `ClientSequence.HasValue`) đã tồn tại trong `UserInteractions`, Backend chưa bỏ qua mà vẫn ghi thêm bản ghi mới và cộng dồn `ImplicitScore` lần thứ hai. |
| **BUG-P4-04** | **Medium** | [`DashboardContext.tsx:136-177, 305-320`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L136-L177) | **Chưa đo `DwellTimeMs` tự động & chưa loại trừ thời gian ẩn tab**: Frontend chưa đo thời gian người dùng dừng lại trên phiên xem / widget (`DwellTimeMs`), chưa tạm dừng bộ đếm khi `document.visibilityState === 'hidden'`, và chưa gửi `dwellTimeMs` khi chuyển chế độ/chuyển menu/unmount. |
| **BUG-P4-05** | **Medium** | [`InteractionsController.cs:142, 191-235`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs#L142-L235) | **Sai lệch dữ liệu trong `LogBatch` và `UserPreferences`**:<br>1. `LogBatch` (dòng 142) gán cứng `dashboardMode: DashboardModes.D2RoleAndBehavior` thay vì đọc `ev.DashboardMode`.<br>2. `UpdatePreferenceScoreAsync` (dòng 200–224) không tăng `pref.ViewCount` (khi `ActionType == "VIEW"`) và `pref.MeaningfulInteractionCount` (khi `ActionType != "VIEW"`), cũng như chưa xét trọng số `DwellTimeMs` cho sự kiện `VIEW`. |
| **BUG-P4-06** | **Low / Medium** | [`LeadershipDashboard.tsx:118`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx#L118)<br>[`LecturerDashboard.tsx:122,143`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx#L122)<br>[`Header.tsx:97-102`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/Header.tsx#L97-L102) | **Gán sai nhãn `FILTER` thành `CLICK` & thiếu debounce `SEARCH`**:<br>1. Dropdown lọc lớp/môn học tại `LeadershipDashboard.tsx` và `LecturerDashboard.tsx` gọi `logInteraction('CLICK', ...)` thay vì `logInteraction('FILTER', ...)`.<br>2. Ô tìm kiếm tại `Header.tsx` gọi `logInteraction('SEARCH', ...)` ngay trong `onChange` mỗi lần gõ phím thay vì debounce (ví dụ 500ms). |

---

## 7. ĐÁNH GIÁ TƯƠNG THÍCH & RỦI RO ĐỐI VỚI P5 / P6

1. **Đối với tính điểm hành vi ngầm định $I(u, w)$ và Weighted Ranking (P5)**:
   - Công thức Weighted Ranking trong [`RecommendationsController.cs:41-103`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L41-L103) sử dụng trực tiếp `UserPreferences.ImplicitScore` và đếm số lần `ActionType == "FILTER"` trong `UserInteractions`.
   - Nếu không sửa `BUG-P4-06` (filter bị ghi thành `CLICK`) và `BUG-P4-05` (`ViewCount` và `MeaningfulInteractionCount` luôn bằng `0`), mô hình P5 sẽ không nhận diện được hành vi lọc dữ liệu (`+2.0`) và thiếu chỉ số `MeaningfulInteractionCount`.
2. **Đối với trích xuất chuỗi hành vi theo phiên cho Role-aware SASRec & Thực nghiệm D0/D1/D2 (P6/P7)**:
   - Nếu không sửa `BUG-P4-02` (`SessionId` bị ngẫu nhiên hóa do `"sess-..."` không phải UUID) và `BUG-P4-04` (thiếu `DwellTimeMs`), chuỗi hành vi trích xuất sẽ không gom được theo phiên làm việc thực tế và không đánh giá được thời gian quan sát (`DwellTimeMs`) giữa các điều kiện thực nghiệm `D0`, `D1`, `D2`.

---

## 8. ĐÁNH GIÁ PHẦN TRĂM HOÀN THÀNH & KẾ HOẠCH HOTFIX P4

- **Mức độ hoàn thành thực tế của P4 hiện tại:** **`78%`**
- **Đánh giá điều kiện chuyển sang P5/P6:** Cần thực hiện **1 đợt Hotfix P4 (6 đầu việc tương ứng `BUG-P4-01` → `BUG-P4-06`)** để đưa P4 lên **100%** trước khi nghiệm thu P5/P6.

### Đề xuất thứ tự triển khai Hotfix P4 (Chờ phê duyệt)
1. **Bước 1 (`BUG-P4-02` & `BUG-P4-03` – Chuẩn hóa `SessionId`, `ClientSequence` & Idempotency)**:
   - Frontend sinh UUID v4 chuẩn cho `sessionIdRef` (`crypto.randomUUID()`).
   - Backend hỗ trợ chuyển đổi deterministic UUID nếu client gửi chuỗi session bất kỳ, đồng thời kiểm tra chống ghi trùng `(UserId, SessionId, ClientSequence)` trong `LogEvent` và `LogBatch`.
2. **Bước 2 (`BUG-P4-05` – Chuẩn hóa `LogBatch` & `UpdatePreferenceScoreAsync`)**:
   - Đọc đúng `ev.DashboardMode` trong `LogBatch`.
   - Tăng `ViewCount` (khi `VIEW`) và `MeaningfulInteractionCount` (khi `CLICK`, `FILTER`, `SEARCH`, `PIN`, `MOVE`, `RESIZE`, `LIKE`) trong `UserPreferences`, cộng thêm thưởng `DwellTimeMs` hợp lý.
3. **Bước 3 (`BUG-P4-01` – Bổ sung `GET /api/interactions/me` và `GET /api/admin/analytics/events`)**:
   - Triển khai `GET /api/interactions/me` và `GET /api/admin/analytics/events` (gắn `[Authorize(Roles = "ADMIN,LEADERSHIP")]`) hỗ trợ lọc theo `userId`, `roleId`, `widgetId`/`widgetCode`, `actionType`, `dashboardMode`, `from`, `to`, phân trang (`page`, `pageSize`) và thống kê tổng hợp.
4. **Bước 4 (`BUG-P4-04` & `BUG-P4-06` – Đo `DwellTimeMs` có loại trừ thời gian ẩn tab, sửa `FILTER` và debounce `SEARCH`)**:
   - Bổ sung bộ đo `DwellTimeMs` tự động trong `DashboardContext.tsx` có lắng nghe `document.visibilityState` (tạm dừng khi tab ẩn) và tự động ghi nhận `DwellTimeMs` khi chuyển chế độ/chuyển menu/unmount hoặc tương tác với widget.
   - Đổi `logInteraction('CLICK', ...)` tại bộ lọc của `LeadershipDashboard.tsx` và `LecturerDashboard.tsx` thành `logInteraction('FILTER', ...)`, và bổ sung debounce 500ms cho `SEARCH` tại `Header.tsx`.
5. **Bước 5 (Kiểm thử tự động P4)**:
   - Viết bộ test tích hợp `InteractionTrackingP4Tests.cs` kiểm chứng toàn bộ các API và quy tắc chất lượng dữ liệu P4, chạy cùng 60 bài test P0–P3 hiện có.
