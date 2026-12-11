# PHASE 4.3B – B3 IMPLEMENTATION REPORT: KHÓA THUẬT TOÁN PREVIEW/ACCEPT THEO PHIÊN (ESC-02)

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-09 (UTC+7)  
**Phạm vi:** Batch B3 của `PHASE-4.3B-IMPLEMENTATION-PLAN.md` — chỉ B3 (không gộp B4/B5 hay batch khác).  
**Cơ sở:** Đặc tả B3 đã được người dùng xác nhận: trong phiên controlled IN_PROGRESS, Preview và Accept bắt buộc dùng A3, client không thể ghi đè; nhất quán với GET feed; giữ nguyên ngoại lệ researcher/coordinator.  
**Ràng buộc tuân thủ:** không đổi công thức A3 / D0-D1-D2, không sửa frontend, không đổi database schema/migration, không kết nối live DB (chỉ dùng isolated test DB `adaptive_dashboard_test_isolated` @ 127.0.0.1:5443), không commit/push/reset/checkout/stash, bảo toàn thay đổi hiện có.

---

## 1. TÓM TẮT KẾT QUẢ

| Hạng mục | Kết quả |
| :--- | :--- |
| Khóa A3 cho Preview trong phiên controlled | ✅ Hoàn tất + test PASS |
| Khóa A3 cho Accept trong phiên controlled | ✅ Hoàn tất + test PASS |
| Client truyền thuật toán khác không ghi đè được | ✅ Test PASS (POPULARITY → A3) |
| Ngoài phiên controlled giữ hành vi hiện tại | ✅ Test PASS (POPULARITY giữ nguyên) |
| Ngoại lệ researcher/coordinator (LEADERSHIP/ADMIN) | ✅ Test PASS (LEADERSHIP có session vẫn tự do chọn) |
| Regression GET feed + Wave2 | ✅ 10/10 PASS |
| Build | ✅ 0 Error (24 Warning tồn tại từ trước) |

---

## 2. FILE & METHOD ĐÃ THAY ĐỔI

### 2.1 `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs`

| Vị trí | Thay đổi | Mô tả |
| :--- | :--- | :--- |
| `:125-137` | **Thêm helper** `PinAlgorithmForControlledSession(string? sessionAlgVersion)` | Ép thuật toán về phiên bản AlgorithmVersion của session (mặc định "A3" khi không parse được) — dùng chung cho GET feed / Preview / Accept để 3 điểm vào hành xử giống hệt nhau |
| `:163-168` | **Refactor GET feed** | Thay khối pin nội tuyến (Batch C cũ) bằng lời gọi helper — hành vi không đổi, không trùng lặp logic |
| `:286-296` (Preview) | **Thêm khóa sau khi validate** | Gọi `ResolveActiveSessionControlAsync`; nếu `activeSessionId.HasValue && roleCode is not (Admin or Leadership)` → `canonicalAlg = PinAlgorithmForControlledSession(sessionAlgVersion)` — tham số `algorithm` client bị bỏ qua trong phiên |
| `:426-435` (Accept) | **Thêm khóa sau khi normalize** | Cùng điều kiện và helper như Preview — `body.Algorithm` client không thể ghi đè A3 trong phiên |

**Nguyên tắc giữ nguyên:**
- Điều kiện ngoại lệ **đúng nguyên mẫu GET feed hiện tại**: `roleCode is not (RoleCodes.Admin or RoleCodes.Leadership)` — không tự suy diễn thêm ngoại lệ nào.
- Thứ tự xử lý giữ nguyên: validate/normalize input client trước (Preview vẫn trả 400 khi algorithm không hợp lệ; Accept giữ nguyên hành vi không 400), sau đó mới ép theo session — khớp cách GET feed đang chạy.
- **Không đụng**: công thức A3 (`RecommendationEngineService`), D0/D1/D2, frontend, schema, migration.

### 2.2 `backend/AdaptiveDashboard.Tests/Phase43B3AlgorithmLockTests.cs` (mới)

4 test tích hợp trên isolated test DB, host bản sao đúng mẫu Phase42Wave2Tests (JWT production-parity, `EnforceControlledProtocol = true` mặc định Production):

| Test | Kịch bản | Kết quả |
| :--- | :--- | :--- |
| `B3_01_Preview_InControlledSession_ClientAlgorithmIgnored_PinnedA3` | STUDENT start session → POST /preview `{algorithm:"POPULARITY"}` | ✅ 200, `algorithm=="A3"`; DB: mọi recommendation của user đều `A3-HYBRID_WEIGHTED` |
| `B3_02_Accept_InControlledSession_ClientAlgorithmIgnored_PinnedA3` | STUDENT start session → GET feed (A3) lấy recId → POST /{id}/accept `{algorithm:"POPULARITY"}` | ✅ 200, `algorithm=="A3"`; DB: recommendation `A3-HYBRID_WEIGHTED` + layout AI_ADAPTATION đặt tên chứa `(A3)`, không chứa POPULARITY |
| `B3_03_PreviewAndAccept_OutsideSession_KeepClientAlgorithm` | STUDENT **không** session → preview + accept với POPULARITY | ✅ giữ nguyên: `algorithm=="POPULARITY"`, DB `POPULARITY-v1` |
| `B3_04_LeadershipCoordinator_NoPin_EvenWithActiveSession` | LEADERSHIP start session (allowCoordinatorOverride) → GET `?algorithm=A0` + preview POPULARITY | ✅ session IN_PROGRESS thật nhưng **không** bị ép: `A0` và `POPULARITY` giữ nguyên |

---

## 3. KẾT QUẢ KIỂM THỬ THỰC TẾ

Chạy trên isolated test DB `adaptive_dashboard_test_isolated` @ 127.0.0.1:5443 (container `adaptive-dashboard-postgres-test`), kết nối qua `ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION` — validator fail-closed của test infra xác nhận host localhost + tên DB chứa 'test' + không trùng danh sách cấm. **Không kết nối live DB `adaptive_dashboard_db` (port 5442).**

| Lệnh | Kết quả |
| :--- | :--- |
| `dotnet test --filter Phase43B3AlgorithmLockTests` | **4/4 PASS** (6 s) |
| `dotnet test --filter Phase42Wave2Tests` (regression GET feed A3 + Batch C/D/E) | **10/10 PASS** (15 s) |
| `dotnet build AdaptiveDashboard.sln` | **0 Error**, 24 Warning (NU1902/NU1903, CS8602, ASPDEPR005 — toàn bộ tồn tại trước B3) |

### Kết quả bộ legacy P3/P5 (19 FAIL — KHÔNG do B3)

- Chạy thử `WidgetAndLayoutP3Tests` + `RecommendationEngineP5Tests`: 19/26 FAIL, **toàn bộ** do cùng một lỗi tại bước login, trước khi chạm bất kỳ endpoint recommendation nào:
  ```
  System.InvalidOperationException: Unable to resolve service for type
  'AdaptiveDashboard.Backend.Services.IEmailService' while attempting to activate
  'AdaptiveDashboard.Backend.Controllers.AuthController'.
  ```
- **Nguyên nhân:** host in-memory của 2 lớp test legacy (viết từ Phase 3) chưa đăng ký `IEmailService` — dependency của `AuthController` được thêm ở Phase 4.2 (OTP/SMTP). Đây là drift test-host có sẵn từ trước phiên B3, không liên quan thay đổi B3 (B3 không đụng AuthController/DI).
- **Xử lý:** theo plan, số phận các lớp test legacy thuộc Batch B11 (nghiệm thu) — **không tự sửa** ngoài phạm vi B3. 7 test còn lại của 2 lớp này (không cần login) PASS.

---

## 4. BẰNG CHỨNG RÀNG BUỘC

| Ràng buộc | Bằng chứng |
| :--- | :--- |
| Không sửa frontend | Không file frontend nào được chạm |
| Không đổi schema/migration | Không file Migration/SqlMigrations nào được chạm trong phiên B3 |
| Không đổi công thức A3 | `RecommendationEngineService.cs` không được chạm |
| Chỉ dùng isolated test DB | Test infra `ResolveIsolatedTestConnectionStringOrThrow()` fail-closed; kết nối duy nhất tới `127.0.0.1:5443/adaptive_dashboard_test_isolated` |
| Bảo toàn thay đổi hiện có | `git status` giữ nguyên baseline 18 mục (2 modified + 16 untracked), không commit/push/reset/checkout/stash |

---

## 5. NOT VERIFIED / LƯU Ý

1. **Live DB:** không kết nối, không kiểm chứng hành vi trên live DB (đúng ràng buộc).
2. **Legacy P3/P5:** chưa thể xác minh accept/reject flow qua bộ test legacy do lỗi host `IEmailService` có sẵn — đã bù bằng test mới B3_02 (accept trong phiên) và B3_03 (accept ngoài phiên) chạy trên host hiện đại.
3. **Full suite:** chưa chạy toàn bộ test project trong phiên này (phạm vi chọn lọc theo rủi ro của B3); chạy đầy đủ thuộc Batch B11.
4. **Phiên LEADERSHIP trong B3_04** dùng cấu hình coordinator override (3-condition) — đường controlled 4-condition của LEADERSHIP không được test (LEADERSHIP bình thường không phải participant; hành vi ngoại lệ không phụ thuộc số điều kiện vì điều kiện pin chỉ xét roleCode).

---

## 6. KẾT LUẬN

Batch B3 (ESC-02) hoàn tất đúng đặc tả: Preview và Accept giờ bị khóa về A3 trong phiên controlled đối với participant, nhất quán 100% với GET feed (dùng chung helper), ngoại lệ researcher/coordinator giữ nguyên, hành vi ngoài phiên không đổi. Toàn bộ test mới + regression liên quan PASS. **Dừng tại B3, chờ nghiệm thu trước khi chuyển B4.**
