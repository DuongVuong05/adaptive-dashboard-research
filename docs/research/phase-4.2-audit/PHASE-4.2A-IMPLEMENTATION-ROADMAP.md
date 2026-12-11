# PHASE 4.2A – IMPLEMENTATION ROADMAP (7 BATCHES: BATCH A → BATCH G)

**Dự án:** Adaptive Dashboard Research  
**Trạng thái:** **`PROPOSED ROADMAP – PENDING USER APPROVAL`** *(KHÔNG tự triển khai trong Phase 4.2A).*  
**Nguyên tắc:** Chia nhỏ thành 7 batch độc lập có thứ tự phụ thuộc rõ ràng, ưu tiên cô lập `D0/D1/D2` và làm sạch tín hiệu thuật toán trước, rồi mới tới thay đổi schema & kiểm soát thực nghiệm server-side. Mọi migration chỉ áp dụng lên DB test cô lập (`adaptive_dashboard_test_isolated`) trước — tuyệt đối không đụng live DB khi chưa có lệnh riêng.

---

## BATCH A: `D0 / D1 / D2` Isolation (Cô lập 3 điều kiện giao diện)

- **File cần sửa:**
  - `frontend/src/components/grid/DashboardGrid.tsx`
  - `frontend/src/components/widgets/RecommendationCard.tsx`
  - `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs` *(nếu chốt khóa `SaveLayout` trên `D1`)*
- **Method / Vị trí cần sửa:**
  - `DashboardGrid.tsx:69` (`isEditable`), `764–813` (`Like`/`Dislike` visibility), `877` (`RecommendationCard` render condition)
  - `RecommendationCard.tsx:61-95` (`fetchRecommendationsAndFeedbacks` guard `dashboardMode === 'D2'`)
  - `DashboardController.cs:274-375, 460-463` (`GetLayout` & `SaveLayout` lock flag cho `D1` nếu được phê duyệt)
- **Frontend hay Backend:** Chủ yếu Frontend + Backend nhẹ (nếu khóa `D1` ở server).
- **Database schema change:** **KHÔNG.**
- **Migration:** **KHÔNG.**
- **Test cần bổ sung:** Backend integration test kiểm tra `D0`/`D1`/`D2` layout contract; Frontend build (`tsc -b && vite build`); Browser dry-run xác nhận `D0` không có `Like`/`Dislike` & `RecommendationCard`, `D1` không có `RecommendationCard` & 0 request `/api/recommendations`, `D2` đủ mọi tính năng.
- **Acceptance criteria:**
  1. Trên `D0`: cố định `Widget.Code ASC`, khóa kéo-thả, ẩn `RecommendationCard`, ẩn `Like`/`Dislike`, 0 gọi `/api/recommendations`.
  2. Trên `D1`: sắp xếp `RolePriorityOrder ASC`, ẩn `RecommendationCard`, ẩn `Like`/`Dislike`, 0 gọi `/api/recommendations`.
  3. Trên `D2`: giữ nguyên 100% `RecommendationCard`, `Preview → Accept → Save → Undo`, `Drag/Pin/Hide/Like/Dislike`.
- **Rủi ro:** Nếu có test cũ gọi `SaveLayout(mode="D1")`, cần kiểm tra trước khi khóa `SaveLayout` ở `D1` (cần người dùng chốt `D1` có cho phép chỉnh sửa thủ công hay không).

---

## BATCH B: `A0 / A1 / A2 / A3` Ranking Integration & Signal Hygiene

- **File cần sửa:**
  - `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs`
  - `backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs`
  - `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs`
  - `frontend/src/context/DashboardContext.tsx`
  - `frontend/src/components/widgets/RecommendationCard.tsx`
- **Method / Vị trí cần sửa:**
  - `InteractionsController.UpdatePreferenceScoreAsync:656-728` (bỏ qua cập nhật `ImplicitScore` cho meta-actions đánh giá `PREVIEW_*`, `ACCEPT_*`, `REJECT_*`, `CANCEL_*`, `EVALUATE_EXPLANATION_*`, `EXPERIMENT_TASK_*`)
  - `RecommendationEngineService.ComputeRankedWidgets:240-254` (`RECENCY_AWARE` sửa `decayFactor` khi `LastInteractedAt == null` → `1.0`)
  - `RecommendationsController.GetRecommendations:99-106` & `GetRecommendationHistory:145` (đồng bộ `effectiveRoleId` cho `ADMIN`)
  - `DashboardContext.tsx:621-675` & `RecommendationCard.tsx:110, 171` (gắn `isMetaAction: true` cho meta-events; khóa dropdown thuật toán trong phiên thực nghiệm `IN_PROGRESS`)
- **Frontend hay Backend:** Cả Backend và Frontend.
- **Database schema change:** **KHÔNG.**
- **Migration:** **KHÔNG.**
- **Test cần bổ sung:** Unit + Integration test xác nhận `Reject`/`Preview`/`P7.1` không tăng `ImplicitScore`; test `RECENCY_AWARE` với `LastInteractedAt == null`; test `ADMIN` gọi `GET /api/recommendations`; test bảo toàn công thức `A0`, `A1`, `A2`, `A3 = 0.4R+0.4I+0.2E`, `POPULARITY`, `RECENCY_AWARE`.
- **Acceptance criteria:** 0 nhiễu `ImplicitScore` từ thao tác đánh giá; 6 thuật toán `A0–A3`, `POPULARITY`, `RECENCY_AWARE` vượt qua toàn bộ unit/integration tests; công thức `A3` giữ nguyên tuyệt đối.
- **Rủi ro:** Thấp — không đổi schema hay API contract công khai.

---

## BATCH C: Server-side Experiment Control (Latin Square, Phase & D2 2-Phase Gate)

- **File cần sửa:**
  - `backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs`
  - `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`
  - `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs` *(tôn trọng cờ khóa profile khi `D2Stage == EVALUATION`)*
  - `frontend/src/components/modals/ExperimentModal.tsx`
  - `frontend/src/api/types/dtos.ts`, `frontend/src/api/services/experimentService.ts`
- **Method / Vị trí cần sửa:**
  - `ExperimentsController.StartSession:238-287` (tự động gán vòng xoay Latin Square cân bằng theo `RoleId` cho thí sinh thường; khóa `ExperimentPhase` theo cấu hình chiến dịch; lưu `AlgorithmVersion`)
  - `ExperimentsController.SubmitResult` & `SubmitPostExperimentSurvey` (ràng buộc thứ tự condition theo `ConditionOrder` nếu được duyệt; tách `SatisfactionScore` khỏi `computedTrust` tại dòng 997 theo `DEC-01`)
  - Endpoint mới (hoặc action trong `ExperimentsController`): chuyển `D2Stage` từ `LEARNING` → `EVALUATION` (khóa `UserPreferences`)
  - `ExperimentModal.tsx:157-164, 284-299, 371-412` (hiển thị cấu hình server cấp phát, ẩn override cho thí sinh thường)
- **Frontend hay Backend:** Cả Backend và Frontend.
- **Database schema change:** **CÓ (additive)** — thêm cột trên `ExperimentSessions`: `AlgorithmVersion` (`varchar(50)`, default `'A3-HYBRID_WEIGHTED'`), `D2Stage` (`varchar(20)`, default `'LEARNING'`), `IsProfileFrozen` (`boolean`, default `false`).
- **Migration:** **CÓ** — 01 script SQL thủ công `002_Phase42_ExperimentControl_Up.sql` + `_Down.sql` (chỉ chạy trên isolated test DB trong Phase 4.2B; không chạy lên live DB).
- **Test cần bổ sung:** Integration test xác nhận 6 phiên liên tiếp cùng role được gán cân bằng Latin Square; thí sinh không thể giả mạo `ExperimentPhase`/`ConditionOrder`; khi `IsProfileFrozen = true` trong `D2` Evaluation Phase, tương tác không làm đổi `UserPreferences`; `SatisfactionScore` không bị copy từ `TrustScore`.
- **Acceptance criteria:** Server kiểm soát 100% việc phân bổ điều kiện & pha thực nghiệm; tách bạch `LEARNING` vs `EVALUATION` trên `D2`.
- **Rủi ro:** Trung bình — cần đảm bảo các test Phase 2 cũ (`Phase2GroupATests`, `ExperimentEvaluationP7Tests`) vẫn tương thích (ví dụ cho phép vai trò `LEADERSHIP`/`ADMIN` hoặc cờ cấu hình chỉ định thứ tự khi cần kiểm thử cụ thể).

---

## BATCH D: `CorrectAnswer`, Task Balance (`4/4/4`) & Server-side Task Validation

- **File cần sửa:**
  - `backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs`
  - `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`
  - `backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs`
  - `frontend/src/components/modals/ExperimentModal.tsx`
  - `frontend/src/api/types/dtos.ts`, `frontend/src/api/services/experimentService.ts`
- **Method / Vị trí cần sửa:**
  - `ExperimentTask` (thêm `CorrectAnswer`, `AnswerValidationType`), `ExperimentResult` (thêm `SubmittedAnswer`, `StartedAt`)
  - `ExperimentsController.GetTasks:291-315` (tuyệt đối KHÔNG trả `CorrectAnswer` về client)
  - `ExperimentsController.SubmitResult:318-486` (tự đối chiếu `SubmittedAnswer` với `CorrectAnswer` để tính `IsSuccessful` ở server; trả `409` nếu task đã `IsCompleted = true` thay vì ghi đè)
  - `AcademicP2Seeder.cs:279-389, 735-744` (seed đủ 4 task/vai trò `LEA-T1..T4`, `T1..T4`, `STU-T1..T4` + dữ liệu SV nguy cơ cho `W08`/`T3`)
  - `ExperimentModal.tsx:414-460` (ô nhập/chọn đáp án `submittedAnswer`, bỏ hardcode `isSuccessful: true`)
- **Frontend hay Backend:** Cả Backend và Frontend.
- **Database schema change:** **CÓ (additive)** — thêm cột nullable `CorrectAnswer`, `AnswerValidationType` trên `ExperimentTasks`; thêm cột nullable `SubmittedAnswer`, `StartedAt` trên `ExperimentResults`.
- **Migration:** **CÓ** — 01 script SQL thủ công `003_Phase42_TaskValidation_Up.sql` + `_Down.sql`.
- **Test cần bổ sung:** Unit test chuẩn hóa/so khớp đáp án (chuỗi tiếng Việt, hoa/thường, số thập phân); Integration test chứng minh client gửi đáp án sai kèm `isSuccessful: true` vẫn bị server ghi `IsSuccessful = false`; test `GET /api/experiments/tasks` không lộ `CorrectAnswer`; test nộp trùng trả `409`.
- **Acceptance criteria:** Server tự quyết định 100% `IsSuccessful`; cả 3 vai trò có đủ tác vụ có đáp án khách quan; không thể ghi đè kết quả đã hoàn thành.
- **Rủi ro:** Cao nếu nội dung 12 câu hỏi và đáp án chuẩn chưa được GVHD duyệt trước (`DEC-02`) — **bắt buộc chốt đáp án chuẩn trước khi seed**.

---

## BATCH E: Interaction–Session Linkage & Clean Telemetry

- **File cần sửa:**
  - `backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs`
  - `backend/AdaptiveDashboard.Backend/Entities/LayoutAndRecommendationEntities.cs` *(tùy chọn gắn `ExperimentSessionId` lên `Recommendations`)*
  - `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs`
  - `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` (`GetMetrics` lọc `phase` triệt để + xuất cột `ConditionSequenceIndex` trên CSV `results`)
  - `frontend/src/context/DashboardContext.tsx`, `frontend/src/api/types/dtos.ts`
- **Method / Vị trí cần sửa:**
  - `UserInteraction` (thêm nullable `ExperimentSessionId`, `ExperimentTaskId`)
  - `InteractionsController.LogEvent:105-206` & `LogBatch:209-330` (server tự tra phiên `IN_PROGRESS` active của `userId` để gán `ExperimentSessionId`, xác thực quyền sở hữu; bảo toàn dedup)
  - `ExperimentsController.GetMetrics:1676-1748` (lọc `recommendationStats` & `interactionStats` theo `phase`; thêm cột `ConditionSequenceIndex` vào CSV `results`)
  - `DashboardContext.tsx:240-291` (gửi kèm `experimentTaskId` đang chạy)
- **Frontend hay Backend:** Cả Backend và Frontend.
- **Database schema change:** **CÓ (additive)** — thêm `ExperimentSessionId` (FK nullable), `ExperimentTaskId` (FK nullable) + partial unique index `(UserId, SessionId, ClientSequence) WHERE ClientSequence IS NOT NULL` trên `UserInteractions`.
- **Migration:** **CÓ** — 01 script SQL thủ công `004_Phase42_InteractionSessionLinkage_Up.sql` + `_Down.sql`.
- **Test cần bổ sung:** Integration test xác nhận tương tác trong phiên thực nghiệm gắn đúng `ExperimentSessionId` & `ExperimentTaskId`; test dedup song song không tạo duplicate; test M10 `?phase=PILOT` tách sạch 100% số liệu khỏi `MAIN`; test CSV `results` có cột `ConditionSequenceIndex`.
- **Acceptance criteria:** Truy xuất được trọn chuỗi `Participant → Session → Condition → Task → Interaction`; M10 lọc `phase` chính xác 100%; CSV mở chuẩn Excel.
- **Rủi ro:** Trung bình — cần đảm bảo tương tác ngoài phiên thực nghiệm (dashboard thường) vẫn hoạt động bình thường với `ExperimentSessionId = null`.

---

## BATCH F: `D2` Explanation / No Explanation Backend Enforcement

- **File cần sửa:**
  - `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs`
  - `backend/AdaptiveDashboard.Backend/Controllers/RecommendationFeedbacksController.cs`
  - `frontend/src/components/widgets/RecommendationCard.tsx`
- **Method / Vị trí cần sửa:**
  - `RecommendationsController.GetRecommendations:85-137` (kiểm tra phiên `IN_PROGRESS` của user: nếu `ShowExplanations == false`, trả `reason = null` và `showExplanations = false` trong response)
  - `RecommendationFeedbacksController` (`SubmitExplanationFeedback` — từ chối `409`/`400` nếu phiên active có `ShowExplanations == false`)
  - `RecommendationCard.tsx:356-370` (hiển thị an toàn khi `item.reason` là `null`/`""`)
- **Frontend hay Backend:** Chủ yếu Backend + guard nhẹ Frontend.
- **Database schema change:** **KHÔNG** *(trừ khi GVHD chọn within-subject ON/OFF trong cùng phiên ở `DEC-04` — khi đó cần bổ sung sub-condition `D2_OFF`/`D2_ON` trong Batch C)*.
- **Migration:** **KHÔNG** *(với between-subjects hiện hành)*.
- **Test cần bổ sung:** Integration test xác nhận phiên `ShowExplanations = false` nhận `reason == null` từ `GET /api/recommendations` và nhận `400`/`409` khi cố gọi P7.1 explanation feedback; phiên `ShowExplanations = true` hoạt động đầy đủ.
- **Acceptance criteria:** Hai điều kiện `ON` và `OFF` tách sạch từ tầng Backend API xuống UI, giữ nguyên 100% ranking `A3` và thẻ khuyến nghị.
- **Rủi ro:** Thấp — không phá vỡ Dashboard thông thường ngoài phiên thực nghiệm (mặc định `ShowExplanations = true`).

---

## BATCH G: Regression Tests & End-to-End Verification

- **File cần sửa / tạo mới:**
  - `backend/AdaptiveDashboard.Tests/Phase42ExperimentControlTests.cs` *(mới)*
  - Cập nhật các assertion cũ trong `Phase2GroupATests.cs` nếu có xung đột do thay đổi số task `4/4/4` hoặc `409` duplicate task
  - Script browser CDP trên profile cô lập `C:\Temp\ChromePilotTest`
- **Method / Phạm vi:** Toàn bộ backend unit + integration tests (`71+` tests cũ + bộ test Phase 4.2 mới) trên `adaptive_dashboard_test_isolated` (`127.0.0.1:5443`), Frontend build (`tsc -b && vite build`), Browser E2E dry-run đủ 3 vai trò (`D0`, `D1`, `D2` Learning→Evaluation, `ShowExplanations` ON/OFF, `CorrectAnswer`, reload, `409`, `COMPLETED`) và M10 Excel CSV verification.
- **Frontend hay Backend:** Tests + E2E verification.
- **Database schema change:** **KHÔNG.**
- **Migration:** **KHÔNG** (chỉ kiểm chứng toàn bộ chuỗi `000`→`004` trên test DB cô lập; **KHÔNG** chạm live DB).
- **Test cần bổ sung:** End-to-end test phủ đủ 7 batch (0 FAIL, 0 SKIPPED trên test DB cô lập).
- **Acceptance criteria:** `100%` automated tests PASS; `0` JS console errors; `0` API errors ngoài ý muốn; M10 CSV mở chuẩn Excel; live DB hoàn toàn nguyên vẹn.
- **Rủi ro:** Thời gian chạy E2E & cần dọn dữ liệu test sạch trước khi bàn giao.
