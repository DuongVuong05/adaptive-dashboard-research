# PHASE 4.3B – B13 IMPLEMENTATION REPORT: SESSION KÉP + GUARD RECOMMENDATIONS THEO ĐIỀU KIỆN (ESC-15 / ESC-16)

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-10 (UTC+7)  
**Phạm vi:** Batch B13 của `PHASE-4.3B-IMPLEMENTATION-PLAN.md` — chỉ B13.  
**Cơ sở:** Đặc tả B13 trong plan + audit `PHASE-4.3A-READ-ONLY-AUDIT.md` (ESC-15, ESC-16).  
**Quyết định áp dụng (theo KHUYẾN NGHỊ trong plan — người dùng xác nhận bằng "next" sau khi được liệt kê D-13a/D-13b):**
- **D-13a = phương án (i):** session kép IN_PROGRESS bị **chặn 409** (không auto-abort — tránh mất tiến trình).
- **D-13b = phương án (i):** **guard backend** cho GET feed ở D0/D1 — trả **empty feed + flag** `recommendationsBlockedByExperiment` (không 400 — FE không vỡ; RecommendationCard vốn chỉ render ở D2 theo DEC-01). Ngoại lệ researcher/coordinator (ADMIN/LEADERSHIP) giữ nguyên.

**Ràng buộc tuân thủ:** không migration/schema, không đổi công thức A3 / D0-D2, không thêm thư viện frontend (không sửa FE — guard là phòng thủ server-side), không kết nối live DB, không commit/push/reset/checkout/stash.

---

## 1. TÓM TẮT KẾT QUẢ

| Hạng mục | Kết quả |
| :--- | :--- |
| D-13a: participant tối đa 1 session IN_PROGRESS — session kép → 409 | ✅ + test PASS |
| D-13a: session cũ COMPLETED → tạo mới OK | ✅ + test PASS |
| D-13b: GET feed ở D0/D1 trong phiên controlled → empty + flag `recommendationsBlockedByExperiment` | ✅ + test PASS |
| D-13b: sang D2_OFF → feed hoạt động lại đầy đủ | ✅ + test PASS |
| D-13b: ngoại lệ LEADERSHIP ở D0 → feed không bị chặn | ✅ + test PASS |
| Build + regression | ✅ 0 Error, **49/49 PASS × 3 lần liên tiếp** |

---

## 2. FILE & VỊ TRÍ ĐÃ THAY ĐỔI

### 2.1 `Controllers/RecommendationsController.cs`

| Vị trí | Thay đổi |
| :--- | :--- |
| `ResolveActiveSessionControlAsync` | Tuple trả thêm `CurrentCondition` (đã SELECT sẵn từ trước) — 4 call site cập nhật |
| GET feed (sau khóa A3 của B3) | **D-13b guard:** `activeSessionId.HasValue && roleCode không phải Admin/Leadership && CurrentCondition ∈ {D0, D1}` → trả 200 empty + `recommendationsBlockedByExperiment = true` + `currentCondition` + message — engine không chạy |

### 2.2 `Controllers/ExperimentsController.cs` (StartSession)

| Vị trí | Thay đổi |
| :--- | :--- |
| Sau `EnsureUserSubjectMappingAsync` | **D-13a guard:** tồn tại session `IN_PROGRESS` cùng ParticipantCode → **409** kèm message "hoàn tất (hoặc hủy) phiên hiện tại trước khi tạo phiên mới" — áp dụng cho cả nhánh controlled lẫn coordinator |

### 2.3 Sync test theo D-13b (feed giờ là D2-only — các test cũ gọi feed tại điều kiện đầu không còn đúng)

| File | Thay đổi |
| :--- | :--- |
| `Phase43B3AlgorithmLockTests.B3_02` | Provision session D2_OFF trực tiếp (deterministic) thay vì session do server gán |
| `Phase43B5SessionLinkageTests` (B5_02/03/04) | Tương tự — provision D2_OFF |
| `Phase43B7ServerMetricsTests.B7_02` | Tương tự + freeze (host MinLearningSeconds=0) |
| `Phase42Wave2Tests.BatchE_01` bước 5 | Chuyển session sang D2_OFF qua DB trước khi GET feed |
| `Phase43B4ExplanationLockTests.B4_01` | Tạo P7.1 feedback tại **D2_ON** (thay vì điều kiện đầu) + assert guard empty-feed tại D0/D1 |
| `ExperimentEvaluationP7Tests` (Test02/04/05) | Thêm `CompleteAnyInProgressSessionsAsync` — fixture user dùng lại nhiều lần chạy nên cần dọn session IN_PROGRESS cũ trước khi start (do D-13a) |

### 2.4 Tests mới — `backend/AdaptiveDashboard.Tests/Phase43B13SessionGuardTests.cs`

| Test | Kịch bản | Kết quả |
| :--- | :--- | :--- |
| `B13_01_DoubleInProgressSession_Returns409` | Start 2 lần → lần 2 = 409 kèm "IN_PROGRESS" | ✅ PASS |
| `B13_02_AfterCompletedSession_NewSessionAllowed` | Complete phiên cũ (flip DB) → start mới = 200 | ✅ PASS |
| `B13_03_FeedBlockedAtD0_EmptyWithFlag_ThenAvailableAtD2Off` | Session tại D0 → feed empty + flag + currentCondition; chuyển D2_OFF → feed đầy đủ, không còn flag | ✅ PASS |
| `B13_04_LeadershipAtD0_FeedNotBlocked` | LEADERSHIP tại D0 → feed đầy đủ (ngoại lệ coordinator) | ✅ PASS |

---

## 3. KẾT QUẢ KIỂM THỬ THỰC TẾ (isolated DB @ 127.0.0.1:5443)

| Lệnh | Kết quả |
| :--- | :--- |
| `dotnet test --filter Phase43B13SessionGuardTests` | **4/4 PASS** |
| Regression: B1..B9 + B13 + Wave2 (Batch C/D/E) + P7 (49 test) | **49/49 PASS × 3 lần chạy liên tiếp** |
| `dotnet build AdaptiveDashboard.sln` | **0 Error** |

> **Sự cố đã xử lý trong phiên:** (1) P7 fixture users dùng lại nhiều lần → session IN_PROGRESS tồn đọng bị D-13a chặn → thêm helper dọn session; (2) B4_01 tạo feedback tại điều kiện đầu (D0/D1) nơi D-13b chặn feed → chuyển sang tạo tại D2_ON + assert guard tại D0/D1.

---

## 4. BẰNG CHỨNG RÀNG BUỘC

| Ràng buộc | Bằng chứng |
| :--- | :--- |
| Không migration/schema | Không file Migration/SqlMigrations nào được chạm |
| Không sửa frontend | Không file frontend nào được chạm (guard server-side; RecommendationCard đã D2-only từ DEC-01) |
| Không đổi A3 / D0-D2 | Engine không đổi — chỉ chặn cửa vào feed theo điều kiện |
| Ngoại lệ coordinator giữ nguyên | B13_04 PASS |
| Chỉ dùng isolated test DB | Fail-closed validator; không chạm live DB (5442) |
| Bảo toàn thay đổi hiện có | `git status` giữ nguyên baseline 18 mục, không commit/push/reset/checkout/stash |

---

## 5. NOT VERIFIED / LƯU Ý

1. **Live DB:** không kết nối (đúng ràng buộc).
2. **E2E trình duyệt** (RecommendationCard không gọi feed ở D0/D1 trên giao diện thật): thuộc Batch G/B11.
3. **Auto-abort (D-13a phương án ii)** không được chọn — nếu GVHD muốn đổi sang auto-abort, cần quyết định lại.
4. **Legacy P3/P5** (host cũ thiếu `IEmailService`): tình trạng như các báo cáo trước — thuộc Batch B11.
5. **Full suite:** chưa chạy toàn bộ test project (phạm vi chọn lọc theo rủi ro B13); chạy đầy đủ thuộc Batch B11.

---

## 6. KẾT LUẬN

Batch B13 (ESC-15 / ESC-16) hoàn tất theo 2 quyết định khuyến nghị: mỗi participant tối đa 1 session IN_PROGRESS (session kép → 409, không auto-abort) và GET feed bị chặn ở tầng backend tại D0/D1 (empty + flag, ngoại lệ coordinator). Regression 49/49 ổn định qua 3 lần chạy. **Dừng tại B13, chờ nghiệm thu.**
