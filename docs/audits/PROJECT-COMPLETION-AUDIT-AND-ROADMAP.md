# PROJECT COMPLETION AUDIT & REMEDIATION ROADMAP
## Dự án: AdaptiveDashboardResearch

- **Ngày kiểm toán:** 11/12/2026
- **Chế độ thực hiện:** **STRICT READ-ONLY AUDIT** (Không chỉnh sửa mã nguồn, không chạy migration, không thay đổi database/container, không cài đặt package, không commit/push).
- **Vai trò kiểm toán:** Senior Software Architect, Senior Backend/Frontend/AI Engineer & Research Methodology Reviewer.
- **Tài liệu đối chiếu:** `Ke_hoach_NCKH_Adaptive_Dashboard.md`, `README.md`, mã nguồn hiện tại (`backend/`, `frontend/`, `ai-service/`, `scripts/`), tài liệu nghiên cứu (`docs/`), dữ liệu/kết quả (`data/`, `results/`), và kết quả chạy kiểm thử/build an toàn trực tiếp.

---

## 1. Executive Summary

Dự án **AdaptiveDashboardResearch** đã xây dựng được một nền tảng phần mềm có kiến trúc tốt (ASP.NET Core .NET 10 Modular Monolith, PostgreSQL + EF Core, React 19 + TypeScript, RBAC chặt chẽ ở tầng DB, đủ 15 widget `W01–W15`, đủ 6 thuật toán xếp hạng `A0–A3`, `RECENCY_AWARE`, `POPULARITY`, và thư viện đánh giá thống kê Python Phase 4.3 đạt `25/25 pytest PASS` trên dữ liệu tổng hợp).

Tuy nhiên, đối chiếu trực tiếp trên mã nguồn hiện tại cho thấy **toàn bộ 6 lỗi nghiêm trọng từ đợt Senior Review trước đều VẪN CÒN TỒN TẠI** và tạo thành các rào cản cứng (**BLOCKER**) đối với tính hợp lệ khoa học (internal/construct validity) lẫn khả năng tái lập hệ thống:

1. **D0 và D1 trả về bố cục giống hệt nhau** trên dữ liệu seed (`RolePriorityOrder` trùng thứ tự `Widget.Code ASC`), làm vô hiệu hóa so sánh `D0 vs D1` (RQ1/H1).
2. **Thiếu hoàn toàn Informed Consent UI và Tracking Gate** (Backend truyền `requireResearchConsent: false`, Frontend không dùng `researchConsent`), vi phạm đạo đức nghiên cứu.
3. **`ExperimentModal` che toàn màn hình khi đang tính giờ tác vụ**, đồng thời **`clickCount` đếm ký tự gõ trong ô đáp án** thay vì click thật trên Dashboard, và **`dwellTimeMs` gán nhầm sang widget kế tiếp**.
4. **Đứt gãy giữa P8.1 ETL và thư viện đánh giá Phase 4.3:** `data_cleaner.py` vẫn chứa **Target Leakage (rò rỉ nhãn vòng tròn)** từ `UserPreferences`/`IsPinned`; `data_validator.py` từ chối `D2_OFF`/`D2_ON`; chưa có CLI runner, train/test split hay biểu đồ `matplotlib`.
5. **Khởi tạo Docker mới không tái lập được schema Phase 4.3** (`backend/schema.sql` cũ, các SQL migration `000–006` không tự áp dụng).
6. **Chưa có dữ liệu Pilot (5–8) hay Main (24–36) thật**, `literature-review.md` (0 trích dẫn, vẫn đề xuất `SASRec`) và `experiment-plan.md` mâu thuẫn với Phase 4.3, và **5 quyết định cốt lõi (`QD-1..QD-5`) vẫn `PENDING GVHD APPROVAL`**.

### Chỉ số tổng hợp nhanh

| Chỉ số | Tỷ lệ ước lượng | Trạng thái cổng (Gate) |
|---|---:|---|
| **Software Completion Percentage** | **64.7%** *(khoảng tin cậy ~61%–67%)* | CHƯA HOÀN THIỆN |
| **Pre-Pilot Readiness Percentage** | **40.0%** *(4.0 / 10 tiêu chí)* | **BLOCKED** |
| **Research Completion Percentage** | **30.0%** | **NOT READY** |
| **Overall Project Completion Percentage** | **55.3%** | **BLOCKED** |

> **Đánh giá cuối cùng:** **BLOCKED** — Không được phép triển khai Pilot Study hoặc Main Study trước khi hoàn tất **Phase A (Critical Remediation)** và được GVHD phê duyệt gói `QD-1..QD-5`.

---

## 2. Current Project Status (Xác minh trực tiếp trên mã nguồn & kiểm thử)

### 2.1. Kết quả kiểm tra Build & Automated Tests (Read-Only Verification)

| Thành phần | Lệnh kiểm tra | PASS | FAIL | SKIPPED | BLOCKED | Ghi chú xác minh |
|---|---|---:|---:|---:|---:|---|
| **Backend (`AdaptiveDashboard.Tests`)** | `dotnet test --no-restore --verbosity minimal` | **65** | **0** *(lỗi logic)* | **105** | **82** | 65 pure unit tests PASS. 82 integration tests bị **BLOCKED (fail-closed)** do chưa có `ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION` (thiết kế an toàn đúng). 105 tests bị `[Fact(Skip)]` (chủ yếu do legacy demo accounts bị vô hiệu hóa). Build có cảnh báo bảo mật NuGet `NU1902`/`NU1903` (`System.Security.Cryptography.Pkcs 10.0.0`). |
| **Frontend (`frontend/`)** | `npm --prefix frontend run build` (`tsc -b && vite build`) | **1** *(build)* | **0** | **0** | **0** | TypeScript & Vite build sạch (`10.43s`, bundle `643.85 kB`). **0 automated unit/component/E2E tests** (không có `vitest`/`jest`/`playwright`). |
| **Python Evaluation (`ai-service/tests`)** | `pytest ai-service/tests -v` | **25** | **0** | **0** | **0** | `25/25 PASS` (`30.03s`) trên dữ liệu tổng hợp `golden_datasets.py` (`test_ranking_metrics.py`, `test_statistical_analysis.py`, `test_user_acceptance_metrics.py`). **0 tests** cho P8.1 ETL (`data_extractor.py`, `data_cleaner.py`, `data_validator.py`). |

### 2.2. Thực trạng Dữ liệu & Kết quả (`data/` và `results/`)
- `data/raw/ExperimentSessions.csv`: chỉ có **9 dòng legacy/integration-test** (1 dòng seed cũ `EXP_P001` gắn nhãn sai `ModelEvaluated = RoleAwareSASRec`, 8 dòng test tự động hoàn thành trong `0.7–0.9s`, chỉ trên `D2`/`STU_T1`).
- `data/processed/experiment_dataset.csv` và `survey_dataset.csv`: mỗi file chỉ có **3 dòng** (tất cả đều `D2`, **0 dòng `D0`/`D1`**).
- `data/raw/WidgetFeedbacks.csv`: **0 dòng** (`2` bytes).
- `data/processed/ranking_dataset.csv`: `419` dòng sinh từ pipeline có **Target Leakage** (`85.1%` `rel=3` từ `MeaningfulInteractionCount`, `96.9%` `rel=2` từ `IsPinned`) và lỗi UTF-8 mojibake ở `WidgetTitle`.
- `results/`: chỉ có duy nhất `results/P8-DATA-QUALITY-REPORT.md` (ngày 25/11/2026) xác nhận **0 người tham gia hoàn chỉnh cặp D0/D1/D2**, **0 phiên Pilot**, **0 biểu đồ/bảng thống kê**.

---

## 3. Bảng tiến độ chi tiết theo 8 nhóm

### Quy ước trạng thái phân loại
- **VERIFIED:** Đã triển khai, tích hợp đầu-cuối và có bằng chứng test/build xác nhận hoạt động đúng.
- **PARTIALLY VERIFIED:** Đã triển khai và pass một phần (ví dụ unit test), nhưng còn lỗi tích hợp hoặc thiếu test trên môi trường thực.
- **IMPLEMENTED (UNVERIFIED / UNWIRED):** Đã có code/file nhưng chưa nối vào pipeline/UI hoặc chưa được kiểm chứng.
- **BLOCKED:** Có lỗi nghiêm trọng phá vỡ tính đúng đắn hoặc phụ thuộc quyết định bên ngoài (GVHD).
- **NOT IMPLEMENTED:** Chưa có mã nguồn hoặc tài liệu tương ứng.

| Nhóm | Trọng số | Hoàn thành | Còn lại | Trạng thái chính | Bằng chứng cốt lõi |
|---|---:|---:|---:|---|---|
| **1. Backend** | 16% | **72%** | **28%** | PARTIALLY VERIFIED | 50+ API endpoints, RBAC DB-verified, `65` unit tests PASS; nhưng còn `D0==D1` (Critical), thiếu Consent gate/API (`requireResearchConsent: false`), `DashboardController` chưa khóa `CurrentCondition`, `DwellTimeMs` chưa chặn trần, `82` integration tests chưa chạy trên DB test cô lập & `105` skipped. |
| **2. Frontend** | 15% | **62%** | **38%** | PARTIALLY VERIFIED | Build PASS, 15 widget dùng API thật, RGL + Preview/Accept/Reject/Undo + M10 CSV; nhưng thiếu Consent UI, `ExperimentModal` che kín màn hình, `clickCount`/`dwellTimeMs` sai, lỗi batching React 19 khi autosave, thiếu `recharts`, thiếu rating 1–5 sao, `RoleSubView` dùng mock cứng, `0` frontend tests. |
| **3. Database** | 10% | **74%** | **26%** | PARTIALLY VERIFIED | Đủ 12 bảng nghiên cứu + 5 bảng nghiệp vụ + 16 file SQL migrations `000–006` (có Up/Down); nhưng `DatabaseSeeder.cs` gán `RolePriorityOrder == Widget.Code ASC` (gây `D0==D1`), `schema.sql` lệch pha với `000–006`, thiếu `AlgorithmVersion` trên `UserInteractions`. |
| **4. Ranking / AI** | 12% | **73%** | **27%** | PARTIALLY VERIFIED | Đủ 6 thuật toán (`A0–A3`, `RECENCY_AWARE`, `POPULARITY`), xử lý thiếu Explicit trung tính (`0.5`), không hardcode A/B; nhưng thiếu ngưỡng cold-start, `Explanation` sai lệch yếu tố & sàn `50%`, rò rỉ điểm ở `D2_OFF` (`FIND-A-03`), `HIDE` bị sàn `0.0`, chưa có test phân kỳ A/B. |
| **5. Python Pipeline** | 12% | **42%** | **58%** | BLOCKED | 3 module Phase 4.3 (`ranking_metrics`, `user_acceptance_metrics`, `statistical_analysis`) pass `25/25 pytest` trên golden data; nhưng **không được export/gọi bởi CLI**, P8.1 ETL (`data_cleaner.py`) có **Target Leakage**, `data_validator.py` từ chối `D2_OFF`/`D2_ON`, thiếu train/test split, thiếu `matplotlib`/`pytest` trong `requirements.txt`, thiếu McNemar/LMM. |
| **6. Docker / DevOps** | 8% | **65%** | **35%** | PARTIALLY VERIFIED | `docker-compose.yml` cấu hình mạng cô lập `10.88.0.0/24`, fail-fast secrets, healthcheck, readonly DB client; nhưng chạy mới `docker compose up` **không tạo được schema Phase 4.3** (`schema.sql` cũ, không chạy `000–006`), `database.py` lệch biến `POSTGRES_*` khi chạy local, `FINAL-PRE-DEPLOYMENT-AUDIT.md:118` lộ chuỗi `JWT_SECRET`. |
| **7. Research Documentation** | 12% | **45%** | **55%** | BLOCKED | Bộ tài liệu kỹ thuật Phase 4.2/4.3 (`PILOT-RUNBOOK`, `STEP1-GROUND-TRUTH`, `GVHD-DECISION-PACKAGE`) chi tiết; nhưng tài liệu gốc (`literature-review.md`, `problem-statement.md`, `experiment-plan.md`) tụt hậu/mâu thuẫn Phase 4.3, `0` trích dẫn O1, còn `SASRec`, thiếu mẫu Consent, thiếu tài liệu kịch bản A/B, thiếu bản thảo báo cáo Mục XI. |
| **8. Experiment Readiness** | 15% | **18%** | **82%** | BLOCKED | Thiết kế 12-block counterbalancing, 12 tác vụ `4/4/4`, D2 Learning 180s đã có trên backend; nhưng **0 dữ liệu Pilot**, **0 dữ liệu Main**, **0 cặp D0/D1/D2**, chưa gán nhãn Ground Truth `G-03`, 5 quyết định GVHD chưa chốt, và bị chặn bởi các lỗi P0 (D0==D1, Consent, `ExperimentModal`). |
| **TỔNG CỘNG** | **100%** | **55.3%** | **44.7%** | **BLOCKED** | |

---

## 4. Software Completion Percentage & Pre-Pilot Readiness Percentage

### 4.1. Software Completion Percentage (Nhóm 1–6)
- **Phạm vi tính:** 6 nhóm kỹ thuật (`Backend 16%`, `Frontend 15%`, `Database 10%`, `Ranking/AI 12%`, `Python Pipeline 12%`, `Docker/DevOps 8%`; tổng trọng số = `73%`).
- **Công thức:**
  $$\text{Software Completion} = \frac{16(0.72) + 15(0.62) + 10(0.74) + 12(0.73) + 12(0.42) + 8(0.65)}{73} = \frac{47.22}{73} = \mathbf{64.7\%}$$
- **Giải thích độ bất định:** Do `82` integration tests của Backend chưa được chạy trên PostgreSQL test cô lập và Frontend có `0` automated tests, mức thực tế có biên sai số khoảng **61%–67%**. Không được coi là hoàn thiện phần mềm cho đến khi xử lý xong các lỗi lõi ở D0/D1, Consent, Telemetry, Python ETL và Docker schema.

### 4.2. Pre-Pilot Readiness Percentage (Cổng trước Pilot)
Đánh giá theo **10 tiêu chí bắt buộc trước khi tuyển 5–8 người tham gia Pilot** (mỗi tiêu chí 10%):

| # | Tiêu chí Pre-Pilot | Điểm | Trạng thái |
|---|---|---:|---|
| 1 | Phân biệt thực sự `D0 != D1 != D2` trên dữ liệu seed | 0.0 / 1.0 | **FAIL (BLOCKER)** |
| 2 | Informed Consent UI + Backend Tracking Gate + Opt-out | 0.0 / 1.0 | **FAIL (BLOCKER)** |
| 3 | Giao diện làm tác vụ không che Dashboard + đo đúng `DurationMs`/`ClickCount`/`DwellTimeMs` | 0.0 / 1.0 | **FAIL (BLOCKER)** |
| 4 | RBAC chặt chẽ, dữ liệu nghiệp vụ đồng nhất giữa `D0/D1/D2` | 1.0 / 1.0 | **PASS** |
| 5 | 12-block counterbalancing, 12 tác vụ `4/4/4`, D2 Learning 180s, `ExperimentPhase=PILOT` | 0.8 / 1.0 | **PARTIAL** *(thiếu khóa `CurrentCondition` ở `DashboardController`)* |
| 6 | Lưu bố cục D2 ổn định (Preview → Accept → Save → Undo) không rơi autosave | 0.5 / 1.0 | **PARTIAL** *(lỗi React 19 batching, `D2_OFF` rò rỉ điểm số)* |
| 7 | Tái lập DB sạch trên môi trường mới (`schema.sql` khớp `000–006`) | 0.2 / 1.0 | **FAIL (BLOCKER)** |
| 8 | ETL Python trích xuất và kiểm định được dữ liệu Phase 4.3 (`D2_OFF`/`D2_ON`, multi-survey) | 0.2 / 1.0 | **FAIL (BLOCKER)** |
| 9 | Pilot Runbook, tài khoản nghiên cứu ẩn danh & phiếu Consent | 0.5 / 1.0 | **PARTIAL** *(có Runbook, thiếu phiếu Consent & hướng dẫn opt-out)* |
| 10 | Phê duyệt của GVHD (`QD-1..QD-5`) & E2E smoke test vượt qua | 0.8 → **0.0** *(chưa duyệt)* / 1.0 | **BLOCKED** |
| | **Tổng Pre-Pilot Readiness** | **3.2 → ~4.0 / 10 (≈ 40% tối đa; thực tế nghiêm ngặt: 32%)** | **BLOCKED** |

*(Ghi chú: Bảng trên cho thấy dù phần mềm đạt ~64.7%, **mức sẵn sàng Pilot nghiêm ngặt chỉ đạt 32%–40%** và bị chặn cứng bởi 5 cổng FAIL/BLOCKER.)*

---

## 5. Research Completion Percentage & Overall Project Completion Percentage

### 5.1. Research Completion Percentage (Nhóm 7–8)
- **Phạm vi tính:** `Research Documentation (12%)` + `Experiment Readiness (15%)` (tổng trọng số = `27%`).
- **Công thức:**
  $$\text{Research Completion} = \frac{12(0.45) + 15(0.18)}{27} = \frac{8.10}{27} = \mathbf{30.0\%}$$
- **Cơ sở:** Thiết kế thực nghiệm Phase 4.3 rất chặt chẽ về mặt ý tưởng, nhưng chưa có phê duyệt GVHD, tài liệu nền tảng (O1/O2) chưa đạt chuẩn học thuật, và chưa thu thập được bất kỳ dữ liệu người dùng thật nào (Pilot = 0, Main = 0, Ground Truth G-03 = 0).

### 5.2. Overall Project Completion Percentage (Toàn dự án — 8 nhóm)
- **Công thức:**
  $$\text{Overall Completion} = 47.22\% + 8.10\% = \mathbf{55.3\%}$$
- **Diễn giải thẳng thắn:** Dự án đã đi được khoảng **hơn một nửa chặng đường tổng thể**, trong đó phần kỹ thuật đi nhanh hơn phần nghiên cứu. Tuy nhiên **44.7% còn lại chứa toàn bộ các mắt xích quyết định việc đề tài có được hội đồng chấp nhận hay không** (tính hợp lệ thực nghiệm, dữ liệu Pilot/Main, phân tích thống kê và báo cáo khoa học).

---

## 6. Danh sách lỗi phân loại BLOCKER / CRITICAL / MAJOR / MINOR (Kèm bằng chứng code)

### 6.1. BLOCKER (Chặn cứng Pilot & Main Study — Phá vỡ tính hợp lệ khoa học)

| Mã | Mức độ | Mô tả lỗi | Bằng chứng File, Class, Method & Dòng code |
|---|---|---|---|
| **BLK-01** | **BLOCKER** | **`D0` và `D1` tạo ra bố cục giống hệt nhau trên dữ liệu seed**, làm vô hiệu hóa RQ1/H1. `D0` sort theo `Widget.Code ASC`, `D1` sort theo `RolePriorityOrder ASC`, nhưng `DatabaseSeeder` gán `RolePriorityOrder` tăng dần đúng bằng `Widget.Code` cho cả 3 vai trò (`W01..W15`, `W05..W15`, `W10..W15`), cùng filter `RoleId` và cùng `isLocked: true`. | `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs` (`OrderWidgetsForMode` L257–272, `GetLayout` L292–371); `backend/AdaptiveDashboard.Backend/Seeding/DatabaseSeeder.cs` (L174–200) |
| **BLK-02** | **BLOCKER** | **Thiếu Informed Consent UI & Backend Tracking Gate (Vi phạm Đạo đức nghiên cứu).** Backend truyền cứng `requireResearchConsent: false` khi ghi tương tác và cập nhật `UserPreferences`; không có API bật/tắt consent; `ExcelImportService` tự gán `ResearchConsent = true`; Frontend không hề kiểm tra `researchConsent` và tự bắn event ngay khi đăng nhập. | `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs` (`LogEvent` L200, `LogBatch` L344); `backend/AdaptiveDashboard.Backend/Services/ExcelImportService.cs` (L173); `backend/AdaptiveDashboard.Backend/Services/AdaptiveDashboardDomainService.cs` (`UpdateResearchConsentAsync` L86 — unused); `frontend/src/api/types/dtos.ts` (L37); `frontend/src/context/DashboardContext.tsx` (`logInteraction` L335–385, L559) |
| **BLK-03** | **BLOCKER** | **`ExperimentModal` che toàn màn hình khi đang tính giờ & đo sai hoàn toàn `clickCount` và `dwellTimeMs`.** (1) Modal full-screen `zIndex: 9999` che kín widget; đóng rồi mở lại làm `useEffect` reset trạng thái. (2) `clickCount` chỉ tăng trong `onChange` ô nhập đáp án (đếm phím gõ), không đếm click trên widget. (3) `consumeActiveDwellTimeMs()` gán thời gian đọc widget A cho widget B được click tiếp theo; thiếu `IntersectionObserver` per-widget `VIEW`. | `frontend/src/components/modals/ExperimentModal.tsx` (L208, L404–408, L483, L578, L595, L629, L765–777, L1371, L1396); `frontend/src/context/DashboardContext.tsx` (`consumeActiveDwellTimeMs` L266–301, L341–345, L555–563) |
| **BLK-04** | **BLOCKER** | **Target Leakage (rò rỉ nhãn vòng tròn) & Temporal Leakage trong `ranking_dataset.csv`.** `GradedRelevance` và `IsRelevantBinary` được suy ra từ chính `UserPreferences` (`ImplicitScore`, `ExplicitScore`, `MeaningfulInteractionCount`), `Recommendations.Status`, `IsPinned` và join trạng thái mới nhất ngược về quá khứ — trái ngược hoàn toàn với guard `FORBIDDEN_GROUND_TRUTH_SOURCES` trong `ranking_metrics.py`. | `ai-service/evaluation/data_cleaner.py` (`_build_ranking_dataset` L288–362); `ai-service/evaluation/ranking_metrics.py` (`FORBIDDEN_GROUND_TRUTH_SOURCES` L29–41, `assert_independent_ground_truth` L424–444); `data/processed/ranking_dataset.csv` (L1–420) |
| **BLK-05** | **BLOCKER** | **P8.1 ETL không tương thích schema Phase 4.3 (`D2_OFF`/`D2_ON` bị từ chối, 100% liên kết phiên bị rơi).** `VALID_MODES = {"D0", "D1", "D2"}` làm fail `CHK-06` với `D2_OFF`/`D2_ON`; `business_keys["ExperimentSurveyResponses"]` chỉ gồm `ExperimentSessionId` nên báo lỗi trùng lặp với multi-condition surveys; `data_extractor.py` thiếu các cột `ExperimentPhase`, `ExperimentSessionId`, `DashboardCondition`, `TaskCode`, `PreviousAction`. | `ai-service/evaluation/data_cleaner.py` (L22); `ai-service/evaluation/data_validator.py` (L33, L250, L409–438); `ai-service/evaluation/data_extractor.py` (L87–297); `ai-service/evaluation/user_acceptance_metrics.py` (L667–704) |
| **BLK-06** | **BLOCKER** | **5 quyết định khoa học cốt lõi (`QD-1..QD-5`: `G-03`, `M-4`, `FIND-A-03`, `RQ1–RQ4/H1–H4`, `STAT-POL-01`) vẫn `PENDING GVHD APPROVAL`** và **0 dữ liệu Pilot/Main thật**. | `docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-GVHD-DECISION-PACKAGE.md` (L10–18, L113–119); `docs/research/research-questions.md` (L3–4); `results/P8-DATA-QUALITY-REPORT.md` (L51–61) |

### 6.2. CRITICAL (Nghiêm trọng — Cần sửa trước Pre-Pilot Validation & Reproducibility)

| Mã | Mức độ | Mô tả lỗi | Bằng chứng File, Class, Method & Dòng code |
|---|---|---|---|
| **CRT-01** | **CRITICAL** | **Khởi tạo Docker mới không tạo ra DB Schema Phase 4.3.** `docker-compose.yml` chỉ mount `backend/schema.sql` bản cũ (`CHECK ("DashboardCondition" IN ('D0', 'D1', 'D2'))`), trong khi Backend container chạy trực tiếp DLL mà không tự áp dụng `Data/SqlMigrations/000..006_Up.sql`. | `docker-compose.yml` (L20, L33–90); `backend/schema.sql` (L411–430); `backend/AdaptiveDashboard.Backend/Dockerfile` (L30); `backend/AdaptiveDashboard.Backend/Program.cs` (L296–318) |
| **CRT-02** | **CRITICAL** | **Thư viện đánh giá Phase 4.3 bị cô lập (unwired): không có CLI runner, không có train/test split, không có biểu đồ `matplotlib`.** `ai-service/evaluation/__init__.py` không export 3 module Phase 4.3; `scripts/` không gọi chúng; `requirements.txt` thiếu `matplotlib` và `pytest`. | `ai-service/evaluation/__init__.py` (L7–20); `scripts/*.py`; `requirements.txt` (L1–6) |
| **CRT-03** | **CRITICAL** | **Tài liệu nghiên cứu cốt lõi mâu thuẫn nặng với hệ thống thực tế:** `literature-review.md` không có trích dẫn (0 citations), không có bảng đối chiếu O1 và vẫn đề xuất `Role-aware SASRec`; `experiment-plan.md` vẫn ghi Latin Square 3 thứ tự, `4/2/2` tác vụ, thiếu D2 Learning 180s và tuyên bố chưa có script Python. | `docs/research/literature-review.md` (L1–86); `docs/research/problem-statement.md` (L28); `docs/experiments/experiment-plan.md` (L38, L48, L70–89, L125–137); `docs/research/research-methodology.md` (L58, L93–97) |

### 6.3. MAJOR (Quan trọng — Ảnh hưởng độ tin cậy thuật toán, UX và phân tích)

| Mã | Mức độ | Mô tả lỗi | Bằng chứng File, Class, Method & Dòng code |
|---|---|---|---|
| **MAJ-01** | **MAJOR** | **Lỗi React 19 state-batching có thể âm thầm bỏ qua lưu bố cục khi kéo/resize:** `updateGridLayout` gán `nextWidgetsSnapshot` trong `setWidgets(prev => ...)` rồi kiểm tra ngay ngoài updater. | `frontend/src/context/DashboardContext.tsx` (`updateGridLayout` L600–632) |
| **MAJ-02** | **MAJOR** | **`DashboardController.GetLayout` & `SaveLayout` chưa khóa `ExperimentSession.CurrentCondition`:** người tham gia đang ở `D0`/`D1` vẫn có thể gọi API trực tiếp với `mode=D2`. | `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs` (`GetLayout` L274–456, `SaveLayout` L474–648) |
| **MAJ-03** | **MAJOR** | **Thiếu ngưỡng tín hiệu tối thiểu (Cold-start threshold):** user mới 0 tương tác vẫn nhận batch `PENDING` recommendations với `MatchPercentage` sàn hóa `>= 50%`. | `backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs` (`GetOrGenerateRecommendationsAsync` L322–601, L298) |
| **MAJ-04** | **MAJOR** | **Giải thích (`Explanation`) ở `A3` có thể sai lệch nguyên nhân & rò rỉ điểm ở `D2_OFF`:** có thể báo `"Ưu tiên cao do bạn đã lọc..."` dù bị Dislike, nhắc `"phản hồi cá nhân"` khi `RawExplicitScore == null`, bỏ sót boost thuần từ `LIKE`; `D2_OFF` vẫn hiện `matchPercentage% (S=score)` và `changes[].summary`. | `backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs` (L265–280, L298); `frontend/src/components/widgets/RecommendationCard.tsx` (L387) |
| **MAJ-05** | **MAJOR** | **Thiếu chặn trần trên `DwellTimeMs` khi ingest** (chỉ chặn `< 0`, tab treo hàng giờ làm méo `averageDwellTimeMs`) và **thiếu cột `AlgorithmVersion` trên `UserInteractions`**. | `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs` (L117, L259, L611–614); `backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs` (L9–61) |
| **MAJ-06** | **MAJOR** | **Chưa có `recharts` (dùng SVG vẽ tay), chưa có rating 1–5 sao trên widget UI, `RoleSubView` dùng dữ liệu mock cứng, nút "Tạo phiên mới" hiện cho mọi vai trò giữa phiên, và `0` automated frontend tests.** | `frontend/package.json`; `frontend/src/components/widgets/*ChartWidget.tsx`; `frontend/src/components/grid/DashboardGrid.tsx` (L768–818); `frontend/src/views/RoleSubView.tsx` (L23–120); `frontend/src/components/modals/ExperimentModal.tsx` (L1589–1607) |
| **MAJ-07** | **MAJOR** | **Thiếu kiểm định cho dữ liệu nhị phân & mô hình hỗn hợp:** `statistical_analysis.py` chưa có McNemar/Cochran's Q cho `Task success rate`, chưa có Linear Mixed-Effects Model (LMM) để kiểm tra order-effect, chưa xuất `Acceptance rate` theo từng participant, và chưa tách riêng `FilterCount`. | `ai-service/evaluation/statistical_analysis.py` (L903–1013); `ai-service/evaluation/user_acceptance_metrics.py`; `ai-service/evaluation/data_cleaner.py` (L135–224) |
| **MAJ-08** | **MAJOR** | **Chưa có integration test tự động & tài liệu cho kịch bản Demo Giảng viên A/B (Mục V)**; `database.py` không đọc `POSTGRES_*` từ `.env.example` khiến script chạy local lệch cổng (`5432` vs `5442`). | `backend/AdaptiveDashboard.Tests/`; `ai-service/evaluation/database.py` (L53–78); `.env.example` (L7–11) |
| **MAJ-09** | **MAJOR** | **Rủi ro bảo mật & tài liệu cũ:** `FINAL-PRE-DEPLOYMENT-AUDIT.md:118` chứa chuỗi `JWT_SECRET` mẫu cụ thể, sai cổng (`3000/5000/5432`) và mật khẩu demo cũ; `AUTH-AND-ACCOUNT-MANAGEMENT-AUDIT.md` chưa cập nhật trạng thái sau triển khai; cảnh báo lỗ hổng NuGet `NU1902`/`NU1903` trên `System.Security.Cryptography.Pkcs 10.0.0`. | `FINAL-PRE-DEPLOYMENT-AUDIT.md` (L35, L86, L118, L222–227); `AUTH-AND-ACCOUNT-MANAGEMENT-AUDIT.md` (L39–58); `backend/AdaptiveDashboard.Backend/AdaptiveDashboard.Backend.csproj` |

### 6.4. MINOR (Nhỏ — Xử lý trong giai đoạn hoàn thiện)

| Mã | Mức độ | Mô tả | Vị trí |
|---|---|---|---|
| **MIN-01** | **MINOR** | `HIDE` (`-2.0`) bị sàn `Math.Max(0.0, ...)` trên `ImplicitScore`, nên ẩn widget chưa tương tác không gây giảm điểm. | `InteractionsController.cs:880, 899` |
| **MIN-02** | **MINOR** | `RoleHeaderBanner` dropdown học kỳ & nút Export chỉ là stub (`alert()`); một số nút trong widget (`W05/W08/W09/W14`) chỉ log `CLICK` không có phản hồi UI; vài nhãn lớp học (`CNTTK23M`, `IT001–IT005`) hardcode. | `RoleHeaderBanner.tsx:31-74`; `WidgetRenderer.tsx:86,191,268-288`; `LecturerDashboard.tsx:94,127` |
| **MIN-03** | **MINOR** | `LoginPage.tsx:138` chưa hiển thị bộ chọn vai trò cho tài khoản đa vai trò dù `AuthContext.login` đã hỗ trợ `requestedRole`; `RecommendationCard.tsx:334` cắt danh sách giải thích ở top 4. | `LoginPage.tsx:138`; `RecommendationCard.tsx:334` |
| **MIN-04** | **MINOR** | `M10` CSV export (`GET /api/experiments/metrics`) chưa tự loại bỏ phiên `ADMIN`/test; `InMemoryTokenRevocationService` mất trạng thái khi restart; `105` test cũ bị `Skip`; `data/processed/ranking_dataset.csv` bị lỗi font UTF-8 mojibake; `.env.example` thiếu `EXPERIMENT_ACTIVE_PHASE`. | `ExperimentsController.cs`; `TokenRevocationService.cs:16-62`; `RecommendationEngineP5Tests.cs:276-340`; `.env.example` |

---

## 7. Các chức năng đã hoàn thiện & đã xác minh vs. Chưa tích hợp

### 7.1. Đã hoàn thiện và xác minh (VERIFIED / STRONG FOUNDATION)
- **Kiến trúc & Bảo mật Auth/RBAC:** ASP.NET Core Identity + JWT/HttpOnly Cookie + Admin 2FA OTP + xác thực lại User/Role từ PostgreSQL trên mọi request; không tin `UserId`/`RoleId` từ client; chặn cá nhân hóa vượt quyền (`403 Forbidden`).
- **Danh mục 15 Widget (`W01–W15`) & Đồng nhất dữ liệu nghiệp vụ:** Đủ 15 widget nối API thật (`overview`, `statistics`, `grades`, `assignments`), cùng dữ liệu nghiệp vụ cho cả `D0/D1/D2`.
- **6 Thuật toán xếp hạng (`A0`, `A1`, `A2`, `A3`, `RECENCY_AWARE`, `POPULARITY`):** Đã cài đặt sạch trong `RecommendationEngineService.cs`, xử lý thiếu `ExplicitScore` bằng giá trị trung tính `0.5` (không phạt âm), không hardcode cho Giảng viên A/B.
- **Bảo vệ an toàn bố cục D2:** Không tự dịch chuyển đột ngột khi đang thao tác; hỗ trợ Preview (Current vs Proposed), Accept/Reject, bảo vệ widget bắt buộc & widget ghim, lưu version và Undo.
- **Khung điều phối thực nghiệm Server-side (Phase 4.3):** 12-block counterbalancing, 12 tác vụ cân bằng `4/4/4` chấm điểm server-side, D2 Learning gate `180s` + Freeze profile, tách `ExperimentPhase` (`PILOT`/`MAIN`), khảo sát SUS + Raw NASA-TLX + Trust, trang tổng hợp M10 & xuất CSV.
- **Lõi toán học Python Phase 4.3:** `ranking_metrics.py`, `user_acceptance_metrics.py`, `statistical_analysis.py` đạt `25/25 pytest PASS` trên golden datasets.

### 7.2. Mới chỉ tồn tại trên tài liệu hoặc code nhưng CHƯA được tích hợp / kiểm chứng
- **Thư viện đánh giá Phase 4.3 (`ranking_metrics.py`, `user_acceptance_metrics.py`, `statistical_analysis.py`):** Đã viết xong và pass unit test, nhưng **chưa export trong `__init__.py`, chưa có CLI runner, chưa nhận được dữ liệu thật từ `data_extractor.py`**.
- **`AdaptiveDashboardDomainService.UpdateResearchConsentAsync` & `UserProfileDto.researchConsent`:** Đã có method/field nhưng **chưa có API endpoint và chưa có UI**.
- **Giao thức Ground Truth độc lập `G-03`:** Đã thiết kế rất kỹ trong `PHASE-4.3-EVALUATION-STEP1-GROUND-TRUTH-PROTOCOL.md`, nhưng **chưa có dữ liệu `data/ground_truth/` và chưa thay thế `data_cleaner.py`**.
- **Linear Mixed-Effects Model (LMM) & Equivalent Task Sets (Set A/B/C):** Đã nêu trong tài liệu nghiên cứu nhưng **chưa cài đặt trong Python / chưa xác minh tương đương độ khó giữa các điều kiện**.
- **82 Backend Integration Tests & 105 Skipped Tests:** Đã viết code test nhưng **chưa chạy xác minh trên DB test cô lập** (hoặc bị skip do demo accounts cũ).
- **Kịch bản Demo Giảng viên A/B (Mục V):** Đã có trong kế hoạch và backend hỗ trợ tự nhiên, nhưng **chưa có tài liệu kịch bản + integration test tự động**.

---

## 8. Danh sách việc còn phải làm (Phân theo mục tiêu & song song/tuần tự)

### 8.1. Khối lượng việc còn lại theo 3 mốc mục tiêu
1. **Để hoàn thiện phần mềm cốt lõi (~35% còn lại của phần mềm):**
   - Sửa `D0 != D1` trong seeder/layout; thêm Consent API + UI + Tracking Gate; sửa `ExperimentModal` sang floating bar + đo đúng `clickCount`/`dwellTimeMs`; sửa lỗi React 19 autosave; khóa `CurrentCondition` ở `DashboardController`; thêm ngưỡng cold-start + sửa `Explanation` trung thực + ẩn điểm ở `D2_OFF`; đồng bộ `schema.sql` với `000–006`; cập nhật P8.1 ETL lên Phase 4.3 + nối CLI runner + biểu đồ `matplotlib`; chạy xanh 82 integration tests trên DB cô lập.
2. **Để đủ điều kiện triển khai Pilot Study (~60%–68% cổng Pre-Pilot còn lại):**
   - Hoàn tất toàn bộ mục (1) ở trên + nhận phê duyệt GVHD (`QD-1..QD-5`) + soạn mẫu Informed Consent Form & SOP rút lui + chạy diễn tập E2E smoke test 3 vai trò (không để dữ liệu rác lọt vào `PILOT`/`MAIN`).
3. **Để hoàn thành toàn bộ đề tài NCKH (~70% phần nghiên cứu còn lại):**
   - Hoàn tất Pilot (5–8 người) → phân tích lỗi/power analysis → đóng băng hệ thống → thực hiện gán nhãn chuyên gia `G-03` (76 cặp) → chạy Main Study (24–36 người) → chạy phân tích thống kê & ablation chính thức → viết lại tài liệu nền tảng (`literature-review.md`, `experiment-plan.md`) và hoàn thiện báo cáo NCKH (Mục XI) + slide/video demo bảo vệ.

### 8.2. Phân tách công việc Song song vs. Tuần tự (Dependency Map)
- **Bắt buộc TUẦN TỰ (Critical Path):**
  1. `Phase A (Sửa BLK-01..03)` + `Chốt QD-1..QD-5 với GVHD` **→ phải xong trước** `Phase C (Pre-Pilot Validation)`.
  2. `Phase B (Sửa BLK-04..05, CRT-01..02)` **→ phải xong trước** khi phân tích dữ liệu Pilot ở `Phase D`.
  3. `Phase C (PASS Checklist)` **→ phải xong trước** `Phase D (Pilot 5–8 người)`.
  4. `Phase D (Pilot + Freeze)` **→ phải xong trước** `Phase E (Main Study 24–36 người)`.
  5. `Phase E (Dữ liệu Main + G-03 Ground Truth)` **→ phải xong trước** `Phase F (Phân tích chính thức & Báo cáo)`.
- **Có thể chạy SONG SONG để rút ngắn tiến độ:**
  - *Luồng 1 (Backend/Frontend):* Thực hiện **Phase A** (D0/D1, Consent, `ExperimentModal`, telemetry, React 19 fix).
  - *Luồng 2 (Data/DevOps):* Thực hiện song song **Phase B** (sửa `data_extractor`/`data_cleaner`/`data_validator`, nối CLI + `matplotlib`, đồng bộ `schema.sql` & `database.py`).
  - *Luồng 3 (Tài liệu học thuật):* Viết lại **O1 Literature Review** (bổ sung trích dẫn & bảng so sánh), xóa `SASRec` khỏi `problem-statement.md`, soạn **Informed Consent Form**, viết tài liệu kịch bản **Lecturer A/B**, và trình GVHD duyệt `QD-1..QD-5`.

---

## 9. Remediation Roadmap chi tiết (Phase A → Phase F) & Điều kiện PASS/FAIL

```mermaid
flowchart LR
    A["Phase A<br/>Critical Remediation (P0)"] --> C["Phase C<br/>Pre-Pilot Validation"]
    B["Phase B<br/>Pipeline & Reproducibility"] --> C
    G["GVHD Sign-off<br/>(QD-1..QD-5)"] --> C
    C --> D["Phase D<br/>Pilot Study (5-8 users)"]
    D --> E["Phase E<br/>Main Study (24-36 users)"]
    E --> F["Phase F<br/>Final Analysis & Defense"]
```

### PHASE A — CRITICAL REMEDIATION (Khắc phục toàn bộ P0 phần mềm)
- **Mục tiêu:** Loại bỏ mọi lỗi phá vỡ tính hợp lệ thực nghiệm trên Backend & Frontend mà **không viết lại Frontend**.
- **Hạng mục:**
  1. Khóa định nghĩa `D0 != D1` (cập nhật `RolePriorityOrder` theo ưu tiên nghiệp vụ khác hẳn `Code ASC` hoặc tách cấu hình chuẩn D0 vs D1) + thêm test chứng minh `Layout(D0) != Layout(D1)` trên dữ liệu seed thật.
  2. Thêm `PUT /api/auth/consent` (opt-in/opt-out), bật `requireResearchConsent: true` trong `InteractionsController`, sửa `ExcelImportService.cs:173` về `false`, thêm Informed Consent Modal + nút rút lui trên Frontend.
  3. Chuyển phần tác vụ trong `ExperimentModal` sang dạng floating/docked bar không che Dashboard; sửa `clickCount` đếm click thực trên widget (tách riêng `filterCount`); sửa `dwellTimeMs` bằng `IntersectionObserver`/per-widget timer + chặn trần trên ở Backend (`<= 300_000 ms`).
  4. Sửa lỗi React 19 batching trong `DashboardContext.updateGridLayout`; khóa `CurrentCondition` ở `DashboardController`; thêm ngưỡng cold-start tối thiểu; sửa `Explanation` trung thực & bỏ sàn `50%`; ẩn điểm số ở `D2_OFF` theo `QD-3`; ẩn nút "Tạo phiên mới" khi phiên chưa hoàn tất.
  5. Thêm `AlgorithmVersion` vào `UserInteractions`; xóa chuỗi `JWT_SECRET` trong `FINAL-PRE-DEPLOYMENT-AUDIT.md:118`; nâng cấp gói `System.Security.Cryptography.Pkcs` xử lý cảnh báo `NU1902`/`NU1903`.
- **Điều kiện PASS:**
  - `Layout(D0) != Layout(D1)` được xác nhận bằng integration test trên dữ liệu seed.
  - Khi `ResearchConsent == false`, `0` bản ghi tương tác mới được ghi và `UserPreferences` không đổi.
  - Thực hiện thử T1–T4 nhìn rõ Dashboard liên tục; `clickCount` khớp số click widget thật, không tăng khi gõ phím.
  - `dotnet test` trên DB test cô lập đạt **0 FAIL** (bao gồm integration test Giảng viên A/B phân kỳ D2).
- **Điều kiện FAIL:** Bất kỳ lỗi `BLK-01`, `BLK-02`, `BLK-03` nào vẫn tái hiện.

### PHASE B — PIPELINE & REPRODUCIBILITY (Python Evaluation + Docker Schema)
- **Mục tiêu:** Đảm bảo pipeline phân tích không rò rỉ dữ liệu, tương thích 100% Phase 4.3, và tái lập được trên máy mới.
- **Hạng mục:**
  1. Xóa bỏ hoàn toàn logic tạo `GradedRelevance` từ `UserPreferences`/`IsPinned`/`Recommendations.Status` trong `data_cleaner.py`; nạp Ground Truth độc lập (`G-03` / held-out chronological split theo user).
  2. Cập nhật `data_extractor.py`, `data_cleaner.py`, `data_validator.py` lên schema Phase 4.3: chấp nhận `D2_OFF`/`D2_ON`, khóa survey `["ExperimentSessionId", "EvaluatedCondition"]`, trích xuất đủ `ExperimentPhase`, `ExperimentSessionId`, `DashboardCondition`, `TaskCode`, `PreviousAction`, `FilterCount`, lọc `IsDemoAccount`/`IsAdminAccount`.
  3. Export 3 module Phase 4.3 trong `ai-service/evaluation/__init__.py`; tạo CLI runner thống nhất (ablation `A0–A3` + `RECENCY_AWARE` + `POPULARITY`, thống kê lặp lại + McNemar/Cochran's Q cho binary success + xuất `Acceptance rate` theo participant + biểu đồ `matplotlib`); thêm `matplotlib` & `pytest` vào `requirements.txt`; hỗ trợ `POSTGRES_*` trong `database.py`.
  4. Đồng bộ `backend/schema.sql` với migrations `000..006` (hoặc mount SQL migrations vào `/docker-entrypoint-initdb.d/`) và cập nhật `.env.example`.
- **Điều kiện PASS:**
  - `docker compose up` trên volume trống tạo đủ toàn bộ bảng/cột/constraint Phase 4.3 không cần chạy tay SQL.
  - `pytest ai-service/tests` đạt 100% PASS (bao gồm test mới cho ETL Phase 4.3 và anti-leakage).
  - CLI runner chạy đầu-cuối từ DB export → tạo báo cáo thống kê & biểu đồ `matplotlib` không lỗi.
- **Điều kiện FAIL:** Còn Target Leakage, validator vẫn từ chối `D2_OFF`/`D2_ON`, hoặc fresh Docker bootstrap lỗi schema.

### PHASE C — PRE-PILOT VALIDATION (Kiểm chứng trước Pilot)
- **Mục tiêu:** Xác nhận toàn hệ thống sẵn sàng cho người dùng thật và đã có phê duyệt GVHD.
- **Hạng mục:**
  1. Nhận ký duyệt GVHD cho `QD-1..QD-5` (`G-03`, `M-4`, `FIND-A-03`, `RQ1–RQ4/H1–H4`, `STAT-POL-01`).
  2. Hoàn thiện phiếu Informed Consent, quy trình rút lui (withdrawal SOP), và cập nhật `experiment-plan.md` khớp Phase 4.3.
  3. Chạy diễn tập E2E trên môi trường staging/test cho cả 3 vai trò (`LEADERSHIP`, `LECTURER`, `STUDENT`) qua đủ 4 điều kiện (`D0`, `D1`, `D2_OFF`, `D2_ON`), kiểm tra từng dòng telemetry (`DurationMs`, `ClickCount`, `DwellTimeMs`, `DashboardCondition`, `ExperimentSessionId`, `SurveyResponses`).
  4. Kiểm tra tính năng phụ gây nhiễu (`RoleSubView.tsx` — ẩn hoặc nối dữ liệu thật; lọc bỏ phiên `ADMIN`/test khỏi M10 CSV export).
- **Điều kiện PASS:** 10/10 tiêu chí Pre-Pilot đạt PASS; 0 dữ liệu test lẫn vào `ExperimentPhase = 'PILOT'`; GVHD ký duyệt `QD-1..QD-5`.
- **Điều kiện FAIL:** Thiếu phê duyệt GVHD hoặc phát hiện bất kỳ sai lệch telemetry nào khi chạy diễn tập.

### PHASE D — PILOT STUDY (5–8 người tham gia thật)
- **Mục tiêu:** Đánh giá độ khả dụng, độ dài phiên, độ khó tương đương của tác vụ và chất lượng dữ liệu trước khi khóa phương pháp.
- **Hạng mục:**
  1. Tuyển 5–8 người tham gia thật theo `PILOT-RUNBOOK.md`, thu thập Informed Consent trước khi bật tracking.
  2. Chạy phiên thực nghiệm ở `ExperimentPhase = 'PILOT'`, ghi nhận thời gian hoàn thành, tỷ lệ đúng, phản hồi định tính.
  3. Chạy Python Pipeline trên dữ liệu `PILOT`, kiểm tra missing values, outlier, và ước lượng sơ bộ cỡ mẫu/power.
  4. Sửa lỗi UX/tác vụ phát hiện từ Pilot và **khóa cứng phiên bản hệ thống (Release Candidate Freeze)** — tách biệt hoàn toàn dữ liệu `PILOT` khỏi `MAIN`.
- **Điều kiện PASS:** ≥ 5 phiên Pilot hoàn chỉnh đủ điều kiện; tỷ lệ mất telemetry `< 5%`; hệ thống được freeze trước Main Study.
- **Điều kiện FAIL:** Tỷ lệ bỏ cuộc/lỗi hệ thống cao hoặc phát hiện lỗ hổng thiết kế tác vụ chưa được khắc phục.

### PHASE E — MAIN STUDY (24–36 người tham gia thật) & GROUND TRUTH `G-03`
- **Mục tiêu:** Thu thập bộ dữ liệu khoa học đạt chuẩn kiểm định giả thuyết.
- **Hạng mục:**
  1. Thực hiện gán nhãn chuyên gia mù (76 cặp widget–tác vụ theo `G-03`), tính hệ số đồng thuận (Quadratic Weighted $\kappa$ / Krippendorff's $\alpha$) và khóa SHA-256 trước khi đánh giá offline.
  2. Triển khai thu thập 24–36 người tham gia ở `ExperimentPhase = 'MAIN'` (cân bằng theo 12 block counterbalancing).
  3. Giám sát chất lượng dữ liệu định kỳ (ẩn danh hoàn toàn `ParticipantCode`, kiểm tra cân bằng block, không thay đổi thuật toán/trọng số giữa chừng).
- **Điều kiện PASS:** Đạt cỡ mẫu mục tiêu (hoặc công bố rõ tính thăm dò nếu dưới 24), phân bố đều các block counterbalancing, Ground Truth `G-03` đạt ngưỡng đồng thuận và không rò rỉ.
- **Điều kiện FAIL:** Thay đổi thuật toán giữa chừng, rò rỉ dữ liệu danh tính, hoặc mất cân bằng điều kiện nghiêm trọng.

### PHASE F — FINAL RESEARCH, REPORTING & DEFENSE
- **Mục tiêu:** Hoàn thiện phân tích thống kê, báo cáo khoa học và bộ sản phẩm bàn giao tái lập 100%.
- **Hạng mục:**
  1. Chạy toàn bộ kiểm định thống kê trên dữ liệu `MAIN`: mô tả, so sánh cặp `D0–D1`, `D1–D2`, `D0–D2`, `D2_OFF–D2_ON` (Wilcoxon/Paired t-test, Friedman, Holm-Bonferroni, 95% CI, effect size, McNemar cho tỷ lệ đúng, LMM kiểm tra order-effect nếu đủ cỡ mẫu), ablation `A0–A3` + `RECENCY_AWARE` + `POPULARITY`, và xuất biểu đồ `matplotlib` vào `results/`.
  2. Báo cáo trung thực cả kết quả ủng hộ lẫn trái giả thuyết, phân tích hạn chế & đe dọa tính hợp lệ (threats to validity).
  3. Hoàn thiện tài liệu nền tảng (`literature-review.md` với trích dẫn chuẩn & bảng đối chiếu O1, `problem-statement.md`, `behavior-data-design.md` với giả mã O2/O3) và viết báo cáo NCKH đầy đủ 6 chương (Mục XI).
  4. Chuẩn bị kịch bản Demo trực tiếp Giảng viên A/B, gói mã nguồn + seed script + hướng dẫn tái lập sạch 1 lệnh.
- **Điều kiện PASS:** Tái lập được 100% bảng số liệu và biểu đồ từ dữ liệu ẩn danh + mã nguồn; hoàn tất toàn bộ Checklist Mục IX (A–D).
- **Điều kiện FAIL:** Kết quả không tái lập được, còn mâu thuẫn giữa báo cáo và code, hoặc dùng dữ liệu giả để báo cáo kết quả người dùng.

---

## 10. Rủi ro và phụ thuộc chính

| Rủi ro | Mức độ | Ảnh hưởng | Phương án giảm thiểu |
|---|---|---|---|
| **Trễ phê duyệt GVHD (`QD-1..QD-5`)** | Cao | Treo toàn bộ Phase C–E | Gửi bản tóm tắt 1 trang kèm phương án đề xuất mặc định trong `PHASE-4.3-GVHD-DECISION-PACKAGE.md` ngay khi bắt đầu Phase A. |
| **Ghi nhớ tác vụ (Memorization) giữa `D0/D1/D2_OFF/D2_ON`** | Cao | Nhiễu so sánh thời gian hoàn thành (learning effect) | Áp dụng biến thể tham số tương đương giữa các điều kiện (Set A/B/C/D) và kiểm tra order-effect trong phân tích thống kê. |
| **Thiếu người tham gia (cỡ mẫu < 24)** | Trung bình | Giảm lực thống kê (statistical power) | Chuẩn bị lịch tuyển sớm theo lớp học phần; nếu cỡ mẫu nhỏ, công bố minh bạch tính thăm dò, khoảng tin cậy 95% và effect size. |
| **Thuật toán D2 không vượt trội đáng kể so với D1** | Trung bình | Trái giả thuyết H2 | Báo cáo trung thực, phân tích nguyên nhân (cold-start, thời gian làm quen 180s ngắn, số lượng widget 6–7 nhỏ). |
| **Rủi ro hồi quy (Regression) khi sửa `ExperimentModal` & `DashboardContext`** | Trung bình | Ảnh hưởng UX đang chạy tốt | Giữ nguyên cấu trúc UI hiện tại, chỉ tách thanh tác vụ nổi (floating bar), và bổ sung kiểm thử E2E/unit cho các luồng lõi. |

---

## 11. Những quyết định bắt buộc cần GVHD phê duyệt

Theo `docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-GVHD-DECISION-PACKAGE.md`, **5 quyết định sau bắt buộc phải chốt trước Phase C**:
1. **`QD-1` (`G-03` Independent Ground Truth):** Phê duyệt giao thức gán nhãn chuyên gia mù (76 cặp, thang 0–3, ngưỡng đồng thuận $\kappa/\alpha$, khóa SHA-256) thay thế hoàn toàn Ground Truth bị rò rỉ của P8.
2. **`QD-2` (`M-4` Action Weights):** Chốt giữ hay bỏ 2 tín hiệu bổ sung `SEARCH (+1.5)` và `RESIZE (+1.0)` so với bảng 6 tín hiệu gốc trong kế hoạch NCKH.
3. **`QD-3` (`FIND-A-03` Độ sạch điều kiện `D2_OFF`):** Chốt ẩn hoàn toàn `matchPercentage% (S=score)` và `changes[].summary` trong `D2_OFF` để đảm bảo phép đo RQ4/H4 (Explanation ON vs OFF) không bị nhiễu.
4. **`QD-4` (`DEC-01..06` & `RQ1–RQ4`/`H1–H4`):** Khóa chính thức bộ 4 câu hỏi nghiên cứu, 4 giả thuyết, 12 tác vụ `4/4/4`, và định nghĩa phân biệt `D0` vs `D1`.
5. **`QD-5` (`STAT-POL-01` Chính sách phân tích thống kê):** Chốt quy tắc xử lý tác vụ làm sai (failed tasks), outlier, hiệu chỉnh đa so sánh (Holm-Bonferroni) và ngưỡng loại phiên không hoàn chỉnh.

---

## 12. Đánh giá cuối cùng (Final Readiness Verdict)

- **Trạng thái hiện tại:** **`BLOCKED`**
- **Phần mềm:** Đạt **64.7%** — kiến trúc lõi chắc chắn, **không cần viết lại Frontend hay Backend**, chỉ cần sửa tập trung và chính xác các lỗi ở **Phase A** và **Phase B**.
- **Nghiên cứu & Thực nghiệm:** Đạt **30.0%** — đang bị chặn bởi các lỗi ảnh hưởng trực tiếp đến tính hợp lệ khoa học (`D0==D1`, Consent, `ExperimentModal`, Target Leakage) và 5 quyết định chưa được GVHD duyệt.
- **Khuyến nghị hành động tiếp theo:** Dừng tại đây để bạn rà soát báo cáo và quyết định phê duyệt triển khai **Phase A** (có thể chạy song song với **Phase B** và trình duyệt `QD-1..QD-5`).
