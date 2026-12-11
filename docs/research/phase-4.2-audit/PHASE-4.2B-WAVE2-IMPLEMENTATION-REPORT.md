# PHASE 4.2B – WAVE 2 IMPLEMENTATION REPORT (BATCH C → BATCH D → BATCH E)

**Dự án:** Adaptive Dashboard Research  
**Đề tài:** *Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng*  
**Phạm vi Đợt 2:** Triển khai tuần tự **Batch C → Batch D → Batch E** cùng 3 cặp SQL migration idempotent (`002`, `003`, `004`) chỉ trên cơ sở dữ liệu kiểm thử cô lập `adaptive_dashboard_test_isolated` (`127.0.0.1:5443`) theo 9 tài liệu thiết kế Wave 2 (`docs/research/phase-4.2-wave2-preparation/`) và các quyết định đã phê duyệt (`DEC-02`, `DEC-03`, `DEC-04`, `DEC-05`, `W2-Q1 = M1`, `W2-Q2 = V1`, `W2-Q3 = Approved`, `W2-Q4 = C1`).  
**Trạng thái tổng thể:** **`WAVE 2 COMPLETE – 89/89 PASS (0 FAIL, 0 SKIPPED) – AWAITING USER ACCEPTANCE BEFORE BATCH G`**

---

## 1. TÓM TẮT KẾT QUẢ KIỂM CHỨNG TUẦN TỰ

| Thứ tự | Batch | Migration (Isolated Test DB Only) | Backend Build | Frontend Build (`tsc -b && vite build`) | Isolated Test DB (`adaptive_dashboard_test_isolated`, `127.0.0.1:5443`) | Live DB (`adaptive_dashboard_db`) |
|---|---|---|---|---|---|---|
| Baseline | Wave 1 (`A → B → F`) | Không | PASS | PASS | **79 / 79 PASS** | 0 chạm |
| 1 | **Batch C** (Server Counterbalancing, D2 Freeze, `D2_OFF`/`D2_ON`, DEC-02/04/05) | `002_Phase42_ExperimentControl_Up.sql` (chạy 2 lần idempotent PASS) + `_Down.sql` | PASS (`0 Error(s)`) | PASS (`0 Error(s)`) | **81 / 81 PASS** (`0 FAIL, 0 SKIPPED`) — +2 tests mới | 0 chạm |
| 2 | **Batch D** (DEC-03 `4/4/4` Tasks, M1 Variants, Server `CorrectAnswer` Validation, HTTP 409 Lock, W08 Synthetic Data, W2-Q3 Provisioning) | `003_Phase42_TaskValidation_Up.sql` (chạy 2 lần idempotent PASS) + `_Down.sql` | PASS (`0 Error(s)`) | PASS (`0 Error(s)`) | **85 / 85 PASS** (`0 FAIL, 0 SKIPPED`) — +4 tests mới | 0 chạm |
| 3 | **Batch E** (`UserInteractions`/`Recommendations` Session & Task Linkage, Partial Unique Index, M10 Phase Isolation, `ConditionSequenceIndex` Results CSV) | `004_Phase42_InteractionSessionLinkage_Up.sql` (chạy 2 lần idempotent PASS) + `_Down.sql` | PASS (`0 Error(s)`) | PASS (`0 Error(s)`) | **89 / 89 PASS** (`0 FAIL, 0 SKIPPED`) — +4 tests mới | 0 chạm |

> **Xác nhận an toàn:**
> - **Pre-Wave-2 Backup (Isolated DB):** Đã sao lưu đầy đủ trước khi chạy migration `002` (`1,284,804 bytes`).
> - **Live Database (`adaptive_dashboard_db`):** **0 kết nối, 0 migration, 0 thao tác đọc/ghi.**
> - **Fail-Closed Test Guard:** Toàn bộ 89 tests thực thi qua `TestInfrastructureFixtureHelper.ResolveIsolatedTestConnectionStringOrThrow()` chỉ chấp nhận `adaptive_dashboard_test_isolated` trên `127.0.0.1:5443`.
> - **Git & UI Safety:** **0 lệnh ghi Git** (`commit`, `push`, `reset`, `checkout`, `stash`, `tag`); giữ nguyên toàn bộ file uncommitted có sẵn; **không** thay đổi thiết kế `Header`, `Sidebar`, 15 widgets `W01–W15`, `Preview → Accept → Save → Undo`, hay thêm thư viện frontend.
> - **Batch G (Browser E2E + Excel CSV):** **Chưa thực hiện** — dừng lại chờ người dùng nghiệm thu Wave 2.

---

## 2. CHI TIẾT TRIỂN KHAI THEO TỪNG BATCH

### BATCH C: Server-Side 12-Block Counterbalancing, D2 Profile Freeze & `D2_OFF`/`D2_ON` (DEC-02, DEC-04, DEC-05)

#### Nguyên nhân gốc & yêu cầu đã xử lý
1. Trước Wave 2, client có thể tự truyền `conditionOrder`, `initialCondition`, `experimentPhase`, `showExplanations` và nhảy cóc giữa các điều kiện mà không qua kiểm soát thứ tự phía server (vi phạm DEC-04).
2. Chưa có cơ chế tách `D2` thành `LEARNING` → khóa hồ sơ (`IsProfileFrozen = true`) → `EVALUATION` để thực hiện đánh giá within-subjects `D2_OFF` vs `D2_ON` trên cùng thứ hạng `A3` (vi phạm DEC-05).
3. `ExperimentsController.SubmitPostExperimentSurvey` vẫn gán `session.SatisfactionScore = computedTrust` (vi phạm DEC-02).

#### SQL Migration (`adaptive_dashboard_test_isolated` ONLY)
- `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/002_Phase42_ExperimentControl_Up.sql` (đã xác minh idempotent khi chạy 2 lần) & `002_Phase42_ExperimentControl_Down.sql`:
  - Mở rộng `ExperimentSessions` thêm 5 cột: `AlgorithmVersion`, `D2Stage`, `IsProfileFrozen`, `ProfileFrozenAt`, `D2ExplanationOrder`.
  - Cập nhật check constraints để hỗ trợ 4 điều kiện controlled (`D0`, `D1`, `D2_OFF`, `D2_ON`) đồng thời tương thích ngược với dữ liệu 3 điều kiện (`D0`, `D1`, `D2`).

#### File và Method đã sửa / bổ sung
1. `backend/AdaptiveDashboard.Backend/Models/DomainConstants.cs`
   - Bổ sung `ExperimentConditions` (`D0`, `D1`, `D2`, `D2Off`, `D2On`, `AllValid`), `ExperimentD2Stages` (`Learning`, `Evaluation`), `D2ExplanationOrders` (`OffFirst`, `OnFirst`).
2. `backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs` & `backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs`
   - Khai báo và ánh xạ EF Core cho 5 thuộc tính mới trên `ExperimentSession`.
3. `backend/AdaptiveDashboard.Backend/Services/ExperimentControlService.cs` *(Mới)*
   - Định nghĩa đủ **12 balanced blocks** (`6 hoán vị D0/D1/D2 × 2 thứ tự D2_OFF/D2_ON`).
   - `AssignNextBalancedBlockAsync`: Dùng `pg_advisory_xact_lock` theo `(RoleId, ExperimentPhase)` để phân bổ cân bằng hoàn hảo không race condition.
   - `TryParseConditionSequence`, `GetNextCondition`, `IsD2Condition`, `ToLayoutDashboardMode`, `ResolveShowExplanationsForCondition`.
4. `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`
   - `StartSession`: Phân bổ block cân bằng từ server (`ExperimentSettings:EnforceControlledProtocol` mặc định `true` trong production), khóa `ExperimentPhase` và `AlgorithmVersion = A3-HYBRID_WEIGHTED`, chỉ cho phép `LEADERSHIP`/`ADMIN` override có chủ đích (`allowCoordinatorOverride: true`).
   - `SubmitResult` & `SubmitPostExperimentSurvey`: Khóa thứ tự tuần tự (nhảy cóc trả `HTTP 409 Conflict`), bắt buộc `IsProfileFrozen == true` trước khi nộp tác vụ đánh giá `D2_OFF`/`D2_ON`. **Bỏ hoàn toàn** gán trùng `session.SatisfactionScore = computedTrust` (DEC-02).
   - `FreezeD2Profile` (`POST /api/experiments/sessions/{sessionId}/d2-stage/freeze`): Chuyển `LEARNING → EVALUATION` và khóa `IsProfileFrozen = true`.
   - `AdvanceCondition` (`POST /api/experiments/sessions/{sessionId}/advance-condition`): Chỉ mở khóa điều kiện tiếp theo sau khi đã hoàn thành đủ tác vụ + khảo sát của điều kiện hiện tại (thiếu trả `HTTP 409`).
   - `GetMySurveyStatus`: Trả thêm `requiredConditions`, `layoutMode`, `algorithmVersion`, `d2Stage`, `isProfileFrozen`, `profileFrozenAt`, `d2ExplanationOrder`, `controlledProtocolActive`, `canAdvanceCondition`, `nextCondition`.
5. `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs`
   - Khi phiên đang `IN_PROGRESS` có `IsProfileFrozen == true`: vẫn ghi nhật ký vào `UserInteractions`, nhưng **không** gọi `UpdatePreferenceScoreAsync` để giữ thứ hạng `A3` bất biến giữa `D2_OFF` và `D2_ON`.
6. `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs` & `RecommendationFeedbacksController.cs`
   - Khóa thuật toán `A3` phía server cho người tham gia trong phiên controlled; tự động đồng bộ `showExplanations` theo `D2_OFF` (`false`, ẩn `reason`, chặn P7.1 bằng `HTTP 409`) vs `D2_ON` (`true`, giữ `reason`, cho phép P7.1).
7. Frontend (`frontend/src/api/types/dtos.ts`, `frontend/src/api/services/experimentService.ts`, `frontend/src/components/modals/ExperimentModal.tsx`)
   - Bổ sung kiểu dữ liệu và điều khiển UI tối thiểu cho tiến trình 4 điều kiện controlled, nút **Khóa hồ sơ D2 (LEARNING → EVALUATION)** và **Chuyển điều kiện kế tiếp**, giữ nguyên hoàn toàn giao diện dashboard hiện có.
8. Legacy test host compatibility (`Phase2GroupATests.cs`, `ExperimentEvaluationP7Tests.cs`, `Phase42Wave1Tests.cs`)
   - Chỉ cấu hình `ExperimentSettings:EnforceControlledProtocol = "false"` trong 3 test host legacy để giữ toàn bộ bộ test 3-condition lịch sử hoạt động nguyên vẹn; `Phase42Wave2Tests.cs` chạy bằng mặc định production `true`.

#### Kiểm thử Batch C
- `BatchC_01_TwelveConsecutiveSessions_CoverAll12BalancedBlocks_WithoutClientOverride` — **PASS**
- `BatchC_02_SequentialConditionLock_And_D2FreezeGate_And_Dec02SatisfactionNull` — **PASS** (xác minh `D2_OFF` và `D2_ON` sinh đúng 100% cùng thứ tự & điểm `A3`, `SatisfactionScore == null`, P7.1 bị chặn ở `D2_OFF` và cho phép ở `D2_ON`).
- Tổng regression sau Batch C: **81 / 81 PASS**.

---

### BATCH D: DEC-03 `4/4/4` Tasks, M1 Anti-Memorization Variants, Server-Side `CorrectAnswer` Validation, HTTP 409 Lock & W08 Synthetic Data

#### Nguyên nhân gốc & yêu cầu đã xử lý
1. Trước Wave 2, chỉ có `2/4/2` tasks (`LEA` 2, `LEC` 4, `STU` 2), không có kiểm chứng đáp án phía server (`IsSuccessful` tin từ client), cho phép nộp đè tác vụ đã hoàn thành, và W08 chưa có sinh viên nguy cơ cao (`isHighRisk` / `WARNING`).
2. `LecturerDashboard.tsx:18` còn hardcode `'CNTTK23M'`, gây mất chuẩn hóa khi tạo tài khoản giảng viên / sinh viên thật tham gia thí nghiệm (`W2-Q3`).

#### SQL Migration (`adaptive_dashboard_test_isolated` ONLY)
- `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/003_Phase42_TaskValidation_Up.sql` (đã xác minh idempotent khi chạy 2 lần) & `003_Phase42_TaskValidation_Down.sql`:
  - `ExperimentTasks`: bổ sung `AnswerValidationType`, `CorrectAnswer`, `AnswerTolerance`, `ValidationEvaluatorKey`, `AnswerOptionsJson`, `ConditionVariantsJson`.
  - `ExperimentResults`: bổ sung `SubmittedAnswer`, `ExpectedAnswerSnapshot`, `StartedAt`.

#### File và Method đã sửa / bổ sung
1. `backend/AdaptiveDashboard.Backend/Models/DomainConstants.cs`, `ExperimentEntities.cs`, `ApplicationDbContext.cs`
   - Thêm `TaskAnswerValidationTypes` (`NONE`, `NUMERIC_EXACT`, `NUMERIC_TOLERANCE`, `MULTIPLE_CHOICE`, `TEXT_NORMALIZED`) và ánh xạ EF Core cho các cột mới.
2. `backend/AdaptiveDashboard.Backend/Services/ExperimentAnswerValidationService.cs` *(Mới)*
   - Chuẩn hóa và đối chiếu 4 kiểu đáp án (`NUMERIC_EXACT`, `NUMERIC_TOLERANCE`, `MULTIPLE_CHOICE`, `TEXT_NORMALIZED` hỗ trợ dấu tiếng Việt & tiền tố phòng học).
   - 12 dynamic RBAC-scoped evaluators tương ứng 12 tác vụ (`LEA-T1..T4`, `T1..T4`, `STU-T1..T4`) tính đáp án trực tiếp từ dữ liệu DB hiện hành theo phạm vi vai trò, kết hợp bộ giải biến thể **M1 (`ConditionVariantsJson`)** cho 4 điều kiện `D0`, `D1`, `D2_OFF`, `D2_ON`.
3. `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs`
   - W08: chuẩn hóa trường `isHighRisk` và KPI `atRiskCount` nhất quán với ngưỡng học vụ cảnh báo.
   - W10: tính `classAverageScore` thực tế theo toàn lớp học phần để sinh viên đối chiếu trung thực trong tác vụ `STU-T1`/`STU-T3`.
4. `backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs`
   - `EnsureWave2SyntheticAcademicAndTaskDataAsync` (bọc trong transaction + `pg_advisory_xact_lock(74242003)` an toàn khi test chạy song song, **0 DDL**):
     - Bổ sung 3 sinh viên nguy cơ cao tổng hợp (`SYN2450001..003`) vào `CNTTK23M` cho W08, 3 sinh viên tổng hợp (`SYN2451001..003`) + 3 lịch giảng dạy không trùng slot (`T3 Chiều`, `T4 Sáng`, `T6 Chiều`) cho lớp `KTPMK23A`, và bài tập `PENDING` có hạn nộp phân biệt.
     - Chuẩn hóa đủ **12 tác vụ `4/4/4`** với mã chuẩn `LEA-T1..LEA-T4`, `T1..T4`, `STU-T1..STU-T4` bảo toàn UUID gốc (`W2-Q4 = C1`) và biến thể tương đương M1 (`W2-Q1 = M1`).
5. `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`
   - `ResolveTaskByCodeOrAliasAsync`: hỗ trợ alias lịch sử (`LEAD_T1↔LEA-T1`, `LEAD_T2↔LEA-T4`, `STU_T1↔STU-T1`, `STU_T2↔STU-T2`).
   - `GetTasks?condition=`: trả đề bài + tùy chọn đáp án theo biến thể M1 của từng điều kiện, **tuyệt đối không rò rỉ** `CorrectAnswer`, `ValidationEvaluatorKey`, `AnswerTolerance`.
   - `StartTask` (`POST /api/experiments/sessions/{sessionId}/tasks/{taskCode}/start`): ghi nhận `StartedAt` phía server để tính thời gian thực hiện khách quan.
   - `SubmitResult`: bỏ qua `IsSuccessful` từ client, tự chấm điểm bằng `ExperimentAnswerValidationService`, lưu `ExpectedAnswerSnapshot`, khóa tác vụ đã hoàn thành bằng **`HTTP 409 Conflict`** (kèm safety-net `23505` cho concurrent duplicate), trả phản hồi **không spoiler (`W2-Q2 = V1`)**.
   - `ProvisionParticipantAcademicData` (`POST /api/experiments/admin/provision-participant-data`, `[Authorize(Roles = "ADMIN")]`): khởi tạo dữ liệu học vụ tổng hợp chuẩn hóa cho tài khoản `LECTURER` (lớp benchmark cô lập riêng + 5 môn + 3 SV nguy cơ cao, bảo toàn 100% RBAC) và `STUDENT` (`W2-Q3`).
6. Frontend (`frontend/src/views/LecturerDashboard.tsx`, `dtos.ts`, `experimentService.ts`, `ExperimentModal.tsx`)
   - Gỡ hardcode `'CNTTK23M'` tại `LecturerDashboard.tsx:18` để giảng viên dùng đúng lớp được phân công.
   - Bổ sung gọi `startTask`, tự nạp biến thể M1 theo `selectedCondition`, nhập/chọn đáp án khách quan và thông báo không spoiler (`V1`) trong `ExperimentModal.tsx`.
7. Test regression update (`Phase1RbacDataScopeTests.cs`)
   - Cập nhật `Scenario08` đối chiếu đúng số lượng sinh viên (`>= 9`) và đăng ký học phần (`>= 45`) thực tế trong DB thay vì hằng số cũ `6`/`30` trước khi bổ sung 3 sinh viên W08.

#### Kiểm thử Batch D
- `BatchD_01_AnswerNormalizationAndMatching_AllFourTypes` — **PASS**
- `BatchD_02_FourByFourByFourTasks_M1Variants_NoCorrectAnswerLeak_And_W08SyntheticData` — **PASS**
- `BatchD_03_ServerSideValidation_IgnoresClientIsSuccessful_StartTaskTiming_And_409Lock` — **PASS**
- `BatchD_04_AdminProvisionLecturer_IsolatedBenchmarkClass_PreservesRbacAndW08` — **PASS**
- Tổng regression sau Batch D: **85 / 85 PASS**.

---

### BATCH E: `UserInteractions`/`Recommendations` Session & Task Linkage, Partial Unique Index, M10 Phase Isolation & `ConditionSequenceIndex` Results CSV

#### Nguyên nhân gốc & yêu cầu đã xử lý
1. Trước Batch E, `UserInteractions` chưa liên kết trực tiếp tới `ExperimentSessions.Id` và `ExperimentTasks.Id`, và `Recommendations` chưa liên kết tới `ExperimentSessions.Id` — khiến M10 không thể cô lập `recommendationStats` và `interactionStats` theo `?phase=PILOT|MAIN` cũng như không thể truy vết tương tác theo `Participant → Session → Condition → Task`.
2. Thiếu partial unique index `WHERE "ClientSequence" IS NOT NULL` ở tầng PostgreSQL cho `(UserId, SessionId, ClientSequence)` nên 2 request retry song song có thể tạo bản ghi trùng.
3. File CSV `dataset=results` chưa có cột `ConditionSequenceIndex` (được ghi nhận từ Phase 3.3A và chốt ở DEC-05).

#### SQL Migration (`adaptive_dashboard_test_isolated` ONLY)
- `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/004_Phase42_InteractionSessionLinkage_Up.sql` (đã xác minh `0` nhóm trùng `(UserId, SessionId, ClientSequence)` và chạy idempotent 2 lần PASS) & `004_Phase42_InteractionSessionLinkage_Down.sql`:
  - `UserInteractions`: thêm cột nullable `ExperimentSessionId`, `ExperimentTaskId`, FK `ON DELETE SET NULL`, index `IX_UserInteractions_ExperimentSession_Task`, và partial unique index `IX_UserInteractions_User_Session_ClientSeq_Unique` (`WHERE "ClientSequence" IS NOT NULL`).
  - `Recommendations`: thêm cột nullable `ExperimentSessionId`, FK `ON DELETE SET NULL`, index `IX_Recommendations_ExperimentSessionId`.

#### File và Method đã sửa
1. `backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs`, `LayoutAndRecommendationEntities.cs`, `Data/ApplicationDbContext.cs`
   - Khai báo navigation/FK `DeleteBehavior.SetNull` và khai báo partial unique index tương ứng với Migration `004`.
2. `backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs` & `RecommendationEngineService.cs`
   - Bổ sung tham số tùy chọn `experimentSessionId` (và `experimentTaskId` trên `RecordInteractionAsync`) tương thích ngược 100%.
3. `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs`
   - `LogEventRequest`: bổ sung `ExperimentTaskId?`.
   - `ResolveActiveExperimentContextAsync`: tự động gán `ExperimentSessionId` từ phiên `IN_PROGRESS` của người dùng hiện tại (`null` nếu ngoài phiên thực nghiệm).
   - `ResolveValidatedExperimentTaskIdAsync`: xác thực `ExperimentTaskId` thuộc đúng `RoleId` của người dùng (từ chối/gán `null` nếu gửi mã tác vụ của vai trò khác).
   - Bắt `DbUpdateException` (`PostgresException.SqlState == "23505"`) trên cả `LogEvent` và `LogBatch` để trả `HTTP 200 OK` với `duplicateSkipped = true` thay vì `500`.
4. `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs`
   - `ResolveActiveSessionControlAsync` trả về `ActiveSessionId` và truyền xuống `_engine.GetOrGenerateRecommendationsAsync(...)` để gắn `Recommendations.ExperimentSessionId`.
5. `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`
   - `GetMySurveyStatus`: phạm vi hóa `explanationFeedbackCount` theo `latestSession.Id`.
   - `GetMetrics`: cô lập `recommendationStats` và `interactionStats` theo tập `sessionIds` khi truyền `?phase=PILOT|MAIN`; mở rộng `byCondition` phủ đủ `ExperimentConditions.AllValid`; **bổ sung cột `ConditionSequenceIndex`** vào CSV `dataset=results` (giữ UTF-8 BOM, Excel-safe, 0 PII).
6. Frontend (`frontend/src/api/types/dtos.ts`, `frontend/src/context/DashboardContext.tsx`, `frontend/src/components/modals/ExperimentModal.tsx`)
   - Bổ sung `experimentTaskId?: string` vào `LogInteractionRequestDto`.
   - `DashboardContext` quản lý `activeExperimentTaskId` (kèm `ref` đồng bộ tức thời) và gắn vào mọi tương tác gửi qua `logInteraction`.
   - `ExperimentModal` đặt `activeExperimentTaskId` khi bắt đầu tác vụ (`handleStartTask`) — giữ nguyên ngay cả khi người tham gia tạm đóng modal để thao tác tìm dữ liệu trên Dashboard — và xóa về `null` ngay sau khi hoàn thành tác vụ, chuyển điều kiện, khởi tạo phiên mới, phiên kết thúc hoặc unmount.
7. `backend/AdaptiveDashboard.Tests/Phase2GroupATests.cs`
   - Cập nhật 1 dòng kiểm chứng header CSV kết quả trong `Integration06` để phản ánh cột `ConditionSequenceIndex` mới bổ sung theo DEC-05.

#### Kiểm thử Batch E
- `BatchE_01_InteractionAndRecommendation_LinkExperimentSessionAndTask_NullOutsideSession` — **PASS**
- `BatchE_02_ConcurrentClientSequence_ProtectedByPartialUniqueIndex_Zero500` — **PASS**
- `BatchE_03_M10Metrics_IsolatesPilotAndMain_AcrossRecommendationsAndInteractions` — **PASS**
- `BatchE_04_M10ResultsCsv_IncludesConditionSequenceIndex_AndNoPii` — **PASS**
- Tổng regression toàn bộ 10 lớp test active sau Batch E: **89 / 89 PASS (`0 FAIL, 0 SKIPPED`, 43.08s)**.

---

## 3. RỦI RO CÒN LẠI & ĐIỀU KIỆN CHUYỂN SANG BATCH G

1. **Chưa chạy Browser E2E & Excel CSV Verification (Batch G):** Toàn bộ luồng `D0 / D1 / D2_OFF / D2_ON`, nút `Freeze D2`, nhập đáp án M1 trên trình duyệt Chrome thật (profile test cô lập `C:\Temp\ChromePilotTest`) và mở file CSV `dataset=results` (có cột `ConditionSequenceIndex`) trực tiếp trên Microsoft Excel sẽ được xác minh ở **Batch G** sau khi người dùng phê duyệt.
2. **Dữ liệu lịch sử trước Migration `004`:** Các bản ghi `UserInteractions` và `Recommendations` tạo trước Migration `004` có `ExperimentSessionId = NULL` nên sẽ không xuất hiện khi lọc `?phase=PILOT` hoặc `?phase=MAIN` (chỉ xuất hiện khi xem tổng hợp `ALL`) — hành vi này có chủ ý để tránh nhiễm nhiễu giữa dữ liệu cũ và phiên thực nghiệm mới.
3. **Live Database (`adaptive_dashboard_db`):** Chưa áp dụng bất kỳ migration nào (`002`, `003`, `004` chỉ mới chạy trên `adaptive_dashboard_test_isolated`). Việc migration lên live database chỉ được thực hiện sau khi hoàn tất Batch G, có backup `pg_dump` xác minh restore thành công, và có lệnh phê duyệt riêng từ người dùng/GVHD.
4. **8 lớp test legacy dùng demo account:** Vẫn được giữ nguyên không chạy vì tài khoản demo đã bị vô hiệu hóa ở Phase 4.1.

---

## 4. KẾT LUẬN

- **Batch C (`002`):** **PASS** (Backend + Frontend + `81/81` regression tests).
- **Batch D (`003`):** **PASS** (Backend + Frontend + `85/85` regression tests).
- **Batch E (`004`):** **PASS** (Backend + Frontend + `89/89` regression tests).
- **Tổng kết Wave 2:** **HOÀN TẤT 100% PHẠM VI ĐƯỢC PHÊ DUYỆT — 89/89 PASS, 0 FAIL, 0 SKIPPED.**
- **Điểm dừng:** Dừng tại đây chờ người dùng nghiệm thu Wave 2 trước khi chuyển sang **Batch G (Browser E2E + Microsoft Excel CSV Verification)**.
