# PHIẾU TRÌNH DUYỆT QUYẾT ĐỊNH KHOA HỌC (GVHD DECISION PACKAGE) — PHASE 4.3 (v1.1)

- **Dự án:** `AdaptiveDashboardResearch`
- **Phiên bản:** **v1.1** (cập nhật 2026-12-23 UTC+7; thay thế bản v1.0 ngày 2026-12-10 và bản sổ lịch sử `docs/PHASE-3.6-GVHD-DECISION-LOG.md`)
- **Tài liệu đặc tả kỹ thuật kèm theo:** `docs/research/qd-specifications/QD-1..QD-5*.md` và `GVHD-ONE-PAGE-EXECUTIVE-BRIEF.md`
- **Mục đích:** Tổng hợp **toàn bộ 5 nhóm quyết định khoa học (`QD-1` → `QD-5`)**, tiêu chí tuyển chọn/đạo đức dữ liệu và ngưỡng Main Study vào **một phiếu trình duyệt duy nhất** để Giảng viên hướng dẫn (GVHD) xem xét và phê duyệt, làm căn cứ mở **Pilot Study**, chốt **Ground Truth `G-03`**, triển khai **Pre-Main (BƯỚC 5)** và mở **Main Study**.
- **Trạng thái phê duyệt:** **`APPROVED BY GVHD (2026-12-23)`** — GVHD đã phê duyệt nguyên vẹn toàn bộ phương án khuyến nghị (`QD-1` → `QD-5`, Eligibility, Retention 12 tháng / hủy khóa 30 ngày, ngưỡng Main `θ_vis=0.50`, `θ_dur=1000ms`, `M-1 Top-4`). *(Lưu ý kỹ thuật: Live PILOT giữ nguyên đóng băng; kiểm chứng Pre-Main `V3-01..V3-10` vẫn ở trạng thái `0/10 NOT EXECUTED` và 8 mục Source Contract vẫn là `NEEDS SOURCE CONTRACT CONFIRMATION` cho đến BƯỚC 5.)*

---

## Tóm tắt Nhanh 5 Nhóm Quyết định & Hồ sơ Đạo đức Cần Chốt

| Mã | Tên quyết định | Mức độ khẩn cấp | Hồ sơ đặc tả chi tiết |
|---|---|---|---|
| **QD-1 (`G-03`)** | Ground Truth độc lập 2 trục (`PA-3 v1.1`) cho Ablation `A0–A3` (RQ3) | **CHẶN CHẤM GT & RQ3** | [QD-1-GROUND-TRUTH-SPEC-PA3-v1.1.md](../qd-specifications/QD-1-GROUND-TRUTH-SPEC-PA3-v1.1.md) |
| **QD-2 (`M-4`)** | Trọng số hành vi (`SEARCH +1.5`, `RESIZE +1.0`) & Offline Sensitivity (`PA-D`) | **CHẶN MAIN STUDY** *(Pilot giữ đóng băng)* | [QD-2-INTERACTION-WEIGHTS-SPEC-PAD.md](../qd-specifications/QD-2-INTERACTION-WEIGHTS-SPEC-PAD.md) |
| **QD-3 (`FIND-A-03`)** | `E = 0.5`, hợp đồng `MatchIndex`, độ sạch `D2_OFF`, gói Pre-Main & ngưỡng Impression (`Patch 6`) | **TRƯỚC PILOT / CHẶN MAIN** | [QD-3-RANKING-AND-D2OFF-SPEC-PATCH6.md](../qd-specifications/QD-3-RANKING-AND-D2OFF-SPEC-PATCH6.md) |
| **QD-4 (`DEC-01..06`)** | Khung học thuật, nguyên văn `RQ1–RQ4/H1–H4` (`A3` online vs `RECENCY_AWARE` offline, `SASRec` → Future Work) & phạm vi vai trò `LEADERSHIP` | **CHẶN PILOT & MAIN** | [QD-4-RESEARCH-DECISIONS-AND-RQ-SPEC.md](../qd-specifications/QD-4-RESEARCH-DECISIONS-AND-RQ-SPEC.md) |
| **QD-5 (`STAT-POL-01`, `QD-5b`)** | Chính sách thống kê, Primary Outcomes, Carryover, Power Analysis & 8 chỉ số User Acceptance | **CHẶN PHÂN TÍCH & MAIN** | [QD-5-STATISTICAL-POLICY-AND-PREPILOT-CHECKLIST.md](../qd-specifications/QD-5-STATISTICAL-POLICY-AND-PREPILOT-CHECKLIST.md) |
| **Đạo đức & Tuyển chọn** | Tiêu chí tuyển chọn/loại trừ (`Eligibility`), Lưu trữ/Xóa (`Retention/Deletion`) & Truy cập dữ liệu | **CHẶN TUYỂN PILOT** | [INFORMED-CONSENT-AND-ETHICS-PROTOCOL.md](../../experiments/INFORMED-CONSENT-AND-ETHICS-PROTOCOL.md) |

---

## QUYẾT ĐỊNH 1 (`G-03`): INDEPENDENT RELEVANCE GROUND TRUTH (RQ3)

- **Bối cảnh:** Đã xóa bỏ hoàn toàn Target Leakage vòng tròn khỏi `ai-service/evaluation/data_cleaner.py` (anti-leakage fail-closed `31/31 pytest PASS`). Toàn bộ không gian đánh giá gồm **76 cặp `(Role, Task, AllowedWidget)`** (`LEADERSHIP`: $4\times 6=24$, `LECTURER`: $4\times 7=28$, `STUDENT`: $4\times 6=24$). Lệnh cấm tuyệt đối: không dùng `LIKE`, `DISLIKE`, `PIN`, `CLICK`, `ImplicitScore`, `ExplicitScore` hay `Recommendations.Status` làm nhãn Ground Truth.

### Các tiểu mục cần GVHD chọn trong `QD-1`
1. **Kiến trúc Ground Truth & Thang điểm (`RelevanceScale`):**
   - `[x]` **Phương án A — `PA-3 v1.1` (ĐÃ PHÊ DUYỆT 23/12/2026):** **2 trục độc lập (không gộp)**:
     - **Primary GT (`Role–Task–Widget`, 76 cặp):** Rubric **3 mức `{0, 1, 2}`** (`0 = Không phù hợp`, `1 = Hỗ trợ ngữ cảnh`, `2 = Thiết yếu trực tiếp`), ngưỡng nhị phân chính `rel >= 2` + độ nhạy `rel >= 1`, DCG exponential gain $\{0, 1, 3\}$. Đánh giá theo hướng **`3A` (`Task-Focused Profile Evaluation`)** sử dụng `primary_focus_task_mapping_v1.0.0.csv` lập **trước** khi xem ranking (không nhân bản 1 bảng xếp hạng cho cả 4 task; không tuyên bố thuật toán là Task-aware).
     - **Secondary GT (`User–Widget`, hướng `2A`):** Phiếu giấy/Google Form **ngoài hệ thống** (6–7 widget theo thứ tự bảng chữ cái, thang `0–2`, gắn `ParticipantCode` + `ExperimentSessionCode`, thu ngay sau phiên, không sửa Live PILOT).
     - **Tách 3 lớp dữ liệu (`PILOT`, `MAIN`, `Deterministic Scenario`)**, **tách 3 cohort trong `MAIN`** (`Cold-start`, `Overall warm`, `Explicit-active`), và **tách SHA-256 riêng** trong `manifest.json`.
   - `[ ]` **Phương án B:** Chỉ dùng Primary GT 76 cặp thang 4 mức `{0, 1, 2, 3}` (không thu Secondary GT `2A`).
2. **Chuyên gia & Ngưỡng đồng thuận (IRR):**
   - `[x]` **ĐÃ PHÊ DUYỆT (23/12/2026):** **2 chuyên gia độc lập** (`EXPERT_01`, `EXPERT_02`) chấm mù 76 cặp + **người thứ 3 (`ADJUDICATOR_01`)** hòa giải 100% cặp lệch (`228 dòng`, nhãn chốt `ADJUDICATOR_CONSENSUS`), **Quadratic Weighted $\kappa_w \ge 0.60$** (mục tiêu $\ge 0.70$), **không lấy trung bình cộng**. Cho phép **chấm song song với Pilot** ngay sau khi GVHD ký `QD-1`.
   - `[ ]` **Ý kiến khác của GVHD:** `__________________________________________________`

---

## QUYẾT ĐỊNH 2 (`M-4`): TRỌNG SỐ TƯƠNG TÁC NGẦM ĐỊNH (`PA-D`)

- **Bối cảnh:** Mã nguồn hiện hành (`InteractionsController.cs:835-848`) triển khai 8 trọng số: `VIEW +0.1` (dwell bonus $\le +0.9$ khi $\ge 3\text{s}$, cap `300_000 ms`), `CLICK +1.0`, `FILTER +2.0`, `SEARCH +1.5`, `PIN +3.0`, `MOVE +1.0`, `RESIZE +1.0`, `HIDE -2.0` (floor `0.0`, chuẩn hóa $I = \text{Clamp}(\text{ImplicitScore}/10, 0, 1)$; `LIKE`/`DISLIKE` tách hoàn toàn khỏi `ImplicitScore`). Kiểm toán Frontend–Backend xác nhận công bố minh bạch: `VIEW` & `SEARCH` hiện dormant ở cấp widget (`widgetId = null`), `FILTER` chỉ có ở `W02, W03, W04, W06`.

### Phương án trình chọn
- `[x]` **Phương án A — `PA-D` (ĐÃ PHÊ DUYỆT 23/12/2026):**
  - **Giữ nguyên 8 trọng số production** trên Live PILOT (`AlgorithmVersion = A3-HYBRID_WEIGHTED`, không sửa trọng số sau khi nhìn kết quả Pilot — anti-p-hacking; công bố đây là tham số thiết kế).
  - Chạy **Offline Weight Sensitivity Analysis** trên **dữ liệu MAIN sau khi đóng băng** (Pilot chỉ dùng kiểm tra kỹ thuật `W_BASE` parity) với 4 cấu hình cố định: `W_BASE`, `W_CORE6` (`SEARCH=0, RESIZE=0` — trên UI hiện hành chủ yếu đo tác động `RESIZE`), `W_UNIFORM` (tắt dwell bonus, dương `+1.0`, `HIDE -1.0`), `W_CAP20` (`Implicit Scale Sensitivity C=20`), kiểm chứng `V1a–V4` (`qd2-canon-v1.0`).
  - **Trước Main (BƯỚC 5):** Áp dụng 3 biện pháp bảo vệ `UserPreferences` (immutable freeze snapshot, chặn/audit `POST /api/preferences/reset` khi freeze, cô lập cập nhật `UserPreferences` trong `D2_LEARNING`).
- `[ ]` **Phương án B:** Đưa `SEARCH` và `RESIZE` về `0.0` trước Main và nâng `AlgorithmVersion` (không gộp mẫu giữa hai phiên bản).

---

## QUYẾT ĐỊNH 3 (`FIND-A-03`): `E = 0.5`, `MatchIndex`, ĐỘ SẠCH `D2_OFF` & NGƯỠNG MAIN (`PATCH 6`)

- **Bối cảnh:**
  1. Trong `A3` ($S = 0.4R + 0.4I + 0.2E$), `ExplicitScore == null` dùng trung tính $E = 0.5$ (`RecommendationEngineService.cs:175-183`).
  2. Live PILOT hiện đã ẩn `reason`, `score`, `roleScore`, `implicitScore`, `explicitScore`, `matchPercentage`, `preview.changes[].score` và trung tính hóa `preview.changes[].summary` trên cả 3 API `D2_OFF` (`RecommendationsController.cs`), đồng thời giữ nguyên nhánh reuse `MatchPercentage` `:489` (`50..99`) theo quyết định hoãn D1 (`W3-1`).
  3. Kiểm toán phát hiện các điểm cần vá đồng bộ **1 lần duy nhất trước Main Study (BƯỚC 5)** trong khi **giữ nguyên Live PILOT đóng băng** (Pilot dùng `AcceptanceRate_Proxy`/`PreviewRate_Proxy`, cấm so trực tiếp với Main).

### Các tiểu mục cần GVHD chọn trong `QD-3`
- **3a. Quy ước $E = 0.5$ khi thiếu Explicit:**
  - `[x]` **Phương án A (ĐÃ PHÊ DUYỆT 23/12/2026):** Giữ nguyên `A3` ($0.4R + 0.4I + 0.2E$) và $E = 0.5$ (không renormalize trọng số; công bố $S$ là linear utility score, không phải xác suất).
  - `[ ]` **Phương án B:** Đổi sang renormalize trọng số (phải sửa backend + nâng `AlgorithmVersion`).
- **3b. Hợp đồng `MatchIndex` bỏ sàn `50%` (lộ trình D1):**
  - `[x]` **Phương án A (ĐÃ PHÊ DUYỆT 23/12/2026):** Giữ nguyên Live PILOT (`W3-1`); bắt buộc sửa trước Main (BƯỚC 5) theo nguồn duy nhất `S_stored = RoundToEven(S_raw, 4)` → `MatchIndex = RoundToEven(Clamp(S_stored * 100, 0, 100), 0)`, nhánh reuse đọc `ContextMetadata.matchPercentage`, bỏ hoàn toàn sàn `50%`.
- **3c. Định nghĩa `D2_OFF` & Gói 5 Kiểm soát Pre-Main (BƯỚC 5):**
  - `[x]` **Phương án A (ĐÃ PHÊ DUYỆT 23/12/2026):** Xác nhận giữ cơ chế đã cài ở `D2_OFF` (vẫn chạy `A3` trên hồ sơ đóng băng + Preview/Accept/Reject/Undo, ẩn hoàn toàn `reason` & điểm định lượng trên cả 3 API), **và phê duyệt gói kiểm soát Pre-Main**: (1) ẩn `InteractionDrawer` Tab M5 + trả `403` cho `GET /api/preferences/me` trong `D2_OFF`/`D0`/`D1`; (2) trung tính hóa nhãn UI `D2_OFF`; (3) sửa batch `PENDING`/`IGNORED` thừa khi `IsProfileFrozen == true`; (4) khóa `forceRefresh` không vượt cold-start; (5) bổ sung bảng append-only `DecisionEventHistory` (PostgreSQL `23505` recovery + reconciliation) & **Impression Telemetry 10 trường** (sau khi chốt 8 mục Source Contract và kiểm chứng `V3-01 → V3-10`, hiện `0/10 NOT EXECUTED`).
- **3d. Ngưỡng Impression & Hiển thị Main Study (`MUST BE FROZEN BEFORE MAIN STUDY`):**
  - **Ngưỡng `ActuallyDisplayed`:**
    - `[x]` **ĐÃ PHÊ DUYỆT & ĐÓNG BĂNG (23/12/2026):** `VisibilityRatio >= 0.50` ($\ge 50\%$ diện tích thẻ trong viewport) **và** `VisibleDurationMs >= 1000 ms` ($\ge 1$ giây liên tục).
    - `[ ]` **Ngưỡng khác do GVHD ấn định:** `VisibilityRatio >= _____`, `VisibleDurationMs >= _____ ms`.
  - **Số widget hiển thị đồng bộ 3 tầng (UI ↔ Backend ↔ Python) ở Main Study:**
    - `[x]` **Phương án M-1 (ĐÃ PHÊ DUYỆT 23/12/2026):** Giữ **Top-4 (`Rank <= 4`)** đồng bộ cả UI, Impression Telemetry và Python metrics.
    - `[ ]` **Phương án M-2:** Bỏ `.slice(0, 4)`, hiển thị đủ **6–7 widget** đồng bộ cả 3 tầng.
- **3e. Tinh chỉnh câu chữ giải thích biên (`QD3-08`, tùy chọn trước Main):**
  - `[ ]` Giữ nguyên câu chữ hiện hành / `[ ]` Tinh chỉnh nhẹ câu chữ 2 trường hợp biên trước Main.

---

## QUYẾT ĐỊNH 4 (`DEC-01..DEC-06`, `RQ1–RQ4` & PHẠM VI VAI TRÒ)

> **Ghi chú quản trị (`PA1-B`):** Sổ lịch sử `docs/PHASE-3.6-GVHD-DECISION-LOG.md` đã được gắn banner **`SUPERSEDED BY PHASE-4.3-GVHD-DECISION-PACKAGE v1.1`** để tránh ký nhầm khuyến nghị cũ (`4/2/2` task, 3 thứ tự Latin Square, between-subjects). Đánh số `DEC-01..06` dưới đây là đánh số học thuật chuẩn, tách biệt với mã comment nội bộ Phase 4.2 trong source code.

| Mã | Nội dung khung học thuật (Khớp mã nguồn Phase 4.2/4.3 & đã hiệu chỉnh `PA2-A`) | Xác nhận GVHD |
|---|---|---|
| **DEC-01** | Bỏ sao chép `TrustScore` sang `SatisfactionScore` (`SatisfactionScore = null`, `ExperimentsController.cs:1809, 1841`); đo trải nghiệm bằng **3 thang độc lập**: **SUS (0–100)**, **Raw NASA-TLX (0–100)**, **TrustScore (1–5)**. | `[x] APPROVED (23/12/2026)` |
| **DEC-02** | Bộ **12 tác vụ cân bằng `4/4/4`** (`LEADERSHIP`: `LEA-T1..T4`, `LECTURER`: `T1..T4`, `STUDENT`: `STU-T1..T4`), chấm đúng/sai động trên server và biến thể tham số chống học thuộc. | `[x] APPROVED (23/12/2026)` |
| **DEC-03** | Cân bằng thứ tự tự động trên server bằng **12 block đầy đủ** (6 hoán vị `{D0, D1, D2}` × 2 thứ tự `{D2_OFF→D2_ON, D2_ON→D2_OFF}`), khóa đổi chế độ thủ công trong phiên. | `[x] APPROVED (23/12/2026)` |
| **DEC-04** | Thiết kế **within-subjects** cho `D2_OFF` vs `D2_ON` trên cùng hồ sơ `D2` đóng băng (sau pha `D2_LEARNING >= 180s`); **Pilot: 5–8 người** (ước lượng phương sai & kiểm chứng quy trình); **Main: 24–36 người** (chốt bằng Power Analysis sau Pilot, bội số 12). | `[x] APPROVED (23/12/2026)` |
| **DEC-05** | **5 Exit Criteria Pilot** (`0 lỗi P0`, `>= 5 phiên COMPLETED` & `>= 90%` đủ 4 điều kiện, `0 orphan/duplicate`, CSV sạch mở Excel, giữ code freeze) & Offline Ablation `A0–A3` trên `G-03`. | `[x] APPROVED (23/12/2026)` |
| **DEC-06** | Phê duyệt nguyên văn **RQ1–RQ4 & H1–H4** đã chỉnh theo **`PA2-A`** trong `docs/research/research-questions.md`: phiên **online `D2` vận hành bởi `A3` thuần** ($0.4R + 0.4I + 0.2E$); 6 cấu hình **offline ablation (`RQ3`)** gồm `A0, A1, A2, A3, RECENCY_AWARE` (half-life 7 ngày), `POPULARITY`; **`SASRec` / Deep Learning → Future Work**. | `[x] APPROVED (23/12/2026)` |

### Mục bổ sung trong `QD-4`: Phạm vi Vai trò Tham gia & Lỗi Miễn khóa `LEADERSHIP` (`F3-08`)
*(Bằng chứng code: `RecommendationsController.cs:176-181`, `DashboardController.cs:1955-1964`, `RecommendationCard.tsx:52` hiện miễn khóa `A3` và miễn chặn `D0`/`D1` cho vai trò `LEADERSHIP` như `ADMIN`.)*

- **Phạm vi vai trò cho Pilot Study (Live PILOT đóng băng, 5–8 người):**
  - `[x]` **Phương án `PA3-A` (ĐÃ PHÊ DUYỆT 23/12/2026):** Mẫu Pilot định lượng chỉ tuyển **`LECTURER` + `STUDENT`** (đề xuất **3–4 Giảng viên + 3–4 Sinh viên**); không đưa `LEADERSHIP` chưa khóa vào tập dữ liệu định lượng (`E3-1`). Kèm **1–2 buổi kiểm tra độ rõ đề bài định tính (`TASK_CLARITY_CHECK`) cho `LEA-T1..T4`**, tách biệt hoàn toàn khỏi tập dữ liệu Pilot (nếu Main chọn 3 vai trò).
  - `[ ]` **Phương án `PA3-B`:** Tuyển cả 3 vai trò vào Pilot nhưng loại riêng phiên `LEADERSHIP` khỏi mọi phép đo `RQ1/RQ2` (`E3-1`), chỉ lấy nhận xét định tính.
- **Phạm vi vai trò cho Main Study (24–36 người):**
  - `[x]` **Phương án `PA4-M1` (ĐÃ PHÊ DUYỆT 23/12/2026):** Tuyển đủ **3 vai trò (`LEADERSHIP`, `LECTURER`, `STUDENT`)** giữ nguyên phạm vi đề tài + bắt buộc **tách quyền coordinator khỏi `RoleCodes.Leadership` ở BƯỚC 5.6** (kiểm chứng `V3-09`).
  - `[ ]` **Phương án `PA4-M2`:** Thu hẹp Main Study còn **2 vai trò (`LECTURER`, `STUDENT`)** (không cần sửa `F3-08`, tăng số mẫu mỗi vai trò lên 12–18, cần cập nhật `problem-statement.md §1.5`).

---

## QUYẾT ĐỊNH 5 (`STAT-POL-01` & `QD-5b`): CHÍNH SÁCH THỐNG KÊ, CARRYOVER, POWER & 8 CHỈ SỐ

### 5a. Chính sách Thống kê (`STAT-POL-01` — `PA-5.1A` → `PA-5.6A`)
1. **Primary Outcomes & Planned Contrasts (`PA-5.1A`):**
   - **RQ1 (`D0 vs D1`):** Primary = `DurationMs`, `SUS`.
   - **RQ2 (`D1 vs D2`):** Tách rõ **`H2a` (`D1 vs D2_OFF`)** và **`H2b` (`D1 vs D2_ON`)**; Primary = `DurationMs`, `Raw NASA-TLX`.
   - **RQ3 (Ablation):** Primary = `NDCG@3` trên 3 cặp `A3 vs A0/A1/A2` (tách 2 trục GT & 3 cohort).
   - **RQ4 (`D2_OFF vs D2_ON`):** Primary = `TrustScore` (P7.2), `AcceptanceRate` (cấp per-participant); vế *"không tăng `Raw NASA-TLX`"* xử lý là **Safety Check** kèm 95% CI (đề xuất biên tăng tối đa chấp nhận được $\Delta_{\text{TLX}} = +5.0/100$; cấm kết luận "không tăng" chỉ từ $p \ge 0.05$).
   - `[x] APPROVED (23/12/2026)`
2. **Kiểm định chính, Test Families & Mức ý nghĩa (`PA-5.2A`, `PA-5.3A`):**
   - $\alpha = 0.05$ **hai phía**, CI 95% (Student-$t$ & Bootstrap 2000 resamples); Omnibus **Friedman** (+ Kendall's $W$); Pairwise theo **Shapiro-Wilk** → **Paired $t$-test** (+ Cohen's $d_z$, Hedges' $g_z$) hoặc **Wilcoxon Signed-Rank** (+ Rank-Biserial $r_{rb}$); nhị phân (`Task Success Rate`) → **McNemar**; hiệu chỉnh **Holm-Bonferroni** theo **3 Test Families** trên `recommended_test` (`F1`: 3 cặp RQ1–RQ2; `F2`: 3 cặp RQ3; `F3`: 2 Primary Outcomes RQ4). Ngưỡng `min_paired_n >= 5` chỉ là sàn kỹ thuật; **Pilot 5–8 người chỉ đánh giá khả thi, mô tả & ước lượng phương sai — không khẳng định giả thuyết**.
   - `[x] APPROVED (23/12/2026)`
3. **Missing Data, Failed Tasks & Outliers (`PA-5.4A`):**
   - Complete-case theo từng outcome trên phiên `COMPLETED` + CONSORT + Attrition Log 9 trường (`E3-3`).
   - Loại **4 nhóm sự cố vận hành** (lỗi hệ thống, lỗi quy trình, bỏ dở, dữ liệu không hợp lệ); riêng **trả lời sai nghiệp vụ (`IsSuccessful = false`)** báo cáo song song (`all_completed` chính + `successful_only` độ nhạy).
   - **Outliers:** Không xóa dữ liệu thật; gắn cờ **`3 × IQR`** + báo cáo độ nhạy song song.
   - `[x] APPROVED (23/12/2026)`
4. **Chính sách Carryover (`PA-5.5A`):**
   - Báo cáo phân tầng `OFF_FIRST` vs `ON_FIRST` + kiểm tra Sequence/Period (**Hills-Armitage**) + khi có dấu hiệu carryover ($p < 0.10$ hoặc lệch rõ), chạy **phân tích bổ trợ giai đoạn đầu**: so sánh 2 nhóm độc lập **`D2_OFF(OFF_FIRST)` vs `D2_ON(ON_FIRST)`** (Welch-$t$ / Mann-Whitney U + Hedges' $g$ / $r$, không thay thế phân tích chính within-subjects).
   - `[x] APPROVED (23/12/2026)`
5. **Sample Size & Power Analysis (`PA-5.6A`):**
   - Công bố MDE trước Pilot ($\alpha=0.05$ hai phía, power $= 0.80$: $N=24 \Rightarrow d_z \ge 0.60$ [Holm $m=3$: $0.70$]; $N=36 \Rightarrow d_z \ge 0.48$ [Holm $m=3$: $0.56$]). Dùng phương sai Pilot chạy Power Analysis chốt $N$ chính thức theo **bội số của 12** (ưu tiên **$N = 36$**) và trình GVHD duyệt trước Main; công bố thăm dò nếu dưới cỡ mẫu mục tiêu.
   - `[x] APPROVED (23/12/2026)`

### 5b. Định nghĩa Chuẩn 8 Chỉ số User Acceptance (Đồng bộ 100% QD-3 Patch 6)
*(Tính riêng theo `ExperimentPhase`, `DashboardCondition` `D2_OFF`/`D2_ON`, `AlgorithmVersion` trên phiên `COMPLETED`; xuất tổng hợp + **per-participant**; mẫu số $= 0$ trả **`null/NA`**, cấm quy đổi `0%`; `P7.1` giữ descriptive-only `D3-1`.)*

| # | Chỉ số | Chuẩn Main Study (sau BƯỚC 5) | Pilot Proxy (Live PILOT đóng băng) | Xác nhận |
|---:|---|---|---|---|
| 1 | **Acceptance Rate** | $N_{\text{accepted}} / N_{\text{actually displayed}}$ trên $K_{\text{impression\_agg}} = (\text{Session}, \text{Cond}, \text{CanonicalBatchId}, \text{RecId})$, `FinalDecisionState_Replayed == ACCEPTED` (`Decision AR` báo cáo phụ) | **`AcceptanceRate_Proxy`** $= N_{\text{accepted}} / N_{\text{eligible\_to\_display}}$ (`Rank <= 4` của `CanonicalBatch`); **cấm so ngang Main** | `[x]` |
| 2 | **Rejection Rate** | $N_{\text{rejected}} / N_{\text{actually displayed}}$, `FinalDecisionState_Replayed == REJECTED` (`Decision RR` phụ) | **`RejectionRate_Proxy`** $= N_{\text{rejected}} / N_{\text{eligible\_to\_display}}$; cấm so ngang Main | `[x]` |
| 3 | **Preview Rate** | $N_{\text{previewed}} / N_{\text{actually displayed}}$ (unique `RecommendationId`, gộp multi-preview; kèm `BatchPreviewRate`) | **`PreviewRate_Proxy`** $= N_{\text{previewed}} / N_{\text{eligible\_to\_display}}$; cấm so ngang Main | `[x]` |
| 4 | **Undo Rate** | Sự kiện `UNDO` hoàn tác `ACCEPT` (từ `DecisionEventHistory` append-only, tách `USER_MANUAL`) / tổng `ACCEPT` ban đầu | Tính trên `RecommendationFeedbacks` + `UserInteractions`, công bố giới hạn bảng 1:1 (`W3-3`) | `[x]` |
| 5 | **Pin Statistics** | Tổng `PIN` thực (loại `UNPIN`/meta-UI) & số widget unique; `mean ± SD`, `median (IQR)`/phiên | Giống Main | `[x]` |
| 6 | **Hide Statistics** | Tổng `HIDE` thực (loại meta-UI) & số widget unique; `mean ± SD`, `median (IQR)`/phiên | Giống Main | `[x]` |
| 7 | **Like Statistics** | Tổng `LIKE` (dedup retry) & trạng thái cuối unique `(SessionId, WidgetCode)` trong `WidgetFeedbacks` | Giống Main | `[x]` |
| 8 | **Dislike Statistics** | Tổng `DISLIKE` (dedup retry) & trạng thái cuối unique `(SessionId, WidgetCode)` trong `WidgetFeedbacks` | Giống Main | `[x]` |

---

## MỤC 6. TIÊU CHÍ TUYỂN CHỌN (`ELIGIBILITY`) & BẢO VỆ DỮ LIỆU (`RETENTION / ACCESS`)

1. **Tiêu chí tuyển chọn & loại trừ (`Eligibility` — khớp `experiment-plan.md §3b`):**
   - `[x]` **ĐÃ PHÊ DUYỆT (23/12/2026):** Tài khoản email hợp lệ của trường, tự nguyện ký Informed Consent; loại trừ thành viên phát triển hệ thống, tài khoản `ADMIN`/demo và người chưa hoàn thành Consent; người đã tham gia Pilot **không** tuyển lại vào Main Study.
   - `[ ]` **Yêu cầu bổ sung của GVHD (ngành học / năm học):** `____________________________________`
2. **Lưu trữ & Xóa dữ liệu (`Retention / Deletion` — `INFORMED-CONSENT §3b`):**
   - `[x]` **ĐÃ PHÊ DUYỆT (23/12/2026):** Lưu dữ liệu ẩn danh (`ParticipantCode`) trong **12 tháng sau ngày bảo vệ nghiệm thu** để phục vụ đối chiếu/bài báo khoa học, sau đó xóa dữ liệu thô cấp bản ghi và chỉ giữ số liệu thống kê tổng hợp.
   - `[ ]` **Mốc khác do GVHD ấn định:** `____________________________________`
3. **Hủy khóa định danh (`Data Access` — `INFORMED-CONSENT §3c`):**
   - `[x]` **ĐÃ PHÊ DUYỆT (23/12/2026):** Khóa ánh xạ Họ tên ↔ `ParticipantCode` (giữ ngoài hệ thống bởi điều phối viên) được hủy **tối đa 30 ngày sau khi đóng Main Study** và hoàn tất kiểm tra tính toàn vẹn dữ liệu.
   - `[ ]` **Mốc khác do GVHD ấn định:** `____________________________________`

---

## Khu vực Xác nhận của Giảng viên Hướng dẫn (GVHD)

> **Trạng thái hiện hành:** **`APPROVED BY GVHD (2026-12-23)`** — Phê duyệt nguyên vẹn toàn bộ phương án khuyến nghị (`QD-1..QD-5`, Eligibility, Retention 12 tháng / hủy khóa 30 ngày, ngưỡng Main `θ_vis=0.50`, `θ_dur=1000ms`, `M-1 Top-4`), ghi nhận theo xác nhận trực tiếp từ GVHD do chủ dự án cung cấp ngày `23/12/2026`.

- **Giảng viên hướng dẫn:** *(Đã xác nhận phê duyệt trực tiếp — điền họ tên/chữ ký bản lưu in khi hoàn thiện hồ sơ nghiệm thu)*
- **Ngày phê duyệt:** **`23 / 12 / 2026`**
- **Ghi chú:** Toàn bộ 5 nhóm quyết định `QD-1..QD-5` mở khóa BƯỚC 3 (Pre-Pilot Acceptance) và BƯỚC 4b (chấm Ground Truth 76 cặp song song với Pilot). Các điều kiện kỹ thuật trước tuyển người thật (`PP-04`, `PP-06`, `PP-07`, `PP-08`, `PP-09`) và điều kiện Pre-Main (`8 Source Contracts`, `V3-01..V3-10` = `NOT EXECUTED`) vẫn phải thực thi đầy đủ.
