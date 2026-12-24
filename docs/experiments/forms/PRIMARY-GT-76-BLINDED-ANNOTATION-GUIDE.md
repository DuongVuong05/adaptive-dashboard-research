# HƯỚNG DẪN CHẤM MÙ PRIMARY GROUND TRUTH 76 CẶP (`QD-1` — `PA-3 v1.1`)

- **Dự án:** AdaptiveDashboardResearch
- **Phiên bản Rubric:** `PA3-v1.1-rubric-0-1-2`
- **Trạng thái phê duyệt phương pháp luận:** **`APPROVED BY GVHD (2026-12-23)`** *(chấm 76 cặp song song với Pilot — BƯỚC 4b)*
- **Phạm vi chấm:** **76 cặp `(Role, Task, AllowedWidget)`** = `LEADERSHIP` ($4 \times 6 = 24$) + `LECTURER` ($4 \times 7 = 28$) + `STUDENT` ($4 \times 6 = 24$).
- **Bộ file đi kèm trong [data/ground_truth/](../../../data/ground_truth/manifest_template.json):**
  - Chuyên gia 1: [expert_01_76_pairs_blinded.csv](../../../data/ground_truth/expert_01_76_pairs_blinded.csv) (`Annotator = EXPERT_01`, 76 dòng)
  - Chuyên gia 2: [expert_02_76_pairs_blinded.csv](../../../data/ground_truth/expert_02_76_pairs_blinded.csv) (`Annotator = EXPERT_02`, 76 dòng)
  - Mẫu bảng hợp nhất cuối: [primary_role_task_widget_template_v1.0.0.csv](../../../data/ground_truth/primary_role_task_widget_template_v1.0.0.csv) (dự kiến **228 dòng** = $76 \times 2 + 76$ dòng `ADJUDICATOR_CONSENSUS`)
  - Mẫu ánh xạ Task trọng tâm (`3A`): [primary_focus_task_mapping_template_v1.0.0.csv](../../../data/ground_truth/primary_focus_task_mapping_template_v1.0.0.csv)
  - Mẫu manifest khóa SHA-256: [manifest_template.json](../../../data/ground_truth/manifest_template.json)

---

## 1. NGUYÊN TẮC CHE MÙ & CHỐNG RÒ RỈ NHÃN (BẮT BUỘC)

Để loại bỏ hoàn toàn *Target Leakage* và thiên lệch xác nhận (*confirmation bias*):

1. **Độc lập tuyệt đối:** Hai chuyên gia (`EXPERT_01`, `EXPERT_02`) chấm **riêng biệt**, không trao đổi, không xem bảng điểm của nhau cho tới khi cả hai nộp xong đủ 76/76 cặp.
2. **Che mù hoàn toàn dữ liệu hệ thống:** Chuyên gia **không được cung cấp**:
   - Thứ hạng (`Rank`), điểm xếp hạng (`Score`), trọng số thuật toán `A0–A3`, `RolePriorityOrder` hay `IsDefaultForRole`.
   - Bất kỳ dữ liệu hành vi người dùng nào (`CLICK`, `VIEW`, `PIN`, `HIDE`, `LIKE`, `DISLIKE`, `ImplicitScore`, `ExplicitScore`, `Recommendations.Status`).
   - Mã widget gợi ý trong đề bài gốc: toàn bộ chuỗi gợi ý `(W01)..(W13)` và cụm `"Quan sát Widget Wxx..."` trong DB đã được **tách bỏ hoàn toàn** khỏi cột `TaskGoal_Blinded` của 2 file CSV chấm mù.
3. **Chống mỏ neo vị trí:** Trong mỗi khối `(RoleCode, TaskCode)`, danh sách 6–7 widget được sắp xếp theo **thứ tự bảng chữ cái tiếng Việt của tên widget (A → Z)** — khác cả thứ tự `D0` (`WidgetCode ASC`) lẫn thứ tự `D1` (`RolePriorityOrder ASC`).
4. **Hòa giải bất đồng (cấm lấy trung bình cộng):** Mọi cặp mà `EXPERT_01 != EXPERT_02` bắt buộc chuyển cho **chuyên gia thứ 3 (`ADJUDICATOR_01`)** xem độc lập lý do của hai bên (vẫn che mù hoàn toàn dữ liệu thuật toán/hành vi) để quyết định giá trị cuối `{0, 1, 2}`. Không tự ý tính trung bình $(0+2)/2 = 1$ hay $(1+2)/2 = 1.5$.

---

## 2. THANG RUBRIC 3 MỨC (`0 / 1 / 2`)

Đánh giá cho từng cặp `(Role, TaskGoal_Blinded, Widget)`: *"Nếu người dùng thuộc vai trò `Role` đang cần thực hiện mục tiêu tác vụ `TaskGoal_Blinded`, widget này phù hợp ở mức nào?"*

| Mức điểm | Nhãn chuẩn | Tiêu chí quyết định | Dấu hiệu nhận diện |
|---:|---|---|---|
| **`0`** | **Không phù hợp** (*Irrelevant*) | Widget **không chứa thông tin liên quan** tới mục tiêu tác vụ và không giúp ra quyết định cho tác vụ đó. | Người dùng mở widget này không tìm thấy dữ kiện nào phục vụ câu hỏi của tác vụ; hiển thị lên top sẽ gây nhiễu. |
| **`1`** | **Hỗ trợ ngữ cảnh / Ít phù hợp** (*Contextually Supportive / Partially Relevant*) | Widget **không cung cấp trực tiếp đáp án chính xác**, nhưng cung cấp **ngữ cảnh liên quan, cảnh báo tóm tắt hoặc manh mối phụ trợ** giúp định hướng hoặc kiểm tra chéo cho tác vụ. | Ví dụ: danh sách việc ưu tiên nhắc nhở chung, bảng thông báo có thể chứa tin liên quan, hoặc widget cùng miền dữ liệu (như xem tiến độ bài tập khi cần đánh giá tỷ lệ nộp bài, hay xem điểm tổng kết khi cần kiểm tra GPA tích lũy). |
| **`2`** | **Thiết yếu / Rất phù hợp trực tiếp** (*Directly Essential / Highly Relevant*) | Widget **cung cấp trực tiếp và đầy đủ dữ liệu cốt lõi** cần thiết để hoàn thành tác vụ. | Người dùng cần widget này ngay ở nhóm hiển thị đầu tiên (Top-K) để hoàn thành nhanh và chính xác tác vụ. |

> **Lưu ý ngưỡng sử dụng khi tính chỉ số RQ3 (chỉ dùng ở giai đoạn phân tích sau khi khóa nhãn):**
> - **Ngưỡng nhị phân chính (`strict`):** `RelevanceLabel >= 2` (chỉ tính mức `2` là *relevant* cho `Precision@K` và `MRR@K`).
> - **Phân tích độ nhạy (`lenient`):** `RelevanceLabel >= 1`.
> - **DCG Gain:** Exponential gain $2^{\text{rel}} - 1 \in \{0, 1, 3\}$ cho `NDCG@K` ($K \in \{1, 3, 5\}$).

---

## 3. DANH MỤC TRUNG TÍNH 15 WIDGET (XẾP A → Z THEO VAI TRÒ, KHÔNG HIỂN THỊ THỨ TỰ ƯU TIÊN)

*(Trích chính xác tên hiển thị tiếng Việt và mô tả chức năng từ hệ thống Live PILOT, đã loại bỏ toàn bộ `RolePriorityOrder`, `IsDefaultForRole` và `IsMandatoryForRole`.)*

### 3.1. Vai trò Lãnh đạo khoa/trường (`LEADERSHIP` — 6 widget được phép)

| Mã | Tên Widget *(A → Z)* | Mô tả chức năng hiển thị |
|---|---|---|
| `W15` | Công việc ưu tiên | Danh sách tác vụ cần xử lý ngay theo vai trò lãnh đạo khoa/trường. |
| `W14` | Thông báo & Tin tức | Bảng tin thông báo chung từ nhà trường và khoa theo quyền vai trò. |
| `W04` | Thống kê theo khoa/lớp | Chỉ số so sánh hiệu quả đào tạo, điểm GPA và sĩ số giữa các khoa và lớp chuyên ngành. |
| `W01` | Tổng số sinh viên | Thống kê tổng số sinh viên toàn khoa theo hệ đào tạo, khóa học và trạng thái học vụ (bình thường, cảnh báo, xuất sắc). |
| `W02` | Tỷ lệ hoàn thành học phần | Tỷ lệ sinh viên hoàn thành đúng hạn/đạt yêu cầu các học phần và điểm trung bình chung toàn khoa trong học kỳ. |
| `W03` | Xu hướng kết quả học tập | Biểu đồ xu hướng kết quả học tập, điểm trung bình các học phần và biến động qua các học kỳ. |

### 3.2. Vai trò Giảng viên (`LECTURER` — 7 widget được phép)

| Mã | Tên Widget *(A → Z)* | Mô tả chức năng hiển thị |
|---|---|---|
| `W15` | Công việc ưu tiên | Danh sách tác vụ cần xử lý ngay theo vai trò giảng viên (duyệt điểm, nhắc hạn, xem lịch). |
| `W09` | Lịch giảng dạy | Thời khóa biểu lịch dạy trong tuần, phòng học và ca giảng dạy của giảng viên. |
| `W07` | Phân bố điểm lớp | Phổ điểm quá trình, điểm thi và điểm trung bình theo từng lớp học phần phụ trách. |
| `W08` | Sinh viên có nguy cơ | Danh sách cảnh báo sinh viên vắng nhiều, điểm quá trình/GPA thấp có nguy cơ học vụ cần theo dõi. |
| `W14` | Thông báo & Tin tức | Bảng tin thông báo chung từ nhà trường và khoa dành cho giảng viên. |
| `W05` | Tiến độ bài tập | Tiến độ giao/nộp bài, bài tập còn tồn đọng và hạn chót chấm bài của các học phần. |
| `W06` | Tỷ lệ nộp bài | Tỷ lệ sinh viên nộp bài tập đúng hạn, nộp muộn và chưa nộp theo từng lớp học phần. |

### 3.3. Vai trò Sinh viên (`STUDENT` — 6 widget được phép)

| Mã | Tên Widget *(A → Z)* | Mô tả chức năng hiển thị |
|---|---|---|
| `W15` | Công việc ưu tiên | Danh sách tác vụ cần xử lý ngay đối với sinh viên (bài tập sắp hạn, lịch học cần lưu ý). |
| `W10` | Kết quả học tập cá nhân | Bảng điểm các học phần đang học, điểm quá trình, điểm thành phần và điểm tổng kết cá nhân. |
| `W13` | Lịch học | Thời khóa biểu các lớp học phần trong tuần, phòng học và thông báo đổi lịch trong ngày. |
| `W14` | Thông báo & Tin tức | Bảng tin thông báo chung từ nhà trường và khoa dành cho sinh viên. |
| `W11` | Tiến độ bài tập cá nhân | Danh sách bài tập cần nộp, trạng thái chưa nộp/đã nộp và hạn nộp sắp tới của bản thân. |
| `W12` | Tiến độ học tập cá nhân | Tiến độ tích lũy tín chỉ, điểm GPA tích lũy (hệ 4.0 / hệ 10) và đồ thị kết quả học tập qua các kỳ. |

---

## 4. MÔ TẢ 12 TÁC VỤ ĐÃ CHE MÙ MÃ WIDGET (`TaskGoal_Blinded`)

| Vai trò | Mã tác vụ | Mục tiêu nghiệp vụ của tác vụ *(đã tách bỏ mọi gợi ý mã widget)* |
|---|---|---|
| `LEADERSHIP` | `LEA-T1` | Xác định tổng số sinh viên toàn khoa, số sinh viên thuộc diện Cảnh báo học vụ (WARNING) hoặc số sinh viên đạt thành tích Xuất sắc (HONORS) trong học kỳ hiện tại. |
| `LEADERSHIP` | `LEA-T2` | Đánh giá tỷ lệ đạt học phần (Pass Rate, %) và điểm trung bình chung toàn khoa (hệ 4.0 hoặc hệ 10) trong học kỳ hiện tại. |
| `LEADERSHIP` | `LEA-T3` | Phân tích xu hướng điểm trung bình hệ 10 giữa các học phần để xác định học phần đạt điểm trung bình thấp nhất cần cải thiện hoặc cao nhất. |
| `LEADERSHIP` | `LEA-T4` | So sánh hiệu quả học tập (GPA hệ 4.0) và quy mô sĩ số giữa các lớp chuyên ngành để xác định lớp dẫn đầu hoặc lớp cần hỗ trợ. |
| `LECTURER` | `T1` | Xác định mã học phần có tỷ lệ sinh viên nộp/hoàn thành bài tập thấp nhất hoặc cao nhất trong đợt hiện tại. |
| `LECTURER` | `T2` | Xác định mã học phần có điểm trung bình hệ 10 thấp nhất (cần phụ đạo) hoặc cao nhất trong phạm vi các lớp phụ trách. |
| `LECTURER` | `T3` | Thống kê số lượng sinh viên thuộc diện cảnh báo nguy cơ học vụ cao (vắng > 20%, điểm < 4.0 hoặc GPA < 2.0) và tổng số sinh viên cần theo dõi. |
| `LECTURER` | `T4` | Xác định mã học phần có bài tập chưa hoàn tất (còn bài chưa chấm/chưa nộp) với hạn nộp gần nhất hoặc muộn nhất. |
| `STUDENT` | `STU-T1` | Tra cứu bảng điểm học kỳ hiện tại của bản thân để xác định mã học phần đạt điểm tổng kết hệ 10 cao nhất hoặc thấp nhất cần cải thiện. |
| `STUDENT` | `STU-T2` | Kiểm tra các bài tập chưa nộp của bản thân để xác định mã học phần có hạn nộp gần nhất/muộn nhất và tổng số bài tập còn tồn đọng. |
| `STUDENT` | `STU-T3` | Tra cứu kết quả tích lũy cá nhân gồm điểm trung bình tích lũy GPA (hệ 4.0 hoặc hệ 10) và tổng số tín chỉ đã tích lũy. |
| `STUDENT` | `STU-T4` | Tra cứu thông tin phòng học hoặc phòng thực hành của một học phần cụ thể trong lịch học tuần hiện tại. |

---

## 5. QUY TRÌNH 5 BƯỚC CHẤM, HÒA GIẢI, KIỂM ĐỊNH ĐỘ ĐỒNG THUẬN & ĐÓNG BĂNG

1. **Bước 1 — Chấm độc lập (`EXPERT_01`, `EXPERT_02`):**
   - Mỗi chuyên gia mở đúng file CSV của mình (`expert_01_76_pairs_blinded.csv` / `expert_02_76_pairs_blinded.csv`), điền cột `RelevanceLabel` bằng đúng một số nguyên thuộc `{0, 1, 2}` cho đủ **76/76 dòng** (không bỏ trống).
   - Điền ngắn gọn cột `Rationale` (khuyến nghị bắt buộc cho các cặp mức `1` hoặc trường hợp giáp ranh `1` vs `2` để phục vụ hòa giải).
   - **Không chỉnh sửa** các cột khóa (`RoleCode`, `TaskCode`, `WidgetCode`, `Annotator`, `AnnotationSource`).
2. **Bước 2 — Tính độ đồng thuận trước hòa giải (IRR):**
   - Trước khi hòa giải, đối chiếu đủ 76 cặp giữa `EXPERT_01` và `EXPERT_02` và ghi nhận đầy đủ:
     - Tỷ lệ khớp tuyệt đối (*Exact Agreement %*).
     - Ma trận nhầm lẫn $3 \times 3$ (`0/1/2` × `0/1/2`).
     - **Quadratic Weighted Cohen's $\kappa_w$** — ngưỡng chấp nhận bắt buộc **$\kappa_w \ge 0.60$** (mục tiêu **$\ge 0.70$**). Nếu $\kappa_w < 0.60$, cần rà soát lại hướng dẫn rubric và báo cáo GVHD trước khi hòa giải.
3. **Bước 3 — Hòa giải 100% cặp bất đồng (`ADJUDICATOR_01`):**
   - Với mọi cặp `EXPERT_01 == EXPERT_02`: giữ nguyên nhãn chung, ghi `ConsensusStatus = AGREED`, `AdjudicatedBy = ""`.
   - Với mọi cặp `EXPERT_01 != EXPERT_02`: gửi độc lập bảng lý do (`Rationale`) của hai chuyên gia cho `ADJUDICATOR_01` chốt nhãn cuối `{0, 1, 2}`, ghi `ConsensusStatus = ADJUDICATED`, `AdjudicatedBy = ADJUDICATOR_01` và ghi lý do chốt vào `Rationale`.
4. **Bước 4 — Hợp nhất 228 dòng chuẩn `primary_role_task_widget_v1.0.0.csv`:**
   - Gộp vào file `data/ground_truth/primary_role_task_widget_v1.0.0.csv` theo đúng cấu trúc [primary_role_task_widget_template_v1.0.0.csv](../../../data/ground_truth/primary_role_task_widget_template_v1.0.0.csv):
     - **76 dòng** `Annotator = EXPERT_01`, `AnnotationSource = EXPERT_RUBRIC_PA3_V1_1`, `ConsensusStatus = INDEPENDENT_RATING`.
     - **76 dòng** `Annotator = EXPERT_02`, `AnnotationSource = EXPERT_RUBRIC_PA3_V1_1`, `ConsensusStatus = INDEPENDENT_RATING`.
     - **76 dòng** `Annotator = ADJUDICATOR_CONSENSUS`, `AnnotationSource = CONSENSUS_ADJUDICATED`, `ConsensusStatus = AGREED` hoặc `ADJUDICATED`.
   - **Tổng cộng đúng `228` dòng dữ liệu.**
5. **Bước 5 — Đóng băng & Tính SHA-256 độc lập:**
   - Tính SHA-256 của `primary_role_task_widget_v1.0.0.csv` và ghi vào entry `primary_gt` trong `data/ground_truth/manifest.json` (tách riêng với `primary_focus_task_mapping`, `secondary_gt_pilot`, `secondary_gt_main` để không bị hỏng hash khi bổ sung đợt dữ liệu sau).
   - Sau thời điểm `frozen_at_utc`, **tuyệt đối không sửa nhãn** dựa trên kết quả chạy thử nghiệm RQ3.
