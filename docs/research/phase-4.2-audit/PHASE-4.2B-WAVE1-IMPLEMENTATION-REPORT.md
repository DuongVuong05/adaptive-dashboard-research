# PHASE 4.2B – WAVE 1 IMPLEMENTATION REPORT (BATCH A → BATCH B → BATCH F)

**Dự án:** Adaptive Dashboard Research  
**Đề tài:** *Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng*  
**Phạm vi Đợt 1 (DEC-06):** Triển khai tuần tự **Batch A → Batch B → Batch F** với điều kiện **KHÔNG migration database**, **KHÔNG đụng live database (`adaptive_dashboard_db`)**, **KHÔNG thay đổi thiết kế giao diện / không thêm thư viện frontend**, và **KHÔNG triển khai Batch C, D, E, G** trong đợt này.  
**Trạng thái tổng thể:** **`WAVE 1 COMPLETE – 79/79 PASS (0 FAIL, 0 SKIPPED) – AWAITING USER ACCEPTANCE BEFORE WAVE 2`**

---

## 1. TÓM TẮT KẾT QUẢ KIỂM CHỨNG TUẦN TỰ

| Thứ tự | Batch | Backend Build | Frontend Build (`tsc -b && vite build`) | Isolated Test DB (`adaptive_dashboard_test_isolated`, `127.0.0.1:5443`) | Migration / Live DB |
|---|---|---|---|---|---|
| 1 | **Batch A** (`D0/D1/D2` Isolation – DEC-01) | PASS (`0 Error(s)`) | PASS (`0 Error(s)`) | **74 / 74 PASS** (`0 FAIL, 0 SKIPPED`) — +3 tests mới | 0 migration / 0 chạm live DB |
| 2 | **Batch B** (`A0–A3` Ranking & Signal Hygiene) | PASS (`0 Error(s)`) | PASS (`0 Error(s)`) | **77 / 77 PASS** (`0 FAIL, 0 SKIPPED`) — +3 tests mới | 0 migration / 0 chạm live DB |
| 3 | **Batch F** (`D2` ShowExplanations Enforcement) | PASS (`0 Error(s)`) | PASS (`0 Error(s)`) | **79 / 79 PASS** (`0 FAIL, 0 SKIPPED`) — +2 tests mới | 0 migration / 0 chạm live DB |

> **Lưu ý an toàn:** Toàn bộ kiểm thử chạy với fail-closed validator `TestInfrastructureFixtureHelper.ResolveIsolatedTestConnectionStringOrThrow()` chỉ chấp nhận `adaptive_dashboard_test_isolated` trên `127.0.0.1:5443`. Không chạy 8 lớp test legacy phụ thuộc tài khoản demo đã vô hiệu hóa; không chạy bất kỳ thao tác ghi Git nào (`commit`, `push`, `reset`, `checkout`, `stash`, `tag`).

---

## 2. CHI TIẾT TRIỂN KHAI THEO TỪNG BATCH

### BATCH A: `D0 / D1 / D2` Isolation (Theo DEC-01 – D1 Layout Lock)

#### Nguyên nhân gốc đã xử lý
Theo báo cáo Phase 4.2A (`PHASE-4.2A-D0-D1-D2-AUDIT.md`), trước Phase 4.2B:
- `DashboardGrid.tsx` chỉ khóa `D0`, còn `D1` vẫn hiển thị `RecommendationCard`, nút `Like/Dislike`, và cho phép kéo-thả, Pin, Hide, `SaveLayout`, `UndoLayout`.
- `D0` vẫn hiển thị nút `Like/Dislike` trên thanh tiêu đề từng widget.
- `DashboardController` cho phép lưu/hoàn tác bố cục `D1` (`PUT /api/dashboard/layout` và `POST /api/dashboard/layout/undo`).

#### File và Method đã sửa
1. `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs`
   - `GetLayout`: Bổ sung nhánh bất biến cho `D1` (`DashboardModes.D1RoleBased`), trả về bố cục theo đúng thứ tự ưu tiên vai trò (`RolePriorityOrder ASC, Widget.Code ASC`) với `isLocked = true`, `isDraggable = false`, `isResizable = false`, `canUndo = false`, `isPinned = false` (tách biệt hoàn toàn khỏi bố cục `D0` theo `Widget.Code ASC` và không bị nhiễu bởi dữ liệu tùy biến người dùng). Bổ sung `canUndo = false` trên phản hồi `D0`.
   - `SaveLayout`: Từ chối cả `D0` lẫn `D1` bằng `HTTP 400 BadRequest`; chỉ cho phép `D2`.
   - `UndoLayout`: Từ chối `D0` và `D1` bằng `HTTP 400 BadRequest`; khi bỏ trống tham số `mode` chỉ truy vấn bố cục `D2`.
   - `ResetLayout`: Trả trực tiếp baseline bất biến cho `D0` và `D1` mà không ghi DB.
2. `backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs`
   - `FeedbackRequest` & `SubmitFeedback`: Bổ sung tham số tùy chọn `DashboardMode` (tương thích ngược 100%); từ chối bằng `HTTP 400 BadRequest` nếu client gửi phản hồi cá nhân hóa (`LIKE`/`DISLIKE`) dưới chế độ `D0` hoặc `D1`.
3. `frontend/src/components/grid/DashboardGrid.tsx`
   - `isEditable`: Đổi sang `dashboardMode === 'D2' && !isLayoutLocked && !isPreviewMode` (khóa drag, resize, pin, hide trên cả `D0` và `D1`).
   - Banner trạng thái: Phân biệt thông báo khóa riêng cho `D1` (*Chế độ D1 – Bố cục theo vai trò (Khóa chỉnh sửa & cá nhân hóa)*) và `D0`.
   - Toolbar (`Lưu bố cục`, `Hoàn tác (Undo)`, `Mặc định`, nút hiện widget ẩn): Chỉ hiển thị khi `dashboardMode === 'D2'`.
   - Nút `Like`/`Dislike` trên header widget: Chỉ hiển thị khi `dashboardMode === 'D2'`.
   - `RecommendationCard`: Đổi điều kiện render từ `dashboardMode !== 'D0'` sang `dashboardMode === 'D2'`.
4. `frontend/src/components/widgets/RecommendationCard.tsx`
   - `fetchRecommendationsAndFeedbacks`: Guard `if (dashboardMode !== 'D2')` trả sớm, bảo đảm **0 request** tới `/api/recommendations` ở `D0` và `D1`.
5. `frontend/src/context/DashboardContext.tsx`
   - `applyBackendLayoutResponse`, `initRoleLayout`, `persistWidgetsToBackend`, `updateGridLayout`, `undoLayout`, `togglePinWidget`, `hideWidget`, `showWidget`, `giveWidgetFeedback`, `resetLayout`: Guard `dashboardMode !== 'D2'` để khóa hoàn toàn chỉnh sửa và phản hồi cá nhân hóa ở cả `D0` lẫn `D1`, bảo toàn 100% tính năng trên `D2`.

#### Kiểm thử đã chạy & Kết quả
- Test mới trong `backend/AdaptiveDashboard.Tests/Phase42Wave1Tests.cs`:
  - `BatchA_01_D0AndD1Layouts_AreLockedImmutable_WithDistinctOrderingRules` — **PASS**
  - `BatchA_02_SaveLayout_And_UndoLayout_RejectD0AndD1_AllowD2` — **PASS**
  - `BatchA_03_SubmitFeedback_RejectsD0AndD1_AllowsD2` — **PASS**
- Toàn bộ regression suite: **74 / 74 PASS** (`0 FAIL, 0 SKIPPED`), Backend & Frontend build PASS.

#### Rủi ro còn lại của Batch A
- Các test legacy cũ không thuộc bộ regression active (ví dụ `WidgetAndLayoutP3Tests` vốn đang bị vô hiệu do phụ thuộc demo account) trước đây từng gọi `SaveLayout(mode="D1")` — nếu sau này khôi phục test legacy đó cần cập nhật theo quyết định DEC-01.
- Kiểm thử tương tác trình duyệt thực tế (visual check `D0`/`D1`/`D2` trên Chrome cô lập) nên được chạy lại ở Batch G sau khi hoàn thiện cả Đợt 2.

---

### BATCH B: `A0 / A1 / A2 / A3` Ranking Integration & Signal Hygiene

#### Nguyên nhân gốc đã xử lý
Theo báo cáo Phase 4.2A (`PHASE-4.2A-ALGORITHM-AUDIT.md`):
1. Các thao tác điều khiển/đánh giá meta-UI (`Reject`, `Preview`, `Accept`, `Cancel`, `P7.1 Explanation Evaluation`, `Undo`, `Reset`) gửi `logInteraction('CLICK'/'VIEW', widgetCode)` đã vô tình gọi `UpdatePreferenceScoreAsync`, làm phình `UserPreferences.ImplicitScore` (thậm chí bấm `Reject` lại tăng `+1.0` vào `ImplicitScore` của widget bị từ chối).
2. `RECENCY_AWARE` trong `RecommendationEngineService.ComputeRankedWidgets` gán `decayFactor = 0.0` khi `LastInteractedAt == null`, khiến trường hợp thiếu timestamp bị xử lý như suy giảm vô hạn thay vì trung tính `1.0`.
3. `RecommendationsController.GetRecommendations` và `GetRecommendationHistory` chưa ánh xạ `ADMIN → LeadershipRoleId` như `PreviewRecommendationLayout` và `AcceptRecommendation`, dẫn đến tài khoản `ADMIN` nhận danh sách gợi ý rỗng.
4. Dropdown chọn thuật toán trên `RecommendationCard` cho phép thí sinh đổi khỏi `A3` trong khi phiên thực nghiệm `IN_PROGRESS` đang chạy.

#### File và Method đã sửa
1. `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs`
   - Thêm helper tĩnh `IsMetaUiAction(string? metadataJson)` nhận diện cờ `isMetaAction: true` hoặc các action meta-UI (`PREVIEW_*`, `ACCEPT_*`, `REJECT_*`, `CANCEL_*`, `EVALUATE_EXPLANATION_*`, `EXPERIMENT_TASK_*`, `UNDO_LAYOUT`, `RESET_LAYOUT`).
   - `LogEvent`, `LogBatch`, `UpdatePreferenceScoreAsync`: Vẫn ghi đầy đủ sự kiện vào bảng `UserInteractions` để kiểm toán nghiên cứu, nhưng **bỏ qua không cộng vào `UserPreferences.ImplicitScore`** đối với mọi meta-UI action. Giữ nguyên tuyệt đối trọng số implicit (`VIEW +0.1`, `CLICK +1.0`, `FILTER +2.0`, `PIN +3.0`, `MOVE +1.0`, `HIDE -2.0`).
2. `backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs`
   - `ComputeRankedWidgets` (nhánh `RECENCY_AWARE`): Đổi fallback `decayFactor` khi `LastInteractedAt == null` từ `0.0` sang `1.0` (với cold-start `i == 0`, `iDecayed` vẫn là `0.0`). Bảo toàn tuyệt đối công thức `A3 = 0.4R + 0.4I + 0.2E`, Recency half-life 7 ngày, và toàn bộ `A0`, `A1`, `A2`, `POPULARITY`.
3. `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs`
   - `GetRecommendations` & `GetRecommendationHistory`: Đồng bộ `effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId`.
4. `frontend/src/context/DashboardContext.tsx`
   - Thêm state `hasActiveExperimentSession` đồng bộ từ `experimentService.getMySurveyStatus()` (`hasSession && sessionStatus === 'IN_PROGRESS'`).
   - Gắn `isMetaAction: true` cho các meta-events (`UNDO_LAYOUT`, `PREVIEW_RECOMMENDATION_LAYOUT`, `ACCEPT_RECOMMENDATION_D2`, `REJECT_RECOMMENDATION_PREVIEW`, `CANCEL_RECOMMENDATION_PREVIEW`, `ACCEPT_RECOMMENDATION`, `RESET_LAYOUT`).
5. `frontend/src/components/widgets/RecommendationCard.tsx`
   - Gắn `isMetaAction: true` cho `REJECT_RECOMMENDATION`, `EVALUATE_EXPLANATION_P71`, và đổi thuật toán trong panel.
   - Khóa dropdown thuật toán cố định tại `A3` khi `hasActiveExperimentSession && currentRole !== 'LEADERSHIP'` (giữ mở cho vai trò nghiên cứu `LEADERSHIP`/`ADMIN` kiểm tra ablation `A0–A3`).

#### Kiểm thử đã chạy & Kết quả
- Test mới trong `backend/AdaptiveDashboard.Tests/Phase42Wave1Tests.cs`:
  - `BatchB_01_MetaUiActions_AreLogged_ButDoNotMutateImplicitScore` — **PASS**
  - `BatchB_02_RecencyAware_NullTimestampNeutral_And_A0ToA3FormulasPreserved` — **PASS**
  - `BatchB_03_AdminGetRecommendations_AndHistory_UseLeadershipEffectiveRole` — **PASS**
- Toàn bộ regression suite: **77 / 77 PASS** (`0 FAIL, 0 SKIPPED`), Backend & Frontend build PASS.

#### Rủi ro còn lại của Batch B
- Hiện tại `hasActiveExperimentSession` ở Frontend được đồng bộ khi tải trang / đổi `dashboardMode`; việc khóa cưỡng bức thuật toán `A3` ở tầng server theo cột `ExperimentSessions.AlgorithmVersion` (và đóng băng hồ sơ `IsProfileFrozen` khi chuyển `LEARNING → EVALUATION`) thuộc phạm vi **Batch C (Đợt 2)** có migration.

---

### BATCH F: `D2` Explanation / No Explanation Backend Enforcement (Không Migration)

#### Nguyên nhân gốc đã xử lý
Theo báo cáo Phase 4.2A (`PHASE-4.2A-EXPERIMENT-CONTROL-AUDIT.md`), trước Phase 4.2B:
- `ShowExplanations = false` chỉ ẩn phần tử DOM ở `RecommendationCard.tsx`, nhưng `GET /api/recommendations` và `GET /api/recommendations/history` vẫn trả nguyên chuỗi `reason` trong JSON response.
- `POST /api/recommendation-feedbacks` (P7.1 đánh giá lời giải thích) vẫn cho phép gửi đánh giá ngay cả khi phiên thực nghiệm đang tắt lời giải thích (`ShowExplanations = false`).

#### File và Method đã sửa
1. `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs`
   - Thêm helper `ResolveShowExplanationsForUserAsync(Guid userId, CancellationToken ct)` truy vấn phiên `IN_PROGRESS` gần nhất của user từ `ExperimentSessions` (mặc định `true` ngoài phiên thực nghiệm để bảo toàn Dashboard chuẩn).
   - `GetRecommendations`: Giữ nguyên 100% thứ tự xếp hạng, điểm `score`, `roleScore`, `implicitScore`, `explicitScore` và dữ liệu gợi ý; bổ sung trường `showExplanations` trong response và trả `reason = null` khi `showExplanations == false`.
   - `GetRecommendationHistory`: Ẩn `reason = null` tương tự khi phiên đang hoạt động có `ShowExplanations == false`.
2. `backend/AdaptiveDashboard.Backend/Controllers/RecommendationFeedbacksController.cs`
   - `SubmitExplanationFeedback`: Từ chối bằng `HTTP 409 Conflict` nếu phiên được truyền qua `sessionId` hoặc phiên `IN_PROGRESS` hiện hành của user có `ShowExplanations == false`.
3. `frontend/src/api/types/dtos.ts`
   - Cập nhật `RecommendationItemDto.reason: string | null` và thêm `showExplanations?: boolean` trên `GetRecommendationsResponseDto`.
4. `frontend/src/components/widgets/RecommendationCard.tsx`
   - Lưu `apiShowExplanations` từ phản hồi `GET /api/recommendations`, chỉ render khối lời giải thích và P7.1 evaluation khi `showExplanations && apiShowExplanations && Boolean(item.reason && item.reason.trim())`, và xử lý an toàn `rec.reason ?? ''`.

#### Kiểm thử đã chạy & Kết quả
- Test mới trong `backend/AdaptiveDashboard.Tests/Phase42Wave1Tests.cs`:
  - `BatchF_01_ShowExplanationsOff_MasksReasonInApi_PreservesIdenticalRanking_AndBlocksP71Feedback` — **PASS**
  - `BatchF_02_ShowExplanationsOn_ReturnsFullReason_AndAllowsP71Feedback` — **PASS**
- Toàn bộ regression suite: **79 / 79 PASS** (`0 FAIL, 0 SKIPPED`), Backend & Frontend build PASS.

#### Rủi ro còn lại & Phạm vi chuyển sang Đợt 2 (DEC-05)
- Theo **DEC-05**, người dùng đã chốt thiết kế **within-subjects (`D2-OFF` và `D2-ON` trong cùng người tham gia, cân bằng thứ tự ON/OFF với bộ tác vụ tương đương)**. Vì **DEC-06** cấm thực hiện migration database trong Đợt 1, Batch F ở Đợt 1 mới chỉ hoàn thiện lớp cưỡng bức Backend/Frontend dựa trên cột `ExperimentSessions.ShowExplanations` hiện có (không đổi schema).
- Phần mở rộng schema để lưu trạng thái 2 pha con `D2_OFF` / `D2_ON`, thứ tự counterbalance ON/OFF và tách kết quả/khảo sát riêng giữa `D2-OFF` và `D2-ON` sẽ được thiết kế và triển khai trong **Đợt 2 (Batch C/D)** sau khi người dùng nghiệm thu Đợt 1.

---

## 3. TỔNG HỢP FILE ĐÃ SỬA / TẠO MỚI TRONG ĐỢT 1

| File | Loại thay đổi | Batch |
|---|---|---|
| `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs` | Sửa (`GetLayout`, `SaveLayout`, `UndoLayout`, `ResetLayout`) | A |
| `backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs` | Sửa (`FeedbackRequest`, `SubmitFeedback`) | A |
| `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs` | Sửa (`IsMetaUiAction`, `LogEvent`, `LogBatch`, `UpdatePreferenceScoreAsync`) | B |
| `backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs` | Sửa (`ComputeRankedWidgets` – `RECENCY_AWARE` null timestamp) | B |
| `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs` | Sửa (`effectiveRoleId` cho `ADMIN`, `ResolveShowExplanationsForUserAsync`, `GetRecommendations`, `GetRecommendationHistory`) | B, F |
| `backend/AdaptiveDashboard.Backend/Controllers/RecommendationFeedbacksController.cs` | Sửa (`SubmitExplanationFeedback` chặn `409` khi `ShowExplanations == false`) | F |
| `frontend/src/components/grid/DashboardGrid.tsx` | Sửa (`isEditable`, banner `D1`, toolbar `D2`-only, `Like/Dislike` `D2`-only, `RecommendationCard` `D2`-only) | A |
| `frontend/src/components/widgets/RecommendationCard.tsx` | Sửa (guard `D2`, `isMetaAction`, khóa dropdown `A3` khi đang thực nghiệm, xử lý `reason: null` & `apiShowExplanations`) | A, B, F |
| `frontend/src/context/DashboardContext.tsx` | Sửa (khóa `D0`/`D1`, `hasActiveExperimentSession`, gắn `isMetaAction: true`) | A, B |
| `frontend/src/api/types/dtos.ts` | Sửa (`reason: string | null`, `showExplanations?: boolean`) | F |
| `backend/AdaptiveDashboard.Tests/Phase42Wave1Tests.cs` | **Mới** (8 automated tests phủ trọn Batch A, B, F) | A, B, F |
| `docs/research/phase-4.2-audit/PHASE-4.2B-WAVE1-IMPLEMENTATION-REPORT.md` | **Mới** (báo cáo nghiệm thu Đợt 1) | Báo cáo |

---

## 4. XÁC NHẬN TUÂN THỦ RÀNG BUỘC AN TOÀN

- [x] Thực hiện tuần tự **Batch A → Batch B → Batch F**, build và chạy regression test sau mỗi Batch.
- [x] **KHÔNG** triển khai Batch C, D, E hoặc G trong Đợt 1.
- [x] **KHÔNG** tạo hoặc chạy bất kỳ migration nào; **KHÔNG** thay đổi schema PostgreSQL.
- [x] **KHÔNG** kết nối hay thay đổi live database `adaptive_dashboard_db`.
- [x] **KHÔNG** thực hiện `git commit`, `push`, `reset`, `checkout`, `stash`, hay tạo `tag`; bảo toàn toàn bộ thay đổi chưa commit từ trước.
- [x] **KHÔNG** thêm thư viện frontend, không thay đổi thiết kế giao diện (`Header`, `Sidebar`, 15 widgets `W01–W15`, chu trình `Preview → Accept → Save → Undo` và `Drag/Pin/Hide/Like/Dislike` trên `D2` giữ nguyên).
- [x] **DỪNG** chờ người dùng nghiệm thu Đợt 1 (và trình bảng mô tả 4/4/4 tasks + đáp án chuẩn + tương đương theo DEC-03) trước khi triển khai Đợt 2 (Batches C, D, E, G).
