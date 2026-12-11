# 1. Problem Statement – Phát biểu vấn đề nghiên cứu

## 1.1. Bối cảnh nghiên cứu

Dashboard là công cụ trực quan hóa dữ liệu, hỗ trợ người dùng theo dõi thông tin và đưa ra quyết định. Trong các hệ thống thông tin hiện nay, dashboard thường được thiết kế dựa trên vai trò người dùng như lãnh đạo, giảng viên và sinh viên.

Tuy nhiên, những người dùng có cùng vai trò chưa chắc có cùng nhu cầu thông tin hoặc cách thức tương tác với hệ thống.

## 1.2. Vấn đề nghiên cứu

Các dashboard truyền thống thường sử dụng giao diện và tập hợp widget được cấu hình cố định hoặc chỉ phân biệt theo vai trò người dùng.

Cách tiếp cận này chưa phản ánh đầy đủ sự khác biệt về sở thích, nhu cầu và hành vi tương tác của từng cá nhân.

Ví dụ điển hình (kịch bản đối chứng Giảng viên A và B): hai giảng viên có cùng vai trò và cùng cấu hình Dashboard khởi đầu, nhưng Giảng viên A ưu tiên theo dõi *Tiến độ bài tập (`W05`)* và *Tỷ lệ nộp bài (`W06`)*, trong khi Giảng viên B ưu tiên theo dõi *Phân bố điểm lớp (`W07`)* và *Sinh viên có nguy cơ (`W08`)*.

Do đó, việc chỉ cá nhân hóa dashboard dựa trên vai trò có thể chưa đáp ứng tốt nhu cầu thực tế.

## 1.3. Định hướng giải quyết

Nghiên cứu đề xuất cơ chế thích ứng dashboard dựa trên mô hình **Role-aware Hybrid Weighted Ranking (`A3`)** kết hợp biến thể suy giảm theo thời gian (**Recency-aware Decay**), khai thác đồng thời hai nhóm thông tin:

- **Vai trò người dùng (User Role — $R(u,w)$):** Xác định nhóm quyền truy cập (RBAC cứng) và độ ưu tiên tác vụ cơ bản cho người dùng mới (cold-start).
- **Hành vi tương tác & Phản hồi (Implicit $I(u,w)$ & Explicit $E(u,w)$):** Ghi nhận tương tác ngầm định (xem có thời lượng, nhấp chuột, lọc dữ liệu, ghim, kéo thả, ẩn) và phản hồi tường minh (thích/không thích, đánh giá 1–5, chấp nhận/từ chối đề xuất), kết hợp theo công thức cơ sở $S(u,w) = 0.4R(u,w) + 0.4I(u,w) + 0.2E(u,w)$ với cơ chế xử lý trung tính khi thiếu phản hồi tường minh.

Mọi đề xuất đều tuân thủ nghiêm ngặt quy tắc an toàn HCI: **không vượt quyền RBAC**, **không dịch chuyển bố cục đột ngột khi đang thao tác**, có **xem trước (Preview)**, **giải thích trung thực (Explanation)**, **bảo vệ widget bắt buộc/đã ghim**, và **hoàn tác (Undo)**. *(Các mô hình học sâu theo chuỗi như SASRec/Transformer và giải thích bằng LLM được xác định rõ là hướng mở rộng tương lai sau khi hoàn thành đánh giá trên mô hình nền tảng.)*

## 1.4. Mục tiêu nghiên cứu

1. Xây dựng phương pháp biểu diễn vai trò và hành vi tương tác của người dùng.
2. Nghiên cứu phương pháp xếp hạng và đề xuất widget phù hợp.
3. Xây dựng dashboard có khả năng thích ứng theo từng người dùng.
4. Đánh giá hiệu quả cá nhân hóa thông qua các chỉ số và thực nghiệm với người dùng.

## 1.5. Phạm vi nghiên cứu

Nghiên cứu tập trung vào dashboard trong môi trường giáo dục đại học, với ba nhóm người dùng chính:

- Lãnh đạo.
- Giảng viên.
- Sinh viên.

Đối tượng cá nhân hóa là danh sách widget, thứ tự hiển thị và cách bố trí dashboard.
