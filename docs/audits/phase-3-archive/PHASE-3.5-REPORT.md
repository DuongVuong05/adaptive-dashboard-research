# PHASE 3.5 – BÁO CÁO TỔNG KẾT (RESEARCH PROTOCOL CONSOLIDATION & FINAL DOCUMENTATION)

**Dự án:** AdaptiveDashboardResearch (`DuongVuong05/adaptive-dashboard-research`)  
**Thời điểm hoàn tất:** 2026-12-08 (UTC+7)  
**Chế độ thực hiện:** **DOCUMENTATION & RESEARCH DESIGN CONSOLIDATION** — Chỉ đọc mã nguồn/báo cáo và tạo/cập nhật 6 file tài liệu Markdown nghiên cứu; **0 thay đổi source code, SQL migration, live DB, `.env` hay Git**.

---

## 1. DANH SÁCH TÀI LIỆU ĐÃ TẠO / CẬP NHẬT (6 FILE)

1. **Cập nhật:** `docs/research/research-questions.md` — Chuẩn hóa đầy đủ **RQ1–RQ4** và **H1–H4** (đánh dấu `PROPOSED – PENDING GVHD APPROVAL`), khôi phục **RQ3/H3** (*Implicit* vs *Explicit feedback* & Ablation `A0–A3`), mô tả chính xác thuật toán thực tế (`A3 = 0.4R + 0.4I + 0.2E` + Recency half-life 7 ngày), không tuyên bố triển khai `SASRec`/Deep Learning.
2. **Cập nhật:** `docs/experiments/experiment-plan.md` — Chuẩn hóa rành mạch **3 lớp thí nghiệm** (`C1`: `D0/D1/D2`, `C2`: `A0/A1/A2/A3` Planned Evaluation, `C3`: Explainability `ON/OFF`), quy trình 8 bước, 3 thứ tự Latin Square và bảng chuẩn hóa 11 metrics + phương pháp thống kê.
3. **Tạo mới:** `docs/research/research-methodology.md` — Phương pháp luận nghiên cứu, mô hình 4 tầng thực tế, hệ thống biến độc lập/phụ thuộc/kiểm soát, quy trình thu thập & bảo vệ dữ liệu, phân biệt đánh giá offline vs online và bảng kiểm soát đe dọa tính hợp lệ (*threats to validity*).
4. **Tạo mới:** `docs/PHASE-3.5-GVHD-FINAL-DECISION-REQUEST.md` — Hồ sơ cuối cùng trình GVHD gồm **6 quyết định học thuật** đã bổ sung đầy đủ **RQ3/H3**, mỗi quyết định đủ 7 mục (hiện trạng, phương án, khuyến nghị, lý do khoa học, ảnh hưởng code, ảnh hưởng dữ liệu, nội dung cần GVHD xác nhận), giữ nguyên trạng thái `PENDING`.
5. **Tạo mới:** `docs/PHASE-3.5-RESEARCH-ALIGNMENT-MATRIX.md` — Ma trận đối chiếu 14 hạng mục giữa Kế hoạch ban đầu, Triển khai thực tế trong source code, Tài liệu hiện tại, Chênh lệch, Việc cần làm và Trạng thái.
6. **Tạo mới:** `docs/PHASE-3.5-REPORT.md` — Báo cáo tổng kết Phase 3.5 (tài liệu này).

*(Toàn bộ tài liệu lịch sử Phase 3.1, 3.2, 3.3A và 3.4 được giữ nguyên vẹn, không xóa.)*

---

## 2. CÁC ĐIỂM ĐÃ ĐƯỢC KIỂM CHỨNG & THỐNG NHẤT TỪ MÃ NGUỒN THỰC TẾ

- **Kiểm tra trực tiếp `RecommendationEngineService.cs` & `RecommendationsController.cs`:**
  - Xác nhận cả **6 thuật toán xếp hạng** (`POPULARITY`, `A0`, `A1`, `A2`, `A3`, `RECENCY_AWARE`) **đã được cài đặt thực tế ở Backend** và gọi được qua `GET /api/recommendations?algorithm=...` và `POST /api/recommendations/preview`.
  - Xác nhận công thức chính xác: `A3 = 0.4R + 0.4I + 0.2E`, `RECENCY_AWARE` với `RecencyDecayLambda = Math.Log(2.0) / 7.0` (half-life 7 ngày), `A0 = R`, `A1 = 0.5R + 0.5I`, `A2 = 0.5R + 0.5E`.
  - Xác nhận **không có** `SASRec`, `Transformer`, hay `Deep Learning` trong mã nguồn.
- **Kiểm tra trực tiếp `DashboardController.cs`:**
  - Xác nhận phân biệt kỹ thuật rành mạch giữa `D0` (cùng tập widget/dữ liệu RBAC của vai trò, sắp xếp cứng theo `Widget.Code ASC`, khóa kéo-thả, ẩn `RecommendationCard`), `D1` (tối ưu theo `RolePriorityOrder ASC`, `pinMandatory=true`) và `D2` (thích ứng hành vi + `RecommendationCard` + `ShowExplanations ON/OFF`).
- **Kiểm tra trực tiếp `InteractionsController.cs` & `PreferencesController.cs`:**
  - Xác nhận phát hiện kỹ thuật quan trọng cho **RQ3/H3**: `InteractionsController.cs:673-674` có cộng `LIKE` (+3.0) / `DISLIKE` (-3.0) vào `ImplicitScore` nếu gửi qua `/api/interactions`, trong khi `WidgetsController.SubmitFeedback` ghi vào `WidgetFeedbacks` & `ExplicitScore` — đã ghi rõ yêu cầu tách sạch luồng $I$ và $E$ khi chuẩn bị tập dữ liệu ablation.
- **Ghi nhận tài liệu ngoài repository:** File kế hoạch 24 tuần gốc không tồn tại bản sao trong repository `AdaptiveDashboardResearch`; đối chiếu được thực hiện dựa trên 4 trụ cột RQ1–RQ4/H1–H4 và toàn bộ tài liệu hiện có trong `docs/`.

---

## 3. CÁC VẤN ĐỀ CÒN THIẾU / CHƯA XÁC MINH (`NOT VERIFIED`)

1. **Đánh giá Offline Ablation `A0–A3` (RQ3/H3):** Chưa có script Python tính `NDCG@K`, `Precision@K`, `MRR@K` và chưa chốt quy trình gán nhãn relevance độc lập → **chưa thể kiểm định hoàn chỉnh RQ3/H3** (đã đánh dấu `Planned Evaluation`).
2. **Migration Live DB (`adaptive_dashboard_db`):** `NOT VERIFIED` (chưa backup/migrate theo quy tắc an toàn).
3. **Thao tác Pointer Drag thực tế trên `D2`:** `NOT VERIFIED` (chưa mô phỏng kéo-thả chuột trong Phase 3.3A).
4. **Gán trùng `SatisfactionScore = TrustScore`** tại `ExperimentsController.cs:908` (chờ GVHD chốt Quyết định 1).
5. **Cột `ConditionSequenceIndex` trong header CSV `dataset=results`** chưa xuất trực tiếp (đã có trong DB và JSON) và **tự động gán Latin Square ở Backend** chưa cài (đề xuất hoàn thiện trước Main Study).
6. **2 tài liệu kiến trúc phụ** (`docs/architecture/database-schema.md:101`, `docs/architecture/frontend-design.md:10,52`) còn sót tham chiếu `RoleAwareSASRec`/`SASRec`.

---

## 4. CÁC QUYẾT ĐỊNH CHỜ GVHD (6 NHÓM)

1. `TrustScore` vs `SatisfactionScore`.
2. Số lượng và nội dung tác vụ theo từng vai trò (`4/2/2` vs `4/4/4`).
3. `ConditionOrder` & cơ chế phân bổ Latin Square (3 vs 6 thứ tự; thủ công vs tự động Backend).
4. Quy mô mẫu Pilot (tham khảo 6–9) / Main Study (dự kiến 24–36) & thiết kế Explainability ON/OFF (between vs within-subjects).
5. Exit Criteria sau Pilot & kế hoạch đánh giá thuật toán offline `A0–A3` (gồm nhãn relevance độc lập).
6. Phê duyệt chuẩn hóa toàn bộ **RQ1–RQ4** và **H1–H4** (chuyển `SASRec` sang *Future Work*).

---

## 5. KHUYẾN NGHỊ BƯỚC TIẾP THEO & KẾT LUẬN TRẠNG THÁI

- **Bước 1 (Ngay lập tức):** Gửi `docs/PHASE-3.5-GVHD-FINAL-DECISION-REQUEST.md` kèm `docs/research/research-questions.md` và `docs/experiments/experiment-plan.md` cho GVHD xem xét và ký xác nhận 6 quyết định.
- **Bước 2 (Trước Pilot – sau khi có chữ ký GVHD):** Thực thi các điều chỉnh code nếu GVHD yêu cầu → Backup `pg_dump` + kiểm tra restore + chạy 2 migration UP lên `adaptive_dashboard_db` → Tạo tài khoản Pilot độc lập → Chạy Pre-Pilot Smoke Test (`PT-01` → `PT-09`, gồm **Pointer Drag thực tế `PT-05`**).
- **Bước 3 (Giữa Pilot và Main Study):** Hoàn thiện cột `ConditionSequenceIndex` trên CSV `results`, tự động hóa Latin Square ở Backend, xây dựng script Python offline evaluation (`NDCG@K`, `Precision@K`, `MRR@K`) với nhãn relevance độc lập và script kiểm định thống kê.

### Kết luận trạng thái:
- **`DOCUMENTATION COMPLETE`**
- **`ACADEMIC APPROVAL PENDING`**
- **`PILOT AUTHORIZATION PENDING`**
