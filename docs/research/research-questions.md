# Research Questions & Hypotheses – Câu hỏi và Giả thuyết Nghiên cứu

> **Trạng thái học thuật:** **`APPROVED BY GVHD (2026-12-23)`** *(trên `PHASE-4.3-GVHD-DECISION-PACKAGE.md` v1.1 — DEC-06 / `PA2-A`)*  
> Các câu hỏi nghiên cứu (**RQ1–RQ4**) và giả thuyết (**H1–H4**) dưới đây đã được GVHD phê duyệt chính thức ngày **23/12/2026** (đồng bộ online `D2` vận hành bởi `A3` thuần; `Recency-aware Decay` đánh giá offline ở `RQ3`; `SASRec`/Deep Learning → Future Work). **Tuyệt đối không tuyên bố bất kỳ giả thuyết nào đã được chứng minh trước khi có dữ liệu thực nghiệm.**

---

## 1. Hệ thống 4 Câu hỏi Nghiên cứu (`APPROVED BY GVHD — 2026-12-23`)

- **RQ1 (Role-based vs Fixed Dashboard):**  
  Dashboard được cấu hình tối ưu theo vai trò người dùng (**D1**) có cải thiện hiệu quả hoàn thành tác vụ (thời gian hoàn thành, tỷ lệ thành công, số thao tác) và trải nghiệm người dùng (SUS, Raw NASA-TLX) so với Dashboard cố định (**D0**) trên cùng tập dữ liệu nghiệp vụ hay không?

- **RQ2 (Role + Behavior Adaptive vs Role-only Dashboard):**  
  Dashboard thích ứng kết hợp vai trò và hành vi tương tác (**D2**), vận hành trong phiên thực nghiệm trực tuyến bởi thuật toán **Role-aware Hybrid Weighted Ranking (`A3`: $S(u,w) = 0.4R + 0.4I + 0.2E$)**, có cải thiện hiệu quả hoàn thành tác vụ, khả năng tiếp cận thông tin mục tiêu và trải nghiệm sử dụng so với Dashboard chỉ dựa trên vai trò (**D1**) hay không? *(Tách rõ hai phép so sánh hoạch định theo QD-5: **`H2a` (`D1` vs `D2_OFF`)** và **`H2b` (`D1` vs `D2_ON`)**. Biến thể **Recency-aware Decay (half-life 7 ngày)** được cài đặt trong hệ thống và đánh giá ở lớp thực nghiệm offline ablation **RQ3**, không vận hành trong phiên online.)*

- **RQ3 (Implicit vs Explicit Feedback & Ablation A0–A3):**  
  Việc kết hợp tín hiệu tương tác ngầm định (*implicit feedback*: `VIEW`, `CLICK`, `FILTER`, `SEARCH`, `PIN`, `HIDE`, `MOVE`, `RESIZE`) và phản hồi tường minh (*explicit feedback*: `LIKE`, `DISLIKE`, `RATING`) trong cấu hình đầy đủ **`A3` ($R+I+E$)** có đạt chất lượng xếp hạng widget (`NDCG@K`, `Precision@K`, `MRR@K`) cao hơn so với chỉ dùng vai trò (**`A0`**), vai trò + ngầm định (**`A1`**) và vai trò + tường minh (**`A2`**) hay không?

- **RQ4 (Explainability ON vs OFF):**  
  Việc hiển thị lời giải thích lý do đề xuất (**`ShowExplanations = ON`**) trên Dashboard thích ứng (`D2`) có làm tăng mức độ tin tưởng (**`TrustScore`**) và tỷ lệ chấp nhận đề xuất (**`Acceptance Rate`**) so với không hiển thị giải thích (**`ShowExplanations = OFF`**) khi giữ nguyên thuật toán xếp hạng, dữ liệu, tác vụ và bố cục cơ sở hay không?

---

## 2. Hệ thống 4 Giả thuyết Nghiên cứu (`APPROVED BY GVHD — 2026-12-23`)

- **H1:** Trên cùng tập dữ liệu nghiệp vụ và tác vụ tương đương, Dashboard theo vai trò (**D1**) giúp giảm thời gian hoàn thành tác vụ ($T$), giảm số thao tác ($C$) và cải thiện điểm khả dụng (**SUS**) so với Dashboard cố định (**D0**).
- **H2:** Dashboard thích ứng kết hợp vai trò và hành vi (**D2**, vận hành trực tuyến bởi **Role-aware Hybrid Weighted Ranking `A3`** thuần) giúp cải thiện hiệu quả hoàn thành tác vụ (`DurationMs`) và giảm tải nhận thức (**Raw NASA-TLX**) so với Dashboard chỉ dựa trên vai trò (**D1**) ở cả phép so sánh thuần thích ứng (**`H2a`: `D1` vs `D2_OFF`**) và hệ thống đầy đủ (**`H2b`: `D1` vs `D2_ON`**).
- **H3:** Trong đánh giá bóc tách thành phần (*ablation study*), mô hình kết hợp đầy đủ **`A3` ($R + I + E$)** đạt chất lượng xếp hạng widget (`NDCG@K`, `Precision@K`, `MRR@K`) cao hơn từng cấu hình cơ sở **`A0`** ($R$), **`A1`** ($R + I$) và **`A2`** ($R + E$) khi đánh giá trên nhãn phù hợp độc lập (*independent relevance labels*).
- **H4:** Trong điều kiện thích ứng **`D2`**, việc bật cơ chế giải thích (**`ShowExplanations = ON`**) làm tăng đáng kể điểm tin tưởng (**`TrustScore`**) và tỷ lệ chấp nhận đề xuất (**`Acceptance Rate`**) so với chế độ tắt giải thích (**`ShowExplanations = OFF`**), mà không làm tăng tải nhận thức (**Raw NASA-TLX**).

> **Lưu ý về phân biệt biến số ở RQ4/H4:**  
> - **`TrustScore`** đo độ tin tưởng vào hệ thống đề xuất/giải thích (thang Likert 1–5, 5 câu hỏi).  
> - **`SUS`** đo độ khả dụng tổng quát (0–100, 10 câu hỏi).  
> - **`Raw NASA-TLX`** đo tải nhận thức (0–100, 6 chiều).  
> - **`SatisfactionScore`** là biến riêng biệt theo **DEC-01** — code hiện tại **KHÔNG sao chép** `TrustScore` sang `SatisfactionScore` (`ExperimentsController.cs` đánh dấu "DEC-02: NEVER copy computedTrust into SatisfactionScore", cột được giữ `null` riêng biệt). Trạng thái quyết định: **`APPROVED BY GVHD (2026-12-23)`** (`QD-4/DEC-01`).

---

## 3. Ma trận Phương pháp Kiểm chứng & Trạng thái Triển khai Thực tế

| Câu hỏi / Giả thuyết | Lớp thí nghiệm | Chỉ số kiểm chứng chính | Trạng thái triển khai thực tế trong mã nguồn |
|---|---|---|---|
| **RQ1 / H1** | Main Experiment (`D0` vs `D1`) | `DurationMs`, `Task Success Rate`, `ClickCount`, `SUS`, `Raw NASA-TLX` | **Đã triển khai đầy đủ** (Backend + Frontend + DB test cô lập **178/0/83**; Live DB đã áp đủ migration 000–006, phase PILOT đang hoạt động). |
| **RQ2 / H2** | Main Experiment (`D1` vs `D2_OFF` & `D1` vs `D2_ON`) | `DurationMs`, `Raw NASA-TLX` (Primary); `Task Success Rate`, `ClickCount`, `SUS` (Secondary) | **Đã triển khai cho Pilot** với thuật toán online khóa cứng **`A3`** (`0.4R+0.4I+0.2E`). *(Lưu ý `F3-08`: vai trò `LEADERSHIP` hiện miễn khóa điều kiện nên Pilot định lượng chỉ tuyển `LECTURER` + `STUDENT`; tách quyền `LEADERSHIP` trước Main ở BƯỚC 5.6 nếu Main tuyển 3 vai trò.)* |
| **RQ3 / H3** | Algorithm Ablation (`A0` / `A1` / `A2` / `A3` + `RECENCY_AWARE`, `POPULARITY` phụ) | `NDCG@3` (Primary); `NDCG@5`, `Precision@K`, `MRR@K` (offline, 2 trục GT & 3 cohort) | **Triển khai nền kỹ thuật:** Backend cài đủ 6 cấu hình (`A0–A3`, `RECENCY_AWARE` half-life 7 ngày, `POPULARITY`); pipeline offline đã có (`31/31 pytest`, anti-leakage fail-closed); `LIKE`/`DISLIKE` đã tách khỏi `ImplicitScore`. **QD-1 (`PA-3 v1.1`) đã được GVHD phê duyệt 23/12/2026** — sẵn sàng chấm 76 cặp rubric `0–1–2` song song với Pilot và nâng cấp CLI + tách 2 trục/3 cohort ở BƯỚC 5. |
| **RQ4 / H4** | Explainability (`D2_OFF` vs `D2_ON`, within-subjects sau freeze) | `TrustScore` (P7.2), `AcceptanceRate` (Primary); `Raw NASA-TLX` Safety Check + 95% CI; `PreviewRate`, `SUS` | **Đủ điều kiện chạy Pilot (trên Live PILOT đóng băng, dùng `AcceptanceRate_Proxy`/`PreviewRate_Proxy`):** API `D2_OFF` đã ẩn `reason`/điểm/`MatchPercentage`/`preview.changes[].summary` và `SatisfactionScore` đã tách. **QD-3/QD-4/QD-5 đã được GVHD phê duyệt 23/12/2026**; các hạng mục kỹ thuật bắt buộc trước Main Study (`QD-3 Patch 6`, BƯỚC 5; `V3-01..V3-10` = `0/10 NOT EXECUTED`, 8 Source Contracts) chưa triển khai. |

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
   Phiên bản đề cương sơ khởi trước Phase 3.5 chỉ liệt kê 3 câu hỏi `RQ1–RQ3` (trong đó `RQ2/H2` gốc nhắc tới `Role-aware SASRec` và chưa tách riêng `RQ4/H4` về Explainability). Bộ chuẩn hóa `RQ1–RQ4` và `H1–H4` ở Mục 1–2 đã được GVHD phê duyệt chính thức ngày **23/12/2026** trên `PHASE-4.3-GVHD-DECISION-PACKAGE.md` v1.1 (`DEC-06`).
