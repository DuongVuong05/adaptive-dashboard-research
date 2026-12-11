# CORRECT ANSWER VALIDATION DESIGN (DEC-03)

**Dự án:** Adaptive Dashboard Research  
**Giai đoạn:** Phase 4.2B – Wave 2 Preparation (**STRICT READ-ONLY DESIGN**)  
**Mục tiêu:** Thiết kế kiến trúc xác thực đáp án hoàn toàn phía máy chủ (Server-side Task Validation), loại bỏ hoàn toàn việc tin `IsSuccessful` từ client, bảo mật không rò rỉ `CorrectAnswer` xuống Frontend, chống nộp lại (`HTTP 409`) và chống race condition khi nộp đồng thời.

---

## 1. ĐÁNH GIÁ 4 KIỂU ĐÁP ÁN VÀ PHÂN BỔ CHO BỘ 12 TÁC VỤ

| Kiểu đáp án (`AnswerValidationType`) | Ưu điểm | Nhược điểm | Quy tắc chuẩn hóa & Chấm điểm | Tác vụ áp dụng |
|---|---|---|---|---|
| **`MULTIPLE_CHOICE`** *(Trắc nghiệm đơn)* | Không lỗi gõ tiếng Việt/dấu; chấm chính xác 100%; thời gian nhập ổn định (giảm nhiễu typing speed vào `TaskCompletionTime`); dễ hiển thị radio/select trong `ExperimentModal`. | Nguy cơ đoán ngẫu nhiên ($1/k$); phải có ít nhất 4–5 lựa chọn hợp lệ (hoặc dùng đủ danh sách mã học phần/lớp thật). | Server lưu `AnswerOptionsJson` (danh sách `{ value, label }` **KHÔNG có cờ `isCorrect`** gửi xuống client). Khi nộp: `Trim().ToUpperInvariant()`, trích mã chuẩn nếu cần, so khớp với tập mã đúng tính ở server. | `LEA-T3`, `LEA-T4`, `T1`, `T2`, `T4`, `STU-T1`, `STU-T2` *(và có thể `STU-T4`)* |
| **`NUMERIC_EXACT`** *(Số nguyên chính xác)* | Không thể đoán theo danh sách có sẵn; khách quan tuyệt đối cho các bài toán đếm (số sinh viên, số SV nguy cơ). | Người dùng có thể gõ kèm đơn vị (`"12 SV"`, `"3 sinh viên"`). | Strip đơn vị phổ biến (`sv`, `sinh vien`, `nguoi`, `em`, `hoc phan`), bỏ dấu ngăn cách hàng nghìn, parse `int` theo `CultureInfo.InvariantCulture`. So khớp `parsed == expected` (dung sai `0`). | `LEA-T1`, `T3` |
| **`NUMERIC_TOLERANCE`** *(Số thực có dung sai)* | Phù hợp với GPA (`3.14`), tỷ lệ phần trăm (`75.0%`), tránh chấm sai oan do làm tròn 1 vs 2 chữ số thập phân hiển thị trên chart/card. | Cần quy định rõ dung sai và format dấu `,` vs `.`. | Thay `,` → `.`, xóa `%`, `"/4.0"`, `"/4"`, `"/10"`, khoảng trắng. Parse `double` với `InvariantCulture`. So khớp `Math.Abs(parsed - expected) <= tolerance` (`±0.5` cho `%`, `±0.05` cho GPA 4.0). | `LEA-T2`, `STU-T3` |
| **`TEXT_NORMALIZED`** *(Văn bản chuẩn hóa)* | Phản ánh tự nhiên thao tác tra cứu phòng học/mã lớp mà không gợi ý sẵn đáp án. | Dễ phát sinh biến thể cách viết (`"Lab B104"`, `"B104"`, `"Phòng lab B104"`). | `FormD` bỏ dấu tiếng Việt (regex `\p{Mn}`), `ToUpperInvariant()`, bỏ ký tự đặc biệt thừa, bỏ tiền tố chuẩn hóa (`PHONG`, `LAB`, `LOP`, `MON`), gom khoảng trắng. | `STU-T4` *(mã phòng `B104`)* |
| **`STRUCTURED_ANSWER`** *(JSON có cấu trúc)* | Hỗ trợ tác vụ nhiều trường (ví dụ `{ courseCode, score }`). | Tăng thao tác nhập liệu không cần thiết và làm kéo dài `TaskCompletionTime` do UI form phức tạp. | **Không khuyến nghị dùng trong Wave 2** vì toàn bộ 12 tác vụ đều quy được về 1 giá trị đơn sắc nét (`MULTIPLE_CHOICE`, `NUMERIC_*`, `TEXT_NORMALIZED`). Có thể mở rộng sau nếu cần. | *(Không dùng ở Wave 2)* |

---

## 2. KIẾN TRÚC HYBRID GROUND-TRUTH EVALUATOR (STATIC + DYNAMIC QUERY)

### Tại sao không thể chỉ dùng `CorrectAnswer` tĩnh?
Theo kiểm toán nguồn dữ liệu thực tế (`AcademicP2Seeder.cs` & `DashboardController.cs`):
1. **`STUDENT` (`W10`, `W11`, `W12`, `W13`)** đọc dữ liệu lọc theo `Student.UserId == userId` và `AcademicClassId`.
2. **`LECTURER` (`W05`, `W06`, `W07`, `W08`)** đọc dữ liệu lọc theo `Course.LecturerUserId == userId || AcademicClass.AdvisorUserId == userId`.
3. **`LEADERSHIP` (`W01`–`W04`)** đọc dữ liệu toàn khoa, nhưng nếu Admin import thêm sinh viên, `totalStudents` và `passRate` có thể thay đổi.

Nếu chỉ hardcode một chuỗi `CorrectAnswer` tĩnh trên bảng `ExperimentTasks`, bất kỳ sự khác biệt nhỏ nào về tài khoản đăng nhập đều gây chấm sai oan (**false negative**).

### Thiết kế kiến trúc chuẩn (`ExperimentAnswerValidationService`)
Mỗi bản ghi `ExperimentTasks` có 4 cột additive mới (chỉ tồn tại trên server/DB):
- `AnswerValidationType` (`varchar(30)`, NOT NULL, default `'NONE'`): `'MULTIPLE_CHOICE'`, `'NUMERIC_EXACT'`, `'NUMERIC_TOLERANCE'`, `'TEXT_NORMALIZED'`, `'NONE'` *(chỉ dùng cho task legacy chưa có đáp án)*.
- `CorrectAnswer` (`varchar(255)`, NULL): Đáp án chuẩn tĩnh / tham chiếu (dùng khi `ValidationEvaluatorKey` null, hoặc làm baseline audit).
- `AnswerTolerance` (`double precision`, NULL): Dung sai số học (ví dụ `0.5` cho `%`, `0.05` cho GPA4).
- `AnswerOptionsJson` (`jsonb`, NULL): Danh sách lựa chọn hiển thị cho `MULTIPLE_CHOICE` (ví dụ `[{"value":"IT001","label":"IT001 - Lập trình hướng đối tượng"}, ...]`), **tuyệt đối không chứa đáp án đúng**.
- `ValidationEvaluatorKey` (`varchar(80)`, NULL): Khóa ánh xạ tới hàm tính đáp án động phía server (ví dụ `LEAD_W01_TOTAL_STUDENTS`, `LEC_W08_AT_RISK_COUNT`, `STU_W12_CURRENT_GPA4`).

#### Luồng chấm điểm tại `POST /api/experiments/results`
```text
Client gửi: { sessionId, taskCode, dashboardCondition, submittedAnswer, startedAt?, durationMs, clickCount }
  ↓ (Backend BỎ QUA hoàn toàn trường isSuccessful nếu client cố gửi lên!)
1. Acquire row-level lock: SELECT "Id" FROM "ExperimentSessions" WHERE "Id" = @sessionId FOR UPDATE
2. Xác thực sở hữu phiên (403), chặn ABORTED (409), kiểm tra DashboardCondition & ConditionSequenceIndex (400)
3. Kiểm tra bản ghi ExperimentResults hiện có cho (SessionId, TaskId, DashboardCondition):
   - Nếu existingResult != null && existingResult.IsCompleted == true
     → TRẢ HTTP 409 Conflict ("Tác vụ này đã hoàn thành và bị khóa, không được phép nộp lại.")
4. Xác thực submittedAnswer:
   - Nếu task.AnswerValidationType != 'NONE' và string.IsNullOrWhiteSpace(request.SubmittedAnswer)
     → TRẢ HTTP 400 BadRequest ("Vui lòng nhập hoặc chọn đáp án trước khi hoàn thành tác vụ.")
5. ExperimentAnswerValidationService.EvaluateAsync(task, userId, effectiveRoleId, roleCode, condition, request.SubmittedAnswer):
   a. Nếu ValidationEvaluatorKey có giá trị → chạy cùng truy vấn RBAC-scoped LINQ như DashboardController
      để tính tập expectedAnswers thực tế cho đúng (userId, effectiveRoleId, condition).
   b. Ngược lại → dùng task.CorrectAnswer tĩnh.
   c. Chuẩn hóa submittedAnswer theo AnswerValidationType.
   d. Chấm isSuccessful = Matches(normalizedSubmitted, expectedAnswers, task.AnswerTolerance).
   e. Trả về EvaluationOutcome { IsSuccessful, NormalizedSubmittedAnswer, EvaluatedExpectedAnswer }.
6. Lưu ExperimentResults:
   - IsCompleted = true
   - IsSuccessful = outcome.IsSuccessful  (100% SERVER-CONTROLLED!)
   - SubmittedAnswer = request.SubmittedAnswer.Trim() (tối đa 500 ký tự)
   - ExpectedAnswerSnapshot = outcome.EvaluatedExpectedAnswer (lưu nội bộ DB để hậu kiểm nghiên cứu; KHÔNG trả về client nếu chưa muốn lộ đáp án cho condition kế tiếp!)
   - StartedAt = validatedStartedAt (nếu có)
   - DurationMs = tính chuẩn server nếu có server-tracked StartedAt hoặc đối chiếu hợp lệ
7. COMMIT transaction.
```

---

## 3. BẢO MẬT CHỐNG LỘ `CorrectAnswer` & CHỐNG GIAN LẬN CLIENT

1. **Tuyệt đối không lộ `CorrectAnswer` ở `GET /api/experiments/tasks`:**
   - DTO trả về từ `GetTasks` chỉ gồm: `id`, `taskCode`, `title`, `instruction`, `targetWidgetCode`, `targetWidgetName`, `expectedDurationSeconds`, `difficultyLevel`, `answerValidationType`, `answerOptions` (từ `AnswerOptionsJson`).
   - Tuyệt đối KHÔNG trả `correctAnswer`, `validationEvaluatorKey`, `answerTolerance` xuống Frontend.
2. **Không trả `ExpectedAnswerSnapshot` trong response của `POST /api/experiments/results`:**
   - Tránh trường hợp thí sinh nộp sai ở Condition 1 rồi đọc DevTools lấy đáp án đúng để điền cho Condition 2/3!
   - Response chỉ trả `{ resultId, taskCode, dashboardCondition, isCompleted: true, isSuccessful: true/false, durationMs, conditionSequenceIndex, sessionStatus }` (hoặc thậm chí cấu hình ẩn `isSuccessful` chi tiết trong quá trình chạy để giảm phản hồi học vẹt, chỉ báo `"Đã ghi nhận kết quả tác vụ"` — lưu ý để người dùng chốt).
3. **Không tin `IsSuccessful` từ client:**
   - Trong `SubmitResultRequest`, bỏ hoặc hoàn toàn **phớt lờ (ignore)** giá trị `IsSuccessful` và `ErrorCount` do client gửi đối với mọi task có `AnswerValidationType != 'NONE'`.
   - Trong `ExperimentModal.tsx`, xóa hoàn toàn dòng hardcode `isSuccessful: true` (hiện ở dòng 447).
4. **Đo thời gian đáng tin cậy (`StartedAt` / `DurationMs`):**
   - Khuyến nghị bổ sung endpoint nhẹ `POST /api/experiments/sessions/{sessionId}/tasks/{taskCode}/start` (hoặc lưu `StartedAt` ở bản ghi `ExperimentResults` với `IsCompleted = false` khi thí sinh bấm "Bắt đầu tác vụ").
   - Khi gọi `SubmitResult`, nếu bản ghi `IsCompleted = false` đã có `StartedAt` do server ghi nhận, server tự tính `serverDurationMs = (int)(DateTimeOffset.UtcNow - existing.StartedAt.Value).TotalMilliseconds` (chống Tab throttling & chống client sửa `durationMs`), chỉ fallback sang `request.DurationMs` nếu không gọi `/start` trước (giữ tương thích ngược cho các integration test Phase 2!).

---

## 4. CHỐNG NỘP LẠI (`HTTP 409`) VÀ CHỐNG RACE CONDITION ĐỒNG THỜI

| Kịch bản | Cơ chế bảo vệ đa tầng | Kết quả mong đợi |
|---|---|---|
| Nộp lại tác vụ đã hoàn thành (`IsCompleted = true`) | Tầng 1: `SELECT ... FROM "ExperimentSessions" WHERE "Id" = @id FOR UPDATE` khóa hàng phiên trước khi đọc `ExperimentResults`.<br>Tầng 2: Kiểm tra `existingResult != null && existingResult.IsCompleted` → trả **`HTTP 409 Conflict`**. | Bản ghi gốc (`DurationMs`, `SubmittedAnswer`, `IsSuccessful`, `RecordedAt`) giữ nguyên 100%, không bị ghi đè. |
| Hai request nộp đồng thời cùng `(SessionId, TaskId, DashboardCondition)` (double-click / retry race) | Tầng 1: Transaction `FOR UPDATE` tuần tự hóa 2 request trên cùng `ExperimentSessionId`. Request 1 ghi `IsCompleted = true` và `COMMIT`; Request 2 đọc sau lock thấy `IsCompleted == true` → trả **`HTTP 409 Conflict`**.<br>Tầng 2 (safety net): Unique index DB `IX_ExperimentResults_ExperimentSessionId_ExperimentTaskId_DashboardCondition` chặn tuyệt đối 2 dòng trùng (nếu có exception `23505`, chuyển thành `409 Conflict`). | Chính xác 1 request nhận `200 OK`, request còn lại nhận `409 Conflict`; 0 dòng trùng, 0 lỗi `500`. |
| Gửi `POST /start` rồi mới `POST /results` | `POST /start` tạo (hoặc trả lại) dòng `ExperimentResults` với `IsCompleted = false`, `StartedAt = UtcNow`. Nếu đã `IsCompleted = true`, trả `409 Conflict`. Khi `POST /results` chạy, nó cập nhật chính dòng `IsCompleted = false` đó thành `IsCompleted = true`, tính `DurationMs` từ `StartedAt`, và từ thời điểm đó khóa vĩnh viễn (`409` cho mọi lần gọi tiếp theo). | Vừa đo thời gian chính xác phía server vừa đảm bảo khóa sau khi hoàn thành. |
| Nộp đáp án rỗng hoặc sai kiểu dữ liệu (nhập `"abc"` cho `NUMERIC_EXACT`) | Nếu rỗng → `400 BadRequest` (không khóa task, cho phép nhập lại). Nếu nhập sai định dạng số/text nhưng không rỗng → có 2 lựa chọn: trả `400` yêu cầu nhập đúng định dạng số (tránh lỗi gõ nhầm UI) **hoặc** chấm `IsSuccessful = false`. **Khuyến nghị:** Validate format ở UI input (`type="number"` / radio buttons) + trả `400` nếu rỗng; nếu đã gửi giá trị không rỗng mà không khớp đáp án → chấm `IsSuccessful = false` và khóa task. | Rõ ràng, công bằng và tránh mất dữ liệu do lỗi gõ nhầm. |

---

## 5. RÀ SOÁT TƯƠNG THÍCH NGƯỢC VỚI 79 REGRESSION TESTS HIỆN CÓ

- Các test cũ (`Phase2GroupATests`, `ExperimentEvaluationP7Tests`) hiện gọi `POST /api/experiments/results` mà **không truyền `submittedAnswer`** và có thể gọi cho các task cũ (`T1–T4`, `LEAD_T1`, `STU_T1`).
- **Tác động cần lưu ý trong Batch D:**
  1. Kiểm tra xem có test cũ nào nộp lại cùng `(SessionId, TaskId, DashboardCondition)` lần 2 kỳ vọng `200 OK` (upsert) hay không — cần rà soát `Phase2GroupATests` và `ExperimentEvaluationP7Tests` trước khi bật `409` cứng.
  2. Khi các task thực tế đã có `AnswerValidationType != 'NONE'`, các test integration cũ gọi `SubmitResult` cần truyền `submittedAnswer` hợp lệ (cập nhật trong `Phase2GroupATests` / `ExperimentEvaluationP7Tests` ở Batch D/G — chỉ cập nhật input payload test, không giảm assertion bảo mật!).
  3. Đối với task mới tạo trong unit test không có `AnswerValidationType` (mặc định `'NONE'`), giữ tương thích ngược an toàn để không làm gãy các unit test thuần logic sẵn có.
