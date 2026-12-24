# QD-5 — CHÍNH SÁCH THỐNG KÊ (`STAT-POL-01`), `QD-5b` & PRE-PILOT ACCEPTANCE CHECKLIST

- **Dự án:** AdaptiveDashboardResearch
- **Ngày xuất bản:** 2026-12-23 (UTC+7)
- **Trạng thái đặc tả:** **`APPROVED BY GVHD (2026-12-23)`** *(đã phê duyệt trọn bộ `PA-5.1A..5.7A`, $\Delta_{\text{TLX}} = +5.0/100$, Eligibility, Retention 12 tháng / hủy khóa 30 ngày và `QD-5b`)*
- **Trạng thái mã nguồn Python:** Các kiểm định lõi (`Friedman`, `Paired t`, `Wilcoxon`, `Holm-Bonferroni`, `McNemar`) đã có trong `ai-service/evaluation/statistical_analysis.py` (`31/31 pytest`), nhưng cần các bản nâng cấp quan trọng ở **BƯỚC 5 (Pre-Main)** cho `run_full_evaluation.py` (sửa lỗi `evaluate_ranking_dataframe` thiếu đối số `ground_truth_df`, bổ sung đủ biến & `--phase`), Carryover, Power Analysis, per-participant `AcceptanceRate` và đồng bộ `QD-3 Patch 6`.

---

## 1. Chính sách Phân tích Thống kê Khóa Nội Bộ (`STAT-POL-01` — `PA-5.1A` → `PA-5.6A`)

### 1.1. Primary Outcomes, Secondary Outcomes & Phép So Sánh Hoạch Định (`PA-5.1A`)

| Câu hỏi / Giả thuyết | Phép so sánh chính (*a priori planned contrasts*) | Primary Outcomes | Secondary / Safety Outcomes |
|---|---|---|---|
| **RQ1 / H1** | `D0` vs `D1` | `DurationMs`, `SUS` | `ClickCount`, `Task Success Rate`, `Raw NASA-TLX` |
| **RQ2 / H2** | Tách rõ 2 cặp hoạch định:<br>• **`H2a`:** `D1` vs `D2_OFF` *(thuần thích ứng `A3`)*<br>• **`H2b`:** `D1` vs `D2_ON` *(hệ thống đầy đủ)* | `DurationMs`, `Raw NASA-TLX` | `ClickCount`, `Task Success Rate`, `SUS` |
| **RQ3 / H3** | 3 cặp chính: `A3 vs A0`, `A3 vs A1`, `A3 vs A2` *(so sánh phụ: `RECENCY_AWARE`, `POPULARITY`; riêng trên 2 trục GT & 3 cohort)* | `NDCG@3` | `NDCG@5`, `Precision@K`, `MRR@K` ($K \in \{1, 3, 5\}$) |
| **RQ4 / H4** | `D2_OFF` vs `D2_ON` *(within-subjects sau freeze)* | `TrustScore` (P7.2), `AcceptanceRate` *(per-participant)* | `PreviewRate`, `UndoRate`, `SUS`; **Safety Check `Raw NASA-TLX`** (95% CI so với biên tăng chấp nhận được đã phê duyệt $\Delta_{\text{TLX}} = +5.0/100$; cấm kết luận "không tăng" chỉ vì $p \ge 0.05$). |

### 1.2. Chiến lược Kiểm định & Test Families (`PA-5.2A`, `PA-5.3A`)
- **Mức ý nghĩa & Khoảng tin cậy:** **$\alpha = 0.05$ hai phía**, CI 95% (Student-$t$ và Bootstrap 2000 resamples, seed cố định `20261210` — `APPROVED BY GVHD 23/12/2026`).
- **Omnibus 4 điều kiện (`D0, D1, D2_OFF, D2_ON`):** **Friedman test** (+ **Kendall's $W$**) làm chuẩn vững *(bổ sung RM-ANOVA có Mauchly/Greenhouse-Geisser chỉ nếu GVHD yêu cầu thêm ở BƯỚC 5)*.
- **Ghép cặp hoạch định (Paired Post-hoc):** Kiểm tra **Shapiro-Wilk** ($\alpha_{\text{norm}} = 0.05$) trên vector sai phân ghép cặp $d_i = x_{i,A} - x_{i,B}$:
  - Đạt chuẩn (biến liên tục) → **Paired $t$-test** (+ **Cohen's $d_z$**, **Hedges' $g_z$**, 95% CI).
  - Không đạt chuẩn hoặc thứ bậc/đếm rời rạc (`TrustScore`, `ClickCount`) → **Paired Wilcoxon Signed-Rank** (+ **Rank-Biserial $r_{rb}$**, Median/IQR, Bootstrap 95% CI).
  - Nhị phân ghép cặp (`Task Success Rate`) → **McNemar's test** (exact binomial khi cặp bất đồng $b+c < 25$; chi-square hiệu chỉnh liên tục khi $\ge 25$).
- **Hiệu chỉnh So sánh Bội — Holm-Bonferroni theo đúng 3 Test Families trên `recommended_test`:**
  - **`F1 (RQ1–RQ2)`:** 3 cặp `{D0 vs D1, D1 vs D2_OFF, D1 vs D2_ON}` ($m = 3$ cho từng Primary Outcome; không trộn các cặp phi giả thuyết như `D0 vs D2_OFF` vào family chính).
  - **`F2 (RQ3)`:** 3 cặp `{A3 vs A0, A3 vs A1, A3 vs A2}` ($m = 3$ cho `NDCG@3`, tính riêng trên mỗi trục GT và mỗi cohort).
  - **`F3 (RQ4)`:** 2 Primary Outcomes `{TrustScore, AcceptanceRate}` trên cặp `D2_OFF vs D2_ON` ($m = 2$).
- **Ngưỡng kỹ thuật `min_paired_n >= 5` & Vai trò Pilot:** `min_paired_n >= 5` chỉ là sàn kỹ thuật để chạy kiểm định (không chứng minh statistical power). **Pilot (5–8 người) chỉ dùng đánh giá tính khả thi, mô tả và ước lượng phương sai cho Power Analysis — tuyệt đối không dùng để khẳng định giả thuyết.**

### 1.3. Missing Data, Failed Tasks & Outliers (`PA-5.4A`)
- **Missing data:** Complete-case theo từng outcome trên tập phiên `COMPLETED` đủ điều kiện của phép so sánh; báo cáo rõ $N_{\text{enrolled}}$, $N_{\text{completed}}$, $N_{\text{valid\_pairs}}$ từng outcome + sơ đồ CONSORT + **Attrition Log 9 trường (`P5-07F` / `E3-3`)**; cấm tự điền (impute) bằng trung bình.
- **Phân tách 2 tầng Failed Tasks:**
  1. *4 nhóm sự cố vận hành / đo lường (loại khỏi mẫu phân tích, ghi Attrition Log):* lỗi hệ thống, lỗi quy trình (`E3-1`, `E3-2`), bỏ dở (`ABORTED`/Opt-out), và dữ liệu đo lường không hợp lệ (`DurationMs <= 0`, DQI `E3-3`).
  2. *Tác vụ hoàn thành hợp lệ nhưng trả lời sai nghiệp vụ (`IsSuccessful = false`):* **Dual Sensitivity Reporting** — Phân tích chính trên **tất cả tác vụ hoàn thành hợp lệ** + phân tích độ nhạy riêng trên tập `IsSuccessful = true`.
- **Outliers:** Cấm xóa dữ liệu thật chỉ vì quá lớn/quá nhỏ; gắn cờ tự động theo **`3 × IQR`** và báo cáo độ nhạy song song (có outlier chính vs không có outlier được gắn cờ).

### 1.4. Chính sách Phân tích Carryover (`PA-5.5A` — Bàn giao từ QD-3 `QD3-06` & QD-4 `QD4-09`)
1. Báo cáo thống kê mô tả phân tầng riêng **`OFF_FIRST`** (`D2_OFF → D2_ON`) và **`ON_FIRST`** (`D2_ON → D2_OFF`).
2. Kiểm tra **Carryover / Sequence effect** (so sánh tổng 2 giai đoạn $Y_{\text{D2\_OFF}} + Y_{\text{D2\_ON}}$ giữa `OFF_FIRST` và `ON_FIRST`) và **Period / tương tác `Condition × ExplanationOrder`** (so sánh hiệu $Y_{\text{D2\_ON}} - Y_{\text{D2\_OFF}}$ giữa 2 nhóm — Hills-Armitage, Welch-$t$ hoặc Mann-Whitney U; ghi rõ hạn chế underpowered ở từng ô 12 block × 3 vai trò).
3. Khi có dấu hiệu carryover ($p < 0.10$ hoặc chênh lệch rõ), chạy **phân tích bổ trợ giai đoạn đầu (First-Period Supplementary Analysis)**: so sánh 2 nhóm độc lập **`D2_OFF` của nhóm `OFF_FIRST`** với **`D2_ON` của nhóm `ON_FIRST`** bằng **Welch's $t$-test** (+ Hedges' $g$, 95% CI) hoặc **Mann-Whitney U** (+ Rank-Biserial $r$). Khẳng định đây chỉ là phân tích bổ trợ, không thay thế phân tích chính within-subjects.

### 1.5. Sample Size & Power Analysis (`PA-5.6A`)
- **Minh bạch MDE trước Pilot ($\alpha = 0.05$ hai phía, power $= 0.80$, paired design):**
  - Chưa hiệu chỉnh bội: $N = 24 \implies d_z \ge 0.60$; $N = 36 \implies d_z \ge 0.48$.
  - Có Holm-Bonferroni bước đầu ($m = 3$, $\alpha/3 = 0.0167$): $N = 24 \implies d_z \ge 0.70$; $N = 36 \implies d_z \ge 0.56$.
  - First-period supplementary (2 nhóm độc lập $N/2$ vs $N/2$): $N = 24 \implies d \ge 1.14$; $N = 36 \implies d \ge 0.93$.
- **Chốt cỡ mẫu sau Pilot:** Dùng phương sai sai phân từ Pilot (5–8 người) + hiệu ứng có ý nghĩa thực tiễn để tính $N_{\text{target}}$ làm tròn lên **bội số của 12** (ưu tiên **$N = 36$** nếu nguồn lực cho phép) và trình GVHD duyệt trước Main Study; nếu thực tế dưới $N_{\text{target}}$, công bố trung thực tính thăm dò (cấm optional stopping).

---

## 2. Định nghĩa Chuẩn 8 Chỉ số User Acceptance (`QD-5b` — Đồng bộ 100% QD-3 Patch 6)

*(Tính riêng theo `ExperimentPhase`, `DashboardCondition` `D2_OFF`/`D2_ON`, `AlgorithmVersion` trên phiên `COMPLETED`; xuất cả tổng hợp lẫn **per-participant × condition** cho kiểm định RQ4; mẫu số $= 0$ trả **`null/NA`**, cấm quy đổi `0%`.)*

| # | Chỉ số | Định nghĩa chuẩn Main Study (sau BƯỚC 5) | Định nghĩa Live PILOT Proxy (đóng băng) |
|---:|---|---|---|
| **1** | **Acceptance Rate** | $N_{\text{accepted}} / N_{\text{actually displayed}}$ trên đơn vị $K_{\text{impression\_agg}} = (\text{Session}, \text{Cond}, \text{CanonicalBatchId}, \text{RecId})$ với `FinalDecisionState_Replayed == ACCEPTED` (`Decision AR` báo cáo phụ). | **`AcceptanceRate_Proxy`** $= N_{\text{accepted}} / N_{\text{eligible\_to\_display}}$ (`Rank <= 4` của `CanonicalBatch`); **cấm so trực tiếp với Main**. |
| **2** | **Rejection Rate** | $N_{\text{rejected}} / N_{\text{actually displayed}}$ với `FinalDecisionState_Replayed == REJECTED` (`Decision RR` báo cáo phụ). | **`RejectionRate_Proxy`** $= N_{\text{rejected}} / N_{\text{eligible\_to\_display}}$; cấm so trực tiếp với Main. |
| **3** | **Preview Rate** | $N_{\text{previewed}} / N_{\text{actually displayed}}$ (unique `RecommendationId` có $\ge 1$ Preview hợp lệ; gộp multi-preview thành `1`; kèm `BatchPreviewRate`). | **`PreviewRate_Proxy`** $= N_{\text{previewed}} / N_{\text{eligible\_to\_display}}$; cấm so trực tiếp với Main. |
| **4** | **Undo Rate** | Sự kiện `UNDO` hoàn tác `ACCEPT` (từ `DecisionEventHistory` append-only, tách `USER_MANUAL`) / tổng quyết định `ACCEPT` ban đầu. | Tính trên `RecommendationFeedbacks` + `UserInteractions` (`AI_ADAPTATION` undo), ghi rõ giới hạn bảng 1:1 (`W3-3`). |
| **5** | **Pin Statistics** | Tổng lượt `PIN` thực (loại `UNPIN`/meta-UI) & số widget unique ghim; `mean ± SD`, `median (IQR)`/phiên. | Giống Main (đã cài sạch). |
| **6** | **Hide Statistics** | Tổng lượt `HIDE` thực (loại meta-UI) & số widget unique ẩn; `mean ± SD`, `median (IQR)`/phiên. | Giống Main (đã cài sạch). |
| **7** | **Like Statistics** | Tổng lượt `LIKE` (sau dedup retry) & trạng thái cuối unique theo `(SessionId, WidgetCode)` trong `WidgetFeedbacks`. | Giống Main (tách khỏi `ImplicitScore`). |
| **8** | **Dislike Statistics** | Tổng lượt `DISLIKE` (sau dedup retry) & trạng thái cuối unique theo `(SessionId, WidgetCode)` trong `WidgetFeedbacks`. | Giống Main (tách khỏi `ImplicitScore`). |

*(Đánh giá lời giải thích **P7.1** chỉ báo cáo mô tả trong `D2_ON` — `D3-1`.)*

---

## 3. Pre-Pilot Acceptance Checklist (`PP-01` → `PP-10` — Trạng thái Thực tế 23/12/2026)

| Mã | Hạng mục Pre-Pilot | Nguồn đối chiếu | Trạng thái hiện tại | Điều kiện GO |
|---|---|---|---|---|
| **PP-01** | GVHD ký duyệt `QD-1..QD-5`, Eligibility, Retention/Deletion (12 tháng lưu ẩn danh, 30 ngày hủy khóa định danh), ngưỡng Main (`θ_vis=0.50`, `θ_dur=1000ms`, `M-1` Top-4) | `PHASE-4.3-GVHD-DECISION-PACKAGE.md` v1.1 | **`APPROVED BY GVHD (2026-12-23)`** | Đã hoàn tất BƯỚC 2. |
| **PP-02** | Backend `179/0/83` (gồm `BatchD_06`), Frontend build (`0` lỗi, gồm `P0-7`) & Python `31/31 pytest` | `G1 §4`, `G2 §1.8`, chạy hồi quy `2026-12-24` | **`PASS (2026-12-24)`** | Giữ Live PILOT đóng băng. |
| **PP-03** | Backup Live DB (`live_db_pre_006_*`) + migrations `000–006` + `EXPERIMENT_ACTIVE_PHASE=PILOT` | `G1 §1.3–1.4`, `PILOT-RUNBOOK §0` | **`PASS`** | Giữ nguyên trạng (9 phiên legacy). |
| **PP-04** | Xác minh read-only 12 tác vụ active (`LEA-T1..T4`, `T1..T4`, `STU-T1..T4`) trên Live DB | `QD4-08` | **`PASS (2026-12-23, Read-Only Live DB)`** | Đã xác minh 12/12 active (`4/4/4`, 12/12 có variants), ma trận 76 cặp, 9 phiên legacy & Preflight `000–006` PASS. |
| **PP-05** | E2E Smoke Checks API/Infra (8/13: #1–4, #6, #11, #13) | `G1 §6` | **`PASS`** | Đã hoàn tất G1. |
| **PP-06** | **4 UI Smoke Checks thủ công** trên trình duyệt (#5, #7, #8–9, #10) + #12 telemetry flow | Phiên `12e966e8` (`SUBJ_9FEB1C49`), `2026-12-24` | **`PASS (2026-12-24)`** | Đã xác minh đủ `#5,#7,#8,#9,#10,#12` + DB (`16/16` tasks, `4/4` surveys, `59` interactions, `91` recs). |
| **PP-07** | Tải & mở trực tiếp 2 M10 CSV (`results`, `surveys`) bằng **Microsoft Excel** (BOM UTF-8, `ConditionSequenceIndex`, 0 PII) | Ảnh mở trực tiếp trên Excel (`2026-12-24`) | **`PASS (2026-12-24)`** | Đủ 16 dòng `results` + 4 dòng `surveys`, `ConditionSequenceIndex 1..4`, **0 cột PII**. |
| **PP-08** | Cập nhật `PILOT-RUNBOOK.md` (phiếu `2A` + cấm mở Tab M5 trong `D2_OFF`) & chuẩn bị bản in Consent + phiếu `2A` + bộ chấm mù 76 cặp | `QD5-09`, `QD-1 (2A)`, `QD-3 (E3-2)` | **`READY (PENDING PRINT / GOOGLE FORM COPY)`** | Đã tạo đủ 3 biểu mẫu tại `docs/experiments/forms/` & 6 template tại `data/ground_truth/`; còn bước in phiếu / dựng Google Form trước phiên đầu. |
| **PP-09** | Tạo 5–8 tài khoản thật `PILOT_*` (`3–4 LECTURER` + `3–4 STUDENT`, không dùng demo, không đưa `LEADERSHIP` vào mẫu định lượng; tách 1–2 buổi định tính `LEA-T1..T4`) | `QD-4 (PA3-A)`, `PILOT-RUNBOOK §1` | **`NOT EXECUTED`** | Tạo sau khi GVHD ký (BƯỚC 3). |
| **PP-10** | Tiêu chí thoát Pilot (Exit Criteria): `0 lỗi P0`, `>= 5 phiên COMPLETED` & `>= 90%` đủ 4 điều kiện, `0 orphan/duplicate`, CSV sạch mở Excel, giữ code freeze | `PILOT-RUNBOOK §4B`, `QD5-10` | **`APPROVED BY GVHD (2026-12-23)`** | Đối chiếu đánh giá cuối BƯỚC 4. |

---

## 4. Hạng mục Nâng cấp Code Python Bắt buộc ở BƯỚC 5 (Pre-Main)

1. `scripts/run_full_evaluation.py`: sửa lỗi gọi `evaluate_ranking_dataframe(annotated, gt_df)`, thêm `ClickCount`, `NASA-TLX`, `TrustScore`, `McNemar`, `UserAcceptance`, truyền `success_col="IsSuccessful"`, thêm `--phase`.
2. `ai-service/evaluation/statistical_analysis.py`: sửa Holm-Bonferroni theo `recommended_test` & 3 Planned Families (`F1/F2/F3`), thêm Carryover (Hills-Armitage + Welch-$t$/Mann-Whitney U first-period) và Power Analysis/MDE.
3. `ai-service/evaluation/user_acceptance_metrics.py`: đồng bộ 100% QD-3 Patch 6 + xuất bảng **per-participant × condition**.
4. `ai-service/evaluation/ranking_metrics.py`: hỗ trợ tách 2 trục GT (`Primary 3A` + `Secondary`) và 3 cohort + kiểm định ghép cặp `A3 vs A0/A1/A2`.
