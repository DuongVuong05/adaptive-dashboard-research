# PHASE 3 – RESEARCH READINESS & PILOT PREPARATION AUDIT (READ-ONLY)

**Dự án:** Adaptive Dashboard Research  
**Đề tài:** Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng  
**Chế độ thực hiện:** **100% READ-ONLY AUDIT** — 0 file source code/test/migration/config bị chỉnh sửa, 0 thao tác ghi dữ liệu, 0 lệnh Git làm thay đổi repository.

---

## 1. EXECUTIVE SUMMARY

Hệ thống **Adaptive Dashboard Research** đã hoàn thiện nền tảng kỹ thuật cốt lõi qua Phase 1 và Phase 2 (**61/61 automated backend tests PASS, 0 FAIL, 0 SKIPPED** trên PostgreSQL test cô lập `adaptive_dashboard_test_isolated`; **Frontend build PASS**). Cơ chế thích ứng `D0/D1/D2`, thuật toán xếp hạng `A0–A3` (`0.4R + 0.4I + 0.2E`), `RecencyAwareRanking` (half-life 7 ngày), vòng đời phiên thực nghiệm Mức A (3 điều kiện × tất cả task + 3 khảo sát), khóa hàng chống race condition (`SELECT ... FOR UPDATE`), và RBAC cô lập dữ liệu đã có bằng chứng kiểm chứng rõ ràng trong code và test.

**Kết luận sẵn sàng Pilot:** **CHƯA ĐỦ ĐIỀU KIỆN CHẠY PILOT NGAY (CONDITIONAL — CẦN XỬ LÝ 3–4 ĐIỂM CHẶN NGẮN TRƯỚC PILOT):**
1. **`ShowExplanations` (RQ4/H4) chưa thực sự ẩn/hiện lời giải thích trên UI:** `RecommendationCard.tsx:354-367` luôn render lời giải thích bất kể `ExperimentSession.ShowExplanations = false`.
2. **Migration Phase 1/2 & Group A chưa áp dụng lên PostgreSQL live (`adaptive_dashboard_db`)** (mới áp dụng và xác minh trên `adaptive_dashboard_test_isolated`).
3. **`ConditionSequenceIndex` bị gán cứng `D0=1, D1=2, D2=3`** (`ExperimentsController.cs:399`) thay vì phản ánh thứ tự thực tế trong `ConditionOrder` (ảnh hưởng phân tích order effect), và chưa có tự động phân bổ Latin Square.
4. **Khoảng trống dữ liệu/phân tích nghiên cứu:** `SatisfactionScore` đang bị gán trùng `TrustScore` (`ExperimentsController.cs:908`); M10 CSV chưa có cột `RoleCode`/`ConditionOrder`; chưa có Python script tính offline ranking metrics (`MRR`/`NDCG`/`Precision@K`); và một số tài liệu cũ (`docs/research/research-questions.md`) vẫn nhắc tới `Role-aware SASRec`.

---

## 2. TỔNG QUAN KIẾN TRÚC VÀ TRẠNG THÁI HỆ THỐNG

- **Kiến trúc:** Modular Monolith — ASP.NET Core .NET 10 + EF Core + PostgreSQL 16 + React/TypeScript/Vite + Python evaluation pipeline (`scripts/`, `ai-service/evaluation/`).
- **Trạng thái kiểm thử hiện tại:** 61/61 backend tests PASS trên isolated test DB `adaptive_dashboard_test_isolated` (`127.0.0.1:5443`); Frontend build PASS (`tsc -b && vite build`).
- **Git status (read-only):** Nhánh `main`, chỉ có các file untracked/modified từ quá trình phát triển Phase 1–2; không có thao tác commit/push.

---

## 3. ĐÁNH GIÁ CHI TIẾT TỪNG NHÓM A–F

### Nhóm A – Thiết kế thực nghiệm (Experiment Design)

| # | Tiêu chí | Đánh giá | Bằng chứng code & nhận định |
|---|---|---|---|
| A.1 | `D0`, `D1`, `D2` triển khai đúng thiết kế | **PASS** | `DashboardModes` (`DomainConstants.cs:27-29`), `DashboardController.OrderWidgetsForMode`, `DashboardGrid.tsx:69,877`. |
| A.2 | Định nghĩa `A0`, `A1`, `A2`, `A3` | **PASS** | `RecommendationEngineService.cs:89-118`: `A0` (`RoleBased`), `A1` (`Role+Implicit`), `A2` (`Role+Explicit`), `A3` (`HybridWeightedRanking`). |
| A.3 | `A0–A3` là các cấu hình ranking khác nhau thực sự | **PASS** | `RecommendationEngineService.cs:200-278` và `Phase1UnitTests.Task1_AblationA0_To_A3_PreserveExactFormulasAndModelNames` (PASS). |
| A.4 | `A3` đúng công thức `0.4R + 0.4I + 0.2E` | **PASS** | `RecommendationEngineService.cs:53-55, 259-260`: `AlphaRoleWeight=0.4`, `BetaImplicitWeight=0.4`, `GammaExplicitWeight=0.2`. |
| A.5 | Recency-aware decay đúng half-life 7 ngày | **PASS** | `RecommendationEngineService.cs:56`: `RecencyDecayLambda = Math.Log(2.0) / 7.0`; verified by `Phase1UnitTests` (PASS). |
| A.6 | `D0` là baseline cố định | **PASS** | `DashboardController.OrderWidgetsForMode` sắp theo `Widget.Code ASC`; `DashboardGrid.tsx:69,877` khóa kéo-thả và ẩn `RecommendationCard` ở `D0`; verified by `Phase2UnitTests` (PASS). |
| A.7 | `D1` sử dụng ưu tiên theo vai trò | **PASS** | `DashboardController.OrderWidgetsForMode` sắp theo `RolePriorityOrder ASC`; verified by `Phase2UnitTests` (PASS). |
| A.8 | `D2` sử dụng cả vai trò và hành vi tương tác | **PASS** | Kết hợp `UserPreferences` + `RecommendationEngineService` (`A3`/`RecencyAwareRanking`) + `Preview → Accept → Save → Undo`. |
| A.9 | Không rò rỉ logic giữa các điều kiện & tính nhất quán tài liệu | **PARTIAL** | Logic ranking tách bạch không rò rỉ, nhưng `ExperimentsController.cs:399` hardcode `ConditionSequenceIndex = condition == "D0" ? 1 : condition == "D1" ? 2 : 3` bỏ qua `ConditionOrder`; đồng thời các tài liệu cũ (`docs/research/research-questions.md:7,15`, `docs/architecture/system-architecture.md:75`, `database-schema.md:101`, `frontend-design.md:10,52`) vẫn nhắc `Role-aware SASRec` trong khi code thực tế không có mô hình SASRec/Transformer/Deep Learning. |
| A.10 | `ShowExplanations` kiểm soát thực sự việc hiển thị giải thích | **FAIL** | `ExperimentSession.ShowExplanations` đã lưu ở DB và hiển thị trong `ExperimentModal.tsx`, nhưng `RecommendationCard.tsx:354-367` **luôn hiển thị lời giải thích**, chưa đọc `showExplanations` từ phiên thực nghiệm. |

### Nhóm B – Within-Subject Experiment Lifecycle

| # | Tiêu chí | Đánh giá | Bằng chứng code & nhận định |
|---|---|---|---|
| B.1 | Thực hiện đủ 3 điều kiện `D0/D1/D2` trong 1 phiên | **PASS** | `ExperimentsController.cs` + `ExperimentModal.tsx` (`orderedConditions` từ `conditionOrder`); `Integration01`, `Integration02` PASS. |
| B.2 | Task ghi nhận riêng theo từng condition | **PASS** | Unique index `(ExperimentSessionId, ExperimentTaskId, DashboardCondition)` (`ApplicationDbContext.cs:604`); `Integration01`, `Integration02`, `Integration05` PASS. |
| B.3 | Khảo sát ghi nhận riêng theo từng condition | **PASS** | Quan hệ 1–N + composite unique index `IX_ExperimentSurveyResponses_Session_Condition` (`ApplicationDbContext.cs`); `Integration01`, `Integration02` PASS. |
| B.4 | Reload không làm mất tiến độ | **PARTIAL** | Backend `GetMySurveyStatus` trả `completedTaskResults[]` & `submittedConditions` (`Integration05` PASS); Frontend `ExperimentModal.tsx` khôi phục trực tiếp từ API (build PASS), nhưng **chưa có automated browser E2E test** verify reload thực tế trên UI. |
| B.5 | Chặn nộp trùng khảo sát cùng condition | **PASS** | Trả `409 Conflict` ở `ExperimentsController.cs:766-775` + DB unique index; `Integration01` & `Test04` PASS. |
| B.6 | Không thể hoàn tất khi thiếu task hoặc survey | **PASS** | Quy tắc Mức A (`EvaluateSessionCompletionReadiness` + `CompleteExperimentSession` trả `409` kèm `missingTasks` & `missingSurveyConditions`); `Unit02–03`, `Integration01–02` PASS. |
| B.7 | Cách ly phiên giữa các người dùng | **PASS** | `VerifySessionAccessAsync` (`403 Forbidden`) + `GetMySurveyStatus` lọc theo `ParticipantCode` & `RoleId`; `Integration02`, `Integration05`, `Test05` PASS. |
| B.8 | Chống race condition khi submit đồng thời | **PASS** | `BeginSessionSerializedTransactionAsync` (`SELECT ... FOR UPDATE`) tại `SubmitResult`, `SubmitPostExperimentSurvey`, `CompleteExperimentSession`; `Integration04` (`Task.WhenAll`) PASS. |
| B.9 | Bảo toàn `CompletedAt` khi gọi `/complete` nhiều lần | **PASS** | Idempotent `200 OK` giữ nguyên `CompletedAt` (`ExperimentsController.cs:1006-1023`); `Integration02`, `Integration04` PASS. |

### Nhóm C – Pilot Readiness

| # | Phân nhóm | Đánh giá | Bằng chứng code & nhận định |
|---|---|---|---|
| C.1 | Tài khoản và phân quyền (RBAC) | **PASS** | Hỗ trợ tạo tài khoản thật qua Admin, phân tách 4 vai trò (`ADMIN`, `LEADERSHIP`, `LECTURER`, `STUDENT`), khóa toàn bộ demo accounts (`DEMO_DISABLED`, `AcademicP2Seeder.cs:768-779`), kiểm tra `IsActive`/`EmailConfirmed`/`IsDemoAccount` trong `Program.cs:161-191`. 8/8 RBAC + 13/13 Security tests PASS. |
| C.2 | Nhiệm vụ thực nghiệm (`ExperimentTasks`) | **PARTIAL** | Trên isolated DB có 8 task active, `TaskCode` duy nhất & rõ ràng (`LECTURER`: `T1–T4` → `W05–W08`; `LEADERSHIP`: `LEAD_T1–T2` → `W01,W04`; `STUDENT`: `STU_T1–T2` → `W10,W11`). Tuy nhiên chưa có cột `IsRequired` riêng (đang coi mọi `IsActive=true` là bắt buộc) và số lượng task không đều giữa các vai trò (4 vs 2 vs 2). |
| C.3 | Khảo sát (SUS, Raw NASA-TLX, Trust, Satisfaction) | **PARTIAL** | SUS (10 câu, John Brooke), Raw NASA-TLX (6 chiều 0..100), Trust Score (5 câu 1..5) tính đúng chuẩn (`Test01` PASS). **Lỗi ngữ nghĩa cần lưu ý:** `ExperimentsController.cs:908` gán `session.SatisfactionScore = computedTrust` (trộn lẫn Satisfaction và Trust, không có thang đo Satisfaction riêng). |
| C.4 | Dữ liệu tương tác (`UserInteractions`) | **PARTIAL** | `BehaviorAndPreferenceEntities.cs:8-26` ghi đủ `UserId`, `RoleId`, `WidgetId`, `SessionId`, `DashboardMode`, `DwellTimeMs`, `OccurredAt`, `SequenceNumber` cho 10 loại `VIEW/CLICK/FILTER/SEARCH/PIN/HIDE/MOVE/RESIZE/LIKE/DISLIKE` (`DomainConstants.cs:43-55`). **Khoảng trống:** `PREVIEW/ACCEPT/SAVE/UNDO` nằm rải ở `RecommendationFeedbacks` / `DashboardLayouts` hoặc metadata chứ chưa có `ActionType` riêng, và `UserInteraction.SessionId` là client session UUID độc lập, không có FK sang `ExperimentSessionId`. |
| C.5 | Dữ liệu và quyền riêng tư | **PASS** | `ExperimentSubjectMappings` tách PII khỏi `ExperimentSessions` qua `ParticipantCode`; M10 `/metrics` chỉ cấp quyền `LEADERSHIP,ADMIN` và không xuất email/tên thật. |

### Nhóm D – Export và Data Analysis

| # | Tiêu chí | Đánh giá | Bằng chứng code & nhận định |
|---|---|---|---|
| D.1 | Xuất `ExperimentResults`, `SurveyResponses` (D0/D1/D2), `Feedbacks` & lọc `PILOT`/`MAIN` | **PASS** | `ExperimentsController.GetMetrics` (`?format=json|csv&phase=PILOT|MAIN&dataset=results|surveys|feedbacks`) + `ResearchDashboardView.tsx`. |
| D.2 | Xuất `ExperimentSessions`, `UserInteractions` và cột `Role`/`ConditionOrder` qua M10 | **PARTIAL** | M10 CSV chưa có cột `RoleCode`, `ConditionOrder` và chưa có `?dataset=sessions` hoặc `?dataset=interactions` (hiện phải trích xuất trực tiếp từ PostgreSQL bằng `ai-service/evaluation/data_extractor.py`). |
| D.3 | Ghép nối task result và survey response | **PASS** | Cả hai bảng cùng có `SessionId`, `ParticipantCode`, và `Condition`/`EvaluatedCondition` để join 1–1 theo `(SessionId, Condition)`. |
| D.4 | Python pipeline (`scripts/` & `ai-service/evaluation/`) | **PARTIAL** | Đã có đầy đủ `data_extractor.py`, `data_cleaner.py`, `data_validator.py`, `data_exporter.py` và 3 script runner (`extract/prepare/validate`). Tuy nhiên các script này **chưa lọc `ExperimentPhase` (`PILOT`/`MAIN`) & `ShowExplanations`** và chưa thể chạy kiểm chứng trên host Windows hiện tại do chưa cài đặt `python`. |
| D.5 | Offline ranking evaluation (`MRR`, `NDCG`, `Precision@K`, `Recall@K`) | **FAIL** | Không có script Python hoặc C# nào tính toán các chỉ số `Precision@K`, `Recall@K`, `NDCG@K`, `HR@K`, `MRR@K` từ dữ liệu tương tác/khuyến nghị thực tế. |
| D.6 | Phát hiện dữ liệu thiếu, trùng, không hợp lệ | **PASS** | Bảo vệ 3 lớp: PostgreSQL constraints/indexes + `000_Preflight_InspectSchemaAndData.sql` + `data_validator.py`. |

### Nhóm E – Research Design Alignment

| # | Tiêu chí | Đánh giá | Bằng chứng code & nhận định |
|---|---|---|---|
| E.1 | Khả năng kiểm định RQ1–RQ4 & H1–H4 từ dữ liệu hiện tại | **PARTIAL** | RQ1/H1 & RQ3/H3 có đủ dữ liệu định lượng; RQ2/H2 thiếu script tính offline ranking metrics (`MRR`/`NDCG`); RQ4/H4 bị ảnh hưởng do `ShowExplanations` chưa thực sự ẩn giải thích ở `RecommendationCard.tsx`. |
| E.2 | Counterbalancing / Latin Square & kiểm soát Order Effect | **PARTIAL** | `ExperimentModal.tsx` cho phép chọn 3 thứ tự `D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`, nhưng mặc định là `D0->D1->D2` và chưa có cơ chế tự động chia vòng xoay (Latin Square) ở Backend; đồng thời `ConditionSequenceIndex` bị hardcode theo tên condition. |
| E.3 | Công bằng so sánh `D0/D1/D2` trong từng vai trò | **PASS** | Mỗi vai trò thực hiện cùng tập task của mình trên cả 3 điều kiện `D0`, `D1`, `D2`. |
| E.4 | Các chỉ số phụ thuộc định lượng sẵn sàng | **PASS** | `DurationMs`, `ClickCount`, `IsCompleted`, `IsSuccessful`, `SusScore` (10 câu), `NasaTlxScore` (6 chiều), `TrustScore` (5 câu), `UsefulnessScore`/`TrustScore` của P7.1. |
| E.5 | Đồng bộ tài liệu nghiên cứu với code thực tế | **FAIL** | `docs/research/research-questions.md` (lines 7, 15) và 3 file kiến trúc vẫn ghi `Role-aware SASRec` (lệch với `HybridWeightedRanking` / `RecencyAwareRanking` thực tế). |
| E.6 | Sẵn sàng schema trên PostgreSQL live (`adaptive_dashboard_db`) | **NOT VERIFIED** | Các migration UP của Phase 1/2 & Group A mới chạy trên `adaptive_dashboard_test_isolated`, chưa áp dụng lên `adaptive_dashboard_db` live. |

### Nhóm F – Pilot Plan & Execution Readiness

| # | Tiêu chí | Đánh giá | Nhận định |
|---|---|---|---|
| F.1 | Khả năng thực thi kỹ thuật luồng Pilot | **PASS** | 61/61 tests PASS trên isolated DB; Frontend build PASS. |
| F.2 | Kịch bản vận hành Pilot (SOP, quy trình, tiêu chí chuyển MAIN) | **PARTIAL** | Được thiết kế chi tiết tại Mục 6 bên dưới; cần người hướng dẫn nghiên cứu phê duyệt trước khi chạy. |
| F.3 | Smoke-test E2E trên trình duyệt thật + môi trường Pilot | **NOT VERIFIED** | Chưa chạy kiểm thử trình duyệt end-to-end (reload trang, chuyển D0/D1/D2, đo task, nộp 3 survey, xuất CSV). |

---

## 4. DANH SÁCH LỖI VÀ RỦI RO NGHIÊM TRỌNG NHẤT

1. **[HIGH – RQ4/H4] `ShowExplanations` chưa kiểm soát hiển thị giải thích trên `RecommendationCard.tsx:354-367`:** Người tham gia ở nhóm `ShowExplanations = false` vẫn nhìn thấy lời giải thích → làm mất hiệu lực kiểm định giả thuyết H4.
2. **[HIGH – Deployment] PostgreSQL live (`adaptive_dashboard_db`) chưa được áp dụng migration Phase 1/2 & Group A:** Nếu chạy Backend bản mới trên live DB chưa migrate sẽ lỗi thiếu cột (`ExperimentPhase`, `ShowExplanations`) hoặc vẫn giữ unique index 1–1 cũ.
3. **[MEDIUM – Research Validity] `ConditionSequenceIndex` bị hardcode `D0=1, D1=2, D2=3` (`ExperimentsController.cs:399`) và chưa có gán Latin Square tự động:** Nếu người tham gia để mặc định `D0->D1->D2`, dữ liệu sẽ chịu hiệu ứng học tập (learning/order effect).
4. **[MEDIUM – Measurement Validity] `SatisfactionScore` bị gán trùng `TrustScore` (`ExperimentsController.cs:908`) & M10 CSV thiếu cột `RoleCode`/`ConditionOrder`:** Gây nhầm lẫn khi phân tích thống kê nếu không phân biệt rõ Trust vs Satisfaction hoặc cần phân tầng theo vai trò/thứ tự.
5. **[MEDIUM – Analysis & Docs] Thiếu script tính offline ranking metrics (`MRR`/`NDCG`/`Precision@K`) cho RQ2/H2, Python pipeline chưa cập nhật `ExperimentPhase`/`ShowExplanations`, và tài liệu `docs/research/research-questions.md` còn nhắc `Role-aware SASRec`.**

---

## 5. NHỮNG ĐIỀU KIỆN CÒN THIẾU ĐỂ CHẠY PILOT

- **Bắt buộc trước Pilot (P0):**
  1. Nối `showExplanations` từ phiên thực nghiệm hiện tại xuống `RecommendationCard.tsx` để thực sự ẩn/hiện phần giải thích khi kiểm định RQ4/H4.
  2. Backup và áp dụng thủ công 2 script UP (`000_Phase1_Phase2_PrerequisiteSchema_Up.sql`, `001_GroupA_MultiConditionSurveys_Up.sql`) lên database triển khai Pilot bằng `psql -f` (UTF-8).
  3. Tạo tài khoản thật độc lập cho người tham gia Pilot (tuyệt đối không dùng demo accounts) và chạy 1 lượt smoke-test E2E trên trình duyệt thật (bao gồm reload trang).
- **Khuyến nghị trước Pilot (P1):**
  4. Tính đúng `ConditionSequenceIndex` theo vị trí thực tế trong `session.ConditionOrder` và bổ sung cột `RoleCode`, `ConditionOrder` vào M10 CSV.
  5. Làm rõ/tách biệt `SatisfactionScore` với `TrustScore` và cập nhật `docs/research/research-questions.md` bỏ `Role-aware SASRec`.

---

## 6. PILOT EXECUTION PLAN (ĐỀ XUẤT KỊCH BẢN PILOT)

- **Phân biệt phạm vi:**
  - *Thử nghiệm kỹ thuật (Technical Dry-Run):* 2–3 tài khoản nội bộ kiểm tra không lỗi HTTP 500, reload giữ tiến độ, xuất CSV sạch.
  - *Pilot nghiên cứu (Research Pilot — cần người hướng dẫn phê duyệt):* 6–9 người tham gia thật (2–3 người/vai trò `LEADERSHIP`, `LECTURER`, `STUDENT` để phủ đều 3 thứ tự Latin Square `D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1` trên mỗi vai trò; không ấn định cỡ mẫu Main Study khi chưa có power analysis & phê duyệt).
- **Quy trình thực hiện dự kiến (~25–35 phút/người):**
  1. Đăng nhập tài khoản nghiên cứu thật đã xác thực email (5 phút hướng dẫn + xác nhận consent).
  2. Mở `ExperimentModal`, chọn `Phase: PILOT`, chọn `ConditionOrder` được phân công theo Latin Square, xác nhận cấu hình `ShowExplanations`.
  3. Thực hiện tuần tự 3 điều kiện theo đúng thứ tự `ConditionOrder`: tại mỗi điều kiện thực hiện hết bộ task của vai trò (`T1–T4` / `LEAD_T1–T2` / `STU_T1–T2`) rồi nộp ngay khảo sát SUS + Raw NASA-TLX + Trust cho đúng điều kiện đó.
  4. Bấm **"Hoàn tất phiên"** (hoặc hệ thống tự chuyển `COMPLETED` khi đủ Mức A + 3 khảo sát).
- **Tình huống lỗi cần theo dõi:** Thời gian đo bị gián đoạn khi reload, người tham gia quên đổi điều kiện trước khi làm task, nhầm lẫn câu hỏi đảo chiều SUS (câu chẵn), lỗi mạng khi submit đồng thời.
- **Tiêu chí Pilot thành công & chuyển sang MAIN:**
  - 100% phiên Pilot hoàn tất đủ Mức A (`Status = COMPLETED`) không phát sinh HTTP 500 hay mất dữ liệu sau reload.
  - Xuất dữ liệu `phase=PILOT` (results, surveys, feedbacks) sạch, 0 orphan FK, 0 duplicate, `ConditionOrder` cân bằng.
  - Phản hồi định tính từ Pilot xác nhận đề bài task và câu hỏi khảo sát rõ ràng, thời lượng phù hợp.

---

## 7. NHỮNG VẤN ĐỀ CẦN NGƯỜI HƯỚNG DẪN NGHIÊN CỨU PHÊ DUYỆT

1. Phê duyệt cập nhật chính thức `docs/research/research-questions.md` (RQ2/H2 từ `Role-aware SASRec` sang `HybridWeightedRanking` & `RecencyAwareRanking`, và bổ sung chính thức RQ4/H4 về Explainability).
2. Phê duyệt số lượng task giữa các vai trò (giữ 4/2/2 hay cân bằng số task cho `LEADERSHIP` và `STUDENT`).
3. Phê duyệt cách xử lý `SatisfactionScore` (tách thang đo riêng hay chính thức ghi nhận đánh giá sự hài lòng thông qua SUS + Trust).
4. Phê duyệt quy mô, đối tượng, phân bổ Latin Square của Pilot và cỡ mẫu Main Study.

---

## 8. ĐỀ XUẤT PHASE 3 TIẾP THEO (CHỜ PHÊ DUYỆT)

1. **Bước 3.1 (Pilot Technical Blockers):** Nối `showExplanations` vào `RecommendationCard.tsx`, sửa `ConditionSequenceIndex` theo `ConditionOrder`, thêm `RoleCode`/`ConditionOrder` vào M10 CSV, cập nhật tài liệu nghiên cứu.
2. **Bước 3.2 (Analysis Pipeline):** Cập nhật Python pipeline (`data_extractor.py`, `data_validator.py`) hỗ trợ `ExperimentPhase`/`ShowExplanations` và bổ sung script tính `MRR`/`NDCG`/`Precision@K`.
3. **Bước 3.3 (Pilot Rollout):** Áp dụng migration UP lên DB triển khai Pilot, chạy Technical Dry-Run trên trình duyệt, sau đó tiến hành Research Pilot.

---

## 9. BẢNG TỔNG HỢP KẾT QUẢ AUDIT

| Nhóm | PASS | PARTIAL | FAIL | NOT VERIFIED |
|---|---:|---:|---:|---:|
| A – Experiment Design | 8 | 1 | 1 | 0 |
| B – Experiment Lifecycle | 8 | 1 | 0 | 0 |
| C – Pilot Readiness | 2 | 3 | 0 | 0 |
| D – Export & Analysis | 3 | 2 | 1 | 0 |
| E – Research Design | 2 | 2 | 1 | 1 |
| F – Pilot Plan | 1 | 1 | 0 | 1 |
| **TỔNG CỘNG (39 tiêu chí)** | **24** | **10** | **3** | **2** |
