# QD-2 — ĐẶC TẢ KỸ THUẬT TRỌNG SỐ TƯƠNG TÁC (`M-4` — `PA-D`)

- **Dự án:** AdaptiveDashboardResearch
- **Ngày xuất bản:** 2026-12-23 (UTC+7)
- **Trạng thái đặc tả:** **`APPROVED BY GVHD (2026-12-23) — CONDITIONAL ON STEP-6 REPLAY VERIFICATION (V1a–V4)`**
- **Trạng thái triển khai:** Giữ nguyên 8 trọng số production trên Live PILOT (`AlgorithmVersion = A3-HYBRID_WEIGHTED`); script offline replay sensitivity và 3 biện pháp bảo vệ Pre-Main thuộc **BƯỚC 5 (Pre-Main)**.

---

## 1. Quyết định Cốt lõi (`PA-D`)

- **Phương án chốt nội bộ:** **`PA-D — Minh bạch hóa 8 trọng số hiện hành và Offline Weight Sensitivity Analysis`**.
- **Chính sách đóng băng & chống p-hacking:**
  - Giữ nguyên cấu hình 8 trọng số hiện hành cho **Pilot** và **Main** (nếu không phát hiện lỗi nghiêm trọng cần sửa trước Main).
  - Tuyệt đối **không** điều chỉnh trọng số sau khi đã quan sát kết quả Pilot (dữ liệu Pilot 5–8 người chỉ dùng kiểm chứng khả năng tái dựng kỹ thuật `W_BASE` parity / pipeline sanity).
  - Giải thích minh bạch trong báo cáo: đây là **tham số thiết kế có căn cứ (design parameters)**, không phải trọng số đã được chứng minh tối ưu toàn cục.
  - Nếu bất kỳ thay đổi trọng số nào được GVHD phê duyệt sau này, bắt buộc tăng `AlgorithmVersion` và **không gộp mẫu** giữa hai phiên bản.

---

## 2. Bảng 8 Trọng số Production & Đối chiếu Frontend–Backend (3 Tầng Minh Bạch)

Công thức chuẩn hóa Implicit Score hiện hành (`InteractionsController.cs:835-848`, `RecommendationEngineService.cs:169-173`):
- Dwell bonus cho `VIEW`: chỉ áp dụng khi `dwellMs >= 3000 ms`, $\text{dwellBonus} = \min(0.9,\; \text{dwellMs} / 30000)$, trần `DwellTimeMs = 300000 ms`.
- Sàn `ImplicitScore = 0.0`; chuẩn hóa $I(u,w) = \text{Clamp}(\text{ImplicitScore}(u,w) / 10.0,\; 0.0,\; 1.0)$.
- Loại hoàn toàn `LIKE`/`DISLIKE` (chỉ đi vào `ExplicitScore`) và mọi `IsMetaUiAction`.

| Tương tác | Trọng số Backend | Hiện trạng phát sinh từ Frontend & Cập nhật `UserPreferences` (`FACT`) |
|---|---:|---|
| `VIEW` | `+0.1` + dwell bonus $\le +0.9$ | Hiện phát ở cấp `DASHBOARD_CONTAINER`, chưa gắn `widgetCode` → **dormant ở cấp widget trên UI hiện hành**. |
| `CLICK` | `+1.0` | Có `widgetCode` hợp lệ (từ `WidgetWrapper` và một số nút bên trong widget) → **tác động thực**. |
| `FILTER` | `+2.0` | Chỉ phát ở 4 widget `W02, W03, W04, W06` → **tác động thực nhưng có affordance asymmetry**. |
| `SEARCH` | `+1.5` | Tìm kiếm toàn cục từ Header, gửi `widgetId = null` → **dormant ở cấp widget trên UI hiện hành**. |
| `PIN` | `+3.0` | Có `widgetCode` hợp lệ khi ghim trong `D2` → **tác động thực**. |
| `MOVE` | `+1.0` | Có `widgetCode` hợp lệ trong `D2`, chưa phân biệt hướng kéo lên/xuống → **tác động thực**. |
| `RESIZE` | `+1.0` | Có `widgetCode` hợp lệ trong `D2`, chưa phân biệt phóng to/thu nhỏ → **tác động thực**. |
| `HIDE` | `-2.0` | Có `widgetCode` hợp lệ trong `D2`, bị sàn `ImplicitScore = 0.0` (không tạo điểm âm) → **tác động thực có chặn dưới**. |

*(Công bố bắt buộc: Không gọi đây là "8 tín hiệu đều được kích hoạt đầy đủ trên UI"; luôn phân biệt 3 tầng: Backend hỗ trợ ↔ Frontend phát sinh ↔ có `widgetCode` hợp lệ thực sự cập nhật `UserPreferences`.)*

---

## 3. Bốn Cấu hình Offline Weight Sensitivity Analysis (Chạy trên Dữ liệu **MAIN** Đã Đóng Băng)

| Cấu hình | Định nghĩa khóa cứng | Diễn giải khoa học chính xác |
|---|---|---|
| **`W_BASE`** | 8 trọng số hiện hành, dwell bonus ON, floor `0`, chuẩn hóa `/10` | Đường cơ sở tái hiện chính xác production `A3`. |
| **`W_CORE6`** | `SEARCH = 0`, `RESIZE = 0`, giữ 6 trọng số còn lại, dwell bonus ON, floor `0`, `/10` | Vì `SEARCH` đang dormant ở cấp widget (`widgetId = null`), trên log UI hiện hành **`W_CORE6` chủ yếu kiểm tra ảnh hưởng của `RESIZE`**, không tuyên bố là phép đo thuần túy tác động của việc giảm từ 8 xuống 6 tín hiệu. |
| **`W_UNIFORM`** | **Tắt dwell bonus**; mọi tương tác dương (`VIEW`, `CLICK`, `FILTER`, `SEARCH`, `PIN`, `MOVE`, `RESIZE`) $= +1.0$; `HIDE = -1.0`; floor `0`; `/10` | Kiểm tra độ nhạy khi loại bỏ trọng số phân cấp và dwell bonus. |
| **`W_CAP20`** | **Định danh: `Implicit Scale Sensitivity (C = 20)`** — giữ 8 trọng số hiện hành + dwell bonus, floor `0`, chuẩn hóa **`/20`** | Công bố rõ vừa nới trần bão hòa ($10 \to 20$) vừa giảm một nửa độ dốc Implicit ($\beta / C$) trên vùng tuyến tính; **bắt buộc báo cáo thêm tỷ lệ `(Session, Widget)` có `ImplicitScore > 10` trong `W_BASE`**. |

- **Cố định `R(u,w)` & `E(u,w)` qua `R_E_snapshot`:** Lấy từ `Recommendations.ContextMetadata.{roleScore, explicitScore}` của batch `A3` hợp lệ tại `D2_EVALUATION` (định danh đầy đủ `BatchId`, `ExperimentSessionId`/`ExperimentSessionCode`, `CreatedAtUtc`, `AlgorithmVersion`, `RoleCode`, `WidgetCode`, `roleScore`, `explicitScore`, `SHA-256`). Tuyệt đối **không** tự dựng lại `E(u,w)` từ `RecommendationFeedbacks` bị ghi đè tại chỗ.
- **Provenance `RolePriorityOrder` (`ISS-09`):** Chỉ đưa `RolePriorityOrder` vào snapshot khi có nguồn lịch sử chứng minh được; nếu không có, ghi `HistoricalRolePriorityOrderStatus = UNVERIFIABLE` (cấm lấy bảng `WidgetRolePermissions` hiện tại làm chân lý lịch sử). Phân biệt **Within-session batch invariance failure** (`STOP S-7`) với **Current catalog drift** (`WARNING W-5`).
- **Tách 2 trục GT & 3 Cohort cố định theo `W_BASE`:** Đánh giá tách biệt Primary GT (hướng `3A`) và Secondary GT (`User–Widget`); xác định 3 cohort ở cấp `Participant–ExperimentSession` **một lần duy nhất theo `W_BASE`** và giữ nguyên thành viên cohort trên cả 4 cấu hình. Báo cáo đồng thời `NDCG@K`, `Precision@K`, `MRR@K`, `Kendall's tau`, `Spearman's rho`, chênh lệch so với `W_BASE` và số mẫu hợp lệ (cấm kết luận chất lượng ranking chỉ từ rank correlation).

---

## 4. Kiểm chứng Offline Replay (`V1a–V4`) & Canonical JSON `qd2-canon-v1.0`

| Lớp kiểm chứng | Yêu cầu PASS (Đề xuất giao thức kiểm thử — chưa thực thi) |
|---|---|
| **`V1a`** | Raw `ImplicitScore` parity (khi có nguồn `UserPreferences` đủ điều kiện đối chiếu), sai số $\le 10^{-6}$. |
| **`V1b`** | Normalized `ImplicitScore` parity ở độ chính xác 4 chữ số thập phân (khớp `ContextMetadata.implicitScore`). |
| **`V2a`** | Production `FinalScore` parity, tái hiện chính xác độ chính xác và phép làm tròn `RoundToEven(..., 4)` của production. |
| **`V2b`** | Sensitivity replay: cố định `R(u,w)` và `E(u,w)` từ `R_E_snapshot`, chỉ thay đổi `I(u,w)` theo từng cấu hình `W_*` (ghi nhận giới hạn nếu historical tie-break `RolePriorityOrder` là `UNVERIFIABLE`). |
| **`V3`** | **Exact Ranking Order:** So sánh trực tiếp danh sách `WidgetCode` từ Rank 1 đến Rank $K$ khớp 100% (không chỉ dùng Kendall's $\tau$). |
| **`V4` (`S-2`)** | **Determinism (`qd2-canon-v1.0`):** Tách `canonical_replay_output.json` (chỉ dữ liệu tất định) khỏi `run_metadata.json` (wall-clock, hostname, PID, path). Quy tắc duy nhất: pre-check cấm `NaN`/`±Infinity`, `RoundToEven` 8 chữ số thập phân cố định (không dùng ký pháp khoa học), chuẩn hóa `-0.0 -> 0.0`, `sort_keys=true`, `ensure_ascii=false`, post-check bằng **RFC 8259 JSON number tokenizer** (không dùng substring search). Hai lần chạy độc lập phải cho cùng `SHA-256`. |

---

## 5. Quản trị Lỗi Replay (`STOP / EXCLUDE / WARNING / DESCRIPTIVE ONLY`)

- **`STOP` (`S-1` → `S-7`):** `S-1` (`W_BASE` fail `V1–V3`), `S-2` (fail `V4` / `qd2-canon-v1.0`), `S-3` (Replay Entry Assertion phát hiện bản ghi `IsResearchEligible != true` lọt sau Consent Gate — không STOP vì dòng ngoài phiên trong bảng thô), `S-4` (sai SHA-256 snapshot GT QD-1), `S-5` (lệch `AlgorithmVersion` trộn mẫu), `S-6` (tỷ lệ loại trừ phiên hoàn thành vượt 10%: `|E1 ∪ E2 ∪ E3 ∪ E4| / N_COMPLETED > 10%`, mỗi phiên đếm 1 lần với ưu tiên mã chính `E-4 > E-1 > E-3 > E-2`, Attrition Log giữ đủ mọi mã phụ), `S-7` (Within-session batch invariance failure của `roleScore`/`explicitScore`).
- **`EXCLUDE` (`E-1` → `E-4`):** `E-1` (thiếu `ProfileFrozenAt` / mốc đóng băng), `E-2` (race condition vùng `±5s` quanh freeze được xác minh gây lệch parity `UserPreferences`), `E-3` (`POST /api/preferences/reset` làm mất khả năng tái tạo lịch sử — `PreferencesController.cs:81-109` không ghi log vào `UserInteractions`), `E-4` (Consent Violation / mid-session opt-out trong phiên nghiên cứu).
- **`WARNING` (`W-1` → `W-5`):** `W-1` (tương tác hợp lệ từ `D0`/`D1` trước `D2` đã cập nhật `UserPreferences` — phải đưa vào replay `W_BASE` nếu đã tác động production), `W-2` (affordance asymmetry `FILTER` 4 widget & dormant `VIEW`/`SEARCH`), `W-3` (`HIDE` bị sàn `0.0`), `W-4` (cảnh báo heuristic race condition `±5s` nhưng parity vẫn đạt), `W-5` (Current catalog drift của `WidgetRolePermissions` so với snapshot lịch sử).
- **`DESCRIPTIVE ONLY` (`D-1`, `D-2`):** Khi `paired_n < 5` (`min_paired_n >= 5` chỉ là ngưỡng kỹ thuật tối thiểu, không chứng minh statistical power; kiểm định suy luận tuân thủ **QD-5**).

---

## 6. Hạng mục Bắt buộc Trước Main Study (BƯỚC 5 — ĐÃ PHÊ DUYỆT 23/12/2026, CHƯA TRIỂN KHAI)

1. Lưu **immutable freeze snapshot** của `UserPreferences` ngay tại `FreezeD2Profile`.
2. Chặn hoặc ghi audit log nguyên tử cho `POST /api/preferences/reset` khi phiên đang hoạt động/đã freeze.
3. Cô lập cập nhật `UserPreferences` chỉ trong pha **`D2_LEARNING`** (không cập nhật từ `D0`/`D1`).
4. Triển khai script offline sensitivity replay (`W_BASE`, `W_CORE6`, `W_UNIFORM`, `W_CAP20`) và chạy kiểm chứng `V1a–V4` trước khi đóng băng RC; chạy phân tích Sensitivity chính thức ở **BƯỚC 7 trên dữ liệu MAIN**.
