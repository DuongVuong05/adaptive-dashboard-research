# PHASE 4.3B – B7 IMPLEMENTATION REPORT: METRICS SERVER-SIDE (ESC-07 / D-1 / D-2 / ESC-14)

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-09 (UTC+7)  
**Phạm vi:** Batch B7 của `PHASE-4.3B-IMPLEMENTATION-PLAN.md` — chỉ B7 (không gộp B2 hay batch khác).  
**Cơ sở:** Đặc tả B7 trong plan + audit `PHASE-4.3A-READ-ONLY-AUDIT.md` (ESC-07, ESC-14, D-1, D-2).  
**Ràng buộc tuân thủ:** không migration/schema, giữ DTO tương thích (server ghi đè các trường), không sửa frontend (FE đã gọi StartTask đúng chuỗi từ Wave 2), không đổi công thức A3, không kết nối live DB, không commit/push/reset/checkout/stash.

---

## 1. TÓM TẮT KẾT QUẢ

| Hạng mục | Kết quả |
| :--- | :--- |
| Submit không có server `StartedAt` → **409** (bỏ fallback client) | ✅ + test PASS |
| `DurationMs` tính từ server `StartedAt` (bỏ hẳn nhánh client) | ✅ + test PASS |
| `InteractionCount` = đếm `UserInteractions` thật (session + task + cửa sổ StartedAt→now) | ✅ + test PASS (seed 2 event → đếm 2) |
| `RecommendationAcceptedCount` = đếm feedback ACCEPTED của session | ✅ + test PASS (accept 1 → đếm 1) |
| `IsCompleted = true` do chính hành động submit (bỏ tin client) | ✅ + test PASS |
| **ESC-14:** nộp task của vai trò khác → **404** | ✅ + test PASS |
| `ClickCount` giữ làm telemetry client (không dùng cho chỉ số chính) | ✅ (ghi chú trong mã + báo cáo) |
| Build + regression | ✅ 0 Error, **36/36 PASS** |

---

## 2. FILE & VỊ TRÍ ĐÃ THAY ĐỔI

### 2.1 `Controllers/ExperimentsController.cs` (SubmitResult)

| Vị trí | Thay đổi |
| :--- | :--- |
| Sau `ResolveTaskByCodeOrAliasAsync` | **ESC-14:** `task == null \|\| task.RoleId != effectiveRoleId` → `NotFound` (đồng bộ với StartTask :523-525) |
| Sau khối validation đáp án | **ESC-07:** `existingResult?.StartedAt == null` → **409** "Vui lòng gọi StartTask trước" — xóa hẳn nhánh fallback `request.DurationMs`/`CompletionTimeSeconds`/`request.StartedAt` |
| Trước upsert kết quả | `durationMs` luôn = `nowUtc - server StartedAt`; `interactionCount` = `Count(UserInteractions)` với `ExperimentSessionId == session && ExperimentTaskId == task && ReceivedAt ∈ [StartedAt, now]`; `acceptedCount` = `Count(RecommendationFeedbacks)` với `SessionId == session && FeedbackAction == ACCEPTED` |
| Upsert kết quả (2 nhánh) | `IsCompleted = true` (hành động submit = hoàn thành); `InteractionCount`/`RecommendationAcceptedCount` = giá trị server tính — client gửi bao nhiêu cũng bị bỏ qua; `ClickCount` giữ `Math.Max(0, request.ClickCount)` như telemetry phụ |

> **Ghi chú thiết kế:** (1) "condition" trong phép đếm interaction được thể hiện gián tiếp qua cửa sổ thời gian `[StartedAt, now]` — mỗi lần StartTask tạo StartedAt riêng cho từng (task, condition), nên chỉ event của lần thực hiện này được đếm; UserInteractions không có cột condition riêng (chỉ D0/D1/D2 ở dashboardMode). (2) AcceptedCount dùng `RecommendationFeedbacks.SessionId` (B5 đã gắn session cho feedback do Accept tạo) — chọn feedback thay vì Recommendations vì phản ánh chính xác "accept trong phiên".

### 2.2 Sync test theo contract StartTask-first (thuộc B7 — FE thật đã đúng chuỗi từ Wave 2)

| File | Thay đổi |
| :--- | :--- |
| `Phase42Wave2Tests.cs` — BatchC_02 walk | Thêm StartTask cho từng task trước khi submit kết quả (4 điều kiện) |
| `Phase42Wave2Tests.cs` — BatchD_03 bước 4 | Thêm StartTask cho STU-T4 trước khi submit cặp đồng thời |
| `Phase42Wave2Tests.cs` — BatchE_04 | Thêm StartTask cho STU-T1 trước khi submit |
| `ExperimentEvaluationP7Tests.cs` — Test04 | Thêm StartTask trước khi submit (host legacy `EnforceControlledProtocol=false`) |
| `Phase43B1ModeLockTests.cs` — B1_01 walk | Thêm StartTask trước khi submit điều kiện 0 |
| `Phase43B4ExplanationLockTests.cs` — B4_01 walk | Thêm StartTask trước khi submit mỗi điều kiện |

> Các test giữ nguyên kỳ vọng 409 ở các nhánh bị chặn TRƯỚC khi chạm check StartedAt (skip-ahead 409, freeze gate 409, blank answer 400) — thứ tự kiểm tra trong SubmitResult đảm bảo hành vi cũ không đổi.

### 2.3 Tests mới — `backend/AdaptiveDashboard.Tests/Phase43B7ServerMetricsTests.cs`

| Test | Kịch bản | Kết quả |
| :--- | :--- | :--- |
| `B7_01_SubmitWithoutStartTask_Returns409` | Submit đầy đủ payload nhưng chưa StartTask → 409 | ✅ PASS |
| `B7_02_ServerComputedMetrics_InteractionCount_And_AcceptedCount` | Accept 1 rec trong phiên → StartTask → seed 2 interaction thật → submit với metric GIẢ (clickCount=99, acceptedCount=77, isCompleted=false, durationMs=1) → DB ghi InteractionCount=2, AcceptedCount=1, IsCompleted=true, ClickCount=99 (telemetry) | ✅ PASS |
| `B7_03_SubmitTaskOfAnotherRole_Returns404` | STUDENT submit `LEA-T1` (task LEADERSHIP) → 404 | ✅ PASS |

---

## 3. KẾT QUẢ KIỂM THỬ THỰC TẾ (isolated DB @ 127.0.0.1:5443)

| Lệnh | Kết quả |
| :--- | :--- |
| `dotnet test --filter Phase43B7ServerMetricsTests` | **3/3 PASS** (5 s) |
| Regression: B1 + B3 + B4 + B5 + B6 + B7 + Wave2 (Batch C/D/E) + P7 | **36/36 PASS** (15 s) |
| `dotnet build AdaptiveDashboard.sln` | **0 Error** |

---

## 4. BẰNG CHỨNG RÀNG BUỘC

| Ràng buộc | Bằng chứng |
| :--- | :--- |
| Không migration/schema | Không file Migration/SqlMigrations nào được chạm |
| DTO tương thích | SubmitResultRequest không đổi — server ghi đè giá trị |
| Không sửa frontend | Không file frontend nào được chạm (FE đã StartTask-first) |
| Không đổi công thức A3 | Engine không được chạm |
| Chỉ dùng isolated test DB | Fail-closed validator; không chạm live DB (5442) |
| Bảo toàn thay đổi hiện có | `git status` giữ nguyên baseline 18 mục, không commit/push/reset/checkout/stash |

---

## 5. NOT VERIFIED / LƯU Ý

1. **Live DB:** không kết nối (đúng ràng buộc).
2. **E2E trình duyệt** (modal đã StartTask-first từ Wave 2 — cần xác nhận trên trình duyệt thật thuộc Batch G/B11).
3. **Legacy P3/P5** (host cũ thiếu `IEmailService`): tình trạng như các báo cáo trước — thuộc Batch B11.
4. **InteractionCount điều kiện:** như ghi chú thiết kế ở mục 2.1 — cửa sổ thời gian là đại diện cho "condition" (không có cột condition trên UserInteractions). Nếu GVHD yêu cầu đếm chính xác theo condition, cần thêm metadata condition vào LogBatch ở phase sau.
5. **Full suite:** chưa chạy toàn bộ test project (phạm vi chọn lọc theo rủi ro B7); chạy đầy đủ thuộc Batch B11.

---

## 6. KẾT LUẬN

Batch B7 (ESC-07 / ESC-14) hoàn tất: không chỉ số đánh giá nào còn phụ thuộc giá trị client gửi (DurationMs/InteractionCount/AcceptedCount/IsCompleted đều do server tính từ dữ liệu thật), submit bắt buộc qua StartTask, nộp task khác vai trò bị 404. Toàn bộ test mới + regression (36/36) PASS. **Dừng tại B7, chờ nghiệm thu trước khi chuyển B2.**
