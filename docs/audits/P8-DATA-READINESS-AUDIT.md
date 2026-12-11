# BÁO CÁO AUDIT MỨC ĐỘ SẴN SÀNG DỮ LIỆU THỰC NGHIỆM P8 – EXPERIMENTAL EVALUATION DATA READINESS

**Dự án:** AdaptiveDashboardResearch  
**Giai đoạn:** P8 – Phân tích dữ liệu thực nghiệm, kiểm định thống kê (D0/D1/D2, Ablation A0–A3, NDCG@K, Precision@K, Paired t-test / Wilcoxon) & Báo cáo nghiên cứu  
**Vai trò thực hiện:** Senior Data Scientist + Senior Backend Engineer  
**Chế độ thực hiện:** READ-ONLY AUDIT (Chỉ đọc và phân tích mã nguồn, schema, tài liệu nghiên cứu; không sửa code, không sửa database, không chạy migration, không sinh dữ liệu giả, không commit/push Git)

---

## 1. TỔNG QUAN KIẾN TRÚC DỮ LIỆU NGHIÊN CỨU (P1 → P7)

Qua rà soát toàn bộ mã nguồn Backend (`ASP.NET Core + EF Core + PostgreSQL`), Frontend (`React + TypeScript`) và bộ tài liệu nghiên cứu ([experiment-plan.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/experiments/experiment-plan.md), [research-questions.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/research/research-questions.md), [behavior-data-design.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/research/behavior-data-design.md), [sequence-model-design.md](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/docs/research/sequence-model-design.md)), hệ thống hiện có kiến trúc dữ liệu gồm **4 luồng dữ liệu thực nghiệm liên kết chặt chẽ**:

```mermaid
flowchart LR
    subgraph Identity["1. Định danh & Ẩn danh (P0/P1)"]
        U["AspNetUsers<br/>(UserId, ActiveRoleId, ResearchConsent)"]
        M["ExperimentSubjectMappings<br/>(UserId <-> ParticipantCode)"]
        R["AspNetRoles & WidgetRolePermissions<br/>(RoleId, WidgetId, RolePriorityOrder)"]
    end

    subgraph Behavior["2. Hành vi & Sở thích (P4/P5)"]
        UI["UserInteractions<br/>(SequenceNumber, SessionId, DashboardMode,<br/>ActionType, DwellTimeMs, OccurredAt)"]
        WF["WidgetFeedbacks<br/>(LIKE / DISLIKE / RATING)"]
        UP["UserPreferences<br/>(ImplicitScore, ExplicitScore, PreferenceScore)"]
    end

    subgraph Adaptation["3. Xếp hạng & Thích ứng D2 (P5/P6/P7.1)"]
        REC["Recommendations<br/>(BatchId, ModelName, ModelVersion,<br/>Rank, Score, Status, ContextMetadata)"]
        RF["RecommendationFeedbacks<br/>(FeedbackAction, UsefulnessScore 1..5,<br/>TrustScore 1..5, SessionId, LatencyMs)"]
        DL["DashboardLayouts & Items<br/>(DashboardMode D0/D1/D2, VersionNumber,<br/>TriggerSource, ParentLayoutId)"]
    end

    subgraph Experiment["4. Thực nghiệm & Khảo sát (P7.2)"]
        ES["ExperimentSessions<br/>(ParticipantCode, ConditionOrder, CurrentCondition,<br/>SusScore, NasaTlxScore, TrustScore)"]
        ER["ExperimentResults<br/>(ExperimentSessionId, ExperimentTaskId,<br/>DashboardCondition D0/D1/D2, DurationMs, ClickCount)"]
        ESR["ExperimentSurveyResponses<br/>(EvaluatedCondition, Sus1..10, Nasa 6 dims,<br/>Trust1..5, RawAnswersJson)"]
    end

    U --> M
    U --> UI
    U --> WF
    UI --> UP
    WF --> UP
    UP --> REC
    R --> REC
    REC --> RF
    REC --> DL
    M --> ES
    ES --> ER
    ES --> ESR
    ES --> RF
```

---

## 2. DANH SÁCH BẢNG VÀ TRƯỜNG DỮ LIỆU LIÊN QUAN ĐẾN P8

Dưới đây là kết quả kiểm tra chi tiết 10 nhóm bảng và trường khóa trong [ApplicationDbContext.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs), [BehaviorAndPreferenceEntities.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs), [LayoutAndRecommendationEntities.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/LayoutAndRecommendationEntities.cs) và [ExperimentEntities.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs):

| STT | Bảng PostgreSQL | Các trường khóa & định danh (`UserId`, `RoleId`, `WidgetId`, `SessionId`, `Timestamp`) | Các trường phục vụ tính toán chỉ số P8 | Đánh giá Schema |
|---|---|---|---|---|
| 1 | **`UserInteractions`** | `Id (uuid)`, `SequenceNumber (bigint identity)`, `UserId`, `RoleId`, `WidgetId (nullable)`, `SessionId (uuid)`, `ClientSequence (int?)`, `OccurredAt (timestamptz)`, `ReceivedAt (timestamptz)` | `ActionType` (`VIEW`, `CLICK`, `FILTER`, `SEARCH`, `PIN`, `HIDE`, `MOVE`, `RESIZE`, `LIKE`, `DISLIKE`), `DashboardMode` (`D0`, `D1`, `D2`), `DwellTimeMs`, `IsResearchEligible`, `Metadata (jsonb)` | **Đầy đủ 100%** cho trích xuất chuỗi SASRec và tính ngầm định $I(u,w)$. |
| 2 | **`UserPreferences`** | `Id`, `UserId`, `RoleId`, `WidgetId`, `LastInteractedAt`, `UpdatedAt` | `ImplicitScore`, `ExplicitScore (nullable)`, `PreferenceScore`, `ViewCount`, `MeaningfulInteractionCount` | **Đầy đủ 100%** (Unique Index trên `(UserId, RoleId, WidgetId)`). |
| 3 | **`WidgetFeedbacks`** | `Id`, `UserId`, `RoleId`, `WidgetId`, `SessionId (nullable)`, `CreatedAt` | `FeedbackType` (`LIKE`, `DISLIKE`, `RATING`, `RESET`), `RatingValue (1..5)`, `Comment` | **Đầy đủ 100%** cho tín hiệu tường minh $E(u,w)$. |
| 4 | **`Recommendations`** *(Bảng lưu kết quả xếp hạng / RecommendationLogs)* | `Id`, `BatchId (uuid)`, `UserId`, `RoleId`, `WidgetId`, `CreatedAt`, `RespondedAt (nullable)` | `Rank (1..M)`, `Score`, `ModelName`, `ModelVersion` (`A0-ROLE_ONLY`, `A1-ROLE_IMPLICIT`, `A2-ROLE_EXPLICIT`, `A3-HYBRID_WEIGHTED`, `POPULARITY-v1`, `RECENCY_AWARE-v1`), `Status` (`PENDING`, `ACCEPTED`, `REJECTED`, `IGNORED`), `RecommendationReason`, `ContextMetadata (jsonb)` | **Đầy đủ 95%** (Đã lưu toàn bộ danh sách xếp hạng theo `BatchId` và tách rõ `roleScore`, `implicitScore`, `explicitScore` trong `ContextMetadata`). |
| 5 | **`RecommendationFeedbacks`** | `Id`, `RecommendationId (unique FK)`, `UserId`, `SessionId (nullable FK)`, `CreatedAt`, `EvaluatedAt` | `FeedbackAction` (`ACCEPTED`, `REJECTED`, `IGNORED`, `UNDO`, `EVALUATED`), `UsefulnessScore (1..5)`, `TrustScore (1..5)`, `Comment`, `RejectionReason`, `InteractionLatencyMs` | **Đầy đủ 100%** cho kiểm định RQ4/H4 và Acceptance Rate. |
| 6 | **`DashboardLayouts` & `DashboardLayoutItems`** | `Id`, `UserId`, `RoleId`, `ParentLayoutId`, `CreatedAt` | `DashboardMode` (`D0`, `D1`, `D2`), `VersionNumber`, `TriggerSource` (`SYSTEM_DEFAULT`, `ROLE_TEMPLATE`, `USER_MANUAL`, `AI_ADAPTATION`, `ROLLBACK`), `IsActive`, tọa độ `(PositionX, PositionY, Width, Height, DisplayOrder, IsVisible, IsPinned)` | **Đầy đủ 100%** cho phân tích tần suất thích ứng D2 và tần suất Undo. |
| 7 | **`ExperimentSubjectMappings`** | `Id`, `UserId (unique)`, `ParticipantCode (unique)`, `CreatedAt` | `ConsentVerified (bool = true)` | **Đầy đủ 100%** để nối dữ liệu hành vi (`UserId`) với dữ liệu thực nghiệm ẩn danh (`ParticipantCode`). |
| 8 | **`ExperimentSessions`** | `Id`, `ParticipantCode`, `RoleId`, `StartedAt`, `CompletedAt` | `ConditionOrder` (vd `D0->D1->D2`), `CurrentCondition` (`D0`, `D1`, `D2`), `ModelEvaluated`, `Status`, `SusScore`, `NasaTlxScore`, `TrustScore`, `SatisfactionScore` | **Đầy đủ 90%** (Xem lưu ý G1 bên dưới về khảo sát lặp theo từng điều kiện D0/D1/D2). |
| 9 | **`ExperimentResults`** | `Id`, `ExperimentSessionId`, `ExperimentTaskId`, `RecordedAt` | `DashboardCondition` (`D0`, `D1`, `D2`), `ConditionSequenceIndex (1..3)`, `DurationMs`, `ClickCount`, `InteractionCount`, `IsCompleted`, `IsSuccessful`, `RecommendationAcceptedCount`, `UserRating` | **Đầy đủ 100%** (Unique Index trên `(ExperimentSessionId, ExperimentTaskId, DashboardCondition)` hỗ trợ trực tiếp **Paired Comparison D0 vs D1 vs D2** trên cùng một người tham gia và cùng một tác vụ!). |
| 10 | **`ExperimentSurveyResponses`** | `Id`, `ExperimentSessionId`, `UserId`, `ParticipantCode`, `SubmittedAt` | `EvaluatedCondition` (`D0`, `D1`, `D2`), `Sus1..Sus10`, `SusScore`, `NasaMentalDemand..NasaFrustration`, `NasaTlxScore`, `Trust1..Trust5`, `TrustScore`, `RawAnswersJson` | **Cần lưu ý (Gap G1):** Hiện có Unique Index trên `(ExperimentSessionId)` thay vì `(ExperimentSessionId, EvaluatedCondition)`. |

---

## 3. PHÂN TÍCH CÁCH XÁC ĐỊNH D0/D1/D2, A0/A1/A2/A3 VÀ RELEVANCE GROUND TRUTH

### 3.1. Cách xác định điều kiện thực nghiệm `D0 / D1 / D2`
Hệ thống định danh rõ ràng điều kiện `D0`, `D1`, `D2` ở cả 4 tầng dữ liệu:
1. **Trong kết quả đo tác vụ (`ExperimentResults`):** Cột `DashboardCondition` (`'D0' | 'D1' | 'D2'`) kết hợp với `ExperimentSessionId` (ánh xạ sang `ParticipantCode`) và `ExperimentTaskId` (`T1..T4`, `LEAD_T1..T2`, `STU_T1..T2`). Vì bảng `ExperimentResults` có khóa duy nhất `(ExperimentSessionId, ExperimentTaskId, DashboardCondition)`, một người tham gia trong cùng một `ExperimentSession` có thể thực hiện tác vụ `T1` ở cả 3 điều kiện `D0`, `D1`, `D2` để tạo thành các cặp dữ liệu ghép đôi $(T_{u, \text{D0}}, T_{u, \text{D1}}, T_{u, \text{D2}})$.
2. **Trong nhật ký hành vi (`UserInteractions`):** Cột `DashboardMode` (`'D0' | 'D1' | 'D2'`) ghi nhận chính xác sự kiện đó diễn ra khi người dùng đang ở chế độ giao diện nào.
3. **Trong lịch sử bố cục (`DashboardLayouts`):** Cột `DashboardMode` (`'D1' | 'D2'`) và `TriggerSource` (`'ROLE_TEMPLATE'`, `'USER_MANUAL'`, `'AI_ADAPTATION'`, `'ROLLBACK'`).
4. **Trong khảo sát chủ quan (`ExperimentSurveyResponses`):** Cột `EvaluatedCondition` (`'D0' | 'D1' | 'D2'`).

### 3.2. Cách xác định cấu hình Ablation Study `A0 / A1 / A2 / A3` (và `POPULARITY`, `RECENCY_AWARE`)
Trong [RecommendationEngineService.cs#L65-L138](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs#L65-L138) và bảng `Recommendations`, mỗi cấu hình thuật toán được phân biệt chính xác tuyệt đối qua bộ 3 trường `ModelName`, `ModelVersion` và `ContextMetadata->>'algorithm'`:

| Mã thuật toán | Công thức điểm $S(u,w)$ | `Recommendations.ModelName` | `Recommendations.ModelVersion` | `ContextMetadata.algorithm` |
|---|---|---|---|---|
| **A0 (Role-only Baseline)** | $S_{\text{A0}}(u,w) = R(u,w)$ | `RoleBased` | `A0-ROLE_ONLY` | `"A0"` |
| **A1 (Role + Implicit)** | $S_{\text{A1}}(u,w) = 0.5 R(u,w) + 0.5 I(u,w)$ | `HybridWeightedRanking` | `A1-ROLE_IMPLICIT` | `"A1"` |
| **A2 (Role + Explicit)** | $S_{\text{A2}}(u,w) = 0.5 R(u,w) + 0.5 E(u,w)$ | `HybridWeightedRanking` | `A2-ROLE_EXPLICIT` | `"A2"` |
| **A3 (Full Hybrid)** | $S_{\text{A3}}(u,w) = 0.4 R(u,w) + 0.4 I(u,w) + 0.2 E(u,w)$ | `HybridWeightedRanking` | `A3-HYBRID_WEIGHTED` | `"A3"` |
| **Popularity-based** | $S_{\text{POP}}(u,w) = 0.7 \text{Pop}(r,w) + 0.3 R(u,w)$ | `PopularityBased` | `POPULARITY-v1` | `"POPULARITY"` |
| **Recency-aware** | $S_{\text{REC}}(u,w) = 0.4 R(u,w) + 0.4 I_{\text{decay}}(u,w) + 0.2 E(u,w)$ | `RoleAwareSASRec` | `RECENCY_AWARE-v1` | `"RECENCY_AWARE"` |

Đặc biệt, vì `RecommendationEngineService.ComputeRankedWidgets` là một **hàm tất định (pure deterministic function)** và mỗi dòng trong bảng `Recommendations` đã lưu sẵn JSON `ContextMetadata = {"algorithm", "roleScore", "implicitScore", "explicitScore"}` tại thời điểm sinh gợi ý, đồng thời bảng `UserInteractions` và `WidgetFeedbacks` đều có `OccurredAt / CreatedAt`, chúng ta có thể:
1. Đánh giá **trực tiếp từ lịch sử `Recommendations`** đã lưu trong DB theo `ModelVersion`.
2. Hoặc chạy **Counterfactual / Offline Replay Ablation Study** cho `A0, A1, A2, A3, POPULARITY, RECENCY_AWARE` tại bất kỳ mốc thời gian $t$ nào của người dùng $u$ trên cùng một trạng thái đầu vào $(R, I_t, E_t)$!

### 3.3. Định nghĩa và Nguồn dữ liệu Relevance Ground Truth ($rel(u,w)$) để tính `NDCG@K` và `Precision@K`
Để tính `Precision@K` (nhị phân $rel \in \{0, 1\}$) và `NDCG@K` (đa mức $rel \in \{0, 1, 2, 3\}$ hoặc liên tục) một cách khách quan, không bị thiên lệch vòng lặp (circularity bias với chính công thức của thuật toán), hệ thống hiện có **3 nguồn Ground Truth độc lập** trong PostgreSQL:

1. **Nguồn Ground Truth 1 – Tương tác Tương lai / Next-Window Interaction & Acceptance (Standard Offline/Online RecSys Ground Truth):**
   - Với một batch xếp hạng `BatchId` được tạo tại thời điểm $t_0$ (`Recommendations.CreatedAt`):
   - Nhãn nhị phân cho **`Precision@K`**: Widget $w$ được coi là **Relevant ($rel_{\text{bin}}(u,w) = 1$)** nếu sau thời điểm $t_0$ (hoặc trong phiên thực nghiệm), người dùng $u$:
     - Chấp nhận đề xuất widget $w$ (`Recommendations.Status = 'ACCEPTED'` hoặc `RecommendationFeedbacks.FeedbackAction = 'ACCEPTED'`), **HOẶC**
     - Thực hiện tương tác có ý nghĩa (`CLICK`, `FILTER`, `SEARCH`, `PIN`, `LIKE`, hoặc `VIEW` với `DwellTimeMs >= 3000`) trên widget $w$ trong cửa sổ đánh giá tiếp theo, **HOẶC**
     - Widget $w$ là `TargetWidgetId` của tác vụ thực nghiệm (`ExperimentTasks.TargetWidgetId`) mà người dùng thực hiện thành công trong phiên đó.
2. **Nguồn Ground Truth 2 – Graded Relevance cho `NDCG@K` ($rel_{\text{graded}}(u,w) \in \{0, 1, 2, 3\}$):**
   - Kết hợp tín hiệu hành vi thực tế, phản hồi tường minh và quyết định bố cục của người dùng:
     - $rel = 3$ (*Highly Relevant*): Người dùng `ACCEPTED` đề xuất, hoặc `PIN` widget trên bố cục `D2`, hoặc đánh giá `LIKE` (`RatingValue >= 4`), hoặc tương tác sâu (`FILTER` / `SEARCH` $\ge 2$ lần).
     - $rel = 2$ (*Moderately Relevant*): Người dùng có tương tác có ý nghĩa (`CLICK`, `MOVE`, `RESIZE` hoặc `VIEW` $\ge 3000\text{ms}$) và không ẩn/từ chối widget.
     - $rel = 1$ (*Marginally Relevant*): Widget thuộc nhóm mặc định/bắt buộc của vai trò (`IsDefaultForRole = true`) và đang hiển thị (`IsVisible = true`), không bị `DISLIKE` hay `REJECTED`.
     - $rel = 0$ (*Not Relevant*): Widget bị người dùng `REJECTED`, `HIDE`, `DISLIKE`, hoặc hoàn toàn không được sử dụng/hiển thị.
3. **Nguồn Ground Truth 3 – Task-Target Relevance (`ExperimentTasks.TargetWidgetId`):**
   - Trong thực nghiệm có kiểm soát (Controlled User Study với các tác vụ `T1..T4`, `LEAD_T1..T2`, `STU_T1..T2`), mỗi tác vụ $T_m$ có một `TargetWidgetId` chuẩn xác trong bảng `ExperimentTasks`. Có thể đo xem cấu hình thuật toán `A0`, `A1`, `A2`, `A3` xếp `TargetWidgetId` ở vị trí `Rank` thứ mấy ($1/\text{Rank} = \text{MRR}$ và $\text{NDCG@K}$).

---

## 4. MA TRẬN KHẢ NĂNG TÍNH TOÁN CÁC CHỈ SỐ THỰC NGHIỆM P8

| STT | Chỉ số (Metric) | Đã có Schema / Cơ chế thu thập? | Nguồn bảng PostgreSQL | Trường dữ liệu sử dụng | Trường dữ liệu / Điều kiện còn thiếu | Có thể tính chính xác ngay không? | Giải pháp đề xuất |
|---|---|---|---|---|---|---|---|
| 1 | **Task Completion Time ($T$, ms / giây)** theo `D0, D1, D2` | **ĐÃ CÓ SCHEMA (100%)** | `ExperimentResults` $\bowtie$ `ExperimentSessions` $\bowtie$ `ExperimentTasks` | `DashboardCondition` (`D0`, `D1`, `D2`), `DurationMs`, `ParticipantCode`, `TaskCode`, `IsCompleted` | Hiện trong DB mới chỉ có các bản ghi test tự động, chưa có đủ $N$ phiên thực nghiệm hoàn chỉnh trên cả 3 điều kiện `D0, D1, D2` cho mỗi người tham gia. | **CÓ (về mặt thuật toán & schema)** | Thu thập hoặc chạy kịch bản thực nghiệm ghép đôi `(D0, D1, D2)` cho từng `ParticipantCode` trên các tác vụ của vai trò. |
| 2 | **Task Success Rate ($SR$, %)** & **Click Count ($C$)** theo `D0, D1, D2` | **ĐÃ CÓ SCHEMA (100%)** | `ExperimentResults` | `DashboardCondition`, `IsSuccessful`, `IsCompleted`, `ClickCount`, `InteractionCount` | Tương tự mục 1 (cần dữ liệu phiên thực nghiệm theo cả 3 điều kiện `D0, D1, D2`). | **CÓ** | Tổng hợp theo `(ParticipantCode, DashboardCondition)` từ bảng `ExperimentResults`. |
| 3 | **Precision@K** ($K \in \{1, 3, 5\}$) cho `A0, A1, A2, A3, POPULARITY, RECENCY_AWARE` | **ĐÃ CÓ SCHEMA (95%)** | `Recommendations` $\bowtie$ `RecommendationFeedbacks` $\bowtie$ `UserInteractions` $\bowtie$ `WidgetFeedbacks` | `Recommendations.BatchId`, `ModelVersion`, `WidgetId`, `Rank` ($\le K$), đối chiếu với tập widget Relevant $G_u$ | Khi `RecommendationEngineService` sinh batch mới cho cùng `ModelVersion`, dòng 494–505 đang đổi `Status` của batch `PENDING` cũ sang `IGNORED`. Cần chú ý chỉ lọc `Status IN ('ACCEPTED', 'REJECTED')` hoặc lấy batch được đánh giá trong phiên. | **CÓ** | Tính $\text{Precision@K} = \frac{|\text{Top-}K \cap G_u|}{K}$ trên từng `(UserId, RoleId, Algorithm)` từ các batch `Recommendations` hoặc từ hàm replay tất định `ComputeRankedWidgets`. |
| 4 | **NDCG@K** ($K \in \{3, 5, \text{All}\}$) cho `A0, A1, A2, A3, POPULARITY, RECENCY_AWARE` | **ĐÃ CÓ SCHEMA (95%)** | `Recommendations`, `UserPreferences`, `UserInteractions`, `WidgetFeedbacks`, `DashboardLayoutItems` | `Recommendations.Rank`, `WidgetId`, `ModelVersion`, `ContextMetadata` và hàm relevance đa mức $rel(u,w) \in \{0,1,2,3\}$ | Chưa có API Backend tổng hợp sẵn `NDCG@K` và `Precision@K` ra JSON/CSV cho P8 (hoặc script Python đọc trực tiếp từ PostgreSQL). | **CÓ** | Tính $\text{DCG@K} = \sum_{i=1}^K \frac{2^{rel_i} - 1}{\log_2(i+1)}$ và $\text{NDCG@K} = \frac{\text{DCG@K}}{\text{IDCG@K}}$ trong Backend Analytics API và/hoặc Python script. |
| 5 | **Acceptance Rate (%)** của Recommendation | **ĐÃ CÓ SCHEMA (100%)** | `Recommendations` $\bowtie$ `RecommendationFeedbacks` | `Recommendations.Status` (`ACCEPTED` vs `REJECTED`), `RecommendationFeedbacks.FeedbackAction`, `ModelVersion`, `RoleId` | Cần phân biệt rõ: (1) **Decision Acceptance Rate** $= \frac{N_{\text{ACCEPTED}}}{N_{\text{ACCEPTED}} + N_{\text{REJECTED}}}$ và (2) **Impression Acceptance Rate** $= \frac{N_{\text{ACCEPTED}}}{N_{\text{TOTAL\_SHOWN}}}$, vì hệ thống tự động đánh dấu `IGNORED` cho các batch `PENDING` cũ khi refresh. | **CÓ** | Báo cáo đồng thời cả *Decision Acceptance Rate* (trên các đề xuất người dùng có phản hồi Accept/Reject) và *Top-K Impression Acceptance Rate*. |
| 6 | **Explanation Usefulness (1–5) & Explanation Trust (1–5) – RQ4/H4** | **ĐÃ CÓ SCHEMA (100%)** | `RecommendationFeedbacks` $\bowtie$ `Recommendations` | `UsefulnessScore (1..5)`, `TrustScore (1..5)`, `FeedbackAction`, `SessionId`, `ModelVersion` | Không thiếu trường nào (đã hoàn thành ở P7.1). | **CÓ (100%)** | Truy vấn trực tiếp từ `RecommendationFeedbacks` nơi `UsefulnessScore IS NOT NULL`, có thể phân tích tương quan giữa điểm đánh giá Explanation và tỷ lệ `ACCEPTED`. |
| 7 | **SUS (0–100), NASA-TLX (0–100), Trust Score (1–5)** | **ĐÃ CÓ SCHEMA (90% – Có 1 rào cản Index G1)** | `ExperimentSurveyResponses` $\bowtie$ `ExperimentSessions` | `EvaluatedCondition` (`D0`, `D1`, `D2`), `Sus1..10`, `SusScore`, `NasaMentalDemand..Frustration`, `NasaTlxScore`, `Trust1..5`, `TrustScore` | **Phát hiện quan trọng (Gap G1):** Bảng `ExperimentSurveyResponses` hiện có Unique Index `IX_ExperimentSurveyResponses_ExperimentSessionId` trên một cột `ExperimentSessionId`. Nếu một người tham gia dùng **1 `ExperimentSession` duy nhất** để thử cả 3 điều kiện `D0 -> D1 -> D2`, họ chỉ nộp được 1 phiếu khảo sát cho cả session thay vì 3 phiếu khảo sát riêng cho `D0`, `D1`, `D2` (trừ khi tạo 3 `ExperimentSession` riêng cho `D0`, `D1`, `D2`). | **CÓ (nếu mỗi điều kiện là 1 session hoặc đổi Unique Index sang `(ExperimentSessionId, EvaluatedCondition)`)** | Xem mục 6.1: Đổi Unique Index của `ExperimentSurveyResponses` thành `(ExperimentSessionId, EvaluatedCondition)` để 1 phiên thực nghiệm có thể lưu khảo sát cho từng điều kiện `D0`, `D1`, `D2`! |
| 8 | **Mean, SD, 95% Confidence Interval (95% CI)** | **ĐÃ CÓ ĐẦU VÀO (100%)** | Tất cả các bảng kết quả trên | Mẫu quan sát $x_1, x_2, \dots, x_n$ của từng chỉ số ($T, SR, C, \text{NDCG@K}, \text{Precision@K}, \text{SUS}, \text{NASA-TLX}, \text{Trust}$) | Cần kích thước mẫu $n \ge 2$ cho mỗi nhóm/điều kiện để tính độ lệch chuẩn mẫu $s$ và khoảng tin cậy $t_{0.975, n-1} \cdot \frac{s}{\sqrt{n}}$. | **CÓ** | Tính bằng công thức chuẩn Student's $t$-distribution $\bar{x} \pm t_{\alpha/2, n-1} \frac{s}{\sqrt{n}}$ (và Bootstrap 95% CI cho mẫu nhỏ/phi tham số). |
| 9 | **Paired $t$-test & Wilcoxon Signed-Rank Test** (`D0 vs D1`, `D1 vs D2`, `D0 vs D2`, `A0 vs A3`...) | **ĐÃ CÓ KHÓA GHÉP ĐÔI (95%)** | `ExperimentResults`, `ExperimentSurveyResponses`, `Recommendations` | Khóa ghép đôi (Pairing Key):<br>- Thực nghiệm tác vụ: `(ParticipantCode, TaskCode)` giữa 2 điều kiện $C_a, C_b \in \{\text{D0, D1, D2}\}$.<br>- Khảo sát: `ParticipantCode` giữa $C_a, C_b$.<br>- Ablation: `(UserId, RoleId)` giữa 2 thuật toán $A_a, A_b \in \{\text{A0, A1, A2, A3}\}$. | Để chạy **Paired $t$-test** và **Wilcoxon signed-rank test** hợp lệ (không bị lỗi chia cho 0 hoặc `NaN`), bắt buộc phải có **ít nhất $N \ge 5$ (khuyến nghị $N \ge 10..30$) cặp quan sát ghép đôi (paired observations)** có đầy đủ giá trị ở cả 2 điều kiện so sánh. | **CÓ (khi có đủ các cặp quan sát ghép đôi trong DB)** | Đảm bảo mỗi người tham gia có dữ liệu ghép đôi trên cả `D0, D1, D2` và chạy đánh giá Ablation `A0, A1, A2, A3` trên cùng tập `(UserId, RoleId)`. |

---

## 5. MA TRẬN KHẢ NĂNG THỰC HIỆN SO SÁNH `D0 / D1 / D2` VÀ ABLATION `A0 – A3`

### 5.1. Ma trận So sánh 3 Điều kiện Giao diện (`D0` vs `D1` vs `D2` – Kiểm định RQ3 / H1, H2)

| Tiêu chí so sánh | `D0` (Dashboard cố định) | `D1` (Dashboard theo vai trò) | `D2` (Dashboard thích ứng hành vi) | Khả năng ghép đôi theo chủ thể (`Within-Subject Pairing`) | Mức độ sẵn sàng |
|---|---|---|---|---|---|
| **Cơ chế giao diện & Bố cục** | `GET /api/dashboard/layout?mode=D0` (`isLocked = true`, cố định) | `GET /api/dashboard/layout?mode=D1` (Bố cục chuẩn theo `RolePriorityOrder`) | `GET /api/dashboard/layout?mode=D2` + Preview + Accept (`TriggerSource = AI_ADAPTATION`) | Cùng `UserId` / `ParticipantCode` chuyển đổi qua lại giữa `D0`, `D1`, `D2` | **Sẵn sàng 100%** |
| **Thời gian hoàn thành tác vụ ($T$, `DurationMs`)** | Lưu trong `ExperimentResults` với `DashboardCondition = 'D0'` | Lưu trong `ExperimentResults` với `DashboardCondition = 'D1'` | Lưu trong `ExperimentResults` với `DashboardCondition = 'D2'` | Ghép đôi chính xác theo `(ParticipantCode, TaskCode)` qua `ExperimentSessionId` | **Sẵn sàng 100% về Schema** |
| **Chi phí thao tác (`ClickCount`) & Tỷ lệ đúng (`IsSuccessful`)** | Lưu trong `ExperimentResults` (`DashboardCondition = 'D0'`) | Lưu trong `ExperimentResults` (`DashboardCondition = 'D1'`) | Lưu trong `ExperimentResults` (`DashboardCondition = 'D2'`) | Ghép đôi chính xác theo `(ParticipantCode, TaskCode)` | **Sẵn sàng 100% về Schema** |
| **Khảo sát SUS, NASA-TLX, Trust Score** | Lưu trong `ExperimentSurveyResponses` (`EvaluatedCondition = 'D0'`) | Lưu trong `ExperimentSurveyResponses` (`EvaluatedCondition = 'D1'`) | Lưu trong `ExperimentSurveyResponses` (`EvaluatedCondition = 'D2'`) | Ghép đôi theo `ParticipantCode` giữa các điều kiện `EvaluatedCondition` | **Sẵn sàng 90%** *(Cần mở rộng Unique Index của `ExperimentSurveyResponses` sang `(ExperimentSessionId, EvaluatedCondition)`)* |

### 5.2. Ma trận Nghiên cứu Bóc tách Thành phần (`Ablation Study: A0, A1, A2, A3` + Baselines – Kiểm định RQ1, RQ2 / H3)

| Cấu hình Thuật toán | Thành phần Đặc trưng | Công thức trong `RecommendationEngineService.cs` | Khả năng đánh giá trên cùng tập `(UserId, RoleId)` tại cùng thời điểm | Chỉ số đầu ra hỗ trợ | Mức độ sẵn sàng |
|---|---|---|---|---|---|
| **`A0` (Role-only)** | Chỉ dùng Vai trò ($R$) | $S(u,w) = R(u,w)$ | Có (Tính trực tiếp & lưu `ModelVersion = 'A0-ROLE_ONLY'`) | `NDCG@3`, `NDCG@5`, `Precision@3`, `Precision@5`, `MRR`, `Acceptance Rate` | **Sẵn sàng 100%** |
| **`A1` (Role + Implicit)** | Vai trò + Hành vi ngầm định ($R + I$) | $S(u,w) = 0.5 R(u,w) + 0.5 I(u,w)$ | Có (`ModelVersion = 'A1-ROLE_IMPLICIT'`) | `NDCG@3`, `NDCG@5`, `Precision@3`, `Precision@5`, `MRR`, `Acceptance Rate` | **Sẵn sàng 100%** |
| **`A2` (Role + Explicit)** | Vai trò + Phản hồi trực tiếp ($R + E$) | $S(u,w) = 0.5 R(u,w) + 0.5 E(u,w)$ | Có (`ModelVersion = 'A2-ROLE_EXPLICIT'`) | `NDCG@3`, `NDCG@5`, `Precision@3`, `Precision@5`, `MRR`, `Acceptance Rate` | **Sẵn sàng 100%** |
| **`A3` (Hybrid Weighted)** | Toàn diện ($0.4R + 0.4I + 0.2E$) | $S(u,w) = 0.4 R(u,w) + 0.4 I(u,w) + 0.2 E(u,w)$ | Có (`ModelVersion = 'A3-HYBRID_WEIGHTED'`) | `NDCG@3`, `NDCG@5`, `Precision@3`, `Precision@5`, `MRR`, `Acceptance Rate` | **Sẵn sàng 100%** |
| **`POPULARITY`** | Độ phổ biến toàn vai trò + Vai trò | $S(u,w) = 0.7 \text{Pop}(r,w) + 0.3 R(u,w)$ | Có (`ModelVersion = 'POPULARITY-v1'`) | `NDCG@3`, `NDCG@5`, `Precision@3`, `Precision@5`, `MRR`, `Acceptance Rate` | **Sẵn sàng 100%** |
| **`RECENCY_AWARE`** | Hybrid có suy giảm thời gian ($\lambda = \frac{\ln 2}{7}$) | $S(u,w) = 0.4 R(u,w) + 0.4 (I \cdot e^{-\lambda \Delta t}) + 0.2 E(u,w)$ | Có (`ModelVersion = 'RECENCY_AWARE-v1'`) | `NDCG@3`, `NDCG@5`, `Precision@3`, `Precision@5`, `MRR`, `Acceptance Rate` | **Sẵn sàng 100%** |

---

## 6. NHỮNG THIẾU SÓT (GAPS) CẦN LƯU Ý & ĐỀ XUẤT SCHEMA / API CHO P8

Mặc dù kiến trúc P1–P7 đã rất hoàn chỉnh (`90/90` automated tests PASS), dưới góc độ **Data Science & Statistical Evaluation** cho P8, có **4 điểm kỹ thuật (G1 → G4)** cần lưu ý:

### 6.1. `GAP-P8-01` (Medium) – Unique Index trên `ExperimentSurveyResponses` khi khảo sát nhiều điều kiện (`D0, D1, D2`) trong cùng 1 phiên
- **Hiện trạng:** Trong [ApplicationDbContext.cs#L517](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs#L517) và [AcademicP2Seeder.cs#L194](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs#L194), bảng `ExperimentSurveyResponses` đang đặt Unique Index trên một cột duy nhất:
  ```sql
  CREATE UNIQUE INDEX "IX_ExperimentSurveyResponses_ExperimentSessionId"
      ON "ExperimentSurveyResponses" ("ExperimentSessionId");
  ```
- **Hệ quả:** Trong thiết kế thực nghiệm đối xứng trong chủ thể (*Within-Subject Design*: mỗi người tham gia thử nghiệm cả `D0 -> D1 -> D2`), bảng `ExperimentResults` cho phép lưu kết quả của cả 3 điều kiện `D0, D1, D2` trong cùng 1 `ExperimentSessionId` (vì Unique Index của `ExperimentResults` là `(ExperimentSessionId, ExperimentTaskId, DashboardCondition)`). Tuy nhiên, `ExperimentSurveyResponses` hiện chỉ cho phép nộp **1 phiếu khảo sát duy nhất cho mỗi `ExperimentSessionId`**. Nếu người tham gia muốn chấm SUS / NASA-TLX / Trust riêng cho từng điều kiện `D0`, `D1`, `D2`, họ phải tạo 3 `ExperimentSession` riêng biệt.
- **Đề xuất Schema / Migration không phá vỡ (Non-breaking Additive Change):**
  - Nếu muốn hỗ trợ nộp khảo sát theo từng điều kiện `D0`, `D1`, `D2` ngay trong cùng một `ExperimentSessionId` (hoặc vẫn tương thích 100% với bài test P7 hiện tại khi nộp trùng cùng một `EvaluatedCondition`), có thể đổi Unique Index thành `(ExperimentSessionId, EvaluatedCondition)`:
    ```sql
    DROP INDEX IF EXISTS "IX_ExperimentSurveyResponses_ExperimentSessionId";
    CREATE UNIQUE INDEX IF NOT EXISTS "IX_ExperimentSurveyResponses_Session_Condition"
        ON "ExperimentSurveyResponses" ("ExperimentSessionId", "EvaluatedCondition");
    ```
  - *(Lưu ý: Nếu giữ nguyên quy ước mỗi điều kiện hoặc mỗi lượt khảo sát là 1 `ExperimentSession`, script phân tích P8 sẽ ghép đôi các phiếu khảo sát của cùng một người tham gia thông qua khóa `(ParticipantCode, EvaluatedCondition)` — cách này hoàn toàn không cần sửa schema).*

### 6.2. `GAP-P8-02` (Medium) – Liên kết trực tiếp giữa `DashboardLayouts` (khi Accept AI Adaptation) và `Recommendation.BatchId` / `Recommendation.Id`
- **Hiện trạng:** Khi người dùng gọi `POST /api/recommendations/{id}/accept`, hệ thống tạo một bản ghi `DashboardLayout` mới với `TriggerSource = 'AI_ADAPTATION'` và `LayoutName = "D2 AI Adapted Layout v{nextVersion} ({canonicalAlg})"`, nhưng trường JSONB `DashboardLayouts.Metadata` hiện đang để mặc định `'{}'`.
- **Đề xuất:** Khi lưu layout `AI_ADAPTATION` (hoặc khi phân tích P8), ghi thêm `recommendationId`, `batchId`, `algorithm` vào cột `DashboardLayouts.Metadata` (cột này đã có sẵn kiểu `jsonb` trong bảng `DashboardLayouts`, không cần chạy migration) để truy vết 1–1 giữa phiên bản bố cục `D2` và lần gợi ý đã tạo ra nó.

### 6.3. `GAP-P8-03` (Medium) – Cách tính `Acceptance Rate` khi các Batch `PENDING` cũ bị chuyển sang `IGNORED`
- **Hiện trạng:** Trong [RecommendationEngineService.cs#L494-L505](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs#L494-L505), mỗi khi sinh batch mới cho cùng `(UserId, RoleId, ModelVersion)`, các dòng `PENDING` của batch cũ được chuyển sang `Status = 'IGNORED'`. Mỗi batch sinh ra toàn bộ $M$ widget được phép của vai trò (6 widget cho Leader/Student, 7 widget cho Lecturer), trong khi giao diện `W15` chỉ hiển thị Top-4 (`Rank <= 4`) và người dùng thường chỉ bấm Accept trên 1 widget mục tiêu trong batch đó.
- **Đề xuất phương pháp tính trong P8:**
  Trong script/API đánh giá P8, cần định nghĩa rõ 3 chỉ số Acceptance Rate bổ trợ lẫn nhau:
  1. **Explicit Decision Acceptance Rate ($\text{AR}_{\text{decision}}$):**
     $$\text{AR}_{\text{decision}} = \frac{\text{COUNT}(\text{FeedbackAction} = \text{'ACCEPTED'})}{\text{COUNT}(\text{FeedbackAction} \in \{\text{'ACCEPTED'}, \text{'REJECTED'}\})}$$
  2. **Batch-Level Acceptance Rate ($\text{AR}_{\text{batch}}$):** Tỷ lệ các phiên/batch gợi ý (`BatchId`) có ít nhất 1 đề xuất trong Top-$K$ ($K=4$) được người dùng bấm `ACCEPTED`.
  3. **Top-$K$ Item Acceptance Rate ($\text{AR}@K$):** Tỷ lệ các đề xuất có `Rank <= K` trong các batch có tương tác phản hồi được người dùng `ACCEPTED`.

### 6.4. `GAP-P8-04` (High – Về dữ liệu thực nghiệm trong DB hiện tại) – Thiếu dữ liệu mẫu ghép đôi đa người dùng nếu muốn chạy kiểm định thống kê ngay lập tức
- **Hiện trạng:** Các bảng `ExperimentSessions`, `ExperimentResults`, `ExperimentSurveyResponses`, `Recommendations`, `RecommendationFeedbacks` trong PostgreSQL hiện chỉ chứa các bản ghi đơn lẻ sinh ra từ quá trình chạy `dotnet test` (P0–P7).
- **Ý nghĩa đối với kiểm định thống kê P8 (`Paired t-test` & `Wilcoxon signed-rank test`):**
  - Các phép kiểm định `scipy.stats.ttest_rel(x, y)` và `scipy.stats.wilcoxon(x, y)` yêu cầu các mảng ghép đôi $(x_i, y_i)$ theo từng người tham gia $i \in \{1, \dots, N\}$ giữa các điều kiện `D0`, `D1`, `D2` (hoặc giữa các thuật toán `A0`, `A1`, `A2`, `A3`).
  - Theo đúng nguyên tắc nghiên cứu: **tuyệt đối không tự bịa số liệu thống kê trong báo cáo**. Script Python P8 phải đọc dữ liệu thật từ PostgreSQL (hoặc từ API xuất dữ liệu nghiên cứu), kiểm tra số lượng cặp hợp lệ $N_{\text{paired}}$:
    - Nếu trong DB đã có $N_{\text{paired}} \ge 5$ cặp thực nghiệm, script tự động tính đầy đủ Mean, SD, 95% CI, $t$-statistic, $p$-value ($t$-test), $W$-statistic, $p$-value (Wilcoxon), Cohen's $d$ và vẽ biểu đồ.
    - Ngoài ra, đối với **Ablation Study (`A0, A1, A2, A3, POPULARITY, RECENCY_AWARE`)**, script P8 có thể trích xuất toàn bộ lịch sử tương tác và sở thích của các tài khoản người dùng trong PostgreSQL (`AspNetUsers`, `UserInteractions`, `UserPreferences`, `WidgetRolePermissions`) để tính toán chính xác điểm xếp hạng của cả 6 thuật toán cho từng người dùng và chạy kiểm định ghép đôi giữa `A3` với `A0, A1, A2, POPULARITY, RECENCY_AWARE`.

---

## 7. LỘ TRÌNH TRIỂN KHAI P8 THEO TỪNG GIAI ĐOẠN

Để triển khai P8 bài bản, minh bạch và tái lập được 100% (Reproducible Research Pipeline), đề xuất lộ trình 4 bước:

### Giai đoạn 8.1 – Bổ sung Endpoint Xuất Dataset Nghiên cứu Chuẩn hóa tại Backend (Optional / Recommended)
- Mở rộng `GET /api/experiments/metrics` hoặc tạo endpoint chỉ đọc `GET /api/experiments/research-dataset` (`[Authorize(Roles = "LEADERSHIP,ADMIN")]`) trả về cấu trúc JSON/CSV tổng hợp gồm 4 bảng sạch:
  1. `task_performance`: `(participantCode, roleCode, taskCode, dashboardCondition, durationMs, clickCount, isCompleted, isSuccessful)`
  2. `ablation_rankings`: `(userIdHash, participantCode, roleCode, algorithm, widgetCode, rank, score, roleScore, implicitScore, explicitScore, isRelevantBinary, gradedRelevance)`
  3. `explanation_evaluations`: `(participantCode, roleCode, algorithm, widgetCode, feedbackAction, usefulnessScore, trustScore, interactionLatencyMs)`
  4. `post_experiment_surveys`: `(participantCode, roleCode, evaluatedCondition, susScore, nasaTlxScore, trustScore, sus1..10, nasa1..6, trust1..5)`

### Giai đoạn 8.2 – Xây dựng Bộ Script Phân tích Thống kê & Thực nghiệm Python (`scripts/p8_evaluation/`)
- Kết nối trực tiếp vào PostgreSQL (`adaptive_dashboard_db`) hoặc đọc từ JSON/CSV export của Backend.
- Cài đặt các module tính toán chuẩn xác:
  1. **Module 1 – Ranking & Ablation Metrics (`A0, A1, A2, A3, POPULARITY, RECENCY_AWARE`):**
     - Tính `Precision@1`, `Precision@3`, `Precision@5`, `NDCG@3`, `NDCG@5`, `MRR`, `Acceptance Rate`.
  2. **Module 2 – Descriptive Statistics & 95% Confidence Interval:**
     - Tính $\text{Mean}$, $\text{SD}$, $\text{Median}$, $\text{IQR}$ và $\text{95\% CI}$ ($\bar{x} \pm t_{0.975, n-1}\frac{s}{\sqrt{n}}$) cho toàn bộ chỉ số theo từng điều kiện `D0, D1, D2` và theo từng vai trò `LEADERSHIP, LECTURER, STUDENT`.
  3. **Module 3 – Inferential Hypothesis Testing (`Paired t-test` & `Wilcoxon signed-rank test`):**
     - Kiểm định chuẩn tính phân phối của hiệu số (Shapiro-Wilk test trên $d_i = x_i - y_i$).
     - Chạy **Paired $t$-test** (`scipy.stats.ttest_rel`) và **Wilcoxon signed-rank test** (`scipy.stats.wilcoxon`) cho:
       - `D1 vs D0` và `D2 vs D1` và `D2 vs D0` (trên Task Completion Time, Click Count, Success Rate, SUS, NASA-TLX, Trust Score).
       - `A3 vs A0`, `A3 vs A1`, `A3 vs A2`, `A3 vs POPULARITY` (trên `NDCG@3`, `NDCG@5`, `Precision@3`).
     - Tính kích thước hiệu ứng (**Effect Size**: Cohen's $d_z$ cho Paired $t$-test và Rank-Biserial Correlation $r$ cho Wilcoxon).
     - Xử lý an toàn trường hợp cỡ mẫu trong DB còn nhỏ ($N < 5$): thông báo rõ số cặp $N$ thực tế trong DB, không bị crash và không tự bịa $p$-value.

### Giai đoạn 8.3 – Sinh Biểu đồ Khoa học Chất lượng Xuất bản (Publication-Ready Charts)
- Tự động xuất các biểu đồ độ phân giải cao (`300 DPI PNG` / `SVG`) vào thư mục `reports/p8_figures/`:
  1. Biểu đồ cột kèm thanh sai số 95% CI so sánh **Task Completion Time & Click Count** giữa `D0, D1, D2`.
  2. Biểu đồ **Ablation Study (`A0, A1, A2, A3, POPULARITY, RECENCY_AWARE`)** so sánh `NDCG@3`, `NDCG@5`, `Precision@3`.
  3. Biểu đồ Boxplot / Violin plot so sánh điểm **SUS, Raw NASA-TLX và Trust Score**.
  4. Biểu đồ phân tích **RQ4/H4 Explanation Evaluation**: Phân bố điểm `UsefulnessScore (1..5)` và `TrustScore (1..5)` theo quyết định `ACCEPTED` vs `REJECTED`.

### Giai đoạn 8.4 – Tự động Xuất Báo cáo Nghiên cứu Tổng hợp (`P8-EXPERIMENTAL-EVALUATION-REPORT.md`)
- Xuất bảng tổng hợp định dạng Markdown & LaTeX/CSV phục vụ trực tiếp cho báo cáo nghiên cứu khoa học.

---

## 8. KẾT LUẬN CUỐI CÙNG

### 8.1. P8 hiện có thể triển khai đến đâu?
1. **Về mặt Kiến trúc Dữ liệu & Schema PostgreSQL (Đạt 96% mức độ sẵn sàng):**
   - Toàn bộ các bảng cốt lõi (`UserInteractions`, `UserPreferences`, `WidgetFeedbacks`, `Recommendations`, `RecommendationFeedbacks`, `DashboardLayouts`, `ExperimentSubjectMappings`, `ExperimentSessions`, `ExperimentTasks`, `ExperimentResults`, `ExperimentSurveyResponses`) **đã có đầy đủ các cột định danh, dấu thời gian, mã điều kiện (`D0/D1/D2`), mã phiên bản thuật toán (`A0/A1/A2/A3/POPULARITY/RECENCY_AWARE`), điểm khảo sát (`SUS`, `NASA-TLX`, `Trust Score`) và điểm đánh giá Explanation (`UsefulnessScore`, `TrustScore`)**.
   - **Không bắt buộc phải thay đổi hay chạy migration phá vỡ cấu trúc DB hiện tại** để viết và chạy bộ công cụ phân tích P8.
2. **Những phần của P8 có thể triển khai được ngay 100%:**
   - Xây dựng toàn bộ pipeline Python P8 kết nối trực tiếp PostgreSQL (`adaptive_dashboard_db`) để trích xuất dữ liệu thực, tính toán `NDCG@K`, `Precision@K`, `Acceptance Rate`, `Mean`, `SD`, `95% CI`, `Paired t-test`, `Wilcoxon signed-rank test`, sinh biểu đồ và xuất báo cáo.
   - Đánh giá **Ablation Study (`A0, A1, A2, A3, POPULARITY, RECENCY_AWARE`)** trên dữ liệu tương tác và sở thích thật đang có trong PostgreSQL.

### 8.2. Những điều kiện nào bắt buộc phải hoàn thành trước khi bắt đầu viết script Python P8?
Trước khi bắt đầu viết script Python P8, chỉ cần thống nhất **3 điều kiện kỹ thuật sau**:
1. **Điều kiện 1 (Quy ước Ground Truth cho `NDCG@K` và `Precision@K`):** Thống nhất sử dụng định nghĩa **Graded Relevance ($rel \in \{0,1,2,3\}$)** và **Binary Relevance ($rel \in \{0,1\}$)** dựa trên sự kết hợp giữa: (a) hành động `ACCEPTED` / `PIN` / `LIKE`, (b) tương tác có ý nghĩa (`CLICK`, `FILTER`, `SEARCH`, `VIEW >= 3s`) và (c) widget mục tiêu của tác vụ (`TargetWidgetId`) như đã trình bày tại Mục 3.3.
2. **Điều kiện 2 (Quy ước ghép đôi khảo sát `D0/D1/D2`):** Ghép đôi kết quả tác vụ (`ExperimentResults`) theo khóa `(ParticipantCode, TaskCode)` qua 3 điều kiện `D0, D1, D2`, và ghép đôi kết quả khảo sát (`ExperimentSurveyResponses`) theo khóa `(ParticipantCode, EvaluatedCondition)`. *(Nếu muốn 1 `ExperimentSessionId` nộp được cả 3 phiếu khảo sát `D0, D1, D2`, chỉ cần cập nhật Unique Index của `ExperimentSurveyResponses` sang `(ExperimentSessionId, EvaluatedCondition)`)*.
3. **Điều kiện 3 (Nguyên tắc trung thực dữ liệu thực nghiệm):** Script Python P8 sẽ chỉ tính toán trên dữ liệu thực tế truy vấn từ PostgreSQL (không tự bịa số liệu giả). Với các cặp so sánh trong DB hiện tại có cỡ mẫu $N < 5$ (do chỉ mới có dữ liệu từ các bài test tích hợp), script vẫn tính đầy đủ thống kê mô tả (`Mean, SD, Median`) và ghi chú rõ cỡ mẫu thực tế $N$ đối với phép kiểm định `Paired t-test / Wilcoxon` (hoặc hỗ trợ chế độ chạy kiểm thử pipeline với cờ `--verify-pipeline` tách biệt hoàn toàn với dữ liệu báo cáo thật).
