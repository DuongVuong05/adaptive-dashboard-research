# PHASE 2 FINAL ROOT-CAUSE AUDIT (READ-ONLY)

**Dự án:** Adaptive Dashboard Research  
**Phạm vi:** Đánh giá toàn diện Giai đoạn 2 (Backend, Frontend, Database, Automated Tests, và truy nguyên 16 test FAIL trên isolated PostgreSQL test DB).  
**Chế độ thực hiện:** **READ-ONLY** — 0 file code/test/migration bị sửa, 0 thao tác lên DB live, 0 Git commit/push.

---

## 1. EXECUTIVE SUMMARY

Giai đoạn 2 của **Adaptive Dashboard Research** đã hoàn thành phần lõi **Backend + Database Schema + Migrations + Research UI (M5/M10) + Unit Tests (44/44 unit/non-fixture tests PASS)**, tuy nhiên **chưa đủ bằng chứng nghiệm thu End-to-End (HTTP + PostgreSQL)** để đóng băng hoàn toàn Giai đoạn 2 vì **16 integration tests đang bị chặn (`BLOCKED` / `FAIL`) bởi đúng 2 lỗi thuộc Test Infrastructure (không phải lỗi nghiệp vụ Production)**:

1. **Root Cause #1 (Test Auth Fixture — 11 tests FAIL):** `AcademicP2Seeder.EnsureSchemaAndSeedAsync()` khóa toàn bộ demo accounts (`IsActive = false`, `AccountStatus = 'DEMO_DISABLED'`) theo chính sách bảo mật Real Account, nhưng test fixtures của `Phase2GroupATests` và `Phase1RbacDataScopeTests` vẫn ký JWT cho các tài khoản demo đã bị vô hiệu hóa này.
2. **Root Cause #2 (Test DI & Auth Fixture — 5 tests FAIL):** `ExperimentEvaluationP7Tests.InitializeAsync()` chưa đăng ký `IEmailService` vào DI container (trong khi `Program.cs:225` production có đăng ký đầy đủ), đồng thời `Test02–06` cũng gọi `/api/auth/login` bằng demo accounts đã bị khóa `DEMO_DISABLED`.

Về phía **Frontend**, hai màn hình nghiên cứu **M5 Preference Inspector** (`InteractionDrawer.tsx`) và **M10 Research Dashboard** (`ResearchDashboardView.tsx`) đã kết nối dữ liệu thật với Backend; riêng **luồng UI thực nghiệm trong `ExperimentModal.tsx`** (chọn điều kiện khảo sát `D0/D1/D2`, gọi `/complete`, toggle `ShowExplanations` / `ExperimentPhase`) chưa được triển khai vì nằm ngoài phạm vi Group A (thuộc Group B/C).

---

## 2. BẢNG TỔNG HỢP PASS / PARTIAL / FAIL / BLOCKED (NHÓM A–F)

| Nhóm | Hạng mục kiểm toán | Phân loại | Bằng chứng kiểm chứng & Nhận định |
|---|---|---|---|
| **A. Experiment Infrastructure** | Multi-condition Survey `D0/D1/D2` + Composite Unique Index `(SessionId, EvaluatedCondition)` | **PARTIAL** | Code EF Core, `ApplicationDbContext.cs`, `ExperimentsController.cs` và SQL migration UP/DOWN đã triển khai đầy đủ; `Unit01`–`Unit09` PASS (9/9) và SQL migration chạy `COMMIT` thành công trên isolated DB. Tuy nhiên `Integration01–03` bị chặn bởi Test Auth Fixture nên chưa có bằng chứng HTTP+DB end-to-end. |
| **A. Experiment Infrastructure** | `SubmitResult`, `SubmitPostExperimentSurvey`, `CompleteExperimentSession`, quy tắc Mức A (`T × {D0,D1,D2}`), `ABORTED` / `COMPLETED` lifecycle | **PARTIAL** | Logic 2 chiều, kiểm tra Mức A theo `session.RoleId`, chặn `ABORTED` (`409`), bảo toàn `CompletedAt`, idempotent `/complete` đã được verify qua `Unit02`–`Unit05` (PASS). Chưa có bằng chứng HTTP+DB end-to-end do `Integration01–02` bị chặn ở Auth Fixture. |
| **A. Experiment Infrastructure** | Concurrency & Transaction `SELECT ... FOR UPDATE` | **BLOCKED** | `BeginSessionSerializedTransactionAsync` (`ExperimentsController.cs`) đã cài đặt `BeginTransactionAsync` + `SELECT "Id" FROM "ExperimentSessions" WHERE "Id" = {sessionId} FOR UPDATE` ở cả 3 điểm mutation (`Unit08` PASS). Nhưng `Integration04` bị dừng ngay tại `StartSession` do Auth Fixture nên chưa thực thi tới `Task.WhenAll`. |
| **B. Research Conditions** | Backend `D0` (fixed `Code ASC`) / `D1` (`RolePriorityOrder ASC`) / `D2` (Adaptive) & `ShowExplanations` | **PASS** | `DashboardController.OrderWidgetsForMode` và `ExperimentSession` (`ExperimentPhase`, `ShowExplanations`) đã triển khai và được verify bởi `Phase2UnitTests` (4/4 PASS). |
| **B. Research Conditions** | Tính nhất quán Backend vs Frontend (`ExperimentModal.tsx` với multi-condition `D0/D1/D2`, `/complete`, `ShowExplanations`) | **FAIL (Chưa triển khai phần FE Group B/C)** | `experimentService.ts` đã khai báo `experimentPhase` & `showExplanations`, nhưng `ExperimentModal.tsx` vẫn chỉ gọi `submitSurvey` 1 lần không chọn condition, chưa gọi `/complete`, chưa có UI toggle `ShowExplanations`/`ExperimentPhase` (do bị khóa phạm vi không sửa FE trong Group A). |
| **C. Research UI** | M5 Preference Inspector (`InteractionDrawer.tsx`) & M10 Research Dashboard (`ResearchDashboardView.tsx`) | **PASS** | Đọc code xác nhận kết nối 100% API thật (`/api/preferences/me`, `/api/interactions/me`, `/api/experiments/metrics`, CSV export), không dùng mock tĩnh; Frontend build PASS (`tsc -b && vite build`). |
| **D. RBAC & Data Scope** | Leadership / Lecturer / Student Data Scope Isolation | **BLOCKED** | Code kiểm soát scope đã triển khai từ Phase 1 (`Scenario05` PASS `403` ở `[Authorize]`, `Phase1UnitTests` 16/16 PASS). Tuy nhiên `Scenario01–04, 06–08` bị chặn ngay ở `GetVerifiedUserAndRoleAsync` do Test Auth Fixture dùng tài khoản demo đã bị vô hiệu hóa. |
| **E. P7 & Evaluation** | Công thức SUS / NASA-TLX / Trust Score (`Test01`) | **PASS** | `ExperimentEvaluationP7Tests.Test01` PASS thực tế. |
| **E. P7 & Evaluation** | P7 HTTP + DB (`Test02–06`: feedback, survey, security 403, export metrics) | **BLOCKED** | 5/5 tests bị chặn ngay tại `LoginAndGetTokenAsync` do Test Host thiếu DI `IEmailService` và dùng demo accounts bị vô hiệu hóa. |
| **F. Database** | Schema, Migrations UP/DOWN, tách DDL khỏi `AcademicP2Seeder`, khả năng tái lập Isolated Test DB | **PASS** | Đã dựng thành công `adaptive-dashboard-postgres-test` (`postgres:16-alpine`, volume `adaptive_dashboard_test_data`, port `127.0.0.1:5443`), áp dụng `schema.sql` → `000_Baseline` → `000_Prerequisite_Up` → `001_GroupA_Up` (`COMMIT`, 0 lỗi), xác nhận 0 DDL trong `AcademicP2Seeder.cs` (`Unit06` PASS). *(Lưu ý vận hành: trên Windows PowerShell 5.1 cần dùng `psql -f` / `docker cp`, không pipe `Get-Content` để tránh hỏng UTF-8).* |

---

## 3. TRUY NGUYÊN CHI TIẾT 16 TEST FAIL (CALL STACK & PHÂN LOẠI GỐC)

Mọi kết quả dưới đây trích xuất trực tiếp từ log chạy thực tế (`steps/558/output.txt`, tổng 60 tests: **44 PASS / 16 FAIL / 0 SKIPPED**).

| # | Tên Test | File & Vị trí thất bại | Call Stack / Lỗi thực tế | Phân loại lỗi | Đã chạy tới Business Logic? | Bằng chứng lỗi Production? | Khắc phục tối thiểu |
|---|---|---|---|---|---|---|---|
| 1 | `Integration01_MultiConditionSurveys_...` | `Phase2GroupATests.cs:545` | `Assert.Equal(OK, InternalServerError)` ← `UnauthorizedAccessException` tại `TokenRevocationService.cs:142` (`GetVerifiedUserAndRoleAsync`) gọi từ `ExperimentsController.StartSession:240` | **Test Auth Fixture** | **Chưa** | **Không** (Production khóa demo account `DTC245200671` đúng thiết kế) | Tạo/dùng tài khoản test active riêng (`IsActive=true`, `IsDemoAccount=false`) trong test fixture |
| 2 | `Integration02_TasksFirstThenSurveys_...` | `Phase2GroupATests.cs:669` | `JsonException` (body rỗng vì `POST /sessions` trả `500`) ← `UnauthorizedAccessException` tại `TokenRevocationService.cs:142` | **Test Auth Fixture** | **Chưa** | **Không** | Như #1 |
| 3 | `Integration03_LegacySingleConditionSurvey_...` | `Phase2GroupATests.cs:798` | `HttpRequestException: 500` ← `UnauthorizedAccessException` tại `TokenRevocationService.cs:142` gọi từ `GetPostExperimentSurvey:1159` | **Test Auth Fixture** | **Chưa** | **Không** | Như #1 |
| 4 | `Integration04_ConcurrentSubmitResultAndSubmitSurvey_...` | `Phase2GroupATests.cs:822` | `JsonException` (body rỗng vì `POST /sessions` trả `500`) ← `UnauthorizedAccessException` tại `TokenRevocationService.cs:142` | **Test Auth Fixture** | **Chưa** | **Không** | Như #1 |
| 5 | `Scenario01_Student_OverviewWithoutClassCode_...` | `Phase1RbacDataScopeTests.cs:186` | `Assert.Equal(OK, InternalServerError)` ← `UnauthorizedAccessException` tại `TokenRevocationService.cs:142` gọi từ `DashboardController.GetDashboardOverview:814` | **Test Auth Fixture** | **Chưa** | **Không** | Tạo/dùng tài khoản test active riêng (Student/Lecturer/Leadership) trong test fixture |
| 6 | `Scenario02_Student_StatisticsWithoutClassCode_...` | `Phase1RbacDataScopeTests.cs:208` | `Assert.Equal(OK, InternalServerError)` ← `UnauthorizedAccessException` tại `TokenRevocationService.cs:142` gọi từ `GetDashboardStatistics:1290` | **Test Auth Fixture** | **Chưa** | **Không** | Như #5 |
| 7 | `Scenario03_Student_PassingForeignClassCode_...` | `Phase1RbacDataScopeTests.cs:225` | `Assert.Equal(Forbidden, InternalServerError)` ← `UnauthorizedAccessException` tại `TokenRevocationService.cs:142` gọi từ `GetDashboardOverview:814` | **Test Auth Fixture** | **Chưa** | **Không** | Như #5 |
| 8 | `Scenario04_Student_AttemptingToViewOtherStudent...` | `Phase1RbacDataScopeTests.cs:237` | `Assert.Equal(Forbidden, InternalServerError)` ← `UnauthorizedAccessException` tại `TokenRevocationService.cs:142` gọi từ `StudentImportController.GetStudentProfile:205` | **Test Auth Fixture** | **Chưa** | **Không** | Như #5 |
| 9 | `Scenario06_Lecturer_ViewingAssignedClass_...` | `Phase1RbacDataScopeTests.cs:258` | `Assert.Equal(OK, InternalServerError)` ← `UnauthorizedAccessException` tại `TokenRevocationService.cs:142` gọi từ `GetDashboardOverview:814` | **Test Auth Fixture** | **Chưa** | **Không** | Như #5 |
| 10 | `Scenario07_Lecturer_ViewingUnassignedClass_...` | `Phase1RbacDataScopeTests.cs:268` | `Assert.Equal(Forbidden, InternalServerError)` ← `UnauthorizedAccessException` tại `TokenRevocationService.cs:142` | **Test Auth Fixture** | **Chưa** | **Không** | Như #5 |
| 11 | `Scenario08_Leadership_ViewingAggregatedStatistics_...` | `Phase1RbacDataScopeTests.cs:279` | `Assert.Equal(OK, InternalServerError)` ← `UnauthorizedAccessException` tại `TokenRevocationService.cs:142` | **Test Auth Fixture** | **Chưa** | **Không** | Như #5 |
| 12 | `Test02_P71_SubmitExplanationFeedback_...` | `ExperimentEvaluationP7Tests.cs:197` (`Test02:234`) | `Assert.Equal(OK, InternalServerError)` ← `InvalidOperationException: Unable to resolve service for type 'IEmailService' while attempting to activate 'AuthController'` | **Test DI Fixture (+ Test Auth Fixture)** | **Chưa** | **Không** (`Program.cs:225` có đăng ký `IEmailService`) | Đăng ký `NoOpEmailService` trong `InitializeAsync()` + dùng tài khoản test active riêng |
| 13 | `Test03_P71_ValidationAndSecurity_...` | `ExperimentEvaluationP7Tests.cs:197` (`Test03:296`) | Như #12 | **Test DI Fixture (+ Test Auth Fixture)** | **Chưa** | **Không** | Như #12 |
| 14 | `Test04_P72_PostExperimentSurvey_...` | `ExperimentEvaluationP7Tests.cs:197` (`Test04:325`) | Như #12 | **Test DI Fixture (+ Test Auth Fixture)** | **Chưa** | **Không** | Như #12 |
| 15 | `Test05_P72_Security_UserCannotReadOrSubmit...` | `ExperimentEvaluationP7Tests.cs:197` (`Test05:426`) | Như #12 | **Test DI Fixture (+ Test Auth Fixture)** | **Chưa** | **Không** | Như #12 |
| 16 | `Test06_ResearchExport_LeadershipCanRetrieve...` | `ExperimentEvaluationP7Tests.cs:197` (`Test06:455`) | Như #12 | **Test DI Fixture (+ Test Auth Fixture)** | **Chưa** | **Không** | Như #12 |

---

## 4. PHÂN BIỆT LỖI PRODUCTION VS LỖI TEST INFRASTRUCTURE & QUAN HỆ PHỤ THUỘC

- **Lỗi Production Business Logic:** **0 lỗi** được phát hiện.
  - Chính `Program.cs:161–191` đã kiểm tra chặt `IsDemoAccount`, `AccountStatus`, `EmailConfirmed`, `IsActive` trong `JwtBearerEvents.OnTokenValidated` (trả `401 Unauthorized` sạch sẽ) và `Program.cs:225` đã đăng ký `IEmailService`.
  - Việc các test harness tự dựng `WebApplication.CreateBuilder()` tối giản không đăng ký `OnTokenValidated` và không đăng ký `IEmailService` mới khiến lỗi hiện ra dưới dạng `500 InternalServerError` trong môi trường test.
- **Lỗi Test Infrastructure:** **2 nguyên nhân gốc** tạo ra toàn bộ 16 test FAIL:
  1. `RC-TEST-01`: 3 file integration test vẫn sử dụng demo accounts bị `AcademicP2Seeder` khóa (`DEMO_DISABLED`).
  2. `RC-TEST-02`: `ExperimentEvaluationP7Tests.InitializeAsync()` thiếu đăng ký `IEmailService`.
- **Quan hệ phụ thuộc:** `RC-TEST-01` & `RC-TEST-02` đang **chặn toàn bộ bằng chứng thực thi HTTP + PostgreSQL** của Group A (4 tests), RBAC (7 tests) và P7 (5 tests). Chỉ cần gỡ 2 nguyên nhân này trong `backend/AdaptiveDashboard.Tests/` là có thể xác minh toàn bộ 16 integration tests trên `adaptive_dashboard_test_isolated`.

---

## 5. DANH SÁCH CÔNG VIỆC CÒN LẠI (XẾP THEO ƯU TIÊN)

| Mức độ | Công việc | Phạm vi |
|---|---|---|
| **P0 (Bắt buộc trước khi đóng Group A)** | Sửa test fixture của `Phase2GroupATests`, `Phase1RbacDataScopeTests`, `ExperimentEvaluationP7Tests` (tạo tài khoản test active riêng trong isolated DB + đăng ký `NoOpEmailService` cho P7) | Chỉ `backend/AdaptiveDashboard.Tests/` |
| **P0 (Bắt buộc trước khi đóng Group A)** | Chạy lại toàn bộ **60 tests** trên `adaptive_dashboard_test_isolated` (`127.0.0.1:5443`) để xác nhận thực tế 60/60 PASS (đặc biệt `Integration04` concurrency `FOR UPDATE`, `Integration01–03`, `Scenario01–08`, `Test01–06`) | Isolated Test DB |
| **P1 (Bắt buộc trước khi thực nghiệm người dùng – Group B/C)** | Nâng cấp UI `ExperimentModal.tsx` hỗ trợ quy trình within-subject `D0/D1/D2` (chọn condition khảo sát riêng, hiển thị tiến độ task × 3 condition + 3 khảo sát, nút gọi `/complete`, toggle `ShowExplanations`/`ExperimentPhase`) | `frontend/src/` (Group B/C) |
| **P1 (Bắt buộc trước triển khai Live)** | Backup `adaptive_dashboard_db` live và áp dụng thủ công 2 script UP (`000_Phase1_Phase2_PrerequisiteSchema_Up.sql`, `001_GroupA_MultiConditionSurveys_Up.sql`) bằng `psql -f` (UTF-8) | Live PostgreSQL |
| **P2 (Backlog / Không chặn chuyển Giai đoạn 3)** | Bổ sung HTTP integration test riêng cho 3 biên Mức A đã có unit test (`T2:D1` thiếu, `IsCompleted=false`, role 0 active task); chuẩn hóa exception middleware map `UnauthorizedAccessException -> 401` trong test/API; pipeline Python phân tích thống kê (Group F). | Tests / Python scripts |

---

## 6. TIÊU CHÍ NGHIỆM THU TỐI THIỂU & ĐÁNH GIÁ CHUYỂN GIAI ĐOẠN 3

### Tiêu chí nghiệm thu tối thiểu để đóng băng Giai đoạn 2 – Group A:
1. Toàn bộ **60/60 tests PASS (0 FAIL, 0 SKIPPED)** trên PostgreSQL isolated test DB (`adaptive_dashboard_test_isolated`), bao gồm `Integration04` (concurrency `FOR UPDATE`), `Integration01–03`, `Scenario01–08`, `Test01–06`.
2. Backend build PASS (`0 Error(s)`) và Frontend build PASS (`0 Error(s)`).
3. Không có lỗi production nào phát sinh khi 16 integration tests chạy xuyên suốt business logic.

### Đánh giá khả năng chuyển sang Giai đoạn 3:
- **Chưa sẵn sàng chuyển ngay lập tức ở thời điểm này** vì 16 integration tests trên PostgreSQL thật chưa chạy qua business logic (đang `BLOCKED` ở test fixture).
- Tuy nhiên, **khoảng cách tới lúc đóng băng Group A là rất ngắn (chỉ còn 1 bước sửa test fixture + 1 lần chạy lại 60 tests)** vì không có lỗi kiến trúc hay lỗi nghiệp vụ nào được phát hiện.

---

## 7. TRẢ LỜI TRỰC TIẾP 6 CÂU HỎI KẾT LUẬN

1. **Giai đoạn 2 thực sự hoàn thành bao nhiêu phần?**
   - **Khoảng ~80% tổng thể Giai đoạn 2** (và **~90% cho riêng Group A + Group D**): toàn bộ Backend Infrastructure (1–N multi-condition survey, Mức A lifecycle, `FOR UPDATE` concurrency lock, tách DDL khỏi seeder, 6 SQL migrations UP/DOWN, M5/M10 API + UI) đã hoàn thành và 44/44 unit/non-fixture tests PASS; phần còn thiếu là xác minh 16 integration tests trên isolated DB (do test fixture) và phần UI `ExperimentModal.tsx` (Group B/C).
2. **Có bao nhiêu lỗi nghiệp vụ thực sự?**
   - **0 lỗi nghiệp vụ Production** được phát hiện (lưu ý: 16 integration tests chưa đi qua business logic nên vẫn cần chạy thông để khẳng định 100% ở mức runtime).
3. **Có bao nhiêu lỗi chỉ thuộc test infrastructure?**
   - **2 lỗi gốc thuộc Test Infrastructure** (`RC-TEST-01`: test fixture dùng demo account bị `DEMO_DISABLED`, gây 11 test FAIL; `RC-TEST-02`: P7 test host thiếu DI `IEmailService` + dùng demo account, gây 5 test FAIL) — giải thích **16/16 test FAIL**.
4. **Còn chính xác những việc nào cần sửa?**
   - **Bắt buộc cho Group A:** (1) Cập nhật test fixture của 3 file test (`Phase2GroupATests.cs`, `Phase1RbacDataScopeTests.cs`, `ExperimentEvaluationP7Tests.cs`) dùng tài khoản test active riêng trên isolated DB và đăng ký `NoOpEmailService` trong `ExperimentEvaluationP7Tests.InitializeAsync()`; (2) chạy lại toàn bộ 60 tests trên `adaptive_dashboard_test_isolated`.
   - **Cho phần còn lại của Phase 2 (Group B/C):** Nâng cấp UI `ExperimentModal.tsx` cho quy trình within-subject `D0/D1/D2` và `ShowExplanations` (RQ4).
5. **Việc nào bắt buộc hoàn thành trước Giai đoạn 3?**
   - Gỡ 2 lỗi Test Infrastructure trên và đạt **60/60 tests PASS (0 FAIL, 0 SKIPPED)** trên `adaptive_dashboard_test_isolated`, sau đó hoàn thiện UI `ExperimentModal.tsx` (Group B/C) nếu Giai đoạn 3 tiến hành thực nghiệm người dùng thật.
6. **Có thể đóng băng Giai đoạn 2 sau bao nhiêu bước kiểm chứng nữa?**
   - **Chỉ cần 1 bước kiểm chứng duy nhất để đóng băng Group A** (sửa test fixture trong `backend/AdaptiveDashboard.Tests/` → chạy lại 60 tests trên `adaptive_dashboard_test_isolated` đạt 60/60 PASS).
   - **Thêm 1 bước nữa (Group B/C UI `ExperimentModal.tsx` + build/verify)** nếu muốn đóng băng toàn bộ cả phần Frontend thực nghiệm của Giai đoạn 2 trước khi chạy thực nghiệm người dùng ở Giai đoạn 3.
