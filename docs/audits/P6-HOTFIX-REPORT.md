# BÁO CÁO HOTFIX P6 – HOÀN THIỆN DASHBOARD THÍCH ỨNG D2, PREVIEW MODE, ACCEPT/REJECT & VERSIONING (TARGET 100%)

**Dự án:** AdaptiveDashboardResearch  
**Giai đoạn:** P6 Hotfix – Khắc phục toàn bộ 5 findings (`BUG-P6-01` → `BUG-P6-05`) từ `P6-TESTING-AUDIT-REPORT.md`  
**Trạng thái:** **HOÀN THÀNH 100%**

---

## 1. TỔNG QUAN KẾT QUẢ KHẮC PHỤC 5 FINDINGS CỦA P6

| Mã lỗi | Mô tả lỗi trong Audit Report | Trạng thái | Giải pháp đã triển khai |
|---|---|---|---|
| **BUG-P6-01** | Thiếu API `POST /api/recommendations/preview` để tính toán bố cục `D2` đề xuất mà không tạo version mới | **ĐÃ SỬA (100%)** | Bổ sung endpoint `POST /api/recommendations/preview` tại [RecommendationsController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L195-L296) trả về `currentLayout`, `proposedLayout` và danh sách `changes` (diff từng widget) thông qua hàm tính toán thuần in-memory `ComputeD2AdaptationPreviewAsync` (không gọi `SaveChangesAsync()` và giữ nguyên `VersionNumber`). |
| **BUG-P6-02** | `POST /api/recommendations/{id}/accept` chưa áp dụng bố cục `D2` thích ứng (`TriggerSource = AI_ADAPTATION`) vào PostgreSQL và chưa trả về `DashboardLayoutDto` | **ĐÃ SỬA (100%)** | Cập nhật `POST /api/recommendations/{id}/accept` tại [RecommendationsController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L298-L485): ngoài việc đổi `Status = "ACCEPTED"` và lưu `RecommendationFeedback`, hệ thống tự động tạo phiên bản `DashboardLayout` mới (`DashboardMode = "D2"`, `TriggerSource = "AI_ADAPTATION"`, `VersionNumber = v + 1`, `ParentLayoutId = currentLayout.Id`) vào PostgreSQL và trả về `layout` + `changes` trong response. |
| **BUG-P6-03** | Thiếu giao diện **Preview Mode** trên Frontend (so sánh Current vs Proposed Layout + nút Accept / Reject / Cancel) | **ĐÃ SỬA (100%)** | Bổ sung nút **Xem trước D2** trên [RecommendationCard.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/RecommendationCard.tsx#L140-L320) và thanh **Preview Mode Comparison Banner** trên [DashboardGrid.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx#L180-L335) cho phép chuyển đổi trực tiếp giữa **Bố cục hiện tại (Current)** và **Bố cục đề xuất D2 (Proposed)**, hiển thị badge thay đổi tọa độ từng widget, cùng bộ 3 nút **Chấp nhận áp dụng D2 (Accept)**, **Từ chối (Reject)** và **Hủy xem trước (Cancel)**. |
| **BUG-P6-04** | `UndoLayout` trả về sai `isMandatory = i.IsPinned` và `SaveLayout` chưa chặn trường hợp mảng `request.Items` bỏ sót widget bắt buộc của Role | **ĐÃ SỬA (100%)** | - Tại [DashboardController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L465-L502): Chặn cả 2 trường hợp ẩn (`isVisible: false`) hoặc bỏ sót widget bắt buộc (`IsMandatoryForRole == true`) khỏi mảng `request.Items` với mã `400 Bad Request`.<br>- Tại [DashboardController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L604-L645): Tra cứu chính xác `isMandatory` từ bảng `WidgetRolePermissions.IsMandatoryForRole` khi trả kết quả `POST /api/dashboard/layout/undo`. |
| **BUG-P6-05** | `addWidgetFromRecommendation` trong `DashboardContext.tsx` vẫn dùng mock fallback cũ và chưa đồng bộ state trực tiếp từ Backend response | **ĐÃ SỬA (100%)** | Loại bỏ tham chiếu mock `ROLE_RECOMMENDATIONS` trong [DashboardContext.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx#L265-L285); bổ sung `applyBackendLayoutResponse` và `acceptRecommendationAndApplyD2` để đồng bộ trực tiếp `widgets`, `layoutVersion`, `canUndoLayout` và `dashboardMode = 'D2'` từ Backend response. |

---

## 2. CHI TIẾT CÁC THAY ĐỔI MÃ NGUỒN

### 2.1. Backend (`ASP.NET Core + EF Core + PostgreSQL`)
1. **[DashboardController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs):**
   - Trong `PUT /api/dashboard/layout` ([dòng 465–502](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L465-L502)):
     - Kiểm tra nếu `permEntry.Permission.IsMandatoryForRole && !item.IsVisible` → trả về `400 Bad Request`.
     - Kiểm tra sau vòng lặp: mọi widget có `IsMandatoryForRole == true` của `effectiveRoleId` bắt buộc phải có mặt trong `seenWidgetIds`, nếu thiếu → trả về `400 Bad Request`.
   - Trong `POST /api/dashboard/layout/undo` ([dòng 604–645](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs#L604-L645)):
     - Truy vấn `mandatoryLookup` từ `_db.WidgetRolePermissions` theo `effectiveRoleId` và gán chính xác `isMandatory = isMand` thay vì `i.IsPinned`.

2. **[RecommendationsController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs):**
   - Bổ sung `POST /api/recommendations/preview` ([dòng 195–296](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L195-L296)):
     - Xác thực JWT ownership nếu truyền `recommendationId` (`403 Forbidden` nếu thuộc về user khác).
     - Gọi `ComputeD2AdaptationPreviewAsync` để tính toán `currentLayout`, `proposedLayout`, và `changes` (`LOCKED_PINNED`, `PROMOTED`, `REORDERED`, `SHOWN`, `MANDATORY_KEPT`, `UNCHANGED`) mà không ghi DB và giữ nguyên `currentVersion == proposedVersion`.
   - Nâng cấp `POST /api/recommendations/{id}/accept` ([dòng 298–485](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L298-L485)):
     - Bảo vệ 100% các widget đang ghim (`IsPinned == true`): giữ nguyên tọa độ `(PosX, PosY, Width, Height)` và trạng thái `IsVisible = true, IsPinned = true`.
     - Sắp xếp các widget không ghim theo điểm xếp hạng P5 (ưu tiên widget vừa được Accept lên vị trí trống đầu tiên trên lưới 12 cột mà không chồng lấp với các ô đã ghim).
     - Lưu phiên bản `DashboardLayout` mới với `DashboardMode = "D2"`, `TriggerSource = "AI_ADAPTATION"`, `VersionNumber = nextVersion`, `ParentLayoutId = parentActiveLayout.Id` và trả về `layout` + `changes`.

### 2.2. Frontend (`React + TypeScript`)
1. **[dtos.ts](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/types/dtos.ts) & [recommendationService.ts](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/recommendationService.ts):**
   - Định nghĩa kiểu dữ liệu chuẩn `LayoutWidgetChangeDto`, `PreviewRecommendationRequestDto`, `PreviewRecommendationResponseDto`, `AcceptRecommendationResponseDto`.
   - Bổ sung `recommendationService.previewRecommendationLayout` và cập nhật `recommendationService.acceptRecommendation`.
2. **[DashboardContext.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx):**
   - Quản lý state `isPreviewMode`, `previewState`, `previewViewTab` (`'PROPOSED' | 'CURRENT'`).
   - Cung cấp các hàm `openRecommendationPreview`, `acceptRecommendationAndApplyD2`, `rejectRecommendationPreview`, `cancelRecommendationPreview`, `applyBackendLayoutResponse`.
3. **[RecommendationCard.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/RecommendationCard.tsx) & [DashboardGrid.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/grid/DashboardGrid.tsx):**
   - Bổ sung nút **Xem trước D2** ở thanh tiêu đề `W15` và nút **Xem trước** trên từng thẻ gợi ý.
   - Hiển thị **Preview Mode Banner** trên `DashboardGrid.tsx` với bộ chuyển đổi **Bố cục hiện tại (Current)** / **Bố cục đề xuất D2 (Proposed)**, danh sách diff tọa độ `(oldX, oldY) -> (newX, newY)`, và 3 nút hành động **Chấp nhận áp dụng D2 (Accept)** / **Từ chối (Reject)** / **Hủy xem trước (Cancel)**.

---

## 3. KIỂM THỬ TỰ ĐỘNG & REGRESSION TEST (P0 → P6)

Đã bổ sung bộ kiểm thử tự động [AdaptiveDashboardP6Tests.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/AdaptiveDashboardP6Tests.cs) gồm **7 kịch bản tích hợp chuyên sâu cho P6**:
1. `Test01_BugP601_PreviewRecommendationLayout_ReturnsCurrentAndProposedLayouts_WithoutCreatingNewVersion`: Xác minh `POST /api/recommendations/preview` trả về đầy đủ `currentLayout`, `proposedLayout`, `changes` và không làm tăng `VersionNumber` trong PostgreSQL.
2. `Test02_BugP602_AcceptRecommendation_CreatesNewD2LayoutVersion_WithAiAdaptationTrigger_And_ReturnsLayout`: Xác minh `POST /api/recommendations/{id}/accept` tạo phiên bản `D2` mới (`v + 1`) với `TriggerSource = "AI_ADAPTATION"`, liên kết `ParentLayoutId` và trả về `layout` trong response.
3. `Test03_PinnedWidgets_AreStrictlyProtectedAtExactCoordinates_DuringPreviewAndAccept`: Xác minh các widget đang có `isPinned = true` giữ nguyên tuyệt đối tọa độ `(posX, posY, width, height)` khi AI Adaptation sắp xếp lại bố cục `D2`.
4. `Test04_BugP604_MandatoryWidgets_CannotBeHidden_Or_OmittedFromSaveLayout`: Xác minh `PUT /api/dashboard/layout` trả về `400 Bad Request` khi cố tình ẩn (`isVisible = false`) hoặc bỏ sót widget bắt buộc (`IsMandatoryForRole = true`).
5. `Test05_BugP604_UndoLayout_RestoresParentVersion_And_ReturnsAccurateIsMandatoryFromRolePermissions`: Xác minh `POST /api/dashboard/layout/undo` khôi phục đúng phiên bản cha và trả về chính xác `isMandatory` từ `WidgetRolePermissions` (độc lập với `isPinned`).
6. `Test06_RejectRecommendation_UpdatesStatus_WithoutModifyingD2LayoutVersion`: Xác minh `POST /api/recommendations/{id}/reject` không làm thay đổi bố cục hoặc version `D2`.
7. `Test07_Security_PreviewRecommendation_BlocksOtherUserRecommendationWith403`: Xác minh người dùng không thể xem trước gợi ý của tài khoản khác (`403 Forbidden`).

### Tổng kết bộ Test Toàn Hệ Thống (84/84 PASS)
- **P0 (`AuthAndRbacP0Tests.cs`):** `9/9 PASS`
- **P1 (`UserExcelImportP1Tests.cs`):** `20/20 PASS`
- **P2 (`AcademicDataP2Tests.cs`):** `15/15 PASS`
- **P3 (`WidgetAndLayoutP3Tests.cs`):** `16/16 PASS`
- **P4 (`InteractionTrackingP4Tests.cs`):** `7/7 PASS`
- **P5 (`RecommendationEngineP5Tests.cs`):** `10/10 PASS`
- **P6 (`AdaptiveDashboardP6Tests.cs`):** `7/7 PASS`
- **Frontend Production Build (`npm --prefix frontend run build`):** `PASS (0 errors, 0 warnings)`
