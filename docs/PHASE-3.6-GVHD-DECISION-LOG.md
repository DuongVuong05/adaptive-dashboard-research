# PHASE 3.6 – NHẬT KÝ THEO DÕI QUYẾT ĐỊNH CỦA GVHD (GVHD DECISION LOG)

> **[SUPERSEDED — HỒ SƠ LỊCH SỬ (`PA1-B`)]**  
> Tài liệu này được lưu giữ nguyên trạng làm **vết lịch sử của Phase 3.6 (08/12/2026)** và **ĐÃ ĐƯỢC THAY THẾ BỞI** [`docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-GVHD-DECISION-PACKAGE.md`](research/phase-4.3-evaluation-pipeline/PHASE-4.3-GVHD-DECISION-PACKAGE.md) (**v1.1**, cập nhật 23/12/2026) cùng bộ đặc tả chuẩn `docs/research/qd-specifications/QD-1..QD-5*.md`.  
> **Lưu ý quan trọng cho GVHD:** Các phương án khuyến nghị cũ trong file lịch sử này (`DEC-02: 2A` 4/2/2 task, `DEC-03: 3A` 3 thứ tự Latin Square, `DEC-04: 4A` between-subjects) đã không còn khớp với kiến trúc Phase 4.2/4.3 (`4/4/4` task, 12 block tự động, within-subjects `D2_OFF`/`D2_ON`). **Vui lòng xem xét và ký duyệt trên bản canonical `PHASE-4.3-GVHD-DECISION-PACKAGE.md` (v1.1).**

**Dự án:** AdaptiveDashboardResearch (`DuongVuong05/adaptive-dashboard-research`)  
**Nguồn tham chiếu:** `docs/PHASE-3.5-GVHD-FINAL-DECISION-REQUEST.md`, `docs/PHASE-3.5-RESEARCH-ALIGNMENT-MATRIX.md`, `docs/PHASE-3.4-GVHD-DECISION-REQUEST.md`  
**Cập nhật lần cuối:** 2026-12-23 (UTC+7)  
**Quy tắc quản trị:** Mọi quyết định chỉ chuyển sang `APPROVED` khi có xác nhận trực tiếp từ Giảng viên hướng dẫn (GVHD). Ngày **23/12/2026**, GVHD đã phê duyệt trọn gói toàn bộ phương án khuyến nghị trên bản canonical **`PHASE-4.3-GVHD-DECISION-PACKAGE.md` (v1.1)** (các mục chi tiết bên dưới giữ nguyên nguyên văn lịch sử Phase 3.6 để đối chiếu; hiệu lực áp dụng tính theo bản canonical v1.1).

---

## 1. TỔNG QUAN TRẠNG THÁI

| Tổng số quyết định | `PENDING` | `APPROVED` *(trên bản canonical v1.1)* | `REJECTED` | Trạng thái chung |
|---:|---:|---:|---:|---|
| **6** | **0** | **6** *(23/12/2026)* | **0** | **`APPROVED BY GVHD (VIA PACKAGE v1.1)`** |

---

## 2. CHI TIẾT 6 NHÓM QUYẾT ĐỊNH

### DEC-01: `TrustScore` và `SatisfactionScore`

- **Trạng thái:** **`PENDING`**
- **Nội dung cần quyết định:** Xác định `TrustScore` và `SatisfactionScore` là hai biến phụ thuộc độc lập cần thang đo riêng, hay bỏ gán trùng `session.SatisfactionScore = computedTrust` (`ExperimentsController.cs:908`) và dùng bộ 3 thang đo chuẩn hóa hiện có (**SUS**, **Raw NASA-TLX**, **TrustScore**).
- **Các phương án:**
  - **1A:** Bỏ gán trùng; báo cáo 3 biến chủ quan chuẩn (**SUS**, **Raw NASA-TLX**, **TrustScore**), không dùng cột `SatisfactionScore` trong phân tích.
  - **1B:** Bổ sung thêm 1–3 câu hỏi Likert 1–5 đo riêng `SatisfactionScore` vào khảo sát P7.2 và lưu độc lập.
  - **1C:** Giữ nguyên *(không khuyến nghị — rủi ro construct validity)*.
- **Khuyến nghị hiện tại:** **1A**
- **Quyết định của GVHD:** `[CHƯA CÓ PHẢN HỒI – PENDING]`
- **Ngày xác nhận:** `—`
- **Ảnh hưởng đến code / database / protocol:**
  - *Nếu 1A:* Chỉnh nhỏ tại `ExperimentsController.cs:908` (hoặc loại cột khỏi báo cáo); 0 thay đổi DB/CSV schema; giữ gọn bảng khảo sát 21 câu/điều kiện.
  - *Nếu 1B:* Sửa `ExperimentModal.tsx`, Backend DTO/Entity, CSV `surveys` và kiểm thử lại trước Pilot.
- **Công việc tiếp theo:** Chờ GVHD chốt **1A/1B** → thực thi điều chỉnh (nếu có) trước khi mở Pilot.

---

### DEC-02: Số lượng và Nội dung Tác vụ theo từng Vai trò

- **Trạng thái:** **`PENDING`**
- **Nội dung cần quyết định:** Giữ nguyên cơ cấu 8 tác vụ active hiện tại (`LECTURER`: 4, `LEADERSHIP`: 2, `STUDENT`: 2) cho giai đoạn Pilot hay biên soạn bổ sung thành `4 / 4 / 4` ngay trước Pilot, kèm duyệt nội dung đề bài cho cả 3 vai trò.
- **Các phương án:**
  - **2A:** Giữ `4 / 2 / 2` cho Pilot để đo thời lượng thực tế/tác vụ; xem xét cân bằng `4 / 4 / 4` trước Main Study.
  - **2B:** Bổ sung ngay 2 tác vụ cho `LEADERSHIP` (W01–W04) và 2 tác vụ cho `STUDENT` (W10–W13) trước Pilot.
- **Khuyến nghị hiện tại:** **2A** (cho Pilot)
- **Quyết định của GVHD:** `[CHƯA CÓ PHẢN HỒI – PENDING]`
- **Ngày xác nhận:** `—`
- **Ảnh hưởng đến code / database / protocol:**
  - *Nếu 2A:* 0 sửa code, 0 sửa DB; cần chuẩn hóa theo tác vụ/vai trò khi phân tích.
  - *Nếu 2B:* Bổ sung dữ liệu `ExperimentTasks` (Backend tự động cập nhật điều kiện Mức A theo số task active của từng `RoleId`).
- **Công việc tiếp theo:** Chờ GVHD chốt **2A/2B** và duyệt bộ đề bài của 3 vai trò.

---

### DEC-03: `ConditionOrder` và Cơ chế Phân bổ Latin Square

- **Trạng thái:** **`PENDING`**
- **Nội dung cần quyết định:** Dùng **3 thứ tự Latin Square** (`D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`) hay **6 hoán vị đầy đủ**; và cơ chế phân bổ là thủ công có giám sát trong Pilot + tự động ở Backend trong Main Study hay bắt buộc tự động ngay từ Pilot.
- **Các phương án:**
  - **3A:** 3 thứ tự Latin Square; Pilot phân công thủ công có điều phối viên giám sát; Main Study bật tự động gán vòng xoay ở Backend và khóa chọn tay.
  - **3B:** Bắt buộc cài đặt tự động gán Latin Square ở Backend ngay trước Pilot.
  - **3C:** Dùng đủ 6 hoán vị (đòi hỏi cỡ mẫu bội số của 6 cho mỗi vai trò).
- **Khuyến nghị hiện tại:** **3A**
- **Quyết định của GVHD:** `[CHƯA CÓ PHẢN HỒI – PENDING]`
- **Ngày xác nhận:** `—`
- **Ảnh hưởng đến code / database / protocol:**
  - *Nếu 3A:* 0 sửa code trước Pilot; cần bổ sung logic vòng xoay tại `ExperimentsController.StartSession` trước Main Study.
  - *Nếu 3B:* Cần sửa Backend/Frontend và chạy lại regression trước Pilot.
- **Công việc tiếp theo:** Chờ GVHD chốt **3A/3B/3C** → chuẩn bị bảng phân bổ điều phối Pilot.

---

### DEC-04: Quy mô Pilot / Main Study và Thiết kế `Explainability ON/OFF`

- **Trạng thái:** **`PENDING`**
- **Nội dung cần quyết định:** Chốt cỡ mẫu chính thức cho Pilot (tham khảo 6–9 người), định hướng cỡ mẫu Main Study (dự kiến 24–36 người, chưa thay thế *power analysis*) và thiết kế phân bổ `ShowExplanations ON/OFF` (*between-subjects* trên `D2` hay *within-subjects*).
- **Các phương án:**
  - **4A:** Pilot 6–9 người (2–3 người/vai trò); Main Study dự kiến 24–36 người (8–12 người/vai trò); `ShowExplanations ON/OFF` theo *between-subjects* 50%/50% trên `D2`.
  - **4B:** `ShowExplanations ON/OFF` theo *within-subjects* riêng (`D2-OFF` và `D2-ON`).
  - **4C:** Cỡ mẫu và thiết kế khác do GVHD ấn định trực tiếp.
- **Khuyến nghị hiện tại:** **4A**
- **Quyết định của GVHD:** `[CHƯA CÓ PHẢN HỒI – PENDING]`
- **Ngày xác nhận:** `—`
- **Ảnh hưởng đến code / database / protocol:**
  - *Nếu 4A:* 0 sửa code; quyết định số lượng tài khoản `PILOT_*` cần tạo và bảng phân công ON/OFF.
  - *Nếu 4B:* Cần mở rộng `ExperimentSession` hỗ trợ 4 điều kiện (`D0`, `D1`, `D2-OFF`, `D2-ON`) — tác động lớn đến Backend/Frontend/DB.
- **Công việc tiếp theo:** Chờ GVHD chốt cỡ mẫu Pilot và cơ chế ON/OFF → lập danh sách cấp phát tài khoản `PILOT_*`.

---

### DEC-05: Exit Criteria và Kế hoạch Đánh giá Offline `A0–A3`

- **Trạng thái:** **`PENDING`**
- **Nội dung cần quyết định:** Phê duyệt tiêu chí chuyển từ Pilot sang Main Study (Exit Criteria & code freeze) và phương pháp đánh giá thuật toán offline `A0–A3` (`NDCG@K`, `Precision@K`, `MRR@K` với nhãn relevance độc lập).
- **Các phương án:**
  - **5A:** 5 tiêu chí vận hành sau Pilot ($\ge 90\%$ phiên hợp lệ `COMPLETED`, 0 lỗi P0, CSV sạch 0 orphan/duplicate, đề bài rõ ràng, code freeze).
  - **5B:** Đầy đủ **5A** + 3 yêu cầu kỹ thuật trước Main Study: (1) thêm cột `ConditionSequenceIndex` vào CSV `results`, (2) xây dựng script Python offline `A0–A3` dùng nhãn relevance độc lập, (3) tách sạch `LIKE`/`DISLIKE` khỏi `ImplicitScore` trong pipeline ablation.
- **Khuyến nghị hiện tại:** **5B**
- **Quyết định của GVHD:** `[CHƯA CÓ PHẢN HỒI – PENDING]`
- **Ngày xác nhận:** `—`
- **Ảnh hưởng đến code / database / protocol:**
  - *Nếu 5B:* 0 thay đổi trước Pilot; cần bổ sung 1 cột CSV + script Python trong `scripts/` + làm sạch luồng tín hiệu ablation trước Main Study.
- **Công việc tiếp theo:** Chờ GVHD duyệt Exit Criteria và phương pháp gán nhãn relevance độc lập cho `A0–A3`.

---

### DEC-06: Chuẩn hóa Toàn bộ `RQ1–RQ4` và `H1–H4`

- **Trạng thái:** **`PENDING`**
- **Nội dung cần quyết định:** Phê duyệt bộ chuẩn hóa **RQ1–RQ4** và **H1–H4** tại `docs/research/research-questions.md` (phản ánh đúng thuật toán thực tế `A3 = 0.4R+0.4I+0.2E` + Recency half-life 7 ngày; bổ sung rõ `RQ3/H3` về Implicit/Explicit & Ablation `A0–A3` và `RQ4/H4` về Explainability; chuyển `SASRec`/Deep Learning sang *Future Work*).
- **Các phương án:**
  - **6A:** Phê duyệt bộ chuẩn hóa `RQ1–RQ4 / H1–H4` và dọn tham chiếu `SASRec` còn sót ở 2 tài liệu kiến trúc phụ (`database-schema.md:101`, `frontend-design.md:10,52`).
  - **6B:** Giữ yêu cầu `Role-aware SASRec` ở `RQ2/H2` và bổ sung giai đoạn xây dựng/huấn luyện Deep Learning model.
  - **6C:** Điều chỉnh câu chữ theo chỉ đạo riêng của GVHD.
- **Khuyến nghị hiện tại:** **6A**
- **Quyết định của GVHD:** `[CHƯA CÓ PHẢN HỒI – PENDING]`
- **Ngày xác nhận:** `—`
- **Ảnh hưởng đến code / database / protocol:**
  - *Nếu 6A:* 0 sửa code thuật toán; chỉ cập nhật gỡ nhãn `PROPOSED` trong tài liệu nghiên cứu và dọn 2 file kiến trúc phụ.
  - *Nếu 6B:* Phải bổ sung toàn bộ pipeline huấn luyện/suy luận `SASRec` trước khi đánh giá RQ2.
- **Công việc tiếp theo:** Chờ GVHD ký duyệt nguyên văn **RQ1–RQ4** và **H1–H4**.
