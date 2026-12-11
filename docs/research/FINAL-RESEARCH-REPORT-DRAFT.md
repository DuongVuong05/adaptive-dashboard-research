# BÁO CÁO NGHIÊN CỨU KHOA HỌC (BẢN DỰ THẢO CHUẨN MỤC XI)
## Đề tài: Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng

> **Trạng thái bản thảo:** Chương 1–4 đã hoàn thiện dựa trên cơ sở lý thuyết, mô hình toán học và hệ thống đã kiểm chứng (`Stage 1 + Stage 2`). **Chương 5 (Kết quả định lượng thực nghiệm)** và **Chương 6 (Kết luận kiểm định RQ1–RQ4)** giữ nguyên trạng thái `[CHỜ DỮ LIỆU PILOT & MAIN STUDY]` — tuyệt đối không điền số liệu giả định trước khi thu thập người tham gia thật.

---

## Chương 1. Giới thiệu

### 1.1. Bối cảnh và Bài toán khoa học
Dashboard trong các hệ thống thông tin đào tạo thường được thiết kế cố định (`D0`) hoặc chỉ phân chia theo vai trò (`D1`: Lãnh đạo, Giảng viên, Sinh viên). Tuy nhiên, ngay cả hai người dùng cùng vai trò cũng có mục tiêu khai thác thông tin khác nhau (ví dụ Giảng viên A ưu tiên *Tiến độ bài tập `W05`* và *Tỷ lệ nộp bài `W06`*; Giảng viên B ưu tiên *Phân bố điểm `W07`* và *Sinh viên có nguy cơ `W08`*).

**Bài toán nghiên cứu:** Làm thế nào để hệ thống học hồ sơ sở thích từ hành vi tương tác của người dùng, kết hợp với thông tin vai trò nhằm đề xuất thứ tự và bố cục Dashboard phù hợp hơn, đồng thời tuân thủ chặt chẽ phân quyền RBAC và bảo đảm người dùng kiểm soát hoàn toàn thay đổi?

### 1.2. Mục tiêu và Câu hỏi nghiên cứu
- **Mục tiêu tổng quát:** Nghiên cứu, đề xuất, triển khai minh chứng và đánh giá thực nghiệm cơ chế thích ứng Dashboard dựa trên kết hợp vai trò và hành vi tương tác.
- **Câu hỏi & Giả thuyết cần kiểm định (xem chi tiết tại `docs/research/research-questions.md`):**
  - **RQ1 / H1:** `D1` (theo vai trò) so với `D0` (cố định) về thời gian hoàn thành tác vụ và chi phí thao tác.
  - **RQ2 / H2:** `D2` (vai trò + hành vi) so với `D1` về hiệu quả truy cập thông tin và độ khả dụng (`SUS`, `Raw NASA-TLX`).
  - **RQ3 / H3:** Hiệu quả của kết hợp `Role + Implicit + Explicit` (`A3`) so với từng thành phần riêng (`A0`, `A1`, `A2`) và biến thể `RECENCY_AWARE`, `POPULARITY`.
  - **RQ4 / H4:** Ảnh hưởng của giải thích đề xuất trung thực (`D2_ON` vs `D2_OFF`) đến mức độ tin tưởng (`Trust Score`) và tỷ lệ chấp nhận (`Acceptance Rate`).

---

## Chương 2. Nghiên cứu liên quan

*(Tổng hợp chi tiết cùng 14 tài liệu tham khảo và bảng đối chiếu O1 tại `docs/research/literature-review.md`)*

- **Adaptive User Interfaces (Gajos et al., 2006; Jameson, 2008; Shneiderman, 2020):** Cân bằng giữa thích ứng và kiểm soát người dùng thông qua *Mixed-Initiative Adaptation* (Preview, Accept/Reject, bảo vệ widget ghim/bắt buộc, Undo).
- **Learning Analytics Dashboards (Verbert et al., 2013; Matcha et al., 2020):** Đa số LAD hiện tại dừng ở mức tĩnh hoặc phân chia theo vai trò, thiếu cơ chế thích ứng cá nhân hóa tuân thủ RBAC.
- **User Modeling & Hybrid Ranking (Burke, 2002; Hu et al., 2008; Jannach et al., 2018):** Kết hợp phản hồi ngầm định (dồi dào, cần lọc nhiễu & recency decay) với phản hồi tường minh (chính xác nhưng thưa, không phạt âm khi thiếu).
- **Explainable Recommendation & HCI Evaluation (Tintarev & Masthoff, 2015; Brooke, 1996; Hart, 2006; Järvelin & Kekäläinen, 2002):** Đánh giá đồng thời hiệu năng tác vụ, SUS, Raw NASA-TLX, Trust và IR metrics (`NDCG@k`, `Precision@k`) trên Ground Truth độc lập.

---

## Chương 3. Phương pháp đề xuất

*(Công thức chi tiết và giả mã O2/O3 tại `docs/research/behavior-data-design.md`)*

### 3.1. Luồng cơ chế thích ứng
```mermaid
flowchart TD
    R["Role Profile & RBAC"] --> P["User Preference Modeling"]
    E["Interaction Events (Consent-gated)"] --> P
    P --> A["Adaptive Ranking Engine (A3 / Recency)"]
    W["Widget Catalog W01-W15 & Constraints"] --> A
    A --> L["Layout Recommendation & Faithful Explanation"]
    L --> D["Dashboard D2 (Preview / Accept / Undo)"]
    D --> F["Explicit Feedback"]
    F --> E
```

### 3.2. Mô hình Hồ sơ Sở thích & Xếp hạng Cơ sở (`A3`)
- Điểm tổng hợp: $S(u,w) = 0.4 R(u,w) + 0.4 I(u,w) + 0.2 E(u,w)$, với $R, I, E \in [0,1]$.
- Xử lý thiếu Explicit Feedback: khi `ExplicitScore == null`, gán $E(u,w) = 0.5$ (trung tính).
- Biến thể suy giảm theo thời gian (`RECENCY_AWARE`): half-life 7 ngày ($I_{\text{rec}} = I \cdot e^{-(\ln 2 / 7)\Delta t}$).
- **Quy tắc an toàn & Cold-start:**
  1. Người dùng mới (chưa đạt ngưỡng $\ge 2$ tương tác có ý nghĩa và chưa có phản hồi tường minh) giữ bố cục chuẩn theo vai trò `D1`.
  2. Chỉ ghi nhận sự kiện khi `ResearchConsent == true` (Ethics Tracking Gate).
  3. Chặn trần `DwellTimeMs <= 300.000 ms`, loại trừ meta-UI actions khỏi điểm sở thích.
  4. Không tự dịch chuyển widget giữa phiên; bắt buộc qua Preview / Accept, bảo vệ widget bắt buộc & đã ghim, hỗ trợ Undo.

---

## Chương 4. Thiết kế và Triển khai Hệ thống Minh chứng

### 4.1. Kiến trúc Modular Monolith & Stack
- **Frontend:** React 19 + TypeScript + Vite + `react-grid-layout` (15 widget `W01–W15` nối dữ liệu API thật, đồng nhất dữ liệu nghiệp vụ giữa `D0/D1/D2`).
- **Backend:** ASP.NET Core Web API (.NET 10) + ASP.NET Core Identity + Entity Framework Core + PostgreSQL 16 (50+ endpoints, RBAC kiểm tra lại từ DB trên mọi request, khóa `CurrentCondition` trên `DashboardController` và `RecommendationsController`).
- **Evaluation Pipeline:** Python 3.10+ (`psycopg2`, `pandas`, `numpy`, `scipy`, `matplotlib`, `pytest`) thực hiện trích xuất read-only, kiểm định schema Phase 4.3, nạp Ground Truth độc lập `G-03` có kiểm tra SHA-256, phân tích thống kê lặp lại và xuất biểu đồ.
- **Tái lập hạ tầng:** Docker Compose mạng cô lập `10.88.0.0/24`, tự động khởi tạo đầy đủ schema + 7 file migration `000..006_Up.sql` trên volume mới.

### 4.2. Kiểm chứng kỹ thuật trước Pilot
- Backend Unit Tests (`Stage1PrePilotRemediationTests` + `Phase1UnitTests` + `Phase2UnitTests`): **27/27 PASS** (xác nhận `D0 != D1` ở cả 3 vai trò, cold-start threshold, explanation trung thực, phân kỳ D2 Giảng viên A/B, lock mapping & dwell cap).
- Frontend Build (`tsc -b && vite build`): **PASS**.
- Python Evaluation & Anti-leakage Tests (`pytest ai-service/tests`): **31/31 PASS** (xác nhận loại bỏ hoàn toàn Target Leakage, chấp nhận `D2_OFF`/`D2_ON`, multi-condition survey, chronological split, McNemar test).

---

## Chương 5. Thực nghiệm và Đánh giá

### 5.1. Giao thức Thực nghiệm (Protocol)
- Thiết kế Within-subject **12-block counterbalancing** (6 hoán vị $\{D0, D1, D2\} \times 2$ thứ tự $\{D2\_OFF, D2\_ON\}$), bộ 12 tác vụ cân bằng `4/4/4`, tách giai đoạn `D2_LEARNING` ($\ge 180\text{s}$) và `D2_EVALUATION` (Profile Freeze), đo tác vụ qua thanh nổi không che Dashboard.
- Phiếu đồng thuận & quy trình rút lui tuân thủ `docs/experiments/INFORMED-CONSENT-AND-ETHICS-PROTOCOL.md`.

### 5.2. Kết quả Pilot Study (`ExperimentPhase = PILOT`, $N = 5\text{–}8$)
- `[CHỜ TRIỂN KHAI PILOT STUDY — CHƯA CÓ DỮ LIỆU NGƯỜI THAM GIA THẬT]`

### 5.3. Kết quả Thực nghiệm Chính (`ExperimentPhase = MAIN`, $N = 24\text{–}36$)
- `[CHỜ TRIỂN KHAI MAIN STUDY — SẼ CHẠY scripts/run_full_evaluation.py VÀ NHÚNG BẢNG/BIỂU ĐỒ TỪ results/evaluation/]`
  - Bảng 5.1: Thống kê mô tả (`Mean ± SD`, `Median [IQR]`, `95% CI`) cho `DurationMs`, `ClickCount`, `Task Success Rate`, `SUS`, `Raw NASA-TLX`, `Trust Score` theo `D0 / D1 / D2_OFF / D2_ON`.
  - Bảng 5.2: Kết quả kiểm định cặp (Paired $t$-test / Wilcoxon, Friedman + Kendall's $W$, McNemar, Holm-Bonferroni, effect size).
  - Bảng 5.3: Kết quả Offline Ablation (`A0`, `A1`, `A2`, `A3`, `RECENCY_AWARE`, `POPULARITY`) trên Ground Truth độc lập `G-03` (`NDCG@k`, `Precision@k`, `MRR@k`).
  - Bảng 5.4: Phân tích độ nhạy (Sensitivity Analysis — có/không có failed tasks và ngoại lệ `IQR`).

---

## Chương 6. Kết luận, Hạn chế và Hướng phát triển

### 6.1. Đối chiếu Câu hỏi nghiên cứu (RQ1–RQ4)
- `[CHỜ KẾT QUẢ KIỂM ĐỊNH TỪ CHƯƠNG 5 — BÁO CÁO TRUNG THỰC CẢ KẾT QUẢ ỦNG HỘ LẪN TRÁI GIẢ THUYẾT]`

### 6.2. Hạn chế và Đe dọa tính hợp lệ (Threats to Validity)
- Dữ liệu nghiệp vụ đào tạo là dữ liệu giả lập nhằm bảo vệ quyền riêng tư.
- Cỡ mẫu mục tiêu 24–36 mang tính thăm dò; cần báo cáo kèm khoảng tin cậy 95% và kích thước hiệu ứng.
- Giai đoạn làm quen `D2_LEARNING` ngắn (180 giây) so với hành vi sử dụng dài hạn trong một học kỳ thực tế.

### 6.3. Hướng phát triển (Future Work)
- Mở rộng sang mô hình học sâu theo chuỗi (`SASRec` / `Role-aware SASRec`) và Learning-to-Rank khi có tập dữ liệu tương tác dài hạn.
- Tích hợp giải thích ngôn ngữ tự nhiên bằng LLM có ràng buộc trung thực với trọng số xếp hạng và thích ứng theo ngữ cảnh thời điểm học kỳ.
