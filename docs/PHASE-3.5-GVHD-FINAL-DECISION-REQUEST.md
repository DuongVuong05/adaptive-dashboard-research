# PHASE 3.5 – HỒ SƠ CUỐI CÙNG TRÌNH GVHD PHÊ DUYỆT (6 QUYẾT ĐỊNH HỌC THUẬT)

**Dự án:** AdaptiveDashboardResearch (`DuongVuong05/adaptive-dashboard-research`)  
**Đề tài:** Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng  
**Phiên bản:** Hợp nhất cuối cùng tại **Phase 3.5** (cập nhật từ `PHASE-3.4-GVHD-DECISION-REQUEST.md` để bổ sung đầy đủ **RQ3/H3 – Ablation `A0–A3` & Implicit/Explicit Feedback** và đối chiếu trực tiếp mã nguồn thực tế).  
**Trạng thái:** **`ACADEMIC APPROVAL PENDING`** • **`PILOT AUTHORIZATION PENDING`** *(Tất cả các mục chưa được phê duyệt — tuyệt đối không tự đánh dấu APPROVED).*

---

## 1. TÓM TẮT HIỆN TRẠNG HỆ THỐNG TRƯỚC KHI TRÌNH DUYỆT

- **Kỹ thuật trên Test DB cô lập (`adaptive_dashboard_test_isolated`):** 63/63 automated tests PASS; Backend & Frontend build PASS; Browser Chrome 158 `BR-01`→`BR-05` PASS *(ghi chú: Pointer Drag thực tế chưa kiểm thử)*; M10 CSV trên Microsoft Excel 16.0 PASS.
- **Thuật toán đã kiểm chứng trong mã nguồn (`RecommendationEngineService.cs`):** Đã cài đặt 6 cấu hình `POPULARITY`, `A0` ($R$), `A1` ($0.5R+0.5I$), `A2` ($0.5R+0.5E$), `A3` ($0.4R+0.4I+0.2E$), `RECENCY_AWARE` (half-life 7 ngày). **Chưa triển khai** `SASRec`, `Transformer`, hay `Deep Learning`.
- **Những gì còn thiếu trước Pilot / Main Study:** Live DB `adaptive_dashboard_db` chưa migrate; chưa có script Python tính `NDCG@K`/`Precision@K`/`MRR@K` trên nhãn relevance độc lập; và **6 quyết định học thuật dưới đây đang chờ GVHD phê duyệt**.

---

## 2. SÁU QUYẾT ĐỊNH HỌC THUẬT TRÌNH GVHD

---

### QUYẾT ĐỊNH 1: `TrustScore` và `SatisfactionScore`

- **Hiện trạng:** `ExperimentsController.cs:908` đang gán `session.SatisfactionScore = computedTrust` (trùng hoàn toàn với `TrustScore`). Trong khi đó `ExperimentSurveyResponses` đã có đầy đủ **SUS (10 câu, 0–100)**, **Raw NASA-TLX (6 câu, 0–100)** và **TrustScore (5 câu, 1–5)** theo từng điều kiện `D0/D1/D2`.
- **Các phương án:**
  - **1A (Khuyến nghị):** Bỏ gán trùng `SatisfactionScore = TrustScore`; dùng **SUS** (độ khả dụng/trải nghiệm tổng quát), **Raw NASA-TLX** (tải nhận thức) và **TrustScore** (độ tin cậy vào giải thích/đề xuất) làm 3 biến chủ quan chuẩn; không sử dụng cột `SatisfactionScore` trong phân tích.
  - **1B:** Bổ sung thêm 1–3 câu hỏi đo riêng `SatisfactionScore` (Likert 1–5) vào khảo sát P7.2 và lưu độc lập.
  - **1C:** Giữ nguyên *(không khuyến nghị — vi phạm construct validity)*.
- **Khuyến nghị:** **Phương án 1A**.
- **Lý do khoa học:** *Trust* (RQ4/H4) và *Satisfaction/Usability* (RQ1/RQ2) là hai cấu trúc tâm lý độc lập; không được dùng `TrustScore` thay thế cho `SatisfactionScore`.
- **Ảnh hưởng đến code:**
  - *1A:* Rất nhỏ (bỏ dòng gán trùng ở `ExperimentsController.cs:908` hoặc bỏ cột khỏi báo cáo).
  - *1B:* Cần cập nhật Frontend (`ExperimentModal.tsx`), Backend DTO/Entity và migration cột nếu cần.
- **Ảnh hưởng đến dữ liệu:** *1A* giữ bảng khảo sát gọn (21 câu/điều kiện × 3 = 63 câu), giữ nguyên schema CSV hiện tại; *1B* tăng số câu hỏi và thêm cột CSV `surveys`.
- **Nội dung cần GVHD xác nhận:** Chọn **1A** hay **1B**.

---

### QUYẾT ĐỊNH 2: Số lượng và Nội dung Tác vụ theo từng Vai trò

- **Hiện trạng:** Bảng `ExperimentTasks` hiện có 8 tác vụ active: `LECTURER` = 4 (`T1–T4`), `LEADERSHIP` = 2 (`LEAD_T1–T2`), `STUDENT` = 2 (`STU_T1–T2`). Trong within-subject 3 điều kiện (`D0/D1/D2`), Giảng viên thực hiện 12 lượt tác vụ trong khi Lãnh đạo và Sinh viên thực hiện 6 lượt.
- **Các phương án:**
  - **2A (Khuyến nghị cho Pilot):** Giữ nguyên `4 / 2 / 2` trong Pilot để đo thời lượng thực tế/tác vụ; phân tích chuẩn hóa theo vai trò và đánh giá lại trước Main Study.
  - **2B:** Biên soạn thêm 2 tác vụ cho `LEADERSHIP` (W01–W04) và 2 tác vụ cho `STUDENT` (W10–W13) để cân bằng `4 / 4 / 4` ngay trước Pilot.
- **Khuyến nghị:** **Phương án 2A** cho Pilot, xem xét nâng lên **2B** cho Main Study nếu thời lượng Pilot cho phép.
- **Lý do khoa học:** Tránh bất đối xứng tải nhận thức (NASA-TLX) giữa các nhóm vai trò khi so sánh liên vai trò, đồng thời không kéo dài thời gian ngồi thí nghiệm của nhóm Lãnh đạo.
- **Ảnh hưởng đến code:** *2A* = 0 sửa code; *2B* = chỉ cập nhật dữ liệu seed/DB `ExperimentTasks` (Backend tự động tính Mức A theo số task active của từng `RoleId`).
- **Ảnh hưởng đến dữ liệu:** Ảnh hưởng trực tiếp đến số dòng `ExperimentResults` mỗi phiên (12 vs 6 dòng).
- **Nội dung cần GVHD xác nhận:** Chấp thuận `4 / 2 / 2` cho Pilot hay yêu cầu cân bằng `4 / 4 / 4` ngay trước Pilot, và phê duyệt nội dung đề bài cho cả 3 vai trò.

---

### QUYẾT ĐỊNH 3: `ConditionOrder` và Cơ chế Phân bổ Latin Square

- **Hiện trạng:** `ExperimentModal.tsx` có 3 preset Latin Square (`D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`), mặc định `D0->D1->D2` và cho chọn tay. Backend (`TryResolveConditionSequenceIndex`) tính chính xác `ConditionSequenceIndex` ($1, 2, 3$) theo `ConditionOrder` thực tế.
- **Các phương án:**
  - **3A (Khuyến nghị):** Dùng **3 thứ tự Latin Square**; **Pilot** phân công thủ công có giám sát viên kiểm tra; **Main Study** bật tự động gán vòng xoay cân bằng theo `RoleId` tại Backend và khóa chọn tay.
  - **3B:** Xây dựng cơ chế tự động gán Latin Square ở Backend ngay trước Pilot.
  - **3C:** Mở rộng sang **6 hoán vị đầy đủ** của $\{D0, D1, D2\}$ (đòi hỏi cỡ mẫu bội số của 6 cho mỗi vai trò).
- **Khuyến nghị:** **Phương án 3A**.
- **Lý do khoa học:** Loại bỏ *learning/order effect* trong thiết kế within-subject mà vẫn khả thi với cỡ mẫu Pilot nhỏ.
- **Ảnh hưởng đến code:** *3A* không cần sửa code trước Pilot; cần 1 bổ sung nhỏ ở `ExperimentsController.StartSession` trước Main Study. *3B* cần sửa code trước Pilot.
- **Ảnh hưởng đến dữ liệu:** Đảm bảo cân bằng số phiên giữa các thứ tự để kiểm định *order effect* qua `ConditionSequenceIndex`.
- **Nội dung cần GVHD xác nhận:** Chốt **3 thứ tự Latin Square** vs **6 hoán vị**, và chọn **3A** / **3B** / **3C**.

---

### QUYẾT ĐỊNH 4: Quy mô Pilot / Main Study và Thiết kế `Explainability ON/OFF`

- **Hiện trạng:** Hệ thống hỗ trợ lọc `ExperimentPhase = PILOT | MAIN` và cờ `ShowExplanations = true | false` trên `ExperimentSession` (đã xác minh `BR-02` PASS). Chưa chốt cỡ mẫu chính thức và chưa chốt `ShowExplanations` chạy theo *between-subjects* (mỗi người chỉ gặp ON hoặc OFF) hay *within-subjects*.
- **Các phương án:**
  - **4A (Khuyến nghị):**
    - **Pilot (tham khảo):** **6–9 người** (2–3 người/vai trò), phủ đủ 3 thứ tự Latin Square và cả 2 mức `ShowExplanations` ON/OFF.
    - **Main Study (dự kiến, chưa thay thế *power analysis*):** **24–36 người** (8–12 người/vai trò), phân bổ **50% ON / 50% OFF** (*between-subjects* trên điều kiện `D2`, giữ nguyên `A3`, dữ liệu và tác vụ).
  - **4B:** Thiết kế `ShowExplanations` ON/OFF thành nhánh *within-subjects* riêng (mỗi người làm `D2-OFF` và `D2-ON` — tăng thời lượng phiên nhưng tăng sức mạnh thống kê).
  - **4C:** Cỡ mẫu và phương án phân bổ khác do GVHD ấn định trực tiếp.
- **Khuyến nghị:** **Phương án 4A** (kết hợp tính *power analysis* lại sau khi có phương sai từ Pilot).
- **Lý do khoa học:** Pilot kiểm chứng quy trình mà không làm cạn nguồn mẫu (đặc biệt vai trò Lãnh đạo); *between-subjects* ON/OFF trên `D2` tránh làm người tham gia mệt mỏi khi đã phải hoàn thành 3 điều kiện `D0/D1/D2`.
- **Ảnh hưởng đến code:** *4A* = 0 sửa code; *4B* = cần mở rộng `ExperimentSession` hỗ trợ 4 điều kiện (`D0`, `D1`, `D2-OFF`, `D2-ON`).
- **Ảnh hưởng đến dữ liệu:** Quyết định số lượng tài khoản `PILOT_*` / `MAIN_*` và ma trận phân tầng thống kê.
- **Nội dung cần GVHD xác nhận:** Chốt cỡ mẫu Pilot chính thức, định hướng cỡ mẫu Main Study, và thiết kế ON/OFF (**between-subjects** vs **within-subjects**).

---

### QUYẾT ĐỊNH 5: Tiêu chí Chuyển Giai đoạn (Exit Criteria) & Kế hoạch Đánh giá Thuật toán (`A0–A3`)

- **Hiện trạng:** Hệ thống đã có M10 CSV (18 cột `results`, 34 cột `surveys`) và `RecommendationEngineService.cs` đã cài đủ 6 thuật toán (`POPULARITY`, `A0–A3`, `RECENCY_AWARE`). Tuy nhiên: (1) CSV `results` chưa xuất cột `ConditionSequenceIndex` (dù DB & JSON đã có), (2) chưa có script Python đánh giá offline `NDCG@K`, `Precision@K`, `MRR@K`, và (3) `InteractionsController.cs:673-674` hiện cộng `LIKE`/`DISLIKE` vào `ImplicitScore` nếu gửi qua `/api/interactions`.
- **Các phương án:**
  - **5A:** Exit Criteria sau Pilot gồm 5 điều kiện vận hành: tỷ lệ phiên hợp lệ `COMPLETED` $\ge 90\%$, 0 lỗi P0, CSV sạch 0 orphan/duplicate, đề bài rõ ràng, và code freeze trước Main Study.
  - **5B (Khuyến nghị):** Đầy đủ **5A** + bổ sung 3 điều kiện kỹ thuật bắt buộc trước Main Study:
    1. Thêm cột `ConditionSequenceIndex` vào header CSV `dataset=results`.
    2. Xây dựng script Python đánh giá offline Ablation `A0–A3` (`NDCG@K`, `Precision@K`, `MRR@K`) sử dụng **nhãn relevance độc lập** (tuyệt đối không dùng ranking score làm ground truth).
    3. Tách sạch tín hiệu `LIKE`/`DISLIKE` khỏi `ImplicitScore` trong pipeline dữ liệu ablation (chỉ lấy `WidgetFeedbacks` cho $E$).
- **Khuyến nghị:** **Phương án 5B**.
- **Lý do khoa học:** Đảm bảo cả nhánh User Study (**RQ1, RQ2, RQ4**) lẫn nhánh Algorithm Ablation (**RQ3**) đều có pipeline kiểm định đầy đủ và liêm chính trước khi khóa phiên bản Main Study.
- **Ảnh hưởng đến code:** Chỉ phát sinh chỉnh sửa nhỏ **sau Pilot / trước Main Study** (thêm 1 cột CSV, thêm script Python trong `scripts/`, và tách tín hiệu `LIKE`/`DISLIKE` nếu cần).
- **Ảnh hưởng đến dữ liệu:** Hoàn thiện dữ liệu phục vụ đồng thời kiểm định order effect và ablation `A0–A3`.
- **Nội dung cần GVHD xác nhận:** Phê duyệt Exit Criteria (**5A** vs **5B**) và phê duyệt phương pháp xây dựng **nhãn relevance độc lập** cho đánh giá offline `A0–A3`.

---

### QUYẾT ĐỊNH 6: Chuẩn hóa Toàn bộ Hệ thống `RQ1–RQ4` và `H1–H4` (`RQ2/H2`, `RQ3/H3`, `RQ4/H4`)

- **Hiện trạng:**
  - Đề cương cũ trong `research-questions.md` trước Phase 3.5 chỉ có `RQ1–RQ3` (với `RQ2/H2` nhắc `Role-aware SASRec` — chưa triển khai) và thiếu `RQ4/H4`; trong khi `experiment-plan.md` có `H1–H4` theo cách đánh số khác.
  - Phase 3.5 đã soạn thảo bộ chuẩn hóa **RQ1–RQ4 & H1–H4** (`PROPOSED – PENDING GVHD APPROVAL`) tại `docs/research/research-questions.md`:
    - **RQ1/H1:** `D1` (Role-aware) vs `D0` (Fixed).
    - **RQ2/H2:** `D2` (**Role-aware Hybrid Weighted Ranking `A3 = 0.4R+0.4I+0.2E`** + **Recency-aware Decay half-life 7 ngày**) vs `D1` (Role-only).
    - **RQ3/H3:** Đóng góp của *Implicit* vs *Explicit feedback* thông qua Ablation **`A0 / A1 / A2 / A3`** (`NDCG@K`, `Precision@K`, `MRR@K`).
    - **RQ4/H4:** Tác động của **Explainability (`ShowExplanations ON` vs `OFF`)** đến `TrustScore` và `Acceptance Rate`.
- **Các phương án:**
  - **6A (Khuyến nghị):** Phê duyệt chính thức bộ chuẩn hóa **RQ1–RQ4 và H1–H4** theo đúng triển khai thực tế (`A3` + Recency 7 ngày; bỏ khẳng định triển khai `SASRec`, chuyển `SASRec`/Deep Learning sang *Future Work*; dọn tham chiếu `SASRec` còn sót trong `database-schema.md:101` và `frontend-design.md:10,52`).
  - **6B:** Giữ yêu cầu `Role-aware SASRec` trong `RQ2/H2` và bổ sung giai đoạn triển khai/huấn luyện mô hình Deep Learning trước khi đánh giá RQ2.
  - **6C:** Điều chỉnh câu chữ một phần theo chỉ đạo riêng của GVHD.
- **Khuyến nghị:** **Phương án 6A**.
- **Lý do khoa học:** Đảm bảo 100% trung thực học thuật và ánh xạ 1-1 giữa 4 câu hỏi nghiên cứu, 4 giả thuyết, 3 lớp thí nghiệm (`D0/D1/D2`, `A0–A3`, `ON/OFF`) và hệ thống minh chứng thực tế.
- **Ảnh hưởng đến code:** *6A* = 0 sửa code thuật toán; *6B* = phải xây dựng thêm service/model PyTorch `Role-aware SASRec`.
- **Ảnh hưởng đến dữ liệu:** *6A* khớp hoàn toàn dữ liệu hệ thống đang thu thập; *6B* đòi hỏi tập dữ liệu chuỗi tương tác lớn hơn nhiều.
- **Nội dung cần GVHD xác nhận:** Phê duyệt nguyên văn bộ **RQ1–RQ4 / H1–H4** (**6A** / **6B** / **6C**).

---

## 3. BẢNG TÓM TẮT & PHIẾU XÁC NHẬN CỦA GVHD

| STT | Nhóm quyết định | Khuyến nghị | Trạng thái hiện tại | Lựa chọn của GVHD |
|---:|---|---|---|---|
| 1 | `TrustScore` vs `SatisfactionScore` | **1A** | `PENDING` | `[ ] 1A` `[ ] 1B` `[ ] Khác` |
| 2 | Số lượng & nội dung tác vụ theo vai trò | **2A** (Pilot `4/2/2`) | `PENDING` | `[ ] 2A` `[ ] 2B` `[ ] Khác` |
| 3 | `ConditionOrder` & Latin Square | **3A** (3 thứ tự; Pilot tay / Main tự động) | `PENDING` | `[ ] 3A` `[ ] 3B` `[ ] 3C` |
| 4 | Quy mô Pilot/Main & Explainability ON/OFF | **4A** (Pilot 6–9; Main 24–36; ON/OFF between) | `PENDING` | `[ ] 4A` `[ ] 4B` `[ ] 4C: ___` |
| 5 | Exit Criteria & Đánh giá thuật toán `A0–A3` | **5B** (5 tiêu chí + CSV + script offline) | `PENDING` | `[ ] 5A` `[ ] 5B` `[ ] Khác` |
| 6 | Chuẩn hóa `RQ1–RQ4` & `H1–H4` | **6A** (`A3` + Recency; tách `SASRec` sang Future Work) | `PENDING` | `[ ] 6A` `[ ] 6B` `[ ] 6C` |

**Kết luận phê duyệt của Giảng viên hướng dẫn:**
- [ ] Phê duyệt triển khai **Pilot Study** sau khi hoàn tất Backup + Migration Live DB + Pre-Pilot Smoke Test (gồm Drag thực tế).
- [ ] Yêu cầu điều chỉnh trước khi mở Pilot (ghi chú bên dưới).

**Ghi chú của GVHD:** ............................................................................................  
**Họ tên, Chữ ký & Ngày:** .....................................................................................
