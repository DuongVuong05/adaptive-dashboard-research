# PHASE 2 – GROUP B/C: EXPERIMENT MODAL READ-ONLY AUDIT

**Dự án:** Adaptive Dashboard Research  
**Phạm vi:** Audit toàn bộ luồng thực nghiệm trên `ExperimentModal.tsx`, `experimentService.ts`, `dtos.ts`, `apiClient`, `DashboardContext.tsx`, `DashboardGrid.tsx` và đối chiếu chính xác với Backend `ExperimentsController.cs`.  
**Chế độ:** **READ-ONLY** — 0 file bị chỉnh sửa, bảo toàn nguyên vẹn 60/60 PASS của Group A.

---

## 1. BẢNG ĐÁNH GIÁ PASS / PARTIAL / FAIL (12 CHỨC NĂNG)

| # | Chức năng kiểm tra | Kết quả | File / Vị trí liên quan | Hiện trạng thực tế |
|---|---|---|---|---|
| 1 | Chọn và hiển thị điều kiện `D0/D1/D2` | **PARTIAL** | `ExperimentModal.tsx:513-526`, `DashboardContext.tsx:30-31` | Chỉ hiển thị badge `dashboardMode` hiện tại; chưa có bộ chuyển điều kiện `D0/D1/D2` ngay trong modal (dù `DashboardContext` đã cung cấp `setDashboardMode`). |
| 2 | Theo dõi tiến độ task của từng điều kiện | **FAIL** | `ExperimentModal.tsx:140, 336-339, 547` | State `completedTasks` chỉ lưu theo `taskCode` (không tách theo `D0/D1/D2`); mẫu số tab hiển thị `completedTaskCount / tasks.length` (sai với within-subject 3 điều kiện phải là `tasks.length × 3` hoặc tách theo từng condition). |
| 3 | Theo dõi survey đã gửi của từng điều kiện | **FAIL** | `dtos.ts:612-625`, `ExperimentModal.tsx:199, 567` | `MySurveyStatusDto` thiếu `submittedConditions`, `remainingConditions`, `submittedSurveyCount`, `allConditionsSubmitted`; UI khóa luôn form khảo sát ngay sau khi nộp 1 condition đầu tiên vì dựa vào boolean đơn `hasSubmittedSurvey`. |
| 4 | Gửi survey với đúng `EvaluatedCondition` | **PARTIAL** | `ExperimentModal.tsx:366-372` | Có gửi `evaluatedCondition: dashboardMode`, nhưng do lỗi #3 (khóa form sau lần nộp đầu) nên người tham gia không thể nộp tiếp khảo sát cho 2 điều kiện còn lại trong cùng một phiên. |
| 5 | Gọi API `/complete` | **FAIL** | `experimentService.ts:17-99`, `ExperimentModal.tsx` | Chưa có hàm `completeSession(sessionId)` trong `experimentService.ts` và chưa có nút/luồng gọi `POST /api/experiments/sessions/{sessionId}/complete`. |
| 6 | Xử lý HTTP `409` khi thiếu task hoặc survey | **FAIL** | `client.ts:14-24, 101-125`, `ExperimentModal.tsx:394-396` | `ApiError` trong `client.ts` đã giữ nguyên `statusCode` và `details` (`missingTasks`, `missingSurveyConditions`), nhưng `ExperimentModal.tsx` chưa đọc `err.details` để liệt kê chi tiết task/khảo sát còn thiếu khi gặp `409 Conflict`. |
| 7 | Khôi phục tiến độ khi reload trang | **FAIL** | `ExperimentModal.tsx:140, 183-219`, `ExperimentsController.cs:1278-1375` | `completedTasks` chỉ nằm trong local React state nên **mất hoàn toàn khi reload trang**. Phía Backend `GetMySurveyStatus` mới chỉ trả `completedTaskCount` (số tổng), chưa trả danh sách chi tiết từng `(taskCode, dashboardCondition)` đã hoàn thành. |
| 8 | Đồng bộ trạng thái Frontend với Backend | **PARTIAL** | `experimentService.ts:40-58`, `ExperimentModal.tsx:401-423` | Đã refresh `getMySurveyStatus()` sau `completeTask`/`submitSurvey`, nhưng `getMySurveyStatus` & `getSessionSurvey` chưa truyền `?condition=`; ngoài ra `handleExportCsv` (L404) dùng nhầm `localStorage.getItem('adaptive_auth_token')` (token thực tế nằm in-memory, đã có sẵn `experimentService.downloadMetricsCsv`). |
| 9 | `ShowExplanations` (RQ4) | **FAIL** | `experimentService.ts:28`, `ExperimentModal.tsx`, `DashboardGrid.tsx:877-888` | Backend & `experimentService.startSession` đã hỗ trợ `showExplanations`, nhưng `ExperimentModal.tsx` chưa có UI chọn/hiển thị `showExplanations` khi tạo phiên. |
| 10 | `ExperimentPhase` (`PILOT`/`MAIN`) | **FAIL** | `experimentService.ts:27`, `ExperimentModal.tsx:285-302` | Backend & `experimentService.startSession` đã hỗ trợ `experimentPhase`, nhưng `ExperimentModal.tsx` chưa có bộ chọn `PILOT`/`MAIN` khi khởi tạo phiên mới và chưa hiển thị badge phase. |
| 11 | `ConditionSequenceIndex` & thứ tự điều kiện (`ConditionOrder`) | **FAIL** | `ExperimentsController.cs:263, 399`, `ExperimentModal.tsx` | Backend lưu `ConditionOrder` (mặc định `"D0->D1->D2"`) nhưng `GetMySurveyStatus` chưa trả `conditionOrder`; `SubmitResult:399` gán `ConditionSequenceIndex` cố định `D0=1, D1=2, D2=3`; Frontend chưa có UI chọn/hiển thị `conditionOrder`. |
| 12 | Xử lý `ABORTED`, `COMPLETED` và `IN_PROGRESS` | **PARTIAL** | `ExperimentModal.tsx:1291-1292` | Footer chỉ in text `sessionStatus`; UI chưa khóa form/tác vụ khi `ABORTED` hoặc `COMPLETED` và chưa hiển thị cảnh báo/banner trạng thái vòng đời rõ ràng. |

---

## 2. ĐỐI CHIẾU API CONTRACT THỰC TẾ (BACKEND VS FRONTEND)

| Endpoint Backend (`ExperimentsController.cs`) | Contract Backend thực tế | Độ khớp Frontend hiện tại |
|---|---|---|
| `POST /api/experiments/sessions` (L237) | Nhận `{ participantCode, initialCondition, conditionOrder, experimentPhase, showExplanations }`. Trả `{ sessionId, participantCode, assignedMode, conditionOrder, experimentPhase, showExplanations, status, startedAt, isCompleted }`. | `experimentService.startSession` đã hỗ trợ options, nhưng `ExperimentModal.tsx:207, 290` chưa truyền `options`. |
| `GET /api/experiments/tasks` (L290) | Trả mảng `{ id, taskCode, title, instruction, targetWidgetCode, targetWidgetName, expectedDurationSeconds, difficultyLevel }` theo `RoleId` & `IsActive`. | **Khớp 100%.** |
| `POST /api/experiments/results` (L318) | Nhận `{ sessionId, taskCode, dashboardCondition, durationMs, clickCount, isCompleted, isSuccessful }`. Trả `{ success, resultId, sessionId, taskCode, dashboardCondition, durationMs, isCompleted, isSuccessful, sessionStatus, allTasksCompleted, allConditionsSubmitted }`. Trả `409` nếu `ABORTED`. | `completeTask` đang trả `Promise<any>` và bỏ qua `sessionStatus`, `allTasksCompleted`. |
| `POST /api/experiments/sessions/{sessionId}/survey` (L705) | Nhận `{ evaluatedCondition, sus, nasaTlx, trust, generalComment }`. Trả thêm `submittedConditions`, `remainingConditions`, `submittedSurveyCount`, `allConditionsSubmitted`, `allTasksCompleted`, `missingTasks`. Trả `409` nếu trùng condition hoặc `ABORTED`. | `SubmitExperimentSurveyResponseDto` chưa khai báo các trường mở rộng của Group A. |
| `GET /api/experiments/sessions/{sessionId}/survey?condition=D0\|D1\|D2` (L1150) | Hỗ trợ `?condition=`, trả survey tương ứng + `submittedConditions` + `surveys[]`. | `experimentService.getSessionSurvey(sessionId)` chưa nhận tham số `condition?`, DTO chưa khai báo `submittedConditions`, `surveys[]`. |
| `GET /api/experiments/sessions/me/survey-status?condition=D0\|D1\|D2` (L1278) | Trả `hasSession`, `sessionId`, `participantCode`, `currentCondition`, `experimentPhase`, `showExplanations`, `sessionStatus`, `completedTaskCount`, `explanationFeedbackCount`, `hasSubmittedSurvey`, `submittedConditions`, `remainingConditions`, `submittedSurveyCount`, `allConditionsSubmitted`, `susScore`, `nasaTlxScore`, `trustScore`, `submittedAt`. **Thiếu `conditionOrder`, `completedTaskResults[]`, `allTasksCompleted`, `missingTasks`.** | `experimentService.getMySurveyStatus()` chưa nhận `condition?`; `MySurveyStatusDto` thiếu toàn bộ trường Group A mới. |
| `POST /api/experiments/sessions/{sessionId}/complete` (L948) | Trả `200 OK` (`status: COMPLETED`, `completedAt`, ...) hoặc `409 Conflict` kèm `{ message, sessionStatus, hasRequiredTasks, allTasksCompleted, allConditionsSubmitted, missingTasks, missingSurveyConditions, submittedConditions }`. | **Chưa tích hợp** vào `experimentService.ts` và `ExperimentModal.tsx`. |

---

## 3. NHỮNG PHẦN ĐÃ HOÀN THIỆN & BẢO TOÀN GIAO DIỆN

- **Đã hoàn thiện:**
  - Giao diện 10 câu SUS (tính live preview đúng công thức John Brooke), 6 chiều Raw NASA-TLX, 5 câu Trust Score, bước xác nhận trước khi gửi, bộ đếm thời gian tác vụ (`elapsedMs`, `clickCount`) và log tương tác trong `ExperimentModal.tsx`.
  - Lớp `ApiError` trong `frontend/src/api/client.ts` đã bảo toàn `statusCode` và `details` JSON cho HTTP `409`.
  - Toàn bộ Header, Sidebar, Dashboard, 15 Widgets `W01–W15`, `RecommendationCard`, luồng `Preview → Accept → Save → Undo` và Drag/Pin/Hide/Like/Dislike **không cần chỉnh sửa** (bảo toàn 100%).

---

## 4. DANH SÁCH THAY ĐỔI TỐI THIỂU CẦN TRIỂN KHAI (GROUP B/C)

1. **Backend (1 bổ sung nhỏ, 100% additive, không ảnh hưởng Group A):**
   - Trong `ExperimentsController.GetMySurveyStatus`: bổ sung `.ThenInclude(r => r.ExperimentTask)` trên `Results` và trả thêm 4 trường additive: `conditionOrder`, `completedTaskResults` (`[{ taskCode, dashboardCondition, durationMs, isCompleted, isSuccessful }]`), `allTasksCompleted`, `missingTasks`.
2. **Frontend API & Types (`dtos.ts`, `experimentService.ts`):**
   - Cập nhật `MySurveyStatusDto`, `SubmitExperimentSurveyResponseDto`, `ExperimentSurveyDetailDto` và thêm `CompleteExperimentSessionResponseDto`, `ExperimentConflictDetailsDto`.
   - Cập nhật `getMySurveyStatus(condition?)`, `getSessionSurvey(sessionId, condition?)`, và thêm `completeSession(sessionId)`.
3. **Frontend `ExperimentModal.tsx` (chỉ trong modal, không đụng Dashboard/Widgets):**
   - Cho phép chọn/chuyển điều kiện `D0/D1/D2` (đồng bộ `setDashboardMode`), chọn `ExperimentPhase` (`PILOT`/`MAIN`), `ConditionOrder` (`D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`), và `ShowExplanations` khi tạo phiên mới.
   - Hiển thị ma trận tiến độ `Task × {D0, D1, D2}` và trạng thái 3 khảo sát `D0`, `D1`, `D2` khôi phục trực tiếp từ `completedTaskResults` & `submittedConditions` khi reload trang.
   - Mở khóa nộp riêng từng khảo sát `D0`, `D1`, `D2` theo điều kiện đang chọn (chỉ khóa condition nào đã có trong `submittedConditions`, xem lại chi tiết qua `getSessionSurvey(sessionId, selectedCondition)`).
   - Bổ sung nút **"Hoàn tất phiên thực nghiệm"** gọi `completeSession(sessionId)`, xử lý `ApiError` HTTP `409` hiển thị rõ danh sách `missingTasks` và `missingSurveyConditions`.
   - Xử lý rõ trạng thái `IN_PROGRESS` / `COMPLETED` / `ABORTED` (khóa chỉnh sửa khi `ABORTED` hoặc `COMPLETED`) và thay `handleExportCsv` cũ bằng `experimentService.downloadMetricsCsv('results')`.

---

## 5. TEST CASES CẦN BỔ SUNG & TIÊU CHÍ NGHIỆM THU GROUP B/C

- **Test cases bổ sung:**
  - Backend (Unit/Integration trên isolated DB): xác nhận `GetMySurveyStatus` trả đúng `conditionOrder`, `completedTaskResults[]`, `allTasksCompleted`, `missingTasks` mà vẫn giữ nguyên 60/60 tests hiện tại PASS.
  - Frontend build (`tsc -b && vite build` = `0 Error(s)`).
  - Kịch bản xác minh E2E/Manual trên `ExperimentModal`: (1) Tạo phiên với `PILOT`/`MAIN` + `ConditionOrder` + `ShowExplanations`; (2) Hoàn thành task ở `D0`, reload trang → tiến độ `D0` vẫn còn; (3) Nộp survey `D0` → `D0` khóa, `D1/D2` vẫn mở nộp tiếp; (4) Nhấn `/complete` khi thiếu task/survey → hiển thị rõ `missingTasks`/`missingSurveyConditions` từ `409`; (5) Hoàn thành đủ Mức A + 3 survey → `COMPLETED`.
- **Tiêu chí nghiệm thu:** Backend + Frontend build `0 Error(s)`, toàn bộ **60/60 tests Group A + RBAC + P7 + Unit tests** tiếp tục PASS (0 FAIL, 0 SKIPPED), và không thay đổi bất kỳ widget/layout nào ngoài `ExperimentModal.tsx`.

---

## 6. KẾT LUẬN TRỰC TIẾP (4 CÂU HỎI CHỐT)

1. **`ExperimentModal` hiện hoàn thành bao nhiêu phần?**  
   **Khoảng ~40%** (đã có phần đo thời gian 1 lượt task và form khảo sát SUS/NASA-TLX/Trust 1 điều kiện; chưa có luồng within-subject 3 điều kiện `D0/D1/D2`, khôi phục tiến độ task khi reload, gọi `/complete`, xử lý `409` chi tiết, `PILOT/MAIN`, `ShowExplanations`, `ConditionOrder`).
2. **Còn chính xác bao nhiêu chức năng?**  
   Trong 12 chức năng kiểm toán: **0 PASS, 4 PARTIAL** (#1, #4, #8, #12), và **8 FAIL** (#2, #3, #5, #6, #7, #9, #10, #11) → cần bổ sung/hoàn thiện **12 điểm** gom gọn trong `ExperimentModal.tsx`, `experimentService.ts`, `dtos.ts` và 1 bổ sung additive nhỏ ở `GetMySurveyStatus`.
3. **Có cần sửa Backend không hay chỉ Frontend?**  
   **Cần 1 bổ sung nhỏ (100% additive) ở Backend** tại `ExperimentsController.GetMySurveyStatus` để trả thêm `conditionOrder`, `completedTaskResults[]`, `allTasksCompleted`, `missingTasks` — vì nếu không có `completedTaskResults[]`, Frontend **không thể khôi phục tiến độ từng `(taskCode, condition)` khi reload trang** (chức năng #7). Không cần thay đổi schema DB, migration hay bất kỳ logic nghiệp vụ nào của Group A.
4. **Có thể hoàn thành Group B/C mà không ảnh hưởng Group A không?**  
   **CÓ, 100% an toàn.** Mọi thay đổi chủ yếu ở `frontend/src/components/modals/ExperimentModal.tsx`, `experimentService.ts`, `dtos.ts`, cộng thêm 4 trường additive vào `GetMySurveyStatus` ở Backend — hoàn toàn tương thích ngược và bảo toàn nguyên vẹn **60/60 PASS** của Group A.
