# PHIẾU TRÌNH DUYỆT QUYẾT ĐỊNH KHOA HỌC (GVHD DECISION PACKAGE) — PHASE 4.3

- **Dự án:** `AdaptiveDashboardResearch`
- **Ngày lập:** `2026-12-10` (UTC+7)
- **Mục đích:** Tổng hợp **toàn bộ 5 nhóm quyết định khoa học còn tồn đọng** từ Phase 3.6 đến Phase 4.3 STEP 0 vào một phiếu trình duyệt duy nhất để Giảng viên hướng dẫn (GVHD) xem xét và phê duyệt, làm căn cứ đóng băng **Evaluation Pipeline (B10)**, **Pilot Study**, và **Main Study**.
- **Nguyên tắc:** Tài liệu chỉ trình bày phương án, ưu/nhược điểm và tác động kỹ thuật-khoa học — **tuyệt đối không tự phê duyệt thay GVHD**.

---

## Tóm tắt Nhanh 5 Nhóm Quyết định Cần Chốt

| Mã | Tên quyết định | Mức độ khẩn cấp | Ảnh hưởng nếu chưa chốt |
|---|---|---|---|
| **QD-1 (`G-03`)** | Phương pháp gán nhãn Ground Truth độc lập cho Ablation `A0–A3` (RQ3) | **CHẶN CỨNG B10** | Không thể cài đặt/chạy `Precision@K`, `NDCG@K`, `MRR@K` chính thức cho RQ3 |
| **QD-2 (`M-4`)** | Trọng số tương tác bổ sung `SEARCH +1.5` & `RESIZE +1.0` | **CHẶN MAIN STUDY** *(không chặn Pilot)* | Nếu đổi trọng số sau khi chạy phải nâng `AlgorithmVersion` và không gộp dữ liệu cũ |
| **QD-3 (`FIND-A-03`)** | Chuẩn hóa cold-start `E = 0.5`, clamp `MatchPercentage` `50..99` & hiển thị ở `D2_OFF` | **TRƯỚC PILOT / MAIN** | Ảnh hưởng diễn giải cold-start `A3` và độ sạch biến độc lập `D2_OFF` (RQ4) |
| **QD-4 (`P3.6 DEC-01..06`)** | Phê duyệt chính thức 6 quyết định khung học thuật từ Phase 3.6 (gồm `RQ1–RQ4` & đưa `SASRec` sang Future Work) | **TRƯỚC MAIN / BẢO VỆ** | Về mặt kỹ thuật đã cài đặt xong, nhưng hồ sơ học thuật vẫn mang nhãn `PENDING GVHD` |
| **QD-5 (`STAT-POL-01`)** | Chính sách thống kê (Missing pairs, Failed tasks, Outliers, $\alpha=0.05$, Holm-Bonferroni, công thức 8 chỉ số User Acceptance) | **CHẶN STEP 3–4 (Python Stats)** | Cần chốt trước khi chạy kiểm định suy luận để tránh cáo buộc p-hacking / chọn quy tắc hậu kiểm |

---

## QUYẾT ĐỊNH 1 (`G-03`): INDEPENDENT RELEVANCE GROUND TRUTH (RQ3 / B10)

- **Bối cảnh:** Kiểm toán STEP 0 xác nhận heuristic hiện tại trong `ai-service/evaluation/data_cleaner.py:283-362` bị **rò rỉ vòng tròn** (`85.1%` nhãn mức 3 lấy từ `MeaningfulInteractionCount >= 2`, `96.9%` nhãn mức 2 lấy từ `IsPinnedInActiveLayout`, không có ngưỡng thời gian). Toàn bộ không gian đánh giá của hệ thống gồm **15 widget × 3 vai trò × 12 tác vụ = đúng 76 cặp `(Role, Task, AllowedWidget)`** (chi tiết trong `PHASE-4.3-EVALUATION-STEP1-GROUND-TRUTH-PROTOCOL.md`).

### Các tiểu mục cần GVHD chọn trong `G-03`

1. **Thang điểm Relevance (`RelevanceScale`):**
   - `[ ]` **Phương án A (Khuyến nghị):** Thang 3 mức `{0, 1, 2}` (`2 = Thiết yếu / đích trực tiếp`, `1 = Hỗ trợ ngữ cảnh`, `0 = Không liên quan`), ngưỡng nhị phân chính `rel >= 2` và kiểm tra độ nhạy `rel >= 1` (khớp `PHASE-3.7-EXPERIMENT-PROTOCOL-PROPOSAL.md:62`).
   - `[ ]` **Phương án B:** Thang 4 mức `{0, 1, 2, 3}` (`3 = Đích bắt buộc`, `2 = Phân tích hỗ trợ`, `1 = Ngữ cảnh nhẹ`, `0 = Không liên quan`), ngưỡng nhị phân `rel >= 2`.
2. **Nguồn nhãn chính & bổ trợ (`AnnotationSource`):**
   - `[ ]` **Phương án 1 (Khuyến nghị):** Dùng **Tầng 2 (`CONSENSUS_ADJUDICATED` từ $\ge 2$ chuyên gia chấm mù 76 cặp)** làm **Primary Ground Truth** cho Ablation `A0–A3`, kèm **Tầng 1 (`TASK_SPEC_OBJECTIVE` theo `TargetWidgetId`)** làm baseline kiểm chứng tối thiểu.
   - `[ ]` **Phương án 2:** Như Phương án 1 + bổ sung **Tầng 3a (`PARTICIPANT_UTILITY_BLINDED`)** — khảo sát ngắn cuối phiên để người tham gia chấm mức hữu ích `0–2` của từng widget thuộc vai trò mình (đo cá nhân hóa ở mức từng cá nhân).
   - `[ ]` **Phương án 3:** Như Phương án 1 + bổ sung **Tầng 3b (`TEMPORAL_HOLDOUT_STRICT`)** — tách cứng thời điểm $T_{\text{freeze}}$ (`LEARNING` → ranking; `EVALUATION` → hành vi hậu kiểm không dùng `Accept/Reject`) làm phân tích bổ trợ (ghi nhận rõ giới hạn exposure bias).
3. **Số lượng chuyên gia & ngưỡng đồng thuận (Inter-Rater Agreement):**
   - `[ ]` **Đề xuất:** Tối thiểu **2 chuyên gia độc lập** (che mù thứ hạng & trọng số), dùng **Quadratic Weighted Cohen's $\kappa$** (hoặc **Krippendorff's $\alpha$ ordinal** nếu $\ge 3$ người), ngưỡng chấp nhận **$\ge 0.60$** (mục tiêu **$\ge 0.70$**), hòa giải 100% cặp lệch và đóng băng bằng `AnnotationVersion` (`gt-v1.0.0`) + `SHA-256` trước khi chạy đánh giá.
   - `[ ]` **Ý kiến khác của GVHD:** `__________________________________________________`

---

## QUYẾT ĐỊNH 2 (`M-4`): TRỌNG SỐ NGẦM ĐỊNH `SEARCH +1.5` VÀ `RESIZE +1.0`

- **Bối cảnh:** Danh mục hành vi ban đầu nêu `VIEW +0.1`, `CLICK +1.0`, `FILTER +2.0`, `PIN +3.0`, `MOVE +1.0`, `HIDE -2.0`. Mã nguồn thực tế (`InteractionsController.cs:835-848`) bổ sung `SEARCH +1.5` và `RESIZE +1.0` (đã ghi chú chờ GVHD từ Phase 4.0 & Phase 4.3B B8).
- **Ảnh hưởng:** Thay đổi trực tiếp `ImplicitScore` → ảnh hưởng `A1` (50%), `A3` (40%), `RECENCY_AWARE` (40%). Nếu thay đổi sau khi đã thu thập dữ liệu, bắt buộc tăng `AlgorithmVersion` (ví dụ `A3-HYBRID_WEIGHTED-v2`) và không gộp mẫu giữa hai phiên bản.

### Phương án trình chọn
- `[ ]` **Phương án A (Khuyến nghị):** **Giữ nguyên** `SEARCH +1.5` và `RESIZE +1.0`, cập nhật bảng trọng số đầy đủ 8 hành vi vào tài liệu phương pháp nghiên cứu (`behavior-data-design.md`, `research-methodology.md`), giữ `AlgorithmVersion = A3-HYBRID_WEIGHTED` nhất quán từ Pilot sang Main Study.
- `[ ]` **Phương án B:** **Bỏ** trọng số `SEARCH` và `RESIZE` (đưa delta về `0.0`, chỉ giữ log hành vi) để khớp chặt danh mục 6 hành vi gốc; nâng `AlgorithmVersion` trước khi bắt đầu thu thập dữ liệu chính thức.

---

## QUYẾT ĐỊNH 3 (`FIND-A-03` / `AL-01` / `B-21`): COLD-START `E = 0.5`, `MatchPercentage` CLAMP & HIỂN THỊ Ở `D2_OFF`

- **Bối cảnh:**
  1. Trong `A3` ($0.4R + 0.4I + 0.2E$), khi người dùng chưa có phản hồi tường minh (`ExplicitScore == null`), `RecommendationEngineService.cs:151-159` gán trung tính $E = 0.5$ (tạo sàn $+0.10$, không renormalize trọng số về $0.5R + 0.5I$).
  2. **MatchPercentage (cập nhật kỹ thuật 11/12/2026):** Bản vá Phase 1.5 đã bỏ sàn 50% ở đường **sinh batch** (`RecommendationEngineService.cs:336-337` — "Honest MatchPercentage", hiển thị trung thực $0$–$100\%$ theo `FinalScore`). Đường **tái sử dụng batch** (`RecommendationEngineService.cs:489`) hiện vẫn giữ clamp cũ $50$–$99$ — tức cùng một batch có thể hiển thị % khác nhau giữa lần đọc đầu và lần đọc sau (chỉ ảnh hưởng hiển thị, không ảnh hưởng dữ liệu lưu trữ). Bất nhất này đã được ghi nhận trong `G1-FOLLOWUP-AUDIT-REPORT.md` và **hoãn sửa trong thời gian Pilot** (quyết định vận hành D1, 11/12/2026) — GVHD xem đây là thông tin ngữ cảnh, không phải hạng mục chốt trong QD-3.
  3. Tại điều kiện `D2_OFF` (`ShowExplanations = false`), văn bản lý do `reason` đã bị ẩn ở API, và sau bản vá Phase 1.5 cả `matchPercentage`, `S=score` lẫn `preview.changes[].summary` đều đã bị ẩn/trung tính hóa đồng bộ ở `RecommendationsController.cs` và `RecommendationCard.tsx` (xem Phụ lục Cập nhật Trạng thái Kỹ thuật).

### Phương án trình chọn
- **3a. Trung tính `E = 0.5` khi thiếu Explicit:**
  - `[ ]` **Phương án A (Khuyến nghị):** Giữ nguyên `E = 0.5` (nhất quán với kế hoạch gốc & toàn bộ test hiện tại) và công bố rõ quy ước toán học trong mục phương pháp.
  - `[ ]` **Phương án B:** Đổi sang renormalize trọng số khi thiếu Explicit (yêu cầu sửa backend + nâng `AlgorithmVersion`).
- **3b. Hiển thị `MatchPercentage` / `Score` ở `D2_OFF`:**
  - `[ ]` **Phương án A (Khuyến nghị cho độ sạch RQ4):** Ẩn cả `matchPercentage%`, `S=score`, và trung tính hóa `preview.changes[].summary` khi `ShowExplanations = false` (`D2_OFF`), để `D2_OFF` thực sự không chứa tín hiệu giải thích định lượng; giữ nguyên hiển thị ở `D2_ON`.
  - `[ ]` **Phương án B:** Giữ hiển thị `matchPercentage%` ở cả `D2_OFF` và `D2_ON`, chỉ ẩn câu giải thích ngôn ngữ tự nhiên `reason` (cần ghi nhận trong thiết kế thí nghiệm RQ4).

---

## QUYẾT ĐỊNH 4 (`P3.6 DEC-01..DEC-06`): XÁC NHẬN CHÍNH THỨC KHUNG HỌC THUẬT

> **Ghi chú đối chiếu:** Hệ thống đã triển khai kỹ thuật đầy đủ theo các phương án khuyến nghị bên dưới trong Phase 4.2B/4.3B, nhưng sổ `PHASE-3.6-GVHD-DECISION-LOG.md` vẫn đang mang trạng thái `PENDING GVHD`. (Lưu ý: đánh số `DEC-01..06` dưới đây là đánh số học thuật Phase 3.6, tách biệt với mã triển khai nội bộ Phase 4.2.)

| Mã Phase 3.6 | Nội dung khung học thuật đã triển khai | Xác nhận GVHD |
|---|---|---|
| **DEC-01** | Bỏ sao chép `TrustScore` sang `SatisfactionScore` (`SatisfactionScore = null`), đánh giá chủ quan bằng 3 thang đo độc lập: **SUS (0–100)**, **Raw NASA-TLX (0–100)**, **TrustScore (1–5)**. | `[ ] Đồng ý` / `[ ] Sửa đổi` |
| **DEC-02** | Bộ **12 tác vụ cân bằng `4/4/4`** (`LEADERSHIP`: `LEA-T1..T4`, `LECTURER`: `T1..T4`, `STUDENT`: `STU-T1..T4`), chấm đúng/sai động trên server (`CorrectAnswer`) và dạng câu hỏi tương đương M1 chống học thuộc. | `[ ] Đồng ý` / `[ ] Sửa đổi` |
| **DEC-03** | Cân bằng thứ tự điều kiện tự động trên server bằng **12 block đầy đủ** (6 hoán vị `{D0, D1, D2}` × 2 thứ tự `{D2_OFF→D2_ON, D2_ON→D2_OFF}`), khóa điều hướng thủ công trong phiên. | `[ ] Đồng ý` / `[ ] Sửa đổi` |
| **DEC-04** | Thiết kế **within-subjects** cho `D2_OFF` vs `D2_ON` trên cùng hồ sơ `D2` đã đóng băng (sau pha `LEARNING ≥ 180s`); cỡ mẫu **Pilot: 5–8 người** (hoặc 6–9) để kiểm chứng quy trình & ước lượng phương sai, sau đó chạy **Power Analysis** để chốt cỡ mẫu **Main Study** (dự kiến 24–36 người). | `[ ] Đồng ý` / `[ ] Sửa đổi` |
| **DEC-05** | Tiêu chí chuyển từ Pilot sang Main Study (0 lỗi nghiêm trọng, 100% đủ 4 điều kiện, 0 orphan/duplicate, xuất CSV sạch) & chạy Offline Ablation `A0–A3` theo `G-03`. | `[ ] Đồng ý` / `[ ] Sửa đổi` |
| **DEC-06** | Chốt lời văn chính thức **4 câu hỏi nghiên cứu `RQ1–RQ4` và 4 giả thuyết `H1–H4`** trong `docs/research/research-questions.md` (thuật toán chính: **Role-aware Hybrid Weighted Ranking `A3`** + **Recency-aware Decay half-life 7 ngày**; chuyển `SASRec` / Deep Learning sang **Hướng phát triển tương lai / Future Work**). | `[ ] Đồng ý` / `[ ] Sửa đổi` |

---

## QUYẾT ĐỊNH 5 (`STAT-POL-01`): CHÍNH SÁCH PHÂN TÍCH THỐNG KÊ & ĐỊNH NGHĨA CHỈ SỐ

### 5a. Chính sách Dữ liệu Khuyết, Ngoại lệ & Mức Ý nghĩa
1. **Mức ý nghĩa & kiểm định:** $\alpha = 0.05$, **hai phía (two-tailed)**, hiệu chỉnh so sánh bội **Holm-Bonferroni**; dùng **Shapiro-Wilk** trên hiệu số ghép cặp để chọn **Paired $t$-test** (kèm **Cohen's $d_z$**) vs **Wilcoxon Signed-Rank** (kèm **Rank-Biserial $r$**); **Friedman** (kèm **Kendall's $W$**) cho so sánh tổng thể 3+ điều kiện; chỉ chạy kiểm định suy luận khi $N_{\text{paired}} \ge 5$ (dưới 5 chỉ báo cáo mô tả).
   - `[ ] Đồng ý` / `[ ] Điều chỉnh:` `_________________________________________`
2. **Dữ liệu khuyết / phiên bỏ dở (`Missing Data`):**
   - `[ ]` **Đề xuất:** Chỉ đưa phiên `COMPLETED` đủ 4 điều kiện (complete-case) vào kiểm định repeated-measures ghép cặp; loại hoàn toàn phiên `ABORTED`, `IN_PROGRESS` (gồm 5 phiên legacy), `ADMIN`, và tài khoản thử nghiệm; **báo cáo đầy đủ số lượng và lý do loại trừ** (sơ đồ attrition/CONSORT).
3. **Tác vụ trả lời sai (`IsSuccessful = false`) khi phân tích `DurationMs` & `InteractionCount`:**
   - `[ ]` **Phương án A (Khuyến nghị):** **Báo cáo song song** — Phân tích chính trên **tất cả tác vụ hoàn thành** (phản ánh nỗ lực thực tế, tránh thiên vị sống sót), kèm **phân tích độ nhạy (sensitivity analysis)** riêng trên tập tác vụ đúng (`IsSuccessful = true`).
   - `[ ]` **Phương án B:** Chỉ phân tích `DurationMs` trên tác vụ đúng (`IsSuccessful = true`).
4. **Xử lý giá trị ngoại lệ (`Outliers`):**
   - `[ ]` **Đề xuất:** **Không xóa thầm lặng** bất kỳ điểm dữ liệu thật nào; tự động gắn cờ ngoại lệ (ví dụ quy tắc `3×IQR` hoặc thời gian bất thường do gián đoạn) và chạy **sensitivity analysis** (báo cáo kết quả có và không có outlier) để chứng minh độ vững của kết luận.

### 5b. Định nghĩa Chuẩn 8 Chỉ số User Acceptance (Cho STEP 3 — Python Metrics)
Đề xuất trình GVHD xác nhận tử số / mẫu số chuẩn (tính riêng theo `ExperimentPhase`, `DashboardCondition` `D2_OFF`/`D2_ON`, và `AlgorithmVersion` trên các phiên `COMPLETED`):

| # | Chỉ số | Tử số đề xuất | Mẫu số đề xuất | Xác nhận |
|---:|---|---|---|---|
| 1 | **Acceptance Rate** | Số đề xuất `ACCEPTED` (chốt sau undo) | `ACCEPTED + REJECTED` (Decision AR) và báo cáo kèm `/ TOTAL_SHOWN` (Impression AR) | `[ ]` |
| 2 | **Rejection Rate** | Số đề xuất `REJECTED` (chốt sau undo) | `ACCEPTED + REJECTED` (Decision RR) và báo cáo kèm `/ TOTAL_SHOWN` (Impression RR) | `[ ]` |
| 3 | **Preview Rate** | Số đề xuất (hoặc batch) unique có $\ge 1$ lần mở Preview | Tổng số đề xuất (hoặc batch) được hiển thị *(gộp multi-preview trên cùng `recommendationId`)* | `[ ]` |
| 4 | **Undo Rate** | Số lần hoàn tác bố cục `AI_ADAPTATION` (sau khi đồng bộ 2 luồng Undo) | Tổng số lần `ACCEPTED` ban đầu (bao gồm cả các lần sau đó bị Undo) | `[ ]` |
| 5 | **Pin Statistics** | Tổng số lượt `PIN` & số widget unique được ghim trong phiên | Số phiên / số người tham gia (`mean ± SD` mỗi phiên và phân bố theo widget) | `[ ]` |
| 6 | **Hide Statistics** | Tổng số lượt `HIDE` & số widget unique bị ẩn trong phiên | Số phiên / số người tham gia (`mean ± SD` mỗi phiên và phân bố theo widget) | `[ ]` |
| 7 | **Like Statistics** | Tổng số lượt `LIKE` unique/final theo `(SessionId, WidgetId)` trong `WidgetFeedbacks` | Tổng số lượt đánh giá tường minh (`LIKE + DISLIKE`) và trung bình mỗi phiên | `[ ]` |
| 8 | **Dislike Statistics** | Tổng số lượt `DISLIKE` unique/final theo `(SessionId, WidgetId)` trong `WidgetFeedbacks` | Tổng số lượt đánh giá tường minh (`LIKE + DISLIKE`) và trung bình mỗi phiên | `[ ]` |

---

## Phụ lục Cập nhật Trạng thái Kỹ thuật (Stage 1 & Stage 2 — 11/12/2026)

Toàn bộ các hạng mục kỹ thuật phục vụ 5 quyết định `QD-1..QD-5` đã được hoàn thiện và kiểm chứng tự động (chờ GVHD ký duyệt chính thức trước khi chạy Pilot):

| Mã | Quyết định cần GVHD chốt | Trạng thái kỹ thuật hiện tại | Trạng thái phê duyệt |
|---|---|---|---|
| **QD-1 (`G-03`)** | Giao thức Ground Truth độc lập 76 cặp + SHA-256 | Đã xóa bỏ hoàn toàn Target Leakage khỏi `data_cleaner.py`; đã xây dựng `ground_truth.py` & template `data/ground_truth/task_widget_relevance_template.csv` (`31/31 pytest PASS`). | `PENDING GVHD APPROVAL` |
| **QD-2 (`M-4`)** | Trọng số hành vi (`SEARCH +1.5`, `RESIZE +1.0`) | Đã ghi rõ trong `InteractionsController.cs` & `behavior-data-design.md`, sẵn sàng giữ hoặc gỡ theo quyết định chốt. | `PENDING GVHD APPROVAL` |
| **QD-3 (`FIND-A-03`)** | Ẩn hoàn toàn điểm số & `MatchPercentage` ở `D2_OFF` | Đã áp dụng ẩn đồng bộ tại Backend (`RecommendationsController.cs`) và Frontend (`RecommendationCard.tsx`), sẵn sàng cho RQ4/H4. | `PENDING GVHD APPROVAL` |
| **QD-4 (`DEC-01..06`, `RQ1–RQ4`)** | Khóa RQ/H, 12 tác vụ `4/4/4`, và phân tách `D0 != D1` | Đã sửa `DatabaseSeeder.CanonicalD1RolePriorityOrders` tách biệt hoàn toàn `D0` và `D1` ở cả 3 vai trò (`27/27 unit tests PASS`). | `PENDING GVHD APPROVAL` |
| **QD-5 (`STAT-POL-01`)** | Chính sách thống kê, outlier, failed tasks & McNemar | Đã triển khai đầy đủ trong `statistical_analysis.py` (kèm McNemar & sensitivity analysis) và CLI `scripts/run_full_evaluation.py`. | `PENDING GVHD APPROVAL` |

---

## Khu vực Xác nhận của Giảng viên Hướng dẫn (GVHD)

- **Giảng viên hướng dẫn:** `____________________________________________`
- **Ngày phê duyệt:** `____ / ____ / 2026`
- **Ghi chú / Yêu cầu chỉnh sửa bổ sung:**
  - `____________________________________________________________________`
  - `____________________________________________________________________`
