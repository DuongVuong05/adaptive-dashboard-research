# Kế hoạch Thực nghiệm Khoa học (Experiment Plan — Đồng bộ Phase 4.3 / Stage 1–2)

> **Trạng thái quản trị:** Phiên bản đồng bộ hoàn toàn với mã nguồn hiện tại (`Phase 4.3` + `Stage 1–3`) và gói quyết định **`QD-1..QD-5` đã được GVHD phê duyệt ngày 23/12/2026** tại `docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-GVHD-DECISION-PACKAGE.md` (v1.1). Mọi giả thuyết `H1–H4` là **giả thuyết cần kiểm định**, tuyệt đối không phải kết luận có sẵn.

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

### 3b. Tiêu chuẩn Chọn Người tham gia (Participant Eligibility) — `APPROVED BY GVHD (2026-12-23)`

> **Trạng thái: `APPROVED BY GVHD (2026-12-23)`** trên `PHASE-4.3-GVHD-DECISION-PACKAGE.md` v1.1:

- **Pilot (5–8 người, chọn 6–8 người theo QD-4 `PA3-A`):** tuyển **3–4 Giảng viên (`LECTURER`) + 3–4 Sinh viên (`STUDENT`)** có tài khoản email hợp lệ của trường, tự nguyện ký phiếu Informed Consent. Do lỗ hổng kỹ thuật `F3-08` trên Live PILOT đóng băng (`LEADERSHIP` hiện miễn khóa điều kiện), không đưa tài khoản `LEADERSHIP` chưa khóa vào mẫu Pilot định lượng (`E3-1`); bổ sung 1–2 buổi kiểm tra độ rõ đề bài định tính (`TASK_CLARITY_CHECK`) cho `LEA-T1..T4` tách biệt khỏi dữ liệu Pilot.
- **Main (24–36 người, chốt sau Power Analysis theo bội số 12):** cùng tiêu chí cơ bản; áp dụng `PA4-M1` tuyển cân bằng **3 vai trò** (`LEADERSHIP`/`LECTURER`/`STUDENT`, ≈ 8–12 người/vai trò) sau khi tách quyền coordinator khỏi `RoleCodes.Leadership` ở BƯỚC 5.6; không tuyển lại người đã tham gia Pilot.
- **Tiêu chí loại trừ:** người tham gia trực tiếp phát triển hệ thống; tài khoản `ADMIN`/demo; người không hoàn thành phiếu đồng thuận.

### 3c. Các Đe dọa Hiệu lực (Threats to Validity)

| Nhóm đe dọa | Đe dọa | Biện pháp giảm thiểu |
|---|---|---|
| Internal validity | Hiệu ứng học tập/thứ tự giữa các điều kiện | 12 block counterbalanced (6 hoán vị × 2 thứ tự explanation), gán tự động phía server |
| Internal validity | Khác biệt hồ sơ hành vi giữa `D2_OFF` và `D2_ON` | Profile Freeze (`IsProfileFrozen`) trước khi vào giai đoạn đánh giá |
| Internal validity | Nhiễu do meta-UI / dwell time bất thường | Loại meta-UI khỏi `ImplicitScore`; trần dwell 300 s; `InteractionCount` do server tính |
| Internal validity | Dư âm trí nhớ (carryover) ở 6 block `ON_FIRST` (`D2_ON → D2_OFF`) | Phân tầng `OFF_FIRST`/`ON_FIRST`, kiểm tra Sequence/Period (Hills-Armitage) và phân tích bổ trợ giai đoạn đầu `D2_OFF(OFF_FIRST)` vs `D2_ON(ON_FIRST)` theo QD-5 |
| Construct validity | Thiếu impression telemetry trong Live PILOT & post-session carryover ở Secondary GT (`2A`) | Pilot chỉ dùng `AcceptanceRate_Proxy`/`PreviewRate_Proxy` (cấm so ngang Main), triển khai Impression Telemetry 10 trường trước Main; báo cáo minh bạch giới hạn Secondary GT |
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
- **Ground Truth độc lập (`G-03` — `PA-3 v1.1`, `APPROVED BY GVHD 2026-12-23`):** Gồm 2 trục tách biệt (không gộp): (1) **Primary GT:** 2 chuyên gia độc lập chấm mù 76 cặp `(Role, Task, AllowedWidget)` theo **rubric 3 mức `{0, 1, 2}`** + người thứ 3 (`ADJUDICATOR_01`) hòa giải (`228 dòng`, `AnnotationSource = CONSENSUS_ADJUDICATED`, Quadratic Weighted $\kappa_w \ge 0.60$), đánh giá theo hướng `3A` với `primary_focus_task_mapping_v1.0.0.csv` lập trước khi xem ranking; (2) **Secondary GT (`2A`):** phiếu `(User, Widget)` thang `0–2` thu ngoài hệ thống ngay sau phiên. Khóa mã băm **SHA-256 tách riêng** trong `manifest.json` (`ai-service/evaluation/ground_truth.py`).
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
