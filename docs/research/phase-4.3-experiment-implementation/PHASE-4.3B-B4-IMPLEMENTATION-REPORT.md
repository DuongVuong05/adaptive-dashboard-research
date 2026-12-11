# PHASE 4.3B – B4 IMPLEMENTATION REPORT: CHẶN LỘ EXPLANATION Ở MỌI API KHI D2_OFF (ESC-03 / M-2)

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-09 (UTC+7)  
**Phạm vi:** Batch B4 của `PHASE-4.3B-IMPLEMENTATION-PLAN.md` — chỉ B4 (không gộp B5 hay batch khác).  
**Cơ sở:** Đặc tả B4 trong plan + audit `PHASE-4.3A-READ-ONLY-AUDIT.md` (ESC-03 HIGH: `RecommendationFeedbacksController` trả `explanationText` không kiểm tra `ShowExplanations`; M-2).  
**Ràng buộc tuân thủ:** không đổi công thức A3 / D0-D1-D2, không sửa frontend, không đổi database schema/migration, DB vẫn lưu reason (chỉ che ở tầng API — đúng thiết kế lưu trữ), không kết nối live DB (chỉ isolated test DB), không commit/push/reset/checkout/stash.

---

## 1. TÓM TẮT KẾT QUẢ

| Hạng mục | Kết quả |
| :--- | :--- |
| `GET /api/recommendation-feedbacks/me` ẩn explanationText khi session ở D2_OFF | ✅ + test PASS |
| Response `POST /api/recommendation-feedbacks` không echo explanationText khi OFF | ✅ (guard đồng bộ) |
| `GET /api/experiments/sessions/{id}/recommendation-feedbacks` ẩn khi session ở D2_OFF | ✅ + test PASS (phát hiện qua liệt kê endpoint theo tiêu chí nghiệm thu) |
| Feedback ngoài session giữ nguyên hiển thị | ✅ + test PASS |
| D2_ON → explanationText hiển thị trở lại | ✅ + test PASS (deterministic B4_03) |
| DB vẫn lưu reason (storage không đổi) | ✅ + test PASS (kiểm tra DB trực tiếp) |
| Build | ✅ 0 Error (24 Warning tồn tại từ trước) |

---

## 2. FILE & VỊ TRÍ ĐÃ THAY ĐỔI

### 2.1 `backend/AdaptiveDashboard.Backend/Controllers/RecommendationFeedbacksController.cs`

| Vị trí | Thay đổi |
| :--- | :--- |
| Response `POST /api/recommendation-feedbacks` | Sau `SaveChangesAsync`: nếu `feedbackRow.SessionId` có giá trị → đọc `CurrentCondition`/`ShowExplanations` của session → `ResolveShowExplanationsForCondition(...)` = false → `explanationText = null` trong response. DB không đổi. |
| `GET /api/recommendation-feedbacks/me` | Tách 2 bước: (1) load rows kèm `Reason` + `SessionId`; (2) lấy tập session liên quan (`linkedSessionIds`), resolve cờ `showBySession` theo `ResolveShowExplanationsForCondition`; (3) project: hàng có session ở D2_OFF → `explanationText = null`; hàng không gắn session → giữ nguyên hành vi. |

### 2.2 `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`

| Vị trí | Thay đổi |
| :--- | :--- |
| `GET /api/experiments/sessions/{sessionId}/recommendation-feedbacks` | Tính `explanationsVisible = ResolveShowExplanationsForCondition(session.CurrentCondition, session.ShowExplanations)` trước khi project → `explanationText = explanationsVisible ? reason : null`. |

> **Ghi chú quan trọng:** vị trí thứ 3 này **không có trong danh sách `:214/:259` của plan/audit** nhưng được phát hiện khi liệt kê endpoint theo tiêu chí nghiệm thu B4 ("không API nào trả explanationText khi D2_OFF, kiểm bằng test liệt kê endpoint"). Endpoint này cho phép **chính participant** đọc toàn bộ lịch sử explanation của session mình → cùng lớp lỗ hổng ESC-03. Đã xử lý trong B4; nếu bạn muốn tách riêng, chỉ cần revert 1 block nhỏ này.

### 2.3 `backend/AdaptiveDashboard.Tests/Phase43B4ExplanationLockTests.cs` (mới)

3 test tích hợp trên isolated test DB (host bản sao đúng mẫu Wave2, `EnforceControlledProtocol = true`):

| Test | Kịch bản | Kết quả |
| :--- | :--- | :--- |
| `B4_01_FeedbackHistory_ExplanationHiddenAtD2Off_VisibleElsewhere` | Participant đi đủ 4 điều kiện theo block server gán (có freeze D2 + task + survey + advance). Tạo P7.1 feedback tại điều kiện đầu tiên bật explanation; tại D2_OFF: P7.1 POST → 409 + (nếu đã có feedback) cả 2 endpoint lịch sử đều `explanationText == null` + DB vẫn lưu reason; D2_ON → hiển thị lại | ✅ PASS |
| `B4_02_FeedbackOutsideSession_ExplanationKeptUnchanged` | User không session: POST + GET /me → explanationText nguyên vẹn | ✅ PASS |
| `B4_03_DeterministicHide_ProvisionedD2OffSession_HidesThenRevealsAtD2On` | Provision trực tiếp session D2_OFF + feedback (không phụ thuộc rotation 12 block): cả 2 endpoint ẩn → chuyển session sang D2_ON → hiển thị lại | ✅ PASS |

---

## 3. KẾT QUẢ KIỂM THỬ THỰC TẾ

Chạy trên isolated test DB `adaptive_dashboard_test_isolated` @ 127.0.0.1:5443 — validator fail-closed của test infra. **Không kết nối live DB (port 5442).**

| Lệnh | Kết quả |
| :--- | :--- |
| `dotnet test --filter Phase43B4ExplanationLockTests` | **3/3 PASS** (7 s) |
| Regression: `Phase42Wave2Tests` + `Phase43B3AlgorithmLockTests` + `ExperimentEvaluationP7Tests` | **20/20 PASS** (17 s) |
| `dotnet build AdaptiveDashboard.sln` | **0 Error** (24 Warning tồn tại từ trước) |

Kết quả liệt kê endpoint trả `reason`/`explanationText` toàn hệ thống (bằng chứng ESC-03):

| Endpoint | Trạng thái sau B4 |
| :--- | :--- |
| `GET /api/recommendations` (feed) | ✅ Đã guard từ Batch C/F (`showExplanations`) |
| `GET /api/recommendations/history` | ✅ Đã guard từ trước |
| `GET /api/recommendation-feedbacks/me` | ✅ **B4 — mới guard** |
| `POST /api/recommendation-feedbacks` (response) | ✅ **B4 — mới guard** |
| `GET /api/experiments/sessions/{id}/recommendation-feedbacks` | ✅ **B4 — mới guard** |

---

## 4. BẰNG CHỨNG RÀNG BUỘC

| Ràng buộc | Bằng chứng |
| :--- | :--- |
| Không sửa frontend | Không file frontend nào được chạm |
| Không đổi schema/migration | Không file Migration/SqlMigrations nào được chạm |
| Không đổi công thức A3 / D0-D1-D2 | `RecommendationEngineService` + `ExperimentControlService` không được chạm |
| DB vẫn lưu reason | B4_01 + B4_03 assert `RecommendationReason` còn nguyên trong DB khi API đã ẩn |
| Chỉ dùng isolated test DB | `ResolveIsolatedTestConnectionStringOrThrow()` fail-closed; kết nối duy nhất tới `127.0.0.1:5443/adaptive_dashboard_test_isolated` |
| Bảo toàn thay đổi hiện có | `git status` giữ nguyên baseline 18 mục, không commit/push/reset/checkout/stash |

---

## 5. NOT VERIFIED / LƯU Ý

1. **Live DB:** không kết nối, không kiểm chứng trên live DB (đúng ràng buộc).
2. **Legacy P3/P5** (host cũ thiếu `IEmailService`): tình trạng như báo cáo B3 — không liên quan B4, số phận thuộc Batch B11.
3. **POST response khi OFF:** trên thực tế không thể đạt tới nhánh ẩn (POST đã 409 ngay khi session OFF — guard Batch C/F) — đây là guard phòng thủ theo nguyên tắc "không API nào trả explanationText khi OFF".
4. **Hành vi sau khi session COMPLETED:** độ hiển thị lịch sử theo trạng thái hiện tại của session (CurrentCondition + ShowExplanations) — đúng thỏa thuận trong plan ("resolve ShowExplanations của session gắn với feedback"), không suy diễn thêm.
5. **Full suite:** chưa chạy toàn bộ test project (phạm vi chọn lọc theo rủi ro B4); chạy đầy đủ thuộc Batch B11.

---

## 6. KẾT LUẬN

Batch B4 (ESC-03 / M-2) hoàn tất: ở điều kiện D2_OFF, **mọi** endpoint trả explanationText đều bị chặn (đã liệt kê và kiểm chứng), DB vẫn lưu reason đúng thiết kế lưu trữ, feedback ngoài session không đổi hành vi. Toàn bộ test mới + regression liên quan PASS. **Dừng tại B4, chờ nghiệm thu trước khi chuyển B5.**
