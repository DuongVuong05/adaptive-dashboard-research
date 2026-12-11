# PHASE 3.7 – ĐỀ XUẤT PROTOCOL THỰC NGHIỆM CHÍNH THỨC (EXPERIMENT PROTOCOL PROPOSAL)

**Dự án:** AdaptiveDashboardResearch  
**Cơ sở:** Đối chiếu trực tiếp kế hoạch gốc `Ke_hoach_NCKH_Adaptive_Dashboard.md` (Mục II, III, VI) với hiện trạng mã nguồn sau Phase 3.1–3.6.  
**Trạng thái:** **`PROPOSED DESIGN – PENDING GVHD APPROVAL`** *(không tự áp dụng lên hệ thống khi chưa có phê duyệt của GVHD)*.

---

## 1. TÁCH BẠCH 3 LỚP ĐÁNH GIÁ (KHÔNG TRỘN LẪN)

| Lớp đánh giá | ORIGINAL REQUIREMENT | CURRENT IMPLEMENTATION | PROPOSED DESIGN | PENDING GVHD APPROVAL |
|---|---|---|---|---|
| **Lớp 1: Main User Study (`D0 / D1 / D2`)** | So sánh `D0` (Fixed), `D1` (Role-aware), `D2` (Role+Behavior) trên cùng dữ liệu & tác vụ tương đương (RQ1/H1, RQ2/H2). | `DashboardController.OrderWidgetsForMode` tách rõ `D0` (`Widget.Code ASC`, khóa kéo-thả, ẩn `RecommendationCard`), `D1` (`RolePriorityOrder ASC`), `D2` (thích ứng `A3`). `ExperimentModal` hỗ trợ within-subject + 1–N survey. | Giữ thiết kế within-subject 3 điều kiện; hoán đổi thứ tự bằng 3 thứ tự Latin Square (`D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`); bổ sung **Learning Phase** tách biệt trước **Evaluation Phase** của `D2`. | Chốt phương án tác vụ (`4/4/4` vs `4/2/2`) và cỡ mẫu Pilot (5–8 người) / Main (24–36 người). |
| **Lớp 2: Algorithm Ablation (`A0 / A1 / A2 / A3`)** | So sánh `A0` ($R$), `A1` ($R+I$), `A2` ($R+E$), `A3` ($R+I+E$) + `POPULARITY`, `RECENCY_AWARE` (RQ3/H3). | Backend `RecommendationEngineService.cs` đã cài đủ 6 cấu hình qua API; **chưa có** script Python đánh giá offline `NDCG@K`, `Precision@K`, `MRR@K`. | Thực hiện **Offline Evaluation** trên tập tương tác đã tách theo người dùng (*user-level split*), dùng **nhãn relevance độc lập** (không trộn với lớp `D0/D1/D2`). | Phê duyệt quy trình gán nhãn relevance độc lập và tách tín hiệu `LIKE`/`DISLIKE`. |
| **Lớp 3: Explainability (`ShowExplanations ON/OFF`)** | So sánh `D2` không giải thích (`OFF`) vs `D2` có giải thích (`ON`), giữ nguyên thuật toán, dữ liệu, tác vụ, bố cục, quyền (RQ4/H4). | `ExperimentSession.ShowExplanations` → `DashboardContext` → `RecommendationCard.tsx` đã PASS (`BR-02`). | Phân bổ 50% `ON` / 50% `OFF` (*between-subjects* trên nhánh `D2` của Main Study, hoặc *within-subjects* nếu GVHD yêu cầu). | Chốt thiết kế `ON/OFF` (between vs within-subjects) và tách `SatisfactionScore` khỏi `TrustScore`. |

---

## 2. THIẾT KẾ TÁCH LEARNING PHASE KHỎI EVALUATION PHASE CỦA `D2`

### ORIGINAL REQUIREMENT (`Ke_hoach_NCKH_Adaptive_Dashboard.md`, dòng 313)
> *"Với D2, tách **giai đoạn làm quen/thu thập tương tác** khỏi **giai đoạn đánh giá**. Nếu khởi tạo bằng dữ liệu tổng hợp, ghi rõ đó không phải hành vi thực."*

### CURRENT IMPLEMENTATION
- Khi người tham gia mới đăng nhập và vào ngay `D2`, `UserPreferences` đang ở trạng thái cold-start ($I = 0, E = 0.5$), dẫn đến `A3` trả về thứ tự gần giống `D1`. Hiện `ExperimentModal` chưa có bước tách tường minh giữa **Pha thu thập hành vi (Induction/Learning Phase)** và **Pha đánh giá tác vụ (Evaluation Phase)**.

### PROPOSED DESIGN (Quy trình 2 pha rõ ràng cho `D2`)
1. **Pha 2A – Induction / Learning Phase (3–5 phút, KHÔNG tính vào `TaskCompletionTime` đánh giá):**
   - Trước khi bấm bắt đầu các tác vụ chấm điểm của `D2`, người tham gia thực hiện **2–3 thao tác khám phá tự nhiên** trên Dashboard (lọc dữ liệu, bấm `Like`/`Dislike` hoặc ghim widget họ thấy hữu ích cho công việc của vai trò mình) → hệ thống ghi nhận sự kiện thật vào `UserInteractions` / `WidgetFeedbacks` và cập nhật `UserPreferences`.
   - Người tham gia xem thẻ `RecommendationCard` (có hoặc không có giải thích tùy cờ `ShowExplanations`), thực hiện `Preview` và chọn `Accept` hoặc `Reject` (có thể thử `Undo`).
   - Toàn bộ hành vi ở Pha 2A được gắn nhãn tách biệt (không trộn vào kết quả tác vụ đánh giá). Nếu dùng hồ sơ tương tác khởi tạo tổng hợp trong kịch bản demo A/B, bắt buộc ghi chú minh bạch là dữ liệu khởi tạo, không phải hành vi thực của người tham gia.
2. **Pha 2B – Evaluation Phase (Đo lường chính thức `D2`):**
   - Sau khi bố cục `D2` đã thích ứng theo hành vi thật từ Pha 2A, người tham gia bắt đầu đồng hồ và thực hiện đầy đủ bộ tác vụ chính thức (`LEA-T1..T4` / `T1..T4` / `STU-T1..T4`) để ghi nhận `DurationMs`, `IsSuccessful`, `ClickCount` vào `ExperimentResults`, sau đó nộp khảo sát P7.2 cho `EvaluatedCondition = D2`.

### PENDING GVHD APPROVAL
- Xác nhận áp dụng **Induction/Learning Phase 3–5 phút** trước Evaluation Phase của `D2` (và có cần thêm cờ `PhaseStage` trong log hay điều phối theo protocol hướng dẫn).

---

## 3. LIÊN KẾT PHIÊN, `ConditionOrder`, `ConditionSequenceIndex`, TASK & SURVEY

- **CURRENT IMPLEMENTATION:**
  - `ExperimentSessions`: lưu `ParticipantCode`, `RoleId`, `ConditionOrder`, `ExperimentPhase` (`PILOT`/`MAIN`), `ShowExplanations`, `Status` (`IN_PROGRESS`/`COMPLETED`/`ABORTED`).
  - `ExperimentResults`: liên kết `ExperimentSessionId` + `ExperimentTaskId` + `DashboardCondition` (unique), tự động tính `ConditionSequenceIndex` ($1, 2, 3$) từ `ConditionOrder` (`TryResolveConditionSequenceIndex`).
  - `ExperimentSurveyResponses`: liên kết 1–N theo `(ExperimentSessionId, EvaluatedCondition)` (unique), khóa đồng thời bằng `SELECT ... FOR UPDATE`.
- **GAP ĐÃ PHÁT HIỆN:**
  1. `ConditionSequenceIndex` có trong DB & JSON `rawResults`, nhưng **chưa xuất trong header CSV `dataset=results`**.
  2. `ExperimentTasks` chưa có cột `CorrectAnswer` kiểm tra đáp án phía server (`IsSuccessful` hiện do client gửi).
  3. `UserInteractions` hiện lưu `SessionId` của phiên trình duyệt (`DashboardMode`), chưa có khóa ngoại trực tiếp trỏ `ExperimentSessionId` (cần ánh xạ theo `UserId` + khoảng thời gian `[StartedAt, CompletedAt]` + `DashboardMode`).

---

## 4. KIỂM TRA THỐNG KÊ, METRIC & NGUYÊN TẮC RELEVANCE LABELING ĐỘC LẬP

| Nhóm Metric | Khả năng thu thập hiện tại | Nguyên tắc / Yêu cầu bổ sung |
|---|---|---|
| **Task Completion Time (`DurationMs`), Click/Filter Count (`ClickCount`)** | **Sẵn sàng** (`ExperimentResults` + M10 CSV `results`). | Giữ nguyên; kiểm tra outlier và chuẩn hóa theo vai trò. |
| **Task Success Rate (`IsSuccessful`)** | **PARTIAL** (cột có sẵn nhưng chưa có server-side `CorrectAnswer`). | Cần cơ chế xác thực đáp án khách quan (ô nhập/chọn đáp án đối chiếu `CorrectAnswer` hoặc phiếu chấm chuẩn hóa) trước khi dùng kết luận H1/H2. |
| **SUS, Raw NASA-TLX, TrustScore** | **Sẵn sàng** (`ExperimentSurveyResponses` + M10 CSV `surveys`, 1–N theo `D0/D1/D2`). | Không dùng `TrustScore` thay thế cho `SatisfactionScore`. |
| **SatisfactionScore** | **GAP** (`ExperimentsController.cs:908` gán trùng `TrustScore`). | Chờ GVHD duyệt `DEC-01` (bỏ gán trùng hoặc thêm câu hỏi riêng). |
| **Acceptance Rate** | **Sẵn sàng dữ liệu** (`Recommendations.Status` + `RecommendationFeedbacks`). | Cần tính tách riêng cho `D2 (ON)` và `D2 (OFF)` trong script phân tích. |
| **NDCG@K, Precision@K, MRR@K ($K=3,5$)** | **CHƯA CÓ SCRIPT PYTHON (`NOT VERIFIED`).** | **Bắt buộc xây dựng nhãn relevance độc lập** (không dùng ranking score làm ground truth) theo 1 trong 2 nguồn (hoặc kết hợp): (1) *Task-derived relevance*: widget mục tiêu bắt buộc của tác vụ thực nghiệm (`TargetWidgetId`) + widget người dùng thực sự dùng để giải đúng tác vụ; (2) *Expert/User hold-out relevance*: đánh giá mức độ hữu ích 0–2 do chuyên gia/người dùng chấm độc lập hoặc tập tương tác hold-out theo thời gian (*user-level split*). |
| **Vấn đề `LIKE`/`DISLIKE` trong Ablation `A0–A3`** | **GAP phát hiện ở `InteractionsController.cs:673-674`.** | Khi chạy đánh giá offline `A1` ($R+I$) vs `A2` ($R+E$) vs `A3` ($R+I+E$), bắt buộc loại bỏ `LIKE`/`DISLIKE` khỏi thành phần $I$ (chỉ tính $I$ từ `VIEW`, `CLICK`, `FILTER`, `SEARCH`, `PIN`, `HIDE`, `MOVE`, `RESIZE`) và chỉ tính $E$ từ `WidgetFeedbacks`. |

- **Kiểm định thống kê (theo Kế hoạch gốc Mục VI.5):**
  - Không giả định các tác vụ lặp của cùng một người là quan sát độc lập hoàn toàn.
  - Dùng **Friedman test + Wilcoxon signed-rank post-hoc** (có hiệu chỉnh Holm-Bonferroni) hoặc **Linear Mixed-Effects Model** (với random intercept theo `ParticipantCode` và fixed effects `Condition`, `ConditionSequenceIndex`, `RoleCode`), kèm **khoảng tin cậy 95%** và **effect size**.
  - Tuyệt đối không dùng dữ liệu demo/test hay dữ liệu Pilot để kết luận giả thuyết Main Study.
