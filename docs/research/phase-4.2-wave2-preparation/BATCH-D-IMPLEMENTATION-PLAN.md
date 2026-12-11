# BATCH D – IMPLEMENTATION PLAN
## CorrectAnswer, Server-Side Validation, HTTP 409 Lock, Task 4/4/4 & W08 Synthetic Data

**Dự án:** Adaptive Dashboard Research  
**Giai đoạn:** Phase 4.2B – Wave 2 Preparation (**PLAN ONLY – KHÔNG SỬA CODE HAY DB**)  
**Quyết định đầu vào:** **DEC-03** (bổ sung task đạt 4/4/4, dữ liệu SV nguy cơ cho W08, xác thực `CorrectAnswer` phía server, khóa task đã hoàn thành bằng `HTTP 409`).  
**Tài liệu đặc tả liên kết:** `DEC-03-TASK-SPECIFICATION.md`, `CORRECT-ANSWER-VALIDATION-DESIGN.md`, `W08-SYNTHETIC-DATA-DESIGN.md`.

---

## 1. TỔNG QUAN PHẠM VI BATCH D

Batch D giải quyết tính khách quan khoa học của việc đo lường thực hiện tác vụ (`Task Success Rate`, `Task Completion Time`) và hoàn thiện bộ dữ liệu học vụ chuẩn:
1. **Schema mở rộng cho `ExperimentTasks` và `ExperimentResults`:**
   - Thêm các cột xác thực đáp án trên `ExperimentTasks` (`AnswerValidationType`, `CorrectAnswer`, `AnswerTolerance`, `AnswerOptionsJson`, `ValidationEvaluatorKey`, tùy chọn `ConditionVariantsJson` nếu chốt Phương án M1 chống ghi nhớ).
   - Thêm các cột lưu câu trả lời & mốc thời gian trên `ExperimentResults` (`SubmittedAnswer`, `ExpectedAnswerSnapshot`, `StartedAt`).
2. **Dịch vụ chấm đáp án phía Server (`ExperimentAnswerValidationService`):**
   - Chuẩn hóa & chấm cho cả 4 kiểu (`MULTIPLE_CHOICE`, `NUMERIC_EXACT`, `NUMERIC_TOLERANCE`, `TEXT_NORMALIZED`).
   - Hỗ trợ **Hybrid Evaluator**: 12 hàm tính ground-truth động (`LEAD_W01..W04`, `LEC_W05..W08`, `STU_W10..W13`) dùng đúng RBAC/LINQ scope của `DashboardController` + fallback `CorrectAnswer` tĩnh.
   - Không tin `IsSuccessful` do client gửi; tuyệt đối không lộ `CorrectAnswer` ở `GET /api/experiments/tasks`.
3. **Khóa tác vụ đã hoàn thành (`HTTP 409 Conflict`) & đo thời gian server-side:**
   - Bổ sung `POST /api/experiments/sessions/{sessionId}/tasks/{taskCode}/start` (ghi `StartedAt` vào bản ghi `IsCompleted = false`).
   - Trong `SubmitResult`: nếu `(SessionId, TaskId, DashboardCondition)` đã có `IsCompleted == true` → **trả `HTTP 409 Conflict`** (thay cho hành vi upsert ghi đè hiện tại tại `ExperimentsController.cs:421-439`).
   - Chống race condition đồng thời bằng `SELECT ... FOR UPDATE` + bắt mã lỗi PostgreSQL `23505`.
4. **Hoàn thiện bộ 12 tác vụ 4/4/4 & dữ liệu tổng hợp `W08` + `KTPMK23A` + `DueDate`:**
   - Seed đủ 12 tác vụ (`LEA-T1..T4`, `T1..T4`, `STU-T1..T4`) kèm `AnswerValidationType`, `AnswerOptionsJson`, `ValidationEvaluatorKey`, `CorrectAnswer` tham chiếu.
   - Seed 3 SV nguy cơ tổng hợp (`SYN2450001..003` vào `CNTTK23M`), 3 SV tổng hợp vào `KTPMK23A` (`SYN2451001..003`), lịch học `KTPMK23A`, phân hóa `DueDate` và trạng thái `PENDING` cho `IT004`/`IT003`/`IT005`.
   - Chuẩn hóa truy vấn `W08` trong `DashboardController.cs` để phân tách rõ cờ `isHighRisk` (`WARNING` / vắng > 20% & điểm < 4.0) và sửa bug `W10 classAverageScore` (tính từ cả lớp thay vì chỉ chính sinh viên đó).
   - Loại bỏ hardcode `selectedClass = 'CNTTK23M'` trong `LecturerDashboard.tsx` (tự chọn lớp đầu tiên thuộc giảng viên) và chuẩn bị helper cấp phát dữ liệu học vụ cho tài khoản thí sinh `LECTURER`/`STUDENT`.

---

## 2. CHI TIẾT FILE, ENTITY, CONTROLLER, SERVICE VÀ METHOD CẦN SỬA

| Thành phần | File | Method / Vị trí | Nội dung thay đổi chi tiết |
|---|---|---|---|
| **Entity** | `backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs` | `ExperimentTask` (`L98-113`), `ExperimentResult` (`L115-133`) | `ExperimentTask`: thêm `AnswerValidationType`, `CorrectAnswer`, `AnswerTolerance`, `AnswerOptionsJson`, `ValidationEvaluatorKey` (và `ConditionVariantsJson` nếu duyệt M1). `ExperimentResult`: thêm `SubmittedAnswer`, `ExpectedAnswerSnapshot`, `StartedAt`. |
| **DbContext** | `backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs` | `ExperimentTask` (`L561-585`), `ExperimentResult` (`L587-615`) | Cấu hình length, jsonb, check constraint `CK_ExperimentTasks_AnswerValidationType`. |
| **Service (mới)** | `backend/AdaptiveDashboard.Backend/Services/ExperimentAnswerValidationService.cs` *(mới)* | `NormalizeAnswer`, `EvaluateAsync`, 12 dynamic evaluators (`LEAD_*`, `LEC_*`, `STU_*`) | Triển khai toàn bộ logic chuẩn hóa (số nguyên, số thực có dung sai, bỏ dấu tiếng Việt, trích mã học phần/phòng) và 12 truy vấn ground-truth đồng bộ 100% với `DashboardController`. |
| **Controller** | `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` | `GetTasks` (`L289-315`) | Trả thêm `answerValidationType`, `answerOptions` (parse từ `AnswerOptionsJson`), **tuyệt đối KHÔNG trả `correctAnswer` / `validationEvaluatorKey`**. |
| **Controller** | `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` | Endpoint mới `StartTask` (`POST sessions/{sessionId}/tasks/{taskCode}/start`) & `SubmitResult` (`L317-486`) | `StartTask`: tạo/lấy bản ghi `IsCompleted = false` với `StartedAt = UtcNow` (trả `409` nếu đã `IsCompleted = true`). `SubmitResult`: nhận `SubmittedAnswer`, từ chối `409` nếu đã `IsCompleted == true`, gọi `ExperimentAnswerValidationService.EvaluateAsync`, ghi `IsSuccessful` từ server (bỏ qua `request.IsSuccessful`), tính `DurationMs` từ `StartedAt` nếu có. |
| **Controller** | `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs` | `GetDashboardOverview` (`L1047-1050` & `L1274-1293`) | (1) Bổ sung cờ `isHighRisk`, `attendanceRate`, `failedCourseCount` trên `followUpStudents` và cập nhật `kpis.warningCount`/`atRiskCount` phản ánh chính xác 3 SV nguy cơ `W08`. (2) Sửa tính `classAverageScore` ở W10 trên tập sinh viên cùng lớp thay vì chỉ chính user. |
| **Seeder** | `backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs` | `EnsureSchemaAndSeedAsync` (`L226-389, 548-744`) | Idempotent seed: (a) 3 SV nguy cơ `SYN2450001..003` (`CNTTK23M`); (b) 3 SV `SYN2451001..003` + lịch học (`KTPMK23A`); (c) tách `DueDate` duy nhất & `PENDING` grades; (d) seed đủ 12 `ExperimentTasks` (4/4/4) kèm `AnswerValidationType`, `AnswerOptionsJson`, `ValidationEvaluatorKey`, `CorrectAnswer` tham chiếu. Không tạo DDL! |
| **Frontend** | `frontend/src/api/types/dtos.ts`, `frontend/src/api/services/experimentService.ts` | `ExperimentTaskDto`, `SubmitExperimentResultRequestDto`, `startTask`, `completeTask` | Thêm `answerValidationType`, `answerOptions?` vào `ExperimentTaskDto`; thêm `submittedAnswer` vào `SubmitExperimentResultRequestDto`, bỏ hardcode `isSuccessful`. |
| **Frontend** | `frontend/src/components/modals/ExperimentModal.tsx` | `handleStartTask` (`L414-429`), `handleCompleteActiveTask` (`L431-469`), form nhập đáp án | Hiển thị radio/select cho `MULTIPLE_CHOICE`, ô nhập số cho `NUMERIC_*`, ô text cho `TEXT_NORMALIZED`; bắt buộc điền đáp án trước khi bấm hoàn thành; gọi `startTask` khi bắt đầu; xử lý `409 Conflict` hiển thị badge *"Đã hoàn thành & khóa"*. Không thay đổi Header/Sidebar/15 widgets. |
| **Frontend (nhẹ)** | `frontend/src/pages/LecturerDashboard.tsx` | `L18` (`selectedClass`) | Đổi mặc định cứng `'CNTTK23M'` sang tự chọn lớp đầu tiên từ danh sách lớp của giảng viên (tránh `403` cho giảng viên thí sinh mới). |

---

## 3. THAY ĐỔI SCHEMA & MIGRATION DỰ KIẾN

- **Migration SQL thủ công:** `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/003_Phase42_TaskValidation_Up.sql` và `003_Phase42_TaskValidation_Down.sql` *(chi tiết trong `WAVE2-MIGRATION-PLAN.md`)*.
- **Tóm tắt cột additive:**
  - `ExperimentTasks`:
    - `AnswerValidationType varchar(30) NOT NULL DEFAULT 'NONE'`
    - `CorrectAnswer varchar(255) NULL`
    - `AnswerTolerance double precision NULL`
    - `AnswerOptionsJson jsonb NULL`
    - `ValidationEvaluatorKey varchar(80) NULL`
    - *(Tùy chọn nếu chốt M1)* `ConditionVariantsJson jsonb NULL`
    - `CK_ExperimentTasks_AnswerValidationType` (`IN ('NONE','MULTIPLE_CHOICE','NUMERIC_EXACT','NUMERIC_TOLERANCE','TEXT_NORMALIZED')`).
  - `ExperimentResults`:
    - `SubmittedAnswer varchar(500) NULL`
    - `ExpectedAnswerSnapshot varchar(255) NULL`
    - `StartedAt timestamptz NULL`

---

## 4. DEPENDENCIES, RỦI RO DỮ LIỆU & REGRESSION TESTS

- **Dependencies:**
  - Chạy **sau Batch C** (vì `SubmitResult` của Batch D tích hợp trên khung điều khiển condition/sequence của Batch C).
  - Yêu cầu người dùng **phê duyệt bảng đặc tả 12 task + đáp án (`DEC-03-TASK-SPECIFICATION.md`)** và **chốt dữ liệu tổng hợp W08 (`W08-SYNTHETIC-DATA-DESIGN.md`)** trước khi viết code.
- **Rủi ro dữ liệu & Tương thích ngược:**
  - *Rủi ro 1 (Đổi mã task `LEAD_T1→LEA-T1`, `LEAD_T2→LEA-T4`, `STU_T1→STU-T1`, `STU_T2→STU-T2`):* Nếu giữ nguyên UUID gốc và chỉ cập nhật `TaskCode` (hoặc giữ nguyên mã cũ `LEAD_T1`/`LEAD_T2`/`STU_T1`/`STU_T2` kèm thêm `LEAD_T3`/`LEAD_T4`/`STU_T3`/`STU_T4`!), cần rà soát `Phase2GroupATests` và `ExperimentEvaluationP7Tests` xem có test nào hardcode chuỗi `"LEAD_T1"` hay `"STU_T1"` không! *(Khuyến nghị an toàn: kiểm tra mọi test đang dùng mã nào; hoặc hỗ trợ giữ ổn định quy ước mã `LEA-T1..T4` / `LEAD_T1..T4` nhất quán sau khi user chốt.)*
  - *Rủi ro 2 (Thay đổi số lượng SV từ 6 → 12 trong `AcademicP2Seeder`):* Kiểm tra `Phase1RbacDataScopeTests` (dùng lớp cô lập `TESTCLASS_A` riêng nên không ảnh hưởng) và mọi assertion cứng `totalStudents == 6` nếu có trong các test cũ.
  - *Rủi ro 3 (`HTTP 409` khi nộp lại task đã xong):* Kiểm tra `Phase2GroupATests` (Integration01–04) xem có test nào cố tình nộp 2 lần cùng task hay không; nếu test đó kiểm tra duplicate concurrency thì cập nhật kỳ vọng chính xác thành `1 × 200 OK + 1 × 409 Conflict` theo đúng DEC-03!
- **Regression Tests bắt buộc:**
  - `BatchD_01`: `GET /api/experiments/tasks` trả đúng 4 task cho mỗi vai trò (`LEADERSHIP=4`, `LECTURER=4`, `STUDENT=4`), có `answerValidationType` & `answerOptions`, **KHÔNG chứa trường `correctAnswer` hay `validationEvaluatorKey`** trong JSON.
  - `BatchD_02`: Unit tests `ExperimentAnswerValidationService` cho cả 4 kiểu đáp án (tiếng Việt có dấu, đơn vị `"12 SV"`, dấu phẩy `"75,0%"`, dung sai `±0.5` / `±0.05`, sai ngoài dung sai → `false`).
  - `BatchD_03`: Client gửi đáp án SAI kèm `isSuccessful = true` → server lưu `IsSuccessful = false` và lưu nguyên `SubmittedAnswer` + `ExpectedAnswerSnapshot`. Gửi đáp án ĐÚNG → `IsSuccessful = true`.
  - `BatchD_04`: Nộp lại tác vụ đã `IsCompleted = true` → trả `HTTP 409 Conflict`, bản ghi gốc giữ nguyên 100%; gửi 2 request song song cùng `(SessionId, TaskId, Condition)` → đúng 1 request `200 OK`, 1 request `409 Conflict`.
  - `BatchD_05`: Truy vấn `GET /api/dashboard/overview` cho `LECTURER` trả đúng **3 SV nguy cơ cao** trên `W08` (`SYN2450001..003`, `AttendanceRate < 80%`, `MinScore < 4.0`, `GPA4 < 2.0`, `AcademicStatus = WARNING`), `KTPMK23A` có 3 SV GPA > `CNTTK23M`, `IT004` có bài tập `PENDING` gần nhất.

---

## 5. ACCEPTANCE CRITERIA (TIÊU CHÍ NGHIỆM THU BATCH D)

1. Cả 3 vai trò có chính xác **4 tác vụ active** (`4/4/4 = 12` tác vụ), toàn bộ có dữ liệu nghiệp vụ thật với đáp án rõ ràng.
2. `W08` trả chính xác 3 sinh viên nguy cơ cao tổng hợp từ truy vấn nghiệp vụ thực tế (không hardcode); `W01–W15` nhất quán toán học 100%.
3. `GET /api/experiments/tasks` không rò rỉ `CorrectAnswer` dưới bất kỳ hình thức nào.
4. Backend tự quyết định 100% `IsSuccessful`; không thể giả mạo từ client.
5. Tác vụ đã hoàn thành bị khóa vĩnh viễn (`HTTP 409` cả tuần tự lẫn đồng thời).
6. Migration `003` chạy sạch `Up` và kiểm chứng `Down` an toàn trên `adaptive_dashboard_test_isolated`; 0 lỗi build và 100% regression tests PASS.
