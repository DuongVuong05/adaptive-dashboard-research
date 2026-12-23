# QD-3 — ĐẶC TẢ KỸ THUẬT HỢP NHẤT: RANKING & `D2_OFF` (`FIND-A-03` — `PATCH 6 FINAL`)

- **Dự án:** AdaptiveDashboardResearch
- **Ngày xuất bản:** 2026-12-23 (UTC+7)
- **Phạm vi hợp nhất:** Bao gồm toàn bộ đặc tả gốc **QD-3**, **Patch 1 (`FIX-01..04`)**, **Patch 2 (`FIX-05..09`)**, **Patch 3 (`FIX-10..14`)**, **Patch 4 (`FIX-15..21`)**, **Patch 5 (`P5-01..07`)** và **Patch 6 (`P6-01..06`)**.
- **Trạng thái đặc tả:** **`APPROVED BY GVHD (2026-12-23) — CONDITIONAL ON 8 SOURCE CONTRACT CONFIRMATIONS & V3 EXECUTION`** *(đã phê duyệt `QD-3a/b/c`, gói 5 kiểm soát Pre-Main, ngưỡng `θ_vis = 0.50`, `θ_dur = 1000 ms`, và phương án hiển thị `M-1` Top-4 đồng bộ 3 tầng)*
- **Trạng thái kiểm chứng & triển khai:** Live PILOT **đóng băng nguyên trạng** (`NOT CHANGED`); **`V3-01 → V3-10` = `0/10 NOT EXECUTED`**; **8 hạng mục Source Contract = `NEEDS SOURCE CONTRACT CONFIRMATION`**; **Cross-FIX Audit = `SPECIFICATION-LEVEL CONSISTENCY REVIEWED`**.

---

## 1. Quyết định Cốt lõi (`QD-3a`, `QD-3b`, `QD-3c`)

### 1.1. `QD-3a` (`PA1`) — Công thức `A3` và 3 Tầng `ExplicitScore` (`FIX-10`, `FIX-21`)
- Giữ nguyên công thức `A3`:
  $$S_{\text{raw}}(u,w) = 0.4 \cdot R(u,w) + 0.4 \cdot I(u,w) + 0.2 \cdot E(u,w)$$
  với $R \in [0.1, 1.0]$, $I \in [0.0, 1.0]$; khi `ExplicitScore` đầu vào thuật toán là `null` theo QD-1 → dùng **$E = 0.5$**, **không renormalize trọng số**. $S \in [0.04, 1.00]$ là **linear utility score**, tuyệt đối không phải xác suất phù hợp.
- Phân tách tuyệt đối **3 tầng dữ liệu `ExplicitScore`** (không suy luận chuyển đổi giữa 3 tầng, cấm tự biến `null -> 0.5` trong snapshot/hash):
  1. `Raw ExplicitScore` (`UserPreferences.ExplicitScore`, nullable `double?` — `BehaviorAndPreferenceEntities.cs:76`).
  2. `ExplicitScoreNormalized` (`NormalizeExplicitScore(null) -> 0.5` — `RecommendationEngineService.cs:175-183`).
  3. `ContextMetadata.explicitScore` (code Live PILOT `:344, :636` đang serialize `ExplicitScoreNormalized`; hợp đồng Main Study giữ **`NEEDS SOURCE CONTRACT CONFIRMATION`**).

### 1.2. `QD-3b` (`PA2` theo D1) — Hợp đồng 3 Lớp Điểm số & `MatchIndex`
- Tách 3 lớp: (1) Internal Ranking Score ($S_{\text{raw}}$, sort theo `RoundToEven(S_raw, 6)`, lưu DB `S_stored = RoundToEven(S_raw, 4)`); (2) Component Sub-scores ($R, I, E$ 4 chữ số thập phân); (3) Displayed Match Index (`MatchIndex` $0\text{..}100\%$, không phải xác suất).
- **Hợp đồng số học thống nhất trước Main Study (bỏ hoàn toàn mức sàn `50%`):**
  $$\text{MatchIndex} = \text{RoundToEven}\!\Bigl(\text{Clamp}\bigl(S_{\text{stored}} \times 100.0,\; 0.0,\; 100.0\bigr),\; 0\Bigr)$$
  lưu vào `ContextMetadata.matchPercentage` khi sinh batch; nhánh tái sử dụng (`RecommendationEngineService.cs:489`) đọc trực tiếp `ContextMetadata.matchPercentage` (chỉ fallback theo đúng công thức từ `r.Score` nếu bản ghi legacy thiếu trường này).
- **Trạng thái D1:** *Đã xác định và đặc tả đầy đủ hợp đồng số học thống nhất cho `MatchIndex`. Implementation hiện tại vẫn tồn tại sai lệch (`:337` vs `:489` clamp `50..99`) và được giữ nguyên trong Live PILOT (`W3-1`). Việc khắc phục và xác minh (`V3-02`) là điều kiện bắt buộc trước Main Study.*

### 1.3. `QD-3c` (`PA3`) — Điều kiện `D2_OFF` vs `D2_ON` & 5 Kiểm soát Pre-Main
- `D2_OFF` (`ShowExplanations = false`) **vẫn giữ Recommendation Component, thuật toán `A3` trên cùng hồ sơ đóng băng, và luồng Preview/Accept/Reject/Undo** (cấm biến `D2_OFF` thành `D1`), nhưng ẩn hoàn toàn `reason` và mọi điểm định lượng (`score`, `roleScore`, `implicitScore`, `explicitScore`, `matchPercentage`, `preview.changes[].score`) và trung tính hóa `preview.changes[].summary` trên cả 3 API (`GET /recommendations`, `GET /recommendations/history`, `POST /recommendations/preview`).
- **5 Biện pháp bắt buộc trước Main Study (BƯỚC 5 — ĐÃ PHÊ DUYỆT 23/12/2026, CHƯA TRIỂN KHAI):**
  1. Ẩn `InteractionDrawer` Tab M5 trên UI **và** trả **`403 Forbidden`** cho cả `GET /api/preferences/me` lẫn `GET /api/preferences` trong controlled `D2_OFF` (và `D0`/`D1`) — dựa trên kiểm chứng trực tiếp rằng `InteractionDrawer.tsx:52` là caller duy nhất của endpoint này trên toàn `frontend/src`.
  2. Trung tính hóa nhãn UI cục bộ trong `RecommendationCard`, Preview banner/diff và thành phần giải thích liên quan khi `D2_OFF` (bỏ chữ `Explanation`, công thức `0.4R + 0.4I + 0.2E`, nhãn `(A3)` — không áp đặt quét toàn DOM ứng dụng).
  3. Sửa `GetOrGenerateRecommendationsAsync`: khi `IsProfileFrozen == true`, không invalidate batch theo `latestInteractionTime` (`QD3-03` → tối đa 1 batch chuẩn/điều kiện).
  4. Chuẩn hóa Impression Telemetry 10 trường, `CanonicalBatch`, `DecisionEventHistory` append-only và đồng bộ công thức `AcceptanceRate` / `PreviewRate` (`V3-07`).
  5. Giữ hiệu lực `IsColdStartUser` kể cả khi `forceRefresh == true` ở cả Backend lẫn UI (`QD3-07`), kèm tách quyền coordinator khỏi `RoleCodes.Leadership` nếu Main Study tuyển `LEADERSHIP` (`F3-08`, `V3-09`).
- **Carryover (`QD3-06`):** Giữ 12-block counterbalancing; bàn giao mô hình thống kê sang **QD-5** (phân tầng `OFF_FIRST`/`ON_FIRST`, kiểm tra `Condition × ExplanationOrder`, Period/Sequence, và phân tích bổ trợ giữa hai nhóm độc lập ở giai đoạn đầu **`D2_OFF(OFF_FIRST)` vs `D2_ON(ON_FIRST)`**).
- **Câu chữ giải thích biên (`QD3-08`):** Giữ nguyên trong Pilot; tùy chọn tinh chỉnh trước Main nếu GVHD đồng ý.

---

## 2. Công thức Đo lường, Pipeline Impression 2 Công đoạn & `CanonicalBatch` (`FIX-01..07`, `FIX-12..16`, `FIX-19`, `P5-03/05`, `P6-03/04`)

### 2.1. Công thức Chính thức (`Main` vs `Pilot Proxy`)
- **Main Study (trên Impression Telemetry đạt chuẩn):**
  $$\text{AcceptanceRate} = \frac{N_{\text{accepted}}}{N_{\text{actually displayed}}}, \qquad \text{PreviewRate} = \frac{N_{\text{previewed}}}{N_{\text{actually displayed}}}$$
  với đơn vị phân tích $K_{\text{impression\_agg}} = (\texttt{ExperimentSessionId},\; \texttt{DashboardCondition},\; \texttt{CanonicalBatchId},\; \texttt{RecommendationId})$, $N_{\text{actually displayed}} = \texttt{COUNT}(\texttt{DISTINCT}\; K_{\text{impression\_agg}})$.
- **Live PILOT (chưa có impression telemetry — giữ nguyên đóng băng):**
  $$\text{AcceptanceRate\_Proxy} = \frac{N_{\text{accepted (in EligibleToDisplay)}}}{N_{\text{eligible\_to\_display}}}, \qquad \text{PreviewRate\_Proxy} = \frac{N_{\text{previewed (in EligibleToDisplay)}}}{N_{\text{eligible\_to\_display}}}$$
  trên `Rank <= 4` của `CanonicalBatch`; **cấm so sánh trực tiếp proxy của Pilot với chỉ số impression thực tế của Main Study**.
- **Mẫu số bằng `0`:** Bắt buộc trả **`null / NA`**, tuyệt đối không quy đổi thành `0%`. Tử số ngoài mẫu số hợp lệ → gắn **`DATA QUALITY ISSUE`**.

### 2.2. Bốn Mức Hiển thị & Schema 10 Trường Bắt buộc (`FIX-04`, `FIX-06`)
- Phân biệt chặt: **`Generated`** ≠ **`EligibleToDisplay`** ≠ **`Rendered`** ≠ **`ActuallyDisplayed`**.
- **Schema Impression Event (10 trường BẮT BUỘC):** `EventId` (UUID duy nhất mỗi event, giữ nguyên khi retry), `ExperimentSessionId` (UUID), `DashboardCondition` (`D2_OFF`|`D2_ON`), `CanonicalBatchId` (UUID), `RecommendationId` (UUID), `WidgetCode`, `OccurredAt` (ISO-8601 UTC), `IsResearchEligible` (boolean), `VisibilityRatio` (`[0.0..1.0]`), `VisibleDurationMs` (`int >= 0`).
- Điều kiện `ActuallyDisplayed`: **`VisibilityRatio >= 0.50`** AND **`VisibleDurationMs >= 1000 ms`** *(**ĐÃ ĐƯỢC GVHD PHÊ DUYỆT & ĐÓNG BĂNG 23/12/2026**; phương án hiển thị Main Study chốt **`M-1` Top-4 đồng bộ 3 tầng**; implementation hiện **`NOT VERIFIED`**)*.
- Phân biệt **`EventId Integrity Validation Scope`** với **`EventId Uniqueness Constraint Scope`** (`NEEDS SOURCE CONTRACT CONFIRMATION`; độc lập với `DecisionEventHistory.EventId`).

### 2.3. Pipeline Impression 2 Công đoạn Bắt buộc (`FIX-15`)
1. **Công đoạn 1 — `EventId Integrity Validation` (TRƯỚC lọc `CanonicalBatch`):** Quét toàn bộ raw impression events của phiên; thiếu/sai UUID `EventId` → `DQI`; trùng `EventId` khác payload (kể cả 1 bản ghi ở canonical batch và 1 ở non-canonical batch) → `DQI` & quarantine.
2. **Công đoạn 2 — `Canonical Impression Selection & Aggregation`:** Chọn `CanonicalBatch` → tách non-canonical impressions sang diagnostic (`non_canonical_batch_impressions_excluded`) → đối chiếu `Recommendations` gốc (lệch `WidgetCode` hoặc 1 `RecommendationId` gắn $>1$ `CanonicalBatchId` → `DQI`), lọc `IsResearchEligible == true`, lọc `VisibilityRatio >= θ_vis` & `VisibleDurationMs >= θ_dur` → **Event-level deduplication theo `EventId`** (`event_level_retry_duplicates_removed`) → **Recommendation-level aggregation theo `K_impression_agg`** (`raw_impression_events_collapsed`) → tính `N_actually_displayed`, `AcceptanceRate`, `PreviewRate`.

### 2.4. `CanonicalBatch` (5 Tình huống), Cách ly Hash QD-2 & Sắp xếp Tất định
- **5 Tình huống chọn `CanonicalBatch` (`FIX-02`):** **TH-1** (1 batch hợp lệ duy nhất → chọn trực tiếp), **TH-2** (đa batch trùng 100% `CanonicalBatchSignature`, 0 xung đột decision/event → chọn batch mang event duy nhất hoặc đại diện bất biến `BatchId ASC` kèm `W3-3` ở Pilot), **TH-3** (cùng ranking nhưng xung đột decision/event → `DQI`, cấm chọn `CreatedAtUtc` mới nhất hay gộp event), **TH-4** (ranking/snapshot mâu thuẫn sau freeze → `S3-2` nếu hệ thống, `E3-1`/`E3-3` nếu đơn lẻ), **TH-5** (thiếu dữ liệu lịch sử/snapshot → `DQI`, cấm suy diễn).
- **Cách ly tuyệt đối QD-2 Hash vs QD-3 Signature (`FIX-16`):** QD-2 canonical hash tuân thủ đúng **`qd2-canon-v1.0`** trên canonical payload QD-2; QD-3 `CanonicalBatchSignature` dùng quy tắc riêng (4 chữ số thập phân `RoundToEven`, phân biệt `MISSING ≠ NULL ≠ VALUE`, cấm tự chuẩn hóa case enum trái hợp đồng) và không bao giờ thay thế hay làm đầu vào cho hash QD-2.
- **Tách Data Integrity Check vs Deterministic Ordering Check (`P6-04`) & `matchPercentage` (`P6-03`):**
  1. `UNIQUE(BatchId, Rank)` kiểm tra độc lập trước: cùng `BatchId` có $\ge 2$ dòng trùng `Rank` → bắt buộc `DQI` (không dùng tie-breaker hợp thức hóa).
  2. Trên batch hợp lệ: `Rank ASC` là thứ tự chính; `WidgetCode ASC` và `RecommendationId ASC` là tie-breaker bổ trợ khi Source Contract cho phép; thiếu stable unique key + có đồng hạng → fail-closed. `BatchId`, `RecommendationId` và volatile audit **không** thuộc cross-batch equality projection (`P5-03`).
  3. `ContextMetadata.matchPercentage` chỉ được loại khỏi equality projection khi Source Contract xác nhận đủ 4 tiêu chí `display-only` (`NEEDS SOURCE CONTRACT CONFIRMATION`).

---

## 3. `DecisionEventHistory`, `EventId` Ownership, PostgreSQL Recovery & Reconciliation (`FIX-03`, `FIX-08`, `FIX-09`, `FIX-11`, `FIX-14`, `FIX-17`, `FIX-18`, `FIX-20`, `P5-01/02/04`, `P6-01/02`)

- **Authoritative Source of Truth (Main Study):** Bảng append-only bất biến **`DecisionEventHistory`** (cấm `UPDATE`/`DELETE` nghiệp vụ) với 2 ràng buộc độc lập: `UNIQUE (DecisionEventHistory.EventId)` và `UNIQUE (ExperimentSessionId, DashboardCondition, RecommendationId, EventSequence)`.
- **`EventId` Ownership (`P6-01`):** Mặc định kế thừa `FIX-11` là **client-generated `EventId`** (client tạo UUID mới cho thao tác mới, giữ nguyên khi retry/timeout). Phương án thay thế server-generated chỉ được phép nếu API Contract có idempotency identifier ổn định đáp ứng đủ 6 điều kiện (`NEEDS SOURCE CONTRACT CONFIRMATION`).
- **`ClientSemanticPayload` vs `ServerGeneratedFields` (`P5-04`, `P6-01D`):** 6 trường đã biết (`ExperimentSessionId`, `DashboardCondition`, `CanonicalBatchId`, `RecommendationId`, `WidgetCode`, `EventType`) không mặc định là danh sách đầy đủ (`NEEDS SOURCE CONTRACT CONFIRMATION`). Cùng `EventId` + cùng `ClientSemanticPayload` → idempotent; khác payload → conflict (`HTTP 409`).
- **Máy trạng thái theo `EventSequence ASC` (`FIX-03`, `FIX-08`):** Sau dedup `EventId`, chạy máy trạng thái theo `EventSequence ASC` trong phạm vi `(ExperimentSessionId, DashboardCondition, RecommendationId)`: `Accept→Undo = PENDING (0)`, `Accept→Undo→Accept = ACCEPTED (1)`, `Accept→Reject = REJECTED (0)`, `Reject→Accept = ACCEPTED (1)`, nhiều Undo liên tiếp (`PENDING` no-op); thiếu/trùng `EventSequence` → `DQI`.
- **PostgreSQL `23505` Transaction Recovery (`FIX-20`, `P6-01E`):** Bắt buộc `ROLLBACK` transaction đã failed trước khi chạy truy vấn mới. Phân biệt constraint `EventId` (mở query/tx mới đọc bản ghi đã commit → so `ClientSemanticPayload` → idempotent / conflict / retry visibility an toàn) với `EventSequence` (mở tx mới cấp sequence với locking `SELECT ... FOR UPDATE` trên `Recommendations(Id)` nếu Source Contract xác nhận). Ghi event + cập nhật projection atomic trong cùng transaction.
- **Reconciliation phân tầng theo từng bảng (`FIX-14`, `P5-01`, `P6-02`):**
  1. **Primary Decision Projection (`Recommendations.Status`):** Invariant bắt buộc & độc lập `FinalDecisionState_Replayed == Recommendations.Status`.
  2. **Secondary Consistency Check (`RecommendationFeedbacks`):** Tách biệt hoàn toàn dữ liệu P7.1 (`UsefulnessScore`, `TrustScore`, `Comment`, `EvaluatedAt`); chỉ chạy ánh xạ bổ trợ (`ACCEPT→ACCEPTED`, `REJECT→REJECTED`, `UNDO→UNDO`, `0 event → null/EVALUATED`) khi Source Contract Main Study xác nhận `FeedbackAction` không bị P7.1 ghi đè (chưa xác nhận → `UNVERIFIABLE`).
  3. **UI Layout Store (`DashboardLayouts` — KHÔNG phải Decision Projection):** Cấm so `IsActive` với `FinalDecisionState_Replayed`. Tách 2 cấp kiểm tra: **Cấp 1 — Recommendation Linkage** (`Metadata.sourceRecommendationId → Recommendations.Id → DecisionEventHistory.RecommendationId`) và **Cấp 2 — Ownership Verification** (`UserId`/`RoleId` chỉ khi Source Contract xác nhận). Báo cáo tách 3 trạng thái: `Linkage verified` / `Ownership verified` / `Ownership unverifiable`.

---

## 4. Governance (`STOP / GOVERNANCE REVIEW / EXCLUDE / WARNING / DESCRIPTIVE ONLY`)

- **`STOP` (Không tạo mã mới; không mở rộng phạm vi — `P6-05`):**
  - **`S3-1`:** API `D2_OFF` (3 endpoint) rò rỉ 8 trường định lượng/giải thích trên JSON thô → dừng RQ4.
  - **`S3-2`:** Lỗi hệ thống phá vỡ bất biến `A3`/`R-I-E`/ranking sau freeze trên tập controlled hợp lệ → dừng phân tích ghép cặp RQ4.
- **`GOVERNANCE REVIEW` (`P6-05C`):** Lỗi có tính hệ thống nằm ngoài định nghĩa `S3-1`/`S3-2` → ghi nhận, bảo toàn bằng chứng gốc, chuyển Governance Review (không tự tạo STOP mới, không tự hạ mức lỗi, không tự tuyên bố tiếp tục an toàn).
- **`EXCLUDE`:** `E3-1` (phiên `LEADERSHIP` vi phạm khóa `F3-08`), `E3-2` (participant mở Tab M5 trong `D2_OFF`), **`E3-3`** (tách biệt **Local DQI** 6 cấp / **Partial Data Exclusion** / **Whole-Session Exclusion** đủ 4 điều kiện `P5-07B` + **Attrition Log 9 trường `P5-07F`**; cấm tự động ánh xạ sang `S3-1`/`S3-2`).
- **`WARNING`:** `W3-1` (`MatchPercentage` reuse `:489` trong Pilot), `W3-2` (carryover `ON_FIRST`), `W3-3` (giới hạn Pilot: TH-2, proxy, bảng 1:1), `W3-4` (`forceRefresh` cold-start trong Pilot).
- **`DESCRIPTIVE ONLY`:** `D3-1` (P7.1 chỉ mô tả trong `D2_ON`).

---

## 5. Source Contract Register (8 Mục Tiên Quyết Trước BƯỚC 5) & Ma trận `V3-01 → V3-10`

### 8 Mục `NEEDS SOURCE CONTRACT CONFIRMATION`
1. `ContextMetadata.explicitScore` (`raw` vs `normalized`).
2. `RecommendationFeedbacks.FeedbackAction` & P7.1 update semantics ở Main Study.
3. `AI_ADAPTATION` layout linkage scope, ownership & `RecommendationId` uniqueness.
4. Stable unique key (`RecommendationId`) trên mọi nguồn ETL ngoài bảng gốc.
5. PostgreSQL locking (`SELECT ... FOR UPDATE`), retry visibility, HTTP conflict contract & server-generated `EventId` alternative.
6. Impression `EventId` uniqueness scope (`global` vs `per-session`).
7. Danh sách đầy đủ `ClientSemanticPayload` & `ServerGeneratedFields` của `DecisionEventHistory`.
8. `ContextMetadata.matchPercentage` display-only semantics.

### Ma trận Kiểm chứng `V3-01 → V3-10` *(Toàn bộ hiện là **`NOT EXECUTED`**)*
- **`V3-01`:** Công thức `A3` & normalized monotonicity (`R`, `I` cố định; `E = 0.8`, `E = null → 0.5`, `E = 0.4` → `S(0.8) > S(null) > S(0.4)`).
- **`V3-02`:** `MatchIndex` parity sinh mới vs reuse (gồm biên `0.2000`, `0.73496`, 0 ép sàn `50%`).
- **`V3-03`:** API `D2_OFF` raw JSON trên cả 3 endpoint (0 rò rỉ 8 trường, `changes[].summary` trung tính).
- **`V3-04`:** Tab M5 ẩn + `403 Forbidden` cho `GET /api/preferences/me` & `GET /api/preferences` trong `D2_OFF`/`D0`/`D1`.
- **`V3-05`:** DOM khoanh vùng `RecommendationCard` & Preview UI trong `D2_OFF` (0 lộ nhãn Explanation, công thức, `(A3)`, điểm, `reason`).
- **`V3-06`:** `IsProfileFrozen == true` không sinh batch `PENDING`/`IGNORED` thừa (TH-1).
- **`V3-07` (`V3-07a → V3-07j`):** `07a` công thức & mẫu số `0` (`null/NA`); `07b` 3 tầng `ExplicitScore`, `matchPercentage`, tách Data Integrity `UNIQUE(BatchId, Rank)` vs Ordering & 8 assertions `P5-06`; `07c` QD-2 hash isolation; `07d` 2 công đoạn `EventId` Integrity trước `CanonicalBatch` & `K_impression_agg`; `07e` 10 trường bắt buộc + `θ_vis`/`θ_dur`; `07f` `CanonicalBatch` filtering + `E3-3`/Attrition Log 9 trường + giới hạn STOP; `07g` `EventSequence ASC` & Undo state machine; `07h` `EventId` retry stability & `ClientSemanticPayload`; `07i` PostgreSQL `23505` rollback recovery & atomicity; `07j` Primary/Secondary reconciliation & tách Linkage vs Ownership trên `DashboardLayouts`.
- **`V3-08`:** Cold-start guard không bị `forceRefresh` vượt qua (Backend + UI).
- **`V3-09`:** Khóa thuật toán `A3` & điều kiện cho mọi controlled participant (gồm xử lý `LEADERSHIP`).
- **`V3-10`:** Đối chiếu bàn giao Carryover & `QD-5b` sang **QD-5**.
