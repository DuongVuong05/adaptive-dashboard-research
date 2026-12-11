# DEC-03 – ĐẶC TẢ BỘ 12 TÁC VỤ THỰC NGHIỆM (4/4/4) VÀ ĐÁP ÁN CHUẨN

**Dự án:** Adaptive Dashboard Research  
**Giai đoạn:** Phase 4.2B – Wave 2 Preparation (**STRICT READ-ONLY DESIGN – PENDING USER APPROVAL**)  
**Cơ sở đối chiếu:** `Ke_hoach_NCKH_Adaptive_Dashboard.md`, `DatabaseSeeder.cs`, `AcademicP2Seeder.cs`, `DashboardController.cs`, `WidgetRenderer.tsx`, `PHASE-3.7-ROLE-TASK-CATALOG.md`, và quyết định **DEC-03** của người dùng.

---

## 1. TỔNG QUAN THIẾT KẾ BỘ 12 TÁC VỤ (4/4/4)

Bộ 12 tác vụ được cân bằng chính xác **4 tác vụ / vai trò** (`LEADERSHIP`: 4, `LECTURER`: 4, `STUDENT`: 4), phủ trực tiếp 12 widget chuyên biệt theo vai trò (`W01–W04`, `W05–W08`, `W10–W13`), đồng thời bảo toàn quyền truy cập và tương tác đầy đủ của `W09` (Lịch giảng dạy) và 2 widget dùng chung `W14` (Thông báo), `W15` (Công việc ưu tiên).

### Bảng ánh xạ mã tác vụ hiện có → mã chuẩn hóa 4/4/4

| Vai trò | Mã cũ trong DB (hiện có) | Mã chuẩn đề xuất (4/4/4) | Widget mục tiêu | Trạng thái hiện tại |
|---|---|---|---|---|
| `LEADERSHIP` | `LEAD_T1` (`72000000-...-0011`) | **`LEA-T1`** *(hoặc giữ alias `LEAD_T1` tương thích ngược)* | `W01` – Tổng số sinh viên | Đã có bản ghi, thiếu `CorrectAnswer` |
| `LEADERSHIP` | *(chưa có)* | **`LEA-T2`** *(mới)* | `W02` – Tỷ lệ hoàn thành học phần | Cần bổ sung trong Batch D |
| `LEADERSHIP` | *(chưa có)* | **`LEA-T3`** *(mới)* | `W03` – Xu hướng kết quả học tập | Cần bổ sung trong Batch D |
| `LEADERSHIP` | `LEAD_T2` (`72000000-...-0012`) | **`LEA-T4`** *(hoặc giữ alias `LEAD_T2` tương thích ngược)* | `W04` – Thống kê theo khoa/lớp | Đã có bản ghi, `KTPMK23A` đang 0 SV |
| `LECTURER` | `T1` (`72000000-...-0001`) | **`T1`** *(giữ nguyên mã gốc)* | `W06` – Tỷ lệ nộp bài | Đã có, thiếu chênh lệch tỷ lệ nộp |
| `LECTURER` | `T2` (`72000000-...-0002`) | **`T2`** *(giữ nguyên mã gốc)* | `W07` – Phân bố điểm lớp | Đã có, thiếu `CorrectAnswer` |
| `LECTURER` | `T3` (`72000000-...-0003`) | **`T3`** *(giữ nguyên mã gốc)* | `W08` – Sinh viên có nguy cơ | Đã có, **đang 0 SV nguy cơ thật** |
| `LECTURER` | `T4` (`72000000-...-0004`) | **`T4`** *(giữ nguyên mã gốc)* | `W05` – Tiến độ bài tập | Đã có, hạn nộp đang trùng nhau |
| `STUDENT` | `STU_T1` (`72000000-...-0021`) | **`STU-T1`** *(hoặc giữ alias `STU_T1`)* | `W10` – Điểm học tập cá nhân | Đã có, đang có điểm đồng hạng |
| `STUDENT` | `STU_T2` (`72000000-...-0022`) | **`STU-T2`** *(hoặc giữ alias `STU_T2`)* | `W11` – Bài tập sắp đến hạn | Đã có, 100% đang `GRADED` |
| `STUDENT` | *(chưa có)* | **`STU-T3`** *(mới)* | `W12` – Tiến độ học tập cá nhân | Cần bổ sung trong Batch D |
| `STUDENT` | *(chưa có)* | **`STU-T4`** *(mới)* | `W13` – Lịch học | Cần bổ sung trong Batch D |

> **Lưu ý quan trọng về tương thích ngược:** Nếu giữ nguyên UUID cũ cho 4 tác vụ đổi mã (`LEAD_T1→LEA-T1`, `LEAD_T2→LEA-T4`, `STU_T1→STU-T1`, `STU_T2→STU-T2`), mọi bản ghi `ExperimentResults` lịch sử liên kết bằng `ExperimentTaskId` (UUID) được bảo toàn 100%.

---

## 2. ĐẶC TẢ CHI TIẾT 12 TÁC VỤ (14 THUỘC TÍNH BẮT BUỘC / TÁC VỤ)

> **Quy ước đáp án chuẩn (`CorrectAnswer`):** Giá trị mẫu trong ngoặc là kết quả chính xác tính trên **bộ dữ liệu chuẩn sau khi áp dụng thiết kế dữ liệu tổng hợp W08 & học vụ mở rộng** (`W08-SYNTHETIC-DATA-DESIGN.md`: 12 SV gồm 9 SV `CNTTK23M` trong đó 3 SV cảnh báo/nguy cơ + 3 SV `KTPMK23A`, tỷ lệ nộp bài phân hóa và hạn nộp duy nhất). Đồng thời, **Backend sử dụng cơ chế Hybrid Evaluator (`DYNAMIC_QUERY` + fallback `STATIC`)** truy vấn trực tiếp cùng LINQ/RBAC scope với widget mục tiêu tại thời điểm nộp bài, bảo đảm 100% chính xác ngay cả khi tạo tài khoản thí sinh mới hoặc cập nhật dữ liệu.

---

### NHÓM 1: VAI TRÒ `LEADERSHIP` (4 TÁC VỤ: `LEA-T1` → `LEA-T4`)

#### Task 1: `LEA-T1` — Quy mô sinh viên và số lượng sinh viên thuộc diện Cảnh báo học vụ (`W01`)
1. **Task ID:** `LEA-T1` (UUID giữ kế thừa: `72000000-0000-0000-0000-000000000011`)
2. **Role:** `LEADERSHIP`
3. **Mục tiêu người tham gia:** Xác định nhanh tổng quy mô sinh viên toàn khoa đang theo học trong học kỳ `2024-2` để nắm bức tranh đào tạo tổng thể.
4. **Nội dung hiển thị:** *"Quan sát Widget W01 (Tổng số sinh viên) để xác định chính xác tổng số sinh viên đang quản lý toàn khoa trong học kỳ 2024-2 (nhập số nguyên)."*
5. **Widget liên quan:** `W01` – Tổng số sinh viên (`WidgetRenderer.tsx:56`, `GET /api/dashboard/overview` → `kpis.totalStudents`)
6. **Dữ liệu cần sử dụng:** Bảng `Students` (`overview.kpis.totalStudents` — hiện có 6 SV, sau W08 synthetic data là **12 SV**).
7. **CorrectAnswer:** Động từ `overview.kpis.totalStudents` (giá trị chuẩn trên bộ benchmark: **`12`**).
8. **AnswerType:** `NUMERIC_EXACT` (số nguyên dương, dung sai `±0`).
9. **Quy tắc chuẩn hóa đáp án:** Trim khoảng trắng, bỏ hậu tố đơn vị (`"sinh viên"`, `"sv"`, `"em"`, dấu `,` / `.` ngăn cách hàng nghìn), parse sang số nguyên `int`.
10. **Quy tắc chấm điểm phía backend:** So khớp chính xác `parsedInt == expectedTotalStudents` (evaluator `LEAD_W01_TOTAL_STUDENTS`). Trả `IsSuccessful = true/false`, không tin `IsSuccessful` client gửi.
11. **Độ khó dự kiến:** `EASY` (`ExpectedDurationSeconds = 35`).
12. **Tiêu chí hoàn thành:** Thí sinh gửi `submittedAnswer` không rỗng hợp lệ, server lưu `ExperimentResult` với `IsCompleted = true` và khóa tác vụ (`409` nếu gửi lại).
13. **Condition hỗ trợ:** `D0`, `D1`, `D2` (`D2_OFF`, `D2_ON`).
14. **Rủi ro gây sai lệch kết quả:** (a) Nếu Admin import tài khoản thí sinh `STUDENT` trực tiếp vào bảng `Students` làm thay đổi `totalStudents` giữa các thí sinh → khắc phục bằng `DYNAMIC_QUERY` (luôn khớp đúng con số hiển thị trên W01 tại thời điểm làm bài) và tách cờ tài khoản thí sinh / cố định danh sách trước khi chạy Main Study; (b) Nguy cơ nhớ đáp án giữa các condition → xem Mục 3 về cơ chế chống học thuộc.

---

#### Task 2: `LEA-T2` — Xác định hạng điểm chữ phổ biến nhất toàn khoa (`W02`)
1. **Task ID:** `LEA-T2` (UUID mới: `72000000-0000-0000-0000-000000000013`)
2. **Role:** `LEADERSHIP`
3. **Mục tiêu người tham gia:** Phân tích phân bố hoàn thành học phần và kết quả xếp loại toàn khoa trên biểu đồ `W02` để nhận diện mức điểm phổ biến nhất của sinh viên.
4. **Nội dung hiển thị:** *"Khai thác Widget W02 (Tỷ lệ hoàn thành học phần) — kiểm tra biểu đồ phân bố điểm chữ hoặc tỷ lệ hoàn thành để xác định tỷ lệ đạt (Pass Rate, %) của toàn khoa trong học kỳ 2024-2."*
5. **Widget liên quan:** `W02` – Tỷ lệ hoàn thành học phần (`WidgetRenderer.tsx:174`, `BarChartWidget.tsx`, `GET /api/dashboard/overview` → `kpis.passRate` & `GET /api/dashboard/statistics` → `courseStatistics`, `letterDistribution`).
6. **Dữ liệu cần sử dụng:** Bảng `Enrollments` toàn khoa (`passRate = Math.Round(passed / graded * 100.0, 1)`). Trên dữ liệu benchmark sau W08 (3 SV nguy cơ có học phần điểm F không đạt), `passRate` khác 100% (ví dụ **75.0%** — rõ ràng, thực tế, không bị đoán bừa 100%).
7. **CorrectAnswer:** Động từ `overview.kpis.passRate` (giá trị chuẩn trên bộ benchmark sau W08: **`75.0`** %, xem bảng tính chi tiết tại `W08-SYNTHETIC-DATA-DESIGN.md`).
8. **AnswerType:** `NUMERIC_TOLERANCE` (số thực phần trăm, dung sai **`±0.5`** điểm phần trăm để chấp nhận làm tròn 0 hoặc 1 chữ số thập phân hiển thị trên UI).
9. **Quy tắc chuẩn hóa đáp án:** Trim, xóa ký tự `%`, đổi dấu `,` thành `.`, loại bỏ khoảng trắng, parse `double` (nếu thí sinh nhập dạng thập phân `0.75` khi đáp án > 1.0 → từ chối hoặc chuẩn hóa rõ theo hướng dẫn nhập `%`, ví dụ `75` hoặc `75.0`).
10. **Quy tắc chấm điểm phía backend:** `Math.Abs(parsedDouble - expectedPassRate) <= 0.5` (evaluator `LEAD_W02_PASS_RATE`).
11. **Độ khó dự kiến:** `MEDIUM` (`ExpectedDurationSeconds = 45`).
12. **Tiêu chí hoàn thành:** Nộp `submittedAnswer` hợp lệ; server chấm và khóa tác vụ (`IsCompleted = true`).
13. **Condition hỗ trợ:** `D0`, `D1`, `D2` (`D2_OFF`, `D2_ON`).
14. **Rủi ro gây sai lệch kết quả:** Nếu không có SV rớt môn (như dữ liệu seed cũ 100%), thí sinh dễ đoán đúng `100%` mà không cần tìm W02 → **phụ thuộc bắt buộc** vào dữ liệu synthetic W08 có điểm `< 4.0` (`IsPassed = false`).

---

#### Task 3: `LEA-T3` — Xác định học phần có điểm trung bình thấp nhất trên biểu đồ xu hướng (`W03`)
1. **Task ID:** `LEA-T3` (UUID mới: `72000000-0000-0000-0000-000000000014`)
2. **Role:** `LEADERSHIP`
3. **Mục tiêu người tham gia:** Đọc xu hướng chất lượng các học phần cốt lõi trên biểu đồ đường `W03` để phát hiện học phần cần can thiệp chuyên môn.
4. **Nội dung hiển thị:** *"Quan sát biểu đồ Widget W03 (Xu hướng kết quả học tập) để xác định mã học phần (trong các học phần đang giảng dạy có sinh viên theo học) có điểm trung bình hệ 10 thấp nhất."*
5. **Widget liên quan:** `W03` – Xu hướng kết quả học tập (`WidgetRenderer.tsx:178`, `LineChartWidget.tsx`, `GET /api/dashboard/statistics` → `courseStatistics`).
6. **Dữ liệu cần sử dụng:** Bảng `Courses` + `Enrollments` có `studentCount > 0` (`IT001..IT005`), trường `averageScore10`.
7. **CorrectAnswer:** Động từ `courseStatistics.Where(c => c.StudentCount > 0).OrderBy(c => c.AverageScore10).First().CourseCode` (giá trị chuẩn: **`IT003`** — Mạng máy tính).
8. **AnswerType:** `MULTIPLE_CHOICE` (danh sách lựa chọn từ các mã học phần có SV: `IT001`, `IT002`, `IT003`, `IT004`, `IT005` — hoặc `TEXT_NORMALIZED` chấp nhận cả mã `IT003` và tên `"Mạng máy tính"`). **Khuyến nghị dùng `MULTIPLE_CHOICE`** để loại bỏ sai chính tả tiếng Việt và đảm bảo tốc độ thao tác công bằng.
9. **Quy tắc chuẩn hóa đáp án:** Trim, `ToUpperInvariant()`, nếu dạng text thì bỏ dấu và tách mã học phần đầu dòng (ví dụ `"IT003 - Mạng máy tính"` → `"IT003"`).
10. **Quy tắc chấm điểm phía backend:** So khớp tập đáp án có `AverageScore10` bằng min (chấp nhận mọi mã nếu đồng hạng, nhưng dữ liệu benchmark thiết kế `IT003` thấp nhất **duy nhất** cách biệt ≥ 0.25 điểm). Evaluator: `LEAD_W03_LOWEST_AVG_COURSE`.
11. **Độ khó dự kiến:** `MEDIUM` (`ExpectedDurationSeconds = 50`).
12. **Tiêu chí hoàn thành:** Chọn 1 mã học phần và nộp; server chấm và khóa tác vụ.
13. **Condition hỗ trợ:** `D0`, `D1`, `D2` (`D2_OFF`, `D2_ON`).
14. **Rủi ro gây sai lệch kết quả:** Lưu ý loại trừ học phần rỗng `SE001` (0 SV, `averageScore10 = 0.0`) khỏi ứng viên thấp nhất — câu hỏi ghi rõ *"học phần có sinh viên theo học"* và `LineChartWidget` chỉ vẽ `courseStatistics` (vốn chỉ gồm các môn có enrollment `IT001..IT005`).

---

#### Task 4: `LEA-T4` — So sánh GPA trung bình giữa các lớp chuyên ngành (`W04`)
1. **Task ID:** `LEA-T4` (UUID giữ kế thừa `LEAD_T2`: `72000000-0000-0000-0000-000000000012`)
2. **Role:** `LEADERSHIP`
3. **Mục tiêu người tham gia:** Khai thác bảng/biểu đồ thống kê theo lớp `W04` để so sánh hiệu quả học tập giữa các lớp chuyên ngành.
4. **Nội dung hiển thị:** *"Khai thác Widget W04 (Thống kê theo khoa/lớp) để xác định mã lớp có điểm trung bình tích lũy (GPA hệ 4.0) cao hơn giữa các lớp đang hoạt động."*
5. **Widget liên quan:** `W04` – Thống kê theo khoa/lớp (`WidgetRenderer.tsx:182`, `DonutChartWidget.tsx`, `GET /api/dashboard/overview` → `classSummaries`).
6. **Dữ liệu cần sử dụng:** Bảng `AcademicClasses` + `Students`: `CNTTK23M` (9 SV gồm 3 SV cảnh báo → GPA4 ≈ **2.58**) vs `KTPMK23A` (3 SV tổng hợp ổn định → GPA4 ≈ **3.22**). *(Giải quyết triệt để lỗi `KTPMK23A = 0 SV` hiện tại!)*
7. **CorrectAnswer:** Động từ `classSummaries.Where(c => c.StudentCount > 0).OrderByDescending(c => c.AverageGpa4).First().ClassCode` (giá trị chuẩn sau bổ sung SV cho `KTPMK23A`: **`KTPMK23A`**).
8. **AnswerType:** `MULTIPLE_CHOICE` (`CNTTK23M`, `KTPMK23A` — kèm chuẩn hóa `TEXT_NORMALIZED` bỏ khoảng trắng `"KTPM K23A"` → `"KTPMK23A"`).
9. **Quy tắc chuẩn hóa đáp án:** Trim, `ToUpperInvariant()`, bỏ khoảng trắng và dấu gạch ngang (`"KTPM K23A"` / `"KTPM-K23A"` → `"KTPMK23A"`).
10. **Quy tắc chấm điểm phía backend:** So khớp với mã lớp có `AverageGpa4` cao nhất (evaluator `LEAD_W04_HIGHEST_GPA_CLASS`).
11. **Độ khó dự kiến:** `MEDIUM` (`ExpectedDurationSeconds = 45`).
12. **Tiêu chí hoàn thành:** Nộp mã lớp và server khóa tác vụ (`IsCompleted = true`).
13. **Condition hỗ trợ:** `D0`, `D1`, `D2` (`D2_OFF`, `D2_ON`).
14. **Rủi ro gây sai lệch kết quả:** Trước Wave 2, `KTPMK23A` có `0 SV`, khiến thí sinh dễ đoán `CNTTK23M` do thấy mỗi lớp đó có dữ liệu → **phụ thuộc bắt buộc** vào seed 3 SV tổng hợp cho `KTPMK23A` (`W08-SYNTHETIC-DATA-DESIGN.md`).

---

### NHÓM 2: VAI TRÒ `LECTURER` (4 TÁC VỤ GỐC: `T1` → `T4` + BẢO TOÀN `W09`)

#### Task 5: `T1` — Xác định học phần có tỷ lệ nộp/chấm bài thấp nhất (`W06`)
1. **Task ID:** `T1` (UUID gốc: `72000000-0000-0000-0000-000000000001`)
2. **Role:** `LECTURER`
3. **Mục tiêu người tham gia:** Giảng viên theo dõi tỷ lệ nộp và hoàn thành bài tập trên `W06` để nhận diện học phần đang có sinh viên nộp thiếu/chậm nhiều nhất.
4. **Nội dung hiển thị:** *"Khai thác Widget W06 (Tỷ lệ nộp bài) để xác định mã học phần (có sinh viên đăng ký) có tỷ lệ nộp/chấm bài thấp nhất trong đợt hiện tại."*
5. **Widget liên quan:** `W06` – Tỷ lệ nộp bài (`WidgetRenderer.tsx:294`, `LineChartWidget.tsx` mode=`LECTURER`, `GET /api/dashboard/overview` → `courseSummaries`).
6. **Dữ liệu cần sử dụng:** Bảng `Courses` + `Assignments` + `Grades` thuộc phạm vi giảng viên (`studentCount > 0`), trường `gradedRate` / tỷ lệ đã nộp (`Status IN ('SUBMITTED', 'GRADED')`). Sau khi áp dụng dữ liệu tổng hợp (`W08-SYNTHETIC-DATA-DESIGN.md`), tỷ lệ nộp phân hóa rõ ràng giữa các môn (ví dụ `IT004` thấp nhất ở mức **66.7%** do có bài tập chưa nộp/nộp muộn của nhóm SV nguy cơ, trong khi `IT001` **88.9%**, `IT002` **94.4%**).
7. **CorrectAnswer:** Động từ `courseSummaries.Where(c => c.StudentCount > 0).OrderBy(c => c.GradedRate).First().CourseCode` (giá trị chuẩn trên bộ benchmark: **`IT004`** cho phạm vi giảng viên phụ trách `IT001, IT002, IT004`, hoặc tính động theo đúng danh sách môn của tài khoản giảng viên đăng nhập).
8. **AnswerType:** `MULTIPLE_CHOICE` (các mã học phần có sinh viên trong phạm vi giảng viên: `IT001`, `IT002`, `IT003`, `IT004`, `IT005`).
9. **Quy tắc chuẩn hóa đáp án:** Trim, `ToUpperInvariant()`, trích mã học phần nếu kèm tên môn.
10. **Quy tắc chấm điểm phía backend:** So khớp với tập mã học phần có tỷ lệ nộp/chấm thấp nhất trong scope của giảng viên (evaluator `LEC_W06_LOWEST_SUBMISSION_COURSE`).
11. **Độ khó dự kiến:** `EASY` (`ExpectedDurationSeconds = 45`).
12. **Tiêu chí hoàn thành:** Nộp đáp án hợp lệ; server chấm và khóa `IsCompleted = true`.
13. **Condition hỗ trợ:** `D0`, `D1`, `D2` (`D2_OFF`, `D2_ON`).
14. **Rủi ro gây sai lệch kết quả:** (a) Hiện tại mọi môn `IT001..IT005` đều `100%` còn `SE001` là `0%` (0 SV) → cần seed trạng thái `PENDING`/`LATE` khác biệt giữa các môn và loại trừ môn `0 SV`; (b) **Phải cấp quyền/gán lớp & học phần cho tài khoản giảng viên thí sinh** để tránh `403 Forbidden` (xem `W08-SYNTHETIC-DATA-DESIGN.md`).

---

#### Task 6: `T2` — Tìm học phần có điểm trung bình thấp nhất (`W07`)
1. **Task ID:** `T2` (UUID gốc: `72000000-0000-0000-0000-000000000002`)
2. **Role:** `LECTURER`
3. **Mục tiêu người tham gia:** Phân tích phân bố điểm lớp trên `W07` để xác định học phần có điểm trung bình thấp nhất cần tăng cường phụ đạo.
4. **Nội dung hiển thị:** *"Khai thác Widget W07 (Phân bố điểm lớp) để xác định mã học phần có điểm trung bình hệ 10 thấp nhất trong phạm vi lớp phụ trách."*
5. **Widget liên quan:** `W07` – Phân bố điểm lớp (`WidgetRenderer.tsx:337`, `GET /api/dashboard/statistics` → `courseStatistics`).
6. **Dữ liệu cần sử dụng:** `Enrollments` trong phạm vi lớp/học phần giảng viên (`courseStatistics.averageScore10`).
7. **CorrectAnswer:** Động từ `courseStatistics.Where(c => c.StudentCount > 0).OrderBy(c => c.AverageScore10).First().CourseCode` (giá trị chuẩn: **`IT003`** — Mạng máy tính, duy nhất thấp nhất trong 5 môn).
8. **AnswerType:** `MULTIPLE_CHOICE` (`IT001`, `IT002`, `IT003`, `IT004`, `IT005`).
9. **Quy tắc chuẩn hóa đáp án:** Trim, `ToUpperInvariant()`, trích mã học phần.
10. **Quy tắc chấm điểm phía backend:** So khớp với học phần có `AverageScore10` thấp nhất trong `courseStatistics` thuộc scope của giảng viên (evaluator `LEC_W07_LOWEST_SCORE_COURSE`).
11. **Độ khó dự kiến:** `MEDIUM` (`ExpectedDurationSeconds = 60`).
12. **Tiêu chí hoàn thành:** Nộp đáp án hợp lệ; server chấm và khóa tác vụ.
13. **Condition hỗ trợ:** `D0`, `D1`, `D2` (`D2_OFF`, `D2_ON`).
14. **Rủi ro gây sai lệch kết quả:** Khác biệt giữa giảng viên làm cố vấn lớp `CNTTK23M` (thấy cả 5 môn) và giảng viên chỉ dạy 2 môn → `DYNAMIC_QUERY` tự tính đúng trên chính những môn hiển thị trong `W07` của giảng viên đó.

---

#### Task 7: `T3` — Thống kê số sinh viên có nguy cơ học vụ (`W08`)
1. **Task ID:** `T3` (UUID gốc: `72000000-0000-0000-0000-000000000003`)
2. **Role:** `LECTURER`
3. **Mục tiêu người tham gia:** Kiểm tra danh sách cảnh báo trên `W08` để xác định chính xác số sinh viên thuộc diện **nguy cơ cao (Cảnh báo học vụ)** cần liên hệ hỗ trợ ngay.
4. **Nội dung hiển thị:** *"Khai thác Widget W08 (Sinh viên có nguy cơ) để thống kê chính xác số sinh viên thuộc diện cảnh báo nguy cơ cao (vắng > 20% và/hoặc điểm học phần < 4.0 / GPA < 2.0) trong lớp phụ trách (nhập số nguyên)."*
5. **Widget liên quan:** `W08` – Sinh viên có nguy cơ (`WidgetRenderer.tsx:399`, `GET /api/dashboard/overview` → `followUpStudents` & `kpis.warningCount`).
6. **Dữ liệu cần sử dụng:** Bảng `Students` + `Enrollments` + `Grades` (xem tiêu chí định lượng chuẩn hóa tại `W08-SYNTHETIC-DATA-DESIGN.md`). Sau khi bổ sung 3 SV nguy cơ tổng hợp vào `CNTTK23M` (`SYN_RISK_01`, `SYN_RISK_02`, `SYN_RISK_03` đều có `AttendanceRate < 80%`, có điểm `< 4.0` và `GPA4 < 2.00`, `AcademicStatus = WARNING`), số lượng SV cảnh báo nguy cơ cao là **3** (và phân tách rõ nhãn `Cảnh báo học vụ` khỏi nhóm chỉ `Cần theo dõi` trên W08).
7. **CorrectAnswer:** Động từ số sinh viên thỏa điều kiện `isHighRisk / AcademicStatus == 'WARNING'` trong danh sách W08 của giảng viên (giá trị chuẩn trên bộ benchmark: **`3`**).
8. **AnswerType:** `NUMERIC_EXACT` (số nguyên không âm, dung sai `±0`).
9. **Quy tắc chuẩn hóa đáp án:** Trim, bỏ hậu tố `"sinh viên"`, `"sv"`, `"người"`, parse sang `int`.
10. **Quy tắc chấm điểm phía backend:** `parsedInt == expectedAtRiskCount` (evaluator `LEC_W08_AT_RISK_COUNT`).
11. **Độ khó dự kiến:** `EASY` (`ExpectedDurationSeconds = 40`).
12. **Tiêu chí hoàn thành:** Nộp số nguyên; server đối chiếu và khóa tác vụ.
13. **Condition hỗ trợ:** `D0`, `D1`, `D2` (`D2_OFF`, `D2_ON`).
14. **Rủi ro gây sai lệch kết quả:** Hiện tại W08 gom chung 2 sinh viên `NORMAL` (`GPA10 < 7.0`, điểm 5.5–6.0) vào `followUpStudents` khiến thí sinh dễ nhầm giữa *"tổng số dòng trong W08"* (5 dòng: 3 WARNING + 2 theo dõi) với *"số SV cảnh báo nguy cơ cao"* (3 SV) → **`W08-SYNTHETIC-DATA-DESIGN.md` đề xuất chuẩn hóa rõ tiêu chí và badge trên W08** (hiển thị tách bạch số lượng `Cảnh báo nguy cơ cao` vs `Cần củng cố` hoặc chỉ lọc đúng tiêu chí nguy cơ theo quy ước chốt).

---

#### Task 8: `T4` — Xác định bài tập đến hạn gần nhất chưa hoàn tất chấm/nộp (`W05`)
1. **Task ID:** `T4` (UUID gốc: `72000000-0000-0000-0000-000000000004`)
2. **Role:** `LECTURER`
3. **Mục tiêu người tham gia:** Kiểm tra tiến độ bài tập trên `W05` để ưu tiên đôn đốc bài tập sắp đến hạn gần nhất còn sinh viên chưa hoàn thành.
4. **Nội dung hiển thị:** *"Khai thác Widget W05 (Tiến độ bài tập) để xác định mã học phần có bài tập chưa hoàn tất (còn bài chưa chấm/chưa nộp) có hạn nộp gần nhất."*
5. **Widget liên quan:** `W05` – Tiến độ bài tập (`WidgetRenderer.tsx:223`, `GET /api/dashboard/assignments` → `items`).
6. **Dữ liệu cần sử dụng:** Bảng `Assignments` + `Grades` trong scope giảng viên, có `pendingCount > 0` (hoặc `completionPercent < 100`), sắp xếp theo `DueDate ASC`. Sau khi chuẩn hóa `DueDate` tách biệt duy nhất (không trùng ngày), bài tập chưa hoàn tất gần nhất là **`[IT004] Bài tập lớn / Đồ án học phần`** (hạn nộp sớm nhất duy nhất trong nhóm chưa hoàn tất).
7. **CorrectAnswer:** Động từ bài tập đầu tiên theo `DueDate ASC` có `pendingCount > 0` (mã học phần: **`IT004`** hoặc mã bài tập chuẩn hóa).
8. **AnswerType:** `MULTIPLE_CHOICE` (danh sách các bài tập/mã học phần hiển thị trong W05).
9. **Quy tắc chuẩn hóa đáp án:** Trim, `ToUpperInvariant()`, trích mã học phần `[IT004]` → `IT004`.
10. **Quy tắc chấm điểm phía backend:** So khớp với `CourseCode` (hoặc `AssignmentId`) của bài tập chưa hoàn tất có `DueDate` sớm nhất (evaluator `LEC_W05_NEAREST_PENDING_ASSIGNMENT`).
11. **Độ khó dự kiến:** `EASY` (`ExpectedDurationSeconds = 30`).
12. **Tiêu chí hoàn thành:** Chọn đáp án và nộp; server chấm và khóa tác vụ.
13. **Condition hỗ trợ:** `D0`, `D1`, `D2` (`D2_OFF`, `D2_ON`).
14. **Rủi ro gây sai lệch kết quả:** Hiện tại 10 bài tập có 5 cặp trùng `DueDate` và `0` bài pending → **bắt buộc** seed `DueDate` khác nhau (không trùng ngày) và có ít nhất 2 bài tập còn trạng thái `PENDING`/`SUBMITTED` chưa chấm.

*(Ghi chú bảo toàn `W09`: Widget `W09 – Lịch giảng dạy` giữ nguyên hiển thị, quyền RBAC `IsMandatory=true`, dữ liệu 6 ca dạy `T2–T6` và log tương tác đầy đủ trong cả `D0/D1/D2`.)*

---

### NHÓM 3: VAI TRÒ `STUDENT` (4 TÁC VỤ: `STU-T1` → `STU-T4`)

#### Task 9: `STU-T1` — Tra cứu học phần có điểm tổng kết cao nhất của bản thân (`W10`)
1. **Task ID:** `STU-T1` (UUID giữ kế thừa `STU_T1`: `72000000-0000-0000-0000-000000000021`)
2. **Role:** `STUDENT`
3. **Mục tiêu người tham gia:** Xem bảng điểm cá nhân trên `W10` để xác định môn học bản thân đạt điểm tổng kết hệ 10 cao nhất trong học kỳ `2024-2`.
4. **Nội dung hiển thị:** *"Quan sát Widget W10 (Điểm học tập cá nhân) để xác định mã học phần có điểm tổng kết hệ 10 cao nhất của bạn trong học kỳ 2024-2."*
5. **Widget liên quan:** `W10` – Điểm học tập cá nhân (`WidgetRenderer.tsx:568`, `GET /api/dashboard/overview` → `studentProfile.courses`).
6. **Dữ liệu cần sử dụng:** `Enrollments` của chính sinh viên đăng nhập (`Student.UserId == userId`), trường `TotalScore`. Bộ dữ liệu profile chuẩn cấp phát cho tài khoản thí sinh `STUDENT` được thiết kế có **điểm 5 môn phân biệt hoàn toàn** (không đồng hạng, ví dụ `IT004 = 9.2`, `IT001 = 8.4`, `IT002 = 7.8`, `IT005 = 7.2`, `IT003 = 6.5`).
7. **CorrectAnswer:** Động từ `myEnrollments.OrderByDescending(e => e.TotalScore).First().CourseCode` (mẫu chuẩn profile thí sinh: **`IT004`**; đồng thời evaluator chấp nhận bất kỳ môn nào đạt `maxScore` nếu tài khoản có điểm đồng hạng).
8. **AnswerType:** `MULTIPLE_CHOICE` (`IT001`, `IT002`, `IT003`, `IT004`, `IT005`).
9. **Quy tắc chuẩn hóa đáp án:** Trim, `ToUpperInvariant()`, trích mã học phần.
10. **Quy tắc chấm điểm phía backend:** Kiểm tra `normalizedAnswer` thuộc tập `myEnrollments.Where(e => Math.Abs(e.TotalScore - maxScore) < 0.001).Select(e => e.CourseCode)` (evaluator `STU_W10_HIGHEST_SCORE_COURSE`).
11. **Độ khó dự kiến:** `EASY` (`ExpectedDurationSeconds = 35`).
12. **Tiêu chí hoàn thành:** Chọn mã môn và nộp; server chấm và khóa tác vụ.
13. **Condition hỗ trợ:** `D0`, `D1`, `D2` (`D2_OFF`, `D2_ON`).
14. **Rủi ro gây sai lệch kết quả:** Tài khoản thí sinh `STUDENT` tạo mới qua Admin chưa có `Enrollments` sẽ thấy W10 trống → **cần cơ chế cấp phát/gán bộ điểm học vụ mẫu chuẩn cho mỗi tài khoản thí sinh `STUDENT`** trước Pilot/Main.

---

#### Task 10: `STU-T2` — Kiểm tra bài tập cần ưu tiên nộp sớm nhất (`W11`)
1. **Task ID:** `STU-T2` (UUID giữ kế thừa `STU_T2`: `72000000-0000-0000-0000-000000000022`)
2. **Role:** `STUDENT`
3. **Mục tiêu người tham gia:** Tra cứu danh sách bài tập trên `W11` để nhận diện bài tập **chưa nộp (`PENDING`)** có hạn nộp gần nhất cần hoàn thành trước.
4. **Nội dung hiển thị:** *"Quan sát Widget W11 (Bài tập sắp đến hạn) để xác định mã học phần có bài tập chưa nộp (trạng thái Chưa nộp / Pending) với hạn nộp gần nhất."*
5. **Widget liên quan:** `W11` – Bài tập sắp đến hạn (`WidgetRenderer.tsx:695`, `GET /api/dashboard/assignments` → `items`).
6. **Dữ liệu cần sử dụng:** `Assignments` + `Grades` của chính sinh viên đăng nhập, lọc bài có `myStatus == "PENDING"` (hoặc `myStatus != "GRADED"`), sắp xếp `DueDate ASC`. Profile chuẩn cho thí sinh `STUDENT` có 2 bài `PENDING` với hạn nộp khác nhau rõ rệt (ví dụ `IT004` sớm nhất, `IT005` muộn hơn 4 ngày).
7. **CorrectAnswer:** Động từ bài tập `PENDING` có `DueDate` sớm nhất của sinh viên (mẫu chuẩn: **`IT004`**).
8. **AnswerType:** `MULTIPLE_CHOICE` (`IT001`, `IT002`, `IT003`, `IT004`, `IT005`).
9. **Quy tắc chuẩn hóa đáp án:** Trim, `ToUpperInvariant()`, trích mã học phần.
10. **Quy tắc chấm điểm phía backend:** So khớp với `CourseCode` của bài tập chưa nộp có `DueDate` sớm nhất thuộc `userId` (evaluator `STU_W11_NEAREST_PENDING_ASSIGNMENT`).
11. **Độ khó dự kiến:** `EASY` (`ExpectedDurationSeconds = 40`).
12. **Tiêu chí hoàn thành:** Nộp đáp án; server đối chiếu và khóa tác vụ.
13. **Condition hỗ trợ:** `D0`, `D1`, `D2` (`D2_OFF`, `D2_ON`).
14. **Rủi ro gây sai lệch kết quả:** Hiện tại toàn bộ 60 bản ghi `Grades` đều là `GRADED` và hạn nộp trùng ngày → phải cập nhật trạng thái `PENDING` + `DueDate` tách biệt cho profile thí sinh.

---

#### Task 11: `STU-T3` — Kiểm tra điểm GPA tích lũy và tiến độ tín chỉ cá nhân (`W12`)
1. **Task ID:** `STU-T3` (UUID mới: `72000000-0000-0000-0000-000000000023`)
2. **Role:** `STUDENT`
3. **Mục tiêu người tham gia:** Theo dõi tiến độ tích lũy tín chỉ và điểm GPA cá nhân trên `W12` để đánh giá tình trạng học tập học kỳ.
4. **Nội dung hiển thị:** *"Quan sát Widget W12 (Tiến độ học tập cá nhân) để xác định điểm trung bình tích lũy hệ 4.0 (GPA 4.0) hiện tại của bạn (nhập số thập phân, ví dụ 3.20)."*
5. **Widget liên quan:** `W12` – Tiến độ học tập cá nhân (`WidgetRenderer.tsx:740`, `GET /api/dashboard/overview` → `studentProfile.currentGpa`).
6. **Dữ liệu cần sử dụng:** Bảng `Students` (`CurrentGpa`) của chính sinh viên đăng nhập (`Student.UserId == userId`).
7. **CorrectAnswer:** Động từ `student.CurrentGpa` làm tròn 2 chữ số thập phân (mẫu chuẩn profile thí sinh: ví dụ **`3.14`** hoặc **`3.22`** tùy profile).
8. **AnswerType:** `NUMERIC_TOLERANCE` (số thực hệ 4.0, dung sai **`±0.05`** để chịu sai số làm tròn 1 chữ số thập phân nếu người dùng nhập `3.1` thay vì `3.14`).
9. **Quy tắc chuẩn hóa đáp án:** Trim, đổi `,` thành `.`, bỏ hậu tố `"/4.0"`, `"/4"`, `"điểm"`, parse `double`.
10. **Quy tắc chấm điểm phía backend:** `Math.Abs(parsedDouble - expectedGpa4) <= 0.05` (evaluator `STU_W12_CURRENT_GPA4`).
11. **Độ khó dự kiến:** `EASY` (`ExpectedDurationSeconds = 35`).
12. **Tiêu chí hoàn thành:** Nhập số thập phân hợp lệ (`0.0..4.0`) và nộp; server chấm và khóa tác vụ.
13. **Condition hỗ trợ:** `D0`, `D1`, `D2` (`D2_OFF`, `D2_ON`).
14. **Rủi ro gây sai lệch kết quả:** (a) Metadata W12 đã được chuẩn hóa ở Phase 3.8D (`Tiến độ học tập cá nhân`) nên không còn nhầm với lịch học; (b) Người dùng có thể nhầm nhập GPA hệ 10 thay vì hệ 4 → câu hỏi ghi rõ *"hệ 4.0 (ví dụ 3.20)"* và UI gợi ý placeholder `0.00 – 4.00`.

---

#### Task 12: `STU-T4` — Tra cứu phòng học/ca học của học phần trên lịch học tuần (`W13`)
1. **Task ID:** `STU-T4` (UUID mới: `72000000-0000-0000-0000-000000000024`)
2. **Role:** `STUDENT`
3. **Mục tiêu người tham gia:** Tra cứu thời khóa biểu tuần trên `W13` để xác định đúng phòng học/phòng thực hành cần đến cho môn học cụ thể.
4. **Nội dung hiển thị:** *"Quan sát Widget W13 (Lịch học) để xác định phòng học của học phần Phát triển ứng dụng Web (IT004) trong tuần học kỳ 2024-2."*
5. **Widget liên quan:** `W13` – Lịch học (`WidgetRenderer.tsx:457`, `GET /api/dashboard/overview` → `schedules`).
6. **Dữ liệu cần sử dụng:** Bảng `TeachingSchedules` theo `AcademicClassId` của sinh viên (lớp `CNTTK23M` có 6 ca học `T2–T6`; `IT004` học `T4 Chiều 13:30–17:00` tại **`Lab B104`**).
7. **CorrectAnswer:** Động từ `TeachingSchedules.First(s => s.AcademicClassId == myClassId && s.Course.CourseCode == "IT004").RoomName` (giá trị chuẩn: **`Lab B104`**).
8. **AnswerType:** `TEXT_NORMALIZED` (hoặc `MULTIPLE_CHOICE` gồm 4 phòng thật trong lịch `CNTTK23M`: `Phòng A201`, `Phòng A302`, `Lab B102`, `Lab B104`). **Khuyến nghị dùng `TEXT_NORMALIZED` hoặc `MULTIPLE_CHOICE`**; nếu dùng `TEXT_NORMALIZED`, chấp nhận `"Lab B104"`, `"B104"`, `"Phòng Lab B104"`.
9. **Quy tắc chuẩn hóa đáp án:** Trim, `ToUpperInvariant()`, bỏ dấu tiếng Việt, bỏ tiền tố `"PHONG"`, `"LAB"`, khoảng trắng thừa → trích mã phòng chuẩn `"B104"` (so khớp với mã phòng trích từ `RoomName`).
10. **Quy tắc chấm điểm phía backend:** `NormalizeRoomCode(submittedAnswer) == NormalizeRoomCode(expectedRoomName)` (evaluator `STU_W13_COURSE_ROOM`).
11. **Độ khó dự kiến:** `EASY` (`ExpectedDurationSeconds = 35`).
12. **Tiêu chí hoàn thành:** Nộp tên/mã phòng; server đối chiếu và khóa tác vụ.
13. **Condition hỗ trợ:** `D0`, `D1`, `D2` (`D2_OFF`, `D2_ON`).
14. **Rủi ro gây sai lệch kết quả:** Mọi sinh viên thuộc lớp `CNTTK23M` đều thấy cùng 6 ca học giống hệt nhau; nếu sinh viên thuộc lớp `KTPMK23A` thì cần seed lịch học cho `KTPMK23A` tương ứng (xem `W08-SYNTHETIC-DATA-DESIGN.md`).

---

## 3. KIỂM TRA TÍNH TƯƠNG ĐƯƠNG GIỮA CÁC CONDITION (`D0`, `D1`, `D2_OFF`, `D2_ON`) VÀ GIẢM HIỆU ỨNG GHI NHỚ (DEC-03 & DEC-05)

### 3.1 Thực trạng và Rủi ro Ghi nhớ (Memorization Effect)
- Nếu dùng y hệt 1 bộ 4 câu hỏi và 1 bộ đáp án cho cả `D0`, `D1`, `D2_OFF`, `D2_ON`, người tham gia sẽ **nhớ đáp án** sau điều kiện thứ 1 và trả lời cực nhanh ở điều kiện thứ 2–4 mà không cần tương tác thật với Dashboard — làm sai lệch cả `TaskCompletionTime` lẫn `ClickCount` và phá vỡ **DEC-05** (*"sử dụng task tương đương để giảm hiệu ứng ghi nhớ"*).

### 3.2 Đề xuất 2 phương án chống ghi nhớ cho người dùng chốt trước Batch D

| Phương án | Cơ chế triển khai | Số lượng câu hỏi phải làm / phiên | Ưu điểm | Nhược điểm |
|---|---|---|---|---|
| **Phương án M1 (Khuyến nghị mạnh): Biến thể tham số tương đương theo Condition (`Equivalent Parameterized Forms`)** | Giữ đúng 12 tác vụ gốc (`4/4/4`, mỗi vai trò 4 widget mục tiêu), nhưng mỗi tác vụ có **biến thể câu hỏi tương đương về độ khó & thao tác** giữa các condition (ví dụ `STU-T4` trên `W13`: Condition 1 hỏi phòng `IT004`→`Lab B104`, Condition 2 hỏi phòng `IT003`→`Phòng A302`, Condition 3 hỏi phòng `IT002 Thực hành`→`Lab B102`, Condition 4 hỏi phòng `IT001`→`Phòng A201`; `STU-T1` trên `W10`: môn cao nhất / môn thấp nhất / điểm môn `IT002` / điểm môn `IT005`; `LEA-T3` trên `W03`: môn TB thấp nhất / môn TB cao nhất / điểm TB `IT001` / điểm TB `IT004`). | 4 task × 4 condition = 16 lượt (hoặc tách cặp 2+2 cho `D2_OFF`/`D2_ON` = **12 lượt**!) | Loại bỏ triệt để hiệu ứng nhớ thuộc lòng; giữ **cùng widget mục tiêu, cùng cấu trúc thao tác, cùng độ khó**; đáp ứng chặt yêu cầu DEC-05. | Cần thêm bảng/cột JSON biến thể câu hỏi (`ConditionVariantsJson`) trong `ExperimentTasks` và mở rộng evaluator thêm vài nhánh truy vấn tương đương. |
| **Phương án M2 (Tối giản cho D2-OFF/D2-ON): Chia đôi cặp tương đương 2+2 giữa `D2_OFF` và `D2_ON`** | Giữ 4 task cố định ở `D0` và `D1`; trong `D2`, chia 4 task thành **2 cặp tương đương** (ví dụ `LEADERSHIP`: `{LEA-T1, LEA-T2}` cho biến thể D2 đầu và `{LEA-T3, LEA-T4}` cho biến thể D2 sau, cân bằng đối xứng giữa các thí sinh). | 4 (`D0`) + 4 (`D1`) + 2 (`D2_OFF`) + 2 (`D2_ON`) = **12 lượt** | Không cần viết thêm biến thể câu hỏi mới; giảm mỏi mệt cho thí sinh; không lặp câu hỏi giữa `D2_OFF` và `D2_ON`. | Vẫn còn hiệu ứng nhớ giữa `D0` ↔ `D1` ↔ `D2` nếu cùng đáp án; mỗi biến thể D2 chỉ đo trên 2 task thay vì 4 task. |

> **Khuyến nghị tổng hợp:** Áp dụng **Phương án M1** (hoặc kết hợp **M1 cho `D2_OFF` vs `D2_ON` + đổi tham số câu hỏi giữa `D0`/`D1`/`D2_OFF`/`D2_ON`**) — vừa giữ trọn 4 task/condition trên đúng 4 widget của từng vai trò, vừa loại bỏ hiệu ứng nhớ đáp án mà không cần thêm widget hay bảng dữ liệu phức tạp. **(Đưa vào mục Quyết định cần phê duyệt trong `WAVE2-READINESS-REPORT.md`.)**

---

## 4. BẢNG TỔNG HỢP 12 TÁC VỤ & PHÂN BỔ ĐỘ KHÓ

| Vai trò | Task ID | Widget | AnswerType đề xuất | Evaluator Backend | Độ khó | Thời gian chuẩn (s) |
|---|---|---|---|---|---|---:|
| `LEADERSHIP` | `LEA-T1` | `W01` | `NUMERIC_EXACT` | `LEAD_W01_TOTAL_STUDENTS` | `EASY` | 35 |
| `LEADERSHIP` | `LEA-T2` | `W02` | `NUMERIC_TOLERANCE` (`±0.5%`) | `LEAD_W02_PASS_RATE` | `MEDIUM` | 45 |
| `LEADERSHIP` | `LEA-T3` | `W03` | `MULTIPLE_CHOICE` | `LEAD_W03_LOWEST_AVG_COURSE` | `MEDIUM` | 50 |
| `LEADERSHIP` | `LEA-T4` | `W04` | `MULTIPLE_CHOICE` | `LEAD_W04_HIGHEST_GPA_CLASS` | `MEDIUM` | 45 |
| `LECTURER` | `T1` | `W06` | `MULTIPLE_CHOICE` | `LEC_W06_LOWEST_SUBMISSION_COURSE` | `EASY` | 45 |
| `LECTURER` | `T2` | `W07` | `MULTIPLE_CHOICE` | `LEC_W07_LOWEST_SCORE_COURSE` | `MEDIUM` | 60 |
| `LECTURER` | `T3` | `W08` | `NUMERIC_EXACT` | `LEC_W08_AT_RISK_COUNT` | `EASY` | 40 |
| `LECTURER` | `T4` | `W05` | `MULTIPLE_CHOICE` | `LEC_W05_NEAREST_PENDING_ASSIGNMENT` | `EASY` | 30 |
| `STUDENT` | `STU-T1` | `W10` | `MULTIPLE_CHOICE` | `STU_W10_HIGHEST_SCORE_COURSE` | `EASY` | 35 |
| `STUDENT` | `STU-T2` | `W11` | `MULTIPLE_CHOICE` | `STU_W11_NEAREST_PENDING_ASSIGNMENT` | `EASY` | 40 |
| `STUDENT` | `STU-T3` | `W12` | `NUMERIC_TOLERANCE` (`±0.05`) | `STU_W12_CURRENT_GPA4` | `EASY` | 35 |
| `STUDENT` | `STU-T4` | `W13` | `TEXT_NORMALIZED` (hoặc `MULTIPLE_CHOICE`) | `STU_W13_COURSE_ROOM` | `EASY` | 35 |
