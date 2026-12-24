# PHIẾU WALKTHROUGH ĐỊNH TÍNH TÁC VỤ LÃNH ĐẠO (`TASK_CLARITY_CHECK` — `LEA-T1..T4`)

- **Dự án:** AdaptiveDashboardResearch
- **Quyết định nền tảng:** `QD-4 (PA3-A)` — **APPROVED BY GVHD (2026-12-23)**
- **Phân loại dữ liệu:** **`QUALITATIVE_ONLY — EXCLUDED FROM PILOT QUANTITATIVE SAMPLE (E3-1)`**
- **Lý do phương pháp luận:**
  - Trên bản Live PILOT đóng băng, vai trò `LEADERSHIP` còn lỗi kỹ thuật `F3-08` (chưa khóa hoàn toàn điều kiện `D0/D1` và `A3` do dùng chung cờ miễn trừ coordinator với `RoleCodes.Leadership`).
  - Do đó, mẫu Pilot định lượng 5–8 người **chỉ tuyển `LECTURER` và `STUDENT`** (`3–4` người/vai trò).
  - Phiếu này tổ chức **1–2 buổi walkthrough định tính tách biệt** cho người đóng vai `LEADERSHIP` nhằm kiểm tra độ rõ ràng đề bài, tính dễ hiểu của giao diện và mức độ khớp dữ liệu của 4 tác vụ **`LEA-T1..LEA-T4`** trước khi tách quyền coordinator ở **BƯỚC 5.6 (Pre-Main)** và tuyển chính thức cả 3 vai trò trong Main Study (`PA4-M1`).

---

## 1. QUY TẮC CÔ LẬP DỮ LIỆU (BẮT BUỘC TUÂN THỦ)

- [ ] **Không** ghi nhận kết quả buổi này vào tập `PILOT` định lượng (`DurationMs`, `SUS`, `NASA-TLX`, `TrustScore`, `AcceptanceRate_Proxy`).
- [ ] Nếu mở trình duyệt cho người góp ý quan sát Dashboard `LEADERSHIP`, **không tạo phiên `ExperimentSession` trên Live DB** (hoặc nếu lỡ tạo, gắn mã riêng `QUAL_LEA_01` / `QUAL_LEA_02`, hủy phiên `ABORTED` và ghi rõ vào Attrition Log loại khỏi tập định lượng theo `E3-1`).
- [ ] **Không** đưa dữ liệu buổi này vào file `secondary_user_widget_pilot_v1.0.0.csv` của tập Pilot định lượng.

---

## 2. THÔNG TIN BUỔI WALKTHROUGH

- Mã buổi góp ý (không ghi PII lên báo cáo công khai): `[ ] QUAL_LEA_01   [ ] QUAL_LEA_02`
- Hồ sơ chuyên môn người góp ý (chức danh/kinh nghiệm quản lý đào tạo): `____________________________________`
- Điều phối viên thực hiện: `______________________`
- Ngày/giờ (UTC+7): `____ / ____ / 2026   ____ : ____` — Thời lượng: `______ phút`

---

## 3. ĐÁNH GIÁ CHI TIẾT 4 TÁC VỤ `LEA-T1..LEA-T4`

*(Điều phối viên cho người góp ý đọc đề bài + biến thể điều kiện và quan sát Dashboard `LEADERSHIP`, hỏi to theo phương pháp Think-Aloud và ghi chép trực tiếp vào bảng sau.)*

### 3.1. Tác vụ `LEA-T1` — Quy mô & phân loại trạng thái sinh viên toàn khoa
- **Đề bài gốc (`D0`/`D2_ON`):** Xác định tổng số sinh viên toàn khoa trong học kỳ `2024-2` *(nhập số nguyên)*.
- **Biến thể (`D1` / `D2_OFF`):** Xác định số lượng sinh viên diện Cảnh báo học vụ (`WARNING`) / Xuất sắc (`HONORS`).
- **Kiểu chấm:** `NUMERIC_EXACT` · **Thời gian dự kiến:** `35s` · **Độ khó:** `EASY`

| Tiêu chí đánh giá | Đạt / Cần chỉnh | Ghi nhận cụ thể từ người góp ý |
|---|---|---|
| Câu chữ đề bài có rõ ràng, không gây hiểu nhầm đơn vị? | `[ ] Rõ  [ ] Cần sửa` | |
| Có tìm thấy thông tin nhanh chóng trên Dashboard `LEADERSHIP` không? | `[ ] Dễ  [ ] Trung bình  [ ] Khó` | |
| 4 biến thể `D0 / D1 / D2_OFF / D2_ON` có độ khó tương đương nhau không? | `[ ] Tương đương  [ ] Lệch` | |
| Thuật ngữ `WARNING` / `HONORS` có quen thuộc với lãnh đạo khoa không? | `[ ] Quen thuộc  [ ] Nên Việt hóa thêm` | |

### 3.2. Tác vụ `LEA-T2` — Tỷ lệ đạt và điểm trung bình toàn khoa
- **Đề bài gốc (`D0`/`D2_ON`):** Xác định tỷ lệ đạt (`Pass Rate, %`) toàn khoa học kỳ `2024-2` *(dung sai `±0.5`)*.
- **Biến thể (`D1` / `D2_OFF`):** Xác định điểm trung bình hệ 4.0 (`±0.05`) / hệ 10 (`±0.1`) toàn khoa.
- **Kiểu chấm:** `NUMERIC_TOLERANCE` · **Thời gian dự kiến:** `45s` · **Độ khó:** `MEDIUM`

| Tiêu chí đánh giá | Đạt / Cần chỉnh | Ghi nhận cụ thể từ người góp ý |
|---|---|---|
| Người tham gia có hiểu đúng định dạng nhập số (`86.7` vs `86,7%`) không? | `[ ] Rõ  [ ] Dễ nhầm dấu phẩy/%` | |
| Số liệu trên widget có hiển thị đủ cả Pass Rate, GPA 4.0 và điểm hệ 10 không? | `[ ] Đủ  [ ] Thiếu/khó nhìn` | |
| Dung sai chấm điểm (`±0.5`, `±0.05`, `±0.1`) có hợp lý với độ làm tròn trên UI? | `[ ] Hợp lý  [ ] Cần chỉnh` | |

### 3.3. Tác vụ `LEA-T3` — Xu hướng điểm trung bình giữa các học phần
- **Đề bài gốc (`D0`/`D2_OFF`):** Chọn mã học phần có điểm trung bình hệ 10 thấp nhất.
- **Biến thể (`D1`/`D2_ON`):** Chọn mã học phần có điểm trung bình hệ 10 cao nhất.
- **Kiểu chấm:** `MULTIPLE_CHOICE` (`IT001..IT005`) · **Thời gian dự kiến:** `50s` · **Độ khó:** `MEDIUM`

| Tiêu chí đánh giá | Đạt / Cần chỉnh | Ghi nhận cụ thể từ người góp ý |
|---|---|---|
| Biểu đồ xu hướng có dễ đọc mã học phần và so sánh cao nhất / thấp nhất không? | `[ ] Dễ  [ ] Trung bình  [ ] Khó` | |
| Có tình huống đồng điểm hoặc nhãn bị cắt chữ trên màn hình laptop không? | `[ ] Không  [ ] Có (mô tả)` | |
| Các phương án trắc nghiệm `IT001–IT005` có rõ ràng? | `[ ] Rõ  [ ] Cần sửa` | |

### 3.4. Tác vụ `LEA-T4` — So sánh hiệu quả học tập giữa các lớp chuyên ngành
- **Đề bài gốc (`D0`/`D2_ON`):** Chọn mã lớp có GPA hệ 4.0 cao hơn (`CNTTK23M` vs `KTPMK23A`).
- **Biến thể (`D1` / `D2_OFF`):** Chọn mã lớp có sĩ số sinh viên đông hơn / GPA hệ 4.0 thấp hơn.
- **Kiểu chấm:** `MULTIPLE_CHOICE` (`CNTTK23M`, `KTPMK23A`) · **Thời gian dự kiến:** `45s` · **Độ khó:** `MEDIUM`

| Tiêu chí đánh giá | Đạt / Cần chỉnh | Ghi nhận cụ thể từ người góp ý |
|---|---|---|
| Việc chỉ có 2 lựa chọn lớp (`CNTTK23M` / `KTPMK23A`) có quá dễ đoán ngẫu nhiên không? | `[ ] Ổn  [ ] Nên cân nhắc thêm lớp ở Main` | |
| So sánh sĩ số và GPA 4.0 trên biểu đồ có trực quan không? | `[ ] Rõ  [ ] Cần cải thiện tooltip/nhãn` | |

---

## 4. NHẬN XÉT TỔNG QUAN VỀ 6 WIDGET CỦA `LEADERSHIP` & ĐỀ XUẤT TRƯỚC MAIN STUDY

*(Ghi nhận định tính phục vụ chuẩn bị BƯỚC 5 — Pre-Main; không thay đổi Live PILOT)*

1. **Tính thực tế nghiệp vụ của 6 widget (`W01, W02, W03, W04, W14, W15`):**
   - `______________________________________________________________________________`
2. **Điểm gây lúng túng về nhãn, thuật ngữ hoặc tương tác UI:**
   - `______________________________________________________________________________`
3. **Đề xuất chỉnh câu chữ đề bài `LEA-T1..T4` (nếu có — trình GVHD duyệt trước Main Study, không sửa trong Pilot):**
   - `______________________________________________________________________________`

**Chữ ký/Xác nhận điều phối viên:** `______________________` · **Ngày:** `____ / ____ / 2026`
