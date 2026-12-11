# PHASE 4.0 — ALGORITHM AUDIT (NỘI DUNG NGHIÊN CỨU 3)

**Câu hỏi cốt lõi:** Thuật toán đang chạy thực sự là gì — không phải thuật toán được đặt tên là gì.

**Kết luận ngắn:** Hệ thống hiện tại là **Weighted Ranking heuristic (6 nhánh) thuần C#** với công thức A3 **triển khai đúng** `S = 0.4R + 0.4I + 0.2E`. **KHÔNG có SASRec, KHÔNG có RoleAwareSASRec, KHÔNG có GRU4Rec, KHÔNG có bất kỳ mô hình học máy nào.**

---

## D1. ROLE PROFILE — ĐẠT (PASS)

| Yếu tố | Kết quả | Bằng chứng |
|---|---|---|
| Nguồn role | JWT claims (đã ký) + re-verify DB mỗi request; role được chuẩn hóa alias (`LEADER`→`LEADERSHIP`...) | `Program.cs:141-191`, `TokenRevocationService.cs:64-157` |
| RolePriority | Lưu trong `WidgetRolePermissions.RolePriorityOrder` (unique per Widget+Role), seed theo chuẩn: Leadership P1-P6, Lecturer P1-P7, Student P1-P6 | `WidgetEntities.cs:35-53`, `DatabaseSeeder.cs:176-200` |
| Công thức R | `R(u,w) = max(0.1, 1.0 − (order−1)×0.15)` → P1=1.00, P2=0.85, ..., P7+=0.10 | `RecommendationEngineService.cs:139-143` (đã kiểm chứng trực tiếp) |
| Widget ngoài quyền bị loại trước Ranking? | **CÓ** — filter `RoleId == roleId && IsAllowed && Widget.Status == ACTIVE` chạy TRƯỚC khi tính điểm | `RecommendationEngineService.cs:331-336` |
| Truyền RoleId giả? | **KHÔNG THỂ** — không endpoint nào nhận RoleId từ client; `SaveLayoutRequest.Role` bị reject nếu khác role đã xác thực | `DashboardController.cs:440-450` |
| Khác biệt Role Priority vs User Preference | Đúng thiết kế: R từ bảng role-permission (tĩnh theo role), P từ `UserPreferences` (động theo hành vi) | — |

⚠ **Bất nhất ADMIN:** preview/accept/layout/preference/experiment map ADMIN→LEADERSHIP, nhưng `GET /recommendations` và interactions KHÔNG map → ADMIN nhận batch rỗng (seed không có permission ADMIN) và 403 khi tương tác widget. (`RecommendationsController.cs:99-104` vs `:200`, `InteractionsController.cs:130` vs `PreferencesController.cs:30`)

## D2. INTERACTION TRACKING — PARTIAL

### Bảng event thực tế (đã kiểm chứng trực tiếp `InteractionsController.cs:664-677`)

| Event | Trọng số thực tế | Tham chiếu đề cương | Ghi chú |
|---|---|---|---|
| VIEW | +0.1 | +0.1 ✓ | + bonus dwell ≥3s tối đa +0.9 (`:680-683`) |
| CLICK | +1.0 | +1.0 ✓ | |
| FILTER | +2.0 | +2.0 ✓ | |
| SEARCH | +1.5 | (không có trong đề cương) | thêm mới |
| PIN | +3.0 | +3.0 ✓ | |
| MOVE | +1.0 | (DRAG +1) ≈ | thay cho DRAG |
| RESIZE | +1.0 | (DRAG +1) ≈ | thay cho DRAG |
| HIDE | −2.0 | −2.0 ✓ | |
| LIKE | +3.0 | explicit | **bị tính 2 lần** (B-09) |
| DISLIKE | −3.0 | explicit | **bị tính 2 lần** (B-09) |

### Kiểm tra chi tiết

| Yêu cầu | Kết quả | Bằng chứng |
|---|---|---|
| Ghi xuống DB thật | ✓ bảng `UserInteractions` | `InteractionsController.cs:103-206` |
| UserId từ claims | ✓ | `InteractionsController.cs:130` (`GetVerifiedUserAndRoleAsync`) |
| WidgetId kiểm tra quyền | ✓ 403 nếu widget không thuộc role; ⚠ code không tồn tại → vẫn ghi event với `WidgetId=null` | `:133-149` |
| Timestamp | ⚠ `OccurredAt` lấy từ client (chỉ chặn tương lai >5 phút, KHÔNG chặn backdate); `ReceivedAt` server UTC | `:177`, `ApplicationDbContext.cs:195-196` |
| Session + condition thực nghiệm | ❌ **KHÔNG có `ExperimentSessionId`** — `SessionId` chỉ là analytics session client; `DashboardMode` do client khai báo, không đối chiếu session | `BehaviorAndPreferenceEntities.cs:8-49` |
| Chống trùng | ⚠ duplicate guard theo `(UserId, SessionId, ClientSequence)` chỉ khi có ClientSequence; **không có unique index DB** → race | `:154-175` |
| Event giả từ frontend | ⚠ frontend bắn event không điều kiện; log accept/reject/preview bằng CLICK/VIEW → **làm nhiễm tín hiệu implicit** (B-13) | `DashboardContext.tsx:621-664`, `RecommendationCard.tsx:110,171` |
| Dwell time bất thường | ❌ không kiểm soát (client tự gửi `DwellTimeMs`) | `:42-50` |
| Event thiếu metadata | ⚠ chấp nhận `WidgetId=null` thay vì reject | `:133-149,179-191` |

**Event ảnh hưởng Preference:** tất cả 10 loại (qua `UpdatePreferenceScoreAsync`). **Chỉ lưu log:** không có loại nào chỉ log.

## D3. USER PREFERENCE MODELING — PARTIAL

### Công thức thực tế (đã kiểm chứng)

```
Implicit raw:  I_raw(u,w) = max(0, I_raw + delta_event)        — không âm, KHÔNG giới hạn trên, KHÔNG decay
Normalize:     I(u,w) = clamp(I_raw / 10, 0, 1)                — bão hòa tại I=1 khi I_raw ≥ 10
Explicit raw:  E_raw ∈ [−3, +3]  (LIKE +3, DISLIKE −3, RATING (r−3)×1.5, clamp)
Normalize:     E(u,w) = (E_raw + 3)/6 ∈ [0,1];  E = 0.5 (neutral) khi thiếu feedback
PreferenceScore (hiển thị/lưu) = 0.5·I + 0.5·E                — KHÁC với công thức ranking!
```
Bằng chứng: `InteractionsController.cs:647-728`, `PreferencesController.cs:165-243`, `RecommendationEngineService.cs:145-158`.

### Đối chiếu yêu cầu

| Kiểm tra | Kết quả |
|---|---|
| Trọng số implicit đúng tham chiếu | ✓ (bảng D2) |
| Explicit feedback | ⚠ chỉ LIKE/DISLIKE/RATING qua endpoint feedback; **Accept/Reject KHÔNG cập nhật preference** (B-11) |
| Normalization + giới hạn [0,1] | ✓ ở mức normalize (clamp); raw không giới hạn nhưng bão hòa |
| Decay | ❌ trong A1/A2/A3 **không có**; chỉ RECENCY_AWARE có (half-life 7 ngày, `RecommendationEngineService.cs:56,240-249`) |
| Cold start | ✓ thiết kế: `I=0`, `E=0.5`, `PreferenceScore=0.25`; có test (`RecommendationEngineP5Tests.cs:260-273`) |
| Missing feedback ≠ negative | ✓ (E=0.5 neutral ≠ E=0 khi dislike) — nhưng ⚠ A3 không chuẩn hóa lại trọng số khi thiếu E (xem D4) |
| Negative feedback | ⚠ implicit floor tại 0 → HIDE/DISLIKE từ trạng thái 0 không tạo tín hiệu âm |
| Update sau event | ✓ lưu `UserPreferences` (unique `UserId+RoleId+WidgetId`) |
| Chỉ tồn tại frontend? | ❌ — lưu backend thật |
| Tính từ dữ liệu giả? | ❌ — từ event thật (nhưng event có thể bị nhiễm bởi chính UI đánh giá, B-13) |
| Lỗi tính toán | B-09 (LIKE/DISLIKE double-count: frontend gửi cả 2 kênh `DashboardContext.tsx:697-706`); 2 loại "reset" không tương đương (feedback RESET chỉ xóa explicit, `/preferences/reset` xóa cả 2) |

## D4. RANKING ENGINE — CÔNG THỨC ĐÚNG (A3), CÒN NHIỀU HẠN CHẾ

### Công thức thực tế 6 nhánh (đã kiểm chứng trực tiếp `RecommendationEngineService.cs:188-289`)

| Nhánh | Công thức | Ghi chú |
|---|---|---|
| A3 (mặc định) | **S = 0.4R + 0.4I + 0.2E** | ĐÚNG mô hình nghiên cứu; hằng số compile-time `:53-55` |
| A0 | S = R | role-only |
| A1 | S = 0.5R + 0.5I | |
| A2 | S = 0.5R + 0.5E | |
| POPULARITY | S = 0.7·pop + 0.3·R (pop = tỷ lệ trên max interaction count của role; fallback S=R khi cold start) | |
| RECENCY_AWARE | S = 0.4R + 0.4·(I×e^(−λ·days)) + 0.2E, λ=ln2/7 (half-life 7 ngày) | |

### Kiểm tra 10 mục yêu cầu

| # | Kiểm tra | Kết quả | Bằng chứng |
|---|---|---|---|
| 1 | Công thức triển khai thật? | ✓ A3 đúng từng hệ số; có unit test khóa công thức | `RecommendationEngineService.cs:256-260`, `Phase1UnitTests.cs` |
| 2 | Trọng số thực sự được dùng? | ✓ (hằng số private — **không cấu hình được** khi chạy, phải rebuild) | `:53-55` |
| 3 | Thiếu Explicit Feedback? | ⚠ E=0.5 cố định; **KHÔNG chuẩn hóa lại trọng số** → widget không có feedback nhận +0.10 nền | `:150-158` |
| 4 | Chuẩn hóa lại trọng số? | ❌ KHÔNG | — |
| 5 | Widget chưa từng tương tác? | ✓ I=0 (cold start có kiểm thử) | `RecommendationEngineP5Tests.cs:260-273` |
| 6 | Loại widget không đủ quyền trước Ranking? | ✓ | `:331-336` |
| 7 | Deterministic? | ✓ sort theo score(6 chữ số) → RolePriorityOrder → WidgetCode | `:285-289` |
| 8 | Tie-breaking? | ✓ (2 mức thenBy) | `:287-288` |
| 9 | Widget bắt buộc/ghim? | ⚠ **KHÔNG có boost trong điểm**; mandatory chỉ dùng cho explanation; pin chỉ ảnh hưởng qua event PIN (+3); bảo vệ bắt buộc/ghim nằm ở tầng layout, không phải ranking | `:270-273` |
| 10 | Giải thích được vì sao xếp cao? | ⚠ explanation template rule-based, chứa giá trị R/I/E thật nhưng nhánh chọn lý do là heuristic (có FILTER → nhấn mạnh FILTER dù R chiếm ưu thế) | `:262-277` |

### Lỗi ranking đã xác nhận

| ID | Lỗi | Chi tiết |
|---|---|---|
| AL-01 | `MatchPercentage = clamp(score×100, 50, 99)` — score 0.14 cũng hiện "50%" | `RecommendationEngineService.cs:295,404` |
| AL-02 | A3 không có decay — "Recency-aware" chỉ là nhánh riêng, KHÔNG thuộc công thức hybrid chính | `:256-260` |
| AL-03 | Implicit bão hòa /10: 10 click = 1000 click (I=1.0) | `:147` |
| AL-04 | Cold start RECENCY_AWARE: không tương tác → decayFactor=0 (giống decay vô hạn) — không phân biệt được "chưa dùng" và "dùng từ rất lâu" | `:242-248` |
| AL-05 | Cache batch PENDING không kiểm tra lại quyền/status widget hiện tại → trả kết quả cũ khi quyền đổi | `:349-422` |
| AL-06 | POPULARITY đếm cả tương tác của chính user + không decay → vòng lặp tự củng cố | `:457-462,199-205` |
| AL-07 | Ranking luôn trả `Mode=D2` bất kể chế độ layout — thiết kế lạ (không nhận mode) | `:534-540`, `recommendationService.ts:15-20` |

## D5. RECENCY-AWARE RANKING

- Công thức: `decayFactor = e^(−λ·daysElapsed)`, λ = ln(2)/7 → **half-life 7 ngày** ✓ (`RecommendationEngineService.cs:56,245-246`).
- Timestamp: `LastInteractedAt` UTC server-side (`InteractionsController.cs:705,723`); reference time UTC ✓.
- Sự kiện tương lai: `daysElapsed = max(0, ...)` ✓ chặn âm.
- Thiếu timestamp: `LastInteractedAt=null` → decayFactor = 0 (AL-04).
- Ảnh hưởng: decay chỉ áp lên I trong nhánh RECENCY_AWARE; E và R không decay.
- Tái lập: deterministic ✓ (không random trong công thức; chỉ RecommendationId random nhưng không ảnh hưởng thứ tự).
- **Đối chiếu Weighted vs Recency-aware:** 2 nhánh độc lập, đều dùng chung R/E; khác biệt đúng bản chất (decay I). Recency-aware chưa có unit test riêng? — có (Phase1UnitTests kiểm half-life 7 ngày theo báo cáo agent 3).

## D6. LAYOUT RECOMMENDATION — PARTIAL

| Bước | Trạng thái | Bằng chứng |
|---|---|---|
| Ranking ảnh hưởng thứ tự widget? | ⚠ CHỈ TRONG PREVIEW — xếp theo score khi user bấm "Xem trước"; **layout D2 mặc định = baseline giống D1 (RolePriorityOrder), KHÔNG thích ứng tự động** | `RecommendationsController.cs:767-814`; `DashboardController.cs:258-272` |
| Tạo Layout Recommendation? | ✓ khi Accept → `DashboardLayouts` version mới `AI_ADAPTATION`, `ParentLayoutId` nối version trước | `RecommendationsController.cs:439-468` |
| Giữ widget bắt buộc? | ✓ (ép visible trong preview; cấm ẩn khi save) | `:653-668,792-793`, `DashboardController.cs:515-550` |
| Giữ widget pin? | ✓ trong preview AI (giữ nguyên vị trí/kích thước); ⚠ save thủ công **không bảo vệ pin** (client có thể bỏ pin) | `:748-761` |
| Loại widget không quyền? | ✓ (preview chỉ lấy widget permitted active) | `:593-602` |
| Xử lý xung đột kích thước/vị trí? | ⚠ AI preview: first-fit 12 cột ✓; save thủ công: clamp từng trục nhưng **không kiểm tra chồng lấn, không kiểm tra PosX+Width≤12** | `:786-814`, `DashboardController.cs:528-531` |
| Version layout? | ✓ versioned + unique active per (user, role, mode) | `ApplicationDbContext.cs:325-331` |
| Preview? | ✓ (không persist, không tăng version) | `RecommendationsController.cs:257-290` |
| Accept/Reject? | ✓ (nhưng B-11, B-12) | `:293-574` |
| Undo? | ✓ layout undo (reactivate ParentLayoutId); ❌ **không có undo cho quyết định accept/reject** | `DashboardController.cs:606-694` |
| Tự dịch chuyển bất ngờ? | ✓ không — chỉ thay đổi khi Accept | — |
| Áp dụng sai người dùng? | ✓ ownership check UserId; ⚠ không check RoleId (SEC-03) | `:230,317-323,524` |

**Chuỗi liên kết:** Ranking → Preview (✓) → Accept (✓) → Save (✓) → Undo (✓ cho layout, ❌ cho quyết định) — **chuỗi tồn tại nhưng D2 không tự động áp dụng ranking**; người dùng phải chủ động. Điều này làm yếu đi bản chất "thích ứng" của D2.

## D7. EXPLANATION — PARTIAL

| Yêu cầu | Kết quả |
|---|---|
| Sinh từ đâu? | Template rule-based trong vòng lặp ranking, chèn giá trị thật R/I/E (`RecommendationEngineService.cs:199-277`) |
| Dựa trên score thực tế? | ✓ phần nào — chứa giá trị số thật; ❌ nhánh lý do chọn theo điều kiện heuristic (có FILTER là nhấn FILTER dù R trội), **không phải decomposition đóng góp từng feature** |
| Template cố định? | ⚠ nửa động nửa tĩnh — không phải bịa số, nhưng không phải attribution thật |
| Hiển thị khi xem đề xuất? | ✓ trong RecommendationCard khi `showExplanations` (default true) | 
| Lưu explanation + algorithm version? | ✓ `RecommendationReason` + `ModelVersion` (vd `A3-HYBRID_WEIGHTED`) lưu trong bảng `Recommendations`; ⚠ không có bảng explanation riêng, feedback đánh giá KHÔNG snapshot text |
| D2 không Explanation | ⚠ `ShowExplanations` chỉ ẩn UI — **ranking/layout/preview hoàn toàn giống D2 có Explanation**; API vẫn trả và lưu `reason`. Hai biến thể chưa được thiết kế như điều kiện thực nghiệm độc lập |

## D8. KẾT LUẬN NHÃN THUẬT TOÁN

| Thuật toán | Trạng thái |
|---|---|
| **A0/A1/A2/A3 (Weighted Ranking)** | **Implemented** — đúng công thức, có test |
| **POPULARITY** | **Implemented** (heuristic tần suất) |
| **RECENCY_AWARE** | **Implemented** (decay nửa chu kỳ 7 ngày trên I) |
| **SASRec** | **NOT IMPLEMENTED** — chỉ là hằng số legacy (`DomainConstants.cs:93-97`), comment rõ "chỉ giữ tương thích DB cũ, không gán cho run mới"; test xác nhận alias bị reject (`Phase1UnitTests.cs:71-76`) |
| **RoleAwareSASRec** | **NOT IMPLEMENTED** — còn xuất hiện trong: backup SQL cũ, dữ liệu session seed cũ (`EXP_P001` có `ModelEvaluated=RoleAwareSASRec`), mapping legacy trong `data_cleaner.py:74-76`; **dữ liệu cũ còn mang nhãn sai này** |
| **GRU4Rec** | **NOT IMPLEMENTED** — legacy constant |
| **"Hybrid Ranking"/"Weighted Ranking"** | Là tên gọi đúng của family A1/A2/A3 hiện tại |
| **M11 Learning-to-Rank, M12 LLM Explanation** | **NOT IMPLEMENTED** (docs Phase 3.7 tự ghi nhận) |

**Yêu cầu xử lý:** (1) README còn ghi "thuật toán AI"/"Role-aware Adaptive Dashboard" — sai bản chất, cần sửa; (2) dữ liệu seed/backup cũ mang `RoleAwareSASRec` cần chuẩn hóa hoặc ghi chú rõ là dữ liệu lịch sử; (3) `ExtractConsentedSasRecSequenceAsync` (`AdaptiveDashboardDomainService.cs:375-380`) là helper xuất sequence cho tương lai — không phải model, cần tránh hiểu nhầm.

## D9. AI-SERVICE — KHÔNG PHẢI AI SERVICE

- 6 file Python: connect read-only, extract 16 bảng, clean/normalize, 10 checks, export CSV/JSON/MD. **Không model architecture, không training pipeline, không checkpoint, không inference, không NDCG/Precision.**
- Backend **không gọi** ai-service (không HTTP, không subprocess); compose đặt profile `tools`, không port.
- `numpy/scipy` khai báo trong `requirements.txt` nhưng không import.
- **Verdict: misnamed module** — thực chất là "experiment data pipeline", không phải AI service.
