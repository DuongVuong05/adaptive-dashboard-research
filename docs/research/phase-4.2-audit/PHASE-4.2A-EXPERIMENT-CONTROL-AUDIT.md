# PHASE 4.2A – EXPERIMENT CONTROL AUDIT

**Dự án:** Adaptive Dashboard Research  
**File chính kiểm toán:** `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`, `backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs`, `backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs`, `frontend/src/components/modals/ExperimentModal.tsx`, `frontend/src/components/widgets/RecommendationCard.tsx`.

---

## 1. BẢNG PHÂN LOẠI 15 HẠNG MỤC EXPERIMENT CONTROL

| # | Hạng mục kiểm soát | Phân loại kiểm soát | File & Line xác minh | Hiện trạng thực tế |
|---:|---|---|---|---|
| 1 | **Session creation** | **Partially controlled** | `ExperimentsController.cs:238-287`, `ExperimentModal.tsx:284-299, 384-412` | Server tạo `Guid` phiên, gán `RoleId` từ JWT và ép `Status = IN_PROGRESS`; nhưng người dùng có thể tự tạo nhiều phiên liên tiếp bằng nút tạo phiên mới mà không giới hạn/hủy phiên cũ. |
| 2 | **Participant assignment** | **Server-controlled** | `ExperimentsController.cs:158-206` (`EnsureUserSubjectMappingAsync`) | Server ánh xạ `UserId → ExperimentSubjectMappings.ParticipantCode` duy nhất (ưu tiên `User.AnonymizedSubjectCode`, chống trùng giữa 2 user). |
| 3 | **Condition assignment (`InitialCondition`, `CurrentCondition`, `ExperimentPhase`)** | **Client-controlled** | `ExperimentsController.cs:245-266`, `ExperimentModal.tsx:160-163, 371-382` | Client tự chọn `ExperimentPhase` (`PILOT`/`MAIN`), `ConditionOrder`, `InitialCondition`, `ShowExplanations` và tự chuyển tùy ý giữa `D0`/`D1`/`D2` không bắt buộc theo thứ tự `ConditionOrder`. |
| 4 | **ConditionSequenceIndex** | **Server-controlled** | `ExperimentsController.cs:380-383` (`TryResolveConditionSequenceIndex`) | Server tự tính vị trí 1-based (`1, 2, 3`) theo `session.ConditionOrder` và từ chối `400` nếu `ConditionOrder` sai/trùng/thiếu. |
| 5 | **Latin Square / Counterbalancing** | **Not implemented** (server-side) / **Client-controlled** (UI preset) | `ExperimentModal.tsx:30, 162`, `ExperimentsController.cs:263` | Chỉ có 3 preset chọn tay ở Frontend (mặc định `D0->D1->D2`); Backend không tự phân bổ vòng xoay Latin Square theo `RoleId`. |
| 6 | **D0/D1/D2 task assignment** | **Partially controlled** | `ExperimentsController.cs:291-315` (`GetTasks`), `AcademicP2Seeder.cs:735-744` | Server lọc task theo `RoleId` từ JWT (`IsActive = true`), nhưng cùng 1 bộ task lặp y hệt cho cả 3 điều kiện (chưa có bộ task song song tương đương theo condition) và số lượng còn lệch `4/2/2`. |
| 7 | **CorrectAnswer** | **Not implemented** | `ExperimentEntities.cs:98-113` (`ExperimentTask`) | Bảng `ExperimentTasks` **không có cột `CorrectAnswer`**, `ExperimentResults` **không có cột `SubmittedAnswer`**. |
| 8 | **IsSuccessful** | **Client-controlled** | `ExperimentModal.tsx:447`, `ExperimentsController.cs:44, 391-393` | Frontend hardcode `isSuccessful: true` trên mọi lần nộp tác vụ; Backend nhận thẳng giá trị client gửi mà không đối chiếu đáp án. |
| 9 | **Server-side validation (Duration, Clicks, Answer, Order)** | **Partially controlled** | `ExperimentsController.cs:355-394` | Server validate session ownership (`403`), `ABORTED` (`409`), `DashboardCondition ∈ {D0,D1,D2}` (`400`), `ConditionSequenceIndex` (`400`); **KHÔNG** validate đáp án, **KHÔNG** đo `DurationMs` phía server (client gửi `elapsedMs`), **KHÔNG** đếm `ClickCount` thật từ `UserInteractions` (client chỉ khởi tạo `clickCount = 1`). |
| 10 | **Duplicate result prevention** | **Partially controlled** | `ExperimentsController.cs:395-439` | DB có unique constraint theo `(ExperimentSessionId, ExperimentTaskId, DashboardCondition)`, nhưng `SubmitResult` tại dòng 421–439 **ghi đè (upsert)** kết quả cũ nếu nộp lại, thay vì từ chối `409` khi tác vụ đã `IsCompleted = true` (nguy cơ làm lại nhiều lần để cải thiện `DurationMs`). |
| 11 | **ExperimentSessionId trong `UserInteractions`** | **Not implemented** | `BehaviorAndPreferenceEntities.cs:8-54`, `InteractionsController.cs:105-206` | `UserInteractions` chỉ có `SessionId` (UUID phiên trình duyệt sinh ngẫu nhiên ở `DashboardContext.tsx:173`), **không có FK `ExperimentSessionId`** và **không có `ExperimentTaskId`**. |
| 12 | **EvaluatedCondition** | **Server-controlled** (domain & uniqueness) / **Client-selected** (which condition to submit) | `ExperimentsController.cs:940`, `001_GroupA_MultiConditionSurveys_Up.sql` | DB có `CHECK IN ('D0','D1','D2')` và unique index `(ExperimentSessionId, EvaluatedCondition)` chống nộp trùng (`409`); Backend cho phép nộp survey theo bất kỳ condition nào kể cả khi chưa làm xong task của condition đó. |
| 13 | **AlgorithmVersion** | **Partially controlled** | `RecommendationEngineService.cs:65-137`, `ExperimentEntities.cs:32, 115-133` | `Recommendations` lưu chính xác `ModelName` & `ModelVersion` (`A3-HYBRID_WEIGHTED`, v.v.); `ExperimentSession.ModelEvaluated` hardcode `HybridWeightedRanking` (không lưu `AlgorithmVersion` cụ thể như `A3` vs `RECENCY_AWARE`, và `ExperimentResult` không lưu `AlgorithmVersion`). |
| 14 | **Survey theo từng condition (SUS, NASA-TLX, Trust, Satisfaction)** | **Server-controlled** (tính điểm & chống trùng) / **BUG Satisfaction** | `ExperimentsController.cs:90-156, 895-998` | Backend tự tính chuẩn SUS (0–100), Raw NASA-TLX (0–100), Trust (1–5) và lưu 1–N theo `D0/D1/D2`; **NHƯNG dòng 997 vẫn gán `session.SatisfactionScore = computedTrust`** (trùng biến). |
| 15 | **D2 Explanation / No Explanation** | **Partially controlled** | `ExperimentEntities.cs:31`, `RecommendationCard.tsx:356`, `RecommendationsController.cs:116-135` | `ExperimentSession.ShowExplanations` đã lưu DB và `RecommendationCard.tsx:356` ẩn giải thích + P7.1 khi `false`; **NHƯNG** `GET /api/recommendations` vẫn sinh, lưu và trả trường `reason` trong JSON response khi `ShowExplanations = false`, và chưa hỗ trợ so sánh within-subject `D2-OFF` vs `D2-ON` nếu GVHD chọn phương án within-subject. |

---

## 2. CHI TIẾT CÁC PHÁT HIỆN TRỌNG YẾU (FINDINGS)

### FIND-E-01 — CRITICAL (P0) — `ConditionOrder`, `ExperimentPhase` và `ShowExplanations` do Client tự chọn
- **File path:** `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` & `frontend/src/components/modals/ExperimentModal.tsx`
- **Method / Line:** `ExperimentsController.StartSession:245-266`, `ExperimentModal.tsx:161-163, 286-290`
- **Hiện trạng thực tế:** Mọi thí sinh (`STUDENT`, `LECTURER`) đều có thể tự chọn `PILOT`/`MAIN`, tự chọn `ConditionOrder` (mặc định luôn là `D0->D1->D2`) và tự bật/tắt `ShowExplanations`.
- **Expected behavior:** Đối với người tham gia thường (`STUDENT`/`LECTURER`), server phải tự động gán `ConditionOrder` theo vòng xoay Latin Square cân bằng theo `RoleId`, khóa `ExperimentPhase` theo cấu hình chiến dịch đang mở ở server, và gán `ShowExplanations` theo phân bổ cân bằng (chỉ `ADMIN`/`LEADERSHIP` ở vai trò điều phối viên mới được override khi cần). Đồng thời kiểm soát chuyển điều kiện theo đúng thứ tự `ConditionOrder`.
- **Gap:** Nguy cơ 100% thí sinh chạy mặc định `D0->D1->D2` gây *order/learning effect* nghiêm trọng và trộn lẫn `PILOT`/`MAIN`.
- **Mức độ nghiêm trọng:** **CRITICAL (P0)**
- **Đề xuất sửa:** Thêm cơ chế server-side Latin Square assignment (trong transaction/lock theo `RoleId`) tại `StartSession` + ràng buộc hoàn thành condition $k$ trước khi nộp condition $k+1$ (Batch C).
- **Acceptance criteria:** 6 thí sinh liên tiếp cùng vai trò được server tự động chia đều 3 thứ tự Latin Square (`2/2/2`) bất kể client gửi giá trị gì; client không thể tự đổi `ExperimentPhase` ngoài cấu hình cho phép.
- **Dependencies:** Phê duyệt `DEC-03` & `DEC-04` (3 Latin Square vs 6 permutations; between vs within-subject `ShowExplanations`).

### FIND-E-02 — CRITICAL (P0) — Không có `CorrectAnswer` và `IsSuccessful` luôn gửi `true` từ Frontend
- **File path:** `backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs`, `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`, `frontend/src/components/modals/ExperimentModal.tsx`
- **Method / Line:** `ExperimentTask:98-113`, `SubmitResult:385-394`, `ExperimentModal.tsx:440-448`
- **Hiện trạng thực tế:** `ExperimentModal.tsx:447` gửi cứng `isSuccessful: true`; `SubmitResult` ghi trực tiếp `IsSuccessful` từ client mà không đối chiếu bất kỳ đáp án nào. Ngoài ra `DurationMs` đo bằng `setInterval` ở trình duyệt (dễ sai lệch khi tab sleep hoặc bị chỉnh sửa) và `ClickCount` khởi tạo bằng `1` không nối với số click thực tế trên Dashboard.
- **Expected behavior:** `ExperimentTasks` có cột `CorrectAnswer` (và quy tắc chuẩn hóa); `SubmitResult` nhận `SubmittedAnswer`, tự chấm `IsSuccessful` phía server (không bao giờ trả `CorrectAnswer` về client ở `GET /api/experiments/tasks`), đo `DurationMs` phía server qua cặp API `StartTask` / `SubmitResult` (hoặc đối chiếu chéo), và tính `InteractionCount` thật từ `UserInteractions`.
- **Gap:** Chỉ số `Task Success Rate` và `ClickCount` hiện không có tính khách quan khoa học.
- **Mức độ nghiêm trọng:** **CRITICAL (P0)**
- **Đề xuất sửa:** Thêm `CorrectAnswer` (`ExperimentTasks`), `SubmittedAnswer` + `StartedAt` (`ExperimentResults`), chấm đáp án server-side (Batch D).
- **Acceptance criteria:** Gửi `SubmittedAnswer` sai kèm `isSuccessful: true` → server lưu `IsSuccessful = false`; `GET /api/experiments/tasks` không lộ `CorrectAnswer`.
- **Dependencies:** Phê duyệt `DEC-02` (bộ đề bài + đáp án chuẩn) và Batch C.

### FIND-E-03 — HIGH (P1) — `SubmitResult` cho phép ghi đè kết quả đã hoàn thành (`Upsert` thay vì khóa)
- **File path:** `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`
- **Method / Line:** `SubmitResult`, dòng `421-439`
- **Hiện trạng thực tế:** Nếu thí sinh nộp lại cùng `(SessionId, TaskId, DashboardCondition)`, `SubmitResult` ghi đè `DurationMs`, `IsSuccessful`, `ClickCount` cũ.
- **Expected behavior:** Một tác vụ đã nộp `IsCompleted = true` phải được khóa (trả `409 Conflict` khi nộp lại) để ngăn việc làm đi làm lại nhằm rút ngắn `DurationMs` giả tạo.
- **Gap:** Rủi ro sai lệch phân bố thời gian hoàn thành tác vụ.
- **Mức độ nghiêm trọng:** **HIGH (P1)**
- **Đề xuất sửa:** Khi `existingResult != null && existingResult.IsCompleted`, trả `409 Conflict` (Batch D).
- **Acceptance criteria:** Nộp lại tác vụ đã hoàn thành trả HTTP `409`, bản ghi gốc giữ nguyên 100%.
- **Dependencies:** Batch D (lưu ý rà soát các test Phase 2 cũ xem có test nào cố ý upsert hay không trước khi đổi hành vi).

### FIND-E-04 — HIGH (P1) — `ShowExplanations = false` mới chỉ ẩn trên UI, API vẫn sinh và trả `reason`
- **File path:** `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs` & `backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs`
- **Method / Line:** `RecommendationsController.GetRecommendations:108-136`, `RecommendationCard.tsx:356`
- **Hiện trạng thực tế:** Khi `ExperimentSession.ShowExplanations = false`, `RecommendationCard.tsx:356` ẩn khối `Giải thích` và P7.1 trên DOM, nhưng `GET /api/recommendations` vẫn trả nguyên chuỗi `reason` trong JSON và `POST /api/recommendation-feedbacks` (P7.1) không chặn gửi đánh giá giải thích cho phiên `ShowExplanations = false`.
- **Expected behavior:** Khi user đang có phiên thực nghiệm active với `ShowExplanations = false`, Backend không trả `reason` (trả `null`/`""`) và từ chối đánh giá giải thích P7.1 (`400`/`409`), đồng thời ghi nhận cờ `showExplanations` trong ngữ cảnh recommendation batch.
- **Gap:** Hai nhánh `ON` và `OFF` chưa được tách sạch ở tầng Backend API.
- **Mức độ nghiêm trọng:** **HIGH (P1)**
- **Đề xuất sửa:** Kiểm tra phiên active trong `GetRecommendations` và `RecommendationFeedbacksController` (Batch F).
- **Acceptance criteria:** Phiên `ShowExplanations = false` nhận `reason = null` từ API và bị từ chối khi gọi API đánh giá giải thích P7.1.
- **Dependencies:** Batch F.
