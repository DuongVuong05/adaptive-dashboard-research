# PHASE 4.3 – EVALUATION STEP 1: INDEPENDENT GROUND TRUTH DESIGN PROTOCOL

- **Dự án:** `AdaptiveDashboardResearch`
- **Giai đoạn:** `PHASE 4.3 – EVALUATION STEP 1` (Ground Truth Design — **DOCUMENTATION ONLY**)
- **Ngày soạn thảo:** `2026-12-10` (UTC+7)
- **Trạng thái:** **`PROPOSED – PENDING USER & GVHD APPROVAL (G-03)`**
- **Phạm vi thực hiện:** Chỉ lập tài liệu thiết kế giao thức, rubric, schema dữ liệu và phiếu chấm mù (blinded worksheet). **Chưa sửa code, chưa tạo migration hay bảng DB, chưa cài package, chưa chạy trên Live DB.**

---

## 1. Bối cảnh & Yêu cầu Khoa học (Vì sao Phải Thay thế Ground Truth Cũ)

Báo cáo kiểm toán chỉ đọc **STEP 0** (`PHASE-4.3-EVALUATION-STEP0-READ-ONLY-AUDIT-REPORT.md`, `GAP-P0-01`) đã xác minh bằng mã nguồn và dữ liệu thực rằng cơ chế gán nhãn hiện hữu trong `ai-service/evaluation/data_cleaner.py:283-362` **không hợp lệ về mặt khoa học** cho **RQ3 / H3 (Ablation A0–A3)**:

1. **Rò rỉ đặc trưng trực tiếp (Feature-to-Label Circularity):** `data_cleaner.py:338-362` suy dẫn `GradedRelevance` và `IsRelevantBinary` trực tiếp từ `UserPreferences` (`ImplicitScore`, `ExplicitScore`, `MeaningfulInteractionCount`), `DashboardLayoutItems.IsPinned` và `WidgetRolePermissions.IsMandatoryForRole` — chính là các tín hiệu đầu vào mà `A0`, `A1`, `A2`, `A3` và `RECENCY_AWARE` dùng để tính điểm xếp hạng.
2. **Bằng chứng định lượng trên `data/processed/ranking_dataset.csv` (`419` dòng):**
   - **`103/121` (`85.1%`)** dòng `GradedRelevance = 3` có `IsAccepted = False` và `UserExplicitScoreRaw = ""` (được gán mức cao nhất hoàn toàn từ `UserMeaningfulInteractionCount >= 2`).
   - **`154/159` (`96.9%`)** dòng `GradedRelevance = 2` có `UserMeaningfulInteractionCount = 0` và `UserImplicitScoreRaw < 1.0` (được gán hoàn toàn từ `IsPinnedInActiveLayout = True`).
3. **Rò rỉ thời gian (Temporal Leakage) & mất khả năng tái lập:** `UserPreferences` và `DashboardLayouts (IsActive=True)` chỉ lưu ảnh chụp tích lũy hiện tại mà không cắt theo mốc `Recommendations.CreatedAt`, khiến cùng một batch gợi ý sẽ đổi nhãn nếu chạy pipeline ở thời điểm khác nhau.
4. **Thiên vị phơi nhiễm (Exposure Bias):** Chỉ `A3` được hiển thị trên UI D2 để người dùng nhấn `Accept`, trong khi `A0`/`A1`/`A2`/`POPULARITY`/`RECENCY_AWARE` chạy offline; dùng `IsAccepted` làm nhãn đúng sẽ thiên vị hệ thống cho `A3`.

**Mục tiêu của STEP 1:** Thiết kế một bộ **Ground Truth độc lập, có thể tái lập, có kiểm chứng đồng thuận liên đánh giá (inter-rater agreement), đóng băng bằng mã băm SHA-256 trước khi chạy đánh giá** để trình GVHD phê duyệt (`G-03`).

---

## 2. Nguyên tắc Bất biến Chống Rò rỉ (Non-Negotiable Anti-Leakage Rules)

Mọi bộ Ground Truth hợp lệ cho Phase 4.3 **bắt buộc** tuân thủ 6 nguyên tắc sau:

1. **Cấm dùng xếp hạng hay điểm của thuật toán:** Tuyệt đối không dùng thứ hạng `A3`, `Recommendations.Score`, `MatchPercentage`, `RoleScore`, `ImplicitScoreNormalized`, `ExplicitScoreNormalized`, hay `PreferenceScore` để tạo hoặc hiệu chỉnh nhãn.
2. **Cấm dùng trạng thái tích lũy hiện tại:** Không đọc `UserPreferences` hiện tại hoặc `DashboardLayoutItems.IsPinned` hiện tại không có ngưỡng thời gian làm nhãn Ground Truth.
3. **Bắt buộc che mù (Blinding):** Chuyên gia gán nhãn chỉ nhìn thấy mô tả vai trò, đề bài tác vụ và danh sách widget hợp lệ theo thứ tự bảng chữ cái (`W01..W15`) — **tuyệt đối không hiển thị `RolePriorityOrder`, `IsMandatoryForRole`, điểm `A0–A3`, hay kết quả chạy thuật toán**.
4. **Đóng băng trước khi đánh giá (Pre-Evaluation Freeze):** Bộ nhãn chốt (`AnnotationVersion`, ví dụ `gt-v1.0.0`) phải được băm `SHA-256` vào file `manifest` và khóa trước khi thực thi bất kỳ script tính `Precision@K` / `NDCG@K` / `MRR@K` nào.
5. **Cấm chỉnh nhãn hậu kiểm (No Post-Hoc Label Tuning):** Tuyệt đối không điều chỉnh nhãn sau khi đã quan sát điểm `Precision@K` / `NDCG@K` của `A0–A3`. Mọi chỉnh sửa rubric hợp lệ (nếu phát hiện lỗi đề bài) phải nâng phiên bản (`gt-v1.1.0`) và ghi nhận nhật ký công khai trước khi chạy lại toàn bộ thuật toán.
6. **Tách bạch đánh giá tính phù hợp tác vụ vs. cá nhân hóa theo thời gian:** Không trộn lẫn hai loại nguồn nhãn vào cùng một bảng điểm mà không khai báo rõ `AnnotationSource`.

---

## 3. Không gian Đánh giá Chính xác của Hệ thống (Verified từ `DatabaseSeeder.cs` & `DEC-03`)

Toàn bộ không gian RBAC của hệ thống gồm đúng **15 widget (`W01–W15`)**, **3 vai trò**, **12 tác vụ cân bằng (`4/4/4`)**, tạo thành **chính xác `76` cặp `(Role, Task, AllowedWidget)`**:

| Vai trò (`RoleCode`) | Các Widget hợp lệ theo RBAC (`IsAllowed = true`) | Số Widget | 4 Tác vụ chuẩn hóa (`DEC-03`) | Số cặp `(Task, Widget)` |
|---|---|---:|---|---:|
| **`LEADERSHIP`** | `W01`, `W02`, `W03`, `W04`, `W14`, `W15` | `6` | `LEA-T1` (`W01`), `LEA-T2` (`W02`), `LEA-T3` (`W03`), `LEA-T4` (`W04`) | $4 \times 6 = \mathbf{24}$ |
| **`LECTURER`** | `W05`, `W06`, `W07`, `W08`, `W09`, `W14`, `W15` | `7` | `T1` (`W06`), `T2` (`W07`), `T3` (`W08`), `T4` (`W05`) | $4 \times 7 = \mathbf{28}$ |
| **`STUDENT`** | `W10`, `W11`, `W12`, `W13`, `W14`, `W15` | `6` | `STU-T1` (`W10`), `STU-T2` (`W11`), `STU-T3` (`W12`), `STU-T4` (`W13`) | $4 \times 6 = \mathbf{24}$ |
| **Tổng cộng** | **15 widget độc lập** | **6–7 / role** | **12 tác vụ** | **76 cặp** |

> **Nhận xét khoa học quan trọng:**
> 1. Vì tổng không gian chỉ có **76 cặp `(Role, Task, Widget)`**, việc mời **2–3 chuyên gia độc lập** chấm trọn vẹn **100% ma trận** ở chế độ che mù chỉ mất khoảng **15–20 phút/người** — hoàn toàn khả thi và vững chắc tuyệt đối trước hội đồng bảo vệ.
> 2. Vì mỗi vai trò có 6 hoặc 7 widget hợp lệ, các ngưỡng đánh giá $K \in \{1, 3, 5\}$ luôn thỏa $K \le \text{số widget hợp lệ}$ (`len >= K`), bảo đảm `Precision@K` và `NDCG@K` có điều kiện toán học đẹp, không bị cắt cụt danh sách.

---

## 4. Kiến trúc Ground Truth Đa tầng Đề xuất (Trình GVHD chốt tại `G-03`)

Một điểm tinh tế về phương pháp luận cho **RQ3 (Ablation `A0` vs `A1` vs `A2` vs `A3`)**:
- Nếu chỉ dùng nhãn tĩnh theo `(Role, Task)` (76 cặp), ta đo chính xác **độ phù hợp nghiệp vụ theo tác vụ** mà hoàn toàn không có rò rỉ; tuy nhiên nhãn tĩnh giống nhau với mọi người dùng cùng vai trò nên có thể đánh giá thấp lợi thế cá nhân hóa riêng của từng người dùng ở `A1`/`A2`/`A3`.
- Ngược lại, nếu chỉ dùng tương tác hành vi sau thời điểm đóng băng, ta đối mặt nguy cơ exposure bias (vì chỉ `A3` hiển thị trên UI D2).

Do đó, đề xuất **kiến trúc 3 tầng rõ ràng, tách biệt hoàn toàn theo `AnnotationSource`**:

| Tầng | `AnnotationSource` | Bản chất & Phạm vi áp dụng | Ưu điểm | Giới hạn cần nêu minh bạch | Vai trò đề xuất |
|---|---|---|---|---|---|
| **Tầng 1 (Neo khách quan)** | `TASK_SPEC_OBJECTIVE` | Suy trực tiếp từ đặc tả `DEC-03`: `TargetWidgetId` của mỗi tác vụ = mức cao nhất, các widget còn lại = `0` (hoặc dùng làm mốc kiểm chứng tối thiểu). | 100% khách quan, 0 phương sai người chấm, 0 rò rỉ. | Nhị phân hẹp (chỉ có 1 widget đích / tác vụ), chưa ghi nhận widget hỗ trợ ngữ cảnh. | **Baseline kiểm chứng tối thiểu** |
| **Tầng 2 (Chính — Độc lập hoàn toàn)** | `EXPERT_RUBRIC` → `CONSENSUS_ADJUDICATED` | **$\ge 2$ chuyên gia độc lập** chấm toàn bộ **76 cặp** `(Role, Task, Widget)` ở chế độ che mù bằng rubric có thứ bậc, tính đồng thuận liên đánh giá (κ/α), sau đó hòa giải bất đồng để tạo bộ nhãn chuẩn đóng băng. | 100% độc lập với log và thuật toán; 0 exposure bias; bảo vệ vững chắc nhất cho **RQ3**. | Phản ánh sự phù hợp theo tác vụ-vai trò (chưa phản ánh sở thích cá nhân ngoài tác vụ). | **PRIMARY Ground Truth cho Ablation `A0–A3`** |
| **Tầng 3 (Bổ trợ cá nhân hóa — Tùy chọn)** | `PARTICIPANT_UTILITY_BLINDED` **hoặc** `TEMPORAL_HOLDOUT_STRICT` | **(3a)** Khảo sát ngắn sau phiên (post-session): người tham gia tự đánh giá độ hữu ích (0–2) của từng widget thuộc vai trò mình theo ngữ cảnh thực tế *(không hiện thứ hạng A0–A3)*; **hoặc (3b)** Temporal hold-out nghiêm ngặt: chỉ dùng tín hiệu $t \le T_{\text{freeze}}$ (`LEARNING`) để sinh xếp hạng `A0–A3`, và dùng hành vi tương tác có ý nghĩa trong cửa sổ tách biệt $t > T_{\text{freeze}}$ (`EVALUATION`, ngoại trừ `Accept`/`Reject` trên UI) làm nhãn kiểm chứng bổ trợ. | Bắt được sự khác biệt cá nhân hóa giữa các người tham gia trong cùng vai trò (`A1/A2/A3` vs `A0`). | (3a) cần thêm 1–2 phút cuối phiên Pilot/Main; (3b) vẫn có exposure bias vị trí layout D2 nên chỉ dùng làm phân tích bổ trợ (secondary). | **SECONDARY / Sensitivity Analysis** (chờ GVHD chốt) |

---

## 5. Thang Điểm Relevance & Rubric Gán Nhãn (2 Phương án Trình GVHD)

### Phương án A (Khuyến nghị — Thang 3 mức `{0, 1, 2}`, khớp `PHASE-3.7-EXPERIMENT-PROTOCOL-PROPOSAL.md:62`)

| Điểm (`RelevanceLabel`) | Nhãn | Tiêu chí chấm điểm (Rubric chi tiết cho chuyên gia) | Ví dụ minh họa (Vai trò `LECTURER`, Tác vụ `T3`: đếm SV nguy cơ) |
|---:|---|---|---|
| **`2`** | **Thiết yếu / Đích trực tiếp** (*Essential*) | Widget chứa trực tiếp dữ liệu bắt buộc để trả lời chính xác tác vụ mục tiêu, hoặc cho phép hoàn thành tác vụ mà không cần chuyển sang widget khác. | `W08` (Sinh viên có nguy cơ) |
| **`1`** | **Hỗ trợ / Ngữ cảnh** (*Supporting*) | Widget không đủ để trả lời trực tiếp một mình, nhưng cung cấp thông tin kiểm chứng chéo, cảnh báo sớm hoặc bối cảnh chuyên môn liên quan trực tiếp đến tác vụ của vai trò đó. | `W07` (Phân bố điểm lớp), `W06` (Tỷ lệ nộp bài), `W15` (Công việc ưu tiên) |
| **`0`** | **Không liên quan** (*Irrelevant*) | Widget không phục vụ việc giải quyết tác vụ đang xét (dù có thể quan trọng ở tác vụ khác của cùng vai trò). | `W09` (Lịch giảng dạy), `W14` (Thông báo chung) |

- **Ngưỡng nhị phân cho `Precision@K` và `MRR@K` (khi dùng thang `{0,1,2}`):**
  - **Chính (Strict):** $\text{Relevant} \iff \text{RelevanceLabel} \ge 2$ (đo khả năng đưa đúng widget thiết yếu vào Top-K).
  - **Độ nhạy (Lenient):** $\text{Relevant} \iff \text{RelevanceLabel} \ge 1$ (đo khả năng đưa widget thiết yếu + hỗ trợ vào Top-K).
  - Cho `NDCG@K`: dùng trực tiếp điểm có thứ bậc $\text{rel}_i \in \{0, 1, 2\}$ trong công thức $\text{DCG@K} = \sum_{i=1}^{K} \frac{2^{\text{rel}_i} - 1}{\log_2(i+1)}$ (gain tương ứng: `0`, `1`, `3`).

### Phương án B (Thay thế — Thang 4 mức `{0, 1, 2, 3}`, chuẩn hóa lại thang P8 theo hướng độc lập)

| Điểm | Nhãn | Tiêu chí chấm điểm |
|---:|---|---|
| **`3`** | Rất phù hợp (*Highly Relevant*) | Widget đích bắt buộc trả lời trực tiếp tác vụ |
| **`2`** | Phù hợp (*Moderately Relevant*) | Widget phân tích trực tiếp hỗ trợ đối chiếu dữ liệu tác vụ |
| **`1`** | Liên quan nhẹ (*Marginally Relevant*) | Widget ngữ cảnh chung của vai trò trong phiên làm việc |
| **`0`** | Không liên quan (*Not Relevant*) | Không phục vụ tác vụ đang xét |

- **Ngưỡng nhị phân:** $\text{Relevant} \iff \text{RelevanceLabel} \ge 2$; gain DCG tương ứng: `0`, `1`, `3`, `7`.

---

## 6. Quy trình Chấm Độc lập, Đa Chuyên gia & Kiểm định Đồng thuận (Inter-Rater Agreement)

### 6.1. Yêu cầu về Người chấm (`Annotator`)
- **Số lượng tối thiểu:** **2 chuyên gia độc lập** (`EXPERT_01`, `EXPERT_02`); khuyến nghị có **người hòa giải thứ 3 (`ADJUDICATOR`)** hoặc phiên đối thoại có biên bản nếu có bất đồng.
- **Tiêu chuẩn chuyên môn:** Hiểu rõ nghiệp vụ đào tạo đại học (Ban lãnh đạo khoa / Giảng viên / Hệ thống thông tin quản lý giáo dục / UX Dashboard); **không** xem kết quả chạy `A0–A3` trước khi nộp phiếu chấm.
- **Điều kiện che mù (Blinding Protocol):**
  - Thứ tự các widget trong phiếu chấm mỗi tác vụ được sắp cố định theo **mã chữ cái (`W01..W15`)** (hoặc hoán vị ngẫu nhiên theo seed cố định), **tuyệt đối ẩn** `RolePriorityOrder`, `IsMandatoryForRole`, và mọi điểm số thuật toán.
  - Mỗi chuyên gia chấm vào bản sao file độc lập và gửi lại kèm timestamp UTC trước khi tổng hợp.

### 6.2. Công thức & Ngưỡng Đồng thuận Liên đánh giá
- **Khi có 2 chuyên gia:**
  - Chỉ số chính: **Quadratic Weighted Cohen's $\kappa$ ($\kappa_w$)** (phù hợp dữ liệu thứ bậc ordinal vì phạt nặng bất đồng `0 vs 2` hơn `1 vs 2`).
  - Chỉ số báo cáo kèm: **Unweighted Cohen's $\kappa$**, **Linear Weighted $\kappa$**, và **% Exact Agreement** + ma trận nhầm lẫn (confusion matrix).
- **Khi có $\ge 3$ chuyên gia:**
  - Chỉ số chính: **Krippendorff's $\alpha$ (ordinal)**; báo cáo kèm **Fleiss' $\kappa$** và trung bình pairwise $\kappa_w$.
- **Ngưỡng nghiệm thu chất lượng bộ nhãn (theo Landis & Koch 1977 / Krippendorff 2004):**
  - $\kappa_w \ge 0.80$ (hoặc $\alpha \ge 0.80$): **Đạt rất tốt** (*Almost Perfect*) → chuyển sang bước hòa giải các cặp lệch (nếu còn) rồi đóng băng.
  - $0.60 \le \kappa_w < 0.80$: **Đạt mức chấp nhận được** (*Substantial*) → bắt buộc hòa giải 100% cặp lệch và ghi rõ trong luận văn.
  - $\kappa_w < 0.60$: **KHÔNG ĐẠT** → phải rà soát lại mô tả rubric, huấn luyện hiệu chỉnh (calibration) trên 1 vai trò mẫu và chấm lại toàn bộ trước khi được dùng cho RQ3.

### 6.3. Quy trình Hòa giải (Adjudication) & Bảo toàn Truy vết
- **Không xóa nhãn gốc của từng chuyên gia:** File lưu trữ giữ nguyên mọi dòng `EXPERT_01`, `EXPERT_02`, ... và bổ sung các dòng `Annotator = ADJUDICATOR_CONSENSUS` (`AnnotationSource = CONSENSUS_ADJUDICATED`) sau hòa giải.
- **Quy tắc hòa giải:**
  - Lệch 0 bậc → giữ nguyên.
  - Lệch $\ge 1$ bậc → hai chuyên gia thảo luận căn cứ đúng mô tả widget & đề bài tác vụ (vẫn che mù điểm A0–A3); nếu không thống nhất, người thứ 3 (`ADJUDICATOR`) quyết định và ghi `RationaleNote`.

---

## 7. Đề xuất Schema Dữ liệu Độc lập & Manifest Đóng băng (CHỈ ĐỀ XUẤT — KHÔNG TẠO TABLE/MIGRATION)

Khuyến nghị lưu trữ dạng **tệp phẳng bất biến có kiểm soát phiên bản** dưới `data/ground_truth/` (không cần thay đổi schema Live PostgreSQL, tránh rủi ro migration và dễ đính kèm phụ lục tái lập):

- `data/ground_truth/relevance_annotations_v1.0.0.csv` (mã hóa UTF-8)
- `data/ground_truth/manifest_v1.0.0.json` (metadata đóng băng & SHA-256)

### 7.1. Schema Đầy đủ (Đủ 9 Trường Bắt buộc của STEP 0 + Trường Ngữ cảnh)

| # | Tên cột | Kiểu dữ liệu | Bắt buộc | Ràng buộc hợp lệ |
|---:|---|---|---|---|
| 1 | `Participant` | `string` | Có | `ROLE_TEMPLATE:LEADERSHIP` / `ROLE_TEMPLATE:LECTURER` / `ROLE_TEMPLATE:STUDENT` (cho Tầng 1–2) hoặc `SUBJ-...` ẩn danh (cho Tầng 3, không PII) |
| 2 | `Condition` | `enum` | Có | `OFFLINE_ABLATION` (cho Tầng 1–2) hoặc `D0` / `D1` / `D2_OFF` / `D2_ON` (cho Tầng 3) |
| 3 | `Task` | `string` | Có | Đúng 1 trong 12 mã: `LEA-T1..LEA-T4`, `T1..T4`, `STU-T1..STU-T4` |
| 4 | `Widget` | `string` | Có | Đúng 1 trong các widget hợp lệ theo RBAC của vai trò tương ứng (`W01..W15`) |
| 5 | `RelevanceLabel` | `int` | Có | Thuộc `{0,1,2}` (Phương án A) hoặc `{0,1,2,3}` (Phương án B) theo `manifest` |
| 6 | `AnnotationSource` | `enum` | Có | `TASK_SPEC_OBJECTIVE` \| `EXPERT_RUBRIC` \| `CONSENSUS_ADJUDICATED` \| `PARTICIPANT_UTILITY_BLINDED` \| `TEMPORAL_HOLDOUT_STRICT` *(cấm tuyệt đối giá trị từ `UserPreferences`/`Score`)* |
| 7 | `AnnotationVersion` | `string` | Có | Semver khớp `manifest`, ví dụ `gt-v1.0.0` |
| 8 | `Annotator` | `string` | Có | Mã người/nguồn chấm: `TASK_SPEC_V1`, `EXPERT_01`, `EXPERT_02`, `ADJUDICATOR_CONSENSUS`, ... |
| 9 | `AnnotationTimestamp` | `ISO-8601 UTC` | Có | Ví dụ `2026-12-12T08:00:00Z`; phải $\le$ thời điểm đóng băng trong `manifest` |
| 10 | `RoleCode` *(bổ trợ)* | `enum` | Khuyến nghị | `LEADERSHIP` \| `LECTURER` \| `STUDENT` |
| 11 | `CutoffTimestampUtc` *(bổ trợ)* | `ISO-8601 UTC?` | Chỉ khi Tầng 3b | Mốc $T_{\text{freeze}}$ tách pha học và đánh giá |
| 12 | `RationaleNote` *(bổ trợ)* | `string?` | Tùy chọn | Lý do ngắn khi hòa giải bất đồng |

- **Khóa duy nhất logic:** `(Participant, Condition, Task, Widget, AnnotationSource, AnnotationVersion, Annotator)`.

### 7.2. Cấu trúc `manifest_v1.0.0.json` (Chống Chỉnh Sửa Hậu Kiểm)
```json
{
  "annotation_version": "gt-v1.0.0",
  "annotations_file": "relevance_annotations_v1.0.0.csv",
  "annotations_sha256": "<64-char-hex-computed-at-freeze>",
  "relevance_scale": [0, 1, 2],
  "binary_primary_threshold": 2,
  "binary_sensitivity_threshold": 1,
  "primary_source": "CONSENSUS_ADJUDICATED",
  "annotators": ["EXPERT_01", "EXPERT_02"],
  "inter_rater_agreement": {
    "quadratic_weighted_kappa": null,
    "unweighted_kappa": null,
    "exact_agreement_pct": null
  },
  "gvhd_approval_reference": "G-03",
  "frozen_at_utc": "<ISO-8601-UTC>",
  "blinding_confirmed": true
}
```
> Khi triển khai STEP 2–5 về sau, pipeline Python **bắt buộc** kiểm tra khớp `annotations_sha256` trước khi tính bất kỳ chỉ số `Precision@K` / `NDCG@K` / `MRR@K` nào (fail-closed nếu file nhãn bị sửa sau đóng băng).

---

## 8. Phiếu Chấm Mù Mẫu Trọn Bộ 76 Cặp `(Role, Task, Widget)` (Sẵn sàng In / Chuyển Chuyên gia sau khi GVHD chốt `G-03`)

> **Lưu ý che mù:** Toàn bộ widget trong mỗi vai trò được sắp xếp theo **thứ tự mã chữ cái tăng dần (`W01..W15`)**, **KHÔNG** hiển thị `RolePriorityOrder`, `IsMandatoryForRole`, hay bất kỳ điểm thuật toán nào. Các ô điểm để trống `[ ]` để chuyên gia chấm độc lập.

### 8.1. Danh mục Mô tả Widget Trung tính (Phát kèm cho chuyên gia)
- **Nhóm `LEADERSHIP` (`6` widget):** `W01` Tổng số sinh viên | `W02` Tỷ lệ hoàn thành học phần | `W03` Xu hướng kết quả học tập | `W04` Thống kê theo khoa/lớp | `W14` Thông báo chung | `W15` Công việc ưu tiên.
- **Nhóm `LECTURER` (`7` widget):** `W05` Tiến độ bài tập | `W06` Tỷ lệ nộp bài | `W07` Phân bố điểm lớp | `W08` Sinh viên có nguy cơ | `W09` Lịch giảng dạy | `W14` Thông báo chung | `W15` Công việc ưu tiên.
- **Nhóm `STUDENT` (`6` widget):** `W10` Điểm học tập cá nhân | `W11` Bài tập sắp đến hạn | `W12` Tiến độ học tập cá nhân | `W13` Lịch học | `W14` Thông báo chung | `W15` Công việc ưu tiên.

### 8.2. Ma trận Phiếu chấm — Vai trò `LEADERSHIP` (`24` cặp)

| Task | Tóm tắt mục tiêu tác vụ (`DEC-03`) | `W01` | `W02` | `W03` | `W04` | `W14` | `W15` |
|---|---|---:|---:|---:|---:|---:|---:|
| `LEA-T1` | Xác định tổng số sinh viên đang quản lý toàn khoa học kỳ `2024-2` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` |
| `LEA-T2` | Xác định tỷ lệ đạt (Pass Rate, %) của toàn khoa học kỳ `2024-2` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` |
| `LEA-T3` | Xác định mã học phần (có SV theo học) có điểm TB hệ 10 thấp nhất | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` |
| `LEA-T4` | So sánh GPA hệ 4.0 giữa các lớp chuyên ngành để tìm lớp cao hơn | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` |

### 8.3. Ma trận Phiếu chấm — Vai trò `LECTURER` (`28` cặp)

| Task | Tóm tắt mục tiêu tác vụ (`DEC-03`) | `W05` | `W06` | `W07` | `W08` | `W09` | `W14` | `W15` |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| `T1` | Xác định mã học phần (có SV) có tỷ lệ nộp/chấm bài thấp nhất | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` |
| `T2` | Xác định mã học phần có điểm trung bình hệ 10 thấp nhất trong lớp phụ trách | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` |
| `T3` | Thống kê số sinh viên diện cảnh báo nguy cơ cao (vắng >20%, điểm <4.0 / GPA <2.0) | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` |
| `T4` | Xác định học phần có bài tập chưa hoàn tất với hạn nộp gần nhất | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` |

### 8.4. Ma trận Phiếu chấm — Vai trò `STUDENT` (`24` cặp)

| Task | Tóm tắt mục tiêu tác vụ (`DEC-03`) | `W10` | `W11` | `W12` | `W13` | `W14` | `W15` |
|---|---|---:|---:|---:|---:|---:|---:|
| `STU-T1` | Xác định mã học phần có điểm tổng kết hệ 10 cao nhất của bản thân | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` |
| `STU-T2` | Xác định mã học phần có bài tập chưa nộp (`PENDING`) với hạn nộp gần nhất | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` |
| `STU-T3` | Xác định điểm trung bình tích lũy hệ 4.0 (GPA 4.0) hiện tại của bản thân | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` |
| `STU-T4` | Tra cứu phòng học của học phần Phát triển ứng dụng Web (`IT004`) trong tuần | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` | `[ ]` |

---

## 9. Tiêu chí Nghiệm thu STEP 1 & Điểm dừng (STOP GATE)

- **STEP 1 hoàn tất phần thiết kế khi:** (1) Giao thức này được người dùng rà soát; (2) GVHD ký chốt mục `G-03` trong `PHASE-4.3-GVHD-DECISION-PACKAGE.md`; (3) Hoàn thành chấm độc lập 76 cặp, tính κ/α đạt ngưỡng $\ge 0.60$ (mục tiêu $\ge 0.70$), hòa giải và đóng băng `relevance_annotations_v1.0.0.csv` + `manifest_v1.0.0.json`.
- **STOP GATE hiện tại:** Chỉ lập tài liệu thiết kế. **Không** sửa `data_cleaner.py`, **không** tạo bảng DB hay migration, **không** chạy script đánh giá khi chưa có phê duyệt riêng.
