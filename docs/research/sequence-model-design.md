# Sequence Model Design – Thiết kế đầu vào mô hình chuỗi

> **Ghi chú trạng thái (Phase 4.1):** Tài liệu này là **thiết kế đề xuất** cho hướng nghiên cứu mở rộng (Sequential Recommendation). Các mô hình SASRec / Role-aware SASRec **chưa được triển khai** trong mã nguồn — thuật toán đang chạy thực tế là **Role-aware Hybrid Weighted Ranking (A3)** (xem `backend/AdaptiveDashboard.Backend/Services/RecommendationEngineService.cs`). Việc trích xuất chuỗi hành vi hiện phục vụ pipeline dữ liệu nghiên cứu, không phải huấn luyện mô hình học sâu.

## 1. Mục tiêu

Thiết kế cách biểu diễn chuỗi hành vi tương tác của người dùng với các widget trên dashboard, làm đầu vào cho các mô hình Sequential Recommendation (hướng nghiên cứu mở rộng), đặc biệt là SASRec và Role-aware SASRec.

## 2. Dữ liệu đầu vào

Mỗi sự kiện tương tác gồm các thông tin:

- UserId: Mã người dùng.
- RoleId: Mã vai trò người dùng.
- WidgetId: Mã widget được tương tác.
- ActionType: Loại hành vi tương tác.
- Timestamp: Thời điểm xảy ra sự kiện.

Các sự kiện được sắp xếp theo Timestamp tăng dần để tạo thành chuỗi hành vi của từng người dùng.

## 3. Phương pháp biểu diễn chuỗi

Nghiên cứu hai phương pháp biểu diễn đầu vào:

### 3.1. Widget Sequence

Chỉ sử dụng WidgetId để biểu diễn chuỗi hành vi.

Ví dụ:

`[W01, W01, W01, W02, W02]`

Phương pháp này tập trung vào thứ tự tương tác với các widget, chưa phân biệt loại hành vi.

### 3.2. Widget + Action Sequence

Kết hợp WidgetId và ActionType trong từng sự kiện.

Ví dụ:

`[(W01, VIEW), (W01, CLICK), (W01, FILTER), (W02, VIEW), (W02, PIN)]`

Phương pháp này bổ sung thông tin về loại hành vi, giúp mô hình phân biệt các mức độ tương tác khác nhau với cùng một widget.

## 4. Tích hợp thông tin vai trò

RoleId được mã hóa thành Role Embedding để đưa thông tin vai trò vào mô hình.

Ví dụ:

- Leadership: Role Embedding 1.
- Lecturer: Role Embedding 2.
- Student: Role Embedding 3.

Thông tin vai trò được kết hợp với biểu diễn chuỗi hành vi để mô hình học sự khác biệt về nhu cầu widget giữa các nhóm người dùng.

Các mã trên chỉ mang tính minh họa, không phải giá trị embedding thực tế.

## 5. Kiến trúc xử lý dự kiến

1. Input Layer: Nhận chuỗi WidgetId, ActionType và RoleId.
2. Embedding Layer: Chuyển các mã định danh thành vector biểu diễn.
3. Sequence Modeling: Sử dụng Self-Attention của SASRec để học quan hệ giữa các sự kiện trong chuỗi.
4. Role-aware Representation: Kết hợp thông tin vai trò với biểu diễn hành vi.
5. Prediction Layer: Tính điểm dự đoán cho các widget ứng viên.
6. Recommendation Output: Xếp hạng và trả về Top-K widget phù hợp.

## 6. Các phiên bản mô hình thử nghiệm

| Phiên bản | Thành phần                                              |
| --------- | ------------------------------------------------------- |
| Model 1   | SASRec, chỉ sử dụng Widget Sequence                     |
| Model 2   | SASRec kết hợp Role Embedding                           |
| Model 3   | Role-aware SASRec kết hợp Role Embedding và Action Type |

Các phiên bản được đánh giá trên cùng tập dữ liệu và điều kiện thử nghiệm để xác định đóng góp của từng thành phần.

## 7. Định hướng huấn luyện và đánh giá

- Xây dựng chuỗi hành vi riêng cho từng người dùng.
- Sử dụng dữ liệu theo thứ tự thời gian.
- Chia Train, Validation và Test theo thời gian để hạn chế rò rỉ dữ liệu tương lai.
- Đánh giá bằng Precision@K, Recall@K, NDCG@K, Hit Rate@K và MRR@K.
- So sánh kết quả giữa các phiên bản mô hình và các phương pháp baseline.

## 8. Lưu ý nghiên cứu

- Cần xử lý riêng các hành vi tích cực, tiêu cực và trung tính.
- Không mặc định mọi sự kiện VIEW đều thể hiện sở thích.
- Cần xác định cách kết hợp ActionType với WidgetId thông qua thực nghiệm.
- Role Embedding cần được kiểm chứng bằng thực nghiệm ablation.
- Cần có phương pháp xử lý người dùng mới và widget mới.
- Kiến trúc trên là thiết kế đề xuất ban đầu, cần tiếp tục đối chiếu với các nghiên cứu liên quan trước khi chốt.
