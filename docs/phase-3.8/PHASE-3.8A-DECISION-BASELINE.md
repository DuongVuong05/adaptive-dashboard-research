# PHASE 3.8A – CHUẨN HÓA BASELINE 6 QUYẾT ĐỊNH HỌC THUẬT (DECISION BASELINE)

**Dự án:** AdaptiveDashboardResearch (`DuongVuong05/adaptive-dashboard-research`)  
**Tài liệu gốc đối chiếu:** `Ke_hoach_NCKH_Adaptive_Dashboard.md` (*Kế hoạch triển khai đề tài NCKH 24 tuần*)  
**Trạng thái bắt buộc:** **`PROPOSED BASELINE – NOT APPROVED BY GVHD`**  
> **Lưu ý pháp lý/học thuật:** Toàn bộ 6 mục dưới đây là **PROPOSED BASELINE** nhằm làm cơ sở kỹ thuật chuẩn bị cho Phase 3.8B và trình Giảng viên hướng dẫn (GVHD) xác nhận. **Tuyệt đối không mô tả bất kỳ quyết định nào là đã được GVHD phê duyệt và không mô tả bất kỳ giả thuyết nào là kết quả đã được chứng minh.**

---

## 1. ĐỐI CHIẾU NGUYÊN TẮC VỚI KẾ HOẠCH NGHIÊN CỨU GỐC

| Nguyên tắc bảo toàn | Yêu cầu gốc (`Ke_hoach_NCKH_Adaptive_Dashboard.md`) | Thực hiện trong Baseline Phase 3.8A |
|---|---|---|
| **Không bỏ RQ/Hypothesis** | 4 nhóm RQ1–RQ4 & H1–H4 (Mục I.4, dòng 40–45) | Bảo toàn đủ 4 nhóm RQ1–RQ4 & H1–H4 (`DEC-06`), giữ nguyên tính giả thuyết chưa chứng minh. |
| **Không giảm 15 widgets** | 15 widgets `W01–W15` (Mục II.2, dòng 63–79) | Bảo toàn toàn bộ 15 widgets (`W01–W04`, `W05–W09`, `W10–W13`, `W14–W15`), gồm cả `W09`, `W14`, `W15`. |
| **Không giảm chức năng vai trò** | 3 vai trò `LEADERSHIP`, `LECTURER`, `STUDENT` (Mục II.1, dòng 55–59) | Bảo toàn đủ 3 vai trò nghiệp vụ + `ADMIN` quản trị hệ thống. |
| **Phân biệt Yêu cầu gốc vs Đề xuất mới** | Kế hoạch gốc Mục VI.1 (dòng 304–309) chỉ nêu ví dụ 4 tác vụ Giảng viên `T1–T4` (chưa ấn định cứng `4/4/4` cho cả 3 vai trò); Mục VI.1 nêu *"có thể dùng 6 thứ tự D0–D1–D2"* (dòng 311). | Ghi rõ `4/4/4` (`DEC-02`) và 3 thứ tự Latin Square (`DEC-03`) là **`PROPOSED BASELINE`**, không biến thành yêu cầu gốc. |
| **Trung thực thuật toán** | Mục III.3 & III.5: Weighted Ranking (`0.4R+0.4I+0.2E`) + Recency-aware Ranking; M11–M12 là mở rộng. | Khẳng định mã nguồn triển khai `A0–A3`, `POPULARITY`, `RECENCY_AWARE` (half-life 7 ngày); **không** có `SASRec`/Deep Learning. |

---

## 2. CHI TIẾT 6 QUYẾT ĐỊNH BASELINE (`PROPOSED BASELINE`)

---

### DEC-01 – `TrustScore` và `SatisfactionScore` (`PROPOSED BASELINE`)

- **Yêu cầu gốc:** Mục VI.4 (dòng 340–342) liệt kê `SUS`, `NASA-TLX`, `Trust score`; các tài liệu nghiên cứu có nhắc "mức độ hài lòng".
- **Hiện trạng thực tế:** `ExperimentsController.cs:908` đang gán trùng `session.SatisfactionScore = computedTrust` (hai chỉ số nhận cùng giá trị từ 5 câu Trust).
- **Proposed Baseline:**
  1. **Tách hoàn toàn hai chỉ số:**
     - **`TrustScore`** (thang Likert 1–5, 5 câu hiện có): đo **mức độ tin tưởng** vào đề xuất và giải thích.
     - **`SatisfactionScore`**: đo **mức độ hài lòng** chung với giao diện/trải nghiệm sử dụng.
  2. **Tuyệt đối không gán `SatisfactionScore = TrustScore`.**
  3. **Đề xuất thang đo `SatisfactionScore` (cần GVHD xác nhận):**
     - *Phương án đề xuất 1 (Gọn nhẹ – ASQ/Single-to-3-item Likert 1–5):* Bổ sung **1–3 câu hỏi độc lập thang Likert 1–5** về mức độ hài lòng tổng thể (tương tự *After-Scenario Questionnaire* – ASQ: hài lòng với sự dễ dùng, hài lòng với thời gian hoàn thành, hài lòng chung với giao diện) lưu riêng vào `ExperimentSurveyResponses` và tính trung bình ra `SatisfactionScore`.
     - *Phương án dự phòng 2:* Bỏ cột `SatisfactionScore` khỏi khảo sát/báo cáo và chỉ dùng **SUS** (độ khả dụng) + **Raw NASA-TLX** (tải tác vụ) + **TrustScore** (tin tưởng).
- **Nội dung cần GVHD xác nhận:** Chốt dùng Phương án 1 (thêm 1–3 câu Satisfaction độc lập) hay Phương án 2 (bỏ cột `SatisfactionScore`, dùng SUS + NASA-TLX + Trust).

---

### DEC-02 – Tasks per Role (`PROPOSED BASELINE`)

- **Yêu cầu gốc:** Mục VI.1 (dòng 304–309) quy định 4 tác vụ Giảng viên `T1–T4` (`W06`, `W07`, `W08`, `W05`) và yêu cầu bảng `ExperimentTasks` có cột `CorrectAnswer` (dòng 243). Kế hoạch gốc **không** ấn định cứng số tác vụ của Lãnh đạo và Sinh viên.
- **Hiện trạng thực tế:**
  - Đã seed 8 tác vụ (`4 / 2 / 2`): `T1` (`W06`), `T2` (`W07`), `T3` (`W08`), `T4` (`W05`), `LEAD_T1` (`W01`), `LEAD_T2` (`W04`), `STU_T1` (`W10`), `STU_T2` (`W11`).
  - **Còn thiếu 4 tác vụ** so với phương án `4/4/4`: `LEA-T2` (`W02`), `LEA-T3` (`W03`), `STU-T3` (`W12`), `STU-T4` (`W13`).
  - `ExperimentEntities.cs` **chưa có cột `CorrectAnswer`**; `ExperimentsController.cs:44,393` đang tin giá trị `IsSuccessful` do client gửi (mặc định `true`).
  - `AcademicP2Seeder.cs:759-762` đang ghi đè sai tên DB của `W12`, `W13`, `W15`.
- **Proposed Baseline:**
  1. Phương án cơ sở đề xuất: **4 tác vụ cho mỗi vai trò (`4 / 4 / 4`)** (`LEA-T1..T4` cho W01–W04; `T1..T4` cho W06/W07/W08/W05; `STU-T1..T4` cho W10–W13).
  2. **Bảo toàn toàn bộ 15 widgets `W01–W15`**, trong đó `W09` (Lịch giảng dạy), `W14` (Thông báo) và `W15` (Công việc ưu tiên) giữ nguyên quyền truy cập, dữ liệu và ghi nhận tương tác.
  3. **Bổ sung server-side `CorrectAnswer` validation:** Người dùng gửi câu trả lời (`SubmittedAnswer`), Backend tự đối chiếu với `CorrectAnswer` (hoặc quy tắc chuẩn hóa/tolerance số học) để tính `IsSuccessful` ở server — **không tin `IsSuccessful` do client gửi**.
  4. **Không tự bịa nội dung câu hỏi hoặc đáp án** khi chưa có dữ liệu nghiệp vụ chuẩn và phê duyệt từ GVHD.
- **Nội dung cần GVHD xác nhận:** Chốt phương án `4/4/4` (hay giữ `4/2/2` cho Pilot), duyệt nội dung câu hỏi & tiêu chí chấm `CorrectAnswer` cho cả 12 tác vụ.

---

### DEC-03 – `ConditionOrder` (`PROPOSED BASELINE`)

- **Yêu cầu gốc:** Mục VI.1 (dòng 300, 311) yêu cầu hoán đổi thứ tự `D0`, `D1`, `D2` để giảm *learning effect* (*"có thể dùng 6 thứ tự D0–D1–D2"*).
- **Hiện trạng thực tế:** `ExperimentModal.tsx` có 3 preset Latin Square chọn tay (`D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`); Backend (`TryResolveConditionSequenceIndex`) tính chính xác `ConditionSequenceIndex` ($1, 2, 3$) cho cả 6 hoán vị hợp lệ.
- **Proposed Baseline:**
  1. **Đề xuất 3 thứ tự Latin Square** (`D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`):
     - **Pilot:** Phân bổ thứ tự có kiểm soát bởi điều phối viên.
     - **Main Study:** Dự kiến phân bổ tự động và cân bằng theo `RoleId` tại Backend, khóa tự sửa.
  2. Lưu đầy đủ `ConditionOrder` và `ConditionSequenceIndex` (trên DB, JSON và bổ sung vào CSV `results`).
  3. **Phân biệt 3 thứ tự Latin Square vs 6 Permutations (hoán vị đầy đủ):**
     - *3 thứ tự Latin Square:* Đảm bảo mỗi điều kiện xuất hiện đúng 1 lần ở mỗi vị trí ($1, 2, 3$), cân bằng *position/order effect*, chỉ cần cỡ mẫu chia hết cho 3 (phù hợp Pilot 5–8 người hoặc 6 người = 2/vai trò). Tuy nhiên không cân bằng hoàn toàn cặp chuyển tiếp liền kề (*carryover effect*, ví dụ `D0` luôn đi trước `D1` ở 2/3 thứ tự).
     - *6 Permutations:* Thêm `D0->D2->D1`, `D1->D0->D2`, `D2->D1->D0`; cân bằng đồng thời cả *order effect* lẫn *carryover effect*. **Cần dùng 6 permutations** khi cỡ mẫu Main Study của từng vai trò đạt bội số của 6 (ví dụ 6 hoặc 12 người/vai trò → 18 hoặc 36 người tổng cộng).
  4. Không thay đổi protocol hiện hành khi chưa có xác nhận của GVHD.
- **Nội dung cần GVHD xác nhận:** Chọn 3 thứ tự Latin Square hay 6 permutations cho Main Study, và phê duyệt thời điểm bật tự động hóa ở Backend.

---

### DEC-04 – Pilot / Main Study và `Explainability ON/OFF` (`PROPOSED BASELINE`)

- **Yêu cầu gốc:**
  - Pilot: **5–8 người** (Tuần 17, dòng 384).
  - Main Study: mục tiêu **24–36 người** (dòng 300, chưa thay thế *power analysis*).
  - Thử nghiệm giải thích (Mục VI.3, dòng 328): So sánh `D2` không giải thích (`OFF`) và `D2` có giải thích (`ON`), giữ các yếu tố khác tương đương.
- **Hiện trạng thực tế:** `ExperimentSession` hiện chỉ lưu **01 cờ boolean `ShowExplanations`** cho toàn bộ phiên (phù hợp mặc định với *between-subjects* ON vs OFF).
- **Mâu thuẫn / Chuyển đổi cần ghi rõ:**
  - Tài liệu `docs/PHASE-3.5-GVHD-FINAL-DECISION-REQUEST.md` (Quyết định 4A) trước đó đề xuất `Explainability ON/OFF` theo *between-subjects* (0 sửa code).
  - **Phase 3.8A Proposed Baseline** đề xuất **Explainability ON/OFF trong `D2` theo within-subject, cân bằng thứ tự** (`D2-OFF → D2-ON` vs `D2-ON → D2-OFF`) để loại bỏ nhiễu biến thiên giữa các cá nhân và tăng sức mạnh thống kê với cỡ mẫu 24–36 người.
  - **Lưu ý tác động kỹ thuật:** Nếu áp dụng within-subject ON/OFF trên `D2`, cần mở rộng thiết kế phiên (ví dụ 2 lượt/sub-condition `D2_OFF` và `D2_ON` hoặc 2 khảo sát Trust riêng cho ON và OFF) — **không tự sửa code khi chưa có phê duyệt của GVHD**.
- **Proposed Baseline:**
  1. **Pilot:** Mục tiêu **5–8 người** theo kế hoạch gốc (ví dụ 6 người = 2/vai trò).
  2. **Main Study:** Mục tiêu **24–36 người**, bắt buộc chạy *power analysis* sau Pilot để chốt cỡ mẫu cuối cùng.
  3. **Explainability ON/OFF trong `D2`:** Đề xuất **within-subject**, cân bằng thứ tự (`OFF → ON` vs `ON → OFF`), giữ tương đương tuyệt đối thuật toán ranking (`A3`), dữ liệu, tác vụ tương đương, bố cục cơ sở và quyền truy cập.
- **Nội dung cần GVHD xác nhận:** Cỡ mẫu chính thức Pilot/Main, kế hoạch tuyển người, và chốt **within-subject** (cần mở rộng code) hay **between-subjects** (không cần sửa code) cho Explainability ON/OFF.

---

### DEC-05 – Exit Criteria và Ablation `A0–A3` (`PROPOSED BASELINE`)

- **Yêu cầu gốc:** Mục VI.2 & VI.4 (dòng 315–345): Ablation `A0`, `A1`, `A2`, `A3`, tách tập theo người dùng, không tối ưu trên tập kiểm tra cuối; `NDCG@K` & `Precision@K` dùng nhãn mức liên quan độc lập (không lấy ranking score làm ground truth).
- **Hiện trạng thực tế:**
  - `RecommendationEngineService.cs` đã cài đủ `A0`, `A1`, `A2`, `A3`, `POPULARITY`, `RECENCY_AWARE`.
  - **CHƯA có** script Python tính `NDCG@K`, `Precision@K`, `MRR@K` trong `scripts/` (`NOT VERIFIED`).
  - `InteractionsController.cs:673-674` đang cộng `LIKE`/`DISLIKE` vào `ImplicitScore` nếu gửi qua `/api/interactions`.
  - Header CSV `dataset=results` chưa có cột `ConditionSequenceIndex`.
- **Proposed Baseline:**
  1. Giữ nguyên đủ 4 cấu hình **`A0`, `A1`, `A2`, `A3`** (+ baseline `POPULARITY`, biến thể `RECENCY_AWARE`).
  2. Xây dựng **independent relevance labels** (từ widget mục tiêu tác vụ + đánh giá chuyên gia/hold-out theo người dùng; tuyệt đối không dùng ranking score làm ground truth).
  3. Lập kế hoạch **offline evaluation bằng Python**: `NDCG@K`, `Precision@K`, `MRR@K` ($K=3,5$).
  4. **Tách sạch explicit feedback (`LIKE`/`DISLIKE`/`RATING`) khỏi implicit feedback** (`VIEW`, `CLICK`, `FILTER`, `SEARCH`, `PIN`, `HIDE`, `MOVE`, `RESIZE`) trong cả backend ingestion (nếu được duyệt) lẫn pipeline offline ablation.
  5. Bổ sung cột **`ConditionSequenceIndex`** vào header CSV `dataset=results`.
  6. **Exit Criteria đề xuất trước Main Study:**
     - $\ge 90\%$ phiên Pilot hợp lệ đạt `COMPLETED`, 0 lỗi P0 (HTTP 500/mất dữ liệu/lỗi RBAC).
     - M10 CSV (`results` & `surveys`) sạch 100% (0 orphan, 0 duplicate, có `ConditionSequenceIndex`, mở chuẩn Excel).
     - Hoàn tất Pointer Drag `PT-05`, `CorrectAnswer` validation, script Python offline `A0–A3` và *power analysis*.
     - Thực hiện **code freeze** trước khi mở Main Study.
- **Nội dung cần GVHD xác nhận:** Phê duyệt Exit Criteria và quy trình tạo **independent relevance labels**.

---

### DEC-06 – Research Questions (`RQ1–RQ4` / `H1–H4`) và `D2` Protocol (`PROPOSED BASELINE`)

- **Yêu cầu gốc:** Mục I.4 (4 RQ/H) và Mục VI.1 (dòng 313: tách giai đoạn làm quen/thu thập tương tác khỏi giai đoạn đánh giá của `D2`).
- **Hiện trạng thực tế:** `docs/research/research-questions.md` đã chuẩn hóa 4 nhóm `RQ1–RQ4 / H1–H4` (`PROPOSED – PENDING GVHD APPROVAL`); `ExperimentModal` chưa có cơ chế khóa hồ sơ sở thích (*profile freeze*) giữa Learning Phase và Evaluation Phase của `D2`.
- **Proposed Baseline:**
  1. **Giữ đủ 4 nhóm nghiên cứu:**
     - **RQ1 / H1:** `D1` (Role-aware) so với `D0` (Fixed).
     - **RQ2 / H2:** `D2` (Role + Behavior, thuật toán `A3 = 0.4R+0.4I+0.2E` + Recency half-life 7 ngày) so với `D1` (Role-aware).
     - **RQ3 / H3:** Ablation `A0–A3` (Explicit vs Implicit feedback, đánh giá offline).
     - **RQ4 / H4:** Explainability `OFF` so với `ON` trong `D2`.
  2. **Đề xuất Protocol 2 pha cho `D2`:**
     - **Learning Phase (Pha thu thập hành vi):** Người tham gia tương tác khám phá để hệ thống xây dựng `UserPreferences` profile và đề xuất bố cục `D2`.
     - **Evaluation Phase (Pha đánh giá):** **Khóa `UserPreferences` profile** trước khi bắt đầu tính giờ tác vụ đánh giá; **không sử dụng dữ liệu tương tác phát sinh trong Evaluation Phase để thay đổi preference profile trong cùng lượt đánh giá** (tránh rò rỉ dữ liệu & dịch chuyển bố cục giữa chừng).
  3. **Giữ phân biệt tuyệt đối:** `D0/D1/D2` là *experiment conditions* (giao diện); `A0–A3` là *algorithm configurations* (xếp hạng); `ON/OFF` là *explainability factor* trong `D2`.
- **Nội dung cần GVHD xác nhận:** Phê duyệt nguyên văn **RQ1–RQ4 / H1–H4** và cơ chế **Learning Phase + Evaluation Phase (khóa profile)** trên `D2`.
