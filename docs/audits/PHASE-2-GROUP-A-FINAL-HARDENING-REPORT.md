# BÁO CÁO GIA CỐ CUỐI CÙNG PHASE 2 – GROUP A (FINAL HARDENING REPORT)

**Dự án:** Adaptive Dashboard Research  
**Phạm vi:** Gia cố hai hạng mục cuối cho Nhóm A:
1. Xử lý race condition khi `SubmitResult` và `SubmitPostExperimentSurvey` chạy đồng thời trên cùng một `ExperimentSession`.
2. Bảo vệ `ExperimentEvaluationP7Tests` để tuyệt đối không bao giờ fallback hoặc ghi dữ liệu vào PostgreSQL live (`adaptive_dashboard_db`).

---

## 1. PHẠM VI FILE ĐÃ CHỈNH SỬA (CHỈ 3 FILE TRONG PHẠM VI ĐƯỢC DUYỆT)

1. `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`
2. `backend/AdaptiveDashboard.Tests/ExperimentEvaluationP7Tests.cs`
3. `backend/AdaptiveDashboard.Tests/Phase2GroupATests.cs`

*(Xác nhận: 0 file Frontend sửa, 0 SQL migration chạy, 0 kết nối/thay đổi PostgreSQL live, 0 thao tác Git.)*

---

## 2. GIẢI PHÁP GIA CỐ ĐÃ TRIỂN KHAI

### 2.1. Xử lý Race Condition bằng PostgreSQL Row-Level Lock (`SELECT ... FOR UPDATE`)

- **File & Method:** `ExperimentsController.cs` — bổ sung `BeginSessionSerializedTransactionAsync(Guid sessionId, CancellationToken ct)` và áp dụng tại cả 3 endpoint ghi trạng thái phiên:
  - `SubmitResult` (`POST /api/experiments/results`)
  - `SubmitPostExperimentSurvey` (`POST /api/experiments/sessions/{sessionId}/survey`)
  - `CompleteExperimentSession` (`POST /api/experiments/sessions/{sessionId}/complete`)
- **Cơ chế hoạt động:**
  1. Trước khi tải `ExperimentSession` cùng `Results` và `SurveyResponses`, controller mở transaction (`BeginTransactionAsync`) và khóa hàng tương ứng trên bảng `ExperimentSessions` bằng `SELECT "Id" FROM "ExperimentSessions" WHERE "Id" = {sessionId} FOR UPDATE` (khi `_db.Database.IsRelational()`).
  2. Nếu `SubmitResult` (task cuối cùng) và `SubmitPostExperimentSurvey` (khảo sát cuối cùng) đến đồng thời:
     - Request đến sau bị PostgreSQL giữ tại `FOR UPDATE` cho tới khi request đến trước `SaveChangesAsync` + `CommitAsync` xong.
     - Sau khi lock được nhả, request thứ hai mới đọc `ExperimentSessions` + `Results` + `SurveyResponses` ở `Read Committed`, nên **chắc chắn nhìn thấy bản ghi vừa được request thứ nhất commit**, tính `EvaluateSessionCompletionReadiness` (Mức A) chính xác và chuyển `Status = "COMPLETED"` ngay lập tức (không cần dựa vào `/complete`).
  3. Toàn bộ quy tắc Mức A, chặn `ABORTED` (`409 Conflict`), bảo toàn `CompletedAt` (`??=`), và tính toàn vẹn dữ liệu task/survey được giữ nguyên 100%, không cần Redis hay dịch vụ ngoài.

### 2.2. Bảo vệ `ExperimentEvaluationP7Tests` chống fallback Live DB

- **File & Method:** `ExperimentEvaluationP7Tests.cs` — thêm `IsolatedP7TestDbFactAttribute` và `ExperimentEvaluationP7Tests.ValidateIsolatedTestConnectionString(string? rawConnectionString)`.
- **Quy tắc bảo vệ:**
  1. Chỉ đọc biến môi trường `ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION`, **gỡ bỏ hoàn toàn** fallback sang `Database=adaptive_dashboard_db`.
  2. Từ chối chạy (SKIP an toàn với thông báo rõ ràng) nếu thiếu biến môi trường, chuỗi kết nối không hợp lệ, hoặc `Database` là `adaptive_dashboard_db`, `postgres`, `template0`, `template1`, hoặc tên `Database` không chứa `"test"` / `"isolated"`.
  3. Trong `InitializeAsync()`, nếu `_connectionString` rỗng thì return ngay — **không mở kết nối DB, không gọi `AcademicP2Seeder`, không chạy DDL**. Nhờ đó pure unit test `Test01` vẫn chạy được mà không cần DB, còn `Test02`–`Test06` dùng `[IsolatedP7TestDbFact]` tự động SKIP an toàn.
  4. Không thay đổi bất kỳ assertion nào của `Test01`–`Test06`.

---

## 3. KIỂM THỬ BỔ SUNG & KẾT QUẢ BUILD / TEST

### 3.1. Các test mới bổ sung trong `Phase2GroupATests.cs`

- `Unit08_ExperimentsController_SerializesSessionMutationsWithRowLevelLock` (DB-free): xác minh `ExperimentsController.cs` dùng `BeginTransactionAsync` + `FOR UPDATE` tại cả 3 điểm `SubmitResult`, `SubmitPostExperimentSurvey`, `CompleteExperimentSession`.
- `Unit09_P7Tests_RefusesLiveOrNonIsolatedDatabase_And_HasNoLiveFallback` (DB-free): xác minh `ValidateIsolatedTestConnectionString` từ chối `null`, `adaptive_dashboard_db`, `production_research_db` và chấp nhận `adaptive_dashboard_test_isolated`.
- `Integration04_ConcurrentSubmitResultAndSubmitSurvey_FinalPair_TransitionsToCompleted_AndPreservesAbortedAndCompletedAt` (`[IsolatedTestDbFact]`): mô phỏng bắn đồng thời cặp request cuối (`SubmitResult` + `SubmitPostExperimentSurvey`), kiểm tra `COMPLETED`, kiểm tra `CompletedAt` bất biến, kiểm tra `ABORTED` không bị ghi đè khi gọi đồng thời, và kiểm tra thiếu task/survey không chuyển `COMPLETED`.

### 3.2. Kết quả Build

| Thành phần | Lệnh | Kết quả |
|---|---|---|
| **Backend + Tests (.NET 10)** | `dotnet build backend\AdaptiveDashboard.sln --no-restore -m:1 -nr:false -p:UseSharedCompilation=false` | **PASS** — `0 Error(s)` |
| **Frontend** | Kiểm tra `LastWriteTime` trong `frontend/src` | **0 file Frontend bị sửa** |

### 3.3. Kết quả Test Suite

Lệnh chạy:
```powershell
dotnet test backend\AdaptiveDashboard.Tests\AdaptiveDashboard.Tests.csproj --no-build --filter "FullyQualifiedName~Phase1UnitTests|FullyQualifiedName~Phase2UnitTests|FullyQualifiedName~Phase2GroupATests|FullyQualifiedName~Phase1RbacDataScopeTests|FullyQualifiedName~RealAccountAndSecurityUnitTests|FullyQualifiedName~ExperimentEvaluationP7Tests" --verbosity normal
```

**Tổng hợp:** **60 tests — 43 PASS / 0 FAIL / 17 SKIPPED**

| Bộ kiểm thử | PASS | FAIL | SKIPPED | Ghi chú |
|---|---:|---:|---:|---|
| `Phase2GroupATests` (DB-free Unit) | **9** | 0 | 0 | `Unit01`–`Unit09` PASS (bao gồm kiểm tra `FOR UPDATE` lock & bảo vệ P7). |
| `ExperimentEvaluationP7Tests` (Unit) | **1** | 0 | 0 | `Test01_Unit_Sus_NasaTlx_And_TrustScore_Formulas_MatchResearchStandards` PASS không cần DB. |
| `Phase1UnitTests` (Regression) | **16** | 0 | 0 | PASS |
| `Phase2UnitTests` (Regression) | **4** | 0 | 0 | PASS |
| `RealAccountAndSecurityUnitTests` (Regression) | **13** | 0 | 0 | PASS |
| `ExperimentEvaluationP7Tests` (`[IsolatedP7TestDbFact]`) | 0 | 0 | **5** | `Test02`–`Test06` **SKIPPED an toàn** vì chưa đặt `ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION` (live DB được bảo vệ). |
| `Phase2GroupATests` (`[IsolatedTestDbFact]`) | 0 | 0 | **4** | `Integration01`–`Integration04` **SKIPPED an toàn** vì chưa đặt `ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION`. |
| `Phase1RbacDataScopeTests` (`[IsolatedTestDbFact]`) | 0 | 0 | **8** | `Scenario01`–`Scenario08` **SKIPPED an toàn** vì chưa đặt `ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION`. |

---

## 4. TRẠNG THÁI CHỜ BƯỚC TIẾP THEO

- Code Backend và Tests cho Phase 2 – Group A đã sẵn sàng và được gia cố đầy đủ.
- Dừng lại chờ anh review báo cáo trước khi chuẩn bị isolated PostgreSQL test database để chạy xác nhận 17 integration tests đang SKIPPED.
