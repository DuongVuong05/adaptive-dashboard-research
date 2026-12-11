# PHASE 4.3 – PRE-PILOT PATCH IMPLEMENTATION ACCEPTANCE REPORT (ISOLATED ENVIRONMENT ONLY)

- **Dự án:** `AdaptiveDashboardResearch`
- **Phương án được phê duyệt:** **Option 1 – Minimal Additive SQL Migration `006`** (4 cột `DashboardCondition` nullable) + Pre-Pilot Telemetry & Freeze Integrity Patch (Batches **P-A → P-E**).
- **Ngày hoàn tất:** `2026-12-10` (UTC+7)
- **Môi trường thực thi:** **100% MÔI TRƯỜNG CÔ LẬP** — chỉ sử dụng Test PostgreSQL `adaptive-dashboard-postgres-test` (port `5443`, volume `adaptive_dashboard_test_data`, DB `adaptive_dashboard_test_isolated` & `restore_verify_20261210`) và Docker network `bridge` cô lập (`172.17.0.2`).
- **Kết luận tổng thể:** **`PASS` (Sẵn sàng trình nghiệm thu trước khi xem xét lộ trình triển khai có kiểm soát sang Production)**
- **Trạng thái Stop Gate:** **ĐANG DỪNG** — Chưa kết nối/ghi Live DB, chưa áp Migration `006` lên Production, chưa sửa `.env` hay `ActivePhase` (`MAIN`), chưa build/deploy/restart container Production, chưa bật `PILOT`, chưa tạo tài khoản thực nghiệm, chưa chạy thao tác ghi Git.

---

## 1. Danh sách Chính xác Các File Được Thêm / Sửa Trong Giai đoạn Này

### 1.1. SQL Migration `006`, Preflight & EF Core Snapshot Sync (5 file: 4 tạo mới, 2 sửa — kể cả `ApplicationDbContext`)

| Trạng thái | Đường dẫn file | Mục đích & Tóm tắt thay đổi |
|---|---|---|
| **NEW** | `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/006_Phase43_TelemetryCondition_Up.sql` | Thêm 4 cột nullable `DashboardCondition varchar(20) NULL` (additive, idempotent), 4 constraint `CK_*_DashboardCondition` (`NULL \| D0 \| D1 \| D2 \| D2_OFF \| D2_ON`), và 2 partial index (`IX_Recommendations_Session_Condition`, `IX_WidgetFeedbacks_SessionId`). |
| **NEW** | `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/006_Phase43_TelemetryCondition_Down.sql` | Rollback thủ công gỡ 2 partial index, 4 CHECK constraint và 4 cột `DashboardCondition` (chỉ dùng cho Test DB / rollback schema có phê duyệt riêng). |
| **MODIFIED** | `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Preflight_InspectSchemaAndData.sql` | Bổ sung **Block 17** xác minh tồn tại, kiểu `varchar(>=20)`, nullable=`YES`, 4 CHECK constraint, 2 partial index, và `0` dòng ngoài miền giá trị trên cả 4 bảng telemetry. |
| **NEW** | `backend/AdaptiveDashboard.Backend/Data/Migrations/20261210083714_Phase43_PrePilot_TelemetryConditionSnapshotSync.cs` | EF Core no-op snapshot marker (rỗng `Up`/`Down`, giống `Phase43B1` & `Phase43B2`) để `has-pending-model-changes` giữ `No changes` trong khi DDL thực thi qua raw SQL `006_Up`. |
| **NEW** | `backend/AdaptiveDashboard.Backend/Data/Migrations/20261210083714_Phase43_PrePilot_TelemetryConditionSnapshotSync.Designer.cs` | File Designer đi kèm EF marker migration. |
| **MODIFIED** | `backend/AdaptiveDashboard.Backend/Data/Migrations/ApplicationDbContextModelSnapshot.cs` | Cập nhật EF Core model snapshot khớp 4 cột, 4 CHECK constraint và 2 partial index. |

### 1.2. Backend Entities, DbContext, Services & Controllers (11 file sửa)

| Batch / GAP | Đường dẫn file | Tóm tắt thay đổi kỹ thuật |
|---|---|---|
| P-B / `GAP-P1-02` | `backend/AdaptiveDashboard.Backend/Entities/LayoutAndRecommendationEntities.cs` | Thêm `string? DashboardCondition` trên `Recommendation` và `RecommendationFeedback`. |
| P-B / `GAP-P1-02` | `backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs` | Thêm `string? DashboardCondition` trên `UserInteraction` và `WidgetFeedback`. |
| P-B / `GAP-P1-02` | `backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs` | Cấu hình `HasMaxLength(20)`, 4 `CK_*_DashboardCondition` CHECK constraint và 2 partial index. |
| P-B / `GAP-P1-02` | `backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs` | Thêm tham số tùy chọn `dashboardCondition` cho `GetOrGenerateRecommendationsAsync`; ngăn tái sử dụng batch `PENDING` khác `DashboardCondition` (tránh trộn `D2_OFF` ↔ `D2_ON`); lưu `DashboardCondition` và `ContextMetadata.dashboardCondition`. |
| P-B / `GAP-P1-02` | `backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs` | Thêm tham số tùy chọn `dashboardCondition` cho `RecordInteractionAsync` và lưu `UserInteraction.DashboardCondition`. |
| P-B, P-D / `GAP-P1-02`, `GAP-P1-06` | `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs` | Mở rộng `ResolveActiveExperimentContextAsync` trả thêm `CurrentCondition`; truyền `dashboardCondition` trong `LogSingle`/`LogBatch`; mở rộng `IsMetaUiAction` nhận diện `UNPIN_WIDGET`, `EXPERIMENT_SURVEY_SUBMIT_P72`, và `{"isPinned": false}` để không cộng `+1.0` `ImplicitScore` khi Unpin. |
| P-A, P-B, P-D / `GAP-P0-04`, `GAP-P1-01`, `GAP-P1-02`, `GAP-P1-04`, `GAP-P1-06` | `backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs` | Trong `WidgetsController.SubmitFeedback`: tra cứu phiên `IN_PROGRESS` phía server; trả `HTTP 409` cho non-researcher ở `D0`/`D1` bất kể client có gửi `dashboardMode` hay không; chống trùng retry trong cửa sổ 2 giây (`duplicateSkipped`); lưu `SessionId` & `DashboardCondition`; khi `IsProfileFrozen == true` vẫn ghi `WidgetFeedback` nhưng bỏ qua hoàn toàn cập nhật `UserPreferences` (`profileFrozen: true`); ngừng ghi đè `pref.LastInteractedAt` khi gửi explicit feedback. |
| P-B / `GAP-P1-02` | `backend/AdaptiveDashboard.Backend/Controllers/RecommendationFeedbacksController.cs` | Lưu `DashboardCondition` vào `RecommendationFeedback` khi gửi đánh giá P7.1. |
| P-C / `GAP-P1-03` | `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs` | Trong `UndoLayout`: khi hoàn tác layout `TriggerSource == AI_ADAPTATION`, đọc `sourceRecommendationId` từ `Metadata`, đưa `Recommendation.Status = PENDING` & `RespondedAt = null`, đảo ngược `ExplicitScore` (`-1.5`) **chỉ khi `!isProfileFrozen`**, cập nhật `RecommendationFeedback.FeedbackAction = UNDO` có bảo toàn JSON `{"previousAction":"ACCEPTED","undoneVia":"LAYOUT_UNDO",...}` trong `Comment`, và trả thêm `undoneTriggerSource`, `undoneRecommendationId`, `previousDecisionAction`, `profileFrozen`. Hoàn tác `USER_MANUAL` giữ tách biệt hoàn toàn. |
| P-A, P-B, P-C, P-D / `GAP-P0-04`, `GAP-P1-01..06` | `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs` | `LayoutWidgetChangeDto.Score` đổi sang `double?`; chặn `D0`/`D1` bằng `HTTP 409` trên `Preview`/`Accept`/`Reject`/`Undo`; tôn trọng `!isProfileFrozen` trước mọi lệnh `ApplyRecommendationExplicitFeedbackAsync`; liên kết `SessionId` & `DashboardCondition` trên `Accept`/`Reject`/`Undo`; bảo toàn `previousAction` JSON khi `Undo`; ẩn `reason`, `score`, `roleScore`, `implicitScore`, `explicitScore`, `matchPercentage` và trung tính hóa `preview.changes[].summary` khi `!showExplanations` (`D2_OFF`), giữ nguyên toàn bộ giá trị thật trong DB và trên `D2_ON`; sửa fallback preview `IsPinned = false`; bổ sung `showExplanations` trong response của `PreviewAdaptation`. |
| P-D, P-E / `GAP-P0-06`, `GAP-P1-06` | `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` | `SubmitResult`: lọc bỏ meta-UI & sự kiện `WidgetId == null` khỏi `InteractionCount`; phạm vi hóa `RecommendationAcceptedCount` theo `DashboardCondition`. `GetMetrics` (M10): join `ExperimentSurveyResponses` theo `(SessionId, EvaluatedCondition == Condition)` để xuất đúng `SusScore`/`NasaTlxScore`/`TrustScore` từng điều kiện; tính `ShowExplanations` theo từng điều kiện (`D0=false, D1=false, D2_OFF=false, D2_ON=true`); thêm bộ lọc sạch mặc định (`includeIncomplete=false`, `includeAborted=false`, `includeAdmin=false`, `includeDemo=false`) kèm `appliedFilters` & `excludedSessionsSummary`; luôn chặn `f.SessionId == null` trên `explanationFeedbacks`; tách `metaEventsCount` & `totalRawEvents` khỏi `interactionStats.totalEvents`; mở rộng CSV (`results` 28 cột = 19 cột gốc + 9 cột kiểm toán; `surveys` 36 cột; `feedbacks` 13 cột) định dạng `InvariantCulture`. |

### 1.3. Frontend Types & Components (5 file sửa; không thay đổi hành vi D0/D1 hay luồng Preview → Accept → Save → Undo)

| Đường dẫn file | Tóm tắt thay đổi |
|---|---|
| `frontend/src/api/types/dtos.ts` | Thêm trường tùy chọn undo trên `DashboardLayoutDto`, `dashboardMode?` trên `SubmitWidgetFeedbackRequestDto`, `showExplanations?` trên `PreviewRecommendationResponseDto`; cho phép `null` với `score`/`roleScore`/`implicitScore`/`explicitScore`/`matchPercentage` khi `D2_OFF`. |
| `frontend/src/context/DashboardContext.tsx` | Sửa fallback `isPinned: false` (`L478, L519`); gắn `isMetaAction: true` cho auto `VIEW` (`L554`); ghi `undoneTriggerSource`/`undoneRecommendationId`/`previousDecisionAction` và tăng `recommendationSyncVersion` khi `undoLayout` hoàn tác `AI_ADAPTATION`; ghi Unpin là `{ action: 'UNPIN_WIDGET', isPinned: false, isMetaAction: true }` để không tính thành Pin hoặc Click dương; truyền `dashboardMode` trong `giveWidgetFeedback`. |
| `frontend/src/components/widgets/RecommendationCard.tsx` | Chỉ render badge `matchPercentage% (S=score)` khi `showExplanations && apiShowExplanations && item.matchPercentage != null && item.score != null`; tự đồng bộ lại trạng thái `PENDING` khi `recommendationSyncVersion` tăng sau AI Undo. |
| `frontend/src/components/grid/DashboardGrid.tsx` | Cập nhật kiểu `score: number | null` trong `previewChangesByCode` khớp `LayoutWidgetChangeDto`. |
| `frontend/src/components/modals/ExperimentModal.tsx` | Gắn `isMetaAction: true` cho sự kiện `EXPERIMENT_SURVEY_SUBMIT_P72`. |

*(Lưu ý: `npm run build` tự cập nhật file build artifact cục bộ `frontend/tsconfig.tsbuildinfo` và `frontend/dist/`.)*

### 1.4. Backend Test Suites (1 file mới, 6 file đồng bộ test hiện có)

| Trạng thái | Đường dẫn file | Mục đích |
|---|---|---|
| **NEW** | `backend/AdaptiveDashboard.Tests/Phase43PrePilotTelemetryTests.cs` | Bộ kiểm thử hồi quy mới **`PP-01` → `PP-08`** (9 test cases, gồm `[Theory]` cho `D0` & `D1`). |
| **MODIFIED** | `backend/AdaptiveDashboard.Tests/Phase42Wave1Tests.cs` | Đồng bộ `BatchF_01` với `GAP-P1-05`: xác minh API ẩn `score`/`matchPercentage`/`reason` trên `ShowExplanations=false` **đồng thời** xác minh điểm `Score` trong DB vẫn khớp baseline đến 4 chữ số thập phân. |
| **MODIFIED** | `backend/AdaptiveDashboard.Tests/Phase42Wave2Tests.cs` | Đồng bộ `BatchC_02` (đọc DB `Score` khi kiểm chứng bất biến xếp hạng `D2_OFF == D2_ON` đồng thời xác minh API ẩn `score`/`matchPercentage`/`reason` trên `D2_OFF`), `BatchE_03` & `BatchE_04` (truyền cờ opt-in `includeIncomplete=true`… khi test cố tình đọc phiên `IN_PROGRESS` / tổng raw events). |
| **MODIFIED** | `backend/AdaptiveDashboard.Tests/Phase43B3AlgorithmLockTests.cs` | Đồng bộ `B3_01` dùng `ProvisionD2OffSessionAsync` (giống `B3_02`) vì `Preview` nay chặn `D0`/`D1` bằng `409`. |
| **MODIFIED** | `backend/AdaptiveDashboard.Tests/Phase43B5SessionLinkageTests.cs` | Đồng bộ `B5_01` dùng `ProvisionD2OffSessionAsync` và `B5_04` truyền `&includeIncomplete=true` (test đọc phiên `IN_PROGRESS`). |
| **MODIFIED** | `backend/AdaptiveDashboard.Tests/Phase43B9DataIntegrityTests.cs` | Đồng bộ `B9_01` truyền các cờ opt-in tường minh để tiếp tục kiểm chứng loại trừ dòng `ExperimentSessionId == null` và xác minh `totalRawEvents == totalEvents + metaEventsCount`. |
| **MODIFIED** | `backend/AdaptiveDashboard.Tests/Phase2GroupATests.cs` | Đồng bộ `Integration06` truyền `&includeIncomplete=true&includeDemo=true` (test đang ở trạng thái `SKIP` từ B11). |

### 1.5. Tài liệu Nghiệm thu (1 file mới)
- **NEW:** `docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-PRE-PILOT-PATCH-REPORT.md` (báo cáo này).

---

## 2. Migration 006 (Up/Down) & Kết quả Áp dụng Trên Test DB Cô lập (`:5443`)

### 2.1. Xác minh Môi trường Cô lập Trước Khi Chạy Migration
- Container: `adaptive-dashboard-postgres-test` (`running`), Volume: `adaptive_dashboard_test_data` (không phải volume Live), Port: `127.0.0.1:5443`, Network: `bridge` (`172.17.0.2`).
- Databases mục tiêu trên `:5443`: `restore_verify_20261210` (bản sao Live DB sau `000`+`005`) và `adaptive_dashboard_test_isolated` (xUnit Test DB).

### 2.2. Đặc tả DDL của Migration `006`
- **4 cột additive nullable (`O(1)` metadata-only trên PostgreSQL 16):**
  - `"Recommendations"."DashboardCondition" character varying(20) NULL`
  - `"RecommendationFeedbacks"."DashboardCondition" character varying(20) NULL`
  - `"UserInteractions"."DashboardCondition" character varying(20) NULL` *(không chạm `DashboardMode` hay `CK_UserInteractions_DashboardMode`)*
  - `"WidgetFeedbacks"."DashboardCondition" character varying(20) NULL`
- **4 Domain CHECK constraints:** `CK_<Table>_DashboardCondition`: `("DashboardCondition" IS NULL OR "DashboardCondition" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON'))`.
- **2 Partial indexes:**
  - `IX_Recommendations_Session_Condition` trên `("ExperimentSessionId", "DashboardCondition") WHERE "ExperimentSessionId" IS NOT NULL`
  - `IX_WidgetFeedbacks_SessionId` trên `("SessionId") WHERE "SessionId" IS NOT NULL`
- **EF Core Model Sync:** `dotnet ef migrations has-pending-model-changes --no-build` trả **`No changes have been made to the model since the last migration.`** (exit code `0`).

### 2.3. Kết quả Thực thi Trên Test DB Cô lập

| Kiểm thử | Database (`:5443`) | Exit Code | Kết quả xác minh |
|---|---|---:|---|
| `006_Phase43_TelemetryCondition_Up.sql` (lần 1) | `restore_verify_20261210` | `0` | **PASS** — `BEGIN ... 4 ALTER TABLE, DO (4 CHECK), 2 CREATE INDEX ... COMMIT`. |
| `006_Phase43_TelemetryCondition_Up.sql` (lần 2 — idempotency) | `restore_verify_20261210` | `0` | **PASS** — Tất cả `ADD COLUMN IF NOT EXISTS` / `CREATE INDEX IF NOT EXISTS` trả `NOTICE: already exists, skipping`, `COMMIT` sạch. |
| `000_Preflight_InspectSchemaAndData.sql` (`-v ON_ERROR_STOP=1`) | `restore_verify_20261210` | `0` | **PASS** — Toàn bộ **Blocks 8–17 (10/10 khối `DO`)** vượt qua không có bất kỳ lỗi hay out-of-domain nào. |
| Đối chiếu số dòng trước/sau `006_Up` | `restore_verify_20261210` | `0` | **PASS (0 mất dữ liệu):** `ExperimentSessions=9`, `Recommendations=521`, `RecommendationFeedbacks=29`, `UserInteractions=124`, `WidgetFeedbacks=0`, `ExperimentResults=3`, `ExperimentSurveyResponses=3` (khớp 100%). |
| Round-trip `006_Up` → `006_Down` → `006_Up` | `adaptive_dashboard_test_isolated` | `0` | **PASS** — Sau `006_Down` xác nhận `0` cột `DashboardCondition` còn lại; sau `006_Up` lại xác nhận đủ `4/4` cột `varchar(20) NULL`. *(Ghi chú: Preflight Block 15 trên `adaptive_dashboard_test_isolated` dừng theo đúng thiết kế vì Test DB có 3 dòng EF history từ `MigrateAsync`, trong khi `restore_verify_20261210` có đúng 1 dòng chuẩn Live DB nên PASS cả Block 15 & Block 17.)* |

---

## 3. Kết quả Chi tiết Từng Test `PP-01` → `PP-08` (`Phase43PrePilotTelemetryTests`)

Chạy trên `adaptive_dashboard_test_isolated` (`127.0.0.1:5443`), tổng kết: **`9/9 PASS`, `0 FAIL`, `0 SKIP`, thời gian `30.32s`**.

| Mã Test | GAP kiểm chứng | Kịch bản đã xác minh thực tế | Kết quả |
|---|---|---|---|
| **`PP-01`** | `GAP-P0-04` | Trong D2 `EVALUATION` (`IsProfileFrozen == true`), chạy lần lượt `LIKE`, `DISLIKE` (`/api/preferences/feedback`), `Accept`, `Undo`, `Reject`: tất cả trả `200 OK`, `WidgetFeedbacks` vẫn ghi đủ `SessionId` + `DashboardCondition = D2_ON`, nhưng `ImplicitScore`, `ExplicitScore`, `PreferenceScore`, `LastInteractedAt` **bất biến 100%**. | **PASS** (`1s`) |
| **`PP-02 (D0)`** | `GAP-P1-04` | Phiên `STUDENT` ở `D0`: `Preview`, `Accept`, `Reject`, `Undo`, và `POST /api/preferences/feedback` **(cố tình không truyền `dashboardMode`)** đều bị chặn server-side với **`HTTP 409 Conflict`**. | **PASS** (`943ms`) |
| **`PP-02 (D1)`** | `GAP-P1-04` | Phiên `STUDENT` ở `D1`: cả 5 endpoint trên đều bị chặn server-side với **`HTTP 409 Conflict`**. | **PASS** (`1s`) |
| **`PP-03`** | `GAP-P1-01`, `GAP-P1-02` | `Recommendations`, `RecommendationFeedbacks` (gồm `Reject`), `UserInteractions`, `WidgetFeedbacks` đều lưu đúng `SessionId` & `DashboardCondition`; gửi trùng `LIKE` trong `< 2s` trả `duplicateSkipped=true` không nhân đôi bản ghi hay `ExplicitScore`; chuyển `D2_OFF → D2_ON` không tái sử dụng batch `PENDING` của `D2_OFF` mà tạo batch `D2_ON` mới tách biệt. | **PASS** (`1s`) |
| **`PP-04`** | `GAP-P1-03` | (A) Unfrozen `LEARNING`: `POST /api/dashboard/layout/undo` trên layout `AI_ADAPTATION` trả `undoneTriggerSource=AI_ADAPTATION`, `undoneRecommendationId`, `previousDecisionAction=ACCEPTED`, đưa `Recommendation.Status=PENDING`, `RespondedAt=null`, `FeedbackAction=UNDO` có JSON `"previousAction":"ACCEPTED"`, hoàn tác `ExplicitScore (-1.5)`. (B) Undo trên layout `USER_MANUAL` trả `undoneTriggerSource=USER_MANUAL`, `undoneRecommendationId=null` và **không** đụng vào `Recommendation` đã `ACCEPTED`. (C) Frozen `EVALUATION`: AI Undo vẫn hoàn tác `Status=PENDING` nhưng **không** đổi `ExplicitScore`. | **PASS** (`5s`) |
| **`PP-05`** | `GAP-P1-05` | Tại `D2_OFF`: `GET /api/recommendations` trả `showExplanations=false`, ẩn `reason`, `score`, `roleScore`, `implicitScore`, `explicitScore`, `matchPercentage` thành `null`; `GET /api/recommendations/history` ẩn `reason` & `score`; `POST /api/recommendations/preview` trả `changes[].score=null` và `summary` trung tính (không chứa `S=`, `A3`, `Rank #`); DB vẫn giữ nguyên `Score` & `RecommendationReason`. Tại `D2_ON`: trả đầy đủ `reason`, `score`, `matchPercentage` (`50..99`) và `changes[].score`. | **PASS** (`784ms`) |
| **`PP-06`** | `GAP-P1-06` | (1) `SubmitFeedback` (`LIKE`, `+3.0`) giữ nguyên `LastInteractedAt` lịch sử. (2) Unpin (`UNPIN_WIDGET` / `{"isPinned":false}`) không cộng `+1.0` vào `ImplicitScore` hay `MeaningfulInteractionCount`. (3) `ExperimentResult.InteractionCount` đếm đúng `2` tương tác widget thật, loại bỏ `4` sự kiện meta/container (`DASHBOARD_CONTAINER`, `PREVIEW_RECOMMENDATION_LAYOUT`, `UNPIN_WIDGET`, `EXPERIMENT_SURVEY_SUBMIT_P72`). (4) `RecommendationAcceptedCount` tách đúng theo điều kiện (`D2_OFF=1`, `D2_ON=0`). (5) Fallback `Preview` cho user mới có toàn bộ `isPinned=false`. | **PASS** (`2s`) |
| **`PP-07`** | `GAP-P0-06` | M10 JSON & CSV (`results`, `surveys`, `feedbacks`): khớp chính xác điểm `SUS`/`NASA-TLX`/`TrustScore` & `ShowExplanations` của từng điều kiện `D0`/`D1`/`D2_OFF`/`D2_ON`; mặc định loại bỏ `ABORTED`, `IN_PROGRESS`, `ADMIN`, `IsDemoAccount=true` và báo cáo đúng `excludedSessionsSummary`; chặn tuyệt đối `SessionId == null` trong `explanationFeedbacks` kể cả khi không truyền `?phase=`; UTF-8 BOM, 0 PII. | **PASS** (`4s`) |
| **`PP-08`** | Toàn trình 4 điều kiện | Chạy xuyên suốt `D0 → D1 → D2_OFF (Learning → Freeze → Evaluation) → D2_ON → Complete` qua HTTP API thật: chứng minh bất biến hồ sơ đóng băng, tách biệt `DashboardCondition` trên cả 4 bảng DB, và xuất CSV M10 sạch 4 điều kiện với 0 PII. | **PASS** (`5s`) |

---

## 4. Kết quả Toàn bộ Regression Tests & Build

| Bộ kiểm thử / Build | Phạm vi | Kết quả | Ghi chú |
|---|---|---:|---|
| **`Phase43PrePilotTelemetryTests`** (`PP-01..PP-08`) | Isolated Test DB `:5443` | **9 / 9 PASS** | `0 FAIL`, `0 SKIP` |
| **Tất cả `Phase43B*` (`B1`..`B13`) + `Phase43PrePilot`** | Isolated Test DB `:5443` | **48 / 48 PASS** | `0 FAIL`, `0 SKIP` (`27s`) |
| **Toàn bộ `AdaptiveDashboard.Tests.csproj`** (gồm `Phase42Wave1`, `Phase42Wave2`, `ExperimentEvaluationP7`, `RecommendationEngineP5`, `Phase41Security`, `Phase42Security`, `AuthAndRbacP0`, `Phase2Unit`, `Phase1Unit`, `RealAccountAndSecurity`, …) | Isolated Test DB `:5443` | **168 / 168 PASS** *(+ `Phase1RbacDataScopeTests` **8 / 8 PASS** chạy độc lập = **169 / 169 active tests PASS**, `0 FAIL`)* | `83` test bị `SKIP` là các test legacy demo-account đã được chủ động đánh dấu `[Fact(Skip=...)]` từ Phase 4.3B Batch B11. *(Ghi nhận minh bạch: trong lần chạy song song toàn bộ 252 test, `Phase1RbacDataScopeTests.Scenario08` bị lệch 5 sinh viên tổng `545 vs 550` do chạy đồng thời với `PP-06`/`PP-08`/`Wave2` gọi `provision-participant-data`; chạy độc lập `Phase1RbacDataScopeTests` đạt **8/8 PASS**.)* |
| **`dotnet build` (`Backend` + `Tests`)** | Compile check | **0 Error(s)** | `Build succeeded.` |
| **`dotnet ef migrations has-pending-model-changes`** | EF Model vs Snapshot | **PASS (`No changes`)** | Exit code `0` |
| **`frontend`: `npm run build` (`tsc -b && vite build`)** | TypeScript + Vite bundle | **PASS (`0 Error(s)`)** | `✓ 2231 modules transformed`, `✓ built in 21.00s` |

---

## 5. Bằng chứng Kiểm tra `D0` / `D1` / `D2_OFF` / `D2_ON`

| Điều kiện | Guard thích ứng & Feedback | Hiển thị giải thích / điểm | Liên kết dữ liệu DB (`006`) | Kiểm chứng |
|---|---|---|---|---|
| **`D0`** | `Preview`, `Accept`, `Reject`, `Undo`, `SubmitFeedback` (kể cả thiếu `dashboardMode`) → **`HTTP 409`** | `ShowExplanations = false` trên M10 export | `UserInteractions.DashboardCondition = 'D0'`, `DashboardMode = 'D0'`; `RecommendationAcceptedCount = 0` | `PP-02 (D0)`, `PP-07`, `PP-08` |
| **`D1`** | Cả 5 endpoint thích ứng/feedback → **`HTTP 409`** | `ShowExplanations = false` trên M10 export | `UserInteractions.DashboardCondition = 'D1'`, `DashboardMode = 'D1'`; `RecommendationAcceptedCount = 0` | `PP-02 (D1)`, `PP-07`, `PP-08` |
| **`D2_OFF`** | Cho phép trong D2; khóa `UserPreferences` khi `IsProfileFrozen=true`; P7.1 bị chặn `409` | API trả `showExplanations=false`, `reason=null`, `score=null`, `roleScore=null`, `implicitScore=null`, `explicitScore=null`, `matchPercentage=null`, `preview.changes[].summary` trung tính; **DB vẫn lưu nguyên `Score` & `RecommendationReason`** | Cả 4 bảng (`Recommendations`, `RecommendationFeedbacks`, `UserInteractions`, `WidgetFeedbacks`) lưu `DashboardCondition = 'D2_OFF'`; không trộn batch sang `D2_ON` | `PP-03`, `PP-05`, `PP-06`, `PP-07`, `PP-08`, `BatchC_02`, `BatchF_01` |
| **`D2_ON`** | Cho phép trong D2; khóa `UserPreferences` khi `IsProfileFrozen=true`; P7.1 được phép `200 OK` | API trả `showExplanations=true`, đầy đủ `reason`, `score`, `matchPercentage` (`50..99`), `preview.changes[].score` | Cả 4 bảng lưu `DashboardCondition = 'D2_ON'`; batch riêng tách biệt hoàn toàn khỏi `D2_OFF` | `PP-01`, `PP-03`, `PP-05`, `PP-06`, `PP-07`, `PP-08`, `BatchC_02` |

---

## 6. Kết quả Kiểm tra CSV M10 Bằng Dữ liệu Tổng hợp (`PP-07` & `PP-08`)

- **Định dạng tệp:** Có UTF-8 BOM (`0xEF 0xBB 0xBF`, tương thích Excel), số thực xuất theo `CultureInfo.InvariantCulture`.
- **Schema CSV đã xác minh:**
  - `dataset=results` (**28 cột** = giữ nguyên 19 cột gốc + bổ sung 9 cột kiểm toán: `SessionStatus,AlgorithmVersion,D2Stage,IsProfileFrozen,D2ExplanationOrder,InteractionCount,RecommendationAcceptedCount,StartedAt,UserRating`).
  - `dataset=surveys` (**36 cột** = 34 cột gốc + `SessionStatus,D2ExplanationOrder`).
  - `dataset=feedbacks` (**13 cột** = 10 cột gốc + `ParticipantCode,ExperimentPhase,DashboardCondition`).
- **Tính chính xác theo từng điều kiện (dữ liệu tổng hợp trong `PP-07` & `PP-08`):**
  - Trong `PP-07` (session kết thúc ở `D2_ON` có `ExperimentSession.SusScore=90`, `ShowExplanations=true`): CSV `results` xuất chính xác `D0 (55 / 60 / 2.6 / False)`, `D1 (67.5 / 45 / 3.4 / False)`, `D2_OFF (75 / 35 / 3.8 / False)`, `D2_ON (90 / 20 / 4.8 / True)` — không sao chép nhầm điểm khảo sát cuối sang điều kiện khác!
  - Trong `PP-08` (toàn trình 4 điều kiện): CSV `results` xuất đúng `ConditionSequenceIndex` `1, 2, 3, 4`, `ShowExplanations` `False, False, False, True`, và `SUS` tách biệt (`50 / 62.5 / 75 / 100`).
- **Lọc cohort an toàn mặc định & Zero PII:**
  - Mặc định loại bỏ `ABORTED`, `IN_PROGRESS`, `ADMIN`, `IsDemoAccount=true` khỏi cả JSON và CSV; JSON trả kèm `excludedSessionsSummary` đếm từng loại để minh bạch attrition.
  - `explanationFeedbacks` loại bỏ 100% bản ghi `SessionId == null` ngay cả khi không truyền `?phase=`.
  - Xác nhận không có `UserId`, `Email`, hay `FullName` xuất hiện trong CSV.

---

## 7. Kiểm tra Backward Compatibility Cô lập Với Image `pre-pilot-20261210`

Image được kiểm thử: **`adaptivedashboardresearch-backend:pre-pilot-20261210`** (`sha256:b8aeb1ca1a56157a4f0e4d9fe1a10862d8de535cf8d617f661f2227c04558280`), chạy trong container `--rm` tạm thời trên Docker network `bridge` (`172.17.0.2`, **tách biệt vật lý** khỏi network Production `adaptivedashboardresearch_default`):

| Phép thử cô lập | Cơ sở dữ liệu đích (`:5443`, đã áp `006_Up`) | Kết quả chi tiết | Trạng thái |
|---|---|---|---|
| **Test A — Boot & Health trên bản sao Live DB** | `restore_verify_20261210` (`000`+`005`+`006`) | Container `pre-pilot-compat-006` khởi động sạch (`Application started`), `GET /api/health` → **`200 OK`**, `GET /api/recommendations` (unauth) → **`401`**, `0` lỗi EF/PostgreSQL trong log; số dòng cả 7 bảng trước/sau giữ nguyên 100% (`9, 521, 29, 124, 0, 3, 3`); container tự hủy qua `--rm`. | **PASS** |
| **Test B — Authenticated READ & INSERT vào cả 4 bảng `006`** | `adaptive_dashboard_test_isolated` (`006`) | Container `pre-pilot-compat-rw-006`: (1) `GET /api/health` = `OK`; (2) Đăng nhập `ISO_STU_001` = `OK`; (3) `GET /api/recommendations?refresh=true` (`INSERT` vào `Recommendations` bỏ qua `DashboardCondition`) = `OK (6 items)`; (4) `POST /api/recommendations/{id}/reject` (`INSERT` vào `RecommendationFeedbacks`) = `OK`; (5) `POST /api/interactions` (`INSERT` vào `UserInteractions`) = `OK (recorded=1)`; (6) `POST /api/preferences/feedback` (`INSERT` vào `WidgetFeedbacks`) = `OK`; (7) Đăng nhập `iso.leader.test` → `GET /api/experiments/metrics` = `OK (2752 records, 780 surveys)`; kiểm tra log: **`ERROR_LINES_COUNT=0`**; container tự hủy qua `--rm`. | **PASS** |

**Kết luận Backward Compatibility:** **100% tương thích ngược.** Nếu sau này Migration `006` được áp lên Production và cần rollback ứng dụng về image `pre-pilot-20261210` (hoặc `phase43c-step2`), image cũ vẫn chạy và đọc/ghi toàn bộ 4 bảng bình thường (PostgreSQL tự điền `DashboardCondition = NULL`) mà **không cần chạy `006_Down`**.

---

## 8. Git Baseline & Danh sách File Thực tế (Bao gồm Bên Trong Các Thư mục Untracked)

- **Branch:** `main`
- **HEAD commit:** `f3005bd Initial commit: Adaptive Dashboard Research` *(không có bất kỳ thao tác `commit`, `push`, `reset`, `checkout`, `stash` nào)*.
- **`git status --short` (giữ nguyên đúng 18 mục như trước giai đoạn này):**
  - Tracked modified (2 file có từ trước): `M .gitignore`, `M README.md` (`git diff --stat`: `+81/-18`, không đổi).
  - Untracked top-level (16 mục): `.dockerignore`, `.env.example`, `AUTH-AND-ACCOUNT-MANAGEMENT-AUDIT.md`, `DOCKER-NETWORK-REMEDIATION-REPORT.md`, `FINAL-PRE-DEPLOYMENT-AUDIT.md`, `FRONTEND-UI-QUALITY-AUDIT-REPORT.md`, `UI-RESTORATION-REPORT.md`, `ai-service/`, `backend/`, `data/`, `docker-compose.yml`, `docs/`, `frontend/`, `requirements.txt`, `results/`, `scripts/`.
- **Nội dung bên trong các thư mục untracked được tạo/sửa bởi riêng giai đoạn Pre-Pilot Patch Implementation này (29 file nguồn/SQL/test/báo cáo):**
  - `backend/` (**23 file**):
    - `SqlMigrations/`: `006_Phase43_TelemetryCondition_Up.sql` (NEW), `006_Phase43_TelemetryCondition_Down.sql` (NEW), `000_Preflight_InspectSchemaAndData.sql` (MOD)
    - `Migrations/`: `20261210083714_Phase43_PrePilot_TelemetryConditionSnapshotSync.cs` (NEW), `20261210083714_Phase43_PrePilot_TelemetryConditionSnapshotSync.Designer.cs` (NEW), `ApplicationDbContextModelSnapshot.cs` (MOD)
    - `Entities/` & `Data/`: `BehaviorAndPreferenceEntities.cs` (MOD), `LayoutAndRecommendationEntities.cs` (MOD), `ApplicationDbContext.cs` (MOD)
    - `Services/`: `AdaptiveDashboardDomainService.cs` (MOD), `RecommendationEngineService.cs` (MOD)
    - `Controllers/`: `DashboardController.cs` (MOD), `ExperimentsController.cs` (MOD), `InteractionsController.cs` (MOD), `PreferencesController.cs` (MOD), `RecommendationFeedbacksController.cs` (MOD), `RecommendationsController.cs` (MOD)
    - `Tests/`: `Phase43PrePilotTelemetryTests.cs` (NEW), `Phase42Wave1Tests.cs` (MOD), `Phase42Wave2Tests.cs` (MOD), `Phase43B3AlgorithmLockTests.cs` (MOD), `Phase43B5SessionLinkageTests.cs` (MOD), `Phase43B9DataIntegrityTests.cs` (MOD), `Phase2GroupATests.cs` (MOD)
  - `frontend/` (**5 file nguồn** + `tsconfig.tsbuildinfo` từ `tsc -b`):
    - `src/api/types/dtos.ts`, `src/context/DashboardContext.tsx`, `src/components/widgets/RecommendationCard.tsx`, `src/components/grid/DashboardGrid.tsx`, `src/components/modals/ExperimentModal.tsx`
  - `docs/` (**1 file báo cáo mới**):
    - `docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-PRE-PILOT-PATCH-REPORT.md`
  - `ai-service/`: **0 file thay đổi** trong giai đoạn này (giữ nguyên 8 file từ Evaluation STEP 2–4 đã nghiệm thu `25/25 pytest PASS`).

---

## 9. Xác nhận Bảo toàn Production, Live DB & Các Quyết định Chờ GVHD

### 9.1. Xác nhận Live DB & Production Containers Không Bị Tác động
- **Live DB (`adaptive_dashboard_db`, container `6680700bab86`):** Tuyệt đối **không mở kết nối, không truy vấn ghi, không chạy migration `006`** trong suốt giai đoạn này; container giữ nguyên `StartedAt = 2026-12-09T10:55:53.358221857Z`, `RestartCount = 0`, `healthy` — đảm bảo mọi counter/dữ liệu Live DB giữ nguyên 100% từ STEP 7 (`ExperimentSessions=9`, `pilot_sessions=0`, `Recommendations=521`, `RecommendationFeedbacks=29`, `UserInteractions=124`, `ExperimentResults=3`, `ExperimentSurveyResponses=3`).
- **4 Production Containers (kiểm tra qua `docker inspect` lúc kết thúc):**

| Container | ID | Image ID | Status | StartedAt (UTC) | RestartCount |
|---|---|---|---|---|---:|
| `adaptive_dashboard_db` | `6680700bab86` | `sha256:81bd698b4594` | `running (healthy)` | `2026-12-09T10:55:53.358221857Z` | `0` |
| `adaptive_dashboard_backend` | `b2b3bb9b8e08` | `sha256:0abddadc4696` | `running (healthy)` | `2026-12-10T06:49:37.6915885Z` | `0` |
| `adaptive_dashboard_frontend` | `72399ffedcf0` | `sha256:d5b915e2652b` | `running (healthy)` | `2026-12-10T06:58:38.999603215Z` | `0` |
| `adaptive-tls-proxy` | `9ac755446ffe` | `sha256:3dd08163706a` | `running` | `2026-12-09T10:58:32.301584933Z` | `0` |

- **Runtime `ExperimentSettings__ActivePhase`:** `MAIN` (xác minh trực tiếp từ `docker exec adaptive_dashboard_backend printenv ExperimentSettings__ActivePhase`).
- **Tệp cấu hình & Backup:**
  - `.env`: `1,564 bytes` (unchanged), `docker-compose.yml`: `7,115 bytes` (unchanged), `frontend/nginx.conf`: `2,045 bytes` (unchanged).
  - Live DB backup `backups/live_db_pre_005_20261210_074714.dump`: `200,767 bytes`, SHA-256 `3ffb3148a1829488e54145d0eade73a2835a7becd5dc696305bc2db8ccd2a267` (nguyên vẹn).
  - Rollback images `adaptivedashboardresearch-backend:pre-pilot-20261210` (`b8aeb1ca1a56`) & `adaptivedashboardresearch-frontend:pre-pilot-20261210` (`ab9971daaf9d`): nguyên vẹn.
  - Ổ đĩa `C:\`: còn trống **`17.58 GB`** ($\ge 15\text{ GB}$).
  - Không còn container tạm nào trong `docker ps -a`.

### 9.2. Bảo toàn Nguyên trạng Các Nội dung Chờ GVHD Quyết định (KHÔNG tự quyết định thay GVHD)
- **`G-03`:** Chưa áp đặt quy tắc chọn/loại phiên cố định thay GVHD (giữ cấu hình và minh bạch `excludedSessionsSummary`).
- **`M-4`:** Giữ nguyên trọng số bổ sung `SEARCH +1.5` và `RESIZE +1.0` trong `InteractionsController.cs` như đã ghi chú chờ GVHD phê duyệt.
- **`FIND-A-03`:** Giữ nguyên công thức `E = 0.5` floor và `MatchPercentage` `50..99` trên `D2_ON` / ngoài phiên thực nghiệm.
- **`STAT-POL-01`:** Giữ nguyên đánh dấu `PROVISIONAL` trong `ai-service/evaluation/statistical_analysis.py`.

---

## 10. FINAL STOP GATE

Toàn bộ Pre-Pilot Patch Implementation (Option 1 — Additive Migration `006`) và kiểm thử trên môi trường cô lập đã hoàn tất **PASS**.

**ĐANG DỪNG HOÀN TOÀN** để chờ người dùng nghiệm thu riêng trước khi xem xét bất kỳ bước tiếp theo nào (tạo backup Live DB trước `006`, áp Migration `006` lên Live DB, Build/Deploy có kiểm soát theo playbook Phase 4.3C, hoặc giữ nguyên chờ quyết định GVHD).
