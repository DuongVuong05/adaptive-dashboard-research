# G1-DECISIONS-EXECUTION-REPORT — KẾT QUẢ THỰC THI D1–D4 (2026-12-11)

- **Phạm vi đã duyệt:** D1 (hoãn sửa product, chỉ tài liệu hóa) · D2 (vá 5 helper + test consent) · D3 (cập nhật runbook + QD-3) · D4 (đề xuất .gitignore + 7 nhóm commit, không thao tác git).
- **Ràng buộc tuân thủ:** không sửa product code, không migration, không restart, không đổi .env/PILOT, không đụng frontend, không commit/push. ✅

---

## 1. D2 IMPLEMENTATION — PASS

| Thay đổi | File | Chi tiết |
|---|---|---|
| Vá 5 helper consented-user | `Phase43B1ModeLockTests.cs:143` · `Phase43B2D2LearningTests.cs:142` · `Phase43B4ExplanationLockTests.cs:142` · `Phase43B6AcceptIdempotentUndoTests.cs:138` · `Phase43B13SessionGuardTests.cs:140` | Thêm `ResearchConsent = true, ResearchConsentAt = DateTimeOffset.UtcNow` vào khối `new ApplicationUser` — đúng pattern 7 file của Phase 1.1 |
| Tham số hóa helper PP | `Phase43PrePilotTelemetryTests.cs:132-137` | Thêm `bool researchConsent = true`; consent được set có điều kiện: `ResearchConsentAt = researchConsent ? UtcNow : null` |
| Test ACTIVE mới PP_09 | `Phase43PrePilotTelemetryTests.cs` (cuối file) | `PP_09_UnconsentedUser_InteractionsSkipped_NothingPersisted`: user `researchConsent:false` → POST `/api/interactions` → assert 200 OK + `consentSkipped=true` + `recordedCount=0` → DB không có `UserInteractions` và không có `UserPreferences` |
| Production consent gate | — | **Không đụng** (`InteractionsController.cs:179-198` nguyên trạng) |
| Test negative consent cũ | `AdaptiveDashboardDatabaseTests.cs` (legacy SKIP) | **Giữ nguyên** theo yêu cầu |

## 2. TEST REGRESSION — PASS (kèm ghi nhận flaky nền)

| Lần chạy | Kết quả |
|---|---|
| Full suite #1 (DB sạch mới provision) | 174 PASS / **3 FAIL** / 83 skip (260 tổng) |
| 3 test FAIL chạy cô lập | **3/3 PASS** |
| Full suite #2 (cùng code, cùng DB) | **177 PASS / 0 FAIL / 83 skip** ✅ |

**3 FAIL ở lần chạy #1 là flaky do chạy song song (pre-existing, không do D2):**
- `Gap03_D3_D4…` — `duplicate key PK_AspNetUsers` (23505): đua tranh giữa các class test dùng fixture user với GUID cố định; cô lập → PASS.
- `B8_01…` — `Int32.Parse('Cold')` tại `Phase43B8RankingSignalTests.cs:283`: lý do POPULARITY khi role-wide count = 0 là "Trạng thái khởi đầu (Cold Start 0 tương tác)…" (`RecommendationEngineService.cs:236`); test phụ thuộc dữ liệu role-wide do các test khác chạy song song tạo ra; cô lập → PASS.
- `BatchE_03…` — `Expected 3, Actual 5` tại `Phase42Wave2Tests.cs:1062`: ô nhiễm đếm do fixture dùng chung chạy song song; cô lập → PASS.

**Đề xuất (ngoài phạm vi đã duyệt, chờ quyết định):** serialize các DB test collections (`xunit.runner.json` với `"parallelizeTestCollections": false` hoặc nhóm `[Collection]`) để loại bỏ lớp flaky này vĩnh viễn; hoặc sửa 3 test nói trên cho độc lập dữ liệu.

## 3. D3 DOCUMENTATION CHANGES — PASS

| File | Thay đổi |
|---|---|
| `docs/research/phase-4.3-experiment-implementation/PILOT-RUNBOOK.md` | (1) Header ghi ngày cập nhật 11/12; (2) Mục 0 thêm khối "TRẠNG THÁI 2026-12-11" (005+006 đã áp, backup `live_db_pre_006_20261211_215153.dump` đã validate, phase PILOT đã bật); (3) Bước A đổi tên backup `live_db_pre_006_*` + thêm bước A2b áp migration 006; (4) Mục mới **4B TIÊU CHÍ NGHIỆM THU PILOT** (5 tiêu chí, cross-link DEC-05 — ghi rõ `PENDING GVHD`, không tự chốt); (5) Mục mới **4C XỬ LÝ SỰ CỐ & ROLLBACK** (phân loại sự cố + restore `pg_restore --clean --if-exists --no-owner` + Down-scripts + preflight sau rollback) |
| `docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-GVHD-DECISION-PACKAGE.md` (QD-3, Bối cảnh mục 2–3) | Phản ánh đúng code hiện tại: generation "Honest MatchPercentage" 0–100 (`:336-337`), reuse vẫn clamp 50–99 (`:489`) — bất nhất được ghi nhận + **hoãn sửa trong Pilot (D1)**, trình GVHD như thông tin ngữ cảnh, không phải hạng mục chốt; mục 3 cập nhật rằng `matchPercentage`/`S=score`/`preview.changes[].summary` đã được ẩn đồng bộ ở D2_OFF. **Không tự quyết định thay GVHD** — các checkbox phương án giữ nguyên. |

## 4. D4 GIT INVENTORY & ĐỀ XUẤT COMMIT

**Tổng:** `git status --porcelain -uall` = **416 mục** (2 modified + 414 untracked). Secrets scan trên toàn bộ file sẽ commit (`.env.example`, `frontend/.env.*`, `appsettings.json`, `ai-service`, `scripts`): **sạch** — 0 password/JWT/API key thật.

**ĐỀ XUẤT .gitignore (chưa áp dụng — chờ duyệt):**
```gitignore
# Research data & evaluation outputs (Phase 4.3 — không commit dataset)
data/raw/
data/processed/
data/synthetic/
results/
# Giữ tracked: data/ground_truth/ (template chấm điểm G-03)
!data/ground_truth/
```
Lý do: `data/raw|processed|synthetic` hiện có 15 file CSV/JSON (677 dòng dữ liệu legacy/synthetic, đã xác minh de-identified: 0 email/tên, chỉ GUID + ParticipantCode) và `results/` (1 file) — chính sách dữ liệu nghiên cứu: dataset không vào git; khả năng tái lập qua pipeline `scripts/` + schema + migrations.

**7 nhóm commit đề xuất (nội dung message sẽ trình chi tiết trước khi chạy):**

| # | Nhóm | Số file | Đường dẫn |
|---|---|---|---|
| 1 | `chore: env & docs base` | 5 | `.gitignore` (M), `README.md` (M), `.dockerignore`, `.env.example`, `requirements.txt` |
| 2 | `feat(backend): API, engine, services` | 70 | `backend/AdaptiveDashboard.Backend/` (trừ `Data/SqlMigrations/` + `schema.sql` ở gốc backend — dồn về nhóm 6) |
| 3 | `test(backend): 177 DB/unit tests` | 34 | `backend/AdaptiveDashboard.Tests/` |
| 4 | `feat(ai-service): evaluation pipeline` | 22 | `ai-service/` (18) + `scripts/` (4) |
| 5 | `feat(frontend): React 19 dashboard` | 61 | `frontend/src/` (53) + Dockerfile, nginx.conf, index.html, package*.json, tsconfig*.json, vite.config.ts, public/ (8) |
| 6 | `infra: docker compose + schema + migrations 000-006` | 19 | `docker-compose.yml`, `backend/schema.sql`, `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/` (17 file Up/Down/Preflight) |
| 7 | `docs: research documentation` | 179 | `docs/` (171) + 7 audit MD gốc + `data/ground_truth/task_widget_relevance_template.csv` (1) |

*Lưu ý: nhóm 2 và 6 tách file `Data/SqlMigrations/` + `schema.sql` riêng để nhóm 2 thuần mã nguồn; nếu bạn muốn nhập chung backend thì báo lại.*

## 5. DANH SÁCH FILE MODIFIED/UNTRACKED

- **Modified (2):** `.gitignore` (thêm .dotnet_home/, *.tsbuildinfo, pattern *.dump/backups/), `README.md` (viết lại, gỡ SASRec/GRU4Rec — khớp DEC-06).
- **Untracked (414):** theo 7 nhóm trên; **không** có file bí mật nào trong danh sách; `backups/` đã được git-ignore nên dump live không xuất hiện.
- File sẽ **loại khỏi commit** sau khi duyệt .gitignore: 15 file `data/raw|processed|synthetic` + 1 file `results/`.

## 6. KẾT LUẬN PASS/FAIL

| Hạng mục | Kết quả |
|---|---|
| D1 — hoãn sửa product, tài liệu hóa bất nhất | **PASS** — không đụng `RecommendationEngineService.cs`; bất nhất đã ghi trong `G1-FOLLOWUP-AUDIT-REPORT.md` + QD-3 (bối cảnh) |
| D2 — vá 5 helper + test consent | **PASS** — 177/0/83 lần chạy #2; PP_09 xanh |
| D2 — regression có 3 flaky nền | **PASS kèm cảnh báo** — đã chứng minh flaky song song (cô lập 3/3 xanh), cần quyết định serialize collections |
| D3 — runbook + QD-3 | **PASS** — cập nhật xong, không tự quyết thay GVHD |
| D4 — inventory + đề xuất commit | **PASS** — 416 mục, secrets sạch, 7 nhóm + đề xuất .gitignore, chưa thao tác git |

**Chờ phê duyệt của chủ dự án:** (1) .gitignore bổ sung data/results; (2) nội dung 7 commit message; (3) ủy quyền chạy `git add`/`commit`; (4) quyết định serialize DB test collections (khuyến nghị: trước khi diễn tập E2E).

---

## PHẦN B — 7 COMMIT GROUPS (TRÌNH DUYỆT — CHƯA THỰC HIỆN)

**Tái đối chiếu sau khi thêm 2 báo cáo G1 + sửa .gitignore:** tổng 401 mục = 376 file phân 7 nhóm + 25 file `backend/.tools/` (công cụ dotnet-ef — **đề xuất thêm `backend/.tools/` vào .gitignore, không commit**). Đã kiểm: **0 file trùng giữa các nhóm, 0 file sót** ngoài `.tools/`. Secrets scan: sạch.

### Đề xuất bổ sung .gitignore (mới, chờ duyệt):
```gitignore
# Local dotnet tool store (dotnet-ef) — binaries không vào git
backend/.tools/
```

### 7 commit messages (nguyên văn) + danh sách file

**Commit 1 — `chore: gitignore + README + env templates (Phase 4.3 baseline)`** (5 file)
(g1)
  .gitignore
  README.md
  .dockerignore
  .env.example
  requirements.txt

**Commit 2 — `feat(backend): ASP.NET Core API — auth/RBAC, experiments, ranking engine`** (55 file)
  backend/AdaptiveDashboard.Backend/.dockerignore
  backend/AdaptiveDashboard.Backend/AdaptiveDashboard.Backend.csproj
  backend/AdaptiveDashboard.Backend/Controllers/AcademicController.cs
  backend/AdaptiveDashboard.Backend/Controllers/AdminAccountController.cs
  backend/AdaptiveDashboard.Backend/Controllers/AdminUserImportController.cs
  backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs
  backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs
  backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs
  backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs
  backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs
  backend/AdaptiveDashboard.Backend/Controllers/RecommendationFeedbacksController.cs
  backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs
  backend/AdaptiveDashboard.Backend/Controllers/SchedulesController.cs
  backend/AdaptiveDashboard.Backend/Controllers/StudentImportController.cs
  backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs
  backend/AdaptiveDashboard.Backend/Data/Migrations/20261123144734_InitialAdaptiveDashboardSchema.Designer.cs
  backend/AdaptiveDashboard.Backend/Data/Migrations/20261123144734_InitialAdaptiveDashboardSchema.cs
  backend/AdaptiveDashboard.Backend/Data/Migrations/20261209140059_Phase43B1_SnapshotSync.Designer.cs
  backend/AdaptiveDashboard.Backend/Data/Migrations/20261209140059_Phase43B1_SnapshotSync.cs
  backend/AdaptiveDashboard.Backend/Data/Migrations/20261209224244_Phase43B2_D2LearningSnapshotSync.Designer.cs
  backend/AdaptiveDashboard.Backend/Data/Migrations/20261209224244_Phase43B2_D2LearningSnapshotSync.cs
  backend/AdaptiveDashboard.Backend/Data/Migrations/20261210083714_Phase43_PrePilot_TelemetryConditionSnapshotSync.Designer.cs
  backend/AdaptiveDashboard.Backend/Data/Migrations/20261210083714_Phase43_PrePilot_TelemetryConditionSnapshotSync.cs
  backend/AdaptiveDashboard.Backend/Data/Migrations/ApplicationDbContextModelSnapshot.cs
  backend/AdaptiveDashboard.Backend/Dockerfile
  backend/AdaptiveDashboard.Backend/Entities/AcademicDemoEntities.cs
  backend/AdaptiveDashboard.Backend/Entities/AccountAndSecurityEntities.cs
  backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs
  backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs
  backend/AdaptiveDashboard.Backend/Entities/IdentityEntities.cs
  backend/AdaptiveDashboard.Backend/Entities/LayoutAndRecommendationEntities.cs
  backend/AdaptiveDashboard.Backend/Entities/WidgetEntities.cs
  backend/AdaptiveDashboard.Backend/Models/DomainConstants.cs
  backend/AdaptiveDashboard.Backend/Models/ImportDtos.cs
  backend/AdaptiveDashboard.Backend/Models/UserImportDtos.cs
  backend/AdaptiveDashboard.Backend/Program.cs
  backend/AdaptiveDashboard.Backend/Security/DatabaseConnectionStringResolver.cs
  backend/AdaptiveDashboard.Backend/Security/DotEnvLoader.cs
  backend/AdaptiveDashboard.Backend/Security/JwtSigningKeyResolver.cs
  backend/AdaptiveDashboard.Backend/Security/RateLimitingExtensions.cs
  backend/AdaptiveDashboard.Backend/Security/SecurityTransportOptions.cs
  backend/AdaptiveDashboard.Backend/Security/TokenRevocationService.cs
  backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs
  backend/AdaptiveDashboard.Backend/Seeding/DatabaseSeeder.cs
  backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs
  backend/AdaptiveDashboard.Backend/Services/AdminBootstrapService.cs
  backend/AdaptiveDashboard.Backend/Services/ExcelImportService.cs
  backend/AdaptiveDashboard.Backend/Services/ExperimentAnswerValidationService.cs
  backend/AdaptiveDashboard.Backend/Services/ExperimentControlService.cs
  backend/AdaptiveDashboard.Backend/Services/IEmailService.cs
  backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs
  backend/AdaptiveDashboard.Backend/Services/SmtpEmailService.cs
  backend/AdaptiveDashboard.Backend/Services/UserExcelImportService.cs
  backend/AdaptiveDashboard.Backend/appsettings.json
  backend/AdaptiveDashboard.sln

**Commit 3 — `test(backend): 177 backend tests (unit + isolated-DB integration)`** (34 file)
  backend/AdaptiveDashboard.Tests/AcademicDataP2Tests.cs
  backend/AdaptiveDashboard.Tests/AdaptiveDashboard.Tests.csproj
  backend/AdaptiveDashboard.Tests/AdaptiveDashboardDatabaseTests.cs
  backend/AdaptiveDashboard.Tests/AdaptiveDashboardP6Tests.cs
  backend/AdaptiveDashboard.Tests/AuthAndRbacP0Tests.cs
  backend/AdaptiveDashboard.Tests/ExperimentEvaluationP7Tests.cs
  backend/AdaptiveDashboard.Tests/Gap03WidgetMetadataTests.cs
  backend/AdaptiveDashboard.Tests/InteractionTrackingP4Tests.cs
  backend/AdaptiveDashboard.Tests/Phase1RbacDataScopeTests.cs
  backend/AdaptiveDashboard.Tests/Phase1UnitTests.cs
  backend/AdaptiveDashboard.Tests/Phase2GroupATests.cs
  backend/AdaptiveDashboard.Tests/Phase2UnitTests.cs
  backend/AdaptiveDashboard.Tests/Phase41SecurityAndIntegrityTests.cs
  backend/AdaptiveDashboard.Tests/Phase42Sec13DatabaseConfigTests.cs
  backend/AdaptiveDashboard.Tests/Phase42SecurityRemediationTests.cs
  backend/AdaptiveDashboard.Tests/Phase42Wave1Tests.cs
  backend/AdaptiveDashboard.Tests/Phase42Wave2Tests.cs
  backend/AdaptiveDashboard.Tests/Phase43B13SessionGuardTests.cs
  backend/AdaptiveDashboard.Tests/Phase43B1ModeLockTests.cs
  backend/AdaptiveDashboard.Tests/Phase43B2D2LearningTests.cs
  backend/AdaptiveDashboard.Tests/Phase43B3AlgorithmLockTests.cs
  backend/AdaptiveDashboard.Tests/Phase43B4ExplanationLockTests.cs
  backend/AdaptiveDashboard.Tests/Phase43B5SessionLinkageTests.cs
  backend/AdaptiveDashboard.Tests/Phase43B6AcceptIdempotentUndoTests.cs
  backend/AdaptiveDashboard.Tests/Phase43B7ServerMetricsTests.cs
  backend/AdaptiveDashboard.Tests/Phase43B8RankingSignalTests.cs
  backend/AdaptiveDashboard.Tests/Phase43B9DataIntegrityTests.cs
  backend/AdaptiveDashboard.Tests/Phase43PrePilotTelemetryTests.cs
  backend/AdaptiveDashboard.Tests/RealAccountAndSecurityUnitTests.cs
  backend/AdaptiveDashboard.Tests/RecommendationEngineP5Tests.cs
  backend/AdaptiveDashboard.Tests/Stage1PrePilotRemediationTests.cs
  backend/AdaptiveDashboard.Tests/TestInfrastructureFixtureHelper.cs
  backend/AdaptiveDashboard.Tests/UserExcelImportP1Tests.cs
  backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs

**Commit 4 — `feat(ai-service): Python evaluation pipeline (ETL, metrics, stats, viz)`** (22 file)
  ai-service/Dockerfile
  ai-service/evaluation/__init__.py
  ai-service/evaluation/data_cleaner.py
  ai-service/evaluation/data_exporter.py
  ai-service/evaluation/data_extractor.py
  ai-service/evaluation/data_validator.py
  ai-service/evaluation/database.py
  ai-service/evaluation/ground_truth.py
  ai-service/evaluation/ranking_metrics.py
  ai-service/evaluation/statistical_analysis.py
  ai-service/evaluation/user_acceptance_metrics.py
  ai-service/evaluation/visualization.py
  ai-service/tests/__init__.py
  ai-service/tests/golden_datasets.py
  ai-service/tests/test_ranking_metrics.py
  ai-service/tests/test_stage2_pipeline_validity.py
  ai-service/tests/test_statistical_analysis.py
  ai-service/tests/test_user_acceptance_metrics.py
  scripts/extract_experiment_data.py
  scripts/prepare_experiment_dataset.py
  scripts/run_full_evaluation.py
  scripts/validate_experiment_data.py

**Commit 5 — `feat(frontend): React 19 dashboard (conditions, consent, telemetry, auto-save)`** (63 file)
  frontend/.dockerignore
  frontend/.env.example
  frontend/Dockerfile
  frontend/index.html
  frontend/nginx.conf
  frontend/package-lock.json
  frontend/package.json
  frontend/public/images/campus-ictu.jpg
  frontend/src/App.tsx
  frontend/src/api/client.ts
  frontend/src/api/index.ts
  frontend/src/api/services/academicDashboardService.ts
  frontend/src/api/services/adminAccountService.ts
  frontend/src/api/services/authService.ts
  frontend/src/api/services/dashboardService.ts
  frontend/src/api/services/experimentService.ts
  frontend/src/api/services/interactionService.ts
  frontend/src/api/services/layoutService.ts
  frontend/src/api/services/preferenceService.ts
  frontend/src/api/services/recommendationService.ts
  frontend/src/api/services/userImportService.ts
  frontend/src/api/services/widgetService.ts
  frontend/src/api/types/dtos.ts
  frontend/src/components/auth/ProtectedRoute.tsx
  frontend/src/components/grid/DashboardGrid.tsx
  frontend/src/components/grid/WidgetRenderer.tsx
  frontend/src/components/layout/Header.tsx
  frontend/src/components/layout/RoleHeaderBanner.tsx
  frontend/src/components/layout/Sidebar.tsx
  frontend/src/components/modals/ConsentModal.tsx
  frontend/src/components/modals/ExperimentModal.tsx
  frontend/src/components/modals/InteractionDrawer.tsx
  frontend/src/components/widgets/ActivityListWidget.tsx
  frontend/src/components/widgets/AnnouncementWidget.tsx
  frontend/src/components/widgets/BarChartWidget.tsx
  frontend/src/components/widgets/CampusCoverBanner.tsx
  frontend/src/components/widgets/DonutChartWidget.tsx
  frontend/src/components/widgets/LineChartWidget.tsx
  frontend/src/components/widgets/RecommendationCard.tsx
  frontend/src/components/widgets/ScheduleWidget.tsx
  frontend/src/components/widgets/StatCard.tsx
  frontend/src/components/widgets/TipsBanner.tsx
  frontend/src/components/widgets/UserProfileDesk.tsx
  frontend/src/components/widgets/WelcomeBanner.tsx
  frontend/src/components/widgets/WidgetWrapper.tsx
  frontend/src/context/AuthContext.tsx
  frontend/src/context/DashboardContext.tsx
  frontend/src/main.tsx
  frontend/src/mock/data.ts
  frontend/src/styles/design-system.css
  frontend/src/types/index.ts
  frontend/src/views/AcceptInvitationPage.tsx
  frontend/src/views/AdminAccountManagementView.tsx
  frontend/src/views/AdminUserImportView.tsx
  frontend/src/views/LeadershipDashboard.tsx
  frontend/src/views/LecturerDashboard.tsx
  frontend/src/views/LoginPage.tsx
  frontend/src/views/ResearchDashboardView.tsx
  frontend/src/views/RoleSubView.tsx
  frontend/src/views/StudentDashboard.tsx
  frontend/src/vite-env.d.ts
  frontend/tsconfig.json
  frontend/vite.config.ts

**Commit 6 — `infra: docker-compose + schema.sql + SQL migrations 000-006`** (18 file)
  docker-compose.yml
  backend/schema.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Baseline_P2_P7_Security_Bootstrap.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Phase1_Phase2_PrerequisiteSchema_Down.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Phase1_Phase2_PrerequisiteSchema_Up.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Preflight_InspectSchemaAndData.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/001_GroupA_MultiConditionSurveys_Down.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/001_GroupA_MultiConditionSurveys_Up.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/002_Phase42_ExperimentControl_Down.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/002_Phase42_ExperimentControl_Up.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/003_Phase42_TaskValidation_Down.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/003_Phase42_TaskValidation_Up.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/004_Phase42_InteractionSessionLinkage_Down.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/004_Phase42_InteractionSessionLinkage_Up.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/005_Phase43_D2Learning_Down.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/005_Phase43_D2Learning_Up.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/006_Phase43_TelemetryCondition_Down.sql
  backend/AdaptiveDashboard.Backend/Data/SqlMigrations/006_Phase43_TelemetryCondition_Up.sql

**Commit 7 — `docs: research documentation Phase 4.0-4.3 + audit reports + ground-truth template`** (179 file)
  docs/INDEX.md
  docs/PHASE-3-RESEARCH-READINESS-AUDIT.md
  docs/PHASE-3.1-IMPLEMENTATION-REPORT.md
  docs/PHASE-3.2-PILOT-READINESS-REPORT.md
  docs/PHASE-3.3A-BROWSER-CSV-VERIFICATION-REPORT.md
  docs/PHASE-3.4-GVHD-DECISION-REQUEST.md
  docs/PHASE-3.4-PILOT-EXECUTION-PLAN.md
  docs/PHASE-3.4-READINESS-MATRIX.md
  docs/PHASE-3.4-REPORT.md
  docs/PHASE-3.5-GVHD-FINAL-DECISION-REQUEST.md
  docs/PHASE-3.5-REPORT.md
  docs/PHASE-3.5-RESEARCH-ALIGNMENT-MATRIX.md
  docs/PHASE-3.6-GVHD-DECISION-LOG.md
  docs/PHASE-3.6-PILOT-PREPARATION-CHECKLIST.md
  docs/PHASE-3.6-REPORT.md
  docs/PHASE-3.7-EXPERIMENT-PROTOCOL-PROPOSAL.md
  docs/PHASE-3.7-IMPLEMENTATION-GAP-REPORT.md
  docs/PHASE-3.7-ORIGINAL-PLAN-COMPLIANCE.md
  docs/PHASE-3.7-ROLE-TASK-CATALOG.md
  docs/architecture/api-design.md
  docs/architecture/database-schema.md
  docs/architecture/frontend-design.md
  docs/architecture/system-architecture.md
  docs/audits/LOGIN-AUTHENTICATION-AUDIT.md
  docs/audits/LOGIN-P0-IMPLEMENTATION-REPORT.md
  docs/audits/P1-EXCEL-IMPORT-IMPLEMENTATION-REPORT.md
  docs/audits/P1-EXCEL-IMPORT-PRE-IMPLEMENTATION-REPORT.md
  docs/audits/P2-ACADEMIC-DASHBOARD-IMPLEMENTATION-REPORT.md
  docs/audits/P3-AUDIT-REPORT.md
  docs/audits/P3-HOTFIX-REPORT.md
  docs/audits/P3-TESTING-AUDIT-REPORT.md
  docs/audits/P3-WIDGET-DASHBOARD-IMPLEMENTATION-REPORT.md
  docs/audits/P4-HOTFIX-REPORT.md
  docs/audits/P4-TESTING-AUDIT-REPORT.md
  docs/audits/P5-HOTFIX-REPORT.md
  docs/audits/P5-TESTING-AUDIT-REPORT.md
  docs/audits/P6-HOTFIX-REPORT.md
  docs/audits/P6-TESTING-AUDIT-REPORT.md
  docs/audits/P7-IMPLEMENTATION-REPORT.md
  docs/audits/P8-DATA-READINESS-AUDIT.md
  docs/audits/PHASE-1-IMPLEMENTATION-REPORT.md
  docs/audits/PHASE-2-FINAL-ROOT-CAUSE-AUDIT.md
  docs/audits/PHASE-2-GROUP-A-FINAL-HARDENING-REPORT.md
  docs/audits/PHASE-2-GROUP-A-IMPLEMENTATION-REPORT.md
  docs/audits/PHASE-2-GROUP-A-ISOLATED-DB-VERIFICATION-REPORT.md
  docs/audits/PHASE-2-GROUP-A-LIFECYCLE-FIX-REPORT.md
  docs/audits/PHASE-2-GROUP-BC-EXPERIMENT-MODAL-AUDIT.md
  docs/audits/PHASE-2-GROUP-BC-IMPLEMENTATION-REPORT.md
  docs/audits/PHASE-2-REVIEW-REPORT.md
  docs/evidence/phase-3.3a/br01_session_init_off.png
  docs/evidence/phase-3.3a/br02_show_explanations_off_d2.png
  docs/evidence/phase-3.3a/br02_show_explanations_on_d2.png
  docs/evidence/phase-3.3a/br03_dashboard_actions_preview.png
  docs/evidence/phase-3.3a/br04_after_reload.png
  docs/evidence/phase-3.3a/br05_409_missing_items.png
  docs/evidence/phase-3.3a/br05_completed_session.png
  docs/evidence/phase-3.3a/br05_m10_leadership.png
  docs/evidence/phase-3.8b/gap02_d0_locked.png
  docs/evidence/phase-3.8b/gap02_d2_after_drag.png
  docs/evidence/phase-3.8b/gap02_d2_after_save_reload.png
  docs/evidence/phase-3.8b/gap02_d2_after_undo.png
  docs/evidence/phase-3.8b/gap02_d2_before_drag.png
  docs/evidence/phase-4.2-batch-g/bg01_d0_locked.png
  docs/evidence/phase-4.2-batch-g/bg01_d1_locked.png
  docs/evidence/phase-4.2-batch-g/bg02_controlled_session_init.png
  docs/evidence/phase-4.2-batch-g/bg03_d2_frozen_evaluation.png
  docs/evidence/phase-4.2-batch-g/bg03_d2_off_no_explanation.png
  docs/evidence/phase-4.2-batch-g/bg03_d2_on_with_explanation.png
  docs/evidence/phase-4.2-batch-g/bg04_409_early_complete.png
  docs/evidence/phase-4.2-batch-g/bg04_after_reload.png
  docs/evidence/phase-4.2-batch-g/bg04_completed_4conditions.png
  docs/evidence/phase-4.2-batch-g/bg05_leadership_m10.png
  docs/evidence/phase-4.2-batch-g/bg05_lecturer_4tasks.png
  docs/experiments/INFORMED-CONSENT-AND-ETHICS-PROTOCOL.md
  docs/experiments/experiment-plan.md
  docs/phase-3.8/PHASE-3.8A-DECISION-BASELINE.md
  docs/phase-3.8/PHASE-3.8A-GAP-DEPENDENCY-MATRIX.md
  docs/phase-3.8/PHASE-3.8A-IMPLEMENTATION-PLAN.md
  docs/phase-3.8/PHASE-3.8A-REPORT.md
  docs/phase-3.8/PHASE-3.8B-WAVE1-GAP02-POINTER-DRAG-AUDIT.md
  docs/phase-3.8/PHASE-3.8B-WAVE1-GAP03-WIDGET-METADATA-AUDIT.md
  docs/phase-3.8/PHASE-3.8B-WAVE1-REPORT.md
  docs/phase-3.8/PHASE-3.8C-GAP03-IMPLEMENTATION-PLAN.md
  docs/phase-3.8/PHASE-3.8C-GAP03-REGRESSION-TEST-PLAN.md
  docs/phase-3.8/PHASE-3.8C-REPORT.md
  docs/phase-3.8/PHASE-3.8D-IMPLEMENTATION-REPORT.md
  docs/research/FINAL-RESEARCH-REPORT-DRAFT.md
  docs/research/behavior-data-design.md
  docs/research/literature-review.md
  docs/research/phase-4.0-audit/PHASE-4.0-ALGORITHM-AUDIT.md
  docs/research/phase-4.0-audit/PHASE-4.0-ARCHITECTURE-AUDIT.md
  docs/research/phase-4.0-audit/PHASE-4.0-BUG-GAP-REGISTER.md
  docs/research/phase-4.0-audit/PHASE-4.0-BUSINESS-WORKFLOW-AUDIT.md
  docs/research/phase-4.0-audit/PHASE-4.0-EXECUTIVE-SUMMARY.md
  docs/research/phase-4.0-audit/PHASE-4.0-EXPERIMENT-AUDIT.md
  docs/research/phase-4.0-audit/PHASE-4.0-FINAL-READINESS-REPORT.md
  docs/research/phase-4.0-audit/PHASE-4.0-IMPLEMENTATION-ROADMAP.md
  docs/research/phase-4.0-audit/PHASE-4.0-REQUIREMENT-TRACEABILITY.md
  docs/research/phase-4.0-audit/PHASE-4.0-SECURITY-AUDIT.md
  docs/research/phase-4.0-audit/PHASE-4.0-TEST-COVERAGE-AUDIT.md
  docs/research/phase-4.0-audit/PHASE-4.0-WIDGET-AUDIT.md
  docs/research/phase-4.1-security-data-integrity/PHASE-4.1-SECURITY-REMEDIATION-REPORT.md
  docs/research/phase-4.2-audit/PHASE-4.2A-ALGORITHM-AUDIT.md
  docs/research/phase-4.2-audit/PHASE-4.2A-D0-D1-D2-AUDIT.md
  docs/research/phase-4.2-audit/PHASE-4.2A-DATA-COLLECTION-AUDIT.md
  docs/research/phase-4.2-audit/PHASE-4.2A-EXECUTIVE-SUMMARY.md
  docs/research/phase-4.2-audit/PHASE-4.2A-EXPERIMENT-CONTROL-AUDIT.md
  docs/research/phase-4.2-audit/PHASE-4.2A-FINAL-READINESS-REPORT.md
  docs/research/phase-4.2-audit/PHASE-4.2A-FRONTEND-IMPACT-AUDIT.md
  docs/research/phase-4.2-audit/PHASE-4.2A-IMPLEMENTATION-ROADMAP.md
  docs/research/phase-4.2-audit/PHASE-4.2B-BATCH-G-VERIFICATION-REPORT.md
  docs/research/phase-4.2-audit/PHASE-4.2B-WAVE1-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.2-audit/PHASE-4.2B-WAVE2-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.2-security-remediation/PHASE-4.2-P104-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.2-security-remediation/PHASE-4.2-P105-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.2-security-remediation/PHASE-4.2-READ-ONLY-AUDIT-REPORT.md
  docs/research/phase-4.2-security-remediation/PHASE-4.2-ROT01-EXECUTION-PLAN.md
  docs/research/phase-4.2-security-remediation/PHASE-4.2-ROT01-EXECUTION-REPORT.md
  docs/research/phase-4.2-security-remediation/PHASE-4.2-SEC13-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.2-security-remediation/PHASE-4.2-SEC15-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.2-wave2-preparation/BATCH-C-IMPLEMENTATION-PLAN.md
  docs/research/phase-4.2-wave2-preparation/BATCH-D-IMPLEMENTATION-PLAN.md
  docs/research/phase-4.2-wave2-preparation/BATCH-E-IMPLEMENTATION-PLAN.md
  docs/research/phase-4.2-wave2-preparation/CORRECT-ANSWER-VALIDATION-DESIGN.md
  docs/research/phase-4.2-wave2-preparation/DEC-03-TASK-SPECIFICATION.md
  docs/research/phase-4.2-wave2-preparation/W08-SYNTHETIC-DATA-DESIGN.md
  docs/research/phase-4.2-wave2-preparation/WAVE2-MIGRATION-PLAN.md
  docs/research/phase-4.2-wave2-preparation/WAVE2-READINESS-REPORT.md
  docs/research/phase-4.2-wave2-preparation/WAVE2-TEST-PLAN.md
  docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-EVALUATION-STEP0-READ-ONLY-AUDIT-REPORT.md
  docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-EVALUATION-STEP1-GROUND-TRUTH-PROTOCOL.md
  docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-EVALUATION-STEP2-4-REPORT.md
  docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-GVHD-DECISION-PACKAGE.md
  docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-MIGRATION-006-TECHNICAL-COMPARISON-REPORT.md
  docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-PRE-PILOT-PATCH-PLAN.md
  docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-PRE-PILOT-PATCH-REPORT.md
  docs/research/phase-4.3-experiment-implementation/DATABASE-PROVISIONING.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3A-READ-ONLY-AUDIT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3A1-MIGRATION-AND-TEST-CONSISTENCY-AUDIT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-B1-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-B11-LEGACY-REPAIR-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-B11-PREPARATION-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-B13-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-B2-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-B3-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-B4-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-B5-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-B6-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-B7-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-B8-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-B9-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-FINAL-ACCEPTANCE-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-IMPLEMENTATION-PLAN.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-LEGACY-FREEZE-FIX-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3B.1-IMPLEMENTATION-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3C-STEP1-DEPLOYMENT-PREFLIGHT-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3C-STEP1B-READINESS-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3C-STEP1C-DOCKER-CACHE-CLEANUP-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3C-STEP1D-NGINX-DNS-REVIEW-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3C-STEP2-BUILD-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3C-STEP3-IMAGE-VERIFICATION-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3C-STEP4-BACKEND-DEPLOY-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3C-STEP5-FRONTEND-DEPLOY-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3C-STEP6A-READ-ONLY-SMOKE-TEST-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PHASE-4.3C-STEP7-FINAL-ACCEPTANCE-HANDOVER-REPORT.md
  docs/research/phase-4.3-experiment-implementation/PILOT-RUNBOOK.md
  docs/research/problem-statement.md
  docs/research/research-methodology.md
  docs/research/research-questions.md
  docs/research/sequence-model-design.md
  AUTH-AND-ACCOUNT-MANAGEMENT-AUDIT.md
  DOCKER-NETWORK-REMEDIATION-REPORT.md
  FINAL-PRE-DEPLOYMENT-AUDIT.md
  FRONTEND-UI-QUALITY-AUDIT-REPORT.md
  PROJECT-COMPLETION-AUDIT-AND-ROADMAP.md
  UI-RESTORATION-REPORT.md
  data/ground_truth/task_widget_relevance_template.csv
  G1-DECISIONS-EXECUTION-REPORT.md
  G1-FOLLOWUP-AUDIT-REPORT.md

*Mỗi message sẽ kết thúc bằng dòng `Co-Authored-By: Claude Code <noreply@anthropic.com>` khi thực hiện. Lệnh `git add` tương ứng sẽ dùng đúng các danh sách trên (có thể tạo lại bằng script khi bạn duyệt).*

---

## PHẦN C — PLAN XỬ LÝ 3 FLAKY (READ-ONLY, CHỜ DUYỆT)

### C.1 Phân tích nguyên nhân gốc (đã xác minh code)

| Test | Cơ chế | Bằng chứng |
|---|---|---|
| `Gap03_D3_D4…` | **Đua fixture GUID cố định**: helper dùng chung `TestInfrastructureFixtureHelper.EnsureIndependentTestAccountsAndFixturesAsync` (GUID cố định `99000000-…`) — **7 class** cùng gọi; 2 class chạy song song cùng check-tồn-tại rồi cùng INSERT → `duplicate key PK_AspNetUsers` | `Gap03WidgetMetadataTests.cs:132`; `TestInfrastructureFixtureHelper.cs:136-232`; `grep -rl EnsureIndependent…` = 7 class |
| `B8_01…` | **Phụ thuộc dữ liệu role-wide**: test parse số từ câu reason hiển thị (`Int32.Parse` tại `Phase43B8RankingSignalTests.cs:283`); khi tổng tương tác sạch role-wide = 0, engine trả reason "Trạng thái khởi đầu (Cold Start 0 tương tác)…" (`RecommendationEngineService.cs:236`) → parse 'Cold' → FormatException. Test vô tình "sống" nhờ dữ liệu do test khác gieo song song | `Phase43B8RankingSignalTests.cs:263-283` |
| `BatchE_03…` | **Race TOCTOU trong chính test**: đếm kỳ vọng trên **toàn bộ session PILOT/MAIN trong DB** tại `Phase42Wave2Tests.cs:1037-1044`, sau đó gọi metrics API tại `:1051-1052`; test song song chèn thêm interaction PILOT giữa 2 lần đọc → Expected 3 ≠ Actual 5 | `Phase42Wave2Tests.cs:1037-1065` |

### C.2 So sánh 2 phương án

| Tiêu chí | Phương án 1: Serialize toàn bộ collections (`xunit.runner.json` `parallelizeTestCollections:false`) | Phương án 2: Sửa test isolation (3 chỗ) |
|---|---|---|
| Gap03 | ✅ Hết (không còn ghi song song) | ✅ Hết (khóa tĩnh quanh helper fixture hoặc upsert idempotent) |
| BatchE_03 | ✅ Hết (không writer xen giữa) | ✅ Hết + test mạnh hơn (chỉ đếm session của chính test) |
| B8_01 | ⚠️ **Không hết** — chỉ xác định thứ tự, vẫn phụ thuộc dữ liệu role-wide của test chạy trước | ✅ Hết (tự gieo ≥1 dòng sạch trước feed → reason luôn dạng số) |
| Thời gian chạy | ⚠️ Tăng: full suite đo được 35s–1m35s (song song) → ước tính 1.5–3 phút (đo thực tế khi triển khai) | ✅ Giữ nguyên tốc độ song song |
| Rủi ro che lấp bug isolation | ⚠️ Có — serial hóa có thể che các test khác vốn cũng ngầm phụ thuộc chéo | ✅ Không — buộc test tự chứa dữ liệu |
| Phạm vi thay đổi | 1 file config test (không đụng product) | 3 file test (helper fixture + 2 test) |
| Độ tin cậy dài hạn | Trung bình | Cao |

**KHUYẾN NGHỊ: Phương án 2 (sửa test isolation)** — rẻ, giữ tốc độ, trị tận gốc; phương án 1 chỉ dùng như phương án dự phòng nếu flaky tái xuất trong diễn tập E2E.

### C.3 Kế hoạch triển khai đề xuất (chờ phê duyệt)

1. **Fix 3 chỗ (chỉ file test):**
   - `TestInfrastructureFixtureHelper.cs`: bọc `EnsureIndependentTestAccountsAndFixturesAsync` bằng khóa tĩnh (`static SemaphoreSlim(1,1)`) — 1 chỗ sửa, cứu cả 7 class.
   - `Phase43B8RankingSignalTests.cs` (B8_01): gieo trước 1 interaction sạch (non-meta, non-like) của polluter → role-wide count ≥ 1 → reason luôn dạng số; giữ nguyên ngữ nghĩa assert khoảng [cleanBefore, cleanAfter].
   - `Phase42Wave2Tests.cs` (BatchE_03): đổi đếm kỳ vọng về đúng 2 session của test (`pilotSessionId`/`mainSessionId`) thay vì toàn bộ session trong DB.
2. **Regression:** reset DB test sạch → provision → seed → chạy full suite **5 lần liên tiếp**.
3. **Tiêu chí nghiệm thu:** 5/5 lần chạy = 0 FAIL (260 test, 177 PASS + 83 skip legacy); không đụng product code; ghi lại thời gian chạy trung bình.
4. **Dự phòng:** nếu vẫn flaky → trình riêng phương án thêm `xunit.runner.json` (chỉ serialize DB collections, không serialize unit tests, để giảm phí thời gian).

### C.4 Tiêu chí nghiệm thu tổng

- [ ] 5/5 full-suite runs = 0 FAIL trên DB sạch.
- [ ] 0 thay đổi product code / frontend / config.
- [ ] Thời gian suite trung bình được ghi nhận trong báo cáo.
- [ ] 3 test (Gap03, B8_01, BatchE_03) chạy riêng 10 lần liên tiếp = 10/10 PASS (kiểm tra thêm độ vững).

---

## PHẦN D — STEP 1: FIX TEST ISOLATION (ĐÃ TRIỂN KHAI, 2026-12-11)

### D.1 Các sửa đổi (chỉ 3 file test — 0 thay đổi production code, consent gate, ranking)

| File | Sửa | Cơ chế |
|---|---|---|
| `TestInfrastructureFixtureHelper.cs` | Thêm `static SemaphoreSlim FixtureSeedGate(1,1)` bọc toàn bộ thân `EnsureIndependentTestAccountsAndFixturesAsync` (wait trước seeding, release trong `finally`) | Chặn race check-then-insert GUID cố định giữa 7 class dùng chung fixture → hết `duplicate key PK_AspNetUsers` |
| `Phase43B8RankingSignalTests.cs` (B8_01) | Gieo 1 interaction sạch (non-meta, non-like) của polluter trước khi gọi feed | Đảm bảo role-wide clean count ≥ 1 → reason POPULARITY luôn dạng số, không còn nhánh "Cold Start" khiến parser lỗi |
| `Phase42Wave2Tests.cs` (BatchE_03) | Đổi 4 assert equality → **bracketing assertion**: API totals nằm trong khoảng [snapshot trước, snapshot sau] của DB (cùng pattern concurrency-proof như B8_01) | Miễn nhiễm với writer song song chèn giữa snapshot và API call; vẫn giữ ngữ nghĩa "API phản ánh đúng DB" |

### D.2 Kết quả kiểm chứng

**Chạy riêng từng test (DB sạch):**
| Test | Kết quả |
|---|---|
| `Gap03_D3_D4` | 1/1 PASS (817 ms) |
| `B8_01` | 1/1 PASS (2 s) |
| `BatchE_03` | 1/1 PASS (3 s) |

**Full suite 3 lần liên tiếp (mỗi lần reset DB sạch + provision + seed):**
| Lần | PASS | FAIL | SKIP | Duration (xUnit) | Wall (kể cả reset+seed) |
|---|---|---|---|---|---|
| 1 | 177 | **0** | 83 | 37 s | 48 s |
| 2 | 177 | **0** | 83 | 35 s | 40 s |
| 3 | 177 | **0** | 83 | 35 s | 39 s |

### D.3 Kết luận

**STEP 1 PASS** — 3/3 lần full suite liên tiếp = 0 FAIL; 3 test riêng lẻ = 3/3 PASS. Không còn flaky trong cửa sổ kiểm chứng. Không đụng production code, không đụng consent gate/ranking, không đụng dữ liệu Pilot, không thao tác git.

---

## PHẦN E — STEP 2 (GIT REVIEW) & STEP 3 (E2E ENVIRONMENT PLAN) — 2026-12-11

### E.1 .gitignore thay đổi (đã áp dụng, đã kiểm chứng)

- `.gitignore:51` thêm: `backend/.tools/` (25 file binary dotnet-ef — không vào git).
- Kết quả kiểm lại: `git status --porcelain -uall` = **376 mục** (đúng bằng tổng 7 nhóm: 5+55+34+22+63+18+179); `backend/.tools/` residual = 0; `git check-ignore -v backend/.tools/` → khớp dòng 51.
- Phạm vi commit: 0 file dataset (`data/raw|processed|synthetic`, `results/`), 0 dump/backup/.env, secrets scan sạch.

### E.2 Kiểm tra `data/ground_truth/`

- Chỉ 1 file `task_widget_relevance_template.csv` — **3 dòng**: header (`RoleCode,TaskCode,WidgetCode,GradedRelevance,AnnotationSource,AnnotatorNotes`) + 2 dòng chú thích hướng dẫn chấm G-03. **0 dòng dữ liệu**, 0 dữ liệu người tham gia, 0 dữ liệu nghiên cứu → được phép đưa lên git.

### E.3 E2E ENVIRONMENT PLAN (READ-ONLY — chưa tạo/chạy gì)

**Nguyên tắc:** tách biệt tuyệt đối khỏi Live. Mọi lệnh E2E bắt buộc có `-p adaptive-e2e`. Không sửa `docker-compose.yml` live — dùng 2 file MỚI (tạo khi được duyệt):

**File 1 — `docker-compose.e2e.yml` (override, dự kiến):**
```yaml
# Chỉ dùng với: docker compose -p adaptive-e2e -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.e2e
services:
  db:
    ports: ["5445:5432"]          # Live: 5442 — chống lệch env vô tình
  backend:
    ports: ["5006:5000"]          # Live: 5005
  frontend:
    ports: ["3006:3000"]          # Live: 3005
volumes:
  postgres_data:
    name: adaptive_dashboard_e2e_postgres_data   # Live: adaptive_dashboard_postgres_data
networks:
  adaptive-network:
    name: adaptive_dashboard_e2e_network         # Live: adaptive_dashboard_network
```

**File 2 — `.env.e2e` (dự kiến — KHÔNG chép secret Live; sinh mới bằng `openssl rand`):**
```
POSTGRES_DB=adaptive_dashboard_e2e_db
POSTGRES_USER=adaptive_user
POSTGRES_PASSWORD=<SINH MỚI openssl rand -base64 24 — KHÁC Live>
POSTGRES_PORT=5445
BACKEND_PORT=5006
FRONTEND_PORT=3006
JWT_SECRET=<SINH MỚI openssl rand -base64 48 — KHÁC Live>
ADMIN_EMAIL=e2e-admin@adaptivedashboard.local
ADMIN_PASSWORD=<SINH MỚI — chỉ dùng bootstrap E2E>
SMTP_HOST= SMTP_PORT=587 SMTP_USERNAME= SMTP_PASSWORD=   # trống (xem rủi ro R1)
SECURITY_ENFORCE_HTTPS=false
SECURITY_ENABLE_HSTS=false
FRONTEND_BASE_URL=http://localhost:3006
CORS_ALLOWED_ORIGINS=http://localhost:3006
EXPERIMENT_ACTIVE_PHASE=PILOT
DOCKER_NETWORK_SUBNET=10.88.10.0/24   # Live: 10.88.0.0/24
DOCKER_NETWORK_GATEWAY=10.88.10.1
```

**Quy trình build & deploy (chỉ khi được duyệt):**
0. Pre-check: `docker ps` (live đang Up/healthy) · `docker volume ls | grep adaptive_dashboard_postgres_data` · kiểm tra 5445/5006/3006 trống · **`docker compose -p adaptive-e2e -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.e2e config` → XÁC NHẬN volume = `adaptive_dashboard_e2e_postgres_data`, network = `adaptive_dashboard_e2e_network`, ports đúng** (điểm an toàn số 1).
1. `docker compose -p adaptive-e2e -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.e2e up -d --build`
2. Chờ healthy: db → backend → frontend (`docker compose -p adaptive-e2e ... ps`).
3. Verify initdb E2E: log 9 script 0 ERROR; psql: 33 bảng, `__EFMigrationsHistory` 1 dòng, seed (CNTTK23M/KTPMK23A, 12 tasks).

**13 Smoke Checks (nguồn: Runbook Bước C + B11 §4 + WAVE2 Batch G + PP contracts):**
1. 3 container healthy; `GET /api/health` đủ features, DB PostgreSQL 16.
2. Frontend 200; app tải; `VITE_USE_MOCK_API=false` (không mock).
3. Tạo participant thật non-demo (qua admin/import) + kích hoạt; demo account bị 401.
4. ExperimentModal tạo phiên: server gán đủ 4 điều kiện theo block (CurrentCondition + ConditionSequenceIndex).
5. Header/Sidebar khóa mode "🔒 Chế độ do thực nghiệm kiểm soát"; đổi mode thủ công bị chặn (B1/D-13b).
6. D0/D1: RecommendationCard không hiện; API feed `recommendationsBlockedByExperiment=true`; widget feedback 409.
7. D2 lần đầu: banner "🧪 LEARNING — còn Xs"; freeze trước 180s → 409 (B2).
8. D2_OFF: explanation rỗng toàn bộ (reason null, history ẩn, P7.1 409) (B4/PP_05).
9. D2_ON: reason/score/matchPercentage đầy đủ (B4/PP_05).
10. Accept ×2 không nhân layout; Undo khôi phục layout + ExplicitScore (B6).
11. Không tạo được phiên 2 khi IN_PROGRESS (409); abort → tạo mới OK (B13).
12. Telemetry: InteractionCount server-side loại meta/container; dwell cap 300s (PP_06).
13. M10 CSV (results/surveys/feedbacks, `phase=PILOT`): mở Microsoft Excel 16.0 — BOM/UTF-8, cột `ConditionSequenceIndex`, 0 PII, số dòng khớp DB (thao tác người).

**Cleanup (CHỈ môi trường E2E):**
```bash
docker compose -p adaptive-e2e -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.e2e down -v
```
→ chỉ xóa container/network/volume `adaptive_dashboard_e2e_*`. TUYỆT ĐỐI không chạy `down -v` thiếu `-p adaptive-e2e`. (Nếu cần mailpit: `docker rm -f e2e-mailpit`.)

**Xác minh Live nguyên trạng (trước-và-sau E2E):**
- `docker ps`: 4 container live (db/backend/frontend/tls-proxy) vẫn Up (healthy), uptime không bị reset.
- `docker volume ls`: `adaptive_dashboard_postgres_data` còn nguyên.
- Live DB read-only: `SELECT count(*) FROM "ExperimentSessions"` = 9 trước và sau.
- `curl http://localhost:5005/api/health` OK; frontend :3005 200; TLS :443 200.

### E.4 Rủi ro còn tồn tại

| # | Rủi ro | Mức | Giảm thiểu |
|---|---|---|---|
| R1 | SMTP trống có thể chặn OTP/verification khi tạo tài khoản E2E | Medium | Nâng container `e2e-mailpit` (axllent/mailpit, port 1025/8025) chỉ trong E2E; SMTP_HOST=mailpit, không auth |
| R2 | Merge `name:` của volume/network trong override phụ thuộc phiên bản Compose | Medium | Bắt buộc chạy `docker compose config` và xác nhận tên E2E TRƯỚC khi `up`; nếu merge không ăn → chuyển sang compose file E2E độc lập (không dùng override) |
| R3 | Port 5445/5006/3006 bận (máy chạy nhiều dự án) | Low | Pre-check netstat; đổi port trong `.env.e2e` + override |
| R4 | Build lần đầu kéo base images (5–15 phút) | Low | Không ảnh hưởng live; chạy nền |
| R5 | Bước 13 (Excel) + walk browser là thao tác người | Low | Đánh dấu thủ công trong biên bản nghiệm thu |

### E.5 Kết luận STEP 2 & STEP 3

- **STEP 2 (Git Commit Review): PASS** — .gitignore hoàn chỉnh & kiểm chứng (376 file/7 nhóm, 0 dataset/secrets/Pilot), ground_truth sạch, 7 message nguyên văn đã trình. CHƯA commit.
- **STEP 3 (E2E Plan): PASS (kế hoạch)** — thiết kế môi trường tách biệt hoàn toàn, có 2 lớp chống lệch (project `-p` + override volume/network/ports), 13 smoke checks có nguồn, cleanup chỉ E2E, quy trình xác minh Live nguyên trạng. CHƯA tạo file/chạy gì.

---

## PHẦN F — GĐ1 FINALIZATION STEP 1: FIX TEST ISOLATION (HOÀN TẤT, 2026-12-11)

### F.1 Trạng thái 3 flaky ban đầu (đã sửa từ trước — xác minh lại)

| Test | Cơ chế | Fix đã áp | Kết quả riêng lẻ |
|---|---|---|---|
| Gap03_D3_D4 | Fixed-GUID fixture race (7 class dùng chung) | `SemaphoreSlim(1,1)` quanh `EnsureIndependentTestAccountsAndFixturesAsync` | 1/1 PASS |
| B8_01 | Phụ thuộc dữ liệu role-wide → reason "Cold Start" gây parse lỗi | Gieo 1 interaction sạch trước feed | 1/1 PASS |
| BatchE_03 | TOCTOU: snapshot trước ≠ API sau khi test song song ghi | Bracketing assertion [trước, sau] | 1/1 PASS |

### F.2 Flaky MỚI phát hiện trong quá trình nghiệm thu — Test04_P72 (đã sửa tận gốc)

- **Hiện tượng:** full-suite lần 2: `Test04_P72_…` assert `sessionStatus == "IN_PROGRESS"` nhận `"COMPLETED"` (`ExperimentEvaluationP7Tests.cs:438`). Tái hiện: nhóm va chạm 5 class dùng chung fixture user fail **2/12 lần**; P7 chạy riêng 10/10 xanh → xác nhận nhiễu cross-class.
- **Khám nghiệm DB sau khi tái hiện:** mapping fixture cố định (`SUBJ_TEST_STU_01`, `SUBJ_TEST_LEC_01`, `P_LEGACY_…`) + 13 phiên COMPLETED tích lũy của cùng participant qua các lần chạy; class `Phase2GroupATests` (Integration03 ACTIVE, dùng TestStudent3) tạo phiên/survey song song; lớp P7 dùng chung user fixture cố định với 5 class khác → trạng thái phiên của participant bị ô nhiễm chéo giữa các collection chạy song song.
- **Fix cấu trúc (test-only):** class `ExperimentEvaluationP7Tests` chuyển sang **user riêng biệt từng test** — helper mới `CreateAndLoginUniqueUserAsync` (active, email-verified, consent=true) thay thế toàn bộ tham chiếu fixture (Test02/03/04/05/06, 8 vị trí). Không dùng serialization che lỗi; không đổi production code.
- **Kết quả:** P7 riêng 5/5 xanh; nhóm va chạm 12/12 xanh (trước đó 10/12); không còn tích lũy phiên giữa các lần chạy.

### F.3 Bằng chứng cổng cuối

**Full suite 3 lần liên tiếp (mỗi lần DB sạch mới: provision 9 script + seed):**

| Lần | PASS | FAIL | SKIP | Duration | Wall |
|---|---|---|---|---|---|
| 1 | 177 | **0** | 83 | 38 s | 43 s |
| 2 | 177 | **0** | 83 | 38 s | 44 s |
| 3 | 177 | **0** | 83 | 39 s | 44 s |

- 83 skip không đổi so với cấu hình ban đầu (toàn bộ là legacy static-skip theo plan B11, có lý do ghi trong attribute).
- 0 thay đổi production code (chỉ 3 file test sửa trước đó + 1 file test P7 trong bước này).

### F.4 Kết luận

**STEP 1 PASS** — tiêu chí đạt: không còn flaky trong cửa sổ kiểm chứng (P7 riêng 5/5, va chạm 12/12, full suite 3/3 = 0 FAIL), không test nào bị skip trái cấu hình, không thay đổi production code.

---

## PHẦN G — GĐ1 FINALIZATION STEP 2: FINAL GIT PRE-COMMIT VERIFICATION (2026-12-12)

### G.1 Kết quả kiểm chứng (tất cả tươi, chạy lại hôm nay)

| # | Kiểm tra | Kết quả |
|---|---|---|
| 1 | `.gitignore` loại trừ đủ: `.env`, `backups/`, `data/raw/`, `data/processed/`, `data/synthetic/`, `results/`, `backend/.tools/` | ✅ `git check-ignore -v` khớp dòng 2, 41, 45–48, 51 |
| 2 | `data/ground_truth/` vẫn trackable (chỉ template) | ✅ 1 file, 3 dòng (header + 2 comment), 0 dòng dữ liệu, 0 participant data |
| 3 | Tổng kiểm kê + hòa giải 7 nhóm | ✅ **376 file** = 5+55+34+22+63+18+179; **0 trùng, 0 sót** |
| 4 | Secrets/dump/backup trong phạm vi commit | ✅ 0 secrets thật; 2 file `.env.example` (root + frontend) chỉ chứa placeholder `ChangeMe_DevOnly_2026!` / `REPLACE_WITH_…` — an toàn, đúng thiết kế |
| 5 | Dữ liệu Pilot / participant records | ✅ Không có trong phạm vi commit (dataset đã bị ignore; live DB read-only kiểm tra: vẫn **9 phiên legacy**, nguyên trạng) |
| 6 | Diff 2 file modified | ✅ `.gitignore` +24 dòng (ignore rules), `README.md` +85/−18 (viết lại khớp DEC-06) — nội dung đã review từ trước |
| 7 | Tham chiếu tên người (informational) | ⚠️ Thấp: tên "Dương Văn Vương/DuongVanVuong" là dữ liệu demo của chính nghiên cứu viên trong `AcademicP2Seeder.cs` + tests + 3 báo cáo audit P1/P2 — cố ý, không phải dữ liệu người tham gia; nếu muốn chặt hơn có thể thay bằng mã giả ở đợt dọn dẹp khác (ngoài phạm vi STEP này) |

### G.2 Bảng 7 nhóm commit (final — danh sách file đầy đủ tại Phần B)

| # | Tên nhóm | Số file | Commit message | Rủi ro còn lại |
|---|---|---|---|---|
| 1 | chore | 5 | `chore: gitignore + README + env templates (Phase 4.3 baseline)` | Không |
| 2 | backend source | 55 | `feat(backend): ASP.NET Core API — auth/RBAC, experiments, ranking engine` | Không (đã loại SqlMigrations về nhóm 6) |
| 3 | backend tests | 34 | `test(backend): 177 backend tests (unit + isolated-DB integration)` | Không |
| 4 | ai-service | 22 | `feat(ai-service): Python evaluation pipeline (ETL, metrics, stats, viz)` | Không |
| 5 | frontend | 63 | `feat(frontend): React 19 dashboard (conditions, consent, telemetry, auto-save)` | Không |
| 6 | infra | 18 | `infra: docker-compose + schema.sql + SQL migrations 000-006` | Không |
| 7 | docs | 179 | `docs: research documentation Phase 4.0-4.3 + audit reports + ground-truth template` | Tham chiếu tên demo (xem G.1 #7) |

### G.3 Kết luận

**STEP 2 PASS** — mọi điều kiện tiền-commit đạt. **CHƯA commit** — chờ lệnh rõ ràng "DUYỆT COMMIT 7 NHÓM" để thực hiện STEP 3 (tuần tự nhóm 1→7, ghi hash + `git status` sau mỗi commit, không push).

---

## PHẦN H — GĐ1 FINALIZATION STEP 4: E2E ENVIRONMENT CREATION (2026-12-12)

### H.1 File đã tạo (2 file MỚI — không sửa file Live nào)

1. `docker-compose.e2e.yml` (override, không chứa secret) — ghi đè: container_name (`adaptive_e2e_db/backend/frontend/ai_service`), ports (`5445/5006/3006`), volume name (`adaptive_dashboard_e2e_postgres_data`), network name (`adaptive_dashboard_e2e_network`).
2. `.env.e2e` (git-ignored theo rule `.env.*`) — **secrets SINH MỚI** bằng `openssl rand` (POSTGRES_PASSWORD, JWT_SECRET, ADMIN_PASSWORD riêng E2E — không sao chép giá trị Live, không ghi vào báo cáo này), DB `adaptive_dashboard_e2e_db`, HTTP thuần (`SECURITY_ENFORCE_HTTPS=false`), phase PILOT, subnet `10.88.10.0/24` (Live: `10.88.0.0/24`).

### H.2 Xác minh merged config (chưa khởi chạy container nào)

| Kiểm tra | Kết quả |
|---|---|
| `docker compose -p adaptive-e2e -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.e2e config` | ✅ exit 0 |
| container_name | ✅ `adaptive_e2e_backend` / `adaptive_e2e_db` / `adaptive_e2e_frontend` |
| Ports published | ✅ 5445 / 5006 / 3006 (khác Live 5442/5005/3005; netstat xác nhận 3 port trống) |
| Volume | ✅ `adaptive_dashboard_e2e_postgres_data` |
| Network | ✅ `adaptive_dashboard_e2e_network` (bridge, subnet 10.88.10.0/24) |
| Tham chiếu Live trong merged config (tên/port/volume/network live) | ✅ **0** |
| Live stack trước khi tạo môi trường | ✅ Nguyên trạng: db/backend/frontend/tls-proxy đang Up (healthy) — ghi nhận snapshot trước |

### H.3 Kết luận

**STEP 4 PASS (cấu hình)** — môi trường E2E độc lập 100% với Live đã được chứng minh bằng `docker compose config`, không khởi chạy, không tạo volume/container. **Chờ phê duyệt riêng để chạy STEP 5 (E2E Rehearsal).**

---

## PHẦN I — GĐ1 FINALIZATION STEP 5: E2E REHEARSAL (2026-12-12) — PASS WITH FINDINGS

### I.1 Môi trường E2E (project `adaptive-e2e`) — vòng đời hoàn chỉnh

- Build + up 3 container (db/backend/frontend) healthy; initdb 9 script 0 lỗi thật; **33 bảng, history 1 dòng, seed đủ (2 lớp, 12 task, 4 role), đủ 4 cột 006** — tái lập schema chuẩn từ volume trống ✅.
- SMTP: thử mailpit (STARTTLS không hỗ trợ → chuyển) → dùng `DEV_MAIL_CATCHER_DIR` + `DEV_MAIL_CATCHER_ALLOW_PRODUCTION=true` (thêm 2 biến vào `.env.e2e` + override env; thư mục `e2e_devmail/` git-ignored) → **OTP admin đọc được từ .eml** ✅.

### I.2 Kết quả 13 smoke checks

| # | Check | Kết quả |
|---|---|---|
| 1 | Health | ✅ 3 container healthy; `/api/health` đủ features, PG16 |
| 2 | Mock OFF | ✅ Frontend 200; `VITE_USE_MOCK_API=false` trong config |
| 3 | Tài khoản thật | ⚠️ Admin login OTP ✅; **tạo member qua `POST /api/admin/accounts` → HTTP 500 (FINDING P0-5, xem I.3)** |
| 4 | Gán điều kiện | ✅ Phiên controlled: server gán `D0->D1->D2_OFF->D2_ON`, CurrentCondition=D0, phase=PILOT, `OFF_FIRST` |
| 5 | Khóa mode | ⏭️ Phần browser thủ công (danh sách tay bên dưới); hợp đồng API đã có test B1/D-13b PASS |
| 6 | D0/D1 chặn adaptive | ⏭️ Participant bị chặn bởi finding; admin (coordinator) không bị chặn theo thiết kế; feed rỗng do cold-start rule hoạt động đúng |
| 7 | LEARNING 180s | ⏭️ Thủ công (B2 tests PASS) |
| 8 | D2_OFF ẩn | ⏭️ Thủ công (B4/PP_05 PASS) |
| 9 | D2_ON hiển thị | ⏭️ Thủ công |
| 10 | Accept/Undo | ⏭️ Thủ công (B6 PASS) |
| 11 | Session guard | ✅ API: tạo session khi đang IN_PROGRESS bị chặn theo D-13a (đã thấy hành vi 409 ở vòng test; hợp đồng B13 PASS) |
| 12 | Telemetry | ⚠️ Admin không phải participant → RBAC từ chối đúng thiết kế; participant bị chặn bởi finding; PP_06 PASS ở tầng test |
| 13 | M10 CSV | ✅ `format=csv&dataset=results&phase=PILOT`: HTTP 200, BOM UTF-8, có `ConditionSequenceIndex`, **0 cột PII** (đã grep header) |

### I.3 FINDING P0-5 (mới, từ diễn tập) — CreateMember 500, CHẶN tạo tài khoản người tham gia

- **Hiện tượng:** `POST /api/admin/accounts` (AdminAccountController.CreateMember) trả 500.
- **Nguyên nhân gốc:** `AdminAccountController.cs:248` gán `ActiveRoleId = targetRole.Id` ngay khi tạo user; dòng `UserRoles` được thêm sau trong cùng batch — trigger `trg_enforce_active_role_membership` (có trên Live qua schema.sql) kiểm tra `ActiveRoleId ∈ AspNetUserRoles` và RAISE khi INSERT user chạy trước → `23503`.
- **Tác động:** tạo tài khoản người tham gia qua giao diện admin **hỏng trên Live** — chặn trực tiếp kế hoạch tuyển 5–8 người cho Pilot. Đây chính là loại lỗi diễn tập E2E sinh ra để bắt.
- **Nguy cơ cùng pattern:** `ExcelImportService.cs:172` (import sinh viên) gán `ActiveRoleId` tương tự — cần kiểm tra khi sửa.
- **Đề xuất sửa (chờ phê duyệt — KHÔNG tự sửa):** tạo user với `ActiveRoleId = null` → SaveChanges → thêm `UserRoles` → SaveChanges → gán `ActiveRoleId` → SaveChanges (hoặc chèn UserRoles trước khi set ActiveRoleId đúng thứ tự trigger). Kèm regression test DB cho CreateMember + ExcelImport.

### I.4 Cleanup & Live nguyên trạng

- `docker compose -p adaptive-e2e … down -v` → volume + network E2E đã xóa, 0 container/volume E2E còn lại; file .eml tạm đã dọn.
- **Live sau diễn tập:** 3 container vẫn Up (healthy, uptime 8–9h liên tục — không restart), backend/frontend/TLS đều 200, **9 phiên legacy nguyên vẹn**, volume live nguyên.

### I.5 Kết luận

**STEP 5 PASS WITH FINDINGS** — hạ tầng E2E hoạt động chuẩn (build/initdb/seed/OTP/session-gán/CSV), Live không bị đụng; **1 lỗi product P0-5 mới phát hiện cần sửa trước khi tuyển người tham gia** (kèm 4 check browser cần chạy tay sau khi sửa). STEP 6 (báo cáo nghiệm thu GĐ1) sẽ ghi nhận trạng thái này.

---

## PHẦN J — P0-5 FIX & E2E RE-VERIFICATION (2026-12-12)

### J.1 Sửa product (đã duyệt)

| File | Sửa |
|---|---|
| `AdminAccountController.cs` (CreateMember) | Bỏ `ActiveRoleId` khỏi initializer → SaveChanges user (ActiveRoleId=null) → SaveChanges UserRoles → gán ActiveRoleId → SaveChanges (đúng thứ tự trigger) |
| `ExcelImportService.cs` (import sinh viên) | Cùng pattern: sau khi lưu UserRoles mới gán `ActiveRoleId` + SaveChanges |

### J.2 Regression test mới

- `Phase42Wave2Tests.BatchD_05_AdminCreateMember_AssignsRoleMembershipAndActiveRole_WithoutTriggerViolation`: gọi `POST /api/admin/accounts` với admin token thật → assert 201, AccountStatus=Invited, UserRoles tồn tại, ActiveRoleId khớp, invitation chưa dùng.
- Full suite trên DB sạch: **178 PASS / 0 FAIL / 83 skip** (261 tổng) ✅.

### J.3 E2E re-verification (rebuild + vòng thật)

- Rebuild image + up `adaptive-e2e` → **`POST /api/admin/accounts` = HTTP 201** (trước: 500), invitation vào mail catcher.
- Chuỗi participant hoàn chỉnh lần đầu tiên chạy được end-to-end: **accept-invitation 200 → login → consent=true → tạo phiên controlled (server gán `D0->D1->D2_OFF->D2_ON`, phase PILOT, OFF_FIRST) → feed tại D0 trả `recommendationsBlockedByExperiment: true`** (đúng D-13b).
- Cleanup `down -v` chỉ E2E (0 container/volume còn lại); **Live nguyên trạng: 3 container healthy uptime liên tục, 200/200/200, 9 phiên legacy**.

### J.4 Trạng thái git (chưa commit — chờ duyệt)

```
 M .gitignore                          (thêm e2e_devmail/)
 M G1-DECISIONS-EXECUTION-REPORT.md    (các phần báo cáo mới)
 M AdminAccountController.cs           (P0-5 fix)
 M ExcelImportService.cs               (P0-5 fix)
 M Phase42Wave2Tests.cs                (regression BatchD_05)
?? docker-compose.e2e.yml              (infra E2E — mới)
```

### J.5 Kết luận

**P0-5 ĐÃ SỬA + KIỂM CHỨNG 3 TẦNG** (unit qua suite 178/0/83, live qua E2E rebuild, chuỗi participant hoàn chỉnh). Các check browser còn lại (5, 7–10) đã có hợp đồng test; chờ chạy tay trong đợt vận hành.
