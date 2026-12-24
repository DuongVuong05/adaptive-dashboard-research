# PHIẾU ĐÁNH GIÁ MỨC ĐỘ HỮU ÍCH WIDGET SAU PHIÊN (SECONDARY GROUND TRUTH — HƯỚNG `2A`)

- **Dự án:** AdaptiveDashboardResearch
- **Quyết định nền tảng:** `QD-1 PA-3 v1.1` (Hướng `2A`, đã được GVHD phê duyệt ngày `2026-12-23`)
- **Mục đích:** Thu thập nhãn **Secondary Ground Truth (`User–Widget`)** độc lập bên ngoài hệ thống (phiếu giấy hoặc Google Form) ngay sau khi người tham gia hoàn thành phiên thực nghiệm.
- **Lưu ý phương pháp luận bắt buộc:**
  1. **Không sửa Frontend/Backend/DB Live PILOT.**
  2. **Không hiển thị** bất kỳ thứ hạng đề xuất (`Rank`), điểm số (`Score`, `R/I/E`, `MatchPercentage`) hay tên thuật toán (`A0–A3`) nào trên phiếu.
  3. **Sắp xếp danh sách widget theo thứ tự bảng chữ cái tiếng Việt (A → Z)** để phá bỏ hoàn toàn mỏ neo vị trí của cả `D0` (mã widget tăng dần) lẫn `D1` (ưu tiên theo vai trò).
  4. **Không gộp** điểm phiếu này với Primary GT (`Role–Task–Widget`) thành một điểm duy nhất.
  5. Ghi nhận trong *Threats to Validity*: câu trả lời sau phiên vẫn có thể chịu ảnh hưởng dư âm trải nghiệm Dashboard trước đó (*post-session exposure carryover*).

---

## HƯỚNG DẪN DÀNH CHO ĐIỀU PHỐI VIÊN (TRƯỚC KHI PHÁT PHIẾU)

1. Phát phiếu **ngay sau khi** phiên thực nghiệm trên hệ thống chuyển sang trạng thái `COMPLETED` (trong vòng 5 phút, trước khi người tham gia rời phòng).
2. Chọn **đúng 1 phần phiếu theo vai trò của người tham gia**:
   - **Pilot định lượng (`PA3-A`):** Chỉ sử dụng **Mẫu A (`LECTURER` — 7 widget)** và **Mẫu B (`STUDENT` — 6 widget)**.
   - **Main Study (`PA4-M1`):** Sử dụng đủ **Mẫu A (`LECTURER`)**, **Mẫu B (`STUDENT`)** và **Mẫu C (`LEADERSHIP` — 6 widget)**.
3. Điều phối viên điền sẵn (hoặc kiểm tra người tham gia điền chính xác) 3 mã định danh **không chứa PII**:
   - `ExperimentPhase`: `PILOT` hoặc `MAIN`
   - `ParticipantCode`: đúng mã ẩn danh trên hệ thống (ví dụ `PILOT_LEC_01`, `PILOT_STU_01`) — **tuyệt đối không ghi họ tên/email lên phiếu này** (ánh xạ họ tên ↔ `ParticipantCode` giữ ở bảng khóa riêng ngoài hệ thống và hủy trong 30 ngày sau Main Study).
   - `ExperimentSessionCode`: mã phiên (hoặc UUID phiên thực nghiệm vừa hoàn thành).
4. Nhập dữ liệu sau thu vào file [secondary_user_widget_pilot_template_v1.0.0.csv](../../../data/ground_truth/secondary_user_widget_pilot_template_v1.0.0.csv) (lưu bản chính thức thành `secondary_user_widget_pilot_v1.0.0.csv`), kiểm tra đủ số dòng (`7 × N_lecturer + 6 × N_student`) và khóa SHA-256 riêng trong `manifest.json`.

---

## THANG ĐIỂM ĐÁNH GIÁ CHUNG (ÁP DỤNG CHO MỌI MẪU)

> **Câu hỏi hướng dẫn cho người tham gia:**
> *"Dựa trên nhu cầu theo dõi hoạt động đào tạo thực tế ở vai trò của bạn, hãy đánh giá mức độ hữu ích cá nhân của từng thành phần thông tin (Widget) dưới đây bằng cách khoanh tròn/chọn **một** mức điểm từ `0` đến `2`. Không có đáp án đúng hay sai."*

| Mức điểm | Nhãn | Mô tả ý nghĩa |
|---:|---|---|
| **`0`** | **Không hữu ích / Không phù hợp** | Tôi hiếm khi hoặc không cần dùng widget này trong công việc/học tập hằng ngày; có thể ẩn hoặc đặt ở cuối trang. |
| **`1`** | **Hữu ích mức trung bình / Hỗ trợ ngữ cảnh** | Có ích khi cần tham khảo thêm hoặc kiểm tra định kỳ, nhưng không phải thông tin cần ưu tiên nhìn thấy ngay đầu tiên. |
| **`2`** | **Rất hữu ích / Thiết yếu** | Rất quan trọng với nhu cầu cá nhân của tôi; tôi muốn thấy ngay ở vị trí nổi bật nhất mỗi khi mở Dashboard. |

---

## MẪU A — DÀNH CHO VAI TRÒ GIẢNG VIÊN (`LECTURER`, 7 WIDGET — XẾP A → Z)

**Thông tin phiên (không ghi họ tên/email):**
- Đợt thực nghiệm (`ExperimentPhase`): `[ ] PILOT   [ ] MAIN`
- Mã người tham gia (`ParticipantCode`): `______________________`
- Mã phiên thực nghiệm (`ExperimentSessionCode`): `____________________________________`
- Ngày/giờ thu phiếu (UTC+7): `____ / ____ / 2026   ____ : ____`
- Kênh thu (`CollectionChannel`): `[ ] PAPER_FORM   [ ] GOOGLE_FORM`

| STT | Tên Widget *(xếp A → Z)* | Mã | Mô tả ngắn nội dung hiển thị | Điểm hữu ích cá nhân *(chọn 1)* | Ghi chú *(không bắt buộc)* |
|---:|---|---|---|---|---|
| 1 | **Công việc ưu tiên** | `W15` | Danh sách tác vụ cần xử lý ngay theo vai trò giảng viên (duyệt điểm, nhắc hạn, xem lịch). | `( ) 0   ( ) 1   ( ) 2` | |
| 2 | **Lịch giảng dạy** | `W09` | Thời khóa biểu lịch dạy trong tuần, phòng học và ca giảng dạy của giảng viên. | `( ) 0   ( ) 1   ( ) 2` | |
| 3 | **Phân bố điểm lớp** | `W07` | Phổ điểm quá trình, điểm thi và điểm trung bình theo từng lớp học phần phụ trách. | `( ) 0   ( ) 1   ( ) 2` | |
| 4 | **Sinh viên có nguy cơ** | `W08` | Danh sách cảnh báo sinh viên vắng nhiều, điểm quá trình/GPA thấp có nguy cơ học vụ. | `( ) 0   ( ) 1   ( ) 2` | |
| 5 | **Thông báo & Tin tức** | `W14` | Bảng tin thông báo chung từ nhà trường và khoa dành cho giảng viên. | `( ) 0   ( ) 1   ( ) 2` | |
| 6 | **Tiến độ bài tập** | `W05` | Tiến độ giao/nộp bài, bài tập còn tồn đọng và hạn chót chấm bài của các học phần. | `( ) 0   ( ) 1   ( ) 2` | |
| 7 | **Tỷ lệ nộp bài** | `W06` | Tỷ lệ sinh viên nộp bài đúng hạn, nộp muộn và chưa nộp theo từng lớp học phần. | `( ) 0   ( ) 1   ( ) 2` | |

*(Cảm ơn bạn đã hoàn thành phiếu đánh giá!)*

---

## MẪU B — DÀNH CHO VAI TRÒ SINH VIÊN (`STUDENT`, 6 WIDGET — XẾP A → Z)

**Thông tin phiên (không ghi họ tên/email):**
- Đợt thực nghiệm (`ExperimentPhase`): `[ ] PILOT   [ ] MAIN`
- Mã người tham gia (`ParticipantCode`): `______________________`
- Mã phiên thực nghiệm (`ExperimentSessionCode`): `____________________________________`
- Ngày/giờ thu phiếu (UTC+7): `____ / ____ / 2026   ____ : ____`
- Kênh thu (`CollectionChannel`): `[ ] PAPER_FORM   [ ] GOOGLE_FORM`

| STT | Tên Widget *(xếp A → Z)* | Mã | Mô tả ngắn nội dung hiển thị | Điểm hữu ích cá nhân *(chọn 1)* | Ghi chú *(không bắt buộc)* |
|---:|---|---|---|---|---|
| 1 | **Công việc ưu tiên** | `W15` | Danh sách tác vụ cần xử lý ngay đối với sinh viên (bài tập sắp hạn, lịch học cần lưu ý). | `( ) 0   ( ) 1   ( ) 2` | |
| 2 | **Kết quả học tập cá nhân** | `W10` | Bảng điểm các học phần đang học, điểm quá trình, điểm thành phần và điểm tổng kết cá nhân. | `( ) 0   ( ) 1   ( ) 2` | |
| 3 | **Lịch học** | `W13` | Thời khóa biểu các lớp học phần trong tuần, phòng học và thông báo đổi lịch trong ngày. | `( ) 0   ( ) 1   ( ) 2` | |
| 4 | **Thông báo & Tin tức** | `W14` | Bảng tin thông báo chung từ nhà trường và khoa dành cho sinh viên. | `( ) 0   ( ) 1   ( ) 2` | |
| 5 | **Tiến độ bài tập cá nhân** | `W11` | Danh sách bài tập cần nộp, trạng thái chưa nộp/đã nộp và hạn nộp sắp tới của bản thân. | `( ) 0   ( ) 1   ( ) 2` | |
| 6 | **Tiến độ học tập cá nhân** | `W12` | Tiến độ tích lũy tín chỉ, điểm GPA tích lũy (hệ 4.0 / hệ 10) và đồ thị kết quả học tập qua các kỳ. | `( ) 0   ( ) 1   ( ) 2` | |

*(Cảm ơn bạn đã hoàn thành phiếu đánh giá!)*

---

## MẪU C — PHỤ LỤC DÀNH CHO MAIN STUDY: VAI TRÒ LÃNH ĐẠO (`LEADERSHIP`, 6 WIDGET — XẾP A → Z)

> **Lưu ý (`QD-4 PA3-A`):** **Không dùng Mẫu C trong mẫu Pilot định lượng.** Chỉ sử dụng khi triển khai Main Study (`PA4-M1`) sau khi đã tách quyền coordinator khỏi `RoleCodes.Leadership` ở BƯỚC 5.6.

**Thông tin phiên (không ghi họ tên/email):**
- Đợt thực nghiệm (`ExperimentPhase`): `[ ] MAIN`
- Mã người tham gia (`ParticipantCode`): `______________________`
- Mã phiên thực nghiệm (`ExperimentSessionCode`): `____________________________________`
- Ngày/giờ thu phiếu (UTC+7): `____ / ____ / 2026   ____ : ____`
- Kênh thu (`CollectionChannel`): `[ ] PAPER_FORM   [ ] GOOGLE_FORM`

| STT | Tên Widget *(xếp A → Z)* | Mã | Mô tả ngắn nội dung hiển thị | Điểm hữu ích cá nhân *(chọn 1)* | Ghi chú *(không bắt buộc)* |
|---:|---|---|---|---|---|
| 1 | **Công việc ưu tiên** | `W15` | Danh sách tác vụ cần xử lý ngay theo vai trò lãnh đạo khoa/trường. | `( ) 0   ( ) 1   ( ) 2` | |
| 2 | **Thông báo & Tin tức** | `W14` | Bảng tin thông báo chung từ nhà trường và khoa theo quyền vai trò. | `( ) 0   ( ) 1   ( ) 2` | |
| 3 | **Thống kê theo khoa/lớp** | `W04` | Chỉ số so sánh hiệu quả đào tạo, điểm GPA và sĩ số giữa các khoa và lớp chuyên ngành. | `( ) 0   ( ) 1   ( ) 2` | |
| 4 | **Tổng số sinh viên** | `W01` | Thống kê tổng số sinh viên toàn khoa theo khóa học và trạng thái học vụ (bình thường, cảnh báo, xuất sắc). | `( ) 0   ( ) 1   ( ) 2` | |
| 5 | **Tỷ lệ hoàn thành học phần** | `W02` | Tỷ lệ sinh viên hoàn thành đạt yêu cầu các học phần và điểm trung bình chung toàn khoa trong học kỳ. | `( ) 0   ( ) 1   ( ) 2` | |
| 6 | **Xu hướng kết quả học tập** | `W03` | Biểu đồ xu hướng kết quả học tập, điểm trung bình các học phần và biến động qua các học kỳ. | `( ) 0   ( ) 1   ( ) 2` | |

---

## CHECKLIST CẤU HÌNH KHI DỰNG GOOGLE FORM (NẾU DÙNG BẢN TRỰC TUYẾN)

- [ ] Tắt tùy chọn thu thập Email tự động (*Collect email addresses = Do not collect*).
- [ ] Tạo 2 biểu mẫu riêng (hoặc phân nhánh theo `RoleCode`: `LECTURER` / `STUDENT`) để người tham gia **chỉ thấy đúng 6–7 widget thuộc vai trò của mình**.
- [ ] Giữ **đúng thứ tự bảng chữ cái A → Z** như bảng trên; tắt *Shuffle question order* để đảm bảo tái lập giao thức (trừ khi ghi rõ seed).
- [ ] Các câu hỏi điểm `0 / 1 / 2` đều đặt **Required** (không để trống widget nào).
- [ ] Xuất kết quả Google Sheet sang CSV UTF-8 đúng cấu trúc cột của [secondary_user_widget_pilot_template_v1.0.0.csv](../../../data/ground_truth/secondary_user_widget_pilot_template_v1.0.0.csv) với `AnnotationSource = PARTICIPANT_POST_SESSION_2A`.
