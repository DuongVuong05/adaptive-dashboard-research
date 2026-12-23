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

Nghiên cứu đề xuất cơ chế thích ứng dashboard vận hành trực tuyến dựa trên mô hình **Role-aware Hybrid Weighted Ranking (`A3`)** (và cài đặt thêm biến thể suy giảm theo thời gian **Recency-aware Decay** half-life 7 ngày cho đánh giá so sánh offline ở RQ3), khai thác đồng thời hai nhóm thông tin:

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

## 1.6. Khoảng trống nghiên cứu (Research Gap)

Trên cơ sở 14 công trình đã tổng quan trong `literature-review.md`:

1. **Dashboard đào tạo hiện tại chủ yếu tĩnh hoặc chỉ phân vai trò** (Verbert et al., 2013; Matcha et al., 2020) — chưa mô hình hóa và đáp ứng sự khác biệt hành vi giữa những cá nhân **trong cùng một vai trò**.
2. **Các hệ thống thích ứng UI kinh điển** (Gajos et al., 2006; Jameson, 2008) ít xét đồng thời **ràng buộc RBAC cứng** của hệ thống đào tạo — yếu tố bắt buộc khi đề xuất widget đa vai trò.
3. **Hệ gợi ý hành vi ngầm định/tường minh** (Hu et al., 2008; Jannach et al., 2018) chưa gắn với **kiểm soát bố cục HCI** (Preview/Accept/Undo, bảo vệ widget ghim/bắt buộc) và **giải thích trung thực** (Tintarev & Masthoff, 2015) trong ngữ cảnh dashboard giáo dục.
4. **Đánh giá hiện có** hoặc chỉ đo HCI (SUS/NASATLX — Brooke, 1996; Hart, 2006), hoặc chỉ đo IR offline (NDCG/Precision — Järvelin & Kekäläinen, 2002), ít công trình kết hợp **cả hai trên cùng một thiết kế within-subject có đối chứng điều kiện và Ground Truth độc lập** để tránh rò rỉ nhãn.

## 1.7. Đóng góp dự kiến của nghiên cứu (Research Contributions)

**Đóng góp thiết kế & hệ thống (đã triển khai, chưa khẳng định hiệu quả):**

1. Mô hình xếp hạng **Role-aware Hybrid Weighted Ranking `A3`** ($0.4R + 0.4I + 0.2E$) vận hành trực tuyến trên `D2` (kèm biến thể **Recency-aware Decay** half-life 7 ngày và các cấu hình cơ sở `A0–A2`, `POPULARITY` cho đánh giá offline ablation RQ3), có cơ chế cold-start an toàn (giữ baseline `D1` tới khi đủ tín hiệu).
2. Khung **thích ứng có kiểm soát** tuân thủ RBAC: Preview → Accept/Reject → Undo, bảo vệ widget bắt buộc/ghim, khóa điều kiện thực nghiệm phía server.
3. **Hệ thống thực nghiệm** ghi nhận telemetry đầy đủ theo điều kiện (`DashboardCondition`), consent-gated, chấm tác vụ phía server, xuất M10 không PII.

**Đóng góp thực nghiệm (dự kiến — chưa thực hiện, phụ thuộc GVHD và dữ liệu Pilot/Main):**

4. Bằng chứng định lượng cho **RQ1–RQ4/H1–H4** qua thiết kế within-subject 12 block (`D0/D1/D2_OFF/D2_ON`) và ablation `A0–A3` trên Ground Truth độc lập (`G-03`).
5. Bộ tiêu chí + pipeline đánh giá có thể tái lập (CLI, kiểm định theo `STAT-POL-01`, chống rò rỉ nhãn fail-closed).

> **Lưu ý trung thực khoa học:** các đóng góp thực nghiệm ở trên là **dự kiến** — không tuyên bố bất kỳ giả thuyết nào đã được chứng minh trước khi có dữ liệu và quyết định GVHD.
