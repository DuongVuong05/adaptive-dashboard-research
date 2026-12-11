# PHASE 4.3 – PRE-PILOT TELEMETRY & FREEZE INTEGRITY PATCH PLAN

- **Dự án:** `AdaptiveDashboardResearch`
- **Giai đoạn:** Kế hoạch sửa lỗi tiền-Pilot (được lập sau kiểm toán **PHASE 4.3 – STEP 0**)
- **Ngày soạn thảo:** `2026-12-10` (UTC+7)
- **Trạng thái:** **`PROPOSED PLAN ONLY – CHƯA SỬA CODE, CHƯA MIGRATION, CHƯA DEPLOY, CHƯA BẬT PILOT`**
- **Phạm vi mục tiêu:** Xử lý triệt để **2 lỗ hổng `P0`** (`GAP-P0-04`, `GAP-P0-06`) và **6 lỗ hổng `P1`** (`GAP-P1-01` đến `GAP-P1-06`) ở tầng ứng dụng Backend/Frontend để bảo đảm dữ liệu thu thập từ **Pilot Study (5–8 người tham gia)** sạch, không nhiễm, tách được `D2_OFF` vs `D2_ON` cho **RQ4**, và giữ toàn vẹn hồ sơ đóng băng.

---

## 1. Tóm tắt Các Lỗ hổng Cần Khắc phục Trước Khi Bật `PILOT`

| Batch | GAP IDs | Bản chất lỗi đã xác minh trong STEP 0 (`VERIFIED IN CODE`) | Tác động nếu chưa sửa trước Pilot |
|---|---|---|---|
| **Patch P-A** | `GAP-P0-04`, `GAP-P1-04` | (1) `SubmitFeedback` (`Like`/`Dislike`) và `Accept`/`Reject`/`Undo` không kiểm tra `IsProfileFrozen` trong pha D2 `EVALUATION`; (2) `Preview`/`Accept`/`Reject` không chặn `D0`/`D1` server-side; `SubmitFeedback` chỉ chặn `D0`/`D1` nếu client truyền `dashboardMode` (mà FE không gửi). | Phá vỡ giả định hồ sơ đóng băng giống nhau giữa `D2_OFF` và `D2_ON` (hỏng RQ4); hở kiểm soát `D0`/`D1`. |
| **Patch P-B** | `GAP-P1-01`, `GAP-P1-02` | (1) `RejectRecommendation` để `RecommendationFeedback.SessionId = NULL`; (2) `SubmitFeedback` để `WidgetFeedback.SessionId = NULL` và không chống trùng retry; (3) `Recommendations`, `RecommendationFeedbacks`, `UserInteractions`, `WidgetFeedbacks` thiếu liên kết `DashboardCondition` (`D2_OFF` vs `D2_ON`). | Không thể tách Acceptance/Rejection/Like/Dislike theo phiên, phase, hay giữa `D2_OFF` và `D2_ON` (RQ4). |
| **Patch P-C** | `GAP-P1-03` | `/api/recommendations/{id}/undo` không được Frontend gọi; nút Undo trên UI gọi `/api/dashboard/layout/undo` chỉ đổi `IsActive`, không hoàn tác `Recommendations.Status`, `RecommendationFeedbacks`, hay `ExplicitScore`; ghi đè 1:1 `RecommendationFeedback` làm mất dấu hành động trước. | Người tham gia bấm Undo sau khi Accept vẫn bị tính là `ACCEPTED` và giữ `+1.5` `ExplicitScore` → sai `Acceptance Rate` & `Undo Rate`. |
| **Patch P-D** | `GAP-P1-05`, `GAP-P1-06` | (1) `D2_OFF` vẫn hiển thị `matchPercentage% (S=score)` và `preview.changes[].summary`; (2) Auto `VIEW` (`DASHBOARD_CONTAINER`) & `EXPERIMENT_SURVEY_SUBMIT_P72` thiếu `isMetaAction: true`; (3) `InteractionCount` & M10 không lọc `isMetaAction`; (4) Unpin ghi `CLICK` cộng `+1.0` `ImplicitScore`; (5) `SubmitFeedback` ghi đè `LastInteractedAt`; (6) Preview fallback (`L1133`) tự pin mandatory; (7) `RecommendationAcceptedCount` đếm cả phiên thay vì điều kiện hiện tại. | Nhiễu trực tiếp độ tương phản `D2_OFF`/`D2_ON`, phồng `InteractionCount`/`CLICK`/`VIEW`, sai lệch `ImplicitScore` & `RECENCY_AWARE`. |
| **Patch P-E** | `GAP-P0-06` | `ExperimentsController.GetMetrics` (M10) xuất `ExperimentSession.SusScore`/`NasaTlxScore`/`TrustScore` (khảo sát cuối) và `ExperimentSession.ShowExplanations` (cờ điều kiện cuối) lên mọi dòng `results` CSV; không lọc `ABORTED`/`IN_PROGRESS`/`ADMIN`/demo; `explanationFeedbacks` để lọt `SessionId == null` khi bỏ `?phase=`. | CSV M10 xuất sai điểm khảo sát & cờ giải thích cho từng điều kiện và trộn phiên lỗi/ADMIN/legacy. |

---

## 2. Quyết định Kiến trúc Bắt buộc Trước Khi Code (`Option 1` vs `Option 2` cho `GAP-P1-02`)

Để lưu chính xác `DashboardCondition` (`D0`, `D1`, `D2_OFF`, `D2_ON`) cho hành vi/gợi ý/phản hồi, có **2 phương án** trình người dùng chọn trước khi thực thi:

| Tiêu chí | **Option 1 (Khuyến nghị): Minimal Additive SQL Migration `006`** | **Option 2: Zero-Migration Patch (0 thay đổi schema Live DB)** |
|---|---|---|
| **Thay đổi DB** | Thêm 4 cột **nullable additive** (không `NOT NULL`, không `DROP`, không `ALTER` cột cũ):<br>• `Recommendations."DashboardCondition" varchar(20) NULL`<br>• `RecommendationFeedbacks."DashboardCondition" varchar(20) NULL`<br>• `UserInteractions."DashboardCondition" varchar(20) NULL`<br>• `WidgetFeedbacks."DashboardCondition" varchar(20) NULL`<br>Kèm `006_Phase43_TelemetryCondition_Up.sql` + `_Down.sql` + EF no-op marker + Preflight Block 17. | **Không** có migration SQL. Lưu `dashboardCondition` trong JSON `ContextMetadata` (`Recommendations`) và `Metadata` (`UserInteractions`). |
| **Chất lượng dữ liệu RQ4 (`D2_OFF` vs `D2_ON`)** | **Hoàn hảo 100%:** Truy vấn SQL / Python trực tiếp trên cả 4 bảng (`Recommendations`, `RecommendationFeedbacks`, `UserInteractions`, `WidgetFeedbacks`) mà không cần parse JSON hay suy diễn theo timestamp. | **Hạn chế:** `RecommendationFeedbacks` và `WidgetFeedbacks` **không có cột JSON metadata**, nên vẫn phải suy diễn `D2_OFF` vs `D2_ON` bằng join `Recommendations.ContextMetadata` hoặc đối chiếu mốc thời gian chuyển điều kiện (kém chính xác với `WidgetFeedbacks`). |
| **Khả năng rollback** | **Tương thích ngược 100%** (giống migration `005`): image Backend `pre-pilot-20261210` bỏ qua an toàn các cột nullable mới mà không cần chạy `006_Down`. | **Tương thích ngược 100%**. |
| **Quy trình triển khai** | Diễn tập trên Test DB cô lập (`restore_verify_20261210`) → Backup Live DB → Áp `006_Up` + Preflight → Build & Deploy theo quy trình Phase 4.3C. | Bỏ qua bước migration; chỉ Build & Deploy Backend + Frontend theo quy trình Phase 4.3C. |

---

## 3. Thiết kế Chi tiết Từng Batch (Files, Methods, Line Numbers & Logic)

### Batch P-A: Khóa `IsProfileFrozen` cho Explicit Feedback & Guard `D0`/`D1` Server-Side (`GAP-P0-04`, `GAP-P1-04`)

1. **`backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs`:**
   - Mở rộng `ResolveActiveSessionControlAsync` trả thêm `CurrentCondition` và `IsProfileFrozen` (lấy từ `ExperimentSession` đang `IN_PROGRESS` của user).
   - Tại `PreviewAdaptation` (`L296-404`), `AcceptRecommendation` (`L406-677`), `UndoRecommendationDecision` (`L687-795`), và `RejectRecommendation` (`L797-878`):
     - Nếu non-researcher (`roleCode is not (ADMIN or LEADERSHIP)`) có phiên `IN_PROGRESS` ở điều kiện `D0` hoặc `D1` → trả **`HTTP 409 Conflict`** với thông báo rõ *"Chế độ D0/D1 đã khóa tính năng gợi ý thích ứng trong phiên thực nghiệm"*.
     - Khi gọi `ApplyRecommendationExplicitFeedbackAsync` (`L522`, `L773`, `L777`, `L837`): **chỉ cập nhật `UserPreferences.ExplicitScore` khi `!isProfileFrozen`**. Nếu `isProfileFrozen == true` (pha `D2` `EVALUATION`), vẫn lưu trạng thái `Recommendation.Status`, `RecommendationFeedbacks` và áp dụng bố cục D2 bình thường, nhưng **đóng băng tuyệt đối `UserPreferences`** để bảo toàn tính bất biến hồ sơ giữa `D2_OFF` và `D2_ON`.
2. **`backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs` (`WidgetsController.SubmitFeedback`, `L129-270`):**
   - Bổ sung tra cứu phiên thực nghiệm `IN_PROGRESS` phía server (`ResolveActiveSessionControlAsync` hoặc dùng chung helper từ `ExperimentControlService`) thay vì tin vào `request?.DashboardMode` tùy chọn.
   - Nếu non-researcher đang ở `D0` hoặc `D1` → trả **`HTTP 409 Conflict`** bất kể client có gửi `dashboardMode` hay không.
   - Nếu phiên đang có `IsProfileFrozen == true` → vẫn ghi bản ghi `WidgetFeedbacks` (để đo hành vi Like/Dislike), nhưng **bỏ qua toàn bộ thao tác ghi `UserPreferences`** (`L216-258`) và trả thêm cờ `profileFrozen: true` trong JSON response.

### Batch P-B: Sửa Đứt Liên kết `SessionId` & Bổ sung `DashboardCondition` (`GAP-P1-01`, `GAP-P1-02`)

1. **`backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs`:**
   - Trong `RejectRecommendation` (`L797-878`): gọi `ResolveActiveSessionControlAsync` để lấy `activeSessionId` và `currentCondition`; gán `SessionId = activeSessionId` (và backfill `existing.Feedback.SessionId ??= activeSessionId`) cho `RecommendationFeedback` (giống hệt `AcceptRecommendation` ở `L533,546`).
   - Ghi `DashboardCondition = currentCondition` vào `Recommendations` (tại `RecommendationEngineService.cs:546` khi tạo batch) và vào `RecommendationFeedbacks` (khi Accept/Reject/Undo/Evaluate) — theo Option 1 (cột DB) hoặc Option 2 (`ContextMetadata`).
2. **`backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs` (`SubmitFeedback`, `L202-213`):**
   - Gán `SessionId = activeSessionId` và `DashboardCondition = currentCondition` (Option 1) vào entity `WidgetFeedback`.
   - Chống trùng API retry: nếu tồn tại bản ghi `WidgetFeedback` gần nhất của cùng `(UserId, RoleId, WidgetId, SessionId)` trong cửa sổ 2 giây có cùng `FeedbackType` và `RatingValue` → coi là retry idempotent, trả `200 OK` với bản ghi hiện có (không insert trùng).
3. **`backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs`:**
   - Gán `DashboardCondition = activeSession.CurrentCondition` (Option 1) hoặc bổ sung `dashboardCondition` trong `Metadata` JSON (Option 2) cho mọi `UserInteraction` gắn phiên thực nghiệm.
4. *(Chỉ khi chọn Option 1)* **SQL Migration `006` + EF Snapshot Marker + Preflight Block 17:**
   - Tạo `006_Phase43_TelemetryCondition_Up.sql` & `_Down.sql` (idempotent `ADD COLUMN IF NOT EXISTS`, `CHECK` constraint cho phép `NULL` hoặc `D0|D1|D2|D2_OFF|D2_ON`).
   - Cập nhật `LayoutAndRecommendationEntities.cs`, `BehaviorAndPreferenceEntities.cs`, `ApplicationDbContext.cs`, tạo EF no-op snapshot marker (`dotnet ef migrations has-pending-model-changes` = No changes), mở rộng `000_Preflight_InspectSchemaAndData.sql` (Block 17).

### Batch P-C: Đồng bộ Hai Cơ chế Undo & Bảo toàn Dấu vết Hành động Trước (`GAP-P1-03`)

1. **`backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs` (`UndoLayout`, `L650-751`):**
   - Khi `currentLayout.TriggerSource == "AI_ADAPTATION"`, đọc `sourceRecommendationId` từ `currentLayout.Metadata` (giống `FindActiveAdaptedLayoutForRecommendationAsync`).
   - Nếu tìm thấy `Recommendation` tương ứng đang ở trạng thái `ACCEPTED`:
     - Đưa `Recommendation.Status = PENDING` và `RespondedAt = null`.
     - Chỉ hoàn tác `ExplicitScore` (`-1.5`) nếu `!isProfileFrozen`.
     - Cập nhật `RecommendationFeedback`: đặt `FeedbackAction = "UNDO"`, đồng thời lưu nguyên trạng thái trước đó vào trường ghi chú/JSON an toàn (ví dụ `RejectionReason` giữ nguyên hoặc lưu `Comment` / metadata JSON `{"previousAction":"ACCEPTED","undoneAtUtc":"..."}` nếu chưa có comment) để **không mất dấu hành động trước**.
   - Bổ sung vào JSON trả về của `UndoLayout`: `undoneTriggerSource`, `undoneRecommendationId`, `previousDecisionAction`.
2. **`backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs` (`UndoRecommendationDecision`, `L687-795`):**
   - Áp dụng cùng quy tắc bảo toàn `previousAction` và tôn trọng `!isProfileFrozen` khi hoàn tác `ExplicitScore`.
3. **`frontend/src/context/DashboardContext.tsx` (`undoLayout`, `L630-647`):**
   - Ghi bổ sung `undoneTriggerSource` và `undoneRecommendationId` từ response vào `Metadata` của sự kiện `UNDO_LAYOUT` trong `UserInteractions` (gắn `isMetaAction: true`), và đồng bộ lại state danh sách recommendations trên UI sau khi Undo để nút Accept/Reject phản ánh đúng trạng thái `PENDING`.

### Batch P-D: Làm sạch Tín hiệu `D2_OFF`, Telemetry & Ranking Signals (`GAP-P1-05`, `GAP-P1-06`)

1. **`D2_OFF` Explanation Hygiene (`GAP-P1-05` — phụ thuộc chốt QD-3b của GVHD nếu muốn ẩn `matchPercentage`):**
   - `RecommendationsController.cs:222-226`: khi `showExplanations == false`, đặt `roleScore = null`, `implicitScore = null`, `explicitScore = null`, `matchPercentage = null` (hoặc giữ nguyên tùy QD-3b).
   - `RecommendationsController.cs:365-403, 1238-1286`: khi `showExplanations == false`, thay `changes[].summary` bằng chuỗi trung tính không chứa điểm/thứ hạng thuật toán (ví dụ `"Cập nhật vị trí hiển thị widget trên bố cục"`).
   - `frontend/src/components/widgets/RecommendationCard.tsx:387`: chỉ render badge `matchPercentage% (S=score)` khi `showExplanations !== false && matchPercentage != null`.
2. **Sửa 6 Điểm Nhiễu Telemetry & Ranking (`GAP-P1-06`):**
   - `frontend/src/context/DashboardContext.tsx:551-555`: gắn `isMetaAction: true` cho auto `VIEW` (`DASHBOARD_CONTAINER` on role/mode change).
   - `frontend/src/components/experiments/ExperimentModal.tsx:684-690`: gắn `isMetaAction: true` cho `EXPERIMENT_SURVEY_SUBMIT_P72`.
   - `frontend/src/context/DashboardContext.tsx:649-667`: khi Unpin (`isPinned === false`), gắn `action: 'UNPIN_WIDGET', isMetaAction: true` (hoặc tránh cộng nhầm `+1.0` vào `ImplicitScore` như `CLICK` thường).
   - `backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs:236,256`: **ngừng ghi đè `pref.LastInteractedAt = nowUtc`** trong `WidgetsController.SubmitFeedback` (đồng nhất với sửa lỗi B8 ESC-11, chỉ cập nhật `pref.UpdatedAt = nowUtc`).
   - `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs:1133` & `DashboardContext.tsx:478,519`: đặt `IsPinned = false` ở nhánh fallback tạo baseline D2 (đồng nhất với `DashboardController.GetLayout:385`).
   - `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs:839-849`:
     - `ExperimentResult.InteractionCount`: lọc bỏ `!InteractionsController.IsMetaUiAction(i.Metadata)` và chỉ tính tương tác có `WidgetId != null` trong khoảng `[StartedAt, nowUtc]` của tác vụ.
     - `ExperimentResult.RecommendationAcceptedCount`: lọc thêm theo khung thời gian điều kiện hiện tại (hoặc `DashboardCondition == request.DashboardCondition` theo Option 1) thay vì đếm cộng dồn toàn phiên.
   - `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs:2902-2921`: tách riêng `metaEventsCount` khỏi `interactionStats.totalEvents` / `byActionType` trong M10.

### Batch P-E: Chuẩn hóa M10 Export & Lọc Dữ liệu Sạch (`GAP-P0-06`)

1. **`backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` (`GetMetrics`, `L2648-2981`):**
   - **Sửa lệch cột `results` CSV (`L2693, 2703-2705`) & `surveys` CSV (`L2727`):**
     - Join `ExperimentSurveyResponses` theo khóa kép `(ExperimentSessionId, EvaluatedCondition == r.DashboardCondition)` để lấy đúng `SusScore`, `NasaTlxScore`, `TrustScore` của chính điều kiện đó (trả `null` nếu điều kiện đó chưa có khảo sát, tuyệt đối không copy điểm từ `ExperimentSession`).
     - Tính `showExplanations` cho từng dòng `results` và `surveys` qua `ExperimentControlService.ResolveShowExplanationsForCondition(condition, s.ShowExplanations)` (`D2_OFF → false`, `D2_ON → true`) thay vì đọc cờ hiện tại của `ExperimentSession`.
   - **Bổ sung cột thiết yếu cho `results` CSV:** `SessionStatus`, `AlgorithmVersion`, `D2Stage`, `IsProfileFrozen`, `D2ExplanationOrder`, `InteractionCount`, `RecommendationAcceptedCount`, `StartedAt`, `UserRating` (giữ nguyên toàn bộ 19 cột hiện tại ở đầu hoặc ghi rõ nâng cấp schema M10).
   - **Bổ sung bộ lọc sạch (mặc định an toàn cho nghiên cứu):**
     - Thêm tham số query tùy chọn `includeIncomplete=false`, `includeAborted=false`, `includeAdmin=false` (mặc định lọc: `Status == COMPLETED` cho các bảng tổng hợp nghiên cứu `byCondition`, loại `ADMIN` & `IsDemoAccount == true`; đồng thời trả kèm mục `excludedSessionsSummary` đếm rõ số phiên `ABORTED`, `IN_PROGRESS`, `ADMIN`/demo để đảm bảo minh bạch attrition!).
     - Sửa `explanationFeedbacks` (`L2763-2764`): luôn yêu cầu `f.SessionId != null && sessionIds.Contains(f.SessionId.Value)` ngay cả khi `normPhase == null` (khắc phục lọt dữ liệu ngoài phiên).

---

## 4. Kế hoạch Kiểm thử Bắt buộc (Chỉ trên Test DB Cô lập `:5443`)

Mỗi batch sau khi triển khai phải bổ sung regression tests mới trong `backend/AdaptiveDashboard.Tests/` (ví dụ `Phase43PrePilotTelemetryTests.cs`) chạy **100% trên Test DB cô lập**, tuyệt đối không chạm Live DB:

| Mã Test | Kịch bản xác minh | GAP kiểm chứng |
|---|---|---|
| `PP-01` | `SubmitFeedback` (Like/Dislike) và `Accept`/`Reject`/`Undo` khi `IsProfileFrozen == true` không làm thay đổi `UserPreferences.ExplicitScore` hay `PreferenceScore` | `GAP-P0-04` |
| `PP-02` | `Preview`, `Accept`, `Reject`, và `SubmitFeedback` (không gửi `dashboardMode`) trong điều kiện `D0`/`D1` đều trả `HTTP 409` | `GAP-P1-04` |
| `PP-03` | `RejectRecommendation` và `SubmitFeedback` đều lưu đúng `SessionId` (và `DashboardCondition` theo Option 1); retry `SubmitFeedback` trong 2s không tạo 2 dòng trùng | `GAP-P1-01`, `GAP-P1-02` |
| `PP-04` | `POST /api/dashboard/layout/undo` trên layout `AI_ADAPTATION` đồng bộ đưa `Recommendation.Status = PENDING`, cập nhật `FeedbackAction = UNDO` có giữ dấu `previousAction`, và hoàn tác `ExplicitScore` (chỉ khi `!isProfileFrozen`) | `GAP-P1-03` |
| `PP-05` | Tại `D2_OFF`: `GET /api/recommendations` ẩn `reason` + score/match% (theo QD-3b) và `Preview` trả `changes[].summary` trung tính | `GAP-P1-05` |
| `PP-06` | `SubmitFeedback` không làm đổi `LastInteractedAt`; `ExperimentResult.InteractionCount` loại trừ `isMetaAction` & `DASHBOARD_CONTAINER`; `RecommendationAcceptedCount` tách đúng theo điều kiện | `GAP-P1-06` |
| `PP-07` | M10 `results` CSV gắn đúng `SusScore`/`NasaTlxScore`/`TrustScore` và `ShowExplanations` của từng điều kiện `D0`/`D1`/`D2_OFF`/`D2_ON`; lọc đúng `ABORTED`/`IN_PROGRESS`/`ADMIN`/demo; `explanationFeedbacks` không rò rỉ `SessionId == null` | `GAP-P0-06` |
| `PP-08` | Chạy lại toàn bộ suite `Phase43B*`, `Phase42Wave1Tests`, `Phase42Wave2Tests`, `ExperimentEvaluationP7Tests`, `RecommendationEngineP5Tests`, `dotnet build` (0 error), `npm run build` (0 error) | Không hồi quy |

---

## 5. Lộ trình Triển khai & Rollback (Tái sử dụng Playbook Phase 4.3C — Chỉ Khi Được Phê duyệt)

1. **Giai đoạn Code & Test (không chạm Live):** Thực hiện Batch `P-A` → `P-E`, chạy full test trên Test DB cô lập, xác minh `dotnet ef migrations has-pending-model-changes` = `No changes`.
2. **Nếu chọn Option 1 (Migration `006`):** Diễn tập `006_Up` + Preflight Block 17 trên bản sao Live `restore_verify_20261210` (`:5443`) → Tạo backup Live DB mới (`live_db_pre_006_*.dump` + SHA-256) → Áp `006_Up` + Preflight trên Live DB (dừng chờ duyệt từng bước).
3. **Build & Deploy có kiểm soát:** Tag backup rollback mới (ví dụ `:pre-pilot-patch-202612xx`, vẫn giữ nguyên `:pre-pilot-20261210`) → Kiểm tra ổ `C:\` $\ge 15\text{ GB}$ → Build Backend & Frontend mới → Deploy tuần tự Backend rồi Frontend (`--no-build --no-deps`, giữ `ActivePhase = MAIN`) → Chạy Zero-Write Smoke Test (tương tự STEP 6A).
4. **Rollback Plan:** Trỏ lại `:latest` về tag backup trước patch và `docker compose up -d --no-build --no-deps <service>` — **không bao giờ tự chạy `006_Down`**.

---

## 6. Điểm Dừng Phê duyệt (STOP GATE)

Kế hoạch này là **tài liệu thiết kế hoàn chỉnh** — chưa sửa bất kỳ file code, SQL, config, hay container nào. Để tiến hành, người dùng cần xác nhận rõ:
1. Có phê duyệt triển khai **Pre-Pilot Patch** trước khi mở Pilot hay không?
2. Nếu phê duyệt: chọn **Option 1 (Additive Migration `006` — khuyến nghị)** hay **Option 2 (Zero-Migration)**?
3. Với `GAP-P1-05` (`D2_OFF` score/match%): áp dụng **ẩn luôn trên `D2_OFF`** (khuyến nghị) hay chờ GVHD ký QD-3b trước?
