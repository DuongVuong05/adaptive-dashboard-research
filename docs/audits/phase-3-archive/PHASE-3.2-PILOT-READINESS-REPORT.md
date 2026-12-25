# PHASE 3.2 – PILOT READINESS VALIDATION REPORT

**Dự án:** Adaptive Dashboard Research  
**Chế độ thực hiện:** **VALIDATION + READ-ONLY AUDIT** — 0 file source code bị sửa, 0 migration chạy lên live DB, 0 thay đổi `.env` hay cấu hình thật, 0 Git commit/push.  
**Database kiểm thử đã xác minh:** `adaptive_dashboard_test_isolated` (`127.0.0.1:5443`, container `adaptive-dashboard-postgres-test`, volume `adaptive_dashboard_test_data`).

---

## A. EXECUTIVE SUMMARY

| Tổng số tiêu chí | PASS | PARTIAL | FAIL | NOT VERIFIED | Kết luận Pilot Go/No-Go |
|---:|---:|---:|---:|---:|---|
| **20** | **13** | **4** | **0** | **3** | **CONDITIONAL GO** |

- **Sẵn sàng kỹ thuật (Backend / API / DB Schema trên Isolated Test DB):** **READY** (63/63 automated tests PASS, 0 FAIL, 0 SKIPPED; Backend & Frontend build PASS `0 Error(s)`).
- **Sẵn sàng dữ liệu & Live DB:** **PENDING** (Migration Phase 1/2 & Group A chưa áp dụng lên `adaptive_dashboard_db` live).
- **Sẵn sàng giao diện thực tế (Browser E2E):** **NOT VERIFIED** (chưa chạy lượt Technical Dry-Run trên trình duyệt thật và chưa mở CSV trên Excel).
- **Sẵn sàng học thuật / nghiên cứu:** **PENDING SUPERVISOR DECISIONS** (6 câu hỏi học thuật chờ người hướng dẫn phê duyệt).
- **Được phép triển khai Pilot ngay lúc này chưa:** **CHƯA — CONDITIONAL GO** (chỉ được chạy Pilot sau khi hoàn tất 3 điều kiện bắt buộc ở Mục F).

---

## B. DETAILED VALIDATION (20 TIÊU CHÍ)

| ID | Nội dung kiểm tra | Trạng thái | Bằng chứng thực tế | File / Method / API | Rủi ro | Hướng xử lý |
|---|---|---|---|---|---|---|
| **VAL-01** | `ShowExplanations` lưu & trả từ Backend API | **PASS** | `Integration05`, `Integration06` PASS trên `adaptive_dashboard_test_isolated` với `showExplanations = false` và `true`. | `ExperimentsController.StartSession`, `GetMySurveyStatus` | Không | Đã hoàn thiện. |
| **VAL-02** | `ShowExplanations` ON/OFF trên `RecommendationCard` & ngoài Experiment | **PARTIAL** | Code xác nhận `DashboardContext.tsx` mặc định `true` ngoài session, đồng bộ `GetMySurveyStatus` khi reload; `RecommendationCard.tsx:354-558` chỉ ẩn Explanation + P7.1, giữ nguyên Like/Dislike/Preview/Accept/Reject; `tsc -b && vite build` PASS. Chưa chạy kiểm tra DOM/visual trên trình duyệt thật. | `DashboardContext.tsx`, `RecommendationCard.tsx`, `ExperimentModal.tsx` | Rủi ro nhỏ ở runtime UI khi chuyển phiên hoặc logout/login | Chạy Browser Technical Dry-Run (Mục 10). |
| **VAL-03** | `ConditionOrder` & `ConditionSequenceIndex` (6 thứ tự + lỗi) | **PASS** | `Unit10` PASS (test `D0,D1,D2`, `D2->D0->D1`, `D1,D2,D0` + null/rỗng/thiếu/trùng/sai condition); `Integration06` PASS trên PostgreSQL thật (`D2->D0->D1` → `D2=1, D0=2, D1=3`; `D1->D2->D0` → `D1=1`; `D0->D0->D2` → `400`). Truy vấn `SELECT` trực tiếp trên `adaptive_dashboard_test_isolated` xác nhận bản ghi mới đúng 100% và 2 bản ghi lịch sử cũ trước 3.1A được bảo toàn không bị tự ý sửa. | `ExperimentsController.TryResolveConditionSequenceIndex`, `SubmitResult` | Không | Đã hoàn thiện. |
| **VAL-04** | Start session & lấy task theo `RoleId` | **PASS** | `Integration01–06`, `Test02–05` PASS; `SELECT` xác nhận 8 task active đúng theo `RoleId` (`LECTURER`: 4, `LEADERSHIP`: 2, `STUDENT`: 2). | `POST /api/experiments/sessions`, `GET /api/experiments/tasks` | Không | Đã hoàn thiện. |
| **VAL-05** | Multi-condition `D0/D1/D2` task & survey riêng + `409` duplicate | **PASS** | `Integration01`, `Integration02`, `Test04` PASS; composite unique indexes `(SessionId, TaskId, Condition)` & `IX_ExperimentSurveyResponses_Session_Condition`. | `POST /api/experiments/results`, `POST /api/experiments/sessions/{id}/survey` | Không | Đã hoàn thiện. |
| **VAL-06** | Complete Mức A, `409` thiếu task/survey & idempotent `CompletedAt` | **PASS** | `Unit02–03`, `Integration01`, `Integration02`, `Integration04` PASS: thiếu task/survey trả `409` kèm `missingTasks` & `missingSurveyConditions`; gọi `/complete` nhiều lần trả `200` giữ nguyên `CompletedAt`. | `EvaluateSessionCompletionReadiness`, `POST /api/experiments/sessions/{id}/complete` | Không | Đã hoàn thiện. |
| **VAL-07** | `ABORTED` protection & concurrency `SELECT ... FOR UPDATE` | **PASS** | `Unit08`, `Integration02`, `Integration04` (`Task.WhenAll(SubmitResult, SubmitSurvey)`) PASS: không kẹt `IN_PROGRESS`, `ABORTED` không bị ghi đè (`409`). | `BeginSessionSerializedTransactionAsync`, `ExperimentsController.cs` | Không | Đã hoàn thiện. |
| **VAL-08** | Quyền sở hữu phiên (`403`) & cách ly `GetMySurveyStatus` | **PASS** | `Integration02`, `Integration05`, `Test05` PASS: User B không đọc/sửa/complete được phiên của User A (`403`), `/sessions/me/survey-status` không lộ phiên user khác. | `VerifySessionAccessAsync`, `GetMySurveyStatus` | Không | Đã hoàn thiện. |
| **VAL-09** | M10 CSV (`results` & `surveys`) có `RoleCode`, `ConditionOrder`, filter `PILOT`/`MAIN`, UTF-8 BOM | **PASS** | `Integration06`, `Test06`, `Phase2UnitTests` PASS: header có `RoleCode,ConditionOrder` cùng mọi cột cũ, lọc `phase`, phân tách nhiều role/session/condition, không nhân bản, có UTF-8 BOM. | `GET /api/experiments/metrics?format=csv&dataset=results\|surveys` | Không | Đã hoàn thiện. |
| **VAL-10** | M10 CSV cột `ConditionSequenceIndex` & kiểm tra mở bằng Excel | **PARTIAL** | `rawResults` JSON có `conditionSequenceIndex` (`ExperimentsController.cs:1477`), nhưng header CSV `dataset=results` hiện chưa xuất cột `ConditionSequenceIndex`; chưa mở file thực tế bằng Microsoft Excel. | `ExperimentsController.GetMetrics:1602-1622` | Thiếu cột `ConditionSequenceIndex` trực tiếp trên CSV (vẫn suy ra được từ `ConditionOrder` + `Condition`) | Có thể bổ sung cột CSV nếu cần & mở kiểm tra trên Excel trước Pilot. |
| **VAL-11** | RBAC 4 vai trò (`ADMIN`, `LEADERSHIP`, `LECTURER`, `STUDENT`) & Data Isolation | **PASS** | `Phase1RbacDataScopeTests` `Scenario01–08` (8/8 PASS) + `RealAccountAndSecurityUnitTests` (13/13 PASS) chạy qua JWT middleware + `[Authorize]` + PostgreSQL thật. | `DashboardController`, `StudentImportController`, `AdminAccountController`, `Program.cs:161-191` | Không | Đã hoàn thiện. |
| **VAL-12** | Pseudonymization (`ParticipantCode`) & không lộ PII | **PASS** | `ExperimentSubjectMappings` tách PII; M10 chỉ cấp quyền `LEADERSHIP,ADMIN` và chỉ xuất `ParticipantCode`. | `ExperimentsController.GetMetrics`, `ExperimentSubjectMapping` | Không | Đã hoàn thiện. |
| **VAL-13** | Migration & Schema trên Isolated Test DB | **PASS** | `adaptive_dashboard_test_isolated` áp dụng thành công 4 script (`schema.sql`, `000_Baseline`, `000_Prerequisite_Up`, `001_GroupA_Up`), `Unit01`, `Unit06`, `Unit07` PASS (0 DDL tại startup). | `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/` | Lỗi encoding nếu dùng PowerShell 5.1 `Get-Content` pipe | Luôn dùng `psql -f` (UTF-8) khi áp dụng lên Live DB. |
| **VAL-14** | Đồng bộ `research-questions.md` & `system-architecture.md` | **PASS** | Đã ghi rõ **Role-aware Hybrid Weighted Ranking** (`A3 = 0.4R + 0.4I + 0.2E`), **Recency-aware Decay** (half-life 7 ngày), khẳng định `SASRec`/Deep Learning chưa triển khai, không sửa câu chữ RQ/H gốc. | `docs/research/research-questions.md`, `docs/architecture/system-architecture.md` | Không | Đã hoàn thiện. |
| **VAL-15** | Backend Build, Frontend Build & 63/63 Automated Tests | **PASS** | `dotnet build` (`0 Error(s)`), `tsc -b && vite build` (`0 Error(s)`), `dotnet test` **63/63 PASS, 0 FAIL, 0 SKIPPED**. | `AdaptiveDashboard.sln`, `frontend/package.json` | Không | Đã hoàn thiện. |
| **VAL-16** | Tài liệu kiến trúc phụ & Offline Ranking Metrics (`MRR`/`NDCG`/`Precision@K`) | **PARTIAL** | `docs/architecture/database-schema.md:101` và `docs/architecture/frontend-design.md:10,52` vẫn còn nhắc `RoleAwareSASRec`/`SASRec`; chưa có script Python tính offline `MRR`/`NDCG`/`Precision@K`. | `docs/architecture/database-schema.md`, `docs/architecture/frontend-design.md`, `scripts/` | Sai lệch nhỏ ở 2 tài liệu kiến trúc phụ; chưa có script tính RQ2 offline | Cập nhật 2 file kiến trúc phụ & bổ sung script Python ở bước Analysis (Phase 3.3). |
| **VAL-17** | 6 Quyết định học thuật chờ người hướng dẫn | **PARTIAL** | Chưa có xác nhận chính thức từ người hướng dẫn (chi tiết tại Mục E). | `ExperimentsController.cs:908`, `ExperimentTasks`, `research-questions.md` | Ảnh hưởng thiết kế thống kê Main Study | Trình bảng Mục E xin phê duyệt trước khi mở Pilot nghiên cứu. |
| **VAL-18** | Browser Technical Dry-Run (UI end-to-end + reload + logout/login) | **NOT VERIFIED** | Chưa chạy dev server kết nối isolated DB để thao tác trực tiếp trên trình duyệt thật (bảo toàn nguyên tắc không sửa cấu hình môi trường trong Phase 3.2). | `ExperimentModal.tsx`, `RecommendationCard.tsx`, `ResearchDashboardView.tsx` | Có thể còn lỗi UX nhỏ trên trình duyệt thật | Thực hiện 1 lượt Technical Dry-Run thủ công bằng tài khoản test trước Pilot. |
| **VAL-19** | Migration UP trên PostgreSQL Live (`adaptive_dashboard_db`) | **NOT VERIFIED** | Bị cấm thực thi migration lên live DB trong Phase 3.2. | `adaptive_dashboard_db` (`127.0.0.1:5442`) | Live DB sẽ thiếu cột/index mới nếu chạy Backend bản mới trước khi migrate | Thực hiện theo kế hoạch Mục D sau khi được phê duyệt. |
| **VAL-20** | Mở thực tế file M10 CSV bằng Microsoft Excel | **NOT VERIFIED** | Đã xác minh UTF-8 BOM + RFC-4180 escaping ở mức unit/integration test (`Phase2UnitTests`, `Integration06`), chưa mở trực tiếp bằng phần mềm Excel. | `ExperimentsController.EscapeCsv`, `GetMetrics` | Rủi ro rất thấp | Tải và mở 2 file CSV (`results`, `surveys`) bằng Excel trong lượt Technical Dry-Run. |

---

## C. TEST RESULTS

- **Database sử dụng:** `adaptive_dashboard_test_isolated` (`Host=127.0.0.1;Port=5443;Username=adaptive_test_user` — **0 kết nối tới `adaptive_dashboard_db`**).
- **Lệnh chạy kiểm thử:**
  ```powershell
  dotnet test backend\AdaptiveDashboard.Tests\AdaptiveDashboard.Tests.csproj --no-build --filter "FullyQualifiedName~Phase1UnitTests|FullyQualifiedName~Phase2UnitTests|FullyQualifiedName~Phase2GroupATests|FullyQualifiedName~Phase1RbacDataScopeTests|FullyQualifiedName~RealAccountAndSecurityUnitTests|FullyQualifiedName~ExperimentEvaluationP7Tests" --verbosity normal -- xUnit.ParallelizeTestCollections=false
  ```
- **Tổng số test:** **63** — **Passed: 63 / Failed: 0 / Skipped: 0** (100%, 35.88s).
  - `Phase2GroupATests` (`Unit01–Unit10`, `Integration01–06`): **16/16 PASS**
  - `Phase1RbacDataScopeTests` (`Scenario01–08`): **8/8 PASS**
  - `ExperimentEvaluationP7Tests` (`Test01–06`): **6/6 PASS**
  - `Phase1UnitTests` (16) + `Phase2UnitTests` (4) + `RealAccountAndSecurityUnitTests` (13): **33/33 PASS**
- **Backend build:** **PASS** (`0 Error(s)`).
- **Frontend build (`tsc -b && vite build`):** **PASS** (`0 Error(s)`).
- **Browser Technical Dry-Run:** **NOT VERIFIED** (xem hướng dẫn chạy thủ công trong bước tiếp theo).

---

## D. MIGRATION READINESS (CHỈ PHÂN TÍCH — KHÔNG THỰC THI)

1. **Các migration hiện có trong `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/`:**
   - `000_Preflight_InspectSchemaAndData.sql` (read-only)
   - `000_Baseline_P2_P7_Security_Bootstrap.sql` (chỉ cho DB mới sạch)
   - `000_Phase1_Phase2_PrerequisiteSchema_Up.sql` & `_Down.sql`
   - `001_GroupA_MultiConditionSurveys_Up.sql` & `_Down.sql`
2. **Đã áp dụng trên `adaptive_dashboard_test_isolated`:** `backend/schema.sql`, `000_Baseline`, `000_Prerequisite_Up`, `001_GroupA_Up` (`COMMIT`, 0 lỗi).
3. **Chưa áp dụng trên Live DB (`adaptive_dashboard_db`):** `000_Phase1_Phase2_PrerequisiteSchema_Up.sql` và `001_GroupA_MultiConditionSurveys_Up.sql`.
4. **Thứ tự áp dụng đề xuất trên Live DB (khi được phê duyệt):**
   1. Backup đầy đủ: `pg_dump -U adaptive_user -h 127.0.0.1 -p 5442 -d adaptive_dashboard_db -F c -f adaptive_dashboard_db_pre_pilot.dump`
   2. Chạy preflight read-only: `psql -f 000_Preflight_InspectSchemaAndData.sql` (xác nhận 0 invalid condition, 0 duplicate `(SessionId, Condition)`).
   3. Chạy `psql -v ON_ERROR_STOP=1 -f 000_Phase1_Phase2_PrerequisiteSchema_Up.sql` (tránh pipe PowerShell `Get-Content`).
   4. Chạy `psql -v ON_ERROR_STOP=1 -f 001_GroupA_MultiConditionSurveys_Up.sql`.
   5. Chạy lại `000_Preflight_InspectSchemaAndData.sql` xác nhận đủ cột (`ExperimentPhase`, `ShowExplanations`), `CK_ExperimentSurveyResponses_EvaluatedCondition`, `IX_ExperimentSurveyResponses_Session_Condition`.
5. **Rủi ro mất dữ liệu / xung đột:** Rất thấp (chỉ thêm cột có DEFAULT và nới lỏng unique index từ 1–1 sang 1–N; không `DROP TABLE`, không `DELETE`).
6. **Phương án rollback:** Chạy `001_GroupA_MultiConditionSurveys_Down.sql` (tự chặn bằng `RAISE EXCEPTION` nếu đã có phiên `> 1` khảo sát, tuyệt đối không xóa dữ liệu) hoặc khôi phục từ file `pg_dump`.

---

## E. SUPERVISOR DECISIONS (6 VẤN ĐỀ HỌC THUẬT CHỜ PHÊ DUYỆT)

| # | Vấn đề | Hiện trạng Implementation | Ảnh hưởng đến nghiên cứu | Câu hỏi cần hỏi người hướng dẫn | Đề xuất phương án (chưa áp dụng) |
|---|---|---|---|---|---|
| 1 | `TrustScore` vs `SatisfactionScore` | `ExperimentsController.cs:908` gán `session.SatisfactionScore = computedTrust` (trùng nhau). | Nguy cơ nhầm lẫn khái niệm khi báo cáo thống kê Satisfaction và Trust. | `TrustScore` và `SatisfactionScore` có phải hai biến độc lập cần bảng hỏi riêng không? | Tách bỏ gán trùng hoặc dùng thang đo Satisfaction 1–5 riêng biệt; nếu không cần thì thống nhất báo cáo bằng SUS + Trust. |
| 2 | Số lượng task theo vai trò | `LECTURER`: 4 task (`T1–T4`), `LEADERSHIP`: 2 (`LEAD_T1–T2`), `STUDENT`: 2 (`STU_T1–T2`). | Tổng thời lượng thực nghiệm của Lecturer gấp đôi Leadership/Student. | Số lượng task theo role giữ 4/2/2 hay cần cân bằng? | Giữ 4/2/2 nếu phù hợp phạm vi từng vai trò, hoặc bổ sung 2 task cho Leadership/Student trước Main Study. |
| 3 | Phân bổ `ConditionOrder` (Latin Square) | `ExperimentModal` có 3 preset (`D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`), mặc định `D0->D1->D2` (chọn tay). | Nếu người tham gia để mặc định sẽ phát sinh order/learning effect. | Có bắt buộc gán tự động Latin Square ở Backend cho từng participant không? | Pilot có thể phân công thủ công theo bảng điều phối; Main Study nên bật tự động gán vòng xoay Latin Square ở Backend. |
| 4 | Quy mô Pilot | Hệ thống hỗ trợ lọc `ExperimentPhase = PILOT`. | Đảm bảo đủ độ phủ vai trò & thứ tự điều kiện mà không lãng phí mẫu. | Quy mô Pilot dự kiến là bao nhiêu người/vai trò? | Đề xuất 6–9 người (2–3 người/vai trò phủ 3 thứ tự Latin Square). |
| 5 | Tiêu chí chuyển Pilot → Main Study | Chưa chốt văn bản tiêu chí chính thức. | Quyết định thời điểm đóng Pilot và khóa phiên bản phần mềm. | Tiêu chí nào bắt buộc để chuyển từ Pilot sang Main Study? | 100% phiên Pilot `COMPLETED`, 0 lỗi HTTP 500/mất tiến độ khi reload, CSV sạch 0 orphan/duplicate, đề bài rõ ràng. |
| 6 | Câu chữ RQ2 / H2 trong `research-questions.md` | RQ2/H2 gốc vẫn ghi `Role-aware SASRec`; Mục 4 đã bổ sung đối chiếu thuật toán thực tế (`HybridWeightedRanking` & `RecencyAwareRanking`). | Tính nhất quán học thuật giữa đề cương và hệ thống minh chứng. | Có phê duyệt sửa nguyên văn RQ2/H2 sang thuật toán thực tế đang triển khai không? | Cập nhật RQ2/H2 phản ánh `HybridWeightedRanking` (`A3`) & `RecencyAwareRanking` và bổ sung RQ4/H4 về Explainability. |

---

## F. PILOT GO / NO-GO & DANH SÁCH VIỆC TIẾP THEO

### Kết luận: **`CONDITIONAL GO`**

Hệ thống **đã đạt độ chín kỹ thuật ở tầng Backend/API/Database** (63/63 tests PASS, 0 FAIL, 0 SKIPPED), nhưng **chỉ được phép chạy Pilot sau khi hoàn tất 3 điều kiện bắt buộc sau** (xếp theo ưu tiên):

1. **[P0 – Bắt buộc] Browser Technical Dry-Run & Excel CSV Check (`VAL-02`, `VAL-18`, `VAL-20`):**
   - Khởi chạy Backend + Frontend trỏ vào `adaptive_dashboard_test_isolated` (`127.0.0.1:5443`), đăng nhập bằng tài khoản test (`ISO_STU_001`, `iso.leader.test`), chạy đủ 1 lượt: tạo phiên `PILOT` (`ShowExplanations = false` rồi `true`), kiểm tra ẩn/hiện giải thích trên `RecommendationCard`, làm task `D0`, reload trang xác nhận không mất tiến độ, nộp survey `D0/D1/D2`, bấm hoàn tất phiên, đăng nhập `iso.leader.test` tải 2 file M10 CSV và mở kiểm tra trên Excel.
2. **[P0 – Bắt buộc] Phê duyệt 6 câu hỏi học thuật (Mục E) từ người hướng dẫn nghiên cứu.**
3. **[P0 – Bắt buộc trước Pilot trên môi trường triển khai] Backup & áp dụng 2 script Migration UP** (`000_Phase1_Phase2_PrerequisiteSchema_Up.sql`, `001_GroupA_MultiConditionSurveys_Up.sql`) lên database triển khai Pilot bằng `psql -f` (UTF-8), kèm tạo tài khoản nghiên cứu thật độc lập (không dùng demo accounts).
4. **[P1 – Khuyến nghị trước Main Study]:** Thêm cột `ConditionSequenceIndex` vào M10 CSV `dataset=results`, cập nhật 2 file tài liệu kiến trúc phụ (`database-schema.md`, `frontend-design.md`) bỏ `SASRec`, và hoàn thiện Python script tính offline ranking metrics (`MRR`/`NDCG`/`Precision@K`).
