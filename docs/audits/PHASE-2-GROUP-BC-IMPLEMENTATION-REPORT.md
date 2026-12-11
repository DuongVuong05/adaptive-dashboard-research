# BÁO CÁO TRIỂN KHAI PHASE 2 – GROUP B/C (WITHIN-SUBJECT EXPERIMENT MODAL)

**Dự án:** Adaptive Dashboard Research  
**Mục tiêu:** Hoàn thiện quy trình thực nghiệm within-subject (`D0`, `D1`, `D2`) trên `ExperimentModal.tsx` và bổ sung dữ liệu khôi phục tiến độ ở `GetMySurveyStatus`, bảo toàn 100% Group A (60/60 PASS) và toàn bộ giao diện Dashboard hiện có.

---

## 1. DANH SÁCH FILE THAY ĐỔI (ĐÚNG PHẠM VI ĐƯỢC PHÊ DUYỆT)

1. `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` — **chỉ bổ sung response cho `GetMySurveyStatus`** (không sửa `SubmitResult`, `SubmitPostExperimentSurvey`, `CompleteExperimentSession`, `EvaluateSessionCompletionReadiness`, hay transaction `FOR UPDATE`).
2. `frontend/src/api/types/dtos.ts` — bổ sung `CompletedTaskResultDto`, `CompleteExperimentSessionResponseDto`, `ExperimentConflictDetailsDto`, và các trường additive của Group A/B/C vào `MySurveyStatusDto`, `SubmitExperimentSurveyResponseDto`, `ExperimentSurveyDetailDto`.
3. `frontend/src/api/services/experimentService.ts` — cập nhật `getMySurveyStatus(condition?)`, `getSessionSurvey(sessionId, condition?)`, thêm `completeSession(sessionId)`.
4. `frontend/src/components/modals/ExperimentModal.tsx` — hoàn thiện luồng within-subject `D0/D1/D2`, ma trận tiến độ khôi phục từ API, khảo sát tách biệt từng điều kiện, gọi `/complete`, xử lý `409`, chọn `ExperimentPhase`/`ConditionOrder`/`ShowExplanations`, và khóa thao tác theo `ABORTED`/`COMPLETED`.
5. `backend/AdaptiveDashboard.Tests/Phase2GroupATests.cs` — bổ sung `Integration05_GetMySurveyStatus_ReturnsConditionOrder_CompletedTaskResults_MissingTasks_UserIsolation_AndLifecycleStates`.

*(Xác nhận bảo toàn giao diện: **0 thay đổi** ở Header, Sidebar, Dashboard, 15 Widgets `W01–W15`, `RecommendationCard`, `Preview → Accept → Save → Undo`, Drag/Pin/Hide/Like/Dislike; không thêm UI library.)*

---

## 2. API CONTRACT ĐÃ BỔ SUNG (100% ADDITIVE, TƯƠNG THÍCH NGƯỢC)

Tại `GET /api/experiments/sessions/me/survey-status?condition=D0|D1|D2` (`ExperimentsController.GetMySurveyStatus`):
- `conditionOrder`: đọc trực tiếp từ `latestSession.ConditionOrder` (hoặc `null` nếu chưa có phiên — không tự giả định).
- `completedTaskResults[]`: danh sách `{ taskCode, dashboardCondition, isCompleted, isSuccessful, durationMs, recordedAt }` từ `latestSession.Results` (`.Include(s => s.Results).ThenInclude(r => r.ExperimentTask)`), phân biệt rõ bản ghi `isCompleted = true` và `isCompleted = false`.
- `allTasksCompleted`: tính trực tiếp bằng `EvaluateSessionCompletionReadiness` (Mức A).
- `missingTasks[]`: danh sách cặp `"TaskCode:Condition"` còn thiếu hoặc chưa hoàn thành (`IsCompleted = false`).
- Giữ nguyên toàn bộ trường JSON cũ (`hasSession`, `sessionId`, `participantCode`, `currentCondition`, `experimentPhase`, `showExplanations`, `sessionStatus`, `completedTaskCount`, `hasSubmittedSurvey`, `submittedConditions`, `remainingConditions`, ...).

---

## 3. CÁCH XÁC ĐỊNH `ConditionOrder` & CẤU HÌNH NGHIÊN CỨU

- `ExperimentModal.tsx` phân tách rõ hai khái niệm:
  - **Research Phase (`ExperimentPhase`):** `MAIN` | `PILOT` (gửi lên `POST /api/experiments/sessions` khi tạo phiên mới và đọc từ `surveyStatus.experimentPhase`).
  - **Within-Subject Condition (`D0`, `D1`, `D2`) & `ConditionOrder`:** người dùng có thể chọn preset counterbalancing (`D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`) khi khởi tạo phiên mới; khi đã có phiên, thanh chuyển điều kiện (`orderedConditions`) **parse trực tiếp từ `surveyStatus.conditionOrder` của Backend** (`parseConditionOrder`) và đánh số thứ tự `1, 2, 3` theo đúng chuỗi Backend lưu.
  - **`ShowExplanations` (RQ4):** gửi `showExplanations` khi tạo phiên mới và hiển thị trạng thái thực tế từ `surveyStatus.showExplanations`.

---

## 4. CÁCH KHÔI PHỤC TIẾN ĐỘ SAU RELOAD

- Đã loại bỏ hoàn toàn `completedTasks` local React state.
- Khi mở modal hoặc reload trang, `loadExperimentData()` gọi `experimentService.getMySurveyStatus()` và dựng `taskResultMap["${taskCode}:${dashboardCondition}"]` từ `surveyStatus.completedTaskResults`.
- Mỗi tác vụ trong điều kiện đang chọn phân biệt chính xác 3 trạng thái:
  1. **Chưa thực hiện** (không có bản ghi trong `completedTaskResults`) → nút **"Bắt đầu đo"**.
  2. **Đã thực hiện nhưng chưa hoàn thành** (`isCompleted === false`) → badge **"Chưa hoàn thành"** + nút **"Đo lại"**.
  3. **Đã hoàn thành** (`isCompleted === true`) → badge xanh **"Hoàn thành (Xs)"**.
- Trạng thái khảo sát từng điều kiện được khôi phục từ `surveyStatus.submittedConditions` và xem lại chi tiết qua `experimentService.getSessionSurvey(sessionId, selectedCondition)`.

---

## 5. CÁCH XỬ LÝ HTTP `409` VÀ SESSION LIFECYCLE

- Trạng thái `IN_PROGRESS` / `COMPLETED` / `ABORTED` luôn lấy trực tiếp từ `surveyStatus.sessionStatus` (Frontend không bao giờ tự chuyển sang `COMPLETED`).
- Nếu `sessionStatus === 'ABORTED'`: hiển thị banner cảnh báo đỏ và khóa toàn bộ nút đo task, gửi khảo sát và hoàn tất phiên.
- Nếu `sessionStatus === 'COMPLETED'`: hiển thị banner xanh xác nhận đủ Mức A + 3 khảo sát.
- Khi bấm **"Hoàn tất phiên"** (`handleCompleteSession` → `POST /api/experiments/sessions/{sessionId}/complete`), nếu Backend trả `ApiError` HTTP `409 Conflict`, modal đọc `err.details as ExperimentConflictDetailsDto` và hiển thị rõ cả hai danh sách **`Tác vụ còn thiếu` (`missingTasks`)** và **`Khảo sát còn thiếu` (`missingSurveyConditions`)**.
- Nút xuất CSV của `LEADERSHIP` được đồng bộ qua `experimentService.downloadMetricsCsv('results')` (dùng in-memory token thay vì `localStorage` cũ).

---

## 6. KẾT QUẢ KIỂM THỬ BACKEND & REGRESSION GROUP A (TRÊN ISOLATED TEST DB)

Chạy trên `adaptive_dashboard_test_isolated` (`127.0.0.1:5443`, `adaptive_test_user`):
- **Backend + Tests build:** **PASS** (`0 Error(s)`).
- **Test suite:** **61 / 61 PASS — 0 FAIL — 0 SKIPPED (100%, 1m16s)**:
  - `Phase2GroupATests` Unit01–09: **9/9 PASS**
  - `Phase2GroupATests` Integration01–04 (Group A regression, gồm concurrency `FOR UPDATE`): **4/4 PASS**
  - `Phase2GroupATests` **Integration05 (Group B/C mới — `GetMySurveyStatus`)**: **1/1 PASS** (xác minh `conditionOrder = "D2->D0->D1"`, `PILOT`, `showExplanations = false`, `completedTaskResults` phân biệt `isCompleted=true/false`, `completedTaskCount`, `missingTasks`, cách ly user `ISO_STU_002`, và trạng thái `ABORTED`).
  - `Phase1RbacDataScopeTests` Scenario01–08: **8/8 PASS**
  - `ExperimentEvaluationP7Tests` Test01–06: **6/6 PASS**
  - `Phase1UnitTests` (16) + `Phase2UnitTests` (4) + `RealAccountAndSecurityUnitTests` (13): **33/33 PASS**

---

## 7. KẾT QUẢ FRONTEND BUILD & TESTS

- **Frontend build (`npm --prefix frontend run build` → `tsc -b && vite build`):** **PASS** (`✓ built in 16.68s`, `0 Error(s)`).
- **Automated Frontend Unit/E2E Tests:** Dự án `frontend/package.json` hiện chưa cấu hình test runner (Vitest/Playwright); các luồng UI `ExperimentModal.tsx` đã được kiểm tra type-check nghiêm ngặt (`tsc -b`), khớp 100% với contract API đã verify trên PostgreSQL.

---

## 8. CÁC VẤN ĐỀ CHƯA HOÀN THÀNH / BACKLOG

1. Chưa có automated frontend component test (Vitest/RTL) vì `frontend/package.json` chưa cài test runner (có thể bổ sung nếu được phê duyệt thêm devDependency).
2. `ShowExplanations` đã được lưu/hiển thị đầy đủ trong `ExperimentModal` & `ExperimentSession`; việc ẩn/hiện phần text giải thích bên trong `RecommendationCard` theo `showExplanations` chưa chỉnh sửa vì quy tắc đợt này khóa không thay đổi `RecommendationCard`.

---

## 9. XÁC NHẬN AN TOÀN DATABASE LIVE & GIT

- **Database live (`adaptive_dashboard_db`) & volume live (`adaptive_dashboard_postgres_data`):** **KHÔNG bị kết nối, KHÔNG chạy migration, KHÔNG bị thay đổi.**
- **`.env` live:** **KHÔNG bị chỉnh sửa.**
- **Git:** **0 lệnh `commit`, `push`, `reset`, `checkout`, `stash`.**
