# PHASE 4.3B – IMPLEMENTATION PLAN: HOÀN THIỆN LOGIC NGHIÊN CỨU THỰC NGHIỆM D0/D1/D2

**Dự án:** Adaptive Dashboard Research  
**Giai đoạn:** Phase 4.3B — Kế hoạch triển khai (chưa thực hiện)  
**Ngày:** 2026-12-09 (UTC+7)  
**Cơ sở:** `PHASE-4.3A-READ-ONLY-AUDIT.md` (12 khoảng trống ESC-01..12 + mâu thuẫn M-1..M-8).  
**Nguyên tắc chung cho mọi Batch:** không đổi định nghĩa nghiên cứu, không đổi công thức A3, không đổi 15 widgets, không thêm thư viện frontend, không SASRec, test 100% trên isolated DB (`adaptive_dashboard_test_isolated` @ 127.0.0.1:5443), không chạm live DB khi chưa phê duyệt, không commit/push.

---

## SƠ ĐỒ PHỤ THUỘC

```
B3 (khóa thuật toán) ─┐
B4 (chặn lộ explanation)─┤
B5 (session linkage) ──┤
B1 (khóa đổi mode) ────┼──► B7 (metrics server-side) ─┐
B6 (accept idempotent) ┤                              ├─► B11 (E2E nghiệm thu)
B2 (Learning Phase) ───┘                              │
B8 (tín hiệu ranking sạch) ────────────────────────────┤
B9 (data integrity nhỏ) ───────────────────────────────┘
B12 (EF snapshot + guard migrate) — độc lập, P0
B10 (Python offline evaluation) — song song, chờ GVHD chốt phương pháp nhãn
```

**Thứ tự đề xuất:** B3 → B4 → B5 → B1 → B6 → B7 → B2 → B8 → B9 → B10 → B11. (B2 phụ thuộc B1; B7 phụ thuộc B5; B11 chạy cuối.)

---

## BATCH 4.3-B1 — Khóa điều hướng chế độ trong phiên controlled (ESC-01, ESC-10 phần mode, M-7)

- **Mục tiêu:** Participant trong phiên controlled không thể tự đổi D0/D1/D2 ngoài tiến trình server gán; điều kiện hiển thị luôn khớp `session.CurrentCondition`; StartTask không tin `DashboardCondition` client.
- **File & method:**
  - `frontend/src/components/layout/Header.tsx:181-186`, `frontend/src/components/layout/Sidebar.tsx:69-71` — gate `setDashboardMode` khi `hasActiveExperimentSession && controlledProtocolActive`: chỉ cho phép chuyển sang điều kiện hiện hành của session (đọc từ `MySurveyStatus.currentCondition`); UI hiển thị thông báo "chế độ do thực nghiệm kiểm soát".
  - `frontend/src/context/DashboardContext.tsx:95-99` — thêm wrapper `requestDashboardMode` kiểm tra session trước khi set; default mode ngoài session giữ `'D1'`.
  - `frontend/src/components/modals/ExperimentModal.tsx:582,624` — gửi `dashboardCondition` lấy từ mode thực tế (đồng bộ qua context) thay vì `selectedCondition`.
  - `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs:528-532` (StartTask) — bỏ tin client: `DashboardCondition = session.CurrentCondition` (khi controlled), client gửi khác → 409.
- **Phương án sửa:** gate UI tại context (1 điểm) + ép server tại StartTask; giữ ngoại lệ cho `LEADERSHIP`/coordinator (override có chủ đích).
- **Database impact:** Không. **Migration:** Không.
- **Test cases:** (1) integration: session D1, participant POST StartTask với `dashboardCondition=D2` → 409/ép D1; (2) unit context (nếu có test FE) hoặc E2E Batch G: bấm Header đổi mode trong phiên → bị chặn; (3) coordinator vẫn override được.
- **Acceptance:** Không còn đường đổi mode ngoài modal trong phiên controlled; StartTask luôn ghi đúng CurrentCondition.
- **Risk:** Vỡ luồng coordinator → giữ ngoại lệ; vỡ session legacy 3-condition (không có D2_OFF/ON) → chỉ áp gate khi `EnforceControlledProtocol=true`.

## BATCH 4.3-B2 — D2 Learning Phase hoàn chỉnh (ESC-04, M-5)

- **Mục tiêu:** D2 bắt buộc trải qua LEARNING (tối thiểu 3 phút, cấu hình được) trước khi freeze→EVALUATION; frontend hiển thị giai đoạn + đếm ngược; hành vi LEARNING được gắn nhãn tách biệt.
- **File & method:**
  - `ExperimentsController.cs:1767-1825` (FreezeD2Profile) — thêm pre-condition: `session.CurrentCondition ∈ {D2_OFF, D2_ON}`, `D2Stage == LEARNING`, thời gian vào D2 hiện tại ≥ `ExperimentSettings:MinLearningSeconds` (mặc định 180) → vi phạm trả 409 kèm lý do.
  - `ExperimentsController.cs:1833-1928` (AdvanceCondition) — khi vào điều kiện D2 đầu tiên: set `D2Stage=LEARNING`, ghi `D2LearningStartedAt` (dùng lại `ProfileFrozenAt`/thêm cột nếu cần — ưu tiên dùng `UpdatedAt` của session + cột mới nếu GVHD đồng ý).
  - `frontend/src/components/modals/ExperimentModal.tsx` — hiển thị banner `d2Stage` (LEARNING/EVALUATION), đếm ngược 3 phút, nút freeze chỉ sáng khi đủ thời gian; logInteraction trong LEARNING kèm metadata `{d2Stage:"LEARNING"}`.
  - `InteractionsController` — giữ nguyên: LEARNING vẫn cập nhật UserPreferences (đúng thiết kế), EVALUATION không.
- **Phương án sửa:** server là nguồn sự thật (chặn freeze sớm), FE chỉ hiển thị + hướng dẫn; metadata LEARNING để tách dữ liệu khi phân tích.
- **Database impact:** Thêm 1 cột `D2LearningStartedAt` (nullable) trên `ExperimentSessions` — additive. **Migration:** `005_Phase43_D2Learning_Up/Down.sql` (idempotent, additive, theo mẫu 002-004; chạy test DB trước, live DB sau khi phê duyệt + backup).
- **Test cases:** freeze khi đang D0/D1 → 409; freeze trước 3 phút → 409; freeze đủ điều kiện → 200 + `IsProfileFrozen=true`; advance vào D2 → `D2Stage=LEARNING`; interaction trong LEARNING có metadata đúng.
- **Acceptance:** Không thể vào EVALUATION khi chưa qua LEARNING ≥ 3 phút ở điều kiện D2; UI hiển thị đúng giai đoạn.
- **Risk:** Session legacy không có D2Stage (dữ liệu cũ) — xử lý mặc định LEARNING khi vào D2 lần đầu; 3 phút làm tăng thời lượng buổi thực nghiệm → tham số cấu hình được, GVHD duyệt mặc định 180s (đúng "3–5 phút" của đề cương).

## BATCH 4.3-B3 — Khóa thuật toán Preview/Accept theo phiên (ESC-02)

- **Mục tiêu:** Preview và Accept trong phiên controlled chỉ chấp nhận `A3` cho người tham gia (như GET feed đã làm).
- **File & method:** `RecommendationsController.cs:268-275` (Preview) và `:391-405` (Accept) — gọi `ResolveActiveSessionControlAsync` (đã có tại `:90-122`): nếu session IN_PROGRESS và user không phải researcher/coordinator → ép `algorithm=A3`, bỏ qua tham số khác.
- **Database impact:** Không. **Migration:** Không.
- **Test cases:** participant có session gọi `POST /preview` + `POST /{id}/accept` với `algorithm=POPULARITY` → sinh/áp dụng theo A3 (hoặc 400); LEADERSHIP vẫn tự do.
- **Acceptance:** Không widget/layout nào trong phiên được sinh bằng thuật toán khác A3.
- **Risk:** Thấp — cùng cơ chế đã chạy ở GET feed.

## BATCH 4.3-B4 — Chặn lộ explanation ở mọi API khi OFF (ESC-03, M-2)

- **Mục tiêu:** Ở điều kiện `D2_OFF`, không API nào trả `explanationText`/`reason` (kể cả lịch sử feedback).
- **File & method:** `RecommendationFeedbacksController.cs:214` (GET danh sách) và `:259` (GET /me) — resolve `ShowExplanations` của session gắn với feedback (`SessionId` → `ExperimentSessions.ShowExplanations` + `ResolveShowExplanationsForCondition` theo `EvaluatedCondition` nếu có); khi OFF → `explanationText = null`.
- **Database impact:** Không (DB vẫn lưu reason — đúng thiết kế lưu trữ). **Migration:** Không.
- **Test cases:** session D2_OFF: GET cả 2 endpoint → `explanationText` null; D2_ON → có giá trị; feedback ngoài session → giữ nguyên hiển thị.
- **Acceptance:** D2_OFF không đọc được reason qua bất kỳ API nào (kiểm bằng test liệt kê endpoint).
- **Risk:** UI lịch sử hiển thị trống ở OFF (đúng thiết kế biến độc lập).

## BATCH 4.3-B5 — Session linkage hoàn chỉnh (ESC-05, G-1 liên quan)

- **Mục tiêu:** Mọi recommendation sinh/đọc trong phiên đều gắn `ExperimentSessionId`; feedback cũ thiếu session được gắn lại.
- **File & method:**
  - `RecommendationsController.cs:727-732` — truyền `experimentSessionId` (từ `ResolveActiveSessionControlAsync`) vào `GetOrGenerateRecommendationsAsync`.
  - `RecommendationEngineService.cs:368-435` — khi tái dùng batch PENDING: nếu đang có session active và dòng có `ExperimentSessionId == null` → backfill trước khi trả.
  - `RecommendationFeedbacksController.cs:193` — nếu `feedbackRow.SessionId == null` và có session active phù hợp (cùng user, IN_PROGRESS, đúng thời điểm) → gắn.
- **Database impact:** Không (cột có sẵn từ migration 004). Dữ liệu lịch sử NULL giữ nguyên (đã chốt: NULL = ngoài phase). **Migration:** Không.
- **Test cases:** preview trong phiên → recommendation mới có session; reuse batch ngoài phiên rồi đọc trong phiên → được backfill; feedback cũ → session gắn; `GetMetrics?phase=PILOT` đếm đủ.
- **Acceptance:** `recommendationStats` theo phase không thiếu dữ liệu sinh trong phiên.
- **Risk:** Thấp.

## BATCH 4.3-B6 — Accept idempotent về layout + Undo accept/reject (ESC-06, ESC-12, B-12)

- **Mục tiêu:** Gọi accept lặp không sinh layout mới; reject sau accept hoàn tác được layout; có endpoint undo quyết định.
- **File & method:** `RecommendationsController.cs:417-424,504-540` — nếu `wasAlreadyAccepted` và đã tồn tại layout `AI_ADAPTATION` active cho recommendation này → trả kết quả hiện tại (không tạo version mới); thêm `POST /api/recommendations/{id}/undo` (dùng hằng `RecommendationFeedbackActions.Undo` sẵn có): deactivate layout AI_ADAPTATION của recommendation → reactivate parent, đặt feedback `UNDO`, điều chỉnh `ExplicitScore` ngược dấu (−1.5 cho accept trước đó / +1.5 cho reject) một lần.
- **Database impact:** Không thêm cột (suy delta từ `FeedbackAction` trước khi đổi). **Migration:** Không.
- **Test cases:** accept ×2 → chỉ 1 layout mới; undo sau accept → layout về parent + explicit trả về giá trị trước; undo sau reject → explicit +1.5 trở lại; undo lặp → no-op.
- **Acceptance:** Lịch sử layout không phình khi retry; quyết định có thể hoàn tác đúng một lần.
- **Risk:** Trung bình — logic delta cần đối xứng với clamp `[-3,3]`; cần regression test `P1_13` (không phá vỡ idempotency explicit hiện có).

## BATCH 4.3-B7 — Metrics server-side (ESC-07, D-1, D-2)

- **Mục tiêu:** `DurationMs`, `InteractionCount`, `RecommendationAcceptedCount`, `IsCompleted` do server tính từ dữ liệu thật; chặn nộp task của vai trò khác.
- **File & method:** `ExperimentsController.cs:705-792` (SubmitResult) —
  - Không có server `StartedAt` → 409 yêu cầu gọi StartTask trước (bỏ fallback client);
  - `InteractionCount` = đếm `UserInteractions` (session + task + condition + khoảng thời gian StartedAt→now);
  - `RecommendationAcceptedCount` = đếm `RecommendationFeedbacks`/`Recommendations` session có `FeedbackAction=ACCEPTED`;
  - `IsCompleted` = true do chính hành động submit (bỏ tin client);
  - **ESC-14:** thêm check `task.RoleId != effectiveRoleId → NotFound` ngay sau `ResolveTaskByCodeOrAliasAsync` (đồng bộ với StartTask `:523-525`).
- **Phương án sửa:** giữ DTO tương thích, server ghi đè các trường; `ClickCount` client vẫn ghi như telemetry phụ (không dùng cho chỉ số chính) — ghi chú trong report.
- **Database impact:** Không. **Migration:** Không.
- **Test cases:** submit không StartTask → 409; InteractionCount bằng số event thật trong DB (seed sẵn N event → expect N); AcceptedCount đếm đúng; **submit task của role khác → 404** (ESC-14).
- **Acceptance:** Không chỉ số đánh giá nào còn phụ thuộc giá trị client gửi.
- **Risk:** FE đã gọi StartTask đúng chuỗi (Wave 2) → không vỡ; cần sync `ExperimentModal` nếu có nhánh bỏ qua StartTask.

## BATCH 4.3-B8 — Tín hiệu ranking sạch + baseline D2 đồng nhất (ESC-08, ESC-11, M-4)

- **Mục tiêu:** POPULARITY không bị nhiễu meta-UI/LIKE/DISLIKE; reject không cập nhật LastInteractedAt (semantics RECENCY); baseline D2 không ghim mandatory (đồng nhất D0/D1); document đầy đủ trọng số SEARCH +1.5, RESIZE +1.0.
- **File & method:**
  - `RecommendationEngineService.cs:460-465` — đếm popularity loại trừ action meta-UI (dùng cùng danh sách `MetaUiActionPrefixes` ở `InteractionsController.cs:697-766`) và LIKE/DISLIKE.
  - `RecommendationsController.cs:676,693` — không cập nhật `LastInteractedAt` cho Accept/Reject (chỉ explicit feedback).
  - `DashboardController.cs:380-410` — D2 baseline `pinMandatory=false` đồng nhất D0/D1 (chỉ ảnh hưởng baseline mới; layout đã lưu giữ nguyên).
  - `InteractionsController.cs:835-848` — sửa comment liệt kê đủ 8 trọng số + thêm chú thích SEARCH/RESIZE là trọng số bổ sung chờ GVHD chốt (M-4).
- **Database impact:** Không. **Migration:** Không.
- **Test cases:** unit ranking — chỉ có meta-UI event → POPULARITY không đổi; reject → LastInteractedAt không đổi; baseline D2 mới tạo → mandatory không pin; comment/doc khớp code.
- **Acceptance:** Dữ liệu tín hiệu dùng cho ranking nhất quán với định nghĩa implicit; M-4 được ghi chú công khai.
- **Risk:** Thay đổi hành vi ranking hiện hữu → chạy lại toàn bộ test ranking (P5/P6/Phase42) trên isolated DB; M-4 cần GVHD duyệt giữ/bỏ SEARCH+1.5.

## BATCH 4.3-B9 — Data integrity metrics + text fixes (ESC-09, ESC-10)

- **Mục tiêu:** `GetMetrics` không trộn dữ liệu ngoài thực nghiệm; sửa message "3 điều kiện" → theo ConditionOrder; clear `activeExperimentTaskId` khi cancel task.
- **File & method:** `ExperimentsController.cs:2625-2663` (GetMetrics: mặc định lọc theo session của phase hiện hành; param `?phase=` bắt buộc cho stats), `:2018` (text), `frontend/src/components/modals/ExperimentModal.tsx:1301-1317` (clear taskId khi cancel).
- **Database impact:** Không. **Migration:** Không.
- **Test cases:** stats không phase → chỉ dữ liệu có session; text conflict hiển thị đúng số điều kiện; interaction sau cancel task không bị gắn taskId cũ.
- **Acceptance:** Báo cáo thống kê chỉ chứa dữ liệu thực nghiệm.
- **Risk:** Thấp.

## BATCH 4.3-B10 — Python offline evaluation + thống kê suy luận (G-01, G-02, G-03)

- **Mục tiêu:** Bộ chỉ số NDCG@K/Precision@K/MRR@K (K=3,5) cho A0–A3/POPULARITY/RECENCY trên nhãn relevance độc lập + phân tích thống kê suy luận (mean, SD, CI 95%, effect size, paired t-test/Wilcoxon, Holm-Bonferroni) cho RQ1–RQ4.
- **File & method:** `ai-service/evaluation/evaluate_ablation_offline.py` (mới), `ai-service/evaluation/analyze_experiment_stats.py` (mới), `ai-service/evaluation/ground_truth_labels.py` (mới — quy trình nhãn độc lập).
- **Phương án sửa:** nhãn relevance độc lập (expert/task-objective) với cutoff thời gian học/đánh giá; **phải có GVHD phê duyệt phương pháp gán nhãn trước khi viết** (G-03 — không dùng chính tín hiệu ranking làm nhãn).
- **Database impact:** Không (đọc CSV dataset M10). **Migration:** Không.
- **Test cases:** golden dataset nhỏ đã biết kết quả → các chỉ số khớp giá trị tính tay.
- **Acceptance:** Kết quả tái lập được từ dataset + seed cố định.
- **Risk:** Phụ thuộc quyết định học thuật — nếu GVHD chưa chốt, batch này BLOCKED và không chặn B1–B9/B11.

## BATCH 4.3-B12 — Đồng bộ EF snapshot với schema 000–004 + guard `--migrate-and-seed` (ESC-13 / G-4 mở rộng)

- **Mục tiêu:** Triệt tiêu rủi ro drift EF (17 nhóm object — chi tiết tại `PHASE-4.3A1-MIGRATION-AND-TEST-CONSISTENCY-AUDIT.md`); môi trường mới dựng bằng `Migrate()` không thiếu cột âm thầm; `ef migrations add` tương lai không còn diff.
- **File & method (3 phương án theo audit 4.3A.1, cần người dùng chọn):**
  - **PA-A (khuyến nghị):** giữ raw SQL `Data/SqlMigrations/000..004` làm nguồn chân lý; đồng bộ `Data/Migrations/ApplicationDbContextModelSnapshot.cs` + Designer cho khớp `OnModelCreating` — **không** tạo migration mới áp dụng lên DB (DB hiện tại đã đúng schema; chỉ khóa drift).
  - **PA-B:** mở rộng `Data/SqlMigrations/000_Preflight_InspectSchemaAndData.sql` kiểm tra tồn tại cột/bảng/constraint của 002/003/004 → startup fail-fast có thông báo rõ thay vì vỡ runtime; sửa `Program.cs:296-298` không nuốt lỗi MigrateAsync (log lỗi tường minh).
  - **PA-C:** mở rộng `Phase2GroupATests.Unit07` verify 002/003/004; bổ sung 4 test ưu tiên Cao: (1) LogBatch linkage từng event, (2) session COMPLETED/ABORTED không được link, (3) FK ON DELETE SET NULL, (4) StartTask condition khác CurrentCondition → 409.
- **Database impact:** Chỉ DB mới tạo (additive/idempotent theo snapshot); live DB + test DB hiện tại không bị đụng. **Migration:** KHÔNG tạo migration mới (PA-A chỉ sửa snapshot/designer) — quyết định cuối thuộc người dùng.
- **Test cases:** dựng DB mới bằng `Migrate()` trong integration test → khởi động + ghi interaction + tạo recommendation + login JWT thành công (không vỡ runtime); snapshot EF khớp các cột đã cấu hình; 4 test PA-C PASS.
- **Acceptance:** Không tồn tại đường tạo DB nào mà migrate PASS nhưng runtime vỡ vì thiếu cột; `--migrate-and-seed` trên DB sạch hoạt động end-to-end; `ef migrations add` không sinh diff ngoài ý muốn.
- **Risk:** PA-A đụng file migration → cần phê duyệt; PA-B thay đổi hành vi khởi động → chỉ thêm check, không đổi luồng thành công; không chuyển EF-managed (mất down-scripts/precondition guard).
- **Quyết định cần người dùng:** (1) chấp thuận PA-A sửa snapshot/Designer; (2) chấp thuận PA-B preflight startup; (3) xác nhận giữ raw SQL làm nguồn chân lý; (4) cho phép chạy integration trên isolated DB đã provision đủ 000–004.
- **Đặc tả áp dụng sẵn (bàn giao từ vòng khảo sát chuyên sâu, sẵn dùng khi được duyệt):**
  - **PA-A theo Option 2 "no-op marker migration"** (ít rủi ro hơn chỉnh tay): đặt env `ADAPTIVE_DASHBOARD_DB_CONNECTION` giả hợp lệ (design-time, không kết nối) → `dotnet ef migrations add Phase43B1_SnapshotSync` (cập nhật snapshot khớp `OnModelCreating`) → xóa rỗng thân `Up()/Down()` của migration mới (giữ comment lý do: 17 nhóm object do raw SQL quản lý) → verify offline: `dotnet ef migrations has-pending-model-changes` = **No changes** + `dotnet build`. **Không** chạy `database update` lên DB nào.
  - **PA-B:** mở rộng `000_Preflight_InspectSchemaAndData.sql` với các khối kiểm tra (chỉ SELECT + `RAISE EXCEPTION`, không ALTER/CREATE/UPDATE/DELETE) cho: object 000_Prerequisite/000_Baseline/002/003/004 (cột, check constraint, index partial, FK), kiểm tra dữ liệu ngoài domain (CurrentCondition/SeqIndex/Phase/D2Stage/AnswerValidationType), và `__EFMigrationsHistory` đúng 1 dòng initial.
  - **PA-C:** `Program.cs:293-304` — thay `catch { /* Ignore */ }` bằng `catch (Exception ex) { app.Logger.LogCritical(ex, "[MIGRATION] ..."); throw; }` (không log connection string).
  - **PA-D:** tạo `docs/research/phase-4.3-experiment-implementation/DATABASE-PROVISIONING.md` — thứ tự chuẩn: tạo DB → EF initial → raw SQL 000_Prereq → 000_Baseline → 001 → 002 → 003 → 004 (mỗi script `-v ON_ERROR_STOP=1`) → preflight → khởi động + health; ghi rõ cảnh báo `--migrate-and-seed` chỉ chạy sau raw SQL (seeder chạm `AccountStatus`).
  - **Chỉ tiêu nghiệm thu B12 (DB-01..DB-12):** snapshot đồng bộ (has-pending-model-changes = No changes), preflight đủ object, không catch rỗng, raw SQL không tự chạy, doc provisioning, build PASS, không sửa frontend, không đụng live DB, không commit/push.

## BATCH 4.3-B13 — Quy tắc session kép + guard recommendations theo condition (ESC-15, ESC-16) — CHỜ QUYẾT ĐỊNH NGƯỜI DÙNG

- **Mục tiêu:** (1) mỗi participant chỉ có tối đa 1 session `IN_PROGRESS` tại một thời điểm; (2) xác định rõ `/api/recommendations` có bị chặn ở D0/D1 ở tầng backend hay không.
- **Quyết định cần người dùng (trước khi code):**
  - **D-13a:** khi StartSession phát hiện session `IN_PROGRESS` cũ — (i) chặn tạo mới trả 409 yêu cầu hoàn tất/abort session cũ; (ii) tự động ABORT session cũ rồi tạo mới; (iii) cho phép song song (giữ hiện trạng, chỉ ghi nhận). Khuyến nghị (i).
  - **D-13b:** guard backend — (i) chặn engine khi `session.CurrentCondition ∈ {D0, D1}` (trả 400/empty), chỉ mở ở D2_OFF/D2_ON; (ii) giữ frontend-only (hiện trạng). Khuyến nghị (i) nếu thiết kế cấm RecommendationCard ở D0/D1.
- **File & method:** `ExperimentsController.cs:263-329` (StartSession — theo D-13a); `RecommendationsController.cs:124-198` (GET feed — theo D-13b; giữ ngoại lệ researcher/coordinator).
- **Database impact:** Không. **Migration:** Không.
- **Test cases:** theo quyết định — session kép → 409 hoặc auto-abort; GET recommendations ở D0/D1 → 400/empty (nếu chọn guard); researcher vẫn dùng được.
- **Acceptance:** Không thể có 2 session IN_PROGRESS đồng thời (theo D-13a); hành vi recommendations ở D0/D1 khớp thiết kế đã chốt (theo D-13b).
- **Risk:** auto-abort có thể mất tiến trình người dùng (ưu tiên phương án chặn 409); guard backend cần đồng bộ frontend (tránh 400 bất ngờ).

## BATCH 4.3-B11 — Nghiệm thu E2E (Batch G) + test legacy (ESC còn lại)

- **Mục tiêu:** Xác minh end-to-end 1 participant qua đủ 4 điều kiện trên trình duyệt thật + kiểm tra CSV M10 bằng Excel; quyết định số phận 8 lớp test legacy.
- **File & method:** theo `phase-4.2-wave2-preparation/WAVE2-TEST-PLAN.md:53-58` (Chrome profile cô lập; mở CSV bằng Microsoft Excel 16.0; kiểm BOM/UTF-8, cột `ConditionSequenceIndex`, 0 PII). Legacy tests: chạy thử trên isolated DB đã migrate — nếu lỗi do demo-account đã vô hiệu thì ghi nhận chính thức skip có lý do (không sửa phạm vi này khi chưa duyệt).
- **Database impact:** Chỉ đọc/ghi trên test DB cô lập. **Migration:** Không.
- **Test cases:** toàn bộ kịch bản Wave2-TEST-PLAN Batch G.
- **Acceptance:** 1 vòng chơi hoàn chỉnh D0/D1/D2_OFF/D2_ON không lỗi; CSV mở đúng trên Excel.
- **Risk:** Cần máy có Chrome + Excel; nếu thiếu → BLOCKED và báo người vận hành.

---

## BẢNG TỔNG HỢP BATCH

| Batch | Nội dung | Ưu tiên | Dependency | DB impact | Migration |
| :--- | :--- | :---: | :--- | :--- | :--- |
| B1 | Khóa đổi mode trong phiên + StartTask theo CurrentCondition | **P0** | — | Không | Không |
| B2 | D2 Learning Phase (pre-condition freeze, UI, nhãn LEARNING) | **P0** | B1 | +1 cột `D2LearningStartedAt` | `005` (additive) |
| B3 | Khóa thuật toán Preview/Accept theo phiên | **P0** | — | Không | Không |
| B4 | Chặn lộ explanation mọi API khi OFF | **P0** | — | Không | Không |
| B5 | Session linkage hoàn chỉnh (preview/reuse/feedback) | **P1** | — | Không | Không |
| B6 | Accept idempotent layout + Undo accept/reject | **P1** | — | Không | Không |
| B7 | Metrics server-side (duration/interaction/accepted) | **P1** | B5 | Không | Không |
| B8 | Tín hiệu ranking sạch + baseline D2 đồng nhất + doc M-4 | **P1** | — | Không | Không |
| B9 | GetMetrics phase filter + text fixes + taskId cancel | **P2** | — | Không | Không |
| B10 | Python offline evaluation + thống kê suy luận | **P0 (khoa học)** | GVHD chốt phương pháp nhãn | Không | Không |
| B11 | E2E Batch G + quyết định test legacy | **P0 (nghiệm thu)** | B1–B9 | Không | Không |
| B12 | Đồng bộ EF snapshot + preflight + 4 test PA-C (ESC-13) | **P0** | — | Chỉ DB mới tạo | Không tạo migration mới (sửa snapshot/Designer theo PA-A) |
| B13 | Quy tắc session kép + guard recommendations theo condition (ESC-15/16) | **P1** | chờ D-13a/D-13b | Không | Không |

**Điều kiện nghiệm thu chung:** toàn bộ test mới + 92 test hiện có PASS trên isolated DB; build backend/frontend 0 lỗi; live DB chỉ nhận migration `005` sau khi được phê duyệt + backup (mẫu ROT-01).

*Kế hoạch này chỉ mô tả — chưa có Batch nào được thực hiện. Chờ phê duyệt từng Batch.*
