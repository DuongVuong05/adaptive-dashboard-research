# BATCH C – IMPLEMENTATION PLAN
## Server-Side Experiment Control, 6-Permutation Counterbalancing, D2 Two-Phase Gate, D2-OFF/D2-ON Within-Subjects & SatisfactionScore Fix

**Dự án:** Adaptive Dashboard Research  
**Giai đoạn:** Phase 4.2B – Wave 2 Preparation (**PLAN ONLY – KHÔNG SỬA CODE HAY DB**)  
**Quyết định đầu vào:** **DEC-02** (tách `SatisfactionScore`), **DEC-04** (6 hoán vị `D0/D1/D2` phân bổ cân bằng theo block phía server, không cho thí sinh tự đổi/bỏ qua condition), **DEC-05** (`D2-OFF`/`D2-ON` within-subjects cân bằng thứ tự ON/OFF).

---

## 1. TỔNG QUAN PHẠM VI BATCH C

Batch C chuyển toàn bộ quyền kiểm soát thực nghiệm từ client sang server:
1. **Server-side Condition Assignment & 6-Permutation Block Counterbalancing (DEC-04):**
   - 6 hoán vị chuẩn của `D0, D1, D2`:
     1. `D0->D1->D2`
     2. `D0->D2->D1`
     3. `D1->D0->D2`
     4. `D1->D2->D0`
     5. `D2->D0->D1`
     6. `D2->D1->D0`
   - Kết hợp **DEC-05 (within-subjects `D2-OFF` & `D2-ON`)**: mỗi vị trí `D2` trong 6 hoán vị mở rộng thành cặp có thứ tự cân bằng **`D2_OFF->D2_ON`** (`OFF_FIRST`) hoặc **`D2_ON->D2_OFF`** (`ON_FIRST`), tạo thành **12 block cân bằng đầy đủ** (`6 × 2`), phân bổ tuần hoàn theo `(RoleId, ExperimentPhase)` với khóa tuần tự phía server (block-balanced assignment).
   - Người tham gia thường (`STUDENT`, `LECTURER`) **không thể tự chọn hoặc bỏ qua condition**; chỉ `ADMIN`/`LEADERSHIP` ở chế độ kiểm thử/điều phối có thể chỉ định tường minh khi cần kiểm chứng.
2. **Khóa `ExperimentPhase` phía Server:**
   - Đọc pha đang hoạt động từ cấu hình server (`ExperimentSettings:ActivePhase`, mặc định `PILOT` hoặc `MAIN` trong `appsettings`/env) — thí sinh thường không được tự đổi `PILOT ↔ MAIN`.
3. **Chu trình 2 pha trên `D2`: `LEARNING` → Profile Freeze (`IsProfileFrozen = true`) → `EVALUATION`:**
   - Khi bước vào điều kiện `D2` đầu tiên (`D2_OFF` hoặc `D2_ON`), phiên bắt đầu ở `D2Stage = 'LEARNING'`, `IsProfileFrozen = false` (người tham gia tương tác thực tế để hệ thống xây dựng `UserPreferences`).
   - Khi chuyển sang pha đánh giá, gọi endpoint mới `POST /api/experiments/sessions/{sessionId}/d2-stage/freeze` → server chuyển `D2Stage = 'EVALUATION'`, `IsProfileFrozen = true` (kèm `ProfileFrozenAt`).
   - Trong toàn bộ pha `EVALUATION` (cả `D2_OFF` lẫn `D2_ON`), `InteractionsController` vẫn ghi log vào `UserInteractions` nhưng **KHÔNG cập nhật `UserPreferences`** → bảo đảm `D2-OFF` và `D2-ON` sử dụng **cùng một hồ sơ sở thích, cùng thứ tự xếp hạng `A3` và cùng dữ liệu**, chỉ khác duy nhất phần hiển thị lời giải thích (`ShowExplanations`) theo đúng **DEC-05**!
4. **Lưu `AlgorithmVersion` tường minh:**
   - Ghi nhận `AlgorithmVersion = "A3-HYBRID_WEIGHTED"` trên `ExperimentSessions` (và khóa server-side trong `RecommendationsController.GetRecommendations` nếu thí sinh thường đang chạy phiên `IN_PROGRESS`).
5. **Chuyển điều kiện tuần tự có kiểm soát (No Skip / No Override):**
   - Thêm endpoint `POST /api/experiments/sessions/{sessionId}/advance-condition` (hoặc kiểm tra ngay trong `SubmitResult` & `SubmitPostExperimentSurvey`):
     - Chỉ chấp nhận submit tác vụ / survey cho `session.CurrentCondition` hiện hành (trả `409 Conflict` nếu cố nhảy bước sang condition khác).
     - Chỉ mở khóa chuyển sang condition kế tiếp trong `ConditionOrder` sau khi đã hoàn thành đủ tác vụ + khảo sát của condition hiện hành.
     - Tự động đồng bộ `session.ShowExplanations = (nextCondition == "D2_ON")` khi bước vào `D2_OFF`/`D2_ON`, giúp lớp cưỡng bức Batch F (Wave 1) tự động bật/tắt `reason` và P7.1!
6. **Xử lý DEC-02 (`SatisfactionScore`):**
   - Xóa hoàn toàn dòng `session.SatisfactionScore = computedTrust;` tại `ExperimentsController.cs:997`.
   - Giữ nguyên `SusScore`, `NasaTlxScore`, `TrustScore`; để `SatisfactionScore = null` (không bổ sung câu hỏi Likert mới trong giai đoạn này).

---

## 2. CHI TIẾT FILE, ENTITY, CONTROLLER, SERVICE VÀ METHOD CẦN SỬA

| Thành phần | File | Method / Vị trí | Nội dung thay đổi chi tiết |
|---|---|---|---|
| **Entity** | `backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs` | `ExperimentSession` (`L23-45`) | Thêm `AlgorithmVersion` (`string`, default `"A3-HYBRID_WEIGHTED"`), `D2Stage` (`string`, default `"LEARNING"`), `IsProfileFrozen` (`bool`, default `false`), `ProfileFrozenAt` (`DateTimeOffset?`), `D2ExplanationOrder` (`string?`, `"OFF_FIRST"` / `"ON_FIRST"`). |
| **Constants** | `backend/AdaptiveDashboard.Backend/Models/DomainConstants.cs` | `DashboardModes`, `ExperimentD2Stages` *(mới)* | Thêm hằng `ExperimentConditions` (`D0`, `D1`, `D2`, `D2_OFF`, `D2_ON`), `ExperimentD2Stages` (`LEARNING`, `EVALUATION`), `D2ExplanationOrders` (`OFF_FIRST`, `ON_FIRST`). Giữ nguyên `DashboardModes.All = ["D0", "D1", "D2"]` cho layout/interactions. |
| **DbContext** | `backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs` | `ExperimentSession` (`L479-524`), `ExperimentSurveyResponse` (`L526-559`), `ExperimentResult` (`L587-615`) | Mở rộng `ConditionOrder` `HasMaxLength(50)`; mở rộng CHECK constraints cho `CurrentCondition`, `EvaluatedCondition`, `DashboardCondition` sang `IN ('D0','D1','D2','D2_OFF','D2_ON')`; mở rộng `CK_ExperimentResults_SeqIndex` sang `BETWEEN 1 AND 4`; thêm mapping + CHECK cho `D2Stage`, `D2ExplanationOrder`, `AlgorithmVersion`, `IsProfileFrozen`, `ProfileFrozenAt`. |
| **Service (mới)** | `backend/AdaptiveDashboard.Backend/Services/ExperimentControlService.cs` *(mới)* | `AssignBalancedConditionOrderAsync`, `ParseConditionSequence`, `GetNextCondition`, `IsD2Condition` | Đóng gói logic phân bổ 12 block cân bằng (`6 permutations × 2 ON/OFF`), khóa tuần tự theo `(RoleId, ExperimentPhase)` bằng `pg_advisory_xact_lock`, và kiểm tra điều kiện chuyển bước tuần tự. |
| **Controller** | `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` | `StartSession` (`L236-287`) | Gọi `AssignBalancedConditionOrderAsync` cho thí sinh thường; khóa `ExperimentPhase` theo cấu hình; lưu `AlgorithmVersion`, `D2Stage`, `IsProfileFrozen`, `D2ExplanationOrder`; đặt `CurrentCondition = sequence[0]` và đồng bộ `ShowExplanations`. |
| **Controller** | `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` | `TryResolveConditionSequenceIndex` (`L576-621`), `TryNormalizeSurveyCondition` (`L623-643`), `EvaluateSessionCompletionReadiness` (`L697-752`) | Hỗ trợ đồng thời phiên 4-condition mới (`D0, D1, D2_OFF, D2_ON`) và phiên 3-condition legacy (`D0, D1, D2` — tương thích ngược 100% cho dữ liệu/test cũ!). |
| **Controller** | `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` | `SubmitResult` (`L317-486`), `SubmitPostExperimentSurvey` (`L791-1034`) | (1) Ràng buộc condition đang nộp phải khớp `session.CurrentCondition` (trả `409` nếu nhảy cóc). (2) Ràng buộc nếu `CurrentCondition` là `D2_OFF`/`D2_ON`, yêu cầu `D2Stage == "EVALUATION"` trước khi nộp task đánh giá. (3) **Xóa `session.SatisfactionScore = computedTrust;` tại dòng `997` (DEC-02)**. |
| **Controller** | `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` | Endpoint mới: `POST sessions/{sessionId}/d2-stage/freeze` & `POST sessions/{sessionId}/advance-condition` | Chuyển `D2Stage: LEARNING → EVALUATION` (`IsProfileFrozen = true`) và chuyển `CurrentCondition` sang bước kế tiếp trong `ConditionOrder` (chỉ khi bước hiện tại đã xong task + survey), đồng thời cập nhật `ShowExplanations`. |
| **Controller** | `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` | `GetMySurveyStatus` (`L1337-1468`) | Bổ sung trả `d2Stage`, `isProfileFrozen`, `algorithmVersion`, `d2ExplanationOrder`, `requiredConditions[]`, `canAdvanceCondition`, `nextCondition`. |
| **Controller** | `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs` | `LogEvent` (`L196`), `LogBatch` (`L319`), `UpdatePreferenceScoreAsync` (`L733`) | Tra phiên `IN_PROGRESS` active của `userId`: nếu `IsProfileFrozen == true`, vẫn ghi `UserInteractions` nhưng **KHÔNG gọi `UpdatePreferenceScoreAsync`** (bảo vệ tuyệt đối hồ sơ trong Evaluation Phase). |
| **Controller** | `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs` | `GetRecommendations` (`L85-137`) | Khi user không phải `ADMIN`/`LEADERSHIP` có phiên `IN_PROGRESS`, cưỡng bức thuật toán theo `session.AlgorithmVersion` (`A3`), đồng thời đồng bộ `ResolveShowExplanationsForUserAsync` theo `CurrentCondition == "D2_ON"` / `ShowExplanations`. |
| **Frontend** | `frontend/src/api/types/dtos.ts`, `frontend/src/api/services/experimentService.ts`, `frontend/src/components/modals/ExperimentModal.tsx` | `MySurveyStatusDto`, `freezeD2Profile`, `advanceCondition`, `parseConditionOrder`, `handleSelectCondition`, `handleStartNewSession` | Ẩn điều khiển chọn tay `ConditionOrder`/`ExperimentPhase`/`ShowExplanations` cho thí sinh thường; hiển thị chuỗi 4 bước (`D0`, `D1`, `D2-OFF`, `D2-ON`) khóa tuần tự; thêm nút xác nhận **"Kết thúc giai đoạn làm quen (Khóa hồ sơ D2) → Bắt đầu đánh giá"**; ánh xạ `D2_OFF`/`D2_ON` về `dashboardMode = 'D2'` khi hiển thị lưới widget. |

---

## 3. THAY ĐỔI SCHEMA & MIGRATION DỰ KIẾN

- **Migration SQL thủ công:** `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/002_Phase42_ExperimentControl_Up.sql` và `002_Phase42_ExperimentControl_Down.sql` *(chi tiết DDL & rollback xem `WAVE2-MIGRATION-PLAN.md`)*.
- **Tóm tắt cột & constraint additive:**
  - `ExperimentSessions`:
    - `ALTER COLUMN "ConditionOrder" TYPE varchar(50)`
    - `ADD COLUMN IF NOT EXISTS "AlgorithmVersion" varchar(50) NOT NULL DEFAULT 'A3-HYBRID_WEIGHTED'`
    - `ADD COLUMN IF NOT EXISTS "D2Stage" varchar(20) NOT NULL DEFAULT 'LEARNING'`
    - `ADD COLUMN IF NOT EXISTS "IsProfileFrozen" boolean NOT NULL DEFAULT false`
    - `ADD COLUMN IF NOT EXISTS "ProfileFrozenAt" timestamptz NULL`
    - `ADD COLUMN IF NOT EXISTS "D2ExplanationOrder" varchar(20) NULL`
    - Mở rộng `CK_ExperimentSessions_CurrentCondition` sang `IN ('D0','D1','D2','D2_OFF','D2_ON')`; thêm `CK_ExperimentSessions_D2Stage`, `CK_ExperimentSessions_D2ExplanationOrder`.
  - `ExperimentResults`:
    - Mở rộng `CK_ExperimentResults_Condition` sang `IN ('D0','D1','D2','D2_OFF','D2_ON')`.
    - Mở rộng `CK_ExperimentResults_SeqIndex` sang `BETWEEN 1 AND 4`.
  - `ExperimentSurveyResponses`:
    - Mở rộng `CK_ExperimentSurveyResponses_EvaluatedCondition` sang `IN ('D0','D1','D2','D2_OFF','D2_ON')`.
    - Unique index `IX_ExperimentSurveyResponses_Session_Condition` giữ nguyên trên `(ExperimentSessionId, EvaluatedCondition)` → tự động tách sạch khảo sát `D2_OFF` và `D2_ON`!

---

## 4. DEPENDENCIES, RỦI RO DỮ LIỆU & REGRESSION TESTS

- **Dependencies:**
  - Phụ thuộc Wave 1 (Batch A, B, F — đã PASS 79/79).
  - Không phụ thuộc Batch D hay Batch E (chạy đầu tiên trong Đợt 2: `Batch C → Batch D → Batch E`).
- **Rủi ro dữ liệu & Tương thích ngược:**
  - *Rủi ro 1:* 79 regression tests hiện có (đặc biệt `Phase2GroupATests` và `ExperimentEvaluationP7Tests`) tạo phiên 3 điều kiện (`D0->D1->D2`) và nộp `D0, D1, D2`. **Giảm thiểu:** `EvaluateSessionCompletionReadiness` tự suy tập điều kiện bắt buộc từ `ParseConditionSequence(session.ConditionOrder)` — nếu phiên cũ có 3 token (`D0, D1, D2`) thì kiểm tra đủ 3 điều kiện; nếu phiên mới có 4 token (`D0, D1, D2_OFF, D2_ON`) thì kiểm tra đủ 4 điều kiện! Đồng thời cho phép `ADMIN`/`LEADERSHIP` hoặc test flag giữ tương thích khởi tạo phiên cũ trong `Phase2GroupATests`, hoặc cập nhật nhẹ fixture test nếu cần.
  - *Rủi ro 2:* Không làm thay đổi các bản ghi `SatisfactionScore` lịch sử đã lưu (chỉ dừng gán `computedTrust` từ thời điểm triển khai trở đi).
- **Regression Tests bắt buộc (`Phase42Wave2Tests.cs`):**
  - `BatchC_01`: 12 phiên liên tiếp cùng `RoleId` nhận đủ 6 hoán vị `D0/D1/D2` × 2 thứ tự `OFF_FIRST/ON_FIRST` cân bằng hoàn hảo (`1/1/.../1`), kể cả khi gọi đồng thời.
  - `BatchC_02`: Thí sinh thường gửi `ExperimentPhase="MAIN"`, `ConditionOrder="D0->D1->D2"`, `ShowExplanations=false` bị server bỏ qua override và gán theo cấu hình server.
  - `BatchC_03`: Cố nhảy cóc nộp task/survey cho condition chưa mở khóa trả `409 Conflict`; gọi `advance-condition` trước khi xong task+survey trả `409 Conflict`; gọi sau khi đủ điều kiện mở đúng condition kế tiếp.
  - `BatchC_04`: `D2` Learning → Freeze (`IsProfileFrozen = true`) → tương tác trong Evaluation Phase vẫn ghi `UserInteractions` nhưng `UserPreferences` không đổi 1 bit; ranking `A3` giữa `D2_OFF` và `D2_ON` giống hệt nhau, chỉ khác `showExplanations` (`false` vs `true`) và `reason` (`null` vs text).
  - `BatchC_05`: Nộp survey xong, `ExperimentSessions.SatisfactionScore` vẫn là `NULL` (KHÔNG bị copy `TrustScore` — DEC-02).
  - Toàn bộ 79 regression tests trước đó vẫn PASS.

---

## 5. ACCEPTANCE CRITERIA (TIÊU CHÍ NGHIỆM THU BATCH C)

1. Server tự động phân bổ cân bằng 6 hoán vị × 2 thứ tự `D2-OFF`/`D2-ON` theo block (`RoleId`, `ExperimentPhase`).
2. Thí sinh không thể tự đổi/bỏ qua condition hay đổi `ExperimentPhase` hay đổi thuật toán khỏi `A3`.
3. `D2` có cổng chuyển `LEARNING → EVALUATION` đóng băng hoàn toàn `UserPreferences`; `D2-OFF` và `D2-ON` trả thứ tự xếp hạng `A3` trùng khớp 100%, chỉ khác hiển thị lời giải thích & P7.1.
4. `SatisfactionScore` hoàn toàn tách biệt (không còn nhận giá trị của `TrustScore`).
5. Migration `002` chạy sạch `Up` và kiểm chứng khả năng `Down` an toàn trên `adaptive_dashboard_test_isolated` (0 đụng live DB).
6. Backend build, Frontend build và 100% automated tests (79 cũ + Batch C mới) PASS, 0 FAIL, 0 SKIPPED.
