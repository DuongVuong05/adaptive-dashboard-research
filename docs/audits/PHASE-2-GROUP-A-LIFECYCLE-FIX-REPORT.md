# BÁO CÁO SỬA BỔ SUNG VÒNG ĐỜI `ExperimentSession` (PHASE 2 – GROUP A, MỨC A)

**Dự án:** Adaptive Dashboard Research  
**Phạm vi:** Chuẩn hóa điều kiện chuyển trạng thái `COMPLETED` của `ExperimentSession` theo thiết kế within-subject **Mức A** (3 điều kiện `D0`, `D1`, `D2`).  
**Tình trạng:** Đã triển khai trên Backend & Tests; **0 file Frontend sửa**, **0 SQL migration chạy**, **0 thay đổi PostgreSQL live**.

---

## 1. DANH SÁCH FILE THAY ĐỔI (CHỈ 2 FILE TRONG PHẠM VI ĐƯỢC DUYỆT)

1. `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`
   - Bổ sung bộ đánh giá điều kiện hoàn thành Mức A: `RequiredTaskDescriptor`, `TaskResultDescriptor`, `SessionCompletionReadiness`, `GetActiveRequiredTasksForRoleAsync`, `EvaluateSessionCompletionReadiness`, `DetermineSessionStatusAfterActivity`.
   - Cập nhật `SubmitResult` (`POST /api/experiments/results`), `SubmitPostExperimentSurvey` (`POST /api/experiments/sessions/{sessionId}/survey`) và `CompleteExperimentSession` (`POST /api/experiments/sessions/{sessionId}/complete`).
2. `backend/AdaptiveDashboard.Tests/Phase2GroupATests.cs`
   - Cập nhật `Unit02_LevelAReadiness_RequiresAllActiveTasksAcrossD0D1D2_And_AllThreeSurveys`, `Unit03_LevelAReadiness_BlocksPartialCondition_IncompleteResult_EmptyTasks_And_Aborted`.
   - Cập nhật `Integration01_MultiConditionSurveys_D0_D1_D2_Duplicate409_StatusTransitions_AndGetByCondition` và `Integration02_TasksFirstThenSurveys_ExplicitCompleteIdempotent_NonOwner403_AndAborted409` để bao phủ đầy đủ 12 kịch bản bắt buộc.

*(Xác nhận: Không chỉnh sửa bất kỳ file nào trong `frontend/`, `Data/SqlMigrations/`, `Seeding/` hoặc dữ liệu lịch sử.)*

---

## 2. SO SÁNH LOGIC TRƯỚC VÀ SAU KHI SỬA

| Thành phần | Trước khi sửa | Sau khi sửa (Mức A) |
|---|---|---|
| **Quy tắc hoàn thành Task** | Chưa kiểm tra `ExperimentTasks` khi chuyển `COMPLETED`. | Lấy toàn bộ `ExperimentTasks` có `IsActive == true` thuộc `session.RoleId` (bắt buộc không rỗng). **Mỗi task** phải có `ExperimentResult` với `IsCompleted == true` ở **cả 3 điều kiện** `D0`, `D1`, `D2` (`T+D0`, `T+D1`, `T+D2`). Không yêu cầu `IsSuccessful == true`. |
| **Chuyển trạng thái hai chiều** | Chỉ `SubmitPostExperimentSurvey` xét chuyển `COMPLETED` dựa trên 3 khảo sát. `SubmitResult` không cập nhật `Status`. | Xử lý **cả 2 chiều**: `SubmitPostExperimentSurvey` (nếu task Mức A đã xong trước đó và khảo sát thứ 3 vừa đủ) và `SubmitResult` (nếu 3 khảo sát đã nộp trước đó và task cuối vừa hoàn thành ở cả 3 điều kiện) đều tự động chuyển `IN_PROGRESS` → `COMPLETED`. Thiếu bất kỳ điều kiện nào → giữ `IN_PROGRESS`. |
| **`SubmitPostExperimentSurvey`** | Nếu phiên `ABORTED` và nộp đủ 3 khảo sát, vẫn có thể nhảy sang `COMPLETED`. | Nếu phiên `Status == "ABORTED"` → trả **`409 Conflict`**, không lưu khảo sát, không đổi trạng thái. Nộp trùng `(sessionId, evaluatedCondition)` tiếp tục trả `409 Conflict`. Không tự động `COMPLETED` khi thiếu task. |
| **`SubmitResult`** | Không kiểm tra phiên `ABORTED`. | Nếu phiên `Status == "ABORTED"` → trả **`409 Conflict`**. Khi hoàn thành đủ task + đủ 3 khảo sát → tự động chuyển `COMPLETED` và gán `CompletedAt ??= DateTimeOffset.UtcNow`. |
| **`CompleteExperimentSession`** | Không kiểm tra `ABORTED`, không kiểm tra task hay khảo sát; luôn ép sang `COMPLETED`. | Giữ strict ownership (`403 Forbidden`). Nếu `ABORTED` → **`409 Conflict`**. Nếu đã `COMPLETED` → **`200 OK` idempotent**, giữ nguyên `CompletedAt`. Nếu thiếu task Mức A hoặc thiếu khảo sát → **`409 Conflict`** kèm `missingTasks` (`"TaskCode:Condition"`) và `missingSurveyConditions`. |

---

## 3. KẾT QUẢ BUILD VÀ KIỂM THỬ

### 3.1. Kết quả Build

| Thành phần | Lệnh | Kết quả |
|---|---|---|
| **Backend + Tests (.NET 10)** | `dotnet build backend\AdaptiveDashboard.sln --no-restore -m:1 -nr:false -p:UseSharedCompilation=false` | **PASS** — `0 Error(s)` (10 cảnh báo sẵn có ở các file khác, không liên quan Nhóm A). |
| **Kiểm tra Frontend không đổi** | Kiểm tra `LastWriteTime` trong `frontend/src` | **0 file Frontend bị sửa**. |

### 3.2. Kết quả Test Suite

Lệnh chạy:
```powershell
dotnet test backend\AdaptiveDashboard.Tests\AdaptiveDashboard.Tests.csproj --no-build --filter "FullyQualifiedName~Phase1UnitTests|FullyQualifiedName~Phase2UnitTests|FullyQualifiedName~Phase2GroupATests|FullyQualifiedName~Phase1RbacDataScopeTests|FullyQualifiedName~RealAccountAndSecurityUnitTests" --verbosity normal
```

**Tổng hợp:** **51 tests — 40 PASS / 0 FAIL / 11 SKIPPED**

| Bộ kiểm thử | PASS | FAIL | SKIPPED | Ghi chú |
|---|---:|---:|---:|---|
| `Phase2GroupATests` (DB-free Unit Tests) | **7** | 0 | 0 | `Unit01`–`Unit07` bao phủ mapping EF Core 1-N, quy tắc Mức A (đủ task thiếu survey, đủ survey thiếu task, đủ cả hai, thiếu 1 điều kiện, `IsCompleted=false`, rỗng task active, `ABORTED`), route/RBAC `/complete`, 0 DDL trong seeder, SQL migrations UP/DOWN. |
| `Phase1UnitTests` (Regression) | **16** | 0 | 0 | Thuật toán A0–A3, `RecencyAwareRanking`, chặn alias giả SASRec, kiểm tra 15 widget. |
| `Phase2UnitTests` (Regression) | **4** | 0 | 0 | Thứ tự D0 vs D1, M5 first-insert preference, M10 RFC-4180 CSV escaping. |
| `RealAccountAndSecurityUnitTests` (Regression) | **13** | 0 | 0 | OTP Admin, xác thực email, khóa demo account, kiểm tra RBAC. |
| `Phase2GroupATests` (`[IsolatedTestDbFact]`) | 0 | 0 | **3** | `Integration01`, `Integration02`, `Integration03` bao phủ đủ 12 kịch bản HTTP + PostgreSQL (cả 2 chiều task-trước/survey-sau, idempotent `/complete`, `409` kèm `missingTasks`/`missingSurveyConditions`, `403`, `ABORTED`). **SKIPPED** do chưa cấu hình biến môi trường `ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION` (bảo vệ PostgreSQL live). |
| `Phase1RbacDataScopeTests` (`[IsolatedTestDbFact]`) | 0 | 0 | **8** | **SKIPPED** cùng cơ chế bảo vệ live DB. |

> **Ghi chú về `ExperimentEvaluationP7Tests`:** Bộ test P7 triển khai `IAsyncLifetime` và mặc định khởi tạo kết nối PostgreSQL (`127.0.0.1:5432`) trong `InitializeAsync()`, nên không được chạy trên môi trường hiện tại (PostgreSQL không bật trong phiên kiểm tra và bị cấm chạm live DB). Để chạy `Integration01`–`Integration03`, `Phase1RbacDataScopeTests` và `ExperimentEvaluationP7Tests`, quản trị viên chỉ cần trỏ `ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION` (và `ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION`) vào một PostgreSQL test cô lập.

---

## 4. TRẠNG THÁI DỪNG CHỜ REVIEW

- Đã hoàn tất sửa vòng đời `ExperimentSession` theo **Mức A** và xuất báo cáo này.
- Dừng tại đây chờ anh review trước khi chuyển sang **Phase 2 – Group B**.
