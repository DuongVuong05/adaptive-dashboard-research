# BÁO CÁO XÁC MINH TRÊN POSTGRESQL ISOLATED TEST DATABASE (PHASE 2 – GROUP A)

**Dự án:** Adaptive Dashboard Research  
**Trạng thái cuối cùng:** **60 / 60 PASS (100%) — 0 FAIL — 0 SKIPPED**  
**Nguyên tắc báo cáo:** Trung thực tuyệt đối, không sửa production code/Frontend/migration/.env live, không đưa password/credentials vào báo cáo.

---

## 1. DOCKER CONTAINER & VOLUME ĐÃ TẠO

| Thành phần | Giá trị xác minh thực tế |
|---|---|
| **Docker Image** | `postgres:16-alpine` (PostgreSQL 16.15 — khớp `docker-compose.yml`) |
| **Container Name** | `adaptive-dashboard-postgres-test` |
| **Docker Volume riêng** | `adaptive_dashboard_test_data` → `/var/lib/postgresql/data` |
| **Port Binding** | `127.0.0.1:5443->5432/tcp` (chỉ bind loopback) |
| **Database Name** | `adaptive_dashboard_test_isolated` |
| **Test User** | `adaptive_test_user` (credentials riêng cho test, không lưu trong `.env` live) |

---

## 2. XÁC NHẬN ĐỘC LẬP TUYỆT ĐỐI VỚI DATABASE LIVE

- Volume live (`adaptive_dashboard_postgres_data`) và database live (`adaptive_dashboard_db`, cổng `5442`, user `adaptive_user`) **không bị kết nối, không bị migration, không bị thay đổi**.
- `TestInfrastructureFixtureHelper.AssertTargetingIsolatedTestDatabase(_db)` kiểm tra tên database thực tế trước mọi thao tác ghi trong test fixture và từ chối chạy nếu database không phải isolated test DB.
- File `.env` chứa cấu hình live **không bị chỉnh sửa**.

---

## 3. KẾT QUẢ PREFLIGHT & MIGRATION ĐÃ ÁP DỤNG (CHỈ TRÊN `adaptive_dashboard_test_isolated`)

1. `backend/schema.sql` (EF Core Initial Schema) — **COMMIT thành công**.
2. `000_Baseline_P2_P7_Security_Bootstrap.sql` — **COMMIT thành công**.
3. `000_Preflight_InspectSchemaAndData.sql` — **0 invalid rows, 0 duplicates**.
4. `000_Phase1_Phase2_PrerequisiteSchema_Up.sql` — **COMMIT thành công**.
5. `001_GroupA_MultiConditionSurveys_Up.sql` — **COMMIT thành công** (`CK_ExperimentSurveyResponses_EvaluatedCondition`, `IX_ExperimentSurveyResponses_Session_Condition`).
6. Không chạy Down migration.

---

## 4. KHẮC PHỤC TEST INFRASTRUCTURE (CHỈ TRONG `backend/AdaptiveDashboard.Tests/`)

Để gỡ 2 nguyên nhân gốc từ báo cáo `PHASE-2-FINAL-ROOT-CAUSE-AUDIT.md` (`RC-TEST-01`, `RC-TEST-02`) mà **không sửa production code**:
- Tạo mới `backend/AdaptiveDashboard.Tests/TestInfrastructureFixtureHelper.cs`:
  - `NoOpEmailService : IEmailService` (đáp ứng đầy đủ DI cho `AuthController` trong P7 mà không gửi SMTP thật).
  - `CreateProductionParityJwtEvents()` (tái lập `JwtBearerEvents.OnTokenValidated` kiểm tra `IsActive`, `EmailConfirmed`, `AccountStatus`, `IsDemoAccount` giống `Program.cs` production).
  - `EnsureIndependentTestAccountsAndFixturesAsync(...)` tạo tập tài khoản test độc lập (`iso.leader.test`, `iso.lecturer1.test`, `iso.lecturer2.test`, `ISO_STU_001`, `ISO_STU_002`, `ISO_STU_003`), lớp test `TESTCLASS_A` và 5 học phần test `TST001..TST005` trên isolated test DB (không chạm demo accounts và không ảnh hưởng dữ liệu `CNTTK23M`).
- Cập nhật test fixtures trong `Phase2GroupATests.cs`, `Phase1RbacDataScopeTests.cs`, `ExperimentEvaluationP7Tests.cs` để sử dụng bộ test accounts độc lập này (giữ nguyên pipeline authentication/authorization và toàn bộ assertion nghiệp vụ; chỉnh 1 tên trường JSON trong `Integration01` khớp `MySurveyStatusDto`).

---

## 5. KẾT QUẢ CHẠY TOÀN BỘ 60 TESTS TRÊN `adaptive_dashboard_test_isolated`

Lệnh chạy (với cả `ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION` và `ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION` cùng trỏ tới `Host=127.0.0.1;Port=5443;Database=adaptive_dashboard_test_isolated;Username=adaptive_test_user;Password=<REDACTED>`):
```powershell
dotnet test backend\AdaptiveDashboard.Tests\AdaptiveDashboard.Tests.csproj --no-build --filter "FullyQualifiedName~Phase1UnitTests|FullyQualifiedName~Phase2UnitTests|FullyQualifiedName~Phase2GroupATests|FullyQualifiedName~Phase1RbacDataScopeTests|FullyQualifiedName~RealAccountAndSecurityUnitTests|FullyQualifiedName~ExperimentEvaluationP7Tests" --verbosity normal -- xUnit.ParallelizeTestCollections=false
```

| Nhóm kiểm thử | Tổng | PASS | FAIL | SKIPPED | Tỷ lệ PASS |
|---|---:|---:|---:|---:|---:|
| `Phase2GroupATests` (Unit01–Unit09) | 9 | **9** | 0 | 0 | 100% |
| `Phase2GroupATests` (Integration01–Integration04) | 4 | **4** | 0 | 0 | 100% |
| `Phase1RbacDataScopeTests` (Scenario01–Scenario08) | 8 | **8** | 0 | 0 | 100% |
| `ExperimentEvaluationP7Tests` (Test01–Test06) | 6 | **6** | 0 | 0 | 100% |
| `Phase1UnitTests` | 16 | **16** | 0 | 0 | 100% |
| `Phase2UnitTests` | 4 | **4** | 0 | 0 | 100% |
| `RealAccountAndSecurityUnitTests` | 13 | **13** | 0 | 0 | 100% |
| **TỔNG CỘNG** | **60** | **60** | **0** | **0** | **100% (51.49s)** |

---

## 6. SÁU XÁC NHẬN KẾT THÚC

1. **Số test PASS / FAIL / SKIPPED:** **60 PASS / 0 FAIL / 0 SKIPPED** (100%).
2. **`Integration01–04` có thực sự chạy qua nghiệp vụ không:** **CÓ.** Toàn bộ 4 test đã chạy end-to-end qua HTTP + JWT validation + `ExperimentsController` + EF Core + PostgreSQL thật trên `adaptive_dashboard_test_isolated`, xác minh multi-condition survey `D0/D1/D2`, `409 Conflict` trùng điều kiện, quy tắc hoàn thành Mức A hai chiều (task-trước/survey-sau & survey-trước/task-sau), `ABORTED` không bị ghi đè, `CompletedAt` bất biến, dữ liệu khảo sát cũ tương thích ngược, và **`Integration04` chạy đồng thời `Task.WhenAll(SubmitResult, SubmitPostExperimentSurvey)` qua row-level lock `SELECT ... FOR UPDATE` chuyển đúng sang `COMPLETED` không bị kẹt `IN_PROGRESS`**.
3. **RBAC đã kiểm chứng qua authentication/authorization thực tế chưa:** **CÓ.** Cả 8 kịch bản `Scenario01–08` (Student / Lecturer / Leadership) đã chạy xuyên suốt JWT middleware (`OnTokenValidated`) + `[Authorize]` + `GetVerifiedUserAndRoleAsync` + truy vấn PostgreSQL thật và đạt **8/8 PASS**.
4. **P7 `Test02–06` đã thực sự chạy chưa:** **CÓ.** Toàn bộ `Test01–06` (bao gồm đăng nhập thật qua `POST /api/auth/login`, đánh giá lời giải thích P7.1, khảo sát P7.2, kiểm tra bảo mật `403` và xuất số liệu M10 JSON/CSV) đã chạy thực tế trên `adaptive_dashboard_test_isolated` và đạt **6/6 PASS**.
5. **Có phát hiện lỗi production không:** **KHÔNG (0 lỗi production).** Không có bất kỳ file production code, `AcademicP2Seeder`, `AuthController`, `AuthClaimsExtensions`, migration SQL hay Frontend nào bị chỉnh sửa.
6. **Database live có bị tác động không:** **KHÔNG.** `adaptive_dashboard_db` và volume live không bị kết nối hay thay đổi; 0 thao tác Git (`commit`/`push`/`reset`/`checkout`/`stash`).
