# PHASE 4.3 – EVALUATION STEP 2–4: METRICS, STATISTICAL ANALYSIS & PYTEST VERIFICATION REPORT

- **Dự án:** `AdaptiveDashboardResearch`
- **Giai đoạn:** `PHASE 4.3 – EVALUATION STEP 2–4` (Ranking Metrics, User Acceptance Metrics, Statistical Analysis trên Golden Dataset Tổng hợp)
- **Ngày nghiệm thu:** `2026-12-10` (UTC+7)
- **Môi trường kiểm thử:** `Python 3.10.7`, `numpy 2.2.6`, `scipy 1.15.3`, `pandas 2.3.3`, `pytest 9.1.1` (sử dụng sẵn trên máy, **0 package cài mới**)
- **Dữ liệu sử dụng:** **100% Golden Dataset tổng hợp** (`ai-service/tests/golden_datasets.py`, tiền tố `SYN_*`) — **KHÔNG dùng dữ liệu Live, Pilot hay Main thật**, **KHÔNG ghi đè `results/` hay `data/`**.
- **Kết quả Unit Tests (`pytest`):** **`25/25 PASSED` (`0 FAILED`, `0 SKIPPED`, exit code `0`, `15.43s`)**
- **Kết luận nghiệm thu STEP 2–4:** **PASS (có điều kiện đối với các tham số chính sách `PROVISIONAL / PENDING GVHD`)**

---

## 1. Danh mục File Đã Tạo & Xác nhận Phạm vi

Không có bất kỳ file nào thuộc Backend, Frontend, SQL, Migration, Docker, `.env`, `requirements.txt`, `data/`, `results/`, hay các module P8.1 cũ (`database.py`, `data_extractor.py`, `data_cleaner.py`, `data_validator.py`, `data_exporter.py`, `__init__.py`) bị sửa đổi. Chỉ tạo mới đúng **7 file Python** trong `ai-service/` và **2 báo cáo** trong `docs/research/phase-4.3-evaluation-pipeline/`:

| File mới tạo | Vai trò | Phân loại |
|---|---|---|
| `ai-service/evaluation/ranking_metrics.py` | STEP 2: `Precision@K`, `DCG@K`, `IDCG@K`, `NDCG@K`, `MRR@K`, anti-leakage guard (`G-03`), batch/DataFrame evaluator | **VERIFIED** *(chính sách `G-03` = **PROVISIONAL / PENDING GVHD**)* |
| `ai-service/evaluation/user_acceptance_metrics.py` | STEP 3: Đủ 8 chỉ số User Acceptance, lọc cohort, chống trùng retry, gộp multi-preview, tách meta/auto-VIEW & UNPIN, phân tầng `D0/D1/D2_OFF/D2_ON` | **VERIFIED** *(chính sách `STAT-POL-01`/`M-4` = **PROVISIONAL / PENDING GVHD**)* |
| `ai-service/evaluation/statistical_analysis.py` | STEP 4: Thống kê mô tả, Student-$t$ & Bootstrap 95% CI, Shapiro-Wilk, Paired $t$-test + Cohen's $d_z$/Hedges' $g_z$, Wilcoxon + Rank-Biserial $r_{\text{rb}}$, Friedman + Kendall's $W$, Holm-Bonferroni & Bonferroni, phân tích độ nhạy failed-task & outlier | **VERIFIED** *(chính sách `STAT-POL-01` = **PROVISIONAL / PENDING GVHD**)* |
| `ai-service/tests/__init__.py` | Package marker cho suite kiểm thử | **VERIFIED** |
| `ai-service/tests/golden_datasets.py` | Bộ dữ liệu golden tổng hợp 100% (`SYN_*`) phủ đầy đủ điều kiện & edge cases | **VERIFIED** |
| `ai-service/tests/test_ranking_metrics.py` | `12` unit tests cho STEP 2 (tính tay đối chiếu, multi-K, `IDCG=0`, empty, duplicates, anti-leakage, reproducibility) | **VERIFIED (`12/12 PASS`)** |
| `ai-service/tests/test_user_acceptance_metrics.py` | `3` unit tests tích hợp sâu cho STEP 3 (đủ 8 metrics, dedup retry, multi-preview, UNPIN/auto-VIEW, `D0/D1/D2_OFF/D2_ON`, empty phase, reproducibility) | **VERIFIED (`3/3 PASS`)** |
| `ai-service/tests/test_statistical_analysis.py` | `10` unit tests cho STEP 4 (đối chiếu `scipy`, paired $d_z$ vs independent $d$, Kerby $r_{\text{rb}}$, Holm step-down, small-$N < 5$ guard, zero-diffs, missing pairs, outlier & failed-task sensitivity, reproducibility) | **VERIFIED (`10/10 PASS`)** |

---

## 2. Đặc tả Nghiệm thu Từng Metric (Công thức, Đầu vào, Đầu ra, Edge Cases & Trạng thái Phê duyệt)

> **Quy ước phân biệt trạng thái:**
> - **`VERIFIED`**: Công thức toán học, edge cases và tính tái lập đã được chứng minh bằng mã nguồn và `pytest` (`10^{-12}` đối chiếu giải tích/`scipy`).
> - **`PROVISIONAL`**: Tham số cấu hình mặc định đã được cài đặt linh hoạt qua `dataclass` config để sẵn sàng chạy thử nghiệm, nhưng **không tự quyết định thay GVHD**.
> - **`PENDING GVHD`**: Hạng mục cần chữ ký chốt cuối cùng của GVHD (`G-03`, `M-4`, `STAT-POL-01`) trước khi đóng băng kết quả báo cáo chính thức.

### 2.1. STEP 2 — Ranking Metrics (`ai-service/evaluation/ranking_metrics.py`)

| Metric | Công thức chính xác | Đầu vào | Đầu ra chính | Edge Cases đã kiểm thử | Trạng thái |
|---|---|---|---|---|---|
| **`Precision@K`** | $\text{P@K} = \frac{\sum_{i=1}^{\min(K,N)} \mathbb{I}[\text{rel}(w_i) \ge \tau]}{\text{denom}}$, với $\text{denom}=K$ (`"k"`) hoặc $\min(K,N)$ (`"min_k_n"`) | `ranked_widgets`, `relevance_map`, `k`, `relevance_threshold`, `denominator_mode`, `duplicate_policy` | `value`, `hits`, `denominator`, `empty_ranking`, `shorter_than_k`, `no_relevant_items`, `duplicate_count`, `missing_relevance_count` | `K <= 0` → `ValueError`; negative label → `ValueError`; `len < K` (cả 2 mode); empty list → `0.0`; widget thiếu nhãn → `0.0` + đếm; 0 relevant → `0.0`; duplicate widget (`error` & `dedup_first`); đa $K \in \{1,3,5\}$ | Công thức: **VERIFIED**<br>Tham số $\tau$, `denominator_mode`: **PROVISIONAL / PENDING GVHD (`G-03`)** |
| **`DCG@K` & `IDCG@K`** | $\text{DCG@K} = \sum_{i=1}^{\min(K,N)} \frac{2^{\text{rel}_i}-1}{\log_2(i+1)}$ (exponential) hoặc $\frac{\text{rel}_i}{\log_2(i+1)}$ (linear); `IDCG@K` sắp giảm dần toàn bộ `relevance_map` | `relevances` / `relevance_map`, `k`, `gain_mode` | `float` ($\ge 0.0$) | `relevance_map` rỗng → `0.0`; nhãn âm / NaN / Inf → `ValueError`; hỗ trợ cả `exponential` & `linear` | Công thức: **VERIFIED**<br>Thang điểm & `gain_mode`: **PROVISIONAL / PENDING GVHD (`G-03`)** |
| **`NDCG@K`** | $\text{NDCG@K} = \frac{\text{DCG@K}}{\text{IDCG@K}}$ khi $\text{IDCG@K} > 0$, chặn sai số làm tròn trong $[0,1]$ | `ranked_widgets`, `relevance_map`, `k`, `gain_mode`, `zero_idcg_policy`, `duplicate_policy` | `value`, `dcg`, `idcg`, `idcg_zero`, `empty_ranking`, `shorter_than_k`, `duplicate_count`, `missing_relevance_count` | `IDCG == 0`: trả `0.0` (`"zero"`) hoặc `math.nan` (`"nan"`); ranking rỗng với GT > 0 → `0.0`; ranking rỗng & GT rỗng → `nan`/`0.0`; không bao giờ `ZeroDivisionError` | Công thức: **VERIFIED**<br>`zero_idcg_policy`: **PROVISIONAL / PENDING GVHD (`G-03`)** |
| **`MRR@K`** | $\text{RR@K} = \frac{1}{r}$ với $r \le K$ là hạng đầu tiên thỏa $\text{rel} \ge \tau$, ngược lại `0.0`; `MRR@K` = trung bình theo batch | `ranked_widgets`, `relevance_map`, `k`, `relevance_threshold`, `duplicate_policy` | `value`, `first_relevant_rank`, `empty_ranking`, `no_relevant_items`, `duplicate_count` | Relevant nằm sau $K$ → `0.0`; ranking rỗng → `0.0`; 0 relevant → `0.0`; `k=None` xét toàn danh sách | Công thức: **VERIFIED**<br>Ngưỡng $\tau$: **PROVISIONAL / PENDING GVHD (`G-03`)** |
| **Anti-Leakage Guard (`G-03`)** | Kiểm tra fail-closed cột `AnnotationSource` cấm 9 nguồn rò rỉ (`USER_PREFERENCES`, `PREFERENCE_SCORE`, `RANKING_SCORE`, `A3_RANKING`, `ACCEPTANCE_HEURISTIC`, ...) | `ground_truth_df` | Raise `ValueError` nếu phát hiện nguồn cấm | Kiểm thử cả 4 nguồn cấm chính + nguồn trống | Cơ chế chặn rò rỉ: **VERIFIED**<br>Bộ nhãn chính thức: **PENDING GVHD (`G-03`)** |

### 2.2. STEP 3 — User Acceptance Metrics (`ai-service/evaluation/user_acceptance_metrics.py`)

Tất cả 8 chỉ số hỗ trợ lọc theo `ExperimentPhase`, `DashboardCondition` (`D0`, `D1`, `D2`, `D2_OFF`, `D2_ON`), `ParticipantCode`, `ExperimentSessionId`, `TaskCode`, `AlgorithmVersion`, và tự động trả kèm `exclusion_report` + `diagnostics`:

| # | Metric | Tử số / Mẫu số cài đặt | Edge Cases & Chống nhiễu đã kiểm thử | Trạng thái |
|---:|---|---|---|---|
| 1 | **Recommendation Acceptance Rate** | `Decision AR = ACCEPTED / (ACCEPTED + REJECTED)`; `Impression AR = ACCEPTED / TOTAL_SHOWN`; `Batch AR = batches_with_accept / total_batches` | Dedup `RecommendationId`; loại orphan `ExperimentSessionId = None`; loại `ABORTED`/`IN_PROGRESS`/`ADMIN`/demo; mẫu số `0` → `None` | Tính toán: **VERIFIED**<br>Tử/mẫu số chính: **PROVISIONAL / PENDING GVHD (`STAT-POL-01`)** |
| 2 | **Recommendation Rejection Rate** | `Decision RR = REJECTED / (ACCEPTED + REJECTED)`; `Impression RR = REJECTED / TOTAL_SHOWN` | Kiểm chứng `Decision AR + Decision RR == 1.0` khi `decided > 0`; loại orphan `SessionId = None` trên feedback | Tính toán: **VERIFIED**<br>Quy ước: **PROVISIONAL / PENDING GVHD (`STAT-POL-01`)** |
| 3 | **Preview Rate** | `Rec Preview Rate = unique_previewed_recs / TOTAL_SHOWN`; `Batch Preview Rate = unique_previewed_batches / total_batches` | **Gộp multi-preview** (3 lần bấm Preview cùng `R01` chỉ tính `1` rec unique, báo `multi_preview_duplicates_collapsed = 2`); chống retry `(UserId, SessionId, ClientSequence)` | Tính toán: **VERIFIED**<br>Quy ước: **PROVISIONAL / PENDING GVHD (`STAT-POL-01`)** |
| 4 | **Undo Rate** | `AI Undo Rate = ai_undo_from_accept / (current_accepted + ai_undo_from_accept)` | Tách bạch `AI_ADAPTATION` undo (từ `ACCEPTED` vs `REJECTED`), `USER_MANUAL` undo, và đếm riêng `unlinked_undo_count` khi mất dấu hành động trước | Tính toán: **VERIFIED**<br>Quy ước: **PROVISIONAL / PENDING GVHD (`STAT-POL-01`)** |
| 5 | **Pin Statistics** | `total_pin_events`, `unique_widgets_pinned`, `mean_per_session`, `sd_per_session` | Loại `IsResearchEligible=False`, loại retry `(UserId, SessionId, ClientSequence)`, **tách riêng `UNPIN` (`CLICK` + `isPinned=false`)** không tính nhầm vào `PIN` | Tính toán: **VERIFIED**<br>Trọng số tương tác: **PENDING GVHD (`M-4`)** |
| 6 | **Hide Statistics** | `total_hide_events`, `unique_widgets_hidden`, `mean_per_session`, `sd_per_session` | Loại auto-`VIEW` (`DASHBOARD_CONTAINER`), `isMetaAction=True`, phiên không hợp lệ | Tính toán: **VERIFIED** |
| 7 | **Like Statistics** | `total_like_events`, `final_unique_widget_likes`, `share_of_explicit_events = LIKE / (LIKE + DISLIKE)`, `share_of_final_explicit_widgets`, `mean/sd` theo phiên | Chống rapid retry trong `2.0s` (hỗ trợ timestamp ISO-8601 hỗn hợp giây nguyên/thập phân `format="ISO8601"`), loại orphan `SessionId=None`, xử lý `RESET` trên trạng thái cuối | Tính toán: **VERIFIED**<br>Cửa sổ retry `2.0s`: **PROVISIONAL** |
| 8 | **Dislike Statistics** | Đối xứng với Like (`DISLIKE / (LIKE + DISLIKE)`, `final_unique_widget_dislikes`, `mean/sd` theo phiên) | Giống Like; kiểm chứng `RESET` xóa `final_unique_widget_dislikes` của widget tương ứng | Tính toán: **VERIFIED**<br>Cửa sổ retry `2.0s`: **PROVISIONAL** |

> **Lỗi thực tế đã phát hiện và khắc phục ngay trong quá trình kiểm thử STEP 3:** `pandas 2.3.3` với `pd.to_datetime(..., utc=True, errors="coerce")` không truyền `format="ISO8601"` đã chuyển sai timestamp có mili-giây (`"2026-12-10T08:00:00.500Z"`) thành `NaT` khi đứng sau timestamp giây nguyên (`"2026-12-10T08:00:00Z"`), làm lọt rapid retry `WF01_RETRY`. Đã sửa triệt để bằng `format="ISO8601"` và xác minh xanh 100% qua `pytest`.

### 2.3. STEP 4 — Statistical Analysis (`ai-service/evaluation/statistical_analysis.py`)

| Thành phần | Công thức / Thuật toán | Edge Cases đã kiểm thử | Trạng thái |
|---|---|---|---|
| **Thống kê mô tả & 95% CI** | Mean, Sample SD (`ddof=1`), SE, Median, Q1/Q3/IQR, Min/Max; **Student-$t$ 95% CI** ($\bar{x} \pm t_{0.975,n-1}\frac{s}{\sqrt{n}}$); **Bootstrap 95% CI** (`np.random.default_rng(seed)` tất định) | Rỗng (`n=0` → `None`), đơn mẫu (`n=1` → `sd=None, ci=None`), hằng số (`sd=0` → `(mean, mean)`), lọc `None`/`NaN`/chuỗi lỗi + đếm `n_missing`, tái lập 100% với cùng `random_seed` | Công thức: **VERIFIED**<br>`ci_level=0.95`: **PROVISIONAL / PENDING GVHD (`STAT-POL-01`)** |
| **Ghép cặp Repeated-Measures** | Gộp mức `(ParticipantCode, Condition)` trước khi inner-join theo `ParticipantCode` (chống pseudo-replication khi 1 người làm nhiều tác vụ) | Báo cáo tường minh `n_total_participants`, `n_complete_pairs`, `n_missing_pairs`, `missing_participants`, `n_zero_differences`, `n_effective_nonzero` | Logic ghép cặp: **VERIFIED**<br>Chính sách complete-case: **PROVISIONAL / PENDING GVHD (`STAT-POL-01`)** |
| **Shapiro-Wilk trên hiệu số** | Kiểm định chuẩn trên $d_i = x_{i,A} - x_{i,B}$ (`scipy.stats.shapiro`) | `n < 3` → `INSUFFICIENT_SAMPLE`; `ptp == 0` → `ZERO_VARIANCE` (không crash) | **VERIFIED** |
| **Paired $t$-test + Cohen's $d_z$ & Hedges' $g_z$** | `scipy.stats.ttest_rel`; $d_z = \bar{d}/s_d$ (paired, **tuyệt đối không dùng Cohen's $d$ độc lập**); $g_z = d_z \cdot (1 - \frac{3}{4\cdot df - 1})$ | `n < min_paired_n` (mặc định `5`) → `INSUFFICIENT_SAMPLE`, `p_value = None` (không bịa p-value); `sd_diff == 0` → `ZERO_VARIANCE`; khớp `scipy` tới $10^{-12}$ | Công thức: **VERIFIED**<br>`alpha`, `min_paired_n`: **PROVISIONAL / PENDING GVHD (`STAT-POL-01`)** |
| **Wilcoxon Signed-Rank + Rank-Biserial $r_{\text{rb}}$** | `scipy.stats.wilcoxon(zero_method="wilcox")`; $r_{\text{rb}} = \frac{W^+ - W^-}{W^+ + W^-} \in [-1, +1]$ (Kerby 2014) | Guard trên `n_effective_nonzero < min_paired_n` (sau loại $d_i = 0$); tất cả $d_i = 0$ → `ALL_ZERO_DIFFERENCES`; khớp `scipy` tới $10^{-12}$ | Công thức: **VERIFIED**<br>Ngưỡng `min_paired_n`: **PROVISIONAL / PENDING GVHD (`STAT-POL-01`)** |
| **Friedman Omnibus + Kendall's $W$** | `scipy.stats.friedmanchisquare` trên complete cases $\ge 3$ điều kiện; $W = \frac{\chi^2_F}{N(k-1)} \in [0,1]$ | Complete cases $< 5$ → `INSUFFICIENT_SAMPLE`; mọi điều kiện giống hệt nhau → `ALL_IDENTICAL_CONDITIONS` (`W=0, p=1`) | **VERIFIED** |
| **Multiple Comparisons (Holm-Bonferroni & Bonferroni)** | Cài đặt step-down thuần Python/NumPy không cần `statsmodels`: $p^{\text{adj}}_{(j)} = \min(1, \max_{k \le j}(m-k+1)p_{(k)})$ | Bỏ qua `None`/`NaN` khỏi kích thước họ $m$, giữ đúng chỉ số gốc, đảm bảo tính đơn điệu | Công thức: **VERIFIED**<br>Phương pháp mặc định `"holm"`: **PROVISIONAL / PENDING GVHD (`STAT-POL-01`)** |
| **Sensitivity Analysis (Failed Tasks & Outliers)** | Gắn cờ ngoại lệ phi phá hủy bằng `3×IQR` (`iqr_3x`) hoặc `1.5×IQR` (`iqr_1.5x`); chạy song song `all_completed` + `successful_tasks_only` + `without_flagged_outliers` | Không xóa thầm lặng dữ liệu; bắt chính xác ngoại lệ `950000 ms` (`SYN_P08`) và 2 tác vụ sai (`SYN_P03`, `SYN_P06`) | Cơ chế: **VERIFIED**<br>Ngưỡng `iqr_3x` & `dual_sensitivity`: **PROVISIONAL / PENDING GVHD (`STAT-POL-01`)** |

---

## 3. Tóm tắt Golden Dataset Tổng hợp (`ai-service/tests/golden_datasets.py`)

- **Cam kết nguồn dữ liệu:** 100% sinh tổng hợp trong bộ nhớ (`SYN_*`), không đọc Live DB, Test DB, `data/raw/`, `data/processed/`, hay `results/`.
- **Các kịch bản đã phủ đầy đủ:**
  - 4 điều kiện `D0`, `D1`, `D2_OFF`, `D2_ON`.
  - Xếp hạng có widget thiếu relevance, danh sách rỗng, `len < K`, `IDCG = 0` (`ZERO-REL`), task thiếu Ground Truth (`UNKNOWN-TASK`), widget trùng lặp, và Ground Truth rò rỉ bị chặn.
  - 8 participant đủ 4 điều kiện (`SYN_P01..P08`) + 2 participant thiếu cặp điều kiện (`SYN_P09` thiếu `D2_ON`, `SYN_P10` thiếu `D1`).
  - Failed tasks (`IsSuccessful=False`), outlier cực trị (`950000 ms`), cặp hiệu số bằng 0 (`SYN_P04: 3.8 vs 3.8`), mẫu nhỏ `n < 5`, duplicate API retry (`ClientSequence` & `RecommendationId` & `0.5s` `WidgetFeedback`), multi-preview 3 lần trên 1 recommendation, `UNPIN`-as-`CLICK`, auto-`VIEW` `DASHBOARD_CONTAINER`, phiên `ABORTED`/`IN_PROGRESS`/`ADMIN`/demo/cross-phase, và các dòng hỏng (`"NOT_A_NUMBER"`, `NaN`, `CORRUPT_STATUS`, ID rỗng).

---

## 4. Kết quả Thực thi `pytest` & Tính Tái lập

- **Lệnh thực thi (sandbox, không tạo `__pycache__` hay `.pytest_cache`):**
  ```powershell
  & 'C:\Users\ADMIN\AppData\Local\Programs\Python\Python310\python.exe' -B -m pytest ai-service/tests -v -p no:cacheprovider --tb=short
  ```
- **Exit code:** **`0`**
- **Tổng hợp:** **`25 passed in 15.43s`** (`12` tests Ranking Metrics + `3` tests User Acceptance Metrics + `10` tests Statistical Analysis).
- **Tính tái lập (Reproducibility):** Cả 3 test `test_deterministic_reproducibility` (Ranking DataFrame, User Acceptance 8 metrics, Repeated-Measures Statistical Analysis kèm Bootstrap CI `seed=20261210`) đều xác nhận **2 lần chạy độc lập cho kết quả giống hệt nhau 100%**.

---

## 5. Xác minh Rào chắn An toàn (Git, `results/`, Live DB, Production Containers)

| Hạng mục kiểm chứng | Kết quả |
|---|---|
| **Git Baseline (`git branch`, `git log -1`, `git status --short`)** | Branch `main`, HEAD `f3005bd`, `git status --short` giữ nguyên **18/18 mục** (tất cả file mới nằm gọn trong thư mục untracked `ai-service/` và `docs/`; **0 file tracked hay file cũ bị sửa**). |
| **Thư mục `results/` & `data/`** | **Không bị ghi đè hay thay đổi** (`results/P8-DATA-QUALITY-REPORT.md` và `data/` nguyên trạng). |
| **Backend / Frontend / SQL / Migration / Docker / `.env` / `requirements.txt`** | **0 thay đổi**; không cài thêm package nào; **chưa triển khai Pre-Pilot Patch hay Migration `006`**. |
| **Live DB (`adaptive_dashboard_db`)** | **14/14 bộ đếm bản ghi khớp 100% (`Δ = 0`)**, `ExperimentSessions = 9`, `pilot_sessions = 0`. |
| **4 Production Containers & `ActivePhase`** | Không restart/recreate (`StartedAt` giữ nguyên, `RestartCount = 0`), `ExperimentSettings__ActivePhase = MAIN`. |

---

**FINAL STOP GATE:** Đã hoàn tất **Evaluation STEP 2–4** (`25/25 pytest PASS`) và **Báo cáo so sánh kỹ thuật Migration 006**. Đang **DỪNG HOÀN TOÀN** chờ bạn nghiệm thu và phê duyệt riêng trước khi chuyển sang **Pre-Pilot Patch Implementation** (Option 1 vs Option 2) hoặc bất kỳ bước tiếp theo nào.
