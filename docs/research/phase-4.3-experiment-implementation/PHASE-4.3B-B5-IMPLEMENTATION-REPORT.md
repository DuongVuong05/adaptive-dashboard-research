# PHASE 4.3B – B5 IMPLEMENTATION REPORT: SESSION LINKAGE HOÀN CHỈNH (ESC-05 / G-1 liên quan)

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-09 (UTC+7)  
**Phạm vi:** Batch B5 của `PHASE-4.3B-IMPLEMENTATION-PLAN.md` — chỉ B5 (không gộp B1 hay batch khác).  
**Cơ sở:** Đặc tả B5 trong plan + audit `PHASE-4.3A-READ-ONLY-AUDIT.md` (ESC-05 MEDIUM: "Preview/adapt + reuse batch không gắn ExperimentSessionId" → `RecommendationsController.cs:727-732`, `Engine:368-435`; G-1 liên quan → metric phase isolation).  
**Ràng buộc tuân thủ:** không migration/schema change (cột `ExperimentSessionId`/`SessionId` có sẵn từ 004/000_Baseline), dữ liệu lịch sử NULL giữ nguyên (NULL = ngoài phase — đã chốt), không sửa frontend, không đổi công thức A3, không kết nối live DB, không commit/push/reset/checkout/stash.

---

## 1. TÓM TẮT KẾT QUẢ

| Hạng mục | Kết quả |
| :--- | :--- |
| Preview/Accept truyền `experimentSessionId` vào engine | ✅ + test PASS |
| Reuse batch PENDING trong phiên → backfill `ExperimentSessionId` | ✅ + test PASS |
| Feedback do Accept tạo được gắn `SessionId` của phiên | ✅ + test PASS |
| `GetMetrics?phase=PILOT` đếm đủ recommendation sinh trong phiên | ✅ + test PASS |
| Dữ liệu lịch sử NULL ngoài phiên giữ nguyên | ✅ + test PASS (B5_02 bước 1) |
| Build | ✅ 0 Error (24 Warning tồn tại từ trước) |

---

## 2. FILE & VỊ TRÍ ĐÃ THAY ĐỔI

### 2.1 `backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs`

| Vị trí | Thay đổi |
| :--- | :--- |
| Nhánh reuse PENDING batch (`GetOrGenerateRecommendationsAsync`) | Khi `experimentSessionId.HasValue` và batch tái dùng còn dòng `ExperimentSessionId == null` → `ExecuteUpdateAsync` backfill trước khi trả. Chỉ cập nhật dòng NULL của batch đó — dữ liệu gắn session khác không bị đụng. |

### 2.2 `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs`

| Vị trí | Thay đổi |
| :--- | :--- |
| `ComputeD2AdaptationPreviewAsync` (chữ ký) | Thêm tham số `Guid? experimentSessionId`, truyền vào `GetOrGenerateRecommendationsAsync` (trước đây Preview/Accept gọi engine **không** kèm session id → rec sinh qua preview/accept không được gắn) |
| Preview (call site) | `experimentSessionId: activeSessionId` (biến có sẵn từ B3) |
| Accept (call site) | `experimentSessionId: activeSessionId` |
| Accept — tạo feedback mới | Thêm `SessionId = activeSessionId` (trước đây feedback từ Accept không gắn session) |
| Accept — feedback đã tồn tại | `existing.Feedback.SessionId ??= activeSessionId` (backfill "feedback cũ thiếu session") |

> **Ghi chú:** `RecommendationFeedbacksController.cs:193` (evaluation POST) đã có sẵn `feedbackRow.SessionId ??= parsedSessionId` + auto-link tới session IN_PROGRESS của user (Batch C/F) — không cần sửa thêm; phần thiếu thật sự là feedback do Accept tạo, đã xử lý ở trên.

### 2.3 `backend/AdaptiveDashboard.Tests/Phase43B5SessionLinkageTests.cs` (mới)

| Test | Kịch bản | Kết quả |
| :--- | :--- | :--- |
| `B5_01_PreviewInSession_CreatesRecommendationsLinkedToSession` | Preview trong phiên → toàn bộ rec của user có `ExperimentSessionId == sessionId` | ✅ PASS |
| `B5_02_BatchReuse_BackfillsSessionLinkage_WhenReadInsideSession` | Tạo batch ngoài phiên (NULL) → start session → đọc lại (reuse) → toàn bộ dòng được backfill sessionId | ✅ PASS |
| `B5_03_AcceptFeedback_LinkedToActiveSession` | Accept trong phiên → feedback có `SessionId == sessionId`, action ACCEPTED | ✅ PASS |
| `B5_04_GetMetricsPhasePilot_CountsSessionRecommendations` | Session-linked recs → `GET /api/experiments/metrics?phase=PILOT` (tài khoản LEADERSHIP — endpoint role-gated) → `summary.recommendationStats.totalRecommendations > 0` + nhóm `A3-HYBRID_WEIGHTED` có `totalCount > 0` | ✅ PASS |

---

## 3. KẾT QUẢ KIỂM THỬ THỰC TẾ

Chạy trên isolated test DB `adaptive_dashboard_test_isolated` @ 127.0.0.1:5443 — validator fail-closed. **Không kết nối live DB.**

| Lệnh | Kết quả |
| :--- | :--- |
| `dotnet test --filter Phase43B5SessionLinkageTests` | **4/4 PASS** (5 s) |
| Regression: B3 + B4 + B5 + Wave2 + P7 | **27/27 PASS** (18 s) |
| `dotnet build AdaptiveDashboard.sln` | **0 Error** |

Ghi chú quá trình: 2 lỗi test B5_04 ban đầu thuộc về bản thân test (metrics là endpoint LEADERSHIP/ADMIN-only → 403 khi gọi bằng STUDENT; và `recommendationStats` nằm trong `summary`) — đã sửa test cho khớp API hiện hành, không phải lỗi sản phẩm.

---

## 4. BẰNG CHỨNG RÀNG BUỘC

| Ràng buộc | Bằng chứng |
| :--- | :--- |
| Không migration/schema | Không file Migration/SqlMigrations nào được chạm (cột dùng sẵn từ 004/000_Baseline) |
| Không sửa frontend | Không file frontend nào được chạm |
| Không đổi công thức A3 | Logic xếp hạng trong engine không đổi — chỉ thêm backfill linkage |
| NULL = ngoài phase | B5_02 bước 1 xác nhận rec sinh ngoài phiên vẫn NULL trước khi đọc lại trong phiên |
| Chỉ dùng isolated test DB | Fail-closed validator; không chạm live DB (5442) |
| Bảo toàn thay đổi hiện có | `git status` giữ nguyên baseline 18 mục, không commit/push/reset/checkout/stash |

---

## 5. NOT VERIFIED / LƯU Ý

1. **Live DB:** không kết nối, không kiểm chứng trên live DB (đúng ràng buộc).
2. **Feedback từ Reject** không được gắn `SessionId` (không nằm trong danh sách file của B5; reject không được dùng cho chỉ số accepted-count của B7). Nếu muốn đồng bộ, cần quyết định riêng.
3. **Evaluation POST** (`??=` + auto-link) đã đúng từ Batch C/F — B5 không sửa, chỉ xác nhận qua review.
4. **Legacy P3/P5** (host cũ thiếu `IEmailService`): tình trạng như báo cáo B3/B4 — số phận thuộc Batch B11.
5. **Full suite:** chưa chạy toàn bộ test project (phạm vi chọn lọc theo rủi ro B5); chạy đầy đủ thuộc Batch B11.

---

## 6. KẾT LUẬN

Batch B5 (ESC-05) hoàn tất: mọi recommendation sinh/đọc trong phiên (kể cả qua Preview/Accept và reuse batch) đều gắn `ExperimentSessionId`; feedback do Accept tạo được gắn `SessionId`; `GetMetrics?phase=` không còn thiếu dữ liệu sinh trong phiên; dữ liệu ngoài phiên giữ nguyên NULL. Toàn bộ test mới + regression liên quan PASS. **Dừng tại B5, chờ nghiệm thu trước khi chuyển B1.**
