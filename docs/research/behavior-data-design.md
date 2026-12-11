# Thiết kế Dữ liệu Hành vi, Hồ sơ Sở thích & Giả mã Thuật toán (O2 & O3)

> **Đồng bộ hóa:** Khớp chính xác với `InteractionsController.cs`, `RecommendationEngineService.cs`, `DashboardController.cs` và `DatabaseSeeder.cs` (Phase 4.3 + Stage 1).

---

## 1. Lược đồ Tín hiệu Tương tác (Event Schema & Trọng số)

### 1.1. Tín hiệu ngầm định (Implicit Feedback — `InteractionsController.cs`)

| Hành động (`ActionType`) | Điểm khởi tạo ($\Delta$) | Quy tắc làm sạch & ghi nhận |
|---|---:|---|
| `VIEW` | `+0.1` (+ thưởng thời lượng $\min(0.9,\; \text{dwellMs}/30000)$ nếu $\ge 3000\text{ms}$) | `DwellTimeMs` bị chặn trần tối đa `300.000 ms` (5 phút) ở cả Frontend và Backend; không gán chéo giữa các widget. |
| `CLICK` | `+1.0` | Loại trừ toàn bộ meta-UI actions (`PREVIEW_*`, `ACCEPT_*`, `REJECT_*`, `UNDO_LAYOUT`, `EXPERIMENT_TASK_*`). |
| `FILTER` | `+2.0` | Tín hiệu ý định khai thác dữ liệu mạnh. |
| `PIN` | `+3.0` | Chỉ cộng khi ghim (`isPinned = true`), không cộng khi bỏ ghim. |
| `MOVE` | `+1.0` | Kéo thả sắp xếp lại vị trí widget trong `D2`. |
| `HIDE` | `-2.0` | Sàn `ImplicitScore` tại `0.0` (chỉ giảm điểm tương tác đã tích lũy). |
| `SEARCH` *(bổ sung — chờ chốt `M-4`)* | `+1.5` | Tìm kiếm trong phạm vi widget. |
| `RESIZE` *(bổ sung — chờ chốt `M-4`)* | `+1.0` | Điều chỉnh kích thước widget trong `D2`. |

### 1.2. Tín hiệu tường minh (Explicit Feedback — `PreferencesController.cs` & `RecommendationsController.cs`)

- `LIKE`: `+3.0` (tương đương 5 sao); `DISLIKE`: `-3.0` (tương đương 1 sao); `RATING` $r \in \{1..5\}$: $(r - 3) \times 1.5 \in [-3.0, +3.0]$.
- `ACCEPT` đề xuất: `+1.5`; `REJECT` đề xuất: `-1.5` (kẹp trong $[-3.0, +3.0]$, hoàn nguyên đối xứng khi `UNDO`).
- **Quy tắc thiếu dữ liệu tường minh:** Khi `ExplicitScore == null`, chuẩn hóa về giá trị trung tính $E(u,w) = 0.5$ (**không bao giờ phạt âm**).

---

## 2. Công thức Mô hình hóa Sở thích & Xếp hạng (O2 & O3)

Với người dùng $u$, vai trò đã xác thực $r$ và widget $w$ nằm trong danh mục được phép của $r$:

$$
R(u,w) = \max\bigl(0.1,\; 1.0 - (\text{RolePriorityOrder}(r,w) - 1) \times 0.15\bigr)
$$

$$
I(u,w) = \text{clamp}\!\left(\frac{\text{ImplicitScore}(u,w)}{10.0},\; 0.0,\; 1.0\right)
$$

$$
E(u,w) = \begin{cases}
0.5 & \text{nếu } \text{ExplicitScore}(u,w) = \text{null} \\
\text{clamp}\!\left(\dfrac{\text{ExplicitScore}(u,w) + 3.0}{6.0},\; 0.0,\; 1.0\right) & \text{ngược lại}
\end{cases}
$$

- **Công thức chính (`A3` — Role-aware Hybrid Weighted Ranking):**
  $$S_{A3}(u,w) = 0.4 \cdot R(u,w) + 0.4 \cdot I(u,w) + 0.2 \cdot E(u,w)$$
- **Biến thể suy giảm theo thời gian (`RECENCY_AWARE`, half-life $T_{1/2} = 7$ ngày):**
  $$I_{\text{rec}}(u,w) = I(u,w) \cdot \exp\!\left(-\frac{\ln 2}{7} \cdot \Delta t_{\text{days}}\right),\quad S_{\text{rec}}(u,w) = 0.4 R + 0.4 I_{\text{rec}} + 0.2 E$$
- **Các cấu hình Ablation & Đối chứng:** `A0` ($R$), `A1` ($0.5R + 0.5I$), `A2` ($0.5R + 0.5E$), `POPULARITY` ($0.7 \cdot \text{PopNorm} + 0.3 R$).

---

## 3. Giả mã Thuật toán (Pseudocode — O2 & O3)

### 3.1. Thuật toán 1: Ghi nhận sự kiện & Cập nhật Hồ sơ Sở thích (O2)
```text
Algorithm 1: RecordInteractionAndUpdatePreference(u, r, w, action, dwellMs, metadata)
Input : Verified user u, verified role r, widget w, actionType, raw dwellMs, metadata
Output: Updated UserInteractions and UserPreferences (if consented and unfrozen)

1.  if u.ResearchConsent == false then
2.      return { recordedCount = 0, consentSkipped = true }     // Ethics Tracking Gate
3.  if w != null and not IsAllowed(r, w) then
4.      return 403 Forbidden                                     // Strict RBAC Guard
5.  safeDwell <- Clamp(dwellMs, 0, 300_000)                     // Outlier Cap (5 min)
6.  Persist UserInteraction(u, r, w, action, safeDwell, activeSessionId, currentCondition)
7.  if w == null or IsProfileFrozen(u) or IsMetaUiAction(metadata) then
8.      return
9.  delta <- LookupImplicitWeight(action, safeDwell)
10. pref.ImplicitScore <- max(0.0, pref.ImplicitScore + delta)
11. if action != VIEW and delta > 0 then pref.MeaningfulInteractionCount += 1
12. pref.PreferenceScore <- 0.5 * Clamp(pref.ImplicitScore / 10, 0, 1) + 0.5 * NormalizeExplicit(pref.ExplicitScore)
13. Save(pref)
```

### 3.2. Thuật toán 2: Xếp hạng Widget, Kiểm soát Cold-Start & Giải thích Trung thực (O3)
```text
Algorithm 2: RankWidgetsAndBuildSafeExplanation(u, r, algorithm, forceRefresh)
Input : Verified user u, verified role r, algorithm in {A0, A1, A2, A3, RECENCY_AWARE, POPULARITY}
Output: Ranked widget recommendations with faithful explanations (or cold-start fallback)

1.  W_allowed <- GetActivePermittedWidgets(r)                   // Never exceed RBAC
2.  C <- BuildCandidates(u, r, W_allowed, UserPreferences, UserInteractions)
3.  if not forceRefresh and algorithm in {A1, A2, A3, RECENCY_AWARE} then
4.      if TotalMeaningful(C) < 2 and HasAnyExplicit(C) == false then
5.          return EmptyBatch(isColdStart = true)               // Stay on D1 baseline
6.  for each c in C do
7.      R <- max(0.1, 1.0 - (c.RolePriorityOrder - 1) * 0.15)
8.      I <- Clamp(c.RawImplicitScore / 10.0, 0.0, 1.0)
9.      E <- (c.RawExplicitScore == null) ? 0.5 : Clamp((c.RawExplicitScore + 3.0) / 6.0, 0.0, 1.0)
10.     S <- ComputeAlgorithmScore(algorithm, R, I, E, c.LastInteractedAt, c.RoleGlobalCount)
11.     reason <- GenerateFaithfulReason(c, R, I, E, S)         // Strictly reflects actual drivers
12.     matchPct <- Round(Clamp(S * 100.0, 0.0, 100.0))         // Honest 0..100% scale
13. Sort C descending by Round(S, 6), tie-break by RolePriorityOrder ASC, WidgetCode ASC
14. if ActiveSession.ShowExplanations == false (D2_OFF) then
15.     Redact(reason, S, R, I, E, matchPct) in API response    // Keep full scores in DB only
16. return RankedBatch(C)
```
