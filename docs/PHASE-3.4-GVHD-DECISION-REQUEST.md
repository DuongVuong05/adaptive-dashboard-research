# PHASE 3.4 – HỒ SƠ XIN Ý KIẾN PHÊ DUYỆT HỌC THUẬT (GVHD)

**Dự án:** AdaptiveDashboardResearch  
**Đề tài:** Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng  
**Mục đích tài liệu:** Trình Giảng viên hướng dẫn (GVHD) xem xét và phê duyệt **6 quyết định học thuật** cùng các điều kiện bắt buộc trước khi triển khai **Pilot Study** thật.  
**Trạng thái hiện tại:** `CONDITIONAL GO` *(Tài liệu này là hồ sơ xin phê duyệt, KHÔNG phải lệnh cho phép triển khai Pilot)*.

---

## 1. BỐI CẢNH & HIỆN TRẠNG XÁC MINH KỸ THUẬT

Tính đến sau **Phase 3.1, 3.2 và 3.3A**, các bằng chứng kỹ thuật trên môi trường kiểm thử cô lập (`adaptive_dashboard_test_isolated`, PostgreSQL 16 tại `127.0.0.1:5443`) đã đạt:

- **Automated Backend & Integration Tests:** **63/63 PASS**, 0 FAIL, 0 SKIPPED (`Phase2GroupATests`, `Phase1RbacDataScopeTests`, `ExperimentEvaluationP7Tests`, `Phase1UnitTests`, `Phase2UnitTests`, `RealAccountAndSecurityUnitTests`).
- **Build:** Backend (`dotnet build`) và Frontend (`tsc -b && vite build`) đều **PASS (0 Error(s))**.
- **M10 CSV Verification trên Microsoft Excel 16.0 thật:** **PASS** cho cả `dataset=results` (18 cột, 109/109 dòng khớp DB) và `dataset=surveys` (34 cột, 58/58 dòng khớp DB), UTF-8 BOM chuẩn tiếng Việt, có `RoleCode` và `ConditionOrder`.
- **Browser Technical Dry-Run trên Chrome thật (`Chrome/158.0.8127.108`, profile cô lập):** **5/5 PASS (`BR-01` → `BR-05`)**, 0 lỗi JS console, 8 ảnh bằng chứng tại `docs/evidence/phase-3.3a/` *(ghi chú trung thực: thao tác kéo-thả chuột Drag ở `BR-03` chưa được mô phỏng bằng pointer drag thực tế)*.
- **Live Database (`adaptive_dashboard_db`):** **CHƯA migration** (giữ nguyên toàn vẹn, chưa áp dụng `000_Phase1_Phase2_PrerequisiteSchema_Up.sql` và `001_GroupA_MultiConditionSurveys_Up.sql`).
- **Minh bạch thuật toán đã triển khai:** Hệ thống hiện tại triển khai **Role-aware Hybrid Weighted Ranking** (`A0–A3`, cấu hình đầy đủ **`A3 = 0.4R + 0.4I + 0.2E`**) kết hợp **Recency-aware Decay** (half-life 7 ngày, $\lambda = \ln(2)/7$). **Chưa triển khai** `SASRec`, `Role-aware SASRec`, `Transformer`, hay `Deep Learning`.

---

## 2. TỔNG HỢP 6 QUYẾT ĐỊNH HỌC THUẬT CHỜ GVHD PHÊ DUYỆT

*(Trích xuất chính xác từ Mục E của `docs/PHASE-3.2-PILOT-READINESS-REPORT.md` và đối chiếu trực tiếp với mã nguồn cùng tài liệu nghiên cứu hiện tại.)*

---

### QUYẾT ĐỊNH 1: Biến `TrustScore` và `SatisfactionScore`

1. **Vấn đề cần quyết định:**  
   `TrustScore` (mức độ tin tưởng vào giải thích/đề xuất) và `SatisfactionScore` (mức độ hài lòng chung) là **hai biến phụ thuộc độc lập** cần thang đo riêng, hay có thể dùng **SUS + TrustScore** để đại diện cho trải nghiệm/hài lòng mà không cần cột `SatisfactionScore` trùng lặp?
2. **Tình trạng hiện tại trong source code và tài liệu nghiên cứu:**  
   - **Source code:** `ExperimentsController.cs` (dòng 908) hiện đang gán trực tiếp `session.SatisfactionScore = computedTrust` (hai biến nhận giá trị giống hệt nhau từ 5 câu Likert Trust).
   - **Tài liệu:** `docs/research/research-questions.md` (H3) nhắc đến *"mức độ hài lòng của người dùng"*; `docs/experiments/experiment-plan.md` (Mục 5.3) liệt kê 3 thang đo: **SUS (0–100)**, **NASA-TLX**, và **Trust & Perceived Control Score (1–5)** — không định nghĩa câu hỏi riêng cho Satisfaction.
3. **Các phương án khả thi:**
   - **Phương án 1A:** Tách rõ khái niệm — ngừng gán `SatisfactionScore = TrustScore`, chỉ báo cáo 3 chỉ số chuẩn hóa hiện có (**SUS**, **Raw NASA-TLX**, **TrustScore**) và ghi chú rõ trong phương pháp luận rằng SUS đo Usability/Satisfaction tổng quát, TrustScore đo độ tin cậy.
   - **Phương án 1B:** Bổ sung thêm câu hỏi đo riêng **Satisfaction** (thang Likert 1–5, ví dụ 1–3 câu) vào bảng khảo sát P7.2 và lưu độc lập vào `SatisfactionScore`.
   - **Phương án 1C:** Giữ nguyên cơ chế gán trùng hiện tại *(không khuyến nghị)*.
4. **Ưu điểm và nhược điểm từng phương án:**
   - *1A:* Ưu — không làm dài thêm bảng khảo sát (hiện đã có 10 câu SUS + 6 câu NASA-TLX + 5 câu Trust = 21 câu × 3 điều kiện = 63 câu), không cần đổi schema/UI trước Pilot; Nhược — cần diễn giải rõ ánh xạ với cụm từ "mức độ hài lòng" trong H3.
   - *1B:* Ưu — đo lường trực tiếp và tách bạch Satisfaction với Trust; Nhược — tăng gánh nặng khảo sát cho người tham gia và cần sửa Frontend/Backend/DB trước Pilot.
   - *1C:* Ưu — không cần sửa code; Nhược — rủi ro nghiêm trọng về tính hợp lệ cấu trúc (construct validity) khi bảo vệ/phản biện.
5. **Phương án đề xuất của nhóm nghiên cứu:**  
   Đề xuất **Phương án 1A** cho Pilot (bỏ gán trùng hoặc không dùng cột `SatisfactionScore` trong phân tích thống kê, báo cáo chuẩn bằng SUS + Raw NASA-TLX + TrustScore).
6. **Lý do khoa học và ảnh hưởng tới RQ/Hypothesis:**  
   Trong HCI, *Trust* (độ tin cậy vào hệ thống gợi ý/giải thích — phục vụ H4/RQ4) và *Satisfaction/Usability* (trải nghiệm khả dụng — phục vụ RQ3/H3) là hai khái niệm khác nhau. Gán đồng nhất hai giá trị sẽ tạo tương quan giả $r = 1.0$.
7. **Ảnh hưởng tới thiết kế thí nghiệm, dữ liệu thu thập và phân tích kết quả:**  
   - Nếu chọn **1A**: Dữ liệu CSV hiện tại (`SusScore`, `NasaTlxScore`, `TrustScore`) đã đủ sạch để phân tích ngay; chỉ cần bỏ việc trích dẫn cột `SatisfactionScore` trùng lặp.
   - Nếu chọn **1B**: Cần bổ sung câu hỏi khảo sát và chạy lại kiểm thử trước khi mở Pilot.
8. **Nội dung cần GVHD xác nhận:**  
   Chọn phương án (**1A** / **1B** / Khác) về cách đo lường và báo cáo `TrustScore` vs `SatisfactionScore`.

---

### QUYẾT ĐỊNH 2: Số lượng tác vụ thực nghiệm theo từng vai trò

1. **Vấn đề cần quyết định:**  
   Giữ nguyên cơ cấu số lượng tác vụ hiện tại (**Giảng viên: 4**, **Lãnh đạo: 2**, **Sinh viên: 2**) hay cần bổ sung để cân bằng số lượng tác vụ giữa các vai trò?
2. **Tình trạng hiện tại trong source code và tài liệu nghiên cứu:**  
   - **Source code & DB (`ExperimentTasks`):** Đã seed và xác minh 8 tác vụ active: `LECTURER` = 4 (`T1–T4`), `LEADERSHIP` = 2 (`LEAD_T1–T2`), `STUDENT` = 2 (`STU_T1–T2`). Với thiết kế within-subject 3 điều kiện (`D0/D1/D2`), tổng số lượt tác vụ mỗi người phải làm là: Giảng viên = **12 lượt**, Lãnh đạo = **6 lượt**, Sinh viên = **6 lượt**.
   - **Tài liệu:** `docs/experiments/experiment-plan.md` (Mục 3) mô tả chi tiết 4 tác vụ mẫu cho Giảng viên (`T1–T4`), chưa có bảng tương đương cho Lãnh đạo và Sinh viên.
3. **Các phương án khả thi:**
   - **Phương án 2A:** Giữ nguyên cơ cấu **4 / 2 / 2** (phản ánh độ phức tạp nghiệp vụ thực tế của vai trò Giảng viên là trọng tâm chính; phân tích thống kê chuẩn hóa theo thời gian trung bình/tác vụ và tách theo vai trò).
   - **Phương án 2B:** Bổ sung thêm 2 tác vụ cho `LEADERSHIP` (khai thác đủ W01–W04) và 2 tác vụ cho `STUDENT` (khai thác đủ W10–W13) để cân bằng **4 / 4 / 4** trước Main Study (có thể chạy Pilot với 4/2/2 hoặc 4/4/4 tùy GVHD).
4. **Ưu điểm và nhược điểm từng phương án:**
   - *2A:* Ưu — triển khai Pilot được ngay không cần thiết kế lại bộ đề bài; thời lượng làm bài của Sinh viên/Lãnh đạo ngắn gọn; Nhược — tổng thời lượng thực nghiệm và tải nhận thức (NASA-TLX) của Giảng viên cao gấp đôi 2 vai trò còn lại, gây bất đối xứng khi so sánh liên vai trò.
   - *2B:* Ưu — cân bằng hoàn toàn thiết kế thực nghiệm (4 tác vụ × 3 điều kiện = 12 lượt cho mọi vai trò), công bằng khi so sánh NASA-TLX và SUS giữa các nhóm vai trò; Nhược — cần biên soạn thêm 4 đề bài chuẩn hóa và cập nhật seed/test.
5. **Phương án đề xuất của nhóm nghiên cứu:**  
   Đề xuất **Phương án 2A** cho giai đoạn **Pilot** để kiểm tra thời lượng thực tế/tác vụ; dựa trên thời gian đo được ở Pilot sẽ chốt có mở rộng sang **2B (4/4/4)** cho **Main Study** hay không.
6. **Lý do khoa học và ảnh hưởng tới RQ/Hypothesis:**  
   Ảnh hưởng trực tiếp tới RQ1 (so sánh hành vi giữa các vai trò) và RQ3 (thời gian hoàn thành nhiệm vụ & tải nhận thức NASA-TLX). Nếu số lượng tác vụ không đều, cần kiểm soát yếu tố `Role` như biến phân tầng (stratification) hoặc chuẩn hóa trên từng tác vụ.
7. **Ảnh hưởng tới thiết kế thí nghiệm, dữ liệu thu thập và phân tích kết quả:**  
   Cơ chế hoàn thành phiên Mức A (`T × {D0, D1, D2}`) của Backend tự động đọc danh sách task active theo `RoleId`, nên mọi thay đổi số lượng task đều tương thích về mặt kỹ thuật, nhưng ảnh hưởng trực tiếp tới thời lượng ngồi thí nghiệm của người tham gia (ước lượng 15–30 phút).
8. **Nội dung cần GVHD xác nhận:**  
   Chấp thuận **4 / 2 / 2** cho Pilot (và quyết định hướng cân bằng cho Main Study), hay yêu cầu bổ sung đủ **4 / 4 / 4** ngay trước Pilot.

---

### QUYẾT ĐỊNH 3: Cơ chế phân bổ thứ tự điều kiện `ConditionOrder` (Latin Square)

1. **Vấn đề cần quyết định:**  
   Việc phân bổ thứ tự điều kiện (`D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`) nên được **điều phối thủ công** theo bảng phân công khi khởi tạo phiên, hay bắt buộc **Backend tự động gán vòng xoay Latin Square** và khóa không cho người tham gia tự đổi?
2. **Tình trạng hiện tại trong source code và tài liệu nghiên cứu:**  
   - **Source code:** `ExperimentModal.tsx` hiện cung cấp 3 preset Latin Square (`D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`), giá trị mặc định là `D0->D1->D2` và cho phép chọn tay. Backend (`ExperimentsController.TryResolveConditionSequenceIndex`) đã tính chính xác `ConditionSequenceIndex` (1, 2, 3) theo `ConditionOrder` thực tế của phiên và từ chối `400` nếu sai định dạng.
   - **Tài liệu:** `docs/experiments/experiment-plan.md` (Mục 3) quy định hoán đổi thứ tự bằng Latin Square hoặc 6 hoán vị để loại bỏ hiệu ứng học hỏi (learning/order effect).
3. **Các phương án khả thi:**
   - **Phương án 3A:** **Pilot** phân công thủ công có giám sát viên (check bảng phân bổ trước khi bấm bắt đầu); **Main Study** bổ sung cơ chế Backend tự động gán vòng xoay cân bằng (3 thứ tự Latin Square hoặc 6 hoán vị đầy đủ) theo từng `RoleId`.
   - **Phương án 3B:** Bắt buộc xây dựng cơ chế Backend tự động gán Latin Square ngay trước khi chạy Pilot.
   - **Phương án 3C:** Dùng phân công thủ công cho cả Pilot và Main Study (chỉ áp dụng khi có điều phối viên ngồi kèm 100% phiên).
4. **Ưu điểm và nhược điểm từng phương án:**
   - *3A:* Ưu — không làm chậm tiến độ Pilot (vì Pilot quy mô nhỏ, có giám sát viên trực tiếp), đồng thời đảm bảo an toàn chặt chẽ cho Main Study; Nhược — cần thêm 1 bước cập nhật nhỏ giữa Pilot và Main Study.
   - *3B:* Ưu — loại bỏ hoàn toàn sai sót con người ngay từ Pilot; Nhược — phải sửa Backend/Frontend và chạy lại regression trước Pilot.
   - *3C:* Ưu — không sửa code; Nhược — rủi ro người tham gia tự để mặc định `D0->D1->D2` nếu làm trực tuyến không có giám sát viên trực tiếp.
5. **Phương án đề xuất của nhóm nghiên cứu:**  
   Đề xuất **Phương án 3A** (Pilot có giám sát viên phân công thủ công theo bảng Latin Square; Main Study bật tự động phân bổ ở Backend).
6. **Lý do khoa học và ảnh hưởng tới RQ/Hypothesis:**  
   Trong thiết kế *within-subject*, nếu đa số người tham gia chạy `D0` trước và `D2` sau, hiệu ứng quen giao diện/đề bài (learning effect) sẽ làm thiên lệch (confound) kết quả kiểm định H1/H2/H3.
7. **Ảnh hưởng tới thiết kế thí nghiệm, dữ liệu thu thập và phân tích kết quả:**  
   Cả `ConditionOrder` và `ConditionSequenceIndex` đều đã được lưu trong DB (`ConditionOrder` đã có trong M10 CSV; `ConditionSequenceIndex` có trong JSON và DB, chưa có trong header CSV `results` — xem ghi nhận bổ sung). Cần phân bổ cân bằng giữa các thứ tự để kiểm định order effect bằng ANOVA/mixed-effects model.
8. **Nội dung cần GVHD xác nhận:**  
   Xác nhận dùng **3 thứ tự Latin Square** hay **6 hoán vị đầy đủ**, và chọn cơ chế phân bổ (**3A** / **3B** / **3C**).

---

### QUYẾT ĐỊNH 4: Quy mô mẫu Pilot (và định hướng cỡ mẫu Main Study)

1. **Vấn đề cần quyết định:**  
   Cỡ mẫu chính thức cho **Pilot Study** (số người tham gia trên mỗi vai trò và phân bổ `ShowExplanations ON/OFF`) là bao nhiêu?
2. **Tình trạng hiện tại trong source code và tài liệu nghiên cứu:**  
   - **Source code:** Hệ thống hỗ trợ tách biệt hoàn toàn `ExperimentPhase = PILOT` và `MAIN`, hỗ trợ cờ `ShowExplanations = true/false`, và hỗ trợ lọc riêng theo phase khi xuất M10 CSV.
   - **Tài liệu:** `docs/experiments/experiment-plan.md` chưa chốt con số cỡ mẫu cụ thể cho Pilot và Main Study.
3. **Các phương án khả thi:**
   - **Phương án 4A (Tham khảo tối thiểu cân bằng Latin Square):** **6–9 người** cho Pilot (2–3 người mỗi vai trò `LEADERSHIP`, `LECTURER`, `STUDENT`, đủ phủ 3 thứ tự Latin Square và cả 2 trạng thái `ShowExplanations` ON/OFF).
   - **Phương án 4B (Mở rộng):** **12–18 người** cho Pilot (4–6 người mỗi vai trò, đủ phủ đầy đủ tổ hợp 3 thứ tự × 2 mức `ShowExplanations` ON/OFF = 6 ô/vai trò).
   - **Phương án 4C:** Cỡ mẫu khác do GVHD ấn định trực tiếp theo khả năng tuyển mẫu thực tế của đơn vị.
4. **Ưu điểm và nhược điểm từng phương án:**
   - *4A:* Ưu — nhanh gọn, không lãng phí nguồn người tham gia của Main Study, đủ phát hiện lỗi quy trình, lỗi diễn đạt đề bài và ước lượng thời lượng; Nhược — chưa đủ kích thước để kiểm định thống kê suy diễn (chỉ dùng đánh giá khả thi và thống kê mô tả).
   - *4B:* Ưu — phủ kín ma trận `3 Latin Square × 2 Explain ON/OFF` cho từng vai trò, ước lượng được phương sai cho tính *power analysis*; Nhược — tốn nhiều mẫu tuyển dụng, có nguy cơ thu hẹp tập đối tượng còn lại cho Main Study (đặc biệt với vai trò Lãnh đạo).
5. **Phương án đề xuất của nhóm nghiên cứu:**  
   Đề xuất **Phương án 4A (6–9 người cho Pilot)** để tối ưu nguồn người tham gia (nhất là nhóm Lãnh đạo) và dành nguồn mẫu chính cho Main Study. **Không tự ấn định cỡ mẫu — chờ GVHD chốt con số chính thức.**
6. **Lý do khoa học và ảnh hưởng tới RQ/Hypothesis:**  
   Pilot không nhằm kết luận bác bỏ/chấp nhận giả thuyết (H1–H4) mà nhằm kiểm chứng tính khả thi quy trình, độ rõ của tác vụ, độ tin cậy dữ liệu và ước lượng phương sai/thời lượng để thiết kế cỡ mẫu Main Study. Dữ liệu Pilot được gắn nhãn `PILOT` và **không trộn** vào tập `MAIN`.
7. **Ảnh hưởng tới thiết kế thí nghiệm, dữ liệu thu thập và phân tích kết quả:**  
   Quyết định số lượng tài khoản nghiên cứu cần tạo (`PILOT_*`), lịch điều phối phòng máy/online và thời gian hoàn tất giai đoạn Pilot.
8. **Nội dung cần GVHD xác nhận:**  
   Chốt **số người tham gia Pilot cho từng vai trò** (`LEADERSHIP`, `LECTURER`, `STUDENT`), tỷ lệ `ShowExplanations ON/OFF`, và định hướng cỡ mẫu cho **Main Study**.

---

### QUYẾT ĐỊNH 5: Tiêu chí chuyển từ Pilot sang Main Study (Exit Criteria)

1. **Vấn đề cần quyết định:**  
   Những điều kiện bắt buộc nào phải đạt được sau khi kết thúc Pilot để được phép đóng Pilot, khóa phiên bản phần mềm (code freeze) và chuyển sang thu thập dữ liệu **Main Study**?
2. **Tình trạng hiện tại trong source code và tài liệu nghiên cứu:**  
   - **Source code:** Hệ thống đã có M10 Dashboard & CSV export hỗ trợ lọc `phase=PILOT` để rà soát chất lượng dữ liệu sau Pilot.
   - **Tài liệu:** Chưa có văn bản tiêu chí chuyển giai đoạn chính thức được GVHD ký duyệt.
3. **Các phương án khả thi:**
   - **Phương án 5A (Bộ tiêu chí 5 điểm chuẩn hóa):**
     1. Tỷ lệ phiên Pilot hợp lệ đạt trạng thái `COMPLETED` đạt ngưỡng yêu cầu (đề xuất $\ge 90\%$ hoặc 100% phiên không bị người tham gia tự bỏ dở).
     2. **0 lỗi nghiêm trọng (P0)** — không HTTP 500, không mất tiến độ khi reload, không sai lệch dữ liệu giữa UI và DB.
     3. Dữ liệu M10 CSV (`results` & `surveys`) kiểm tra trên Excel & Python sạch 100%: **0 bản ghi mồ côi (orphan)**, **0 trùng lặp**, đầy đủ `RoleCode`, `ConditionOrder`, `ExperimentPhase = PILOT`, `ShowExplanations`.
     4. Phản hồi từ người tham gia Pilot xác nhận đề bài tác vụ và câu hỏi khảo sát rõ ràng, thời lượng thực hiện nằm trong khung chấp nhận được.
     5. Khóa phiên bản mã nguồn & cấu hình thuật toán (code freeze) trước khi bắt đầu Main Study.
   - **Phương án 5B:** Bổ sung thêm yêu cầu kỹ thuật trước Main Study vào Exit Criteria: bắt buộc hoàn thiện cột `ConditionSequenceIndex` trong CSV `results` và script Python tính offline ranking metrics (`MRR`/`NDCG`/`Precision@K`) trước khi mở Main Study.
4. **Ưu điểm và nhược điểm từng phương án:**
   - *5A:* Ưu — tập trung trực tiếp vào chất lượng dữ liệu thực nghiệm và độ ổn định hệ thống; Nhược — phần script phân tích offline sẽ làm song song hoặc sau Main Study.
   - *5B:* Ưu — bảo đảm pipeline phân tích đầu-cuối (end-to-end) sẵn sàng trước khi thu dữ liệu chính; Nhược — kéo dài thêm thời gian chuẩn bị giữa Pilot và Main Study.
5. **Phương án đề xuất của nhóm nghiên cứu:**  
   Đề xuất **Phương án 5B** (áp dụng đầy đủ 5 tiêu chí của 5A + hoàn thiện cột `ConditionSequenceIndex` trên CSV và script phân tích Python trước khi mở Main Study).
6. **Lý do khoa học và ảnh hưởng tới RQ/Hypothesis:**  
   Đảm bảo tính tái lập (reproducibility) và độ tin cậy nội tại (internal validity): không sửa thuật toán/giao diện giữa chừng trong Main Study.
7. **Ảnh hưởng tới thiết kế thí nghiệm, dữ liệu thu thập và phân tích kết quả:**  
   Tạo mốc kiểm soát (quality gate) rõ ràng giữa Pilot và Main Study, tránh thu thập dữ liệu Main Study khi còn lỗi ẩn về dữ liệu hoặc đề bài.
8. **Nội dung cần GVHD xác nhận:**  
   Phê duyệt danh mục tiêu chí chuyển Pilot → Main Study (**5A** / **5B** / bổ sung điều chỉnh).

---

### QUYẾT ĐỊNH 6: Câu chữ `RQ2` / `H2` trong `research-questions.md` và đồng bộ hóa hệ thống giả thuyết

1. **Vấn đề cần quyết định:**  
   Có phê duyệt chỉnh sửa nguyên văn **RQ2 / H2** trong `docs/research/research-questions.md` (hiện vẫn ghi `Role-aware SASRec`) cho khớp với thuật toán đã triển khai thực tế (**Role-aware Hybrid Weighted Ranking `A3`** & **Recency-aware Decay**), đồng thời thống nhất hệ thống đánh số giả thuyết giữa `research-questions.md` (`H1–H3`) và `experiment-plan.md` (`H1–H4`, có thêm `H4` về Explanation) hay không?
2. **Tình trạng hiện tại trong source code và tài liệu nghiên cứu:**  
   - **Source code (`RecommendationEngineService`):** Triển khai **Role-aware Hybrid Weighted Ranking** (`A0–A3`, với `A3 = 0.4R + 0.4I + 0.2E`) và **Recency-aware Decay** (half-life 7 ngày), cùng baseline `PopularityBased` và `RoleBased` (`A0`). **Chưa triển khai** `SASRec`, `Role-aware SASRec`, `Transformer`, hay `Deep Learning`.
   - **Tài liệu `docs/research/research-questions.md`:**
     - `RQ2` & `H2` gốc vẫn nhắc `Role-aware SASRec` (được giữ nguyên theo nguyên tắc không tự sửa câu chữ RQ/H).
     - Phase 3.1B đã bổ sung **Mục 4 (Implementation Alignment)** đối chiếu trung thực thuật toán thực tế và ghi rõ `SASRec`/Deep Learning chỉ là hướng mở rộng.
   - **Tài liệu `docs/experiments/experiment-plan.md`:**
     - Đang định nghĩa **4 giả thuyết khác cách đánh số**: `H1` (D1 < D0 về thời gian), `H2` (D2 > D1), `H3` (Implicit + Explicit > từng loại riêng lẻ), `H4` (Explanation tăng Trust & Acceptance).
   - **Tài liệu kiến trúc phụ:** `docs/architecture/database-schema.md` (dòng 101) và `docs/architecture/frontend-design.md` (dòng 10, 52) vẫn còn chữ `RoleAwareSASRec`/`SASRec`.
3. **Các phương án khả thi:**
   - **Phương án 6A (Khuyến nghị):** Phê duyệt cập nhật nguyên văn `RQ2`/`H2` sang **Role-aware Hybrid Weighted Ranking (`A3`) kết hợp Recency-aware Decay** so với các baseline (`PopularityBased`, `RoleBased`, `A0/A1/A2`); bổ sung chính thức **RQ4 / H4** về tác động của **Explanation (`ShowExplanations` ON vs OFF)**; đồng bộ nhất quán đánh số `H1–H4` giữa `research-questions.md` và `experiment-plan.md`; và dọn bỏ tham chiếu `SASRec` ở 2 tài liệu kiến trúc phụ (chỉ giữ mục *Future Work*).
   - **Phương án 6B:** Giữ nguyên `RQ2`/`H2` với `Role-aware SASRec` và bổ sung kế hoạch triển khai mô hình `Role-aware SASRec` (Python/PyTorch) trước khi đánh giá offline RQ2 (kéo dài phạm vi kỹ thuật đáng kể).
   - **Phương án 6C:** Giữ nguyên nguyên văn đề cương `RQ1–RQ3` trong `research-questions.md`, chỉ dùng Mục 4 (*Implementation Alignment*) để giải trình phạm vi thực thi hiện tại.
4. **Ưu điểm và nhược điểm từng phương án:**
   - *6A:* Ưu — 100% nhất quán giữa câu hỏi nghiên cứu, giả thuyết, thiết kế thực nghiệm (`D0/D1/D2`, `A0–A3`, `ShowExplanations ON/OFF`) và hệ thống minh chứng thực tế; tránh hoàn toàn rủi ro bị phản biện chất vấn "khai báo SASRec nhưng không có model"; Nhược — cần GVHD phê duyệt điều chỉnh câu chữ đề cương.
   - *6B:* Ưu — giữ nguyên hướng deep learning ban đầu; Nhược — khối lượng kỹ thuật lớn, thiếu tập dữ liệu chuỗi tương tác đủ lớn trước Main Study để huấn luyện Transformer/SASRec có ý nghĩa thống kê.
   - *6C:* Ưu — không sửa đề cương; Nhược — tồn tại độ vênh trực tiếp giữa RQ2/H2 và phần thực nghiệm thực tế, đồng thời còn lệch đánh số `H1–H3` vs `H1–H4` giữa hai tài liệu.
5. **Phương án đề xuất của nhóm nghiên cứu:**  
   Đề xuất **Phương án 6A**. *(Nhóm nghiên cứu KHÔNG tự ý sửa câu chữ RQ/H khi chưa có chữ ký phê duyệt của GVHD.)*
6. **Lý do khoa học và ảnh hưởng tới RQ/Hypothesis:**  
   Đảm bảo tính trung thực học thuật (academic integrity) và khả năng kiểm chứng trực tiếp từng giả thuyết bằng dữ liệu thực nghiệm thu được từ hệ thống.
7. **Ảnh hưởng tới thiết kế thí nghiệm, dữ liệu thu thập và phân tích kết quả:**  
   - Nếu chọn **6A**: Toàn bộ thiết kế `D0/D1/D2`, ablation `A0–A3`, `ShowExplanations ON/OFF` và bộ CSV M10 ánh xạ 1-1 vào `RQ1–RQ4` / `H1–H4`.
   - Nếu chọn **6B**: Phải bổ sung giai đoạn thu thập chuỗi dữ liệu lớn và xây dựng/đánh giá model SASRec trước khi đóng RQ2.
8. **Nội dung cần GVHD xác nhận:**  
   Chọn phương án (**6A** / **6B** / **6C**) đối với câu chữ `RQ2`/`H2`, việc chính thức hóa `RQ4`/`H4` (Explainability) và đồng bộ đánh số giữa `research-questions.md` và `experiment-plan.md`.

---

## 3. ĐÁNH GIÁ THIẾT KẾ THỰC NGHIỆM (HIỆN TRẠNG TRIỂN KHAI VS TÀI LIỆU)

| Hạng mục thiết kế thực nghiệm | Đã triển khai (Có bằng chứng) | Mới chỉ có trong tài liệu | Chưa triển khai | Cần GVHD phê duyệt |
|---|---|---|---|---|
| **Ba điều kiện `D0`, `D1`, `D2`** | Đầy đủ Backend + Frontend (`D0` cố định & ẩn `RecommendationCard`; `D1` theo vai trò; `D2` thích ứng). Đã PASS trên 63/63 tests & Chrome thật. | Khớp `experiment-plan.md`. | Không. | Không (đã ổn định). |
| **Within-subject experiment (3 điều kiện/phiên)** | Đầy đủ 1–N survey (`D0/D1/D2`), hoàn thành Mức A (`T × {D0,D1,D2}` + 3 survey), `409` khi thiếu, khóa `SELECT ... FOR UPDATE`, khôi phục sau reload/logout-login. | Khớp `experiment-plan.md`. | Migration UP chưa chạy lên Live DB `adaptive_dashboard_db`. | Phê duyệt lịch migrate Live DB. |
| **`ConditionOrder` & `ConditionSequenceIndex`** | Backend tính đúng 1-based `ConditionSequenceIndex` theo `ConditionOrder` (`Unit10`, `Integration06` PASS); UI stepper hiển thị đúng thứ tự thực tế (`BR-01` PASS). | Khớp thiết kế counterbalancing. | Cột `ConditionSequenceIndex` **chưa có trong header CSV `dataset=results`** (đã có trong DB & JSON; CSV đã có `ConditionOrder` và `Condition`). | Xác nhận có cần bổ sung cột này vào CSV trước Main Study. |
| **Phân bổ thứ tự điều kiện giữa người tham gia** | UI `ExperimentModal` có 3 preset Latin Square (`D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`), chọn thủ công. | `experiment-plan.md` nêu Latin Square hoặc 6 hoán vị. | Cơ chế Backend tự động gán vòng xoay Latin Square & khóa chọn tay. | **Quyết định 3** (3 vs 6 thứ tự; thủ công vs tự động). |
| **Phân tách `PILOT` và `MAIN`** | Cột `ExperimentPhase` (`PILOT`/`MAIN`), UI chọn phase, M10 lọc riêng theo `phase`. | Đã ghi nhận trong kế hoạch triển khai. | Chưa áp dụng migration lên Live DB; chưa chốt cỡ mẫu & tiêu chí chuyển pha. | **Quyết định 4 & 5**. |
| **`ShowExplanations` ON/OFF** | Đầy đủ từ DB → API → `DashboardContext` → `RecommendationCard` (OFF ẩn Explanation + P7.1, giữ nguyên card & thao tác; ON hiện đầy đủ; `BR-02` PASS). | Có trong `experiment-plan.md` (H4); chưa có trong `research-questions.md` (RQ1–RQ3). | Không (về kỹ thuật). | **Quyết định 6** (chính thức hóa RQ4/H4). |
| **Số lượng tác vụ theo vai trò** | DB seed & kiểm thử 8 task active: `LECTURER` (4), `LEADERSHIP` (2), `STUDENT` (2). | `experiment-plan.md` mới liệt kê 4 task của Giảng viên. | Chưa có thêm 2 task cho Leadership & 2 task cho Student nếu chọn cân bằng 4/4/4. | **Quyết định 2**. |
| **`SUS`, `Raw NASA-TLX`, `TrustScore`, `SatisfactionScore`** | `SUS` (10 câu, 0–100), `Raw NASA-TLX` (6 câu, 0–100), `TrustScore` (5 câu, 1–5) đã triển khai đầy đủ theo từng điều kiện `D0/D1/D2` và xuất CSV Excel chuẩn. | `experiment-plan.md` liệt kê SUS, NASA-TLX, Trust. | `SatisfactionScore` hiện bị gán trùng `TrustScore` (`ExperimentsController.cs:908`), chưa có thang đo riêng. | **Quyết định 1**. |
| **Thuật toán xếp hạng (`A0–A3`, Recency vs SASRec)** | Đã triển khai **Role-aware Hybrid Weighted Ranking `A0–A3`** (`A3 = 0.4R + 0.4I + 0.2E`) + **Recency-aware Decay (half-life 7 ngày)** + baseline `PopularityBased`/`RoleBased`. | `research-questions.md` (RQ2/H2 gốc), `database-schema.md:101`, `frontend-design.md:10,52` còn nhắc `SASRec`. | **CHƯA triển khai** `SASRec`, `Role-aware SASRec`, `Transformer`, hay `Deep Learning`. | **Quyết định 6**. |
| **Chỉ số thuật toán offline (`MRR`, `NDCG`, `Precision@K`, `Recall@K`, `HR@K`)** | Đã có dữ liệu tương tác (`UserInteractions`, `Recommendations`, `WidgetFeedbacks`) và 3 script tiền xử lý trong `scripts/`. | Đã mô tả trong `research-questions.md` (Mục 3) & `experiment-plan.md` (Mục 5.2). | **Chưa triển khai** script Python tính thực tế `MRR`, `NDCG@K`, `Precision@K`, `Recall@K`, `HR@K`. | Xác nhận mốc hoàn thiện (trước Main Study / giai đoạn Analysis). |

---

## 4. BẢNG TÓM TẮT & XÁC NHẬN PHÊ DUYỆT CỦA GVHD

| STT | Quyết định | Phương án đề xuất | Lựa chọn của GVHD | Ghi chú / Chỉ đạo của GVHD |
|---:|---|---|---|---|
| 1 | `TrustScore` vs `SatisfactionScore` | **1A** (Bỏ gán trùng, báo cáo SUS + NASA-TLX + TrustScore) | `[ ] 1A` `[ ] 1B` `[ ] Khác` | |
| 2 | Số lượng tác vụ theo vai trò (`4/2/2` vs `4/4/4`) | **2A** (Giữ `4/2/2` cho Pilot, đánh giá lại cho Main) | `[ ] 2A` `[ ] 2B` `[ ] Khác` | |
| 3 | Phân bổ `ConditionOrder` (Latin Square) | **3A** (Pilot thủ công có giám sát; Main tự động Backend) | `[ ] 3A` `[ ] 3B` `[ ] 3C` | |
| 4 | Quy mô mẫu Pilot (& định hướng Main Study) | **4A** (Tham khảo 6–9 người / 2–3 người mỗi vai trò) | `[ ] 4A` `[ ] 4B` `[ ] Khác: ___` | |
| 5 | Tiêu chí chuyển Pilot → Main Study | **5B** (5 tiêu chí chất lượng + cột CSV & script Python) | `[ ] 5A` `[ ] 5B` `[ ] Khác` | |
| 6 | Câu chữ `RQ2/H2` & đồng bộ `RQ4/H4` | **6A** (Cập nhật sang `HybridWeightedRanking A3` + `Recency` & chuẩn hóa `H1–H4`) | `[ ] 6A` `[ ] 6B` `[ ] 6C` | |

**Xác nhận của Giảng viên hướng dẫn:**
- [ ] Đồng ý triển khai giai đoạn **Pilot Study** sau khi hoàn tất các điều kiện kỹ thuật bắt buộc (Backup + Migration Live DB + Pre-Pilot Smoke Test gồm Drag thực tế).
- [ ] Yêu cầu bổ sung / chỉnh sửa trước khi triển khai Pilot (ghi rõ ở cột Ghi chú).

- **Họ và tên GVHD:** ........................................................................  
- **Chữ ký & Ngày xác nhận:** ............................................................
