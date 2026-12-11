# PHASE 4.3 – READ-ONLY TECHNICAL COMPARISON: MIGRATION 006 (OPTION 1) vs ZERO-MIGRATION (OPTION 2)

- **Dự án:** `AdaptiveDashboardResearch`
- **Giai đoạn:** Phân tích kỹ thuật tiền triển khai cho **Pre-Pilot Patch (`GAP-P1-02`)**
- **Ngày lập:** `2026-12-10` (UTC+7)
- **Chế độ thực thi:** **STRICT READ-ONLY** — Không tạo file `006_Up.sql`/`006_Down.sql`, không sửa Backend/Frontend/EF/Docker, không ghi Live DB hay Test DB.
- **Mục tiêu:** So sánh kỹ thuật toàn diện giữa **Option 1 (Minimal Additive SQL Migration `006` — thêm 4 cột `DashboardCondition` nullable)** và **Option 2 (Zero-Migration — giữ nguyên 100% schema DB)** trên 5 khía cạnh trọng yếu: 4 cột `DashboardCondition`, Backward Compatibility, Dữ liệu cũ (Legacy Data), API/Telemetry Linkage, và Rollback.

---

## 1. Bối cảnh Schema Thực tế của 4 Bảng Telemetry (`VERIFIED IN CODE`)

Đối chiếu trực tiếp từ `LayoutAndRecommendationEntities.cs`, `BehaviorAndPreferenceEntities.cs`, và `ApplicationDbContext.cs` (`L178-325, 396-483`):

| Bảng | Khóa liên kết phiên hiện có | Cột Mode / Condition hiện có | Cột JSON Metadata hiện có | Ràng buộc Check liên quan hiện có | Số dòng Live DB hiện tại |
|---|---|---|---|---|---:|
| **`Recommendations`** | `ExperimentSessionId` (`uuid NULL`, FK `SetNull`, partial index `IX_Recommendations_ExperimentSessionId`) | **Không có** | `ContextMetadata` (`jsonb NOT NULL DEFAULT '{}'`) | `CK_Recommendations_Rank`, `_ModelName` (7), `_Status` (4) | `521` |
| **`RecommendationFeedbacks`** | `SessionId` (`uuid NULL`, FK `SetNull`, index `SessionId`) | **Không có** | **KHÔNG CÓ** *(chỉ có free-text `Comment` 500 & `RejectionReason` 250)* | `CK_RecommendationFeedbacks_FeedbackAction` (5), `_Latency`, `_UsefulnessScore`, `_TrustScore` | `29` |
| **`UserInteractions`** | `ExperimentSessionId` (`uuid NULL`, FK `SetNull`) & `ExperimentTaskId` (`uuid NULL`, FK `SetNull`) | `DashboardMode` (`varchar(10) NOT NULL`, **chỉ `D0\|D1\|D2`**) | `Metadata` (`jsonb NOT NULL DEFAULT '{}'`) | **`CK_UserInteractions_DashboardMode`**: `"DashboardMode" IN ('D0', 'D1', 'D2')` | `124` |
| **`WidgetFeedbacks`** | `SessionId` (`uuid NULL`, **chưa có FK và chưa có index**) | **Không có** | **KHÔNG CÓ** *(chỉ có free-text `Comment` 500)* | `CK_WidgetFeedbacks_FeedbackType` (4), `_RatingValue` | `0` |

> **Phát hiện kiến trúc then chốt:**
> 1. **`RecommendationFeedbacks` và `WidgetFeedbacks` hoàn toàn KHÔNG có cột JSON metadata** — và `ExperimentSessions` cũng **không lưu mốc thời gian bắt đầu/kết thúc từng điều kiện** (chỉ có `StartedAt`, `D2LearningStartedAt`, `ProfileFrozenAt`, `CompletedAt`). Do đó không thể suy luận đáng tin cậy thời điểm chuyển giữa `D2_OFF` và `D2_ON` cho `WidgetFeedbacks` bằng timestamp!
> 2. **`UserInteractions.DashboardMode` đang bị khóa bởi `CK_UserInteractions_DashboardMode` (`'D0','D1','D2'`)** (`ApplicationDbContext.cs:185-187`). Tuyệt đối **không nên** sửa cột `DashboardMode` sang nhận `D2_OFF`/`D2_ON` vì `DashboardMode` mang ngữ nghĩa tầng bố cục (`D2` dùng chung bố cục cho cả `D2_OFF` và `D2_ON`) và việc thay đổi domain `DashboardMode` sẽ phá vỡ tương thích ngược với code/query/Python validator cũ.

---

## 2. Phân tích Chi tiết 4 Cột `DashboardCondition` (Option 1 vs Option 2)

### 2.1. Đặc tả dự kiến của Option 1 (Additive Migration `006` — CHƯA TẠO FILE)
Thêm đúng **4 cột nullable additive**, không `NOT NULL`, không `DROP`, không `ALTER` bất kỳ cột nào sẵn có:
1. `Recommendations."DashboardCondition" varchar(20) NULL` + `CHECK ("DashboardCondition" IS NULL OR "DashboardCondition" IN ('D0','D1','D2','D2_OFF','D2_ON'))`
2. `RecommendationFeedbacks."DashboardCondition" varchar(20) NULL` + cùng `CHECK`
3. `UserInteractions."DashboardCondition" varchar(20) NULL` + cùng `CHECK` *(giữ nguyên hoàn toàn `DashboardMode` `'D0','D1','D2'`!)*
4. `WidgetFeedbacks."DashboardCondition" varchar(20) NULL` + cùng `CHECK` *(tùy chọn bổ sung partial index `IX_WidgetFeedbacks_SessionId` không chặn bảng)*

### 2.2. Cơ chế thay thế của Option 2 (Zero-Migration)
- `Recommendations`: nhét khóa `"dashboardCondition": "D2_OFF" | "D2_ON"` vào JSONB `ContextMetadata`.
- `UserInteractions`: nhét khóa `"dashboardCondition": "D0" | "D1" | "D2_OFF" | "D2_ON"` vào JSONB `Metadata`.
- `RecommendationFeedbacks`: **không có cột JSON** → buộc phải suy diễn gián tiếp qua `JOIN Recommendations` đọc `ContextMetadata->>'dashboardCondition'`. **Lỗi biên nghiêm trọng:** Nếu một batch `PENDING` sinh ra trong điều kiện `D2_OFF` được tái sử dụng hoặc người dùng thao tác `Accept`/`Reject`/`Undo` sau khi đã chuyển sang `D2_ON` (vì `GetOrGenerateRecommendationsAsync` tái dùng batch `PENDING` trong cửa sổ thời gian với cùng hồ sơ đóng băng!), điều kiện ghi trên `Recommendations` và điều kiện thực tế lúc phản hồi trên `RecommendationFeedbacks` sẽ **lệch nhau**!
- `WidgetFeedbacks`: **không có cột JSON, không có FK sang `Recommendations`** → **KHÔNG THỂ lưu trực tiếp `D2_OFF` vs `D2_ON`** trừ khi ghi đè vào cột `Comment` (làm bẩn dữ liệu định tính người dùng — vi phạm sạch dữ liệu) hoặc đoán chừng theo timestamp gần nhất của `ExperimentResults` (mất chính xác hoàn toàn ở ranh giới chuyển điều kiện hoặc trước khi nộp tác vụ đầu tiên!).

---

## 3. So sánh Backward Compatibility (Tương thích Ngược)

| Thành phần kiểm tra | Option 1 (Additive Migration `006`) | Option 2 (Zero-Migration) |
|---|---|---|
| **Backend rollback `pre-pilot-20261210` (`b8aeb1ca1a56`)** | **Tương thích 100%.** EF Core sinh danh sách cột tường minh (`SELECT r."Id", r."BatchId", ...`), không bao giờ dùng `SELECT *`; khi INSERT bỏ qua cột `DashboardCondition`, PostgreSQL tự điền `NULL`. Hành vi y hệt migration `005` (`D2LearningStartedAt`) đã được chứng minh an toàn. | **Tương thích 100%.** Schema không đổi. |
| **Backend hiện chạy `phase43c-step2` (`0abddadc4696`)** | **Tương thích 100%.** Có thể áp `006_Up` trước rồi mới deploy Backend mới (zero downtime / không vỡ trong cửa sổ chuyển tiếp). | **Tương thích 100%.** |
| **Ràng buộc `CK_UserInteractions_DashboardMode`** | **Không bị chạm.** `DashboardMode` vẫn giữ `'D0','D1','D2'`; `DashboardCondition` tách riêng mang `'D0','D1','D2','D2_OFF','D2_ON'`. | **Không bị chạm.** |
| **EF Core Model Snapshot & Pending Changes Check** | Cần thêm 1 EF no-op marker migration (`Phase43_TelemetryConditionSnapshotSync`, giống `Phase43B1` & `Phase43B2`) để `dotnet ef migrations has-pending-model-changes` giữ `No changes`. | Không cần EF marker migration. |
| **Legacy P8.1 Python `data_extractor.py`** | **Không vỡ.** `data_extractor.py` dùng `SELECT` liệt kê tên cột tường minh nên bỏ qua an toàn các cột mới cho đến khi nâng cấp STEP 5. | **Không vỡ** (nhưng STEP 5 sẽ phải parse JSON phức tạp và vẫn thiếu condition cho `WidgetFeedbacks`). |

---

## 4. Tác động Lên Dữ liệu Cũ (Legacy Data trên Live DB `adaptive_dashboard_db`)

| Khía cạnh | Option 1 (Additive Migration `006`) | Option 2 (Zero-Migration) |
|---|---|---|
| **Thực thi DDL trên PostgreSQL 16** | `ALTER TABLE ... ADD COLUMN IF NOT EXISTS "DashboardCondition" varchar(20) NULL` là thao tác **metadata-only $O(1)$** trong PostgreSQL 16 (không rewrite bảng, không khóa lâu, an toàn tuyệt đối trên 521 + 29 + 124 + 0 dòng). | Không chạy DDL. |
| **Giá trị của toàn bộ dữ liệu cũ (`9` phiên `MAIN`, `521` recs, `29` feedbacks, `124` interactions)** | Giữ nguyên **`NULL`** — **không cần và không nên backfill suy đoán** cho dữ liệu lịch sử pre-Pilot. Phân tách cực kỳ rõ ràng: `DashboardCondition IS NULL` = dữ liệu ngoài phiên hoặc lịch sử trước 006; `NOT NULL` = dữ liệu thực nghiệm có kiểm soát (Pilot/Main). | Giữ nguyên `{}` trong JSON cũ; `RecommendationFeedbacks` & `WidgetFeedbacks` cũ không có trường nào phân biệt. |
| **Nguy cơ mất dữ liệu cũ** | **0%** (chỉ additive nullable, đã kiểm chứng mô hình với `000` + `005` trên `restore_verify_20261210`). | **0%**. |

---

## 5. So sánh API & Telemetry Linkage (Backend → M10 → Python Evaluation)

| Luồng API / Phân tích | Option 1 (Additive Migration `006`) | Option 2 (Zero-Migration) |
|---|---|---|
| **`GET /api/recommendations` & `GetOrGenerateRecommendationsAsync`** | Lưu `DashboardCondition` trực tiếp trên `Recommendations`, **đồng thời đưa `DashboardCondition` vào khóa kiểm tra tái sử dụng batch `PENDING`** để batch sinh ở `D2_OFF` **không bao giờ bị tái sử dụng nhầm sang `D2_ON`**! | Phải lọc bằng `ContextMetadata->>'dashboardCondition'` (không có B-tree index, dễ lỗi parse hoặc bỏ sót). |
| **`POST /accept`, `/reject`, `/undo`, `/recommendation-feedbacks`** | Lưu đồng thời `SessionId` và `DashboardCondition` ngay thời điểm hành động trên `RecommendationFeedbacks` → ghi nhận chính xác tuyệt đối người dùng bấm Accept/Reject/Undo ở `D2_OFF` hay `D2_ON`. | Không có cột lưu trên `RecommendationFeedbacks`; buộc suy diễn qua `Recommendations` → sai nếu batch sinh ở điều kiện khác hoặc bị tái dùng. |
| **`POST /api/widgets/{code}/feedback` (`Like`/`Dislike`)** | Lưu đồng thời `SessionId` và `DashboardCondition` trực tiếp trên `WidgetFeedbacks` → `like_statistics` & `dislike_statistics` trong `user_acceptance_metrics.py` tách chính xác `D2_OFF` vs `D2_ON` cho **RQ4**. | **KHÔNG GIẢI QUYẾT ĐƯỢC SẠCH:** `WidgetFeedbacks` không có JSON metadata → buộc bỏ trống condition (`UNSPECIFIED`) hoặc dùng heuristic timestamp kém chính xác. |
| **`POST /api/interactions` (`Preview`, `Pin`, `Hide`, `Undo`)** | Lưu `DashboardCondition` trực tiếp, query SQL/LINQ nhanh và có thể index/lọc thẳng theo `(ExperimentSessionId, DashboardCondition)`. | Phải parse JSONB `Metadata->>'dashboardCondition'` trên mọi câu truy vấn M10 và Python. |
| **M10 `GetMetrics` & `ExperimentResult.RecommendationAcceptedCount`** | Lọc trực tiếp `f.SessionId == sessionId && f.DashboardCondition == condition` bằng LINQ chuẩn EF Core → sửa triệt để lỗi đếm gộp toàn phiên (`GAP-P1-06`). | Phải tải toàn bộ JSON `ContextMetadata` vào bộ nhớ để lọc trong C#. |
| **Tương thích trực tiếp với `user_acceptance_metrics.py` (STEP 3 vừa viết)** | **Khớp 1-1** với cột `DashboardCondition` mà `user_acceptance_metrics.py` đã kiểm thử xanh 100% trên 4 điều kiện `D0`, `D1`, `D2_OFF`, `D2_ON`. | Cần viết thêm tầng parse JSON + fallback timestamp heuristics phức tạp trong `data_cleaner.py` và vẫn không đạt độ chính xác 100% cho `WidgetFeedbacks`. |

---

## 6. So sánh Cơ chế Rollback & Rủi ro Triển khai

| Tiêu chí Rollback | Option 1 (Additive Migration `006`) | Option 2 (Zero-Migration) |
|---|---|---|
| **Số bước triển khai** | Thêm 1 chặng DB chuẩn (diễn tập `006_Up` + Preflight Block 17 trên `restore_verify_20261210` → tạo backup `live_db_pre_006_*.dump` + SHA-256 → áp `006_Up` + Preflight trên Live DB) trước Build/Deploy. | Không cần chặng DB; chỉ Build & Deploy Backend + Frontend. |
| **Rollback ứng dụng nếu Backend mới lỗi** | `docker tag ...:pre-pilot-patch ...:latest` + `docker compose up -d --no-build --no-deps backend` — **hoạt động ngay lập tức, KHÔNG cần chạy `006_Down`**. | Giống hệt Option 1. |
| **Chính sách đối với `006_Down.sql`** | **Cấm tự động chạy `006_Down.sql`** khi rollback app image (tránh mất dữ liệu `DashboardCondition` đã thu thập). Chỉ giữ `006_Down.sql` cho mục đích kiểm chứng đối xứng trên Test DB hoặc khẩn cấp có phê duyệt riêng. | Không áp dụng. |
| **Rủi ro schema drift / Preflight** | Được kiểm soát 100% nhờ EF no-op marker + Preflight Block 17 (tái sử dụng đúng quy trình `005` đã chạy thành công 0 lỗi trên Live DB). | 0 rủi ro DDL, nhưng để lại **nợ kỹ thuật khoa học lâu dài cho RQ4** (`WidgetFeedbacks` & `RecommendationFeedbacks` không tách sạch `D2_OFF`/`D2_ON`). |

---

## 7. Ma trận Tổng kết & Khuyến nghị Kỹ thuật

| Tiêu chí | Option 1 — Additive Migration `006` | Option 2 — Zero-Migration |
|---|---|---|
| Tách chính xác `D2_OFF` vs `D2_ON` trên cả 4 bảng telemetry | **Đạt 100% (4/4 bảng)** | **Chỉ 2/4 bảng** (`RecommendationFeedbacks` suy diễn dễ lệch; `WidgetFeedbacks` không tách được sạch) |
| Chặn tái dùng batch `PENDING` xuyên biên `D2_OFF → D2_ON` | **Sạch ở tầng SQL/LINQ** | Phức tạp (JSONB extract) |
| Tương thích ngược với `pre-pilot-20261210` & rollback không chạy Down | **100%** | **100%** |
| Rủi ro đối với dữ liệu Live DB cũ (`9` phiên, `521` recs, `124` inter) | **Rất thấp** (DDL nullable $O(1)$ + diễn tập trước trên `restore_verify_20261210` + backup SHA-256) | **Không có DDL** |
| Khớp trực tiếp với `user_acceptance_metrics.py` & báo cáo RQ4 | **Khớp nguyên bản** | Thiếu dữ liệu `Like`/`Dislike` theo condition |

### **Khuyến nghị kỹ thuật (Chờ người dùng phê duyệt riêng):**
- **Khuyến nghị chọn Option 1 (Minimal Additive Migration `006`)** nếu mục tiêu của đợt **Pilot Study** là kiểm chứng trọn vẹn quy trình thu thập dữ liệu sạch cho cả **RQ1–RQ4** (đặc biệt là `Acceptance Rate`, `Rejection Rate`, `Undo Rate`, `Like`/`Dislike` phân tách giữa `D2_OFF` và `D2_ON`). Chi phí triển khai chỉ thêm ~10 phút diễn tập + backup + chạy 4 lệnh `ADD COLUMN IF NOT EXISTS` metadata-only đã quen thuộc từ Migration `005`, trong khi giải quyết dứt điểm nợ cấu trúc trên cả 4 bảng.
- **Chỉ nên chọn Option 2 (Zero-Migration)** nếu người dùng ưu tiên tuyệt đối không chạy bất kỳ DDL nào lên Live DB trước Pilot và chấp nhận rằng dữ liệu `WidgetFeedbacks` (`Like`/`Dislike`) trong đợt Pilot chưa tách được `D2_OFF` vs `D2_ON`.

> **Xác nhận READ-ONLY:** Báo cáo này chỉ phân tích kỹ thuật — chưa tạo `006_Up.sql`/`006_Down.sql`, chưa sửa code Backend/Frontend, chưa tác động Live DB hay Test DB.
