# BÁO CÁO KIỂM THỬ & KIẾN TRÚC P5 (P5 ARCHITECTURE & QA AUDIT REPORT)
## USER PREFERENCE MODEL & RECOMMENDATION ENGINE
**Dự án:** Adaptive Dashboard Research  
**Đường dẫn dự án:** `C:\Users\ADMIN\Documents\AdaptiveDashboardResearch`  
**Vai trò thực hiện:** Senior Software Architect & Senior QA Engineer  
**Chế độ thực hiện:** **READ-ONLY ARCHITECTURE & QA AUDIT** (Không chỉnh sửa mã nguồn, không thay đổi schema, không tạo/xóa dữ liệu PostgreSQL, không commit/push Git).

---

## 1. KIẾN TRÚC HIỆN TẠI CỦA GIAI ĐOẠN P5

Qua kiểm tra trực tiếp mã nguồn Backend (`ASP.NET Core .NET 10.0`), Database (`PostgreSQL 16`) và Frontend (`React 19 + TypeScript`), kiến trúc P5 hiện tại gồm các thành phần sau:

### 1.1. Các File & Thành phần hiện có
1. **Entities ([`BehaviorAndPreferenceEntities.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs) & [`LayoutAndRecommendationEntities.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/LayoutAndRecommendationEntities.cs))**:
   - `UserPreference`: Lưu `UserId`, `RoleId`, `WidgetId`, `ImplicitScore`, `ExplicitScore` (nullable), `PreferenceScore`, `ViewCount`, `MeaningfulInteractionCount`, `LastInteractedAt`, `UpdatedAt`.
   - `WidgetFeedback`: Lưu `UserId`, `RoleId`, `WidgetId`, `FeedbackType` (`LIKE`, `DISLIKE`, `RATING`, `RESET`), `RatingValue` (`1..5`), `Comment`, `SessionId`, `CreatedAt`.
   - `Recommendation`: Lưu `Id`, `BatchId`, `UserId`, `RoleId`, `WidgetId`, `Score`, `Rank`, `ModelName`, `ModelVersion`, `RecommendationReason`, `Status` (`PENDING`, `ACCEPTED`, `REJECTED`, `IGNORED`), `ContextMetadata` (JSONB), `CreatedAt`, `RespondedAt`.
   - `RecommendationFeedback`: Lưu `Id`, `RecommendationId` (1–1), `UserId`, `FeedbackAction` (`ACCEPTED`, `REJECTED`, `IGNORED`, `UNDO`), `RejectionReason`, `InteractionLatencyMs`, `CreatedAt`.
2. **Controllers**:
   - [`RecommendationsController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs) (Dòng 1–182): Chứa `GET /api/recommendations`, `POST /api/recommendations/{id}/accept`, `POST /api/recommendations/{id}/reject`.
   - [`PreferencesController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs) (Dòng 1–127): Chứa `GET /api/preferences/me` và `WidgetsController` (`POST /api/widgets/{widgetCode}/feedback`).
   - [`InteractionsController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs) (Dòng 560–635): Chứa `UpdatePreferenceScoreAsync` cập nhật `ImplicitScore`, `ViewCount`, `MeaningfulInteractionCount` mỗi khi có sự kiện hành vi P4.
3. **Services & Dependency Injection ([`Program.cs:161-165`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Program.cs#L161-L165))**:
   - Hiện tại DI container mới đăng ký: `AdaptiveDashboardDomainService`, `IPasswordHasher<ApplicationUser>`, `ExcelImportService`, `UserExcelImportService`.
   - **Chưa có `IRecommendationEngine` / `RecommendationEngineService`** độc lập. Toàn bộ thuật toán tính điểm và xếp hạng đang bị trộn trực tiếp (fat-controller anti-pattern) bên trong phương thức `RecommendationsController.GetRecommendations` (dòng 51–105).

---

## 2. SƠ ĐỒ LUỒNG XỬ LÝ (HIỆN TẠI VS KIẾN TRÚC MỤC TIÊU)

```mermaid
flowchart LR
    subgraph P4["P4: Behavior & Feedback"]
        UI_Evt["POST /api/interactions/events"] --> DB_Int[("UserInteractions")]
        UI_Fb["POST /api/widgets/{code}/feedback"] --> DB_Fb[("WidgetFeedbacks")]
        UI_Evt --> DB_Pref[("UserPreferences\nImplicitScore, ViewCount,\nMeaningfulCount")]
        UI_Fb --> DB_Pref_Exp[("UserPreferences\nExplicitScore")]
    end

    subgraph P5_Engine["P5: RecommendationEngineService (Cần tách từ Controller)"]
        Alg["6 Thuật toán Ranking:\n1. POPULARITY\n2. A0 (Role-only)\n3. A1 (Role + Implicit)\n4. A2 (Role + Explicit)\n5. A3 (0.4R + 0.4I + 0.2E)\n6. RECENCY_AWARE"]
    end

    subgraph P5_DB["P5: Persistence & History"]
        DB_Rec[("Recommendations\nBatchId, Score, Rank,\nStatus: PENDING/ACCEPTED/REJECTED")]
        DB_RecFb[("RecommendationFeedbacks")]
    end

    DB_Int --> Alg
    DB_Pref --> Alg
    DB_Pref_Exp --> Alg
    Alg --> DB_Rec
    DB_Rec -->|"Accept / Reject"| DB_RecFb
```

---

## 3. ĐÁNH GIÁ CHI TIẾT 6 THUẬT TOÁN XẾP HẠNG (RANKING ALGORITHMS)

Hiện tại trong [`RecommendationsController.cs:51-103`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L51-L103), mới chỉ có **1 thuật toán duy nhất (`Hybrid Weighted A3`)** được viết cứng trong Controller. Chưa hỗ trợ chọn thuật toán để thực nghiệm so sánh (Ablation Study) giữa 6 biến thể.

Dưới đây là đặc tả toán học, chuẩn hóa điểm $[0.0, 1.0]$ và xử lý dữ liệu thiếu (Cold Start) cho đủ **6 thuật toán** cần triển khai trong `RecommendationEngineService`:

### Các thành phần điểm cơ sở (chuẩn hóa về $[0.0, 1.0]$ cho mọi widget $w$ được phép của vai trò $r$):
- **Điểm vai trò $R(u, w) \in [0.1, 1.0]$**:
  $$R(u, w) = \max\left(0.1,\; 1.0 - 0.15 \times (\text{RolePriorityOrder}(r, w) - 1)\right)$$
  *(Nếu thiếu cấu hình priority, mặc định $\text{RolePriorityOrder} = 1 \Rightarrow R(u,w) = 1.0$).*
- **Điểm hành vi ngầm định $I(u, w) \in [0.0, 1.0]$**:
  $$I(u, w) = \min\left(1.0,\; \frac{\max(0.0, \text{ImplicitScore}(u, r, w))}{10.0}\right)$$
  *(Xử lý Cold Start khi người dùng chưa có tương tác: $I(u, w) = 0.0$).*
- **Điểm phản hồi tường minh $E(u, w) \in [0.0, 1.0]$**:
  $$E(u, w) = \begin{cases} 0.5 & \text{nếu } \text{ExplicitScore}(u, r, w) \text{ là NULL (Cold Start trung lập)} \\ \text{clamp}\left(\frac{\text{ExplicitScore}(u, r, w) + 3.0}{6.0},\; 0.0,\; 1.0\right) & \text{nếu đã có LIKE/DISLIKE/RATING} \end{cases}$$
  *(Lưu ý quan trọng: Khi `ExplicitScore == null`, $E(u,w) = 0.5$ trung lập, không bị coi là tiêu cực $0.0$).*

### Bảng đặc tả 6 thuật toán

| STT | Mã thuật toán | Tên thuật toán | Công thức tính điểm $S(u, w) \in [0.0, 1.0]$ | Input | Output & Xử lý dữ liệu thiếu (Cold Start) | Unit Test cần có |
|---:|---|---|---|---|---|---|
| **1** | `POPULARITY` | **Popularity-based Ranking** | $$S_{\text{pop}}(u, w) = 0.7 \times \frac{\text{GlobalCount}(r, w)}{\max_{w'}(\text{GlobalCount}(r, w'))} + 0.3 \times R(u, w)$$ | Tổng lượt tương tác toàn hệ thống của vai trò $r$ trên widget $w$ trong `UserInteractions` + `RolePriorityOrder`. | Xếp hạng theo mức độ phổ biến thực tế trong vai trò $r$. Nếu toàn hệ thống chưa có tương tác ($\max = 0$), fallback mượt về $R(u, w)$. | Kiểm tra widget có nhiều lượt tương tác nhất trong vai trò được xếp hạng #1; kiểm tra Cold Start khi 0 tương tác. |
| **2** | `A0` (`ROLE_ONLY`) | **Role-only Baseline (A0)** | $$S_{A0}(u, w) = R(u, w)$$ | `WidgetRolePermissions` (`RolePriorityOrder`, `IsMandatoryForRole`). | Xếp hạng thuần theo thứ tự ưu tiên chuẩn của vai trò $r$, bỏ qua hành vi cá nhân. Không bị ảnh hưởng bởi Cold Start. | Kiểm tra thứ tự trả về khớp chính xác `RolePriorityOrder ASC` của Leader, Lecturer, Student. |
| **3** | `A1` (`ROLE_IMPLICIT`) | **Role + Implicit Feedback (A1)** | $$S_{A1}(u, w) = 0.5 \times R(u, w) + 0.5 \times I(u, w)$$ | `WidgetRolePermissions` + `UserPreferences.ImplicitScore` (từ `VIEW`, `CLICK`, `FILTER`, `MOVE`, `RESIZE`, `PIN`). | Kết hợp ưu tiên vai trò và hành vi ngầm định. Nếu user mới ($I=0$), thứ tự giữ theo $0.5 R(u, w)$. | Kiểm tra khi user lọc/click nhiều trên widget ưu tiên thấp (vd `W04`), $I(u,w)$ tăng đưa `W04` vượt lên trong A1. |
| **4** | `A2` (`ROLE_EXPLICIT`) | **Role + Explicit Feedback (A2)** | $$S_{A2}(u, w) = 0.5 \times R(u, w) + 0.5 \times E(u, w)$$ | `WidgetRolePermissions` + `UserPreferences.ExplicitScore` (từ `WidgetFeedbacks`: `LIKE`, `DISLIKE`, `RATING`). | Kết hợp ưu tiên vai trò và đánh giá tường minh. Khi chưa đánh giá ($E=0.5$), điểm nền là $0.5 R(u,w) + 0.25$. | Kiểm tra `LIKE` ($E=1.0$) đẩy widget lên top và `DISLIKE` ($E=0.0$) hạ hạng widget trong A2. |
| **5** | `A3` (`HYBRID_WEIGHTED`) | **Hybrid Weighted Ranking (A3 – Công thức cốt lõi)** | $$S_{A3}(u, w) = 0.4 R(u, w) + 0.4 I(u, w) + 0.2 E(u, w)$$ | `WidgetRolePermissions` + `ImplicitScore` + `ExplicitScore` (Giữ nguyên trọng số $\alpha=0.4, \beta=0.4, \gamma=0.2$). | Tổng hợp cả 3 nguồn tín hiệu theo đúng công thức nghiên cứu. Xử lý Cold Start: $I=0.0, E=0.5 \Rightarrow S_{A3} = 0.4 R(u,w) + 0.1$. | Kiểm tra chính xác giá trị toán học $0.4R + 0.4I + 0.2E$ với sai số $< 10^{-4}$ trên các bộ dữ liệu mẫu. |
| **6** | `RECENCY_AWARE` | **Recency-aware Decay Ranking** | $$S_{\text{rec}}(u, w) = 0.4 R(u, w) + 0.4 \left(I(u, w) \cdot e^{-\lambda \Delta t_{\text{days}}}\right) + 0.2 E(u, w)$$ với $\lambda = \frac{\ln 2}{7} \approx 0.099\text{ ngày}^{-1}$ (chu kỳ bán rã 7 ngày). | Như A3 + `UserPreferences.LastInteractedAt` ($\Delta t_{\text{days}} = \max(0, (t_{\text{now}} - t_{\text{last}}).\text{TotalDays})$). | Làm suy giảm điểm hành vi ngầm định cũ theo hàm mũ thời gian để ưu tiên nhu cầu hiện tại của người dùng. Nếu `LastInteractedAt == null`, hệ số decay $= 0$. | Kiểm tra với cùng `ImplicitScore`, widget vừa tương tác hôm nay ($\Delta t = 0$) có điểm cao hơn widget tương tác cách đây 14 ngày ($\Delta t = 14$). |

---

## 4. ĐÁNH GIÁ SCHEMA & LỊCH SỬ BẢNG `Recommendations`

Kết quả truy vấn chỉ đọc trên PostgreSQL 16 (`adaptive_dashboard_db`):
1. **Schema bảng `Recommendations` hiện tại**:
   - Đã tồn tại đầy đủ trong PostgreSQL với 14 cột: `Id (uuid)`, `BatchId (uuid)`, `UserId (uuid)`, `RoleId (uuid)`, `WidgetId (uuid)`, `Score (double precision)`, `Rank (integer)`, `ModelName (varchar(100))`, `ModelVersion (varchar(50))`, `RecommendationReason (varchar(500), nullable)`, `Status (varchar(30))`, `ContextMetadata (jsonb)`, `CreatedAt (timestamptz)`, `RespondedAt (timestamptz, nullable)`.
   - Khóa ngoại đầy đủ tới `AspNetUsers`, `AspNetRoles`, `Widgets` và quan hệ 1–1 với `RecommendationFeedbacks`.
   - Check Constraints trong PostgreSQL ([`ApplicationDbContext.cs:371-380`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs#L371-L380)):
     - `CK_Recommendations_Rank`: `"Rank" > 0`
     - `CK_Recommendations_ModelName`: `"ModelName" IN ('PopularityBased', 'RoleBased', 'HybridWeightedRanking', 'GRU4Rec', 'SASRec', 'RoleAwareSASRec')`
     - `CK_Recommendations_Status`: `"Status" IN ('PENDING', 'ACCEPTED', 'REJECTED', 'IGNORED')`
   - **Kết luận Schema**: Schema bảng `Recommendations` và `RecommendationFeedbacks` hiện tại **đã đáp ứng hoàn chỉnh 100%**, tuyệt đối không cần tạo bảng mới hay chạy migration.

2. **Phát hiện lỗi nghiêm trọng trong lưu trữ lịch sử `Recommendations` & xử lý `Accept` / `Reject`**:
   - Truy vấn thực tế: `SELECT COUNT(*) AS rec_count FROM "Recommendations";` trả về **`0` bản ghi**!
   - **Nguyên nhân**:
     - Tại [`RecommendationsController.cs:112`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L112), `GetRecommendations` chỉ tính điểm trên RAM và gán `recommendationId = Guid.NewGuid().ToString()` giả tạm thời, **không hề lưu bản ghi nào vào bảng `Recommendations`**!
     - Tại [`RecommendationsController.cs:132-181`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L132-L181), `AcceptRecommendation` và `RejectRecommendation` chỉ kiểm tra `AsNoTracking()` (luôn trả về `null` vì bảng `Recommendations` trống) rồi trả về JSON tĩnh `{ success = true, status = "ACCEPTED" }` mà **không cập nhật `Recommendation.Status`**, **không cập nhật `RespondedAt`** và **không lưu `RecommendationFeedback`**!

---

## 5. DANH SÁCH LỖI & RỦI RO PHÁT HIỆN TRONG P5 (CRITICAL / HIGH / MEDIUM / LOW)

| Mã lỗi | Mức độ | Vị trí File & Dòng code | Mô tả lỗi & Rủi ro |
|---|---|---|---|
| **BUG-P5-01** | **High** | [`RecommendationsController.cs:26-130`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L26-L130) | **Chưa tách `RecommendationEngineService` và mới chỉ có 1/6 thuật toán**: Logic tính điểm đang trộn trong Controller, chưa hỗ trợ 5 thuật toán còn lại (`POPULARITY`, `A0`, `A1`, `A2`, `RECENCY_AWARE`) và chưa cho phép truyền query `?algorithm=...` để phục vụ đánh giá thực nghiệm. |
| **BUG-P5-02** | **High** | [`RecommendationsController.cs:107-181`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs#L107-L181) | **Không lưu lịch sử `Recommendations` và `Accept`/`Reject` không cập nhật Database**:<br>1. `GetRecommendations` không lưu batch gợi ý vào bảng `Recommendations` (hoặc tái sử dụng batch `PENDING` hiện có để tránh spam ghi trùng khi F5).<br>2. `AcceptRecommendation` và `RejectRecommendation` không cập nhật `Status` (`PENDING` → `ACCEPTED` / `REJECTED`), không gán `RespondedAt`, không ghi bảng `RecommendationFeedbacks`, và không trả `404 NotFound` khi `recommendationId` không tồn tại. |
| **BUG-P5-03** | **Medium** | [`PreferencesController.cs:98-125`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs#L98-L125) | **Truy vấn `UserPreferences` thiếu điều kiện `RoleId` & chưa hỗ trợ `RESET` / `RATING`**:<br>1. Dòng 98 tìm `FirstOrDefaultAsync(p => p.UserId == userId && p.WidgetId == widget.Id)` thiếu `&& p.RoleId == roleId` (trong khi Unique Index của `UserPreferences` là `(UserId, RoleId, WidgetId)`).<br>2. Chưa có endpoint `POST /api/preferences/reset` (hoặc xử lý `Feedback == "RESET"`) để người dùng xóa/đặt lại điểm sở thích cá nhân. |
| **BUG-P5-04** | **Medium** | [`RecommendationCard.tsx:4,9`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/RecommendationCard.tsx#L4-L9)<br>[`recommendationService.ts:141-150`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/recommendationService.ts#L141-L150)<br>[`preferenceService.ts:8,20`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/preferenceService.ts#L8-L20) | **Frontend Widget W15 dùng dữ liệu Mock tĩnh & lệch đường dẫn Service**:<br>1. `RecommendationCard.tsx` (Widget `W15`) đang đọc `ROLE_RECOMMENDATIONS[currentRole]` từ `mock/data.ts` (chứa các mã widget giả `W_LEAD_SEMESTER_TREND` không khớp `W01`–`W15`) thay vì gọi API thật `GET /api/recommendations`.<br>2. `preferenceService.ts` gọi `/preferences` và `/preferences/feedback` thay vì `/preferences/me` và `/widgets/{widgetCode}/feedback`.<br>3. `recommendationService.ts` gọi `/recommendations/{id}/feedback` thay vì `/recommendations/{id}/accept` và `/recommendations/{id}/reject`. |

---

## 6. ĐỀ XUẤT KIẾN TRÚC SAU KHI TÁCH `RecommendationEngineService`

1. **Tạo Service chuyên biệt [`backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs)**:
   - Định nghĩa interface `IRecommendationEngineService` và lớp `RecommendationEngineService` đăng ký Scoped DI trong `Program.cs`.
   - Cung cấp phương thức thuần (pure calculation) `ComputeWidgetScores(...)` (dễ dàng viết Unit Test độc lập cho cả 6 thuật toán mà không phụ thuộc HTTP context) và phương thức nghiệp vụ `GenerateOrGetActiveRecommendationsAsync(userId, roleId, algorithmCode, persistBatch, ct)`.
   - Chống ghi trùng thông minh (Anti-spam Persistence): Khi gọi `GET /api/recommendations`, nếu người dùng đã có một batch `PENDING` cho cùng `(userId, roleId, algorithm)` và dữ liệu `UserPreferences.UpdatedAt` chưa thay đổi, hệ thống trả về lại đúng các bản ghi `Recommendation` trong batch đó (giữ nguyên `recommendationId` ổn định); chỉ khi điểm sở thích thay đổi hoặc đổi thuật toán mới tạo batch mới!
2. **Ánh xạ `ModelName` tương thích 100% với Check Constraint `CK_Recommendations_ModelName`**:
   - `POPULARITY` → `ModelName = "PopularityBased"`, `ModelVersion = "POPULARITY-v1"`
   - `A0` (`ROLE_ONLY`) → `ModelName = "RoleBased"`, `ModelVersion = "A0-ROLE_ONLY"`
   - `A1` (`ROLE_IMPLICIT`) → `ModelName = "HybridWeightedRanking"`, `ModelVersion = "A1-ROLE_IMPLICIT"`
   - `A2` (`ROLE_EXPLICIT`) → `ModelName = "HybridWeightedRanking"`, `ModelVersion = "A2-ROLE_EXPLICIT"`
   - `A3` (`HYBRID_WEIGHTED`) → `ModelName = "HybridWeightedRanking"`, `ModelVersion = "A3-HYBRID_WEIGHTED"`
   - `RECENCY_AWARE` → `ModelName = "RoleAwareSASRec"`, `ModelVersion = "RECENCY_AWARE-v1"`

---

## 7. KẾ HOẠCH HOTFIX P5 THEO TỪNG BƯỚC & TEST CASES CẦN BỔ SUNG

### 7.1. Kế hoạch Hotfix P5 (4 Bước)
1. **Bước 1 (Tách `RecommendationEngineService` & Triển khai đủ 6 thuật toán – `BUG-P5-01`)**:
   - Tạo `RecommendationEngineService.cs` triển khai 6 thuật toán (`POPULARITY`, `A0`, `A1`, `A2`, `A3`, `RECENCY_AWARE`), giữ nguyên công thức `A3`: $S(u,w) = 0.4R(u,w) + 0.4I(u,w) + 0.2E(u,w)$.
   - Đăng ký `IRecommendationEngineService` vào DI container trong `Program.cs`.
2. **Bước 2 (Lưu lịch sử `Recommendations` & Hoàn thiện `Accept`/`Reject` – `BUG-P5-02`)**:
   - Cập nhật `RecommendationsController.cs`: lưu/tái sử dụng batch gợi ý trong bảng `Recommendations`, bổ sung `GET /api/recommendations/history`, và cập nhật thực tế `Status` (`ACCEPTED` / `REJECTED`), `RespondedAt`, cùng bản ghi `RecommendationFeedback` (kiểm tra quyền sở hữu `existing.UserId == userId` → `403 Forbidden` nếu thao tác gợi ý của người khác).
3. **Bước 3 (Sửa `PreferencesController` – `BUG-P5-03`)**:
   - Thêm điều kiện `p.RoleId == roleId` trong `SubmitFeedback`, hỗ trợ `LIKE`, `DISLIKE`, `RATING` (1–5), `RESET`, và bổ sung route `GET /api/preferences` (alias cho `/api/preferences/me`) + `POST /api/preferences/reset`.
4. **Bước 4 (Đồng bộ Frontend `RecommendationCard.tsx`, `recommendationService.ts`, `preferenceService.ts` – `BUG-P5-04`)**:
   - Kết nối `RecommendationCard.tsx` (Widget `W15`) với API thật `GET /api/recommendations`, hiển thị điểm phù hợp (`matchPercentage%`), lý do gợi ý (`reason`), bộ chọn thuật toán (`A3 / A0 / A1 / A2 / POPULARITY / RECENCY_AWARE`), và nút **Chấp nhận (Thêm/Ghim)** / **Từ chối** gọi trực tiếp API Backend.

### 7.2. Danh sách Test Cases P5 cần bổ sung (`RecommendationEngineP5Tests.cs`)
1. `Test01_Algorithm_A0_RoleOnly_RanksStrictlyByRolePriorityOrder`
2. `Test02_Algorithm_A1_RolePlusImplicit_BoostsFrequentlyInteractedWidgets`
3. `Test03_Algorithm_A2_RolePlusExplicit_ReflectsLikeAndDislikeFeedback`
4. `Test04_Algorithm_A3_HybridWeighted_MatchesExactFormula_04R_04I_02E`
5. `Test05_Algorithm_Popularity_RanksByRoleWideInteractionVolume_And_HandlesColdStart`
6. `Test06_Algorithm_RecencyAware_AppliesTimeDecayToOlderInteractions`
7. `Test07_ColdStart_NewUserWithZeroInteractionsAndNoExplicitFeedback_ProducesValidNeutralScores`
8. `Test08_RecommendationsPersistence_SavesBatchToDatabase_And_AvoidsDuplicateSpamOnRepeatedGets`
9. `Test09_AcceptAndRejectRecommendation_UpdatesStatus_RespondedAt_And_CreatesRecommendationFeedback`
10. `Test10_Security_UserCannotAcceptOrRejectAnotherUsersRecommendation_Returns403`

---

## 8. ĐÁNH GIÁ PHẦN TRĂM HOÀN THÀNH THỰC TẾ CỦA P5

- **Mức độ hoàn thành thực tế của P5 hiện tại:** **`75%`** (Đã có schema hoàn chỉnh và công thức A3 cơ bản trong Controller, nhưng thiếu 5 biến thể thuật toán còn lại, chưa tách Service, chưa lưu lịch sử vào bảng `Recommendations` khi gọi API, và Widget W15 trên Frontend vẫn đang đọc mock data).
- Sau khi được phê duyệt và hoàn tất 4 bước Hotfix P5 trên, P5 sẽ đạt **100%**.
