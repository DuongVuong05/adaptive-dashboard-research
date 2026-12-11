# Research Methodology – Phương pháp luận Nghiên cứu

**Dự án:** AdaptiveDashboardResearch  
**Đề tài:** Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng  
**Trạng thái:** Tổng hợp chuẩn hóa tại **Phase 3.5** (`ACADEMIC APPROVAL PENDING` — các cấu phần chờ GVHD phê duyệt được đánh dấu rõ).

---

## 1. Mô hình Nghiên cứu (Research Model)

Nghiên cứu sử dụng phương pháp **Design Science Research (DSR)** kết hợp **Thực nghiệm định lượng có kiểm soát (Controlled Empirical Evaluation)** trên môi trường hệ thống Dashboard đào tạo đại học (3 vai trò: `LEADERSHIP`, `LECTURER`, `STUDENT`; 15 widget `W01–W15`).

Cơ chế thích ứng thực tế được triển khai theo kiến trúc 4 tầng:
1. **Tầng Thu thập Hành vi & Phản hồi (`InteractionsController`, `WidgetsController`):**
   - *Implicit signals:* `VIEW` (kèm dwell time $\ge 3\text{s}$), `CLICK`, `FILTER`, `SEARCH`, `PIN`, `HIDE`, `MOVE`, `RESIZE` lưu tại `UserInteractions`.
   - *Explicit signals:* `LIKE`, `DISLIKE`, `RATING` (1–5) lưu tại `WidgetFeedbacks` và cập nhật `UserPreferences.ExplicitScore`.
2. **Tầng Hồ sơ Sở thích (`UserPreferences`):**
   - Chuẩn hóa điểm ngầm định $I(u,w) = \text{clamp}(\text{ImplicitScore}/10,\; 0,\; 1)$ và điểm tường minh $E(u,w) = \text{clamp}((\text{ExplicitScore}+3)/6,\; 0,\; 1)$ (mặc định trung lập $0.5$ khi cold-start).
3. **Tầng Xếp hạng Thích ứng (`RecommendationEngineService`):**
   - **Thuật toán chính (`A3` – Role-aware Hybrid Weighted Ranking):**
     $$S(u,w) = 0.4 \cdot R(u,w) + 0.4 \cdot I(u,w) + 0.2 \cdot E(u,w)$$
   - **Biến thể suy giảm theo thời gian (`RecencyAwareRanking`):** áp dụng hàm suy giảm mũ trên tín hiệu ngầm định với **half-life 7 ngày** ($\lambda = \ln(2)/7$).
   - **Các cấu hình cơ sở & bóc tách đã cài ở Backend:** `POPULARITY`, `A0` ($R$), `A1` ($0.5R+0.5I$), `A2` ($0.5R+0.5E$).
   - **Phạm vi loại trừ minh bạch:** Hệ thống **không** triển khai `SASRec`, `Transformer` hay các mô hình `Deep Learning`; các mô hình học sâu chỉ được định vị là hướng nghiên cứu mở rộng (*Future Work*).
4. **Tầng Kiểm soát & Giải thích Giao diện (`DashboardController`, `RecommendationCard`):**
   - Bảo toàn nguyên tắc an toàn tương tác: không tự dịch chuyển bố cục đột ngột, bảo vệ widget bắt buộc/ghim (`IsMandatoryForRole`, `IsPinned`), hỗ trợ chu trình `Preview → Accept → Save → Undo` và cờ `ShowExplanations ON/OFF`.

---

## 2. Hệ thống Biến số Nghiên cứu

### 2.1. Biến Độc lập (Independent Variables)

| Lớp thí nghiệm | Biến độc lập | Các mức giá trị | Bản chất |
|---|---|---|---|
| **C1 – Main Experiment** | Chế độ Dashboard (`DashboardCondition`) | `D0` (Fixed), `D1` (Role-aware), `D2` (Role + Behavior-aware) | Within-subject |
| **C2 – Ablation Study** | Cấu hình thuật toán (`AlgorithmCode`) | `POPULARITY`, `A0`, `A1`, `A2`, `A3`, `RECENCY_AWARE` | Offline algorithm comparison *(Planned Evaluation)* |
| **C3 – Explainability** | Hiển thị giải thích (`ShowExplanations`) | `OFF` (`false`), `ON` (`true`) trên cùng điều kiện `D2` | Between-subject hoặc Within-subject *(chờ GVHD chốt)* |

### 2.2. Biến Phụ thuộc (Dependent Variables)

- **Nhóm Hiệu năng khách quan (Objective Task Performance):**
  - Thời gian hoàn thành tác vụ (`DurationMs` / giây).
  - Tỷ lệ hoàn thành chính xác (`Task Success Rate`).
  - Chi phí tương tác (`ClickCount`, `InteractionCount`).
- **Nhóm Trải nghiệm & Nhận thức chủ quan (Subjective Experience):**
  - Độ khả dụng tổng quát (**SUS**, thang 0–100).
  - Tải nhận thức (**Raw NASA-TLX**, thang 0–100).
  - Mức độ tin tưởng vào đề xuất/giải thích (**`TrustScore`**, thang 1–5).
  - Mức độ hài lòng riêng biệt (**`SatisfactionScore`** — *chỉ đo nếu GVHD phê duyệt thang đo độc lập; tuyệt đối không dùng `TrustScore` thay thế*).
- **Nhóm Chấp nhận thích ứng & Chất lượng xếp hạng (Adaptation & Ranking Quality):**
  - Tỷ lệ chấp nhận đề xuất (**`Acceptance Rate`** từ `RecommendationFeedbacks`).
  - Chất lượng xếp hạng offline (**`NDCG@K`**, **`Precision@K`**, **`MRR@K`** tại $K=3,5$ — *yêu cầu nhãn relevance độc lập, chưa có script Python*).

### 2.3. Biến Kiểm soát & Biến Nhiễu (Control & Confounding Variables)

- **Vai trò người dùng (`RoleCode`):** Phân tầng theo 3 nhóm `LEADERSHIP`, `LECTURER`, `STUDENT`; dữ liệu nghiệp vụ và tập widget được cô lập nghiêm ngặt theo RBAC.
- **Thứ tự điều kiện (`ConditionOrder` & `ConditionSequenceIndex`):** Kiểm soát *learning/order effect* bằng 3 thứ tự Latin Square (`D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`).
- **Tính tương đương dữ liệu:** `D0`, `D1`, `D2` dùng cùng tập dữ liệu nghiệp vụ; `ShowExplanations ON` và `OFF` dùng cùng thuật toán `A3`, cùng dữ liệu và cùng tác vụ.
- **Tách bạch giai đoạn (`ExperimentPhase`):** Dữ liệu `PILOT` được gắn nhãn riêng và **không bao giờ trộn** vào tập `MAIN`.

---

## 3. Quy trình Thu thập, Bảo vệ và Xác thực Dữ liệu

1. **Đạo đức nghiên cứu & Ẩn danh hóa:**
   - Người tham gia được giải thích rõ phạm vi nghiên cứu và ký đồng thuận (*Informed Consent*).
   - Mỗi người dùng được cấp tài khoản nghiên cứu độc lập (**không dùng tài khoản demo**) và ánh xạ sang mã ẩn danh `ParticipantCode` qua bảng `ExperimentSubjectMappings`. File CSV xuất từ M10 chỉ chứa `ParticipantCode`, không chứa PII.
2. **Toàn vẹn giao dịch & Khôi phục phiên:**
   - Phiên thực nghiệm chỉ đạt trạng thái `COMPLETED` khi hoàn thành đủ $T \times \{D0, D1, D2\}$ tác vụ và đủ 3 khảo sát P7.2 (`D0`, `D1`, `D2`) dưới cơ chế khóa hàng `SELECT ... FOR UPDATE`.
   - Phiên bị gián đoạn không thể tiếp tục được đánh dấu `ABORTED` và khóa không cho ghi đè.
3. **Tách biệt Đánh giá Offline (Thuật toán) và Đánh giá Online (Người dùng):**
   - **Đánh giá Online (User Study):** Dựa trên dữ liệu phiên `MAIN` đạt `COMPLETED` từ `ExperimentResults`, `ExperimentSurveyResponses`, `RecommendationFeedbacks`.
   - **Đánh giá Offline (Ablation `A0–A3`):** Dựa trên tập sự kiện hành vi kết hợp **nhãn phù hợp độc lập (*independent relevance ground truth*)** — ví dụ: widget mục tiêu của tác vụ thực tế, hoặc tập tương tác hold-out theo thời gian, hoặc gán nhãn chuyên gia theo vai trò. **Tuyệt đối không dùng chính điểm `Score` của thuật toán làm ground truth.**
   - **Lưu ý tách tín hiệu cho Ablation:** Trong `InteractionsController.cs:673-674`, sự kiện `LIKE`/`DISLIKE` nếu gửi qua `/api/interactions` sẽ cộng vào `ImplicitScore`. Khi chuẩn bị tập dữ liệu offline cho `A1` vs `A2` vs `A3`, phải lọc chỉ giữ tín hiệu ngầm định thuần túy (`VIEW`, `CLICK`, `FILTER`, `SEARCH`, `PIN`, `HIDE`, `MOVE`, `RESIZE`) cho $I$, và chỉ lấy `WidgetFeedbacks` cho $E$.

---

## 4. Phương pháp Phân tích Thống kê & Kiểm soát Đe dọa Tính hợp lệ

### 4.1. Kế hoạch Phân tích Dữ liệu
1. **Tiền xử lý & Kiểm định chất lượng dữ liệu:** Dùng `scripts/validate_experiment_data.py` và mở kiểm tra trực tiếp trên Microsoft Excel (UTF-8 BOM, 0 orphan, 0 duplicate, đủ 3 điều kiện/phiên).
2. **Thống kê mô tả:** Trung bình, độ lệch chuẩn, trung vị, IQR, phân tách theo `RoleCode`, `DashboardCondition`, `ShowExplanations` và `ConditionSequenceIndex`.
3. **Kiểm định giả thuyết:**
   - **H1 & H2 (`D0` vs `D1` vs `D2`):** Kiểm định chuẩn Shapiro-Wilk → Repeated-measures ANOVA hoặc Friedman test + Wilcoxon signed-rank post-hoc (hiệu chỉnh Holm-Bonferroni) + effect size ($d$ / $r$) + CI 95%.
   - **H3 (`A0` vs `A1` vs `A2` vs `A3`):** So sánh `NDCG@K`, `Precision@K`, `MRR@K` trên cùng tập test hold-out bằng paired t-test / Wilcoxon signed-rank trên từng user/task.
   - **H4 (`ShowExplanations` ON vs OFF):** Mann-Whitney U / Independent t-test (nếu between-subjects) hoặc Wilcoxon / Paired t-test (nếu within-subjects) trên `TrustScore`, `Acceptance Rate`, `SUS`, `Raw NASA-TLX`.

### 4.2. Các Đe dọa Tính hợp lệ (Threats to Validity) & Biện pháp Giảm thiểu

| Loại đe dọa | Nguy cơ cụ thể | Biện pháp kiểm soát |
|---|---|---|
| **Internal Validity** | Hiệu ứng học hỏi khi làm liên tiếp `D0/D1/D2` | Counterbalancing 3 thứ tự Latin Square + ghi nhận `ConditionSequenceIndex` để kiểm định order effect. |
| **Construct Validity** | Gán trùng `SatisfactionScore = TrustScore` | Trình GVHD tách rõ hai biến ở Quyết định 1; không dùng `TrustScore` thay cho `SatisfactionScore`. |
| **Construct Validity (Ablation)** | Trộn `LIKE`/`DISLIKE` vào `ImplicitScore` hoặc dùng ranking score làm ground truth | Tách sạch luồng $I$ và $E$ khi tạo dataset offline; xây dựng ground-truth relevance độc lập. |
| **External Validity** | Quy mô mẫu Pilot nhỏ hoặc chỉ tập trung 1 vai trò | Không dùng kết quả Pilot hay dữ liệu demo để kết luận giả thuyết; phân tầng đủ 3 vai trò trong Main Study và thực hiện *power analysis* sau Pilot. |
| **Statistical Conclusion Validity** | Số lượng tác vụ không đều giữa các vai trò (`4/2/2`) | Phân tích chuẩn hóa trên từng tác vụ và phân tầng theo `RoleCode` (hoặc cân bằng `4/4/4` nếu GVHD phê duyệt Quyết định 2). |
