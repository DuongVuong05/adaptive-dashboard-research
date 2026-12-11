# PHASE 4.3B – B8 IMPLEMENTATION REPORT: TÍN HIỆU RANKING SẠCH + BASELINE D2 ĐỒNG NHẤT (ESC-08 / ESC-11 / M-4)

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-10 (UTC+7)  
**Phạm vi:** Batch B8 của `PHASE-4.3B-IMPLEMENTATION-PLAN.md` — chỉ B8 (không gộp B9 hay batch khác).  
**Cơ sở:** Đặc tả B8 trong plan + audit `PHASE-4.3A-READ-ONLY-AUDIT.md` (ESC-08, ESC-11, M-4).  
**Ràng buộc tuân thủ:** không migration/schema, không đổi công thức A3 (0.4R + 0.4I + 0.2E), không sửa frontend, không kết nối live DB, không commit/push/reset/checkout/stash.

---

## 1. TÓM TẮT KẾT QUẢ

| Hạng mục | Kết quả |
| :--- | :--- |
| POPULARITY loại trừ meta-UI (dùng chung `InteractionsController.IsMetaUiAction`) + LIKE/DISLIKE | ✅ + test PASS (interval assertion chống nhiễu concurrency) |
| Accept/Reject/Undo **không** cập nhật `LastInteractedAt` (semantics RECENCY) | ✅ + test PASS |
| Baseline D2 mới: `pinMandatory=false` — đồng nhất D0/D1 (layout đã lưu giữ nguyên) | ✅ + test PASS |
| Comment trọng số đủ 8 tín hiệu + ghi chú M-4 (SEARCH +1.5, RESIZE +1.0 chờ GVHD chốt) | ✅ (comment khớp code) |
| Build + regression | ✅ 0 Error, **43/43 PASS × 2 lần liên tiếp** |

---

## 2. FILE & VỊ TRÍ ĐÃ THAY ĐỔI

| File | Thay đổi |
| :--- | :--- |
| `Services/RecommendationEngineService.cs` — popularity counting | Thay COUNT SQL thuần bằng: load các cột `(WidgetId, ActionType, Metadata)` role-wide → lọc trong bộ nhớ bằng **cùng** hàm `InteractionsController.IsMetaUiAction` (một nguồn chân lý, không nhân bản SQL) + loại `LIKE`/`DISLIKE` → group đếm. A3 không đổi. |
| `Controllers/RecommendationsController.cs` — `ApplyRecommendationExplicitFeedbackAsync` | Bỏ `LastInteractedAt = nowUtc` ở cả 2 nhánh (pref mới + pref có sẵn) — Accept/Reject/Undo chỉ đổi ExplicitScore/PreferenceScore; RECENCY chỉ thuộc về tương tác dashboard thật |
| `Controllers/DashboardController.cs` — D2 baseline | `BuildBaselineItemsForRole(..., pinMandatory: true)` → **`false`** (đồng nhất D0/D1 tại :306/:341) — chỉ ảnh hưởng baseline mới tạo; layout đã lưu không đụng |
| `Controllers/InteractionsController.cs` — comment trọng số | Liệt kê đủ 8 tín hiệu: VIEW +0.1, CLICK +1.0, FILTER +2.0, SEARCH +1.5, PIN +3.0, MOVE +1.0, RESIZE +1.0, HIDE −2.0 + **ghi chú M-4**: SEARCH/RESIZE là trọng số bổ sung chờ GVHD duyệt — code & doc không lệch nhau |

### Tests mới — `backend/AdaptiveDashboard.Tests/Phase43B8RankingSignalTests.cs`

| Test | Kịch bản | Kết quả |
| :--- | :--- | :--- |
| `B8_01_Popularity_IgnoresMetaUi_And_LikeDislike` | Chèn 5 meta-UI + 3 LIKE/DISLIKE (user thứ 2, cùng role) → count POPULARITY engine báo cáo nằm trong `[cleanBefore, cleanAfter]` — 8 dòng bẩn không được đếm | ✅ PASS |
| `B8_02_Reject_DoesNotUpdateLastInteractedAt` | Tương tác thật (CLICK) → reject → `ExplicitScore=-1.5` nhưng `LastInteractedAt` giữ nguyên giá trị | ✅ PASS |
| `B8_03_D2Baseline_DoesNotPinMandatoryWidgets` | User mới → GET layout D2 (tạo baseline) → mọi item `IsPinned=false` | ✅ PASS |

---

## 3. KẾT QUẢ KIỂM THỬ THỰC TẾ (isolated DB @ 127.0.0.1:5443)

| Lệnh | Kết quả |
| :--- | :--- |
| `dotnet test --filter Phase43B8RankingSignalTests` | **3/3 PASS** (23 s) |
| Regression: B1..B8 + Wave2 (Batch C/D/E) + P7 (43 test) | **43/43 PASS × 2 lần chạy liên tiếp** |
| `dotnet build AdaptiveDashboard.sln` | **0 Error** |

> **Ghi chú kỹ thuật:** bản B8_01 đầu tiên so sánh score trước/sau — flaky khi chạy song song với các suite khác (các test khác cũng ghi interaction hợp lệ vào vai trò STUDENT trong cùng cửa sổ). Đã viết lại thành **interval assertion** (`cleanBefore ≤ reportedCount ≤ cleanAfter` — bất biến đúng dưới mọi nhiễu concurrency vì count sạch đơn điệu tăng theo thời gian). Sau khi sửa: 2 lần chạy full liên tiếp đều 43/43.

---

## 4. BẰNG CHỨNG RÀNG BUỘC

| Ràng buộc | Bằng chứng |
| :--- | :--- |
| Không migration/schema | Không file Migration/SqlMigrations nào được chạm |
| Không đổi công thức A3 | `ComputeRankedWidgets` không đổi — chỉ đổi dữ liệu đầu vào của POPULARITY |
| Không sửa frontend | Không file frontend nào được chạm |
| Layout đã lưu giữ nguyên | Thay đổi chỉ nằm trong nhánh `layout == null` (baseline mới) |
| Chỉ dùng isolated test DB | Fail-closed validator; không chạm live DB (5442) |
| Bảo toàn thay đổi hiện có | `git status` giữ nguyên baseline 18 mục, không commit/push/reset/checkout/stash |

---

## 5. NOT VERIFIED / LƯU Ý

1. **Live DB:** không kết nối (đúng ràng buộc).
2. **Bộ test ranking legacy P5/P6** (plan yêu cầu "chạy lại toàn bộ test ranking P5/P6/Phase42"): P5 host cũ thiếu `IEmailService` (tình trạng có sẵn từ trước — thuộc Batch B11); P6 (`AdaptiveDashboardP6Tests`) chưa chạy trong phiên này — đề xuất đưa vào đợt chạy toàn bộ ở B11. Phase42 (Wave1/Wave2) đã nằm trong regression.
3. **M-4 cần GVHD quyết định** giữ/bỏ SEARCH +1.5 và RESIZE +1.0 — hiện code giữ nguyên 2 trọng số + ghi chú công khai (đúng plan).
4. **Hiệu năng popularity:** lọc trong bộ nhớ đánh đổi hiệu năng lấy tính nhất quán (một định nghĩa meta-UI); ở quy mô production cần theo dõi — nếu chậm, có thể tối ưu bằng cột đánh dấu riêng ở phase sau.
5. **Full suite:** chưa chạy toàn bộ test project (phạm vi chọn lọc theo rủi ro B8); chạy đầy đủ thuộc Batch B11.

---

## 6. KẾT LUẬN

Batch B8 (ESC-08 / ESC-11 / M-4) hoàn tất: tín hiệu POPULARITY sạch (loại meta-UI + LIKE/DISLIKE, một nguồn chân lý), Reject/Accept không làm nhiễu RECENCY, baseline D2 không pin mandatory đồng nhất D0/D1, comment trọng số đủ 8 tín hiệu kèm ghi chú M-4. Regression 43/43 ổn định qua 2 lần chạy. **Dừng tại B8, chờ nghiệm thu trước khi chuyển B9.**
