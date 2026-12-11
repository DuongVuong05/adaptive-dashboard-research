# PHASE 4.3B – B6 IMPLEMENTATION REPORT: ACCEPT IDEMPOTENT VỀ LAYOUT + UNDO ACCEPT/REJECT (ESC-06 / ESC-12 / B-12)

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-09 (UTC+7)  
**Phạm vi:** Batch B6 của `PHASE-4.3B-IMPLEMENTATION-PLAN.md` — chỉ B6 (không gộp B7 hay batch khác).  
**Cơ sở:** Đặc tả B6 trong plan + audit `PHASE-4.3A-READ-ONLY-AUDIT.md` (ESC-06, ESC-12, B-12).  
**Ràng buộc tuân thủ:** không thêm cột DB (dùng `Metadata` jsonb có sẵn để gắn layout ↔ recommendation; delta explicit suy từ `FeedbackAction` trước khi đổi), không migration, không sửa frontend, không đổi công thức A3, không kết nối live DB, không commit/push/reset/checkout/stash.

---

## 1. TÓM TẮT KẾT QUẢ

| Hạng mục | Kết quả |
| :--- | :--- |
| Accept lặp (×2) không sinh layout mới | ✅ + test PASS |
| Undo sau Accept: layout về parent + explicit hồi 0.0 | ✅ + test PASS |
| Undo sau Reject: explicit +1.5 trở lại | ✅ + test PASS |
| Undo lặp → no-op (không đổi explicit lần 2) | ✅ + test PASS |
| Re-accept sau undo → layout mới + explicit +1.5 đúng 1 lần | ✅ + test PASS |
| Regression B1..B6 + Wave2 + P7 | ✅ **33/33 PASS** (ổn định qua 3 lần chạy) |
| Build | ✅ 0 Error |

---

## 2. FILE & VỊ TRÍ ĐÃ THAY ĐỔI (`Controllers/RecommendationsController.cs`)

| Vị trí | Thay đổi |
| :--- | :--- |
| Accept — nhánh idempotent | Sau khi xác định `wasAlreadyAccepted`: tìm layout `AI_ADAPTATION` đang active được tạo bởi chính recommendation này (qua `Metadata.sourceRecommendationId`) → nếu có, **trả ngay kết quả hiện tại** (layout hiện hành, không tạo version mới, không đổi feedback/explicit) |
| Accept — tạo adapted layout | Ghi `Metadata = {"sourceRecommendationId":"<recId>"}` vào layout mới (jsonb có sẵn — **không thêm cột**) |
| Helper `BuildAdaptationLayoutMetadata` | Sinh Metadata jsonb cho layout |
| Helper `FindActiveAdaptedLayoutForRecommendationAsync` | Quét các layout AI_ADAPTATION active của (user, role, D2), parse Metadata để khớp recommendation (chịu lỗi metadata hỏng) |
| **Endpoint mới `POST /api/recommendations/{id}/undo`** | (1) deactivate layout AI_ADAPTATION của recommendation → reactivate parent — **tách 2 lần SaveChanges tuần tự** để unique index partial `IX_DashboardLayouts_ActiveUnique` không bao giờ thấy 2 layout active cùng lúc; (2) đảo ExplicitScore đúng 1 lần (−1.5 nếu trước đó ACCEPTED / +1.5 nếu REJECTED, clamp [-3,3]); (3) `FeedbackAction = UNDO` + `Status = PENDING` (để re-accept/reject sau đó đối xứng delta). Undo lặp / phản hồi không phải quyết định → no-op |

> **Ghi chú thiết kế:** việc đặt lại `Status = PENDING` không nằm trong câu chữ đặc tả nhưng **bắt buộc cho tính đối xứng delta** (risk note của plan): nếu giữ ACCEPTED sau undo, re-accept sẽ bị coi là "đã accept" → bỏ qua +1.5 → drift −1.5. Đã ghi rõ để bạn nghiệm thu; nếu muốn giữ Status nguyên, cần phương án khác cho delta.

---

## 3. KẾT QUẢ KIỂM THỬ THỰC TẾ (isolated test DB @ 127.0.0.1:5443)

| Test | Kịch bản | Kết quả |
| :--- | :--- | :--- |
| `B6_01_AcceptTwice_CreatesOnlyOneAdaptedLayout` | accept ×2 → version không đổi, chỉ 1 layout AI_ADAPTATION, status ACCEPTED | ✅ PASS |
| `B6_02_UndoAfterAccept_RestoresParentLayout_AndExplicitScore` | accept (+1.5) → undo: adapted inactive, parent active, explicit 0.0, feedback UNDO, status PENDING; undo lặp → no-op, explicit vẫn 0.0 | ✅ PASS |
| `B6_03_UndoAfterReject_RestoresExplicitScore` | reject (−1.5) → undo: explicit 0.0, feedback UNDO | ✅ PASS |
| `B6_04_ReAcceptAfterUndo_CreatesFreshLayout_AndReappliesExplicit` | accept → undo → accept: 2 layout tổng (1 cũ rolled-back + 1 mới active), explicit +1.5 đúng 1 lần | ✅ PASS |

- Bộ B6 chạy lại **3 lần liên tiếp** đều 4/4 PASS (đã sửa lỗi race unique index — xem mục 4).
- Regression: B1 + B3 + B4 + B5 + B6 + Wave2 (Batch C/D/E) + P7 = **33/33 PASS**.
- `dotnet build AdaptiveDashboard.sln`: 0 Error.

---

## 4. SỰ CỐ ĐÃ PHÁT HIỆN & XỬ LÝ TRONG PHIÊN

- **Lỗi race unique index (đã sửa):** bản undo đầu gộp 2 lệnh UPDATE `DashboardLayouts` (deactivate adapted + activate parent) trong cùng 1 batch SaveChanges → EF không đảm bảo thứ tự lệnh → `23505 duplicate key IX_DashboardLayouts_ActiveUnique` (xuất hiện ngẫu nhiên giữa các lần chạy). **Fix:** tách 2 lần `SaveChanges` tuần tự (deactivate trước, activate sau). Sau fix, 3 lần chạy liên tiếp đều PASS.
- 2 lỗi build ban đầu (`JsonDocument` thiếu using, `srcId` unassigned) — đã sửa bằng `using System.Text.Json;` + tái cấu trúc parse.

---

## 5. BẰNG CHỨNG RÀNG BUỘC

| Ràng buộc | Bằng chứng |
| :--- | :--- |
| Không thêm cột / migration | Không file Migration/SqlMigrations nào được chạm; linkage layout↔recommendation qua `Metadata` jsonb có sẵn |
| Không sửa frontend | Không file frontend nào được chạm |
| Không đổi công thức A3 | Engine không được chạm |
| Delta đối xứng clamp [-3,3] | Dùng chung `ApplyRecommendationExplicitFeedbackAsync` (cùng clamp như accept/reject) |
| Không phá idempotency explicit P1_13 | accept ×2 chỉ +1.5 một lần (giữ nguyên guard `wasAlreadyAccepted`); B6_01 xác nhận |
| Chỉ dùng isolated test DB | Fail-closed validator; không chạm live DB (5442) |
| Bảo toàn thay đổi hiện có | `git status` giữ nguyên baseline 18 mục, không commit/push/reset/checkout/stash |

---

## 6. NOT VERIFIED / LƯU Ý

1. **Live DB:** không kết nối (đúng ràng buộc).
2. **Regression P1_13/P3/P5 bằng bộ test legacy:** host cũ thiếu `IEmailService` (tình trạng có sẵn từ trước) — không chạy được; hành vi idempotency explicit được bù bằng B6_01/B6_02 trên host hiện đại.
3. **Undo sau Accept khi user đã tự sửa layout sau accept:** undo vẫn reactivate đúng parent đã ghi tại thời điểm accept (đúng đặc tả "reactivate parent"); các layout khác không bị đụng.
4. **Full suite:** chưa chạy toàn bộ test project (phạm vi chọn lọc theo rủi ro B6); chạy đầy đủ thuộc Batch B11.

---

## 7. KẾT LUẬN

Batch B6 (ESC-06 / ESC-12 / B-12) hoàn tất: accept idempotent về layout (không phình lịch sử khi retry), endpoint undo hoàn tác đúng một lần cả accept lẫn reject với delta explicit đối xứng, undo lặp no-op. Toàn bộ test mới + regression PASS ổn định. **Dừng tại B6, chờ nghiệm thu trước khi chuyển B7.**
