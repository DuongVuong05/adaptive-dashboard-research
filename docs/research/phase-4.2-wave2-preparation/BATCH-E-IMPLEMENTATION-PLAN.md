# BATCH E – IMPLEMENTATION PLAN
## Interaction–Session/Task Linkage, Partial Unique Index, M10 Phase Filter & CSV ConditionSequenceIndex

**Dự án:** Adaptive Dashboard Research  
**Giai đoạn:** Phase 4.2B – Wave 2 Preparation (**PLAN ONLY – KHÔNG SỬA CODE HAY DB**)  
**Mục tiêu:** Liên kết chặt chuỗi truy xuất dữ liệu hành vi `Participant → ExperimentSession → Condition → ExperimentTask → UserInteraction` (và `Recommendation`), chống trùng lặp event ở tầng PostgreSQL bằng partial unique index, lọc triệt để `ExperimentPhase` trên M10 Research Dashboard, và bổ sung cột `ConditionSequenceIndex` vào CSV/Excel `dataset=results`.

---

## 1. TỔNG QUAN PHẠM VI BATCH E

1. **Liên kết `UserInteractions` với `ExperimentSession` và `ExperimentTask`:**
   - Bổ sung 2 cột FK nullable trên `UserInteractions`:
     - `ExperimentSessionId` (`uuid`, NULL, FK → `ExperimentSessions(Id)`, `ON DELETE SET NULL`)
     - `ExperimentTaskId` (`uuid`, NULL, FK → `ExperimentTasks(Id)`, `ON DELETE SET NULL`)
   - Bổ sung thêm cột FK nullable `ExperimentSessionId` trên `Recommendations` (`uuid`, NULL, FK → `ExperimentSessions(Id)`, `ON DELETE SET NULL`) để **M10 `recommendationStats` lọc được chính xác theo `ExperimentPhase` (`PILOT` vs `MAIN`)** mà không lẫn dữ liệu ngoài phiên!
   - Server **tự động tra phiên `IN_PROGRESS` active của `userId`** trong `InteractionsController.LogEvent` / `LogBatch` và `RecommendationsController.GetRecommendations` để gán `ExperimentSessionId` (không tin client tự gửi `ExperimentSessionId` của người khác — chống giả mạo).
   - Với `ExperimentTaskId`: client gửi kèm `experimentTaskId` đang chạy từ `DashboardContext` / `ExperimentModal`; server xác thực task đó tồn tại và thuộc `RoleId` của user trước khi lưu (nếu không hợp lệ thì bỏ qua / trả `400`).
   - Ngoài phiên thực nghiệm (Dashboard thường): `ExperimentSessionId = NULL`, `ExperimentTaskId = NULL` — **bảo toàn 100% tương thích ngược**.
2. **Partial Unique Index chống trùng lặp `ClientSequence` ở tầng PostgreSQL:**
   - Tạo index:
     ```sql
     CREATE UNIQUE INDEX IF NOT EXISTS "IX_UserInteractions_User_Session_ClientSeq_Unique"
     ON "UserInteractions" ("UserId", "SessionId", "ClientSequence")
     WHERE "ClientSequence" IS NOT NULL;
     ```
   - Trong `InteractionsController.LogEvent` và `LogBatch`: giữ bước pre-check nhanh, đồng thời bắt `DbUpdateException` có `PostgresException.SqlState == "23505"` trên constraint này để trả `200 OK { duplicateSkipped = true }` an toàn khi 2 request mạng retry song song!
3. **Lọc triệt để `ExperimentPhase` (`PILOT` / `MAIN`) trên M10 Research Dashboard:**
   - Sửa `ExperimentsController.GetMetrics` (`L1704-1748`):
     - `recommendationStats` (`L1704-1707`): khi `normPhase != null`, lọc `_db.Recommendations.Where(r => r.ExperimentSessionId != null && filteredSessionIds.Contains(r.ExperimentSessionId.Value))`.
     - `interactionStats` (`L1733-1748`): khi `normPhase != null`, lọc `_db.UserInteractions.Where(i => i.ExperimentSessionId != null && filteredSessionIds.Contains(i.ExperimentSessionId.Value))`.
     - `explanationFeedbackCount` trong `GetMySurveyStatus` (`L1367-1369`): lọc theo `f.SessionId == latestSession.Id` thay vì đếm gộp mọi phiên cũ của user.
     - `byCondition` (`L1750-1767`): mở rộng thống kê linh hoạt cho cả `D0`, `D1`, `D2`, `D2_OFF`, `D2_ON`.
4. **Bổ sung `ConditionSequenceIndex` vào CSV/Excel export (`dataset=results`):**
   - Trong `ExperimentsController.GetMetrics` (`L1676-1698`): `rawResults` đã chọn sẵn `conditionSequenceIndex = r.ConditionSequenceIndex` tại dòng `1537` nhưng chưa xuất ra CSV!
   - Bổ sung cột `ConditionSequenceIndex` (và tùy chọn `SubmittedAnswer` nếu cần kiểm toán ẩn danh, không lộ PII) vào header + từng dòng CSV của `dataset=results`; giữ nguyên UTF-8 BOM + escape CSV chuẩn Microsoft Excel 16.0 đã kiểm chứng PASS ở Phase 3.3A.
   - Bổ sung thống kê `ClickCount` thực tế đối chiếu từ `UserInteractions` (gắn cùng `ExperimentSessionId` & `ExperimentTaskId`) khi tổng hợp kết quả.

---

## 2. CHI TIẾT FILE, ENTITY, CONTROLLER, SERVICE VÀ METHOD CẦN SỬA

| Thành phần | File | Method / Vị trí | Nội dung thay đổi chi tiết |
|---|---|---|---|
| **Entity** | `backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs` | `UserInteraction` (`L8-54`) | Thêm `Guid? ExperimentSessionId`, `ExperimentSession? ExperimentSession`, `Guid? ExperimentTaskId`, `ExperimentTask? ExperimentTask`. |
| **Entity** | `backend/AdaptiveDashboard.Backend/Entities/LayoutAndRecommendationEntities.cs` | `Recommendation` (`L57-78`) | Thêm `Guid? ExperimentSessionId`, `ExperimentSession? ExperimentSession`. |
| **DbContext** | `backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs` | `UserInteraction` (`L178-240`), `Recommendation` (`L376-413`) | Khai báo FK `ExperimentSessionId` (`DeleteBehavior.SetNull`), `ExperimentTaskId` (`DeleteBehavior.SetNull`); thêm index `IX_UserInteractions_ExperimentSession_Task` trên `(ExperimentSessionId, ExperimentTaskId, OccurredAt)`, `IX_Recommendations_ExperimentSessionId` trên `(ExperimentSessionId)`, và partial unique index `IX_UserInteractions_User_Session_ClientSeq_Unique` (`HasFilter("\"ClientSequence\" IS NOT NULL")`). |
| **Service** | `backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs` | `RecordInteractionAsync` (`L123-163`) | Thêm 2 tham số optional `Guid? experimentSessionId = null, Guid? experimentTaskId = null` (tương thích ngược 100%). |
| **Service** | `backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs` | `GetOrGenerateRecommendationsAsync` | Thêm tham số optional `Guid? experimentSessionId = null` để gắn vào từng bản ghi `Recommendation` mới sinh trong phiên thực nghiệm. |
| **Controller** | `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs` | `LogEventRequest` (`L42-50`), `LogEvent` (`L103-209`), `LogBatch` (`L211-336`) | Thêm `string? ExperimentTaskId = null` vào `LogEventRequest`; server tự tra `activeExperimentSessionId` từ phiên `IN_PROGRESS` của `userId`; xác thực `experimentTaskId` thuộc `roleId`; bắt `PostgresException 23505` trên partial unique index trả `duplicateSkipped = true`. |
| **Controller** | `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs` | `GetRecommendations` (`L85-145`) | Truyền `activeSession?.Id` vào `_engine.GetOrGenerateRecommendationsAsync(..., experimentSessionId: activeSession?.Id)`. |
| **Controller** | `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` | `GetMySurveyStatus` (`L1367`), `GetMetrics` (`L1676-1767`) | (1) Lọc `recommendationStats` & `interactionStats` theo `filteredSessionIds` khi có `?phase=PILOT|MAIN`. (2) Thêm `ConditionSequenceIndex` vào header & row của CSV `dataset=results`. (3) Scope `explanationFeedbackCount` theo `latestSession.Id`. (4) Mở rộng `byCondition` hỗ trợ `D2_OFF`, `D2_ON`. |
| **Frontend** | `frontend/src/api/types/dtos.ts`, `frontend/src/context/DashboardContext.tsx`, `frontend/src/components/modals/ExperimentModal.tsx` | `LogInteractionRequestDto`, `activeExperimentTaskId`, `logInteraction`, `handleStartTask`/`handleCompleteActiveTask` | Lưu `activeExperimentTaskId` trong `DashboardContext` khi thí sinh bấm bắt đầu tác vụ và xóa khi hoàn thành/đóng tác vụ; tự động gửi kèm `experimentTaskId` vào mọi `interactionService.logEvent(...)`. |

---

## 3. THAY ĐỔI SCHEMA & MIGRATION DỰ KIẾN

- **Migration SQL thủ công:** `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/004_Phase42_InteractionSessionLinkage_Up.sql` và `004_Phase42_InteractionSessionLinkage_Down.sql` *(chi tiết trong `WAVE2-MIGRATION-PLAN.md`)*.
- **Tóm tắt DDL additive & Precondition bắt buộc:**
  - **Precondition kiểm tra trùng lặp dữ liệu lịch sử trước khi tạo Partial Unique Index:**
    - Trong `004_Up.sql`, kiểm tra xem bảng `UserInteractions` hiện có bản ghi nào trùng `(UserId, SessionId, ClientSequence)` với `ClientSequence IS NOT NULL` hay không.
    - Nếu phát hiện trùng lặp trong DB test cô lập, **dừng với `RAISE EXCEPTION` báo rõ số nhóm trùng** (tuyệt đối không tự ý `DELETE` dữ liệu nghiên cứu một cách âm thầm!).
  - Thêm cột & FK:
    - `UserInteractions.ExperimentSessionId` (`uuid NULL`, FK → `ExperimentSessions(Id) ON DELETE SET NULL`)
    - `UserInteractions.ExperimentTaskId` (`uuid NULL`, FK → `ExperimentTasks(Id) ON DELETE SET NULL`)
    - `Recommendations.ExperimentSessionId` (`uuid NULL`, FK → `ExperimentSessions(Id) ON DELETE SET NULL`)
  - Tạo 3 index:
    - `IX_UserInteractions_User_Session_ClientSeq_Unique` (`UNIQUE ... WHERE "ClientSequence" IS NOT NULL`)
    - `IX_UserInteractions_ExperimentSession_Task` (`("ExperimentSessionId", "ExperimentTaskId", "OccurredAt") WHERE "ExperimentSessionId" IS NOT NULL`)
    - `IX_Recommendations_ExperimentSessionId` (`("ExperimentSessionId") WHERE "ExperimentSessionId" IS NOT NULL`)

---

## 4. DEPENDENCIES, RỦI RO DỮ LIỆU & REGRESSION TESTS

- **Dependencies:**
  - Chạy **sau Batch C và Batch D** (tạo thành chuỗi `Batch C → Batch D → Batch E`).
  - Migration `004` chỉ phụ thuộc bảng gốc `ExperimentSessions`, `ExperimentTasks`, `UserInteractions`, `Recommendations` (vẫn xếp tuần tự sau `002` và `003` cho sạch lịch sử migration).
- **Rủi ro dữ liệu & Tương thích ngược:**
  - *Rủi ro 1:* Nếu dữ liệu lịch sử trong `UserInteractions` đã tồn tại 2 dòng trùng `(UserId, SessionId, ClientSequence)` trước đây (do race condition chưa có index), lệnh `CREATE UNIQUE INDEX` sẽ báo lỗi. **Giảm thiểu:** Precondition block trong `004_Up.sql` kiểm tra trước (và chúng ta kiểm tra `SELECT COUNT(*)` chỉ-đọc trên test DB trước khi chạy `004_Up.sql` ở giai đoạn thực thi).
  - *Rủi ro 2:* Các bản ghi `UserInteractions` và `Recommendations` lịch sử trước Batch E có `ExperimentSessionId = NULL`. Khi M10 gọi `?phase=PILOT` hoặc `?phase=MAIN`, các bản ghi cũ không gắn phiên sẽ **không bị trộn vào** báo cáo phase — đây chính là hành vi chuẩn mong muốn; khi gọi M10 không truyền `?phase` (tổng hợp toàn bộ), toàn bộ bản ghi vẫn hiển thị bình thường.
  - *Rủi ro 3:* Giữ nguyên cơ chế không xuất `UserId` hay PII trong CSV (`dataset=results`, `dataset=surveys`).
- **Regression Tests bắt buộc:**
  - `BatchE_01`: Tương tác phát sinh trong phiên `IN_PROGRESS` kèm `experimentTaskId` tự động lưu đúng `ExperimentSessionId` & `ExperimentTaskId` trên `UserInteractions`, truy xuất được trọn chuỗi `ParticipantCode → Session → Condition → Task → Interactions`. Tương tác ngoài phiên có `ExperimentSessionId = NULL`.
  - `BatchE_02`: Gửi 2 request `POST /api/interactions` song song cùng `(UserId, SessionId, ClientSequence)` → partial unique index bảo vệ thành công, chỉ lưu đúng **1 bản ghi**, 0 lỗi `500` (1 request `recordedCount=1`, 1 request `duplicateSkipped=true`).
  - `BatchE_03`: Tạo 1 phiên `PILOT` và 1 phiên `MAIN` (mỗi phiên có interactions & recommendations riêng) → `GET /api/experiments/metrics?phase=PILOT` chỉ chứa số liệu `PILOT` (0 rò rỉ `MAIN` trong `recommendationStats` & `interactionStats`), và `?phase=MAIN` chỉ chứa `MAIN`.
  - `BatchE_04`: `GET /api/experiments/metrics?format=csv&dataset=results` có cột **`ConditionSequenceIndex`** đúng giá trị `1..4` theo `ConditionOrder` của từng phiên, UTF-8 BOM hợp lệ, số dòng khớp DB.

---

## 5. ACCEPTANCE CRITERIA (TIÊU CHÍ NGHIỆM THU BATCH E)

1. 100% tương tác và khuyến nghị phát sinh trong phiên thực nghiệm `IN_PROGRESS` gắn đúng `ExperimentSessionId` (server-resolved) và `ExperimentTaskId` (khi đang thực hiện tác vụ).
2. Partial unique index `IX_UserInteractions_User_Session_ClientSeq_Unique` hoạt động thực tế trên PostgreSQL test DB và chặn tuyệt đối race duplicate.
3. M10 `?phase=PILOT` và `?phase=MAIN` tách sạch 100% ở cả 5 khối số liệu (`sessions`, `results`, `surveys`, `recommendationStats`, `interactionStats`).
4. CSV `dataset=results` xuất đầy đủ cột `ConditionSequenceIndex`, `RoleCode`, `ConditionOrder`, `DashboardCondition`, `ExperimentPhase`, mở chuẩn Microsoft Excel 16.0.
5. Migration `004` chạy sạch `Up` và kiểm chứng `Down` an toàn trên `adaptive_dashboard_test_isolated`; 0 lỗi build và 100% automated tests PASS.
