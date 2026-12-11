# Kế hoạch Thực nghiệm Khoa học (Experiment Plan — Đồng bộ Phase 4.3 / Stage 1–2)

> **Trạng thái quản trị:** Phiên bản đồng bộ hoàn toàn với mã nguồn hiện tại (`Phase 4.3` + `Stage 1` + `Stage 2`). Các quyết định cốt lõi `QD-1..QD-5` vẫn tuân theo trạng thái phê duyệt tại `docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-GVHD-DECISION-PACKAGE.md`. Mọi giả thuyết `H1–H4` là **giả thuyết cần kiểm định**, tuyệt đối không phải kết luận có sẵn.

---

## 1. Câu hỏi và Giả thuyết Nghiên cứu

| Mã | Câu hỏi nghiên cứu (RQ) | Giả thuyết cần kiểm định (H) | So sánh chính |
|---|---|---|---|
| **RQ1** | Dashboard theo vai trò (`D1`) có hiệu quả hơn Dashboard cố định (`D0`)? | **H1:** `D1` giảm thời gian hoàn thành tác vụ và chi phí thao tác so với `D0`. | `D0` vs `D1` |
| **RQ2** | Dashboard kết hợp vai trò + hành vi (`D2`) có hiệu quả hơn chỉ theo vai trò (`D1`)? | **H2:** `D2` cải thiện hiệu quả tìm kiếm thông tin và độ khả dụng so với `D1`. | `D1` vs `D2` (`D2_OFF`, `D2_ON`) |
| **RQ3** | Phản hồi tường minh hay ngầm định hữu ích hơn trong xếp hạng widget? | **H3:** Kết hợp `Role + Implicit + Explicit` (`A3`) đạt chất lượng xếp hạng tốt hơn từng thành phần riêng (`A0`, `A1`, `A2`). | Offline Ablation `A0/A1/A2/A3` + `RECENCY_AWARE` + `POPULARITY` |
| **RQ4** | Giải thích đề xuất có cải thiện mức tin tưởng và chấp nhận đề xuất? | **H4:** `D2_ON` (có giải thích trung thực) đạt Trust Score và Acceptance Rate cao hơn `D2_OFF` (không giải thích). | Within-subject `D2_OFF` vs `D2_ON` |

---

## 2. Định nghĩa khóa cứng 4 Điều kiện Thực nghiệm (`D0`, `D1`, `D2_OFF`, `D2_ON`)

Cả 4 điều kiện sử dụng **cùng dữ liệu nghiệp vụ theo đúng quyền RBAC** của từng tài khoản (không thay đổi số liệu giữa các chế độ):

1. **`D0` — Fixed Dashboard:** Sắp xếp cố định theo thứ tự danh mục `Widget.Code ASC` (khóa kéo thả, không thích ứng, không đề xuất).
   - *Leadership:* `W01, W02, W03, W04, W14, W15`
   - *Lecturer:* `W05, W06, W07, W08, W09, W14, W15`
   - *Student:* `W10, W11, W12, W13, W14, W15`
2. **`D1` — Role-based Dashboard:** Sắp xếp theo độ ưu tiên tác vụ chuẩn của vai trò (`CanonicalD1RolePriorityOrders` trong `DatabaseSeeder.cs`, **khác biệt hoàn toàn với `D0` ở cả 3 vai trò**; khóa kéo thả, không thích ứng).
   - *Leadership:* `W02, W03, W15, W04, W01, W14`
   - *Lecturer:* `W08, W09, W15, W05, W06, W07, W14`
   - *Student:* `W11, W13, W15, W10, W12, W14`
3. **`D2_OFF` — Adaptive Dashboard (không giải thích):** Sử dụng thuật toán `A3` ($S = 0.4R + 0.4I + 0.2E$, cold-start ở `D1` cho đến khi đủ tín hiệu), cho phép Preview/Accept/Reject/Undo nhưng **ẩn hoàn toàn** lời giải thích tự nhiên, điểm số `S` và `MatchPercentage` (tuân thủ `FIND-A-03` / `QD-3`).
4. **`D2_ON` — Adaptive Dashboard (có giải thích trung thực):** Giống `D2_OFF` nhưng hiển thị giải thích trung thực theo yếu tố $R/I/E$ thực sự tác động đến thứ hạng.

Backend khóa chặt `ExperimentSession.CurrentCondition` trên cả `DashboardController` (`GetLayout`, `SaveLayout`) và `RecommendationsController` để người tham gia không thể vượt điều kiện đang đo.

---

## 3. Thiết kế Within-Subject, Counterbalancing 12 Block & Tách Giai đoạn D2

- **Phân tách Pilot và Main Study:**
  - **Pilot Study (`ExperimentPhase = PILOT`):** 5–8 người tham gia thật để kiểm tra độ hiểu hướng dẫn, thời lượng phiên, độ ổn định telemetry và ước lượng cỡ mẫu. Đóng băng hệ thống (Release Candidate) trước Main Study.
  - **Main Study (`ExperimentPhase = MAIN`):** 24–36 người tham gia thật (cỡ mẫu mục tiêu; nếu nhỏ hơn sẽ công bố rõ tính thăm dò). Tuyệt đối không gộp dữ liệu Pilot, tài khoản demo hoặc tài khoản `ADMIN` vào tập `MAIN`.
- **Counterbalancing 12 Block:** Hệ thống gán và khóa phía server theo 12 block cân bằng: **6 hoán vị** của $\{D0, D1, D2\}$ $\times$ **2 thứ tự** của $\{D2\_OFF \to D2\_ON,\; D2\_ON \to D2\_OFF\}$ nhằm kiểm soát hiệu ứng học tập (*learning effect*) và thứ tự (*carryover effect*).
- **Tách Giai đoạn D2 Learning vs. D2 Evaluation:**
  - Trước khi đo tác vụ ở `D2`, người tham gia trải qua **giai đoạn làm quen / thu thập tương tác (`D2_LEARNING`, tối thiểu 180 giây)** để hình thành hồ sơ sở thích thực tế.
  - Khi kết thúc làm quen, hệ thống thực hiện **Profile Freeze (`IsProfileFrozen = true`)** chuyển sang **`D2_EVALUATION`** để đo tác vụ ổn định mà không làm dịch chuyển bố cục giữa chừng.
- **Bộ 12 tác vụ cân bằng (`4 / 4 / 4` theo 3 vai trò):** Chấm điểm chính xác phía server (`CorrectAnswer`, không tiết lộ đáp án đúng trong khi đo). Trong khi bấm giờ, `ExperimentModal` tự thu gọn thành **thanh tác vụ nổi ở góc dưới phải** không che Dashboard; `ClickCount` chỉ đếm tương tác thực trên widget (`CLICK`/`FILTER`/`SEARCH`), `DwellTimeMs` đo theo từng widget và chặn trần tối đa `300.000 ms` (5 phút).

### 3b. Tiêu chuẩn Chọn Người tham gia (Participant Eligibility) — `PENDING GVHD`

> **Trạng thái: `PENDING GVHD APPROVAL`** — các tiêu chí dưới đây là **đề xuất trình GVHD**, chưa phải chính sách chính thức:

- **Pilot (5–8 người):** sinh viên/nghiên cứu viên có tài khoản email hợp lệ của trường; đồng ý tham gia (ký phiếu Informed Consent); không bắt buộc có kinh nghiệm với Dashboard đào tạo (cần đa dạng mức độ quen thuộc để ước lượng phương sai).
- **Main (24–36 người):** cùng tiêu chí cơ bản; ưu tiên cân bằng theo vai trò (≈ 8–12 người/vai trò: Lãnh đạo / Giảng viên / Sinh viên) để đủ số phiên cho 12 block; không tuyển người tham gia từng tham gia Pilot.
- **Tiêu chí loại trừ đề xuất:** người tham gia trực tiếp phát triển hệ thống; tài khoản `ADMIN`/demo; người không hoàn thành phiếu đồng thuận.
- *(Chờ GVHD quyết định chính thức ngành học / năm học / mức bắt buộc trước khi tuyển.)*

### 3c. Các Đe dọa Hiệu lực (Threats to Validity)

| Nhóm đe dọa | Đe dọa | Biện pháp giảm thiểu |
|---|---|---|
| Internal validity | Hiệu ứng học tập/thứ tự giữa các điều kiện | 12 block counterbalanced (6 hoán vị × 2 thứ tự explanation), gán tự động phía server |
| Internal validity | Khác biệt hồ sơ hành vi giữa `D2_OFF` và `D2_ON` | Profile Freeze (`IsProfileFrozen`) trước khi vào giai đoạn đánh giá |
| Internal validity | Nhiễu do meta-UI / dwell time bất thường | Loại meta-UI khỏi `ImplicitScore`; trần dwell 300 s; `InteractionCount` do server tính |
| Construct validity | `TrustScore` đo nhầm khái niệm | Tách `SatisfactionScore` (DEC-01/02); 3 thang độc lập SUS / Raw NASA-TLX / Trust |
| Construct validity | Nhãn relevance vòng tròn (target leakage) | Ground Truth độc lập G-03 chấm mù bởi chuyên gia + anti-leakage fail-closed |
| External validity | Dữ liệu nghiệp vụ mô phỏng, quy mô nhỏ | Công bố rõ tính thăm dò; Main Study 24–36 người theo power analysis sau Pilot |
| Statistical conclusion | So sánh bội / p-hacking | Holm-Bonferroni; chính sách phân tích đóng băng trước (QD-5); sensitivity analysis thay vì xóa outlier |
| Statistical conclusion | Dữ liệu khuyết / phiên bỏ dở | Complete-case cho phiên COMPLETED đủ 4 điều kiện; báo cáo attrition (CONSORT-style) |

---

## 4. Kịch bản Demo & Xác minh Bắt buộc: Giảng viên A vs. Giảng viên B (Mục V)

Để chứng minh cơ chế thích ứng thực sự xuất phát từ dữ liệu hành vi (không lập trình cứng):

1. Khởi tạo 2 tài khoản cùng vai trò `LECTURER` (Giảng viên A và Giảng viên B), cùng bật `ResearchConsent = true`, nhận cùng bố cục `D1` ban đầu (`W08, W09, W15, W05, W06, W07, W14`).
2. **Giảng viên A** thao tác lọc/nhấp nhiều trên *Tiến độ bài tập (`W05`)* và *Tỷ lệ nộp bài (`W06`)*, đánh giá tích cực `W05`.
3. **Giảng viên B** thao tác lọc/nhấp nhiều trên *Sinh viên có nguy cơ (`W08`)* và *Phân bố điểm lớp (`W07`)*, đánh giá tích cực `W07`, `W08`.
4. Chạy `GET /api/recommendations?algorithm=A3` → A và B nhận **thứ tự đề xuất phân kỳ rõ rệt** (`W05` lên top của A; `W08`/`W07` lên top của B), kèm giải thích trung thực theo số lần lọc và phản hồi cá nhân.
5. Kiểm tra luồng **Preview → Accept → Save → Undo** và xác minh log/hồ sơ sở thích trong `InteractionDrawer` & trang `M10`.
6. **Xác minh tự động:** Kịch bản này đã được tự động hóa trong `Stage1PrePilotRemediationTests.Phase15_LecturerA_And_LecturerB_ReceiveDivergent_D2_Rankings_FromBehavior`.

---

## 5. Đánh giá Offline, Ablation Study (`A0–A3`) & Ground Truth Độc lập (`G-03`)

- **Cấm tuyệt đối rò rỉ nhãn vòng tròn (Target Leakage):** `ai-service/evaluation/data_cleaner.py` đã xóa bỏ hoàn toàn việc suy `GradedRelevance` từ `UserPreferences`, `Recommendations.Status` hay `IsPinned`.
- **Ground Truth độc lập (`G-03`):** Sử dụng gán nhãn chuyên gia mù (76 cặp widget–tác vụ, thang 0–3, `AnnotationSource = EXPERT_RUBRIC_G03`), kiểm tra độ đồng thuận (Quadratic Weighted $\kappa$ / Krippendorff's $\alpha$) và **khóa mã băm SHA-256** trước khi chạy đánh giá (`ai-service/evaluation/ground_truth.py`).
- **Tách tập theo người dùng theo trục thời gian:** `split_interactions_by_user_chronological` đảm bảo không rò rỉ tương tác tương lai về quá khứ.
- **Các biến thể so sánh:** `A0` (Role only), `A1` (Role + Implicit), `A2` (Role + Explicit), `A3` (Role + Implicit + Explicit), `RECENCY_AWARE` (half-life 7 ngày), `POPULARITY`.

---

## 6. Bộ Chỉ số và Quy trình Phân tích Thống kê (`ai-service/evaluation/`)

Pipeline thực thi tự động qua CLI `scripts/run_full_evaluation.py`:

| Nhóm chỉ số | Chỉ số cụ thể | Kiểm định thống kê áp dụng |
|---|---|---|
| **Hiệu năng tác vụ** | `DurationMs`, `ClickCount` | Shapiro-Wilk trên sai phân cặp → Paired $t$-test (Cohen's $d_z$, Hedges' $g_z$) hoặc Wilcoxon signed-rank (Rank-Biserial $r_{rb}$); Friedman + Kendall's $W$; hiệu chỉnh Holm-Bonferroni; 95% CI (Student-$t$ & Bootstrap). |
| **Độ chính xác tác vụ** | `Task Success Rate` (nhị phân) | **McNemar's test** (`mcnemar_paired_binary_test`: exact binomial cho cặp bất đồng $< 25$, chi-square hiệu chỉnh liên tục cho $\ge 25$). |
| **Trải nghiệm & Tin tưởng** | `SUS` (0–100), `Raw NASA-TLX` (0–100), `Trust Score` (1–5) | So sánh lặp lại theo cặp trên từng người tham gia (`D0`, `D1`, `D2_OFF`, `D2_ON`); `SatisfactionScore` không còn sao chép từ `TrustScore`. |
| **Chấp nhận đề xuất** | `Acceptance Rate`, `Rejection Rate`, `Preview Rate`, `Undo Rate`, `Pin/Hide/Like/Dislike` | `user_acceptance_metrics.py` (tách biệt theo `ExperimentPhase` và `DashboardCondition`). |
| **Xếp hạng Offline** | `NDCG@k`, `Precision@k`, `MRR@k` | `ranking_metrics.py` trên Ground Truth độc lập `G-03`. |
| **Kiểm tra độ vững** | Sensitivity Analysis | Báo cáo song song có/không có failed tasks và ngoại lệ `IQR` (không xóa thầm lặng dữ liệu thật); xuất biểu đồ `matplotlib` vào `results/evaluation/`. |
