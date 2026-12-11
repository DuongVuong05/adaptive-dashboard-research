# BÁO CÁO TRIỂN KHAI PHASE 2 – NHÓM A (DATABASE & EXPERIMENT INFRASTRUCTURE)

**Dự án:** Adaptive Dashboard Research  
**Đề tài:** Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng  
**Phạm vi:** Phase 2 – Nhóm A (Multi-condition Surveys `D0/D1/D2`, Session Lifecycle, Manual SQL Migrations, Tách DDL khỏi Startup Seeder)  
**Tài liệu đối chiếu:** `Ke_hoach_NCKH_Adaptive_Dashboard.md`  

---

## 1. XÁC NHẬN TUÂN THỦ CÁC ĐIỀU KIỆN BẮT BUỘC

| Hạng mục kiểm soát | Trạng thái | Bằng chứng xác minh |
|---|---|---|
| **Không sửa bất kỳ file Frontend nào** | **ĐẠT (0 file FE bị sửa)** | `LastWriteTime` mới nhất trong `frontend/src` giữ nguyên từ trước đợt triển khai Nhóm A; không chạm `ExperimentModal.tsx`, `DashboardGrid.tsx`, `InteractionDrawer.tsx`, `App.tsx`, `Sidebar.tsx` hoặc bất kỳ file nào trong `frontend/`. |
| **Không chạy migration trên PostgreSQL live** | **ĐẠT (0 lệnh SQL thực thi trên live DB)** | Toàn bộ 6 file SQL chỉ được tạo trong `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/`, chưa chạy trên `adaptive_dashboard_db`. |
| **Không reset / DROP TABLE / xóa dữ liệu cũ** | **ĐẠT** | Các script UP/DOWN không chứa `DROP TABLE`, `TRUNCATE`, `DELETE FROM "ExperimentSurveyResponses"`. Script DOWN chặn rollback bằng `RAISE EXCEPTION` nếu có phiên đã chứa `> 1` khảo sát. |
| **Gỡ bỏ hoàn toàn DDL khỏi startup seeder** | **ĐẠT** | `AcademicP2Seeder.EnsureSchemaAndSeedAsync()` đã gỡ toàn bộ `additiveDdl` (bao gồm `IX_ExperimentSurveyResponses_ExperimentSessionId` và mọi `ALTER TABLE` / `CREATE TABLE`), xác nhận bằng `Select-String` và Unit Test `Unit06_AcademicP2Seeder_ContainsZeroStartupDdlStatements`. |
| **Không triển khai Nhóm C, D, E, F ngoài phạm vi** | **ĐẠT** | Chỉ chỉnh sửa Backend Nhóm A, SQL migrations, Tests và báo cáo này. |
| **Không commit / push / reset / checkout / stash Git** | **ĐẠT** | Trạng thái Git không thay đổi nhánh hay lịch sử. |

---

## 2. DANH SÁCH FILE ĐÃ CHỈNH SỬA VÀ TẠO MỚI TRONG NHÓM A

### 2.1. File mới tạo (7 file)

1. `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Preflight_InspectSchemaAndData.sql`  
   Script **read-only** (`SELECT` only) kiểm tra schema hiện tại, giá trị `EvaluatedCondition` không hợp lệ/NULL, cặp trùng `(ExperimentSessionId, EvaluatedCondition)`, giá trị `ModelName` hiện có và phân bố khảo sát theo phiên trước khi chạy migration.
2. `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Baseline_P2_P7_Security_Bootstrap.sql`  
   Lưu trữ toàn bộ DDL nền tảng P2/P7/Security trước đây nằm trong `AcademicP2Seeder.cs` (đã cập nhật chỉ mục khảo sát sang composite unique `IX_ExperimentSurveyResponses_Session_Condition`) dành riêng cho việc dựng mới môi trường sạch.
3. `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Phase1_Phase2_PrerequisiteSchema_Up.sql`  
   Migration thủ công có transaction (`BEGIN; ... COMMIT;`) cho các thay đổi schema tiền đề Phase 1/2 từng nằm trong seeder (`CK_Recommendations_ModelName` hỗ trợ `RecencyAwareRanking`, `ExperimentSessions.ExperimentPhase`, `ExperimentSessions.ShowExplanations`, `CK_ExperimentSessions_ExperimentPhase`).
4. `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Phase1_Phase2_PrerequisiteSchema_Down.sql`  
   Rollback an toàn có guard (từ chối rollback bằng `RAISE EXCEPTION` nếu đã tồn tại dữ liệu `RecencyAwareRanking` hoặc `ExperimentPhase = 'PILOT'` hoặc `ShowExplanations = false`).
5. `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/001_GroupA_MultiConditionSurveys_Up.sql`  
   Migration thủ công có transaction cho Nhóm A: kiểm tra tiền điều kiện dữ liệu, thêm `CK_ExperimentSurveyResponses_EvaluatedCondition`, xóa unique index 1-1 cũ `IX_ExperimentSurveyResponses_ExperimentSessionId`, tạo composite unique index `IX_ExperimentSurveyResponses_Session_Condition` trên `("ExperimentSessionId", "EvaluatedCondition")`.
6. `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/001_GroupA_MultiConditionSurveys_Down.sql`  
   Rollback an toàn có guard: **từ chối rollback bằng `RAISE EXCEPTION`** nếu có bất kỳ phiên nào sở hữu `> 1` khảo sát (tuyệt đối không xóa dữ liệu người tham gia); chỉ khôi phục lại index 1-1 cũ khi tất cả các phiên có tối đa 1 bản ghi khảo sát.
7. `backend/AdaptiveDashboard.Tests/Phase2GroupATests.cs`  
   Bộ kiểm thử tự động Nhóm A gồm **7 DB-free Unit Tests** (kiểm tra EF Core 1-N mapping/index/constraint, quy tắc trạng thái session, chuẩn hóa condition, route/RBAC `/complete`, không còn DDL trong seeder, tính an toàn của 6 file SQL migration) và **3 Isolated-DB Integration Tests** (`[IsolatedTestDbFact]`).

### 2.2. File đã chỉnh sửa (5 file Backend & Tests, 0 file Frontend)

1. `backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs`  
   Chuyển navigation `ExperimentSession.SurveyResponse` (1-1) thành `ICollection<ExperimentSurveyResponse> SurveyResponses { get; set; } = new List<ExperimentSurveyResponse>();` (1-N).
2. `backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs`  
   - Cập nhật mapping `ExperimentSurveyResponse` sang `.HasOne(sr => sr.ExperimentSession).WithMany(s => s.SurveyResponses)`.
   - Thêm check constraint `CK_ExperimentSurveyResponses_EvaluatedCondition` (`"EvaluatedCondition" IN ('D0', 'D1', 'D2')`).
   - Thay unique index 1-1 trên `ExperimentSessionId` bằng composite unique index `IX_ExperimentSurveyResponses_Session_Condition` trên `(ExperimentSessionId, EvaluatedCondition)`.
3. `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`  
   - Bổ sung `RequiredExperimentConditions`, `TryNormalizeSurveyCondition`, `DetermineSessionStatusAfterSurvey`.
   - Cập nhật `POST /api/experiments/sessions/{sessionId}/survey` hỗ trợ nộp riêng từng điều kiện `D0`, `D1`, `D2` trong cùng một phiên; trả `409 Conflict` khi trùng `(sessionId, evaluatedCondition)`; giữ `Status = "IN_PROGRESS"` sau khảo sát thứ 1 và thứ 2, chỉ tự động chuyển `COMPLETED` khi đủ cả 3 điều kiện `D0, D1, D2`.
   - Bổ sung endpoint tường minh `POST /api/experiments/sessions/{sessionId}/complete` với kiểm tra quyền sở hữu phiên nghiêm ngặt (`403 Forbidden` nếu người dùng khác gọi).
   - Cập nhật `GET /api/experiments/sessions/{sessionId}/survey?condition=D0|D1|D2` và `GET /api/experiments/sessions/me/survey-status?condition=D0|D1|D2` tương thích ngược 100% khi bỏ qua `condition` và bổ sung trường additive (`submittedConditions`, `remainingConditions`, `submittedSurveyCount`, `allConditionsSubmitted`, `surveys[]`).
4. `backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs`  
   Gỡ bỏ toàn bộ khối `const string additiveDdl = @"...";` và `await db.Database.ExecuteSqlRawAsync(additiveDdl, ct);` khỏi `EnsureSchemaAndSeedAsync()`. Seeder giờ **chỉ thực hiện data seeding idempotent**, không thay đổi schema khi Backend khởi động.
5. `backend/AdaptiveDashboard.Tests/ExperimentEvaluationP7Tests.cs`  
   Cập nhật dòng 327 của `Test04_P72_SubmitPostExperimentSurvey_ComputesExactScores_PersistsAndBlocksDuplicate` để xác nhận sau khi nộp 1 khảo sát `D2`, `sessionStatus` giữ `"IN_PROGRESS"` (thay vì tự động `"COMPLETED"` như mô hình 1-1 cũ), đồng thời giữ nguyên kiểm tra nộp trùng trả `409 Conflict`.

---

## 3. ĐỐI CHIẾU SCHEMA TRƯỚC VS SAU NHÓM A

| Thành phần Schema | Trước Nhóm A | Sau Nhóm A |
|---|---|---|
| Quan hệ `ExperimentSession` – `ExperimentSurveyResponse` | 1 – 1 (`SurveyResponse?`) | **1 – N** (`ICollection<ExperimentSurveyResponse> SurveyResponses`) |
| Unique Index trên `ExperimentSurveyResponses` | `IX_ExperimentSurveyResponses_ExperimentSessionId` trên `("ExperimentSessionId")` (chặn nộp khảo sát thứ 2 trong cùng session) | `IX_ExperimentSurveyResponses_Session_Condition` trên `("ExperimentSessionId", "EvaluatedCondition")` (cho phép tối đa 1 bản ghi cho mỗi cặp phiên – điều kiện) |
| Check Constraint `EvaluatedCondition` | Chưa có ở mức DB | `CK_ExperimentSurveyResponses_EvaluatedCondition`: `"EvaluatedCondition" IN ('D0', 'D1', 'D2')` |
| Trạng thái `ExperimentSession` sau khảo sát đầu tiên | Tự động chuyển `COMPLETED` ngay sau khảo sát 1 | Giữ `IN_PROGRESS` sau khảo sát 1 hoặc 2; tự động `COMPLETED` khi đủ cả `D0, D1, D2` **hoặc** khi người tham gia gọi `POST /api/experiments/sessions/{sessionId}/complete` |
| Cơ chế thực thi DDL | Chạy ngầm `additiveDdl` mỗi lần Backend khởi động trong `AcademicP2Seeder.cs` | **0 DDL tại startup**. Tách hoàn toàn sang các script SQL thủ công có transaction UP/DOWN dưới `Data/SqlMigrations/` |

---

## 4. BẢO TOÀN DỮ LIỆU KHẢO SÁT CŨ & TƯƠNG THÍCH NGƯỢC

1. **Dữ liệu hiện có trên PostgreSQL live** (đối chiếu báo cáo `results/P8-DATA-QUALITY-REPORT.md`):
   - `ExperimentSessions`: 9 bản ghi.
   - `ExperimentSurveyResponses`: 3 bản ghi (đều có `EvaluatedCondition = 'D2'`, 0 giá trị NULL, 0 bản ghi trùng, 0 bản ghi mồ côi).
   - Việc nới lỏng unique index từ `("ExperimentSessionId")` sang `("ExperimentSessionId", "EvaluatedCondition")` là **thuần túy mở rộng (lossless)** — toàn bộ 3 bản ghi khảo sát cũ được giữ nguyên ID, điểm SUS/NASA-TLX/Trust, JSON gốc và dấu thời gian.
2. **Tương thích ngược với Frontend hiện tại (0 chỉnh sửa FE):**
   - `ExperimentModal.tsx` hiện gọi `getMySurveyStatus()`, `submitSurvey()`, `getSessionSurvey()` không truyền `?condition=`.
   - Khi bỏ qua `condition`:
     - `POST /api/experiments/sessions/{sessionId}/survey` vẫn nhận `evaluatedCondition` (hoặc fallback về `session.CurrentCondition` / `'D2'`) và trả đầy đủ các trường cũ (`success`, `surveyId`, `sessionId`, `participantCode`, `evaluatedCondition`, `susScore`, `nasaTlxScore`, `nasaScoringMethod`, `trustScore`, `satisfactionScore`, `sessionStatus`, `submittedAt`, `message`) kèm các trường mở rộng.
     - `GET /api/experiments/sessions/{sessionId}/survey` trả bản ghi khảo sát gần nhất theo đúng cấu trúc JSON cũ (`sus`, `nasaTlx`, `trust`, `generalComment`, `submittedAt`) kèm thêm `submittedConditions` và mảng `surveys[]`.
     - `GET /api/experiments/sessions/me/survey-status` giữ nguyên toàn bộ thuộc tính JSON cũ (`hasSession`, `hasSubmittedSurvey`, `susScore`, `nasaTlxScore`, `trustScore`, ...) kèm các thuộc tính mở rộng.
   - Endpoint M10 `GET /api/experiments/metrics` truy vấn trực tiếp bảng `ExperimentSurveyResponses`, nên tất cả các khảo sát `D0`, `D1`, `D2` của cùng một phiên tự động xuất hiện đầy đủ trong JSON/CSV (`?dataset=surveys`) và thống kê `summary` theo từng điều kiện.

---

## 5. KẾT QUẢ BUILD VÀ KIỂM THỬ

### 5.1. Kết quả Build

| Thành phần | Lệnh thực thi | Kết quả |
|---|---|---|
| **Backend + Tests (.NET 10)** | `dotnet build backend\AdaptiveDashboard.sln --no-restore -m:1 -nr:false -p:UseSharedCompilation=false` | **PASS** — `0 Error(s)` (4 cảnh báo NuGet `NU1902`/`NU1903` có sẵn của `System.Security.Cryptography.Pkcs`, không liên quan Nhóm A). |
| **Frontend (React + TypeScript + Vite)** | `npm --prefix frontend run build` (chỉ đọc, 0 file FE sửa) | **PASS** — `tsc -b && vite build` thành công (`✓ built in 11.62s`). |

### 5.2. Kết quả chạy Test Suite

Lệnh chạy:
```powershell
dotnet test backend\AdaptiveDashboard.Tests\AdaptiveDashboard.Tests.csproj --no-build --filter "FullyQualifiedName~Phase1UnitTests|FullyQualifiedName~Phase2UnitTests|FullyQualifiedName~Phase2GroupATests|FullyQualifiedName~Phase1RbacDataScopeTests|FullyQualifiedName~RealAccountAndSecurityUnitTests" --verbosity normal
```

**Tổng hợp kết quả:** **51 tests — 40 PASS / 0 FAIL / 11 SKIPPED**

| Bộ kiểm thử | PASS | FAIL | SKIPPED | Chi tiết / Lý do |
|---|---:|---:|---:|---|
| `Phase2GroupATests` (DB-free Unit Tests) | **7** | 0 | 0 | `Unit01` (EF Core 1-N FK, `IX_ExperimentSurveyResponses_Session_Condition`, gỡ index 1-1 cũ, `CK_ExperimentSurveyResponses_EvaluatedCondition`), `Unit02`–`Unit03` (trạng thái `IN_PROGRESS` sau 1–2 khảo sát, chỉ `COMPLETED` khi đủ `D0/D1/D2`), `Unit04` (`TryNormalizeSurveyCondition`), `Unit05` (route & RBAC `/complete`), `Unit06` (0 DDL trong `AcademicP2Seeder.cs`), `Unit07` (tồn tại & tính an toàn transaction/rollback của 6 file SQL migration). |
| `Phase1UnitTests` (Regression) | **16** | 0 | 0 | Thuật toán A0–A3, `RecencyAwareRanking`, chặn alias giả SASRec, kiểm tra 15 widget. |
| `Phase2UnitTests` (Regression) | **4** | 0 | 0 | Thứ tự D0 vs D1, M5 first-insert preference, M10 RFC-4180 CSV escaping. |
| `RealAccountAndSecurityUnitTests` (Regression) | **13** | 0 | 0 | OTP Admin, xác thực email, khóa demo account, kiểm tra RBAC. |
| `Phase2GroupATests` (`[IsolatedTestDbFact]`) | 0 | 0 | **3** | `Integration01` (nộp D0 -> 409 trùng D0 -> D1 -> D2 -> COMPLETED -> GET `?condition=`), `Integration02` (`/complete` owner 200 vs người khác 403), `Integration03` (đọc khảo sát D2 cũ tương thích ngược). **SKIPPED có chủ đích** vì biến môi trường `ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION` chưa được trỏ sang PostgreSQL test cô lập (bảo vệ tuyệt đối `adaptive_dashboard_db` live). |
| `Phase1RbacDataScopeTests` (`[IsolatedTestDbFact]`) | 0 | 0 | **8** | **SKIPPED có chủ đích** cùng cơ chế bảo vệ live DB như trên. |

> **Ghi chú trung thực:** Các bài kiểm thử tích hợp HTTP + PostgreSQL (`Integration01`–`Integration03` và `ExperimentEvaluationP7Tests`) **chưa được thực thi trên live DB** theo đúng ràng buộc cấm chạm PostgreSQL live. Sau khi quản trị viên dựng isolated test DB, chỉ cần đặt biến môi trường `ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION` để chạy đầy đủ 11 integration tests này.

---

## 6. QUY TRÌNH THỰC THI THỦ CÔNG CHỜ QUẢN TRỊ VIÊN / CHỦ DỰ ÁN

Trước khi khởi động Backend bản mới với PostgreSQL live `adaptive_dashboard_db`, quản trị viên thực hiện đúng thứ tự sau:

### Bước 1 – Sao lưu (Backup) PostgreSQL live
```powershell
pg_dump -U postgres -h localhost -d adaptive_dashboard_db -F c -f adaptive_dashboard_db_pre_groupA_backup.dump
```

### Bước 2 – Kiểm tra tiền điều kiện (Read-only Preflight)
```powershell
psql -U postgres -h localhost -d adaptive_dashboard_db -f backend\AdaptiveDashboard.Backend\Data\SqlMigrations\000_Preflight_InspectSchemaAndData.sql
```
Xác nhận:
- `invalid_condition_count = 0`
- Không có cặp `(ExperimentSessionId, EvaluatedCondition)` trùng lặp.
- Kiểm tra xem các cột/constraint tiền đề Phase 1/2 (`ExperimentPhase`, `ShowExplanations`, `CK_Recommendations_ModelName`) đã tồn tại chưa.

### Bước 3 – Áp dụng SQL Migration UP thủ công
```powershell
# 3a. Đảm bảo schema tiền đề Phase 1/2 (idempotent, an toàn chạy lại)
psql -U postgres -h localhost -d adaptive_dashboard_db -v ON_ERROR_STOP=1 -f backend\AdaptiveDashboard.Backend\Data\SqlMigrations\000_Phase1_Phase2_PrerequisiteSchema_Up.sql

# 3b. Áp dụng Nhóm A: chuyển unique index khảo sát sang composite (Session, Condition)
psql -U postgres -h localhost -d adaptive_dashboard_db -v ON_ERROR_STOP=1 -f backend\AdaptiveDashboard.Backend\Data\SqlMigrations\001_GroupA_MultiConditionSurveys_Up.sql
```

### Bước 4 – (Tùy chọn) Rollback nếu cần quay lại schema 1-1
```powershell
psql -U postgres -h localhost -d adaptive_dashboard_db -v ON_ERROR_STOP=1 -f backend\AdaptiveDashboard.Backend\Data\SqlMigrations\001_GroupA_MultiConditionSurveys_Down.sql
```
*(Nếu đã có phiên lưu từ 2 khảo sát trở lên, script sẽ dừng an toàn với `RAISE EXCEPTION` và không xóa dữ liệu nào.)*

### Bước 5 – (Khuyến nghị) Chạy Integration Tests trên Isolated Test Database
```powershell
$env:ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION = "Host=localhost;Port=5432;Database=adaptive_dashboard_test_isolated;Username=postgres;Password=<TEST_PASSWORD>"
dotnet test backend\AdaptiveDashboard.Tests\AdaptiveDashboard.Tests.csproj --filter "FullyQualifiedName~Phase2GroupATests|FullyQualifiedName~Phase1RbacDataScopeTests" --verbosity normal
```
