# PHASE 4.2A – ALGORITHM AUDIT (A0–A3, POPULARITY, RECENCY_AWARE)

**Dự án:** Adaptive Dashboard Research  
**File chính kiểm toán:** `backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs`, `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs`, `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs`, `backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs`, `frontend/src/components/widgets/RecommendationCard.tsx`.

---

## 1. XÁC MINH LOGIC THỰC THI 6 THUẬT TOÁN (`RecommendationEngineService.cs`)

*(Truy vết trực tiếp tới biểu thức toán học thực thi — không chỉ dựa vào tên enum/method. Khẳng định 0 dòng code `SASRec`/Transformer/Deep Learning trong toàn repository.)*

| Thuật toán | `ModelName` / `ModelVersion` | Công thức thực thi đã xác minh (`RecommendationEngineService.cs`) | Dữ liệu thực sự tham gia | Trạng thái |
|---|---|---|---|---|
| **A0** (`ROLE_ONLY`) | `RoleBased` / `A0-ROLE_ONLY` | $S = R = \max(0.1,\; 1.0 - (\text{RolePriorityOrder}-1)\times 0.15)$ (dòng 139–143, 215–220) | `WidgetRolePermissions.RolePriorityOrder` | **PASS** |
| **A1** (`ROLE_IMPLICIT`) | `HybridWeightedRanking` / `A1-ROLE_IMPLICIT` | $S = 0.5R + 0.5I$, với $I = \text{clamp}(\text{ImplicitScore}/10.0,\; 0,\; 1)$ (dòng 145–148, 222–229) | `WidgetRolePermissions` + `UserPreferences.ImplicitScore` | **PASS** |
| **A2** (`ROLE_EXPLICIT`) | `HybridWeightedRanking` / `A2-ROLE_EXPLICIT` | $S = 0.5R + 0.5E$, với $E = 0.5$ nếu `ExplicitScore == null`, ngược lại $\text{clamp}((\text{ExplicitScore}+3.0)/6.0,\; 0,\; 1)$ (dòng 150–158, 231–238) | `WidgetRolePermissions` + `UserPreferences.ExplicitScore` | **PASS** |
| **A3** (`HYBRID_WEIGHTED`, mặc định) | `HybridWeightedRanking` / `A3-HYBRID_WEIGHTED` | $S = 0.4R + 0.4I + 0.2E$ (`Alpha=0.4, Beta=0.4, Gamma=0.2`, dòng 53–55, 256–280) | `WidgetRolePermissions` + `UserPreferences.ImplicitScore` + `UserPreferences.ExplicitScore` | **PASS** *(xem lưu ý missing `E` bên dưới)* |
| **POPULARITY** | `PopularityBased` / `POPULARITY-v1` | Nếu $\max(\text{RoleGlobalCount}) > 0$: $S = 0.7 \cdot \frac{\text{globalCount}}{\max} + 0.3R$; ngược lại (cold-start): $S = R$ (dòng 199–213) | `UserInteractions` (group by `WidgetId` trong cùng `RoleId`) + `RolePriorityOrder` | **PASS** |
| **RECENCY_AWARE** | `RecencyAwareRanking` / `RECENCY_AWARE-v1` | $\lambda = \ln(2)/7$ (half-life 7 ngày, dòng 56), $\Delta t = \max(0, \text{daysElapsed})$, $I_{\text{decay}} = I \cdot e^{-\lambda \Delta t}$, $S = 0.4R + 0.4I_{\text{decay}} + 0.2E$ (dòng 240–254) | `WidgetRolePermissions` + `UserPreferences` + `LastInteractedAt` | **PARTIAL** *(xem FIND-A-02)* |

- **Kiểm tra Quyền Widget (`WidgetRolePermissions`):** `RecommendationEngineService.cs:331-336` lọc cứng `p.RoleId == roleId && p.IsAllowed && p.Widget.Status == WidgetStatuses.Active` — **PASS** (không thể đề xuất widget ngoài quyền vai trò).
- **Kiểm tra Tie-break xác định:** Dòng `285-289`: `.OrderByDescending(Math.Round(FinalScore, 6)).ThenBy(RolePriorityOrder).ThenBy(WidgetCode)` — **PASS** (deterministic 100%).
- **Kiểm tra Tín hiệu sau Phase 4.1 (`P1-13`):** `LIKE`/`DISLIKE` đã tách hoàn toàn khỏi `ImplicitScore`; `Accept`/`Reject` cập nhật `ExplicitScore` (`+1.5`/`-1.5`) đúng 1 lần; trọng số implicit giữ đúng `VIEW +0.1`, `CLICK +1.0`, `FILTER +2.0`, `PIN +3.0`, `MOVE +1.0`, `HIDE -2.0`.

---

## 2. CHI TIẾT CÁC PHÁT HIỆN (FINDINGS)

### FIND-A-01 — HIGH (P0) — Hành động Meta-UI (`Preview`, `Accept`, `Reject`, `P7.1`) vẫn ghi `VIEW`/`CLICK` làm nhiễu `ImplicitScore`
- **File path:** `frontend/src/context/DashboardContext.tsx` & `frontend/src/components/widgets/RecommendationCard.tsx`
- **Component / Line:** `DashboardContext.tsx:621` (`Preview`→`VIEW`), `640` (`Accept`→`CLICK`), `661` (`Reject Preview`→`CLICK`), `675` (`Cancel Preview`→`CLICK`); `RecommendationCard.tsx:110` (`Reject`→`CLICK`), `171` (`Evaluate Explanation P7.1`→`CLICK`)
- **Hiện trạng thực tế:** Khi người dùng bấm **Từ chối (Reject)** một gợi ý trên `RecommendationCard`, hệ thống gọi `logInteraction('CLICK', rec.widgetCode, { action: 'REJECT_RECOMMENDATION' })` → `InteractionsController.UpdatePreferenceScoreAsync` cộng **`+1.0` vào `ImplicitScore`** của chính widget vừa bị từ chối! Tương tự, đánh giá giải thích P7.1 (dù chấm 1/5 điểm) cũng cộng `+1.0` vào `ImplicitScore`.
- **Expected behavior:** Các thao tác trên giao diện đề xuất/đánh giá (`Preview`, `Accept`, `Reject`, `Cancel`, `Evaluate Explanation`, `Experiment Task Start/Complete`) là meta-events kiểm toán, **tuyệt đối không** được cộng điểm vào `ImplicitScore`.
- **Gap:** Gây tương quan ngược (widget bị reject tăng điểm `I`), bóp méo đầu vào của `A1`, `A3` và `RECENCY_AWARE`.
- **Mức độ nghiêm trọng:** **HIGH (P0)**
- **Đề xuất sửa:** Gắn cờ/metadata phân tách hoặc bỏ gọi `logInteraction('CLICK'/'VIEW', widgetCode)` cho các meta-actions đánh giá; tại `InteractionsController.UpdatePreferenceScoreAsync`, bỏ qua cập nhật `ImplicitScore` nếu metadata có `isMetaAction: true` hoặc `action` thuộc danh sách meta-actions (`PREVIEW_*`, `ACCEPT_*`, `REJECT_*`, `CANCEL_*`, `EVALUATE_EXPLANATION_*`, `EXPERIMENT_TASK_*`).
- **Acceptance criteria:** Gọi `Reject`, `Preview` hoặc `Evaluate Explanation P7.1` giữ nguyên `UserPreferences.ImplicitScore` (`delta == 0`).
- **Dependencies:** Batch B (liên kết chặt với `P1-13` đã xong ở Phase 4.1).

### FIND-A-02 — MEDIUM (P1) — `RECENCY_AWARE` xử lý `LastInteractedAt == null` đặt `decayFactor = 0.0`
- **File path:** `backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs`
- **Method / Line:** `ComputeRankedWidgets`, dòng `240-254`
- **Hiện trạng thực tế:** `double decayFactor = c.LastInteractedAt.HasValue ? Math.Exp(-RecencyDecayLambda * daysElapsed) : 0.0;`. Khi một bản ghi có `ImplicitScore > 0` nhưng `LastInteractedAt == null` (ví dụ dữ liệu nhập/chuyển đổi), `iDecayed` bị triệt tiêu về `0` như thể đã bỏ quên vô hạn ngày thay vì giữ nguyên không suy giảm.
- **Expected behavior:** Nếu không có `LastInteractedAt` và `RawImplicitScore == 0`, `iDecayed = 0`; nếu không có timestamp thì tránh giả định suy giảm vô hạn (hoặc đảm bảo `LastInteractedAt` luôn được gán khi `ImplicitScore > 0`).
- **Gap:** Không nhất quán ngữ nghĩa khi phân biệt "chưa tương tác" với "tương tác rất lâu trước đây".
- **Mức độ nghiêm trọng:** **MEDIUM (P1)**
- **Đề xuất sửa:** Đặt `decayFactor = c.LastInteractedAt.HasValue ? Math.Exp(-RecencyDecayLambda * daysElapsed) : 1.0;` (vì khi chưa tương tác thì `i == 0.0` nên `i * 1.0 = 0.0`, còn khi có `i > 0` mà thiếu timestamp sẽ không bị phạt vô hạn).
- **Acceptance criteria:** Unit test xác nhận `RECENCY_AWARE` với `i=0, LastInteractedAt=null` vẫn cho `iDecayed=0`, và với `i>0, LastInteractedAt=null` không bị phạt về `0`.
- **Dependencies:** Batch B.

### FIND-A-03 — MEDIUM (P1) — Thiếu Explicit Feedback (`ExplicitScore == null`) cộng nền cố định `E = 0.5` thay vì chuẩn hóa lại trọng số
- **File path:** `backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs`
- **Method / Line:** `NormalizeExplicitScore` (dòng 150–158), `ComputeRankedWidgets` `A3` (dòng 259–260)
- **Hiện trạng thực tế:** Khi `ExplicitScore == null`, `NormalizeExplicitScore` trả `0.5`, khiến công thức `A3` luôn cộng thêm `+0.10` (`0.2 * 0.5`) vào mọi widget (kể cả khi chưa có bất kỳ phản hồi tường minh nào), đồng thời giữ tổng trọng số hiệu dụng trên `R + I` là `0.8` thay vì `1.0`. Kế hoạch gốc (`Ke_hoach_NCKH_Adaptive_Dashboard.md:138`) cho phép 1 trong 2 cách: *"dùng giá trị trung tính hoặc bỏ thành phần thiếu và chuẩn hóa lại tổng trọng số"*.
- **Expected behavior:** Giữ nguyên trung tính `0.5` (hợp lệ theo kế hoạch gốc) **NHƯNG** cần document rõ tác động + kiểm tra nhất quán với `MatchPercentage` (dòng 295 đang clamp cứng `50..99`).
- **Gap:** `MatchPercentage = Math.Clamp(FinalScore * 100, 50, 99)` làm sai lệch hiển thị độ khớp cho các widget có điểm thực `< 0.50` (đều hiện `50%`).
- **Mức độ nghiêm trọng:** **MEDIUM (P1)**
- **Đề xuất sửa:** Ghi rõ lựa chọn `E = 0.5` (tuân thủ kế hoạch gốc dòng 138, **không tự ý thay đổi công thức `A3 = 0.4R + 0.4I + 0.2E`**); nếu GVHD duyệt, điều chỉnh hiển thị `MatchPercentage` phản ánh đúng `FinalScore * 100` (clamp `0..100`) hoặc giữ nguyên với chú thích.
- **Acceptance criteria:** Công thức `A3 = 0.4R + 0.4I + 0.2E` giữ nguyên độ chính xác; unit test bao phủ cả `ExplicitScore == null` và `ExplicitScore != null`.
- **Dependencies:** Batch B (xác nhận với GVHD nếu muốn đổi sang renormalize).

### FIND-A-04 — MEDIUM (P1) — `GetRecommendations` không ánh xạ `ADMIN → LeadershipRoleId` như `Preview`/`Accept`
- **File path:** `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs`
- **Method / Line:** `GetRecommendations` (dòng 99–106) vs `PreviewRecommendationLayout` (dòng 200) & `AcceptRecommendation` (dòng 300)
- **Hiện trạng thực tế:** `GetRecommendations` truyền thẳng `roleId` của `ADMIN` (vốn không có dòng nào trong `WidgetRolePermissions`) nên tài khoản `ADMIN` nhận mảng `recommendations: []`, trong khi `Preview`/`Accept`/`DashboardController` đều dùng `effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId`.
- **Expected behavior:** Nhất quán chính sách ánh xạ `effectiveRoleId` giữa `GetRecommendations`, `GetRecommendationHistory`, `Preview` và `Accept`.
- **Gap:** Hành vi không đồng nhất khi tài khoản `ADMIN` kiểm thử Dashboard.
- **Mức độ nghiêm trọng:** **MEDIUM (P1)**
- **Đề xuất sửa:** Dùng cùng biểu thức `effectiveRoleId` tại `GetRecommendations` và `GetRecommendationHistory`.
- **Acceptance criteria:** `ADMIN` gọi `GET /api/recommendations` nhận đủ đề xuất thuộc phạm vi `LEADERSHIP`.
- **Dependencies:** Batch B.

### FIND-A-05 — LOW (P1) — `RecommendationCard` cho phép người tham gia tự đổi dropdown thuật toán (`A0–A3`, `POPULARITY`, `RECENCY_AWARE`) ngay trong phiên thực nghiệm
- **File path:** `frontend/src/components/widgets/RecommendationCard.tsx`
- **Component / Line:** `ALGORITHM_OPTIONS` (dòng 21–28), `selectedAlgorithm` (dòng 51)
- **Hiện trạng thực tế:** Mọi người dùng (kể cả thí sinh đang làm `D2` trong phiên thực nghiệm) đều thấy dropdown chọn thuật toán `A0/A1/A2/A3/POPULARITY/RECENCY_AWARE` và có thể tự đổi khỏi `A3` mặc định.
- **Expected behavior:** Trong phiên thực nghiệm đang chạy (`IN_PROGRESS`), thuật toán trên `D2` phải bị khóa theo cấu hình phiên (`A3` hoặc thuật toán được server chỉ định), tránh người tham gia tự đổi sang `A0`/`POPULARITY` làm hỏng dữ liệu `D2`.
- **Gap:** Nguy cơ thí sinh vô tình đổi thuật toán giữa chừng khi làm `D2`.
- **Mức độ nghiêm trọng:** **MEDIUM (P1)**
- **Đề xuất sửa:** Ẩn hoặc disable dropdown chọn thuật toán cho người tham gia thường khi có phiên thực nghiệm `IN_PROGRESS` (chỉ mở cho `ADMIN`/`LEADERSHIP` ở chế độ demo/nghiên cứu).
- **Acceptance criteria:** Thí sinh `STUDENT`/`LECTURER` trong phiên `D2` luôn chạy đúng thuật toán cấu hình của phiên (`A3`).
- **Dependencies:** Batch B + Batch C.
