# PHASE 4.0 — FINAL READINESS REPORT

## 1. PILOT READINESS DECISION

# 🚦 NOT READY

**Lý do (bằng chứng):**

1. **Bảo mật chưa cho phép đưa người dùng thật vào hệ thống:**
   - B-01 (CRITICAL): khóa ký JWT nằm trong repo — bất kỳ ai đọc repo có thể giả mạo token bất kỳ tài khoản nào.
   - B-02 (CRITICAL): mật khẩu admin mặc định + bị ghi đè mỗi lần khởi động.
   - B-03 (HIGH): OTP/link reset bị ghi vào log ở cấu hình mặc định (SMTP trống).
   - B-16 (MEDIUM): sinh viên thiếu profile xem được toàn bộ thời khóa biểu.
2. **Tính hợp lệ khoa học của dữ liệu Pilot chưa được đảm bảo:**
   - B-06: người tham gia tự chọn phase/điều kiện/thứ tự — không có Latin Square, không kiểm soát server-side → dữ liệu thu được không thể dùng cho kết luận thống kê.
   - B-07a/b: D1 vẫn hiển thị card gợi ý thích ứng; D2 không tự thích ứng (baseline giống D1) → 3 điều kiện chưa phân biệt đúng bản chất nghiên cứu.
   - B-08: `IsSuccessful` do client khai báo (frontend luôn gửi `true`), không có `CorrectAnswer` server-side → chỉ số task success không đáng tin.
   - G-09: bộ task 4/4/4 chưa đủ (thiếu 4 task).
3. **Hạ tầng dữ liệu chưa an toàn:** B-10 — chạy test suite mặc định có thể ghi vào database thật.
4. **Chưa khóa phiên bản:** toàn bộ mã nguồn chưa commit (chỉ 1 commit ban đầu), không có tag để tái lập thực nghiệm.

**Điều kiện tối thiểu để chuyển sang READY WITH CONDITIONS:** hoàn thành P1-01, P1-02, P1-03, P1-06, P1-08, P1-10, P1-13, P2-01, P2-03, P2-06, P2-08 (xem Implementation Roadmap) + commit & tag phiên bản + backup DB.

---

## 2. FINAL RECOMMENDATION — TRẢ LỜI 7 CÂU HỎI

### 2.1 Hệ thống đã đáp ứng bao nhiêu phần trăm yêu cầu đề tài?

**43% PASS / 32% PARTIAL / 20% FAIL / 5% NOT VERIFIED** (44 yêu cầu truy vết được, cách tính ở `PHASE-4.0-REQUIREMENT-TRACEABILITY.md`).
Nếu tính PASS + PARTIAL là "đã triển khai ở mức chấp nhận được": **75%**. Lưu ý: 20% FAIL tập trung toàn bộ vào mảng đánh giá khoa học và kiểm soát thực nghiệm — là phần quyết định giá trị của luận án.

### 2.2 Nội dung nghiên cứu 3 đã triển khai đến đâu?

- **Đã xong:** mô hình toán học `S(u,w) = 0.4R + 0.4I + 0.2E` (đúng hệ số, có test), Role Profile (R từ bảng role-permission), Interaction Tracking (10 loại event → DB), Preference Modeling (implicit/explicit, chuẩn hóa, cold start), 6 nhánh thuật toán (A0–A3, POPULARITY, RECENCY_AWARE half-life 7 ngày), pipeline Layout (Preview→Accept→Save→Undo theo version), Explanation dạng template có giá trị thật.
- **Chưa xong / sai lệch:** Accept/Reject chưa vào explicit preference (B-11); LIKE/DISLIKE tính 2 lần (B-09); UI đánh giá nhiễu implicit (B-13); D2 chưa tự thích ứng (B-07b); D2 có/không Explanation chưa phải 2 điều kiện (G-04); không có SASRec (đúng hướng — chỉ cần gỡ nhãn cũ); toàn bộ mảng đánh giá offline (NDCG/Precision/thống kê) chưa có.

### 2.3 Thuật toán hiện tại có thể bảo vệ trước hội đồng khoa học không?

**Có thể bảo vệ được PHẦN THUẬT TOÁN** — với điều kiện trình bày đúng bản chất: đây là **weighted ranking rule-based (Hybrid Weighted Ranking)**, không phải học máy/SASRec. Công thức được triển khai chính xác, deterministic, có giải thích, có lưu model version — đủ chuẩn cho một đề tài kỹ thuật-phương pháp.

**Không thể bảo vệ được PHẦN ĐÁNH GIÁ** — nếu không có: ground truth độc lập, NDCG@k/Precision@k, thống kê suy luận, kiểm soát điều kiện thực nghiệm. Hội đồng sẽ hỏi "hiệu quả được chứng minh thế nào?" — hiện chưa có dữ liệu/chỉ số nào trả lời được. Việc dùng chính tín hiệu hành vi làm nhãn đánh giá (G-03) là điểm sẽ bị phản biện trực tiếp.

**Phải sửa trước khi trình bày:** mọi chỗ còn nhãn "SASRec"/"AI" (G-08), bảng trọng số cần document đầy đủ (SEARCH +1.5 là trọng số mới ngoài đề cương — cần được giải thích), và D0/D1/D2 phải khớp 1 định nghĩa duy nhất.

### 2.4 Những lỗi nào phải sửa trước tiên? (thứ tự ưu tiên)

1. B-01, B-02, B-03 (chuỗi chiếm quyền admin) — sửa ngay trước bất kỳ hoạt động nào khác.
2. B-16 (IDOR sinh viên) + B-10 (an toàn test DB).
3. G-08 + P1-08 (gỡ nhãn sai bản chất toàn bộ tài liệu).
4. B-09, B-13, B-11 (tín hiệu preference bị bóp méo — ảnh hưởng trực tiếp chất lượng nghiên cứu).
5. B-06, B-08, B-07a (tính hợp lệ dữ liệu thực nghiệm).
6. B-07b + G-10 (D2 thích ứng thực chất — là linh hồn của đề tài).

### 2.5 Những chức năng nào cần bổ sung?

- Server-side: Latin Square gán điều kiện; CorrectAnswer; Learning Phase D2; gắn session vào interaction; tách Satisfaction/Trust; lọc phase triệt để; bảng Task + endpoint W15.
- Python: script NDCG@k/Precision@k + thống kê suy luận + biểu đồ; sửa validator business key survey; nhãn ground truth độc lập.
- Frontend: trang hồ sơ sở thích + lịch sử layout; ẩn RecommendationCard ở D1; bỏ "success giả" của interaction service; đếm click thật; bỏ default `SUBJ_USER`.

### 2.6 Có thể tổ chức Pilot chưa?

**CHƯA** (xem mục 1). Với điều kiện tối thiểu đã liệt kê, có thể xem xét Pilot nội bộ 5–8 người — nhưng chỉ sau khi hoàn thành các task P0 của Phase 1 + P2-01/03/06/08 và khóa phiên bản.

### 2.7 Việc tiếp theo nên thực hiện là gì?

1. **Trình báo cáo kiểm toán này cho GVHD** và xin quyết định các điểm học thuật còn treo (DEC-01..06 của Phase 3.8A: định nghĩa D0/D1/D2, D2 hai pha, Explainability within/between-subject, quy trình gán nhãn độc lập).
2. **Chạy Phase 4.1 theo đúng thứ tự P0** của Implementation Roadmap (bảo mật → thực nghiệm → đánh giá → tài liệu), mỗi task kèm test + nghiệm thu.
3. **Backup + khóa phiên bản** (commit toàn bộ + tag) trước khi sửa bất cứ thứ gì.
4. Không đưa người dùng thật vào hệ thống khi B-01/B-02/B-03 còn tồn tại.

---

## 3. PHẦN CHƯA THỂ XÁC MINH (NOT VERIFIED) — TÓM TẮT

| Hạng mục | Lý do |
|---|---|
| Nội dung 2 file backup SQL trong repo | Chưa đọc theo nguyên tắc không lộ dữ liệu nhạy cảm |
| Giá trị thực của `.env` (có override mọi default không) | Không đọc secret |
| Live DB: metadata W12/W13/W15 đã sửa chưa; schema thực tế khớp SQL thủ công chưa | Không kết nối DB (quy tắc read-only an toàn) |
| Test suite chạy thực tế (65/65 PASS như Phase 3.8D ghi nhận) | Không chạy test vì nguy cơ ghi DB thật (B-10) |
| Hành vi cookie/CSRF trên môi trường production thật | Chưa có bằng chứng vận hành production |
| Có lịch tự động chạy pipeline Python ngoài repo không | Ngoài phạm vi kiểm tra |

---

*Báo cáo này là kết quả của đợt kiểm toán READ-ONLY Phase 4.0. Không có bất kỳ thay đổi mã nguồn, database, cấu hình hoặc Git nào được thực hiện trong quá trình kiểm toán.*
