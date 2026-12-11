# PHASE 4.3A – RESEARCH ALGORITHM & EXPERIMENT IMPLEMENTATION AUDIT (READ-ONLY)

**Dự án:** Adaptive Dashboard Research  
**Đề tài:** Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng  
**Giai đoạn:** Phase 4.3A — Kiểm toán READ-ONLY chuẩn bị hoàn thiện logic nghiên cứu thực nghiệm D0/D1/D2  
**Ngày:** 2026-12-09 (UTC+7)  
**Cơ sở đối chiếu định nghĩa:** `docs/PHASE-3.7-EXPERIMENT-PROTOCOL-PROPOSAL.md`, `docs/PHASE-3.5-GVHD-FINAL-DECISION-REQUEST.md`, `docs/phase-3.8/PHASE-3.8A-IMPLEMENTATION-PLAN.md`, `docs/research/phase-4.2-wave2-preparation/*` (BATCH-C/D/E, CORRECT-ANSWER-VALIDATION-DESIGN, DEC-03-TASK-SPECIFICATION)  
**Cơ sở trạng thái:** Báo cáo Phase 4.0/4.1/4.2 (audit + Wave 1/2 implementation) + khảo sát trực tiếp toàn bộ source liên quan (backend/frontend) + xác minh độc lập 8 khẳng định trọng yếu.  
**Chế độ:** READ-ONLY tuyệt đối — 0 sửa source, 0 sửa frontend, 0 migration, 0 kết nối live DB, 0 thay đổi `.env`, 0 commit/push, không SASRec, không đổi công thức A3, không đổi 15 widgets, không thêm thư viện frontend.

---

## 1. TÓM TẮT ĐIỀU HÀNH

Sau Wave 1 (79/79 test) và Wave 2 (89/89 test) của Phase 4.2, **phần lớn hạ tầng thực nghiệm đã được triển khai và kiểm thử** trên isolated DB: 12 block Latin Square server-side, CorrectAnswer + chấm điểm phía server, khóa nộp lại 409, session linkage (migration 004), D2 two-phase (LEARNING→freeze→EVALUATION), D2-OFF/ON là biến độc lập ở tầng API. Kiểm toán này phát hiện **12 khoảng trống còn lại** (mục 4) và **8 mâu thuẫn/hiểu nhầm** (mục 5), trong đó **4 lỗ hổng HIGH ảnh hưởng trực tiếp tính hợp lệ khoa học**:

1. **ESC-01 (HIGH):** Participant có thể tự đổi D0/D1/D2 từ Header/Sidebar trong phiên controlled (`Header.tsx:183-186`, `Sidebar.tsx:69-71`) — phá counterbalancing.
2. **ESC-02 (HIGH):** Preview/Accept không khóa thuật toán theo phiên (`RecommendationsController.cs:268-275,391-405`) — participant có thể accept bằng POPULARITY khi feed bị khóa A3.
3. **ESC-03 (HIGH):** `RecommendationFeedbacksController` trả `explanationText` không kiểm tra `ShowExplanations` (`:214,259`) — phá biến độc lập D2-OFF (đọc được reason qua API khác).
4. **ESC-04 (HIGH):** D2 Learning Phase không có UI/đếm thời gian ở frontend; backend `FreezeD2Profile` không kiểm tra pre-condition (có thể freeze khi chưa ở D2/LEARNING — `ExperimentsController.cs:1796-1806`).

Các khoảng trống MEDIUM/LOW còn lại liên quan idempotency layout, linkage session cho preview, metrics client-trusted dư thừa, và tín hiệu POPULARITY bị nhiễu. Chi tiết từng nhóm A–G ở mục 3.

---

## 2. ĐỊNH NGHĨA NGHIÊN CỨU (nguyên văn, KHÔNG thay đổi)

| Mã | Định nghĩa (trích) | Nguồn |
| :--- | :--- | :--- |
| D0 | "Fixed Dashboard — bố cục cố định theo `Widget.Code ASC`, khóa kéo-thả, ẩn RecommendationCard" | `PHASE-3.7-EXPERIMENT-PROTOCOL-PROPOSAL.md:13` |
| D1 | "Role-aware — `RolePriorityOrder ASC`" (không thích ứng) | cùng dòng 13 |
| D2 | "Role-aware Hybrid Weighted Ranking `A3 = 0.4R+0.4I+0.2E` + Recency-aware Decay half-life 7 ngày" | `PHASE-3.5-GVHD-FINAL-DECISION-REQUEST.md:108` |
| Learning Phase | "3–5 phút làm quen, KHÔNG tính vào TaskCompletionTime đánh giá; hành vi Pha 2A gắn nhãn tách biệt" | `PHASE-3.7-...:21-33` |
| Freeze | "khóa UserPreferences profile trước khi đánh giá; Evaluation Phase vẫn log UserInteractions nhưng KHÔNG cập nhật UserPreferences" | `PHASE-3.8A-IMPLEMENTATION-PLAN.md:133-141` |
| Latin Square | "6 hoán vị đầy đủ × 2 thứ tự ON/OFF = 12 block cân bằng, phân bổ theo (RoleId, ExperimentPhase), server-side, khóa chọn tay" | `BATCH-C-IMPLEMENTATION-PLAN.md:13-22` |
| D2-OFF vs D2-ON | "cùng hồ sơ, cùng ranking A3, cùng dữ liệu — chỉ khác duy nhất phần hiển thị lời giải thích" | `BATCH-C-IMPLEMENTATION-PLAN.md:28` |
| CorrectAnswer | "Backend tự tính IsSuccessful từ SubmittedAnswer vs CorrectAnswer; client không thể giả mạo" | `PHASE-3.8A-IMPLEMENTATION-PLAN.md:97-111` |
| Interaction Tracking | gắn `ExperimentSessionId`, `ExperimentTaskId`, `EvaluatedCondition`, `AlgorithmVersion`, timestamp, WidgetId, ActionType | `BATCH-E-IMPLEMENTATION-PLAN.md` |

---

## 3. KẾT QUẢ KIỂM TOÁN THEO 7 NHÓM

### A. D0/D1/D2 SEPARATION — **ĐÃ TRIỂN KHAI (còn 2 lỗ hổng)**

| Hạng mục | Trạng thái | Bằng chứng |
| :--- | :--- | :--- |
| Dashboard mode server-authoritative | ✅ | `DashboardContext.tsx:356-359` (layoutDto.mode) |
| D0/D1 bất biến (locked, không lưu DB) | ✅ | `DashboardController.cs:304-336` (D0), `:339-371` (D1, `isLocked=true`) |
| RecommendationCard chỉ D2 | ✅ | `DashboardGrid.tsx:881-893`; guard fetch `RecommendationCard.tsx:74-79` |
| Chỉnh sửa layout / pin / hide chỉ D2 | ✅ | `DashboardGrid.tsx:70`; `DashboardContext.tsx:523-525,579-581,599-620` |
| LIKE/DISLIKE chỉ D2 (cả BE lẫn FE) | ✅ | `DashboardGrid.tsx:767-818`; `DashboardContext.tsx:723-738`; `PreferencesController` chặn D0/D1 (Wave1 Batch A) |
| Save/Undo chỉ D2 | ✅ | `DashboardController.cs:496-504,647-748` |
| Preview→Accept→Save→Undo pipeline | ✅ | `RecommendationsController.cs:260-357` (preview, in-RAM), `:359-571` (accept tạo layout `AI_ADAPTATION`), `DashboardController.cs:600-630` (save `USER_MANUAL`), `:647-748` (undo layout) |
| **LỖ HỔNG A-1:** Header/Sidebar đổi mode không gate phiên | ⚠️ | `Header.tsx:183-186`, `Sidebar.tsx:69-71` gọi `setDashboardMode` tự do; chỉ modal có gate (`ExperimentModal.tsx:442-444,924-931`) |
| **LỖ HỔNG A-2:** `dashboardCondition` gửi lên = `selectedCondition` (modal state) không phải mode thực tế đang hiển thị | ⚠️ | `ExperimentModal.tsx:582,624`; đối chiếu `DashboardContext.tsx:99` (default `'D1'` ngoài session) |

### B. ALGORITHM (A0–A3, POPULARITY, RECENCY_AWARE) — **ĐÃ TRIỂN KHAI, CÔNG THỨC ĐÚNG**

| Hạng mục | Trạng thái | Bằng chứng |
| :--- | :--- | :--- |
| Hệ số A3 `0.4R+0.4I+0.2E` | ✅ ĐÚNG | `RecommendationEngineService.cs:53-55` (hằng số), `:262` (công thức) |
| A0=`R`; A1=`0.5R+0.5I`; A2=`0.5R+0.5E` | ✅ | `Engine:217,224,233` |
| POPULARITY `0.7pop+0.3R`; RECENCY `0.4R+0.4(I·decay)+0.2E` half-life 7 ngày | ✅ | `Engine:203-204,251,56` |
| Chuẩn hóa I `clamp(raw/10,0,1)`; E thiếu → `0.5` | ✅ | `Engine:145-158` |
| Canonical naming; alias SASRec đã chết (400) | ✅ | `Engine:65-137`; `DomainConstants.cs:122-136` |
| Trọng số implicit giữ nguyên nghiên cứu | ✅ | `InteractionsController.cs:837-848` (VIEW +0.1, CLICK +1.0, FILTER +2.0, PIN +3.0, MOVE +1.0, HIDE -2.0; thêm SEARCH +1.5, RESIZE +1.0 — xem mâu thuẫn M-5) |
| LIKE/DISLIKE không vào implicit; meta-UI không vào implicit | ✅ | `InteractionsController.cs:821-833` |
| Decay bug B-20 đã sửa (`decayFactor=1.0` khi null) | ✅ | `Engine:242-249` |
| Explanation KHÔNG ảnh hưởng ranking (tính sau finalScore, không tham gia sort) | ✅ | `Engine:264-291` |
| **LỖ HỔNG B-1:** POPULARITY đếm cả meta-UI/LIKE/DISLIKE (mọi interaction có widgetId) | ⚠️ | `Engine:460-465` vs `AdaptiveDashboardDomainService.cs:150-176` |
| **LỖ HỔNG B-2:** Accept/Reject cập nhật `LastInteractedAt` → RECENCY_AWARE coi widget bị reject là "tương tác gần đây" | ⚠️ | `RecommendationsController.cs:676,693` |
| **LỖ HỔNG B-3:** D2 baseline ghim mandatory (`pinMandatory:true`) khác D0/D1 → ranking không đẩy mandatory lên đầu dù điểm cao | ⚠️ | `DashboardController.cs:380-410` vs `:304-341` |
| Ghi chú: `MatchPercentage` clamp 50..99 (`Engine:297`) — chờ chốt GVHD (FIND-A-03) | 📌 | — |

### C. EXPERIMENT ASSIGNMENT — **ĐÃ TRIỂN KHAI (server-side)**

| Hạng mục | Trạng thái | Bằng chứng |
| :--- | :--- | :--- |
| 12 balanced block (6 hoán vị × 2 thứ tự ON/OFF) | ✅ | `ExperimentControlService.cs:29-45` (đã xác minh trực tiếp) |
| Server assign theo (RoleId, Phase), `pg_advisory_xact_lock` chống race, chọn block ít dùng | ✅ | `ExperimentControlService.cs:151-204` |
| EnforceControlledProtocol mặc định true; coordinator override riêng | ✅ | `ExperimentsController.cs:34-35,289-351` |
| ConditionSequenceIndex server-side (1-based theo ConditionOrder) | ✅ | `ExperimentsController.cs:1278-1319`; `ExperimentControlService.cs:82-124` |
| AdvanceCondition tuần tự, chặn nhảy cóc, tự sync ShowExplanations | ✅ | `ExperimentsController.cs:1833-1928` |
| Session lifecycle: FOR UPDATE serialize, auto-COMPLETED, idempotent | ✅ | `ExperimentsController.cs:1372-1386,842-847,1993-2010` |
| Chống duplicate result: unique `(SessionId, TaskId, DashboardCondition)` + 409 + bắt race 23505 | ✅ | `ApplicationDbContext.cs:654`; `ExperimentsController.cs:693-703,539-548,857-866` |
| **LỖ HỔNG C-1:** Freeze không pre-condition (chỉ chặn ABORTED — freeze được khi đang ở D0/D1) | ⚠️ | `ExperimentsController.cs:1796-1806` (đã xác minh trực tiếp) |
| **LỖ HỔNG C-2:** StartTask chỉ validate `DashboardCondition ∈ ConditionOrder`, không bắt bằng `session.CurrentCondition` (tạo dòng result "nhảy cóc" dù advance bị chặn) | ⚠️ | `ExperimentsController.cs:528-532` |
| **LỖ HỔNG C-3:** Message conflict nói "3 điều kiện" trong khi phiên 4 điều kiện | ⚠️ (text) | `ExperimentsController.cs:2018` |

### D. TASK VALIDATION — **ĐÃ TRIỂN KHAI (server-side grading)**

| Hạng mục | Trạng thái | Bằng chứng |
| :--- | :--- | :--- |
| 12 task 4/4/4 đủ, mỗi task có CorrectAnswer (fallback) | ✅ | `AcademicP2Seeder.cs:1089-1364` (LEA-T1..T4, T1..T4, STU-T1..T4) |
| CorrectAnswer/EvaluatorKey/Tolerance KHÔNG trả về client | ✅ | `ExperimentAnswerValidationService.cs:50-69`; `ExperimentsController.cs:434-478` |
| 4 kiểu chấm + 12 dynamic RBAC evaluator + M1 variants theo condition | ✅ | `ExperimentAnswerValidationService.cs:198-247,311-627,89-116` |
| Chống giả mạo IsSuccessful: enforce khi controlled hoặc có đáp án | ✅ | `ExperimentsController.cs:721-760` (đã xác minh trực tiếp; fallback client chỉ khi task loại NONE) |
| Chống sửa sau submit: 409 + unique index + snapshot không lộ | ✅ | `ExperimentsController.cs:693-703,868-885` |
| StartedAt server-side; duration ưu tiên server | ✅ | `ExperimentsController.cs:550-574,705-719` |
| **LỖ HỔNG D-1:** `DurationMs` fallback về client khi bỏ qua StartTask; `ClickCount`/`IsCompleted`/`UserRating` luôn client | ⚠️ | `ExperimentsController.cs:713-719,784-792,802-816` |
| **LỖ HỔNG D-2:** `InteractionCount` gán = `ClickCount` client, không đếm từ `UserInteractions` thật | ⚠️ | `ExperimentsController.cs:790,808` |

### E. INTERACTION TRACKING — **ĐÃ TRIỂN KHAI (còn 3 khoảng trống)**

| Hạng mục | Trạng thái | Bằng chứng |
| :--- | :--- | :--- |
| `ExperimentSessionId`/`ExperimentTaskId` trên UserInteractions; session trên Recommendations (FK SetNull, migration 004) | ✅ | `ApplicationDbContext.cs:232-259,418-440`; entities `BehaviorAndPreferenceEntities.cs:21-22`, `LayoutAndRecommendationEntities.cs:64` |
| Server tự điền session active theo ParticipantCode (không tin client) | ✅ | `InteractionsController.cs:184,277,773-796` |
| `ExperimentTaskId` client validate theo role rồi mới ghi | ✅ | `InteractionsController.cs:798-810` |
| Partial unique index `(UserId, SessionId, ClientSequence)` chống race trùng | ✅ | `ApplicationDbContext.cs:251-259` |
| Recommendations feed gắn session + khóa A3 | ✅ | `RecommendationsController.cs:143-166`; `Engine:517` |
| Timestamp (OccurredAt/ReceivedAt), WidgetId, ActionType, AlgorithmVersion (ModelVersion trên Recommendations) | ✅ | `BehaviorAndPreferenceEntities.cs:17-30`; `LayoutAndRecommendationEntities.cs:67-68` |
| **LỖ HỔNG E-1:** Preview/adapt KHÔNG truyền session (batch mới trong phiên có `ExperimentSessionId=null`) | ⚠️ | `RecommendationsController.cs:727-732` (đã xác minh trực tiếp) |
| **LỖ HỔNG E-2:** Tái dùng batch PENDING cũ không backfill session | ⚠️ | `Engine:368-435` |
| **LỖ HỔNG E-3:** `RecommendationFeedbacks.SessionId` chỉ `??=` khi null (nếu feedback đã tồn tại với session null thì giữ null) | ⚠️ | `RecommendationFeedbacksController.cs:177,193` |

### F. EXPLANATION (D2-OFF vs D2-ON) — **BIẾN ĐỘC LẬP (còn 1 lỗ hổng HIGH)**

| Hạng mục | Trạng thái | Bằng chứng |
| :--- | :--- | :--- |
| OFF: API trả `reason=null`, ranking/score giữ nguyên 100% | ✅ | `RecommendationsController.cs:195,241` (đã xác minh trực tiếp); test `BatchC_02` cùng thứ tự & điểm |
| P7.1 đánh giá explanation bị chặn 409 khi OFF | ✅ | `RecommendationFeedbacksController.cs:109-116,137-144` |
| `ShowExplanations` tự sync theo `D2_OFF`/`D2_ON` khi advance | ✅ | `ExperimentControlService.cs:64-73`; `ExperimentsController.cs:1907` |
| **LỖ HỔNG F-1 (HIGH):** `GET /api/recommendation-feedbacks` (lịch sử) và `GET /me` trả `explanationText` **không kiểm tra** `ShowExplanations` | ⚠️ | `RecommendationFeedbacksController.cs:214,259` (đã xác minh trực tiếp) — participant ở D2_OFF vẫn đọc được reason của mọi recommendation cũ qua API này |
| Ghi chú: DB vẫn lưu reason trong mọi trường hợp (đúng thiết kế lưu trữ) | 📌 | `Engine:522` |

### G. DATA INTEGRITY — **ĐÃ TRIỂN KHAI (migration 001–004 đã áp live DB ngày 2026-12-09 theo phê duyệt ROT-01)**

| Hạng mục | Trạng thái | Bằng chứng |
| :--- | :--- | :--- |
| Migration 001–004 (additive, idempotent, `_Down` kèm theo) | ✅ | `Data/SqlMigrations/` (001 GroupA, 002 ExperimentControl, 003 TaskValidation, 004 SessionLinkage); đã chạy trên test DB (Wave 2) và **live DB** (ROT-01, có 2 backup) |
| Unique indexes: survey `(SessionId, EvaluatedCondition)`; result `(SessionId, TaskId, DashboardCondition)`; partial unique interactions | ✅ | `ApplicationDbContext.cs:583-585,654,251-259` |
| FKs: Session→ParticipantCode (de-identified, không cột UserId), Task→Role, Interaction/Recommendation→Session (SetNull) | ✅ | `ApplicationDbContext.cs:492-562,232-259,437-440` |
| EF entities khớp schema; check constraints đầy đủ | ✅ | `Entities/ExperimentEntities.cs`, `ApplicationDbContext.cs:564-665` |
| **LỖ HỔNG G-1:** `GetMetrics` chỉ lọc `?phase=` cho recommendationStats/interactionStats khi `normPhase != null` → không lọc = trộn dữ liệu ngoài thực nghiệm | ⚠️ | `ExperimentsController.cs:2625-2663` |
| **LỖ HỔNG G-2:** Dữ liệu lịch sử trước migration 004 có `ExperimentSessionId=NULL` — không xuất hiện khi lọc phase (có chủ ý, cần ghi nhận) | 📌 | Wave2 report:164 |
| **LỖ HỔNG G-3:** Live DB đã migrate 001–004 (2026-12-09, ROT-01) — đây là bản ghi mới sau Wave 2, chưa có trong báo cáo Wave 2 (Wave2 report:165 ghi "chưa migrate") | 📌 | `PHASE-4.2-ROT01-EXECUTION-REPORT.md` mục 6 |
| **LỖ HỔNG G-4 (phát hiện bổ sung):** EF model snapshot lỗi thời — `ApplicationDbContextModelSnapshot.cs` KHÔNG chứa `ExperimentSessionId`/`ExperimentTaskId` của `UserInteractions` (`:978-1050`) và `Recommendations` (`:822-867`), dù `OnModelCreating` có cấu hình (`ApplicationDbContext.cs:232-259,418-440`). Migration EF duy nhất (`20261123144734_InitialAdaptiveDashboardSchema.cs`) cũng không tạo 2 cột này. Hệ quả: môi trường mới dựng bằng `context.Database.Migrate()` (đường `--migrate-and-seed` trong `Program.cs:244-248`) sẽ **thiếu cột** — migrate không báo lỗi, chỉ vỡ lúc runtime (đúng kiểu crash `AnswerOptionsJson does not exist` đã gặp ở ROT-01). Production hiện tại phụ thuộc hoàn toàn vào chạy tay SQL 001–004 ("NEVER auto-run on app startup" — `004_..._Up.sql:5`) | ⚠️ | `ApplicationDbContextModelSnapshot.cs`, `20261123144734_InitialAdaptiveDashboardSchema.cs` |
| **G-4 mở rộng (audit chuyên sâu):** drift thực tế là **17 nhóm object** (không chỉ 2 cột linkage): toàn bộ bảng `ExperimentSurveyResponses`/`TeachingSchedules`/`Notifications`/`LoginOtpChallenges`/`AccountInvitations`/`PasswordResetTokens`, cột `AccountStatus/IsDemoAccount` (login bị chặn toàn bộ nếu thiếu), D2/freeze/TaskValidation… Snapshot cũng làm `dotnet ef migrations add` tương lai trở thành bom chậm; `Program.cs:296-298` nuốt exception MigrateAsync. Chi tiết 3 tầng + kịch bản + 7 test thiếu: xem **`PHASE-4.3A1-MIGRATION-AND-TEST-CONSISTENCY-AUDIT.md`** | ⚠️ CRITICAL | báo cáo phụ trợ 4.3A.1 |

---

## 4. DANH SÁCH KHOẢNG TRỐNG CÒN LẠI (đã xếp hạng)

| Mã | Mức | Khoảng trống | Vị trí |
| :--- | :---: | :--- | :--- |
| **ESC-01** | HIGH | Đổi mode D0/D1/D2 tự do ngoài modal trong phiên controlled | `Header.tsx:183-186`, `Sidebar.tsx:69-71`, `DashboardContext.tsx:95-99` |
| **ESC-02** | HIGH | Preview/Accept không khóa thuật toán theo phiên (feed bị khóa A3) | `RecommendationsController.cs:268-275,391-405` |
| **ESC-03** | HIGH | `explanationText` lộ qua feedback API khi D2_OFF | `RecommendationFeedbacksController.cs:214,259` |
| **ESC-04** | HIGH | Learning Phase thiếu UI/timer frontend; freeze không pre-condition | `ExperimentModal.tsx` (grep `learning`=0), `ExperimentsController.cs:1796-1806` |
| ESC-05 | MEDIUM | Preview/adapt + reuse batch không gắn ExperimentSessionId | `RecommendationsController.cs:727-732`, `Engine:368-435` |
| ESC-06 | MEDIUM | Accept không idempotent về layout (mỗi accept = 1 version mới, deactivate hết active D2) | `RecommendationsController.cs:504-540` |
| ESC-07 | MEDIUM | Metrics client-trusted dư: DurationMs fallback, ClickCount, InteractionCount=ClickCount, IsCompleted | `ExperimentsController.cs:713-719,784-816` |
| ESC-08 | MEDIUM | POPULARITY nhiễm meta-UI/LIKE/DISLIKE; reject vẫn cập nhật LastInteractedAt | `Engine:460-465`, `RecommendationsController.cs:676,693` |
| ESC-09 | MEDIUM | GetMetrics không lọc phase khi thiếu param | `ExperimentsController.cs:2625-2663` |
| ESC-10 | LOW | StartTask không bắt bằng CurrentCondition; message "3 điều kiện" sai; activeExperimentTaskId không clear khi cancel task | `ExperimentsController.cs:528-532,2018`, `ExperimentModal.tsx:1301-1317` |
| ESC-11 | LOW | D2 baseline pin mandatory khác D0/D1 (semantics ranking) | `DashboardController.cs:380-410` |
| ESC-12 | LOW | Hằng `RecommendationFeedbackActions.Undo` chết; reject sau accept không hoàn tác layout (B-12) | `DomainConstants.cs:154`, `RecommendationsController.cs:573-654` |
| ESC-13 | HIGH | EF snapshot lỗi thời so với schema 001–004 → DB mới dựng bằng `Migrate()` thiếu cột, vỡ runtime âm thầm (xem G-4) | `ApplicationDbContextModelSnapshot.cs`, `Program.cs:244-248` |
| ESC-14 | HIGH | `SubmitResult` không kiểm tra `task.RoleId == effectiveRoleId` (StartTask có check `:523-525`, SubmitResult chỉ check `task == null` `:641-645`) → nộp được task vai trò khác | `ExperimentsController.cs:641-645` (đã xác minh trực tiếp) |
| ESC-15 | MEDIUM | `StartSession` không có quy tắc chống nhiều session `IN_PROGRESS` đồng thời của cùng participant (làm nhiễu đếm cân bằng block + linkage "latest wins") — cần người dùng chốt quy tắc (chặn tạo mới / auto-abort cũ) | `ExperimentsController.cs:263-329` (đã xác minh trực tiếp) |
| ESC-16 | MEDIUM | Backend không guard `/api/recommendations` theo condition: participant ở D0/D1 vẫn gọi được engine (frontend chỉ ẩn card) — cần chốt: guard backend hay chấp nhận frontend-only | `RecommendationsController.cs:124-198` (đã xác minh trực tiếp) |

**Ngoài phạm vi code (khoa học/vận hành):**
- Python offline evaluation (NDCG@K/Precision@K/MRR@K) + thống kê suy luận — cần nhãn relevance độc lập (chờ GVHD phương pháp).
- Batch G (Browser E2E Chrome + Excel CSV) chưa chạy — chờ nghiệm thu Wave 2.
- 8 lớp test legacy chưa chạy (phụ thuộc demo accounts đã vô hiệu).
- `MatchPercentage` clamp 50..99 — chờ chốt GVHD.
- Ghi chú trạng thái bảo mật hiện hành (đã xác minh ROT-01): `.env` đã bật `SECURITY_ENFORCE_HTTPS=true` + `SECURITY_ENABLE_HSTS=true` (appsettings chỉ là mặc định `false` cho local); TLS proxy chạy; JWT/POSTGRES đã xoay.

---

## 5. MÂU THUẪN GIỮA YÊU CẦU & IMPLEMENTATION

| Mã | Mâu thuẫn | Giải thích |
| :--- | :--- | :--- |
| M-1 | DEC-04 yêu cầu "khóa chọn tay" nhưng Header/Sidebar vẫn đổi mode tự do | Chỉ modal bị khóa; 2 điểm UI còn lại chưa gate (ESC-01) |
| M-2 | Yêu cầu "D2-OFF và D2-ON chỉ khác phần hiển thị explanation" nhưng explanation vẫn đọc được qua `GET /api/recommendation-feedbacks` | ESC-03 |
| M-3 | Yêu cầu "Evaluation Phase không đổi profile/đề xuất" nhưng participant vẫn preview/accept với thuật toán khác A3 trong phiên | ESC-02 |
| M-4 | Đề cương trọng số implicit chỉ liệt kê VIEW/CLICK/FILTER/PIN/MOVE/HIDE; code có thêm SEARCH +1.5 và RESIZE +1.0 (comment `InteractionsController.cs:835-836` cũng thiếu 2 trọng số này) | Cần GVHD chốt + document (đã ghi từ Phase 4.0) |
| M-5 | `BATCH-C-IMPLEMENTATION-PLAN.md:28` yêu cầu freeze "khi bước vào D2 đầu tiên bắt đầu LEARNING" nhưng backend cho phép freeze bất kỳ lúc nào (kể cả D0/D1) | ESC-04 |
| M-6 | Wave2 report:165 ghi "live DB chưa migrate" — thực tế live DB đã được migrate 001–004 trong ROT-01 (2026-12-09) | Báo cáo lịch sử cũ hơn thực tế; không sửa báo cáo cũ, chỉ ghi nhận ở đây |
| M-7 | `ExperimentModal.tsx:582` gửi `dashboardCondition = selectedCondition` (state modal) — không phải mode thực tế đang hiển thị trên dashboard | Rủi ro dữ liệu điều kiện sai (ESC-01 liên quan) |
| M-8 | DEC-03 yêu cầu "100% lượt nộp do Backend tự tính IsSuccessful" — vẫn còn nhánh fallback client cho task loại NONE (`ExperimentsController.cs:760-765`) | 12/12 task hiện tại đều có đáp án nên không phát sinh thực tế; ghi nhận để không tái sử dụng task NONE |

---

## 6. KẾT LUẬN

- **Hạ tầng thực nghiệm đạt ~90% thiết kế:** assignment, validation, linkage, freeze, explanation isolation đều có code + test thực chạy (Wave 1+2, 89/89 trên isolated DB; live DB đã migrate 001–004 có backup).
- **Chưa thể mở Pilot/Main** khi 4 lỗ hổng HIGH (ESC-01→04) chưa xử lý — chúng phá counterbalancing, biến độc lập D2-OFF và tính nhất quán điều kiện.
- Kiểm toán này KHÔNG sửa gì; kế hoạch triển khai chi tiết từng Batch tại `PHASE-4.3B-IMPLEMENTATION-PLAN.md`.
- Chế độ READ-ONLY được tuân thủ tuyệt đối: 0 thay đổi source/DB/.env/Git trong quá trình kiểm toán.
