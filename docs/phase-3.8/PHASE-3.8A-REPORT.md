# PHASE 3.8A – BÁO CÁO TỔNG KẾT (DECISION BASELINE & IMPLEMENTATION PLAN)

**Dự án:** AdaptiveDashboardResearch (`DuongVuong05/adaptive-dashboard-research`)  
**Thời điểm hoàn tất:** 2026-12-08 (UTC+7)  
**Chế độ thực hiện:** **DOCUMENTATION ONLY** — Không triển khai Phase 3.8B, không sửa source code, không tạo/chạy migration, không kết nối live DB, không sửa `.env`, không thay đổi Git, không sửa/xóa tài liệu Phase 3.1–3.7.

---

## 1. TỔNG KẾT CÔNG VIỆC

Phase 3.8A đã chuẩn hóa bộ **6 quyết định baseline (`DEC-01` → `DEC-06`)** dưới trạng thái **`PROPOSED BASELINE`**, đối chiếu trực tiếp với kế hoạch nghiên cứu gốc `Ke_hoach_NCKH_Adaptive_Dashboard.md` và xây dựng kế hoạch triển khai kỹ thuật đầy đủ cho **11 GAP (`GAP-01` → `GAP-11`)** từ Phase 3.7.

**4 tài liệu đã tạo trong `docs/phase-3.8/`:**
1. `docs/phase-3.8/PHASE-3.8A-DECISION-BASELINE.md` — Chuẩn hóa 6 quyết định baseline (`DEC-01` → `DEC-06`), đối chiếu nguyên tắc bảo toàn kế hoạch gốc.
2. `docs/phase-3.8/PHASE-3.8A-IMPLEMENTATION-PLAN.md` — Kế hoạch triển khai chi tiết 10 mục cho từng GAP (`GAP-01`→`GAP-08` Pre-Pilot và `GAP-09`→`GAP-11` Pre-Main).
3. `docs/phase-3.8/PHASE-3.8A-GAP-DEPENDENCY-MATRIX.md` — Sơ đồ & bảng ma trận phụ thuộc theo 5 sóng triển khai.
4. `docs/phase-3.8/PHASE-3.8A-REPORT.md` — Báo cáo tổng kết Phase 3.8A (tài liệu này).

---

## 2. CÁC QUYẾT ĐỊNH ĐÃ CHUẨN HÓA (`PROPOSED BASELINE` – CHƯA ĐƯỢC GVHD PHÊ DUYỆT)

- **DEC-01 (`TrustScore` & `SatisfactionScore`):** Tách hoàn toàn hai biến, bỏ gán trùng `ExperimentsController.cs:908`; đề xuất thêm 1–3 câu Likert 1–5 đo `SatisfactionScore` riêng (hoặc bỏ cột này nếu GVHD chọn chỉ dùng SUS + Raw NASA-TLX + TrustScore).
- **DEC-02 (Tasks per Role):** Đề xuất cơ sở **`4/4/4`** (ghi rõ là *proposed baseline*, không phải quy định cứng của kế hoạch gốc vốn chỉ nêu 4 ví dụ Giảng viên `T1–T4`), bảo toàn đủ 15 widgets `W01–W15`, bổ sung **server-side `CorrectAnswer` validation** (không tin `IsSuccessful` từ client).
- **DEC-03 (`ConditionOrder`):** Đề xuất 3 thứ tự Latin Square (`D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`), Pilot phân bổ có kiểm soát, Main Study tự động cân bằng ở Backend; phân biệt rõ khi nào cần **6 permutations** (khi cỡ mẫu mỗi vai trò là bội số của 6 để khử cả *carryover effect*).
- **DEC-04 (Pilot/Main & Explainability):** Pilot **5–8 người** theo kế hoạch gốc, Main Study **24–36 người** (cần *power analysis* sau Pilot); đề xuất **Explainability ON/OFF trong `D2` theo within-subject, cân bằng thứ tự** *(ghi rõ mâu thuẫn/chuyển đổi so với đề xuất between-subjects ở `PHASE-3.5-GVHD-FINAL-DECISION-REQUEST.md` Quyết định 4A và tác động mở rộng code — chờ GVHD chốt)*.
- **DEC-05 (Exit Criteria & Ablation `A0–A3`):** Giữ đủ `A0–A3`, lập kế hoạch offline evaluation Python (`NDCG@K`, `Precision@K`, `MRR@K`) với **independent relevance labels**, tách sạch `LIKE`/`DISLIKE` khỏi `ImplicitScore`, bổ sung `ConditionSequenceIndex` vào CSV `results`, đề xuất Exit Criteria trước Main Study.
- **DEC-06 (RQ1–RQ4/H1–H4 & `D2` Protocol):** Giữ đủ 4 nhóm RQ/H; đề xuất `D2` gồm **Learning Phase** (xây dựng preference profile) và **Evaluation Phase** (**khóa profile**, không dùng tương tác Evaluation Phase thay đổi profile trong cùng lượt đánh giá).

---

## 3. NHỮNG ĐIỂM CÒN CẦN GVHD XÁC NHẬN

1. Thang đo cụ thể cho `SatisfactionScore` (`DEC-01`: thêm 1–3 câu Likert 1–5 hay bỏ cột).
2. Chấp thuận phương án `4/4/4`, nội dung 12 câu hỏi và đáp án chuẩn `CorrectAnswer` (`DEC-02`).
3. Chọn 3 thứ tự Latin Square hay 6 permutations cho Main Study (`DEC-03`).
4. Cỡ mẫu chính thức Pilot/Main, kế hoạch tuyển người, và chọn **within-subject** (cần sửa code `D2`) hay **between-subjects** (0 sửa code) cho Explainability ON/OFF (`DEC-04`).
5. Exit Criteria và phương pháp xây dựng **independent relevance labels** cho offline ablation `A0–A3` (`DEC-05`).
6. Phê duyệt nguyên văn **RQ1–RQ4 / H1–H4** và protocol 2 pha Learning → Evaluation (khóa profile) trên `D2` (`DEC-06`).

---

## 4. NHỮNG ĐIỂM CÒN THIẾU BẰNG CHỨNG (`NOT VERIFIED` / `UNKNOWN`)

- **Pointer Drag thực tế (`GAP-02`):** Chưa được kiểm thử bằng thao tác chuột thật trên Chrome (`NOT VERIFIED`).
- **Live DB Backup/Migration (`GAP-01`):** Chưa thực thi trên `adaptive_dashboard_db` (`NOT VERIFIED`).
- **Offline Evaluation `A0–A3` (`GAP-09`):** Chưa có script Python tính `NDCG@K`, `Precision@K`, `MRR@K` trong `scripts/` (`NOT VERIFIED`).
- **Một số chi tiết mã nguồn chưa đọc sâu trong phạm vi 3.8A (đã đánh dấu `UNKNOWN` để kiểm tra tại Phase 3.8B):** Quy trình tạo tài khoản trong `AdminAccountController.cs`, nội dung chi tiết `docs/research/sequence-model-design.md`, và tên file chính thức của các migration SQL mới (`002_*`) / script Python mới.

---

## 5. THỨ TỰ TRIỂN KHAI ĐỀ XUẤT (5 SÓNG)

- **Sóng 1 (Độc lập với GVHD, chỉ trên Test DB cô lập):** `GAP-02` (Pointer Drag `PT-05`) & `GAP-03` (Đồng bộ metadata `W12/W13/W15`).
- **Sóng 2 (Sau khi GVHD chốt `DEC-01`, `DEC-02`, `DEC-04`):** `GAP-07` (Tách `TrustScore`/`SatisfactionScore`), `GAP-04` (Seed 4 task bổ sung), `GAP-05` (Business data & Research accounts).
- **Sóng 3 (Sau Sóng 2 & `DEC-06`):** `GAP-06` (Server-side `CorrectAnswer` validation) & `GAP-08` (`D2` Learning Phase + Evaluation Phase khóa profile).
- **Sóng 4 (Cuối cùng trước Pilot – cần phê duyệt riêng):** `GAP-01` (Backup `pg_dump`, verify restore, chạy migration UP lên Live DB `adaptive_dashboard_db`) → Pre-Pilot Smoke Test.
- **Sóng 5 (Giữa Pilot và Main Study):** `GAP-10` (CSV `ConditionSequenceIndex` + Auto Latin Square), `GAP-09` (Python offline evaluation `A0–A3` + tách `LIKE`/`DISLIKE`), `GAP-11` (Dọn tài liệu `SASRec` lỗi thời).

---

## 6. NHỮNG RỦI RO KHÔNG ĐƯỢC BỎ QUA

1. **Mâu thuẫn thiết kế Explainability ON/OFF (`DEC-04`):** Đề xuất mới (within-subject trong `D2`) đòi hỏi thay đổi schema/logic `ExperimentSession` lớn hơn so với between-subjects ở Phase 3.5 — bắt buộc chốt với GVHD trước khi viết code.
2. **Trộn tín hiệu `LIKE`/`DISLIKE` vào `ImplicitScore` (`InteractionsController.cs:673-674`):** Nếu không tách sạch, kết quả ablation `A1` vs `A2` vs `A3` sẽ bị sai lệch nghiêm trọng.
3. **Tin `IsSuccessful` từ client (`GAP-06`):** Nếu chưa có server-side `CorrectAnswer` validation, tỷ lệ thành công tác vụ không có giá trị kiểm chứng khách quan.
4. **Rò rỉ dữ liệu Evaluation Phase vào `UserPreferences` (`GAP-08`):** Nếu không khóa profile khi vào Evaluation Phase của `D2`, giao diện và điểm xếp hạng có thể biến đổi ngay giữa lượt đánh giá.
5. **Dữ liệu rỗng cho tài khoản nghiên cứu mới (`GAP-05`):** Tài khoản `STUDENT`/`LECTURER` mới chưa gắn bản ghi học vụ và dữ liệu SV nguy cơ (`W08` hiện 0 SV) sẽ làm hỏng kịch bản `T3` và `STU-T1..T4`.
6. **Gộp nhiều thay đổi schema trước khi migrate Live DB (`GAP-01`):** Cần hoàn tất thiết kế schema của `GAP-06`/`GAP-07`/`GAP-08` trước khi chạy migration lên Live DB để tránh migrate nhiều lần rủi ro.

---

## 7. XÁC NHẬN AN TOÀN TUYỆT ĐỐI

- **Source code Backend / Frontend / Python:** **0 file bị sửa.**
- **SQL Migrations:** **0 file tạo mới, 0 file bị sửa, 0 migration được chạy.**
- **Live Database (`adaptive_dashboard_db`):** **0 kết nối, 0 thay đổi.**
- **`.env` / `appsettings` / secrets:** **0 thay đổi.**
- **Tài khoản nghiên cứu / Pilot / Main Study:** **0 tài khoản được tạo, 0 phiên được chạy.**
- **Git (`commit`, `push`, `checkout`, `reset`, `stash`):** **0 thao tác.**
- **Tài liệu lịch sử Phase 3.1–3.7:** **100% nguyên vẹn, không xóa hay ghi đè.**
