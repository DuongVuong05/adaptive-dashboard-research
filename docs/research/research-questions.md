# Research Questions & Hypotheses – Câu hỏi và Giả thuyết Nghiên cứu

> **Trạng thái học thuật:** **`PROPOSED – PENDING GVHD APPROVAL`**  
> Các câu hỏi nghiên cứu (**RQ1–RQ4**) và giả thuyết (**H1–H4**) dưới đây được chuẩn hóa trong **Phase 3.5** nhằm đồng bộ hóa giữa kế hoạch nghiên cứu 4 trụ cột ban đầu, thiết kế thực nghiệm (`docs/experiments/experiment-plan.md`) và trạng thái triển khai thực tế của mã nguồn. **Không tự tuyên bố đã được GVHD phê duyệt và không tuyên bố bất kỳ giả thuyết nào đã được chứng minh.**

---

## 1. Hệ thống 4 Câu hỏi Nghiên cứu (`PROPOSED – PENDING GVHD APPROVAL`)

- **RQ1 (Role-based vs Fixed Dashboard):**  
  Dashboard được cấu hình tối ưu theo vai trò người dùng (**D1**) có cải thiện hiệu quả hoàn thành tác vụ (thời gian hoàn thành, tỷ lệ thành công, số thao tác) và trải nghiệm người dùng (SUS, Raw NASA-TLX) so với Dashboard cố định (**D0**) trên cùng tập dữ liệu nghiệp vụ hay không?

- **RQ2 (Role + Behavior Adaptive vs Role-only Dashboard):**  
  Dashboard thích ứng kết hợp vai trò và hành vi tương tác (**D2**), sử dụng thuật toán **Role-aware Hybrid Weighted Ranking (`A3`: $S(u,w) = 0.4R + 0.4I + 0.2E$)** kết hợp **Recency-aware Decay (half-life 7 ngày)**, có cải thiện hiệu quả hoàn thành tác vụ, khả năng tiếp cận thông tin mục tiêu và trải nghiệm sử dụng so với Dashboard chỉ dựa trên vai trò (**D1**) hay không?

- **RQ3 (Implicit vs Explicit Feedback & Ablation A0–A3):**  
  Việc kết hợp tín hiệu tương tác ngầm định (*implicit feedback*: `VIEW`, `CLICK`, `FILTER`, `SEARCH`, `PIN`, `HIDE`, `MOVE`, `RESIZE`) và phản hồi tường minh (*explicit feedback*: `LIKE`, `DISLIKE`, `RATING`) trong cấu hình đầy đủ **`A3` ($R+I+E$)** có đạt chất lượng xếp hạng widget (`NDCG@K`, `Precision@K`, `MRR@K`) cao hơn so với chỉ dùng vai trò (**`A0`**), vai trò + ngầm định (**`A1`**) và vai trò + tường minh (**`A2`**) hay không?

- **RQ4 (Explainability ON vs OFF):**  
  Việc hiển thị lời giải thích lý do đề xuất (**`ShowExplanations = ON`**) trên Dashboard thích ứng (`D2`) có làm tăng mức độ tin tưởng (**`TrustScore`**) và tỷ lệ chấp nhận đề xuất (**`Acceptance Rate`**) so với không hiển thị giải thích (**`ShowExplanations = OFF`**) khi giữ nguyên thuật toán xếp hạng, dữ liệu, tác vụ và bố cục cơ sở hay không?

---

## 2. Hệ thống 4 Giả thuyết Nghiên cứu (`PROPOSED – PENDING GVHD APPROVAL`)

- **H1:** Trên cùng tập dữ liệu nghiệp vụ và tác vụ tương đương, Dashboard theo vai trò (**D1**) giúp giảm thời gian hoàn thành tác vụ ($T$), giảm số thao tác ($C$) và cải thiện điểm khả dụng (**SUS**) so với Dashboard cố định (**D0**).
- **H2:** Dashboard thích ứng kết hợp vai trò và hành vi (**D2**, vận hành bởi **Role-aware Hybrid Weighted Ranking `A3`** và biến thể **Recency-aware Decay half-life 7 ngày**) giúp cải thiện hiệu quả hoàn thành tác vụ và giảm tải nhận thức (**Raw NASA-TLX**) so với Dashboard chỉ dựa trên vai trò (**D1**).
- **H3:** Trong đánh giá bóc tách thành phần (*ablation study*), mô hình kết hợp đầy đủ **`A3` ($R + I + E$)** đạt chất lượng xếp hạng widget (`NDCG@K`, `Precision@K`, `MRR@K`) cao hơn từng cấu hình cơ sở **`A0`** ($R$), **`A1`** ($R + I$) và **`A2`** ($R + E$) khi đánh giá trên nhãn phù hợp độc lập (*independent relevance labels*).
- **H4:** Trong điều kiện thích ứng **`D2`**, việc bật cơ chế giải thích (**`ShowExplanations = ON`**) làm tăng đáng kể điểm tin tưởng (**`TrustScore`**) và tỷ lệ chấp nhận đề xuất (**`Acceptance Rate`**) so với chế độ tắt giải thích (**`ShowExplanations = OFF`**), mà không làm tăng tải nhận thức (**Raw NASA-TLX**).

> **Lưu ý về phân biệt biến số ở RQ4/H4:**  
> - **`TrustScore`** đo độ tin tưởng vào hệ thống đề xuất/giải thích (thang Likert 1–5, 5 câu hỏi).  
> - **`SUS`** đo độ khả dụng tổng quát (0–100, 10 câu hỏi).  
> - **`Raw NASA-TLX`** đo tải nhận thức (0–100, 6 chiều).  
> - **`SatisfactionScore`** là biến riêng biệt theo **DEC-02** — code hiện tại **KHÔNG sao chép** `TrustScore` sang `SatisfactionScore` (`ExperimentsController.cs` đánh dấu "DEC-02: NEVER copy computedTrust into SatisfactionScore", cột được giữ `null` riêng biệt). Trạng thái quyết định: `PENDING GVHD APPROVAL` (QD-4/DEC-01).

---

## 3. Ma trận Phương pháp Kiểm chứng & Trạng thái Triển khai Thực tế

| Câu hỏi / Giả thuyết | Lớp thí nghiệm | Chỉ số kiểm chứng chính | Trạng thái triển khai thực tế trong mã nguồn |
|---|---|---|---|
| **RQ1 / H1** | Main Experiment (`D0` vs `D1`) | `DurationMs`, `Task Success Rate`, `ClickCount`, `SUS`, `Raw NASA-TLX` | **Đã triển khai đầy đủ** (Backend + Frontend + DB test cô lập **178/0/83**; Live DB đã áp đủ migration 000–006, phase PILOT đang hoạt động). |
| **RQ2 / H2** | Main Experiment (`D1` vs `D2`) | `DurationMs`, `Task Success Rate`, `ClickCount`, `SUS`, `Raw NASA-TLX` | **Đã triển khai đầy đủ** với thuật toán `A3` (`0.4R+0.4I+0.2E`) & `RecencyAwareRanking` (half-life 7 ngày). |
| **RQ3 / H3** | Algorithm Ablation (`A0` / `A1` / `A2` / `A3`) | `NDCG@K`, `Precision@K`, `MRR@K` (offline) | **Triển khai đầy đủ về kỹ thuật:** Backend cài đủ 6 cấu hình qua API; pipeline offline đã có (`scripts/run_full_evaluation.py` + `ai-service/evaluation/` — 31/31 pytest, anti-leakage fail-closed đã chứng minh); tín hiệu `LIKE`/`DISLIKE` đã tách khỏi `ImplicitScore` (`InteractionsController.cs:880-881`). **Chờ GVHD chốt G-03 (QD-1)** để đóng băng nhãn relevance độc lập 76 cặp trước khi chạy chỉ số chính thức. |
| **RQ4 / H4** | Explainability (`D2` ON vs `D2` OFF) | `TrustScore`, `Acceptance Rate`, `SUS`, `Raw NASA-TLX` | **Đã triển khai đầy đủ** về kỹ thuật (`ShowExplanations` từ DB → API → `RecommendationCard.tsx`; tại `D2_OFF` ẩn đồng bộ `reason`/score/`MatchPercentage`/`preview.changes[].summary` — PASS `BR-02`, `PP_05`); `SatisfactionScore` đã tách theo DEC-02. Chờ GVHD chốt QD-3/QD-4. |

---

## 4. Đối chiếu Thuật toán Thực tế & Ghi chú Lịch sử Đề cương

1. **Thuật toán đã triển khai thực tế (`backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs`):**
   - `POPULARITY`: $S(u,w) = 0.7 \cdot \text{PopNorm}(w) + 0.3 \cdot R(u,w)$ (fallback $R$ khi cold-start).
   - `A0` (`ROLE_ONLY`): $S(u,w) = R(u,w) = \max(0.1,\; 1.0 - (\text{RolePriorityOrder} - 1)\times 0.15)$.
   - `A1` (`ROLE_IMPLICIT`): $S(u,w) = 0.5R(u,w) + 0.5I(u,w)$ với $I = \text{clamp}(\text{ImplicitScore}/10,\; 0,\; 1)$.
   - `A2` (`ROLE_EXPLICIT`): $S(u,w) = 0.5R(u,w) + 0.5E(u,w)$ với $E = 0.5$ (cold-start) hoặc $\text{clamp}((\text{ExplicitScore}+3)/6,\; 0,\; 1)$.
   - `A3` (`HYBRID_WEIGHTED`, mặc định trên `D2`): $S(u,w) = 0.4R(u,w) + 0.4I(u,w) + 0.2E(u,w)$.
   - `RECENCY_AWARE`: $S(u,w) = 0.4R(u,w) + 0.4 \cdot \left(I(u,w)\cdot e^{-\frac{\ln 2}{7}\Delta t}\right) + 0.2E(u,w)$ (half-life 7 ngày).
2. **Các mô hình CHƯA triển khai (Hướng nghiên cứu mở rộng / Future Work):**
   - `SASRec`, `Role-aware SASRec`, `Transformer` và các mô hình `Deep Learning` / `Neural sequential recommendation` **chưa được triển khai** trong mã nguồn hiện tại và không được mô tả là đã triển khai.
3. **Ghi chú lịch sử đề cương gốc:**  
   Phiên bản đề cương sơ khởi trước Phase 3.5 chỉ liệt kê 3 câu hỏi `RQ1–RQ3` (trong đó `RQ2/H2` gốc nhắc tới `Role-aware SASRec` và chưa tách riêng `RQ4/H4` về Explainability). Việc chuyển sang bộ chuẩn hóa `RQ1–RQ4` và `H1–H4` ở Mục 1–2 đang ở trạng thái **`PROPOSED – PENDING GVHD APPROVAL`** (xem Quyết định 6 trong `docs/PHASE-3.5-GVHD-FINAL-DECISION-REQUEST.md`).
