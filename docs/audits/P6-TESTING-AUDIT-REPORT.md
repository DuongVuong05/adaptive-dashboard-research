# BÁO CÁO KIỂM THỬ & AUDIT KIẾN TRÚC P6 – DASHBOARD THÍCH ỨNG D2 (ADAPTIVE DASHBOARD & PREVIEW/ACCEPT/UNDO WORKFLOW)

**Dự án:** AdaptiveDashboardResearch  
**Giai đoạn:** P6 – Adaptive Dashboard D2, Preview Mode, Accept/Reject Adaptation, Layout Versioning & Undo  
**Vai trò thực hiện:** Senior Software Architect & Senior QA Engineer  
**Chế độ kiểm thử:** READ-ONLY AUDIT (Không sửa mã nguồn, không thay đổi/reset PostgreSQL, không chạy migration, không commit/push Git)

---

## 1. TỔNG QUAN P6

Giai đoạn **P6 – Dashboard thích ứng D2 (Adaptive Dashboard)** là cầu nối trực tiếp giữa **P5 (Recommendation Engine)** và **P3 (Dynamic Grid Layout `react-grid-layout`)**:
1. **Xem trước bố cục thích ứng (Preview Mode):** Cho phép người dùng xem trước bố cục `D2` được đề xuất bởi thuật toán gợi ý P5 (so sánh *Current Layout* với *Proposed Layout*) **mà không ghi đè layout hiện tại và không tạo version mới trong PostgreSQL**.
2. **Chấp nhận / Từ chối gợi ý (Accept / Reject Recommendation):**
   - Khi **Accept**: Cập nhật trạng thái `Recommendation.Status = "ACCEPTED"`, ghi nhận `RecommendationFeedback`, đồng thời **tạo phiên bản `DashboardLayout` mới (`VersionNumber = v + 1`, `TriggerSource = "AI_ADAPTATION"`, `ParentLayoutId = currentLayout.Id`)** trong PostgreSQL với các quy tắc bảo vệ `IsMandatoryForRole` và `IsPinned`, và trả về `DashboardLayoutDto` mới nhất để Frontend cập nhật ngay lập tức.
   - Khi **Reject**: Cập nhật `Recommendation.Status = "REJECTED"`, ghi nhận `RecommendationFeedback` (kèm lý do), giữ nguyên layout hiện tại và không tăng `VersionNumber`.
3. **Quản lý phiên bản & Hoàn tác (Layout Versioning & Undo):**
   - Mọi thay đổi bố cục (`USER_MANUAL` hoặc `AI_ADAPTATION`) đều lưu lịch sử phiên bản liên kết qua `ParentLayoutId`.
   - Khi gọi `POST /api/dashboard/layout/undo`, hệ thống vô hiệu hóa bản hiện tại (`IsActive = false`) và khôi phục bản cha (`ParentLayoutId` thành `IsActive = true`), đồng bộ lại chính xác trên Frontend.

### Tóm tắt kết quả Audit
- **Tỷ lệ hoàn thành thực tế P6:** **72%**
- **Những phần đã hoàn thành tốt:**
  - Schema PostgreSQL (`DashboardLayouts`, `DashboardLayoutItems`, `Recommendations`, `RecommendationFeedbacks`) và Filtered Unique Index `IX_DashboardLayouts_ActiveUnique` đã hoàn chỉnh 100%.
  - `AdaptiveDashboardDomainService.SaveLayoutVersionAsync` đã cài đặt sẵn 3 quy tắc Domain cốt lõi: kiểm tra quyền widget theo Role, bắt buộc hiển thị `IsMandatoryForRole`, và khóa nguyên tọa độ/kích thước của widget `IsPinned` khi `TriggerSource == "AI_ADAPTATION"`.
  - API `GET /api/recommendations`, `POST /api/recommendations/{id}/accept`, `POST /api/recommendations/{id}/reject`, `PUT /api/dashboard/layout`, `POST /api/dashboard/layout/undo` đã hoạt động và có kiểm tra quyền sở hữu (`403 Forbidden` khi thao tác trên recommendation của người dùng khác).
  - Nút **Hoàn tác (v{layoutVersion})** trên giao diện `DashboardGrid.tsx` đã kết nối với `POST /api/dashboard/layout/undo`.
- **Những phần còn thiếu hoặc lỗi (`5 Findings`):**
  - **`BUG-P6-01` (High):** Chưa có API `POST /api/recommendations/preview` tại Backend để tính toán bố cục `D2` đề xuất (Current vs Proposed Layout) mà không lưu DB.
  - **`BUG-P6-02` (High):** API `POST /api/recommendations/{id}/accept` mới chỉ đổi trạng thái bản ghi `Recommendation` sang `ACCEPTED`, **chưa áp dụng bố cục thích ứng (`TriggerSource = "AI_ADAPTATION"`) vào bảng `DashboardLayouts` trong PostgreSQL** và chưa trả về `DashboardLayoutDto` mới cho Frontend.
  - **`BUG-P6-03` (High):** Frontend (`RecommendationCard.tsx`, `DashboardContext.tsx`, `DashboardGrid.tsx`) chưa có **Preview Mode** (chưa thể mở chế độ xem trước so sánh Current vs Proposed layout với bộ 3 nút **Accept / Reject / Cancel**).
  - **`BUG-P6-04` (Medium):** `DashboardController.SaveLayout` và `UndoLayout` tự xử lý trực tiếp trên `DbContext` thay vì đi qua `AdaptiveDashboardDomainService`, dẫn đến hai lỗi logic:
    1. `UndoLayout` gán sai `isMandatory = i.IsPinned` thay vì tra cứu `WidgetRolePermissions.IsMandatoryForRole`.
    2. `SaveLayout` chưa kiểm tra thiếu widget bắt buộc (`IsMandatoryForRole`) nếu mảng `request.Items` gửi lên không chứa đủ các widget bắt buộc của Role.
  - **`BUG-P6-05` (Low/Medium):** Hàm `addWidgetFromRecommendation` trong `DashboardContext.tsx` vẫn tham chiếu hằng số mock cũ (`ALL_WIDGET_DEFINITIONS`, `ROLE_RECOMMENDATIONS` từ `mock/data.ts`) và chỉ ghim cục bộ 1 widget (`USER_MANUAL`) thay vì đồng bộ layout `D2` chuẩn từ Backend response.

---

## 2. DANH SÁCH FILE ĐÃ KIỂM TRA

| Nhóm | File | Đường dẫn | Nội dung kiểm tra |
|---|---|---|---|
| **Backend Entities & DbContext** | [BehaviorAndPreferenceEntities.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Models/BehaviorAndPreferenceEntities.cs) | `backend/AdaptiveDashboard.Backend/Models/BehaviorAndPreferenceEntities.cs` | Thực thể `DashboardLayout`, `DashboardLayoutItem`, `Recommendation`, `RecommendationFeedback` |
| **Backend Entities & DbContext** | [WidgetEntities.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Models/WidgetEntities.cs) | `backend/AdaptiveDashboard.Backend/Models/WidgetEntities.cs` | Thực thể `Widget`, `WidgetRolePermission` (`IsMandatoryForRole`, `IsDefaultForRole`, `DefaultPriority`) |
| **Backend Entities & DbContext** | [ApplicationDbContext.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs) | `backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs` | Mapping PostgreSQL, tự động связ `ParentLayout`, Filtered Unique Index `IX_DashboardLayouts_ActiveUnique` |
| **Backend Domain & Engine** | [AdaptiveDashboardDomainService.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs) | `backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs` | Quy tắc bảo vệ `IsMandatoryForRole`, `IsPinned`, `SaveLayoutVersionAsync`, `UndoLayoutAsync` |
| **Backend Domain & Engine** | [RecommendationEngineService.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs) | `backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs` | 6 thuật toán P5 (`A3`, `A0`, `A1`, `A2`, `POPULARITY`, `RECENCY_AWARE`), lưu batch `Recommendations` |
| **Backend Controllers** | [RecommendationsController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs) | `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs` | `GET /api/recommendations`, `POST /api/recommendations/{id}/accept`, `POST /api/recommendations/{id}/reject`, kiểm tra sự tồn tại của `POST /api/recommendations/preview` |
| **Backend Controllers** | [DashboardController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs) | `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs` | `GET /api/dashboard/layout`, `PUT /api/dashboard/layout`, `POST /api/dashboard/layout/undo` |
| **Frontend Context & UI** | [DashboardContext.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx) | `frontend/src/context/DashboardContext.tsx` | State layout, `layoutVersion`, `canUndoLayout`, `undoLayout`, `addWidgetFromRecommendation`, `dismissRecommendation` |
| **Frontend Context & UI** | [DashboardGrid.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx) | `frontend/src/components/grid/DashboardGrid.tsx` | Render lưới `react-grid-layout`, thanh công cụ `D0 / D1 / D2`, nút Hoàn tác (`Undo`), kiểm tra Preview banner |
| **Frontend Context & UI** | [RecommendationCard.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/RecommendationCard.tsx) | `frontend/src/components/widgets/RecommendationCard.tsx` | Panel gợi ý AI (`W15`), chọn thuật toán P5, thao tác Accept/Reject, kiểm tra nút Preview |
| **Frontend Dashboards** | [LeadershipDashboard.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/pages/LeadershipDashboard.tsx), [LecturerDashboard.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/pages/LecturerDashboard.tsx), [StudentDashboard.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/pages/StudentDashboard.tsx) | `frontend/src/pages/*.tsx` | Tích hợp `<DashboardGrid />` cho 3 vai trò `Leader`, `Lecturer`, `Student` |

---

## 3. KIỂM TRA CÁC API HIỆN CÓ

| STT | Endpoint | Method | File & Dòng code | Trạng thái | Ghi chú chi tiết |
|---|---|---|---|---|---|
| 1 | `/api/recommendations` | `GET` | [RecommendationsController.cs#L49-L131](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L49-L131) | **ĐÃ CÓ (PASS)** | Hỗ trợ tham số `?algorithm={A3\|A0\|A1\|A2\|POPULARITY\|RECENCY_AWARE}&persist=true`, trả về danh sách xếp hạng kèm `recommendationId`. |
| 2 | `/api/recommendations/{id}/accept` | `POST` | [RecommendationsController.cs#L136-L208](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L136-L208) | **CHƯA ĐẦY ĐỦ (PARTIAL)** | Đã kiểm tra JWT ownership (`403 Forbidden`), cập nhật `Status = "ACCEPTED"` và tạo `RecommendationFeedback`. **Tuy nhiên chưa tạo `DashboardLayout` version mới (`AI_ADAPTATION`) trong PostgreSQL và chưa trả về `DashboardLayoutDto`.** |
| 3 | `/api/recommendations/{id}/reject` | `POST` | [RecommendationsController.cs#L213-L282](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L213-L282) | **ĐÃ CÓ (PASS)** | Kiểm tra JWT ownership (`403 Forbidden`), cập nhật `Status = "REJECTED"`, lưu `RecommendationFeedback` với `FeedbackComment`, **không** thay đổi `DashboardLayouts`. |
| 4 | `/api/dashboard/layout` | `PUT` | [DashboardController.cs#L439-L561](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L439-L561) | **CHƯA ĐẦY ĐỦ (PARTIAL)** | Tạo version `v + 1`, gán `ParentLayoutId`, chặn sửa `D0` (`400 Bad Request`). Tuy nhiên chưa kiểm tra trường hợp mảng `request.Items` bỏ sót widget bắt buộc (`IsMandatoryForRole`). |
| 5 | `/api/dashboard/layout/undo` | `POST` | [DashboardController.cs#L566-L619](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L566-L619) | **CHƯA ĐẦY ĐỦ (PARTIAL)** | Khôi phục `ParentLayoutId` thành `IsActive = true`, vô hiệu hóa layout hiện tại (`IsActive = false`). Tuy nhiên ở dòng 610 đang gán sai `isMandatory = i.IsPinned`. |
| 6 | `/api/recommendations/preview` | `POST` | *Chưa tồn tại* | **CHƯA CÓ (MISSING)** | Cần bổ sung API tính toán bố cục xem trước (`currentLayout` vs `proposedLayout`) mà không ghi DB và không tăng `VersionNumber`. |

---

## 4. BACKEND FINDINGS (PHÁT HIỆN TẠI BACKEND)

### 4.1. Thiếu API `POST /api/recommendations/preview` (`BUG-P6-01`)
Qua kiểm tra toàn bộ [RecommendationsController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs) và [DashboardController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs), hiện chưa có endpoint `POST /api/recommendations/preview`.

**Đặc tả DTO, Service và luồng xử lý cần bổ sung cho `POST /api/recommendations/preview`:**
- **Request DTO (`RecommendationPreviewRequestDto`):**
  - `Algorithm` (`string?`, mặc định `"A3"`): Thuật toán P5 dùng để xếp hạng (`A3`, `A0`, `A1`, `A2`, `POPULARITY`, `RECENCY_AWARE`).
  - `RecommendationId` (`Guid?`): Nếu người dùng bấm Preview từ một thẻ gợi ý cụ thể, ưu tiên đưa widget đó lên nhóm hiển thị chính của `D2` cùng với thứ tự xếp hạng từ thuật toán.
- **Response DTO (`RecommendationPreviewResponseDto`):**
  - `AlgorithmUsed` (`string`)
  - `TargetRecommendationId` (`Guid?`)
  - `CurrentLayout` (`DashboardLayoutDto`): Bố cục đang active hiện tại của người dùng (kèm `versionNumber`, `dashboardMode`, danh sách `items`).
  - `ProposedLayout` (`DashboardLayoutDto`): Bố cục `D2` dự kiến sau khi thích ứng (giữ `versionNumber = CurrentLayout.VersionNumber` để chứng minh không tạo version mới).
  - `Changes` (`List<LayoutWidgetDiffDto>`): Danh sách chi tiết từng widget thay đổi (`widgetCode`, `title`, `changeType`: `LOCKED_PINNED`, `MANDATORY_KEPT`, `PROMOTED`, `ADDED`, `REORDERED`, tọa độ cũ `(oldX, oldY, oldW, oldH)` vs tọa độ mới `(newX, newY, newW, newH)`, `score`).
- **Luồng xử lý không ghi DB (Pure Computation):**
  1. Lấy bố cục hiện tại của user cho chế độ `D2` (hoặc fallback từ `D1` nếu user chưa có bản lưu `D2`).
  2. Gọi `RecommendationEngineService.ComputeRecommendationsAsync(userId, roleId, roleName, algorithm, persist: false)` để lấy điểm xếp hạng `FinalScore` mà không tạo bản ghi rác.
  3. **Bảo vệ Pinned Widgets (`IsPinned == true`):** Giữ nguyên 100% vị trí `(PositionX, PositionY, Width, Height)` và trạng thái `IsVisible = true`, `IsPinned = true` của các widget đã ghim.
  4. **Bảo vệ Mandatory Widgets (`IsMandatoryForRole == true`):** Đảm bảo tất cả widget bắt buộc của Role luôn có `IsVisible = true`.
  5. **Sắp xếp các widget không ghim (`IsPinned == false`):** Sắp xếp theo thứ tự ưu tiên gợi ý (`FinalScore` giảm dần, ưu tiên widget được chọn trong `RecommendationId` nếu có) và điền vào các ô trống trên lưới 12 cột mà không đè lên các ô đã bị chiếm bởi `Pinned Widgets`.
  6. Trả về `RecommendationPreviewResponseDto` **mà không gọi `_db.SaveChangesAsync()`**.

### 4.2. `POST /api/recommendations/{id}/accept` chưa áp dụng Layout D2 vào PostgreSQL (`BUG-P6-02`)
Tại [RecommendationsController.cs#L172-L207](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L172-L207):
```csharp
rec.Status = "ACCEPTED";
rec.RespondedAt = DateTime.UtcNow;
...
await _db.SaveChangesAsync();

return Ok(new {
    success = true,
    data = new {
        recommendationId = rec.Id,
        widgetCode = rec.Widget?.Code,
        status = rec.Status,
        respondedAt = rec.RespondedAt
    }
});
```
- Endpoint này chỉ đổi trạng thái của bảng `Recommendations` chứ **không cập nhật bảng `DashboardLayouts`** với `TriggerSource = "AI_ADAPTATION"`.
- Hệ quả: Nếu gọi `POST /api/recommendations/{id}/accept`, bố cục `D2` trong PostgreSQL không hề thay đổi và không tạo phiên bản `VersionNumber + 1` nào từ AI Adaptation.

### 4.3. Lỗi gán `isMandatory = i.IsPinned` trong `UndoLayout` và thiếu kiểm tra thiếu Mandatory Widget trong `SaveLayout` (`BUG-P6-04`)
1. Tại [DashboardController.cs#L604-L614](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L604-L614):
   ```csharp
   items = parentLayout.Items.OrderBy(i => i.PositionY).ThenBy(i => i.PositionX).Select(i => new {
       widgetId = i.WidgetId,
       widgetCode = i.Widget.Code,
       ...
       isPinned = i.IsPinned,
       isMandatory = i.IsPinned // <-- LỖI: Gán isMandatory bằng i.IsPinned thay vì tra bảng WidgetRolePermissions!
   })
   ```
   Khi người dùng bấm **Hoàn tác (Undo)**, mọi widget không ghim nhưng bắt buộc (`IsMandatoryForRole = true, IsPinned = false`) bị trả về `isMandatory = false`, và ngược lại mọi widget người dùng tự ghim (`IsPinned = true, IsMandatoryForRole = false`) lại bị biến thành `isMandatory = true`.
2. Tại [DashboardController.cs#L486-L501](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L486-L501):
   `SaveLayout` chỉ kiểm tra `if (perm.IsMandatoryForRole && !item.IsVisible)` đối với những item có mặt trong `request.Items`. Nếu client gửi mảng `request.Items` bỏ sót hoàn toàn một widget bắt buộc của Role (ví dụ thiếu `W01` của Leader), vòng lặp `foreach (var item in request.Items)` sẽ không phát hiện ra, làm mất widget bắt buộc trong phiên bản layout mới. Trong khi đó, [AdaptiveDashboardDomainService.cs#L209-L220](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs#L209-L220) đã viết sẵn kiểm tra đầy đủ cho cả trường hợp thiếu mặt lẫn ẩn!

---

## 5. FRONTEND FINDINGS (PHÁT HIỆN TẠI FRONTEND)

| STT | Câu hỏi xác minh | Kết quả | Bằng chứng File & Dòng code | Phân tích chi tiết |
|---|---|---|---|---|
| 1 | Người dùng có thể mở Preview không? | **CHƯA (FAIL)** | [RecommendationCard.tsx#L194-L280](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/RecommendationCard.tsx#L194-L280) | Trên `RecommendationCard.tsx` chỉ có 2 nút **Chấp nhận** (`handleAccept`) và **Từ chối** (`handleReject`), chưa có nút **Xem trước (Preview)** bố cục `D2`. |
| 2 | Có hiển thị current layout và proposed layout không? | **CHƯA (FAIL)** | [DashboardGrid.tsx#L285-L485](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L285-L485) | `DashboardGrid.tsx` chỉ hiển thị `visibleWidgets` hiện tại, chưa có state `previewData` để hiển thị so sánh *Current Layout* vs *Proposed Layout* (hoặc highlight các widget thay đổi vị trí / được đề xuất). |
| 3 | Có nút Accept / Reject / Cancel trong Preview Mode không? | **CHƯA (FAIL)** | [DashboardGrid.tsx#L290-L380](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L290-L380) | Chưa có thanh điều khiển Preview Mode với 3 nút **Áp dụng D2 (Accept)**, **Từ chối (Reject)** và **Hủy xem trước (Cancel)**. |
| 4 | Accept có cập nhật widget thực tế không? | **MỘT PHẦN (PARTIAL)** | [RecommendationCard.tsx#L61-L78](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/RecommendationCard.tsx#L61-L78), [DashboardContext.tsx#L591-L633](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L591-L633) | Khi bấm Accept, `RecommendationCard` gọi `POST /api/recommendations/{id}/accept`, sau đó gọi `addWidgetFromRecommendation(rec.widgetCode)` trong `DashboardContext.tsx`. Hàm này chỉ bật `isPinned: true` cục bộ trên 1 widget và gọi `PUT /api/dashboard/layout` ở mode hiện tại (thậm chí khi đang ở `D1`), thay vì nhận bố cục `D2` thích ứng từ Backend. |
| 5 | Undo có cập nhật widget thực tế không? | **CÓ (PASS - kèm lỗi `isMandatory`)** | [DashboardContext.tsx#L555-L589](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L555-L589), [DashboardGrid.tsx#L351-L368](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L351-L368) | Nút **Hoàn tác (v{layoutVersion})** gọi `POST /api/dashboard/layout/undo` và cập nhật lại `widgets`, `layoutVersion`, `canUndoLayout` từ response. Tuy nhiên do `BUG-P6-04` ở Backend nên cờ `isMandatory` sau khi Undo bị gán theo `isPinned`. |
| 6 | Có sử dụng đúng layout response từ Backend không? | **MỘT PHẦN (PARTIAL)** | [DashboardContext.tsx#L417-L445](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L417-L445) | Khi tải trang (`GET /api/dashboard/layout`) và khi Undo (`POST /api/dashboard/layout/undo`), Frontend dùng đúng response từ Backend. Nhưng khi Accept gợi ý (`addWidgetFromRecommendation`) và khi lưu kéo-thả (`saveWidgets`), Frontend chưa đồng bộ lại danh sách `items` từ Backend response. |
| 7 | Có stale state hoặc cache không đồng bộ không? | **CÓ (`BUG-P6-05`)** | [DashboardContext.tsx#L593-L595](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L593-L595) | `addWidgetFromRecommendation` vẫn tìm widget từ hằng số tĩnh `ALL_WIDGET_DEFINITIONS` và `ROLE_RECOMMENDATIONS` trong `mock/data.ts`. Ngoài ra, khi chuyển đổi giữa các tab hoặc sau khi Accept gợi ý, `RecommendationCard` và `DashboardContext` quản lý 2 state `recommendations` riêng biệt. |
| 8 | Có loading/error state không? | **CÓ (PASS)** | [DashboardGrid.tsx#L254-L283](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L254-L283), [RecommendationCard.tsx#L140-L175](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/RecommendationCard.tsx#L140-L175) | Cả `DashboardGrid` và `RecommendationCard` đều đã có trạng thái Loading, Empty State và thông báo khi không tải được dữ liệu. |
| 9 | Có xử lý khi API thất bại không? | **MỘT PHẦN (PARTIAL)** | [DashboardContext.tsx#L533-L553](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L533-L553) | Có `try/catch` và `console.warn`, nhưng khi `PUT /api/dashboard/layout` hoặc `undoLayout` thất bại (ví dụ lỗi mạng hoặc vi phạm rule 400), giao diện chưa hiển thị thông báo lỗi rõ ràng cho người dùng và chưa rollback state `widgets` cục bộ về trạng thái hợp lệ trước đó. |

---

## 6. DOMAIN RULE FINDINGS (KIỂM TRA QUY TẮC NGHIỆP VỤ P6)

| STT | Quy tắc Domain (Domain Rule) | Trạng thái | Phân tích & Bằng chứng mã nguồn |
|---|---|---|---|
| 1 | **`IsMandatoryForRole` (Không xóa / ẩn widget bắt buộc)** | **PARTIAL** | - Trong [AdaptiveDashboardDomainService.cs#L209-L220](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs#L209-L220): Kiểm tra chặt chẽ cả trường hợp thiếu mặt lẫn `IsVisible == false`.<br>- Trong [DashboardController.cs#L494-L499](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L494-L499): Chặn `IsVisible == false` (`400 Bad Request`), nhưng **chưa chặn trường hợp client gửi thiếu widget bắt buộc trong mảng `request.Items`** (`BUG-P6-04`). |
| 2 | **`IsPinned` (Không di chuyển widget đã ghim trái quy tắc khi AI Adaptation)** | **PARTIAL** | - Trong [AdaptiveDashboardDomainService.cs#L232-L253](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs#L232-L253): Đã cài đặt quy tắc nếu `triggerSource == "AI_ADAPTATION"`, mọi widget `IsPinned == true` ở layout hiện tại bắt buộc giữ nguyên `IsVisible = true`, `IsPinned = true` và tọa độ `(PositionX, PositionY, Width, Height)`.<br>- Tuy nhiên `RecommendationsController.AcceptRecommendation` hiện chưa gọi logic tạo layout `AI_ADAPTATION` này (`BUG-P6-02`). |
| 3 | **`ParentLayoutId` & `VersionNumber` (Chuỗi phiên bản liên kết)** | **PASS** | Khi tạo layout mới trong [DashboardController.cs#L510-L530](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L510-L530) và [AdaptiveDashboardDomainService.cs#L258-L280](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs#L258-L280), bản cũ được đặt `IsActive = false`, bản mới có `VersionNumber = current.VersionNumber + 1` và `ParentLayoutId = current.Id`. |
| 4 | **Không tạo version khi Preview** | **NOT IMPLEMENTED** | Do chưa có API `POST /api/recommendations/preview` (`BUG-P6-01`). Khi triển khai Hotfix, API này bắt buộc chỉ tính toán trên bộ nhớ (in-memory) và tuyệt đối không gọi `SaveChangesAsync()` lên `DashboardLayouts`. |
| 5 | **Không áp dụng layout khi Reject** | **PASS** | [RecommendationsController.cs#L213-L282](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L213-L282): `RejectRecommendation` chỉ cập nhật `Recommendation.Status = "REJECTED"` và thêm `RecommendationFeedback`, hoàn toàn không chạm tới `DashboardLayouts`. |
| 6 | **Không cho Accept / Reject / Undo sai người dùng hoặc sai version** | **PASS** | - `AcceptRecommendation` & `RejectRecommendation` ([RecommendationsController.cs#L159-L162](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L159-L162)): Kiểm tra `if (rec.UserId != userId) return StatusCode(403, ...)`.<br>- `UndoLayout` ([DashboardController.cs#L578-L591](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L578-L591)): Truy vấn `DashboardLayouts` theo đúng `UserId` và `RoleId` từ JWT claims, và kiểm tra `ParentLayout.UserId == userId`. Nếu chưa có `ParentLayoutId` (`v1`), trả về `400 Bad Request`. |

---

## 7. DATABASE & VERSIONING FINDINGS

Kiểm tra cấu hình Entity Framework Core và PostgreSQL tại [ApplicationDbContext.cs#L130-L185](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs#L130-L185) và [BehaviorAndPreferenceEntities.cs#L82-L195](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Models/BehaviorAndPreferenceEntities.cs#L82-L195):

1. **Cấu trúc bảng `DashboardLayouts`:**
   - Có đầy đủ các trường phục vụ P6: `Id (uuid)`, `UserId (uuid)`, `RoleId (int)`, `DashboardMode (varchar(10))`, `VersionNumber (int)`, `TriggerSource (varchar(30))`, `ParentLayoutId (uuid nullable)`, `ExplanationText (varchar(500))`, `IsActive (bool)`, `CreatedAt (timestamptz)`.
   - Quan hệ tự tham chiếu `ParentLayout`: `HasOne(x => x.ParentLayout).WithMany().HasForeignKey(x => x.ParentLayoutId).OnDelete(DeleteBehavior.Restrict)` giúp bảo toàn lịch sử chuỗi phiên bản (`v1 <- v2 <- v3`).
2. **Filtered Unique Index (`IX_DashboardLayouts_ActiveUnique`):**
   - Trong [ApplicationDbContext.cs#L144-L146](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs#L144-L146):
     ```csharp
     entity.HasIndex(x => new { x.UserId, x.RoleId, x.DashboardMode })
           .HasFilter("\"IsActive\" = true")
           .IsUnique()
           .HasDatabaseName("IX_DashboardLayouts_ActiveUnique");
     ```
   - **Lưu ý quan trọng về Transaction khi tạo Version mới hoặc Undo:**
     Vì PostgreSQL kiểm tra ràng buộc `IX_DashboardLayouts_ActiveUnique` ngay khi thực thi câu lệnh `INSERT` hoặc `UPDATE`, nếu EF Core batch lệnh `INSERT (IsActive = true)` trước lệnh `UPDATE (IsActive = false)` trong cùng một `SaveChangesAsync()`, PostgreSQL có thể ném lỗi `23505: duplicate key value violates unique constraint "IX_DashboardLayouts_ActiveUnique"`.
   - Trong [DashboardController.cs#L514-L517](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L514-L517) và [DashboardController.cs#L593-L598](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L593-L598), code hiện tại đã gọi `await _db.SaveChangesAsync()` ngay sau khi đặt `currentActive.IsActive = false` rồi mới bật/chèn bản ghi `IsActive = true`. Tuy nhiên, trong [AdaptiveDashboardDomainService.cs#L261-L289](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs#L261-L289), cả `currentActive.IsActive = false` và `_db.DashboardLayouts.Add(newLayout)` đang được gọi chung trong **một** lần `SaveChangesAsync()` duy nhất và chưa bọc trong Transaction hoặc tách nhịp lưu `IsActive = false` trước. Khi hợp nhất sang Service trong Hotfix P6, cần lưu `currentActive.IsActive = false` trước (trong cùng DbContext transaction) để tránh hoàn toàn lỗi trùng khóa Unique Index trên PostgreSQL.

---

## 8. BẢNG KẾT QUẢ KIỂM THỬ P6 (PASS / FAIL / BLOCKED / NOT IMPLEMENTED)

Đã chạy kiểm thử tự động toàn bộ hệ thống (`dotnet test` với **77/77 tests PASS** từ P0–P5) kết hợp kiểm tra tĩnh mã nguồn P6:

| Mã Test | Hạng mục kiểm thử P6 | Kết quả | Chi tiết |
|---|---|---|---|
| **P6-TC-01** | `GET /api/recommendations` trả về danh sách gợi ý theo 6 thuật toán P5 | **PASS** | Đã xác minh qua 10 unit/integration tests trong `RecommendationEngineP5Tests.cs`. |
| **P6-TC-02** | `POST /api/recommendations/preview` trả về Current Layout & Proposed D2 Layout | **NOT IMPLEMENTED** | Chưa có endpoint `POST /api/recommendations/preview` (`BUG-P6-01`). |
| **P6-TC-03** | Preview không ghi đè layout hiện tại và không tăng `VersionNumber` trong DB | **NOT IMPLEMENTED** | Phụ thuộc vào `POST /api/recommendations/preview` (`BUG-P6-01`). |
| **P6-TC-04** | `POST /api/recommendations/{id}/accept` cập nhật trạng thái `ACCEPTED` và `RecommendationFeedback` | **PASS** | Đã hoạt động và có kiểm tra quyền sở hữu `403 Forbidden`. |
| **P6-TC-05** | `POST /api/recommendations/{id}/accept` tự động tạo phiên bản Layout `D2` (`TriggerSource = AI_ADAPTATION`) trong PostgreSQL và trả về layout mới | **FAIL** | Hiện tại chỉ đổi `Recommendation.Status = "ACCEPTED"`, chưa tạo version mới trong bảng `DashboardLayouts` (`BUG-P6-02`). |
| **P6-TC-06** | `POST /api/recommendations/{id}/reject` cập nhật `REJECTED`, lưu feedback và giữ nguyên layout hiện tại | **PASS** | Hoạt động chính xác tại `RecommendationsController.cs:213-282`. |
| **P6-TC-07** | Bảo vệ `IsMandatoryForRole`: Không cho phép ẩn (`isVisible: false`) hoặc xóa bỏ widget bắt buộc khỏi layout | **PARTIAL / FAIL** | Chặn được `isVisible: false`, nhưng `DashboardController.SaveLayout` chưa chặn trường hợp client gửi mảng `items` bỏ sót hoàn toàn widget bắt buộc (`BUG-P6-04`). |
| **P6-TC-08** | Bảo vệ `IsPinned`: Khi thích ứng `AI_ADAPTATION`, các widget đang ghim (`IsPinned == true`) giữ nguyên tọa độ `(x, y, w, h)` | **PARTIAL** | Logic đã có trong `AdaptiveDashboardDomainService.cs:232-253`, nhưng chưa được kích hoạt khi Accept gợi ý (`BUG-P6-02`). |
| **P6-TC-09** | `PUT /api/dashboard/layout` tăng `VersionNumber = v + 1` và liên kết `ParentLayoutId` | **PASS** | Đã xác minh trong `WidgetAndLayoutP3Tests.cs` (`SaveAndUndoLayout_WorksWithVersioningAndProtectsMandatory`). |
| **P6-TC-10** | `POST /api/dashboard/layout/undo` khôi phục phiên bản cha (`ParentLayoutId`) và bảo toàn đúng cờ `isMandatory` | **FAIL** | Khôi phục đúng `ParentLayoutId` và tọa độ, nhưng dòng 610 của `DashboardController.cs` trả về `isMandatory = i.IsPinned` (`BUG-P6-04`). |
| **P6-TC-11** | Không cho phép Undo khi ở `v1` (`ParentLayoutId == null`) hoặc Undo/Accept/Reject của user khác | **PASS** | Trả về `400 Bad Request` khi `ParentLayoutId == null` và `403 Forbidden` khi khác `UserId`. |
| **P6-TC-12** | Frontend Preview Mode UI: Mở Preview, xem so sánh Current vs Proposed Layout, thao tác Accept / Reject / Cancel | **NOT IMPLEMENTED** | Giao diện `RecommendationCard.tsx` và `DashboardGrid.tsx` chưa có chế độ Preview Mode (`BUG-P6-03`). |
| **P6-TC-13** | Regression Test P0, P1, P2, P3, P4, P5 (`77/77` tests) | **PASS** | Toàn bộ 77/77 test tự động của P0–P5 đều PASS 100%, không có bất kỳ xung đột nào. |

---

## 9. BẰNG CHỨNG FILE VÀ DÒNG CODE

1. **[RecommendationsController.cs#L136-L208](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L136-L208):**
   - Dòng 136–208: `AcceptRecommendation` chỉ cập nhật `rec.Status = "ACCEPTED"` và lưu `RecommendationFeedback`, thiếu bước tính toán và lưu bố cục `D2` mới (`TriggerSource = "AI_ADAPTATION"`).
   - Toàn file `RecommendationsController.cs` (dòng 1–284): Chưa có action `[HttpPost("preview")]`.
2. **[AdaptiveDashboardDomainService.cs#L183-L332](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs#L183-L332):**
   - Dòng 200–253: Đã cài đặt đầy đủ 3 quy tắc Domain (kiểm tra quyền widget theo Role, kiểm tra đủ mọi widget `IsMandatoryForRole`, và bảo vệ tọa độ widget `IsPinned` khi `triggerSource == LayoutTriggerSources.AiAdaptation`), nhưng service này hiện chưa được đăng ký DI trong `Program.cs` và chưa được `DashboardController` / `RecommendationsController` gọi.
3. **[DashboardController.cs#L486-L501](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L486-L501) & [DashboardController.cs#L604-L614](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L604-L614):**
   - Dòng 486–501: Vòng lặp `foreach (var item in request.Items)` chỉ kiểm tra những item được gửi lên, không kiểm tra xem danh sách `request.Items` có chứa đủ tất cả các widget có `IsMandatoryForRole == true` của `roleId` hay không.
   - Dòng 610: `isMandatory = i.IsPinned` trong `UndoLayout` gán sai thuộc tính bắt buộc của Role thành thuộc tính ghim cá nhân.
4. **[RecommendationCard.tsx#L61-L97](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/RecommendationCard.tsx#L61-L97) & [DashboardContext.tsx#L591-L633](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L591-L633):**
   - `RecommendationCard.tsx` dòng 68 gọi `addWidgetFromRecommendation(rec.widgetCode)`.
   - `DashboardContext.tsx` dòng 593–594 vẫn đọc từ `ALL_WIDGET_DEFINITIONS` và `ROLE_RECOMMENDATIONS` (mock data) và chỉ ghim cục bộ 1 widget.
5. **[DashboardGrid.tsx#L285-L380](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L285-L380):**
   - Thanh công cụ đã có chuyển đổi `D0 / D1 / D2`, nút **Hoàn tác (v{layoutVersion})** và nút **Khôi phục mặc định**, nhưng chưa có banner & chế độ hiển thị **Preview Mode (Current vs Proposed Layout)** với 3 nút **Accept / Reject / Cancel**.

---

## 10. ĐÁNH GIÁ PHẦN TRĂM HOÀN THÀNH P6

| Thành phần P6 | Trọng số | Hoàn thành | Điểm quy đổi |
|---|---|---|---|
| 1. Database Schema, Versioning Model (`VersionNumber`, `ParentLayoutId`, Unique Active Index) | 20% | 100% | 20.0% |
| 2. API `GET /api/recommendations` & `POST /api/recommendations/{id}/reject` + Ownership Auth | 15% | 100% | 15.0% |
| 3. API `PUT /api/dashboard/layout` & `POST /api/dashboard/layout/undo` | 20% | 85% | 17.0% |
| 4. Domain Rules (`IsMandatoryForRole`, `IsPinned`, `AI_ADAPTATION` protection) | 15% | 80% | 12.0% |
| 5. API `POST /api/recommendations/preview` & `POST /api/recommendations/{id}/accept` (DB Layout Adaptation) | 15% | 35% | 5.25% |
| 6. Frontend Preview Mode UI (Current vs Proposed Layout, Accept/Reject/Cancel, State Sync) | 15% | 20% | 3.0% |
| **TỔNG CỘNG P6** | **100%** | — | **~72%** |

---

## 11. DANH SÁCH LỖI THEO MỨC ĐỘ NGHIÊM TRỌNG (SEVERITY)

| Mã lỗi | Mức độ | Tiêu đề lỗi | Vị trí File | Tác động |
|---|---|---|---|---|
| **BUG-P6-01** | **HIGH** | Thiếu API `POST /api/recommendations/preview` để tính toán bố cục `D2` đề xuất mà không tạo version mới | [RecommendationsController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs) | Người dùng không thể xem trước bố cục thích ứng `D2` (Current vs Proposed Layout) trước khi quyết định áp dụng. |
| **BUG-P6-02** | **HIGH** | `POST /api/recommendations/{id}/accept` chưa áp dụng bố cục `D2` thích ứng (`TriggerSource = AI_ADAPTATION`) vào PostgreSQL và chưa trả về `DashboardLayoutDto` | [RecommendationsController.cs#L136-L208](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L136-L208) | Khi chấp nhận gợi ý, PostgreSQL không ghi nhận phiên bản layout mới do AI thích ứng (`AI_ADAPTATION`) và không sắp xếp lại lưới `D2` theo điểm gợi ý P5. |
| **BUG-P6-03** | **HIGH** | Thiếu giao diện **Preview Mode** trên Frontend (so sánh Current vs Proposed Layout + nút Accept / Reject / Cancel) | [RecommendationCard.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/RecommendationCard.tsx), [DashboardGrid.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx), [DashboardContext.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx) | Người dùng chưa có trải nghiệm Human-in-the-loop (Xem trước -> So sánh thay đổi -> Chấp nhận / Từ chối / Hủy) trên giao diện Dashboard `D2`. |
| **BUG-P6-04** | **MEDIUM** | `UndoLayout` trả về sai `isMandatory = i.IsPinned` và `SaveLayout` chưa chặn trường hợp mảng `request.Items` bỏ sót widget bắt buộc của Role | [DashboardController.cs#L486-L501](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L486-L501), [DashboardController.cs#L610](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L610) | Làm sai lệch cờ `isMandatory` sau khi Undo và có nguy cơ mất widget bắt buộc nếu request `PUT /api/dashboard/layout` gửi thiếu phần tử. |
| **BUG-P6-05** | **LOW / MEDIUM** | `addWidgetFromRecommendation` trong `DashboardContext.tsx` vẫn dùng mock fallback cũ và chưa đồng bộ state trực tiếp từ Backend response | [DashboardContext.tsx#L591-L633](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L591-L633) | Có thể gây lệch state (`layoutVersion`, `canUndoLayout`, tọa độ widget) giữa Frontend và PostgreSQL sau khi Accept gợi ý. |

---

## 12. ĐỀ XUẤT THỨ TỰ HOTFIX P6 (TARGET 100%)

Để đưa P6 đạt **100%** mà không ảnh hưởng đến P0–P5, đề xuất thực hiện Hotfix theo đúng 5 bước sau:

1. **Bước 1 – Khắc phục `BUG-P6-04` tại `DashboardController.cs` & `AdaptiveDashboardDomainService.cs`:**
   - Sửa lỗi dòng 610 trong `DashboardController.UndoLayout`: Tra cứu chính xác `isMandatory` từ `WidgetRolePermissions.IsMandatoryForRole` của `roleId`.
   - Bổ sung kiểm tra bắt buộc mọi widget có `IsMandatoryForRole == true` của Role phải có mặt và có `IsVisible == true` trong `DashboardController.SaveLayout`.
   - Đảm bảo thao tác đổi `IsActive = false` và thêm `IsActive = true` luôn chạy an toàn trong Transaction, không vi phạm `IX_DashboardLayouts_ActiveUnique`.
2. **Bước 2 – Khắc phục `BUG-P6-01` (Bổ sung `POST /api/recommendations/preview`):**
   - Xây dựng hàm tính toán bố cục đề xuất `BuildProposedD2LayoutAsync` (thuần in-memory, **không gọi `SaveChangesAsync()`**):
     - Giữ nguyên 100% vị trí `(PositionX, PositionY, Width, Height)` và trạng thái của các widget có `IsPinned == true`.
     - Giữ nguyên `IsVisible = true` cho tất cả các widget có `IsMandatoryForRole == true`.
     - Sắp xếp và bố trí các widget không ghim theo điểm xếp hạng P5 (`FinalScore` giảm dần, ưu tiên widget của `RecommendationId` được chọn nếu có) vào lưới 12 cột mà không chồng lấp lên các ô đã ghim.
   - Trả về `currentLayout`, `proposedLayout` và danh sách `changes` (diff từng widget).
3. **Bước 3 – Khắc phục `BUG-P6-02` (Cập nhật `POST /api/recommendations/{id}/accept` & Batch Apply Preview):**
   - Khi người dùng gọi `POST /api/recommendations/{id}/accept` (hoặc xác nhận áp dụng từ Preview), ngoài việc cập nhật `Recommendation.Status = "ACCEPTED"` và `RecommendationFeedback`, hệ thống áp dụng ngay bố cục `D2` đề xuất vào bảng `DashboardLayouts` với:
     - `DashboardMode = "D2"`
     - `TriggerSource = "AI_ADAPTATION"`
     - `VersionNumber = currentVersion + 1`
     - `ParentLayoutId = currentLayout.Id`
   - Trả về đầy đủ `DashboardLayoutDto` mới nhất trong response để Frontend đồng bộ ngay lập tức.
4. **Bước 4 – Khắc phục `BUG-P6-03` & `BUG-P6-05` trên Frontend (`DashboardContext.tsx`, `RecommendationCard.tsx`, `DashboardGrid.tsx`):**
   - Loại bỏ tham chiếu mock cũ trong `addWidgetFromRecommendation`, đồng bộ trực tiếp `widgets`, `layoutVersion`, `canUndoLayout` và `mode = 'D2'` từ Backend response.
   - Bổ sung nút **Xem trước (Preview)** trên `RecommendationCard.tsx`.
   - Bổ sung thanh **Preview Mode Banner** và chế độ xem so sánh **Current Layout vs Proposed D2 Layout** trên `DashboardGrid.tsx` với đầy đủ 3 nút:
     - **Chấp nhận áp dụng (Accept)**
     - **Từ chối (Reject)**
     - **Hủy xem trước (Cancel)**
5. **Bước 5 – Viết bộ Integration & Unit Tests `AdaptiveDashboardP6Tests.cs`:**
   - Kiểm thử tự động toàn bộ các kịch bản: Preview không tạo version mới, Accept tạo version `AI_ADAPTATION` (`v + 1`), Reject không đổi layout, Pinned widget không bị di chuyển khi AI Adaptation, Mandatory widget không thể bị xóa/ẩn, Undo khôi phục đúng `ParentLayoutId` và `isMandatory`, chặn `403 Forbidden` khi khác người dùng, và chạy regression toàn bộ `P0 -> P6`.
