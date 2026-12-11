# PHASE 4.3B – B9 IMPLEMENTATION REPORT: DATA INTEGRITY METRICS + TEXT FIXES (ESC-09 / ESC-10)

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-10 (UTC+7)  
**Phạm vi:** Batch B9 của `PHASE-4.3B-IMPLEMENTATION-PLAN.md` — chỉ B9 (không gộp batch khác).  
**Cơ sở:** Đặc tả B9 trong plan + audit `PHASE-4.3A-READ-ONLY-AUDIT.md` (ESC-09, ESC-10, G-1).  
**Ràng buộc tuân thủ:** không migration/schema, không đổi công thức A3 / nghiệp vụ D0-D2, không thêm thư viện frontend, không kết nối live DB, không commit/push/reset/checkout/stash.

---

## 1. TÓM TẮT KẾT QUẢ

| Hạng mục | Kết quả |
| :--- | :--- |
| `GetMetrics` stats **luôn** loại dữ liệu ngoài thực nghiệm (`ExperimentSessionId == null`) — kể cả khi không truyền `?phase=`; `?phase=` chỉ thu hẹp thêm | ✅ + test PASS (interval assertion) |
| Message complete-session conflict theo đúng `ConditionOrder` thực tế (3 vs 4 điều kiện) | ✅ + test PASS |
| Cancel task trong ExperimentModal clear `activeExperimentTaskId` | ✅ (code + typecheck/build; E2E thuộc B11) |
| Build backend + frontend | ✅ 0 Error / build OK |
| Regression B1–B9 + Wave2 + P7 | ✅ **45/45 PASS** |

---

## 2. FILE & VỊ TRÍ ĐÃ THAY ĐỔI

### 2.1 `Controllers/ExperimentsController.cs`

| Vị trí | Thay đổi |
| :--- | :--- |
| `GetMetrics` — recommendationStats | `recQuery` luôn `.Where(r => r.ExperimentSessionId != null)`; khi `normPhase != null` → lọc thêm theo `sessionIds` (cũng đã chứa điều kiện non-null trước đây) |
| `GetMetrics` — interactionStats | Tương tự: `interactionQuery` luôn `.Where(i => i.ExperimentSessionId != null)` |
| `CompleteSession` — message conflict | Bỏ chuỗi cứng "3 điều kiện D0, D1, D2" → dựng động từ `completeReqConds` (ConditionOrder đã parse, fallback 3-condition): `"...bắt buộc hoàn thành mọi tác vụ ở đủ N điều kiện {danh sách} và nộp đủ khảo sát tương ứng"` |

### 2.2 `frontend/src/components/modals/ExperimentModal.tsx`

| Vị trí | Thay đổi |
| :--- | :--- |
| Nút "Hủy" khi đang chạy tác vụ | Thêm `setActiveExperimentTaskId(null)` — interaction sau khi hủy không còn bị gắn `ExperimentTaskId` của tác vụ đã hủy |

### 2.3 Tests mới — `backend/AdaptiveDashboard.Tests/Phase43B9DataIntegrityTests.cs`

| Test | Kịch bản | Kết quả |
| :--- | :--- | :--- |
| `B9_01_GetMetricsWithoutPhase_CountsOnlySessionLinkedData` | Chèn 1 interaction ngoài thực nghiệm (marker) → `metrics?format=json` (không phase) → `totalEvents`/`totalRecommendations` nằm trong khoảng `[countBefore, countAfter]` của **chỉ dữ liệu có session** (bất biến đúng dưới concurrency — nếu lẫn dữ liệu ngoài, giá trị báo cáo sẽ vượt trần) | ✅ PASS |
| `B9_02_CompleteSessionConflictMessage_UsesActualConditionOrder` | Session 4-condition chưa hoàn tất → POST complete → 409, message chứa "4 điều kiện" + "D2_OFF", không chứa chuỗi cứng cũ | ✅ PASS |

---

## 3. KẾT QUẢ KIỂM THỬ THỰC TẾ (isolated DB @ 127.0.0.1:5443)

| Lệnh | Kết quả |
| :--- | :--- |
| `dotnet test --filter Phase43B9DataIntegrityTests` | **2/2 PASS** (5 s) |
| Regression: B1..B9 + Wave2 (Batch C/D/E) + P7 (45 test) | **45/45 PASS** (24 s) |
| `dotnet build AdaptiveDashboard.sln` | **0 Error** |
| Frontend `npm run build` (typecheck) | ✅ Build OK |

---

## 4. BẰNG CHỨNG RÀNG BUỘC

| Ràng buộc | Bằng chứng |
| :--- | :--- |
| Không migration/schema | Không file Migration/SqlMigrations nào được chạm |
| Không đổi A3 / D0-D2 | Chỉ đổi bộ lọc dữ liệu stats + message |
| Không thêm thư viện frontend | `package.json` không đổi |
| Chỉ dùng isolated test DB | Fail-closed validator; không chạm live DB (5442) |
| Bảo toàn thay đổi hiện có | `git status` giữ nguyên baseline 18 mục, không commit/push/reset/checkout/stash |

---

## 5. NOT VERIFIED / LƯU Ý

1. **Live DB:** không kết nối (đúng ràng buộc).
2. **Hành vi cancel-task trên trình duyệt** (interaction sau cancel không gắn taskId cũ): chỉ xác minh bằng code + build; E2E trình duyệt thuộc Batch G/B11.
3. **CSV export** (`format=csv`): không nằm trong gap G-1 (rawResults/surveys/feedbacks đã join qua session) — không sửa; nếu muốn rà thêm, cần quyết định riêng.
4. **Legacy P3/P5** (host cũ thiếu `IEmailService`): tình trạng như các báo cáo trước — thuộc Batch B11.
5. **Full suite:** chưa chạy toàn bộ test project (phạm vi chọn lọc theo rủi ro B9); chạy đầy đủ thuộc Batch B11.

---

## 6. KẾT LUẬN

Batch B9 (ESC-09 / ESC-10) hoàn tất: thống kê `GetMetrics` không còn trộn dữ liệu ngoài thực nghiệm ở bất kỳ chế độ `?phase=` nào; message hoàn tất phiên phản ánh đúng số lượng & danh sách điều kiện thực tế; cancel task dọn `activeExperimentTaskId` ở frontend. Regression 45/45 PASS. **Dừng tại B9, chờ nghiệm thu.** (Các batch còn lại: B10 chờ GVHD chốt phương pháp nhãn; B13 chờ quyết định D-13a/D-13b của bạn; B11 chạy cuối khi đủ điều kiện Chrome + Excel.)
