# Tổng quan Nghiên cứu (Literature Review — O1)

> **Đồng bộ hóa:** Tài liệu đã được chuẩn hóa ở Giai đoạn 3 (11/12/2026) để khớp hoàn toàn với mô hình thực nghiệm đã triển khai (**Role-aware Hybrid Weighted Ranking `A3`** và biến thể **Recency-aware Decay**). Các mô hình học sâu theo chuỗi (`SASRec`, `GRU4Rec`, Transformer) được phân loại rõ là **hướng mở rộng tương lai (Future Work)**, không phải mô hình triển khai chính.

---

## 1. Giao diện Thích ứng (Adaptive User Interfaces — AUI) và Kiểm soát Người dùng

Các nghiên cứu kinh điển trong tương tác người–máy (HCI) chỉ ra rằng giao diện thích ứng giúp rút ngắn thời gian tìm kiếm thông tin nhưng dễ gây mất phương hướng (*disorientation*) và giảm cảm giác làm chủ (*loss of user control*) nếu thay đổi bố cục đột ngột trong lúc người dùng đang thao tác (Gajos et al., 2006; Jameson, 2008). Để giải quyết mâu thuẫn giữa tính thích ứng và tính ổn định (*predictability*), các hệ thống hiện đại áp dụng mô hình **thích ứng có kiểm soát (Mixed-Initiative Adaptation)**:

- Tách biệt giai đoạn gợi ý và áp dụng thay đổi (Preview → Accept/Reject).
- Bảo vệ các thành phần bắt buộc hoặc đã được người dùng ghim (*pinned items*).
- Cung cấp cơ chế lưu phiên bản bố cục và hoàn tác (*Undo*) tức thì (Shneiderman, 2020).

## 2. Cá nhân hóa Dashboard trong Giáo dục và Phân tích Học tập (Learning Analytics Dashboards)

Trong môi trường đại học, Dashboard quản lý đào tạo thường phục vụ nhiều nhóm vai trò khác nhau (Lãnh đạo, Giảng viên, Sinh viên). Tuy nhiên, tổng quan của Matcha et al. (2020) và Verbert et al. (2013) cho thấy phần lớn Learning Analytics Dashboards (LAD) hiện nay là **tĩnh (Fixed)** hoặc chỉ **phân chia theo vai trò (Role-based)**, dẫn đến hiện tượng quá tải thông tin hoặc thiếu phù hợp với thói quen theo dõi cụ thể của từng cá nhân trong cùng một vai trò.

- **Bài toán phân quyền & an toàn dữ liệu:** Khác với thương mại điện tử, cá nhân hóa Dashboard đào tạo chịu ràng buộc chặt chẽ bởi **RBAC (Role-Based Access Control)** — tuyệt đối không được đề xuất widget vượt quyền truy cập.

## 3. Mô hình hóa Sở thích Người dùng (User Modeling) và Phản hồi Ngầm định / Tường minh

Theo Jannach et al. (2018) và Hu et al. (2008), hệ thống gợi ý kết hợp hai nguồn tín hiệu:

- **Implicit Feedback** (lượt xem có thời lượng, nhấp chuột, lọc dữ liệu, ghim/kéo thả/ẩn widget): dồi dào, không gây gián đoạn trải nghiệm, nhưng nhiễu và cần chuẩn hóa, chặn ngoại lệ thời lượng (*dwell time capping*) cũng như suy giảm theo thời gian (*recency decay*).
- **Explicit Feedback** (Thích/Không thích, đánh giá 1–5 sao, Chấp nhận/Từ chối đề xuất): độ chính xác cao nhưng thưa thớt (*sparse*). Đặc biệt, **dữ liệu phản hồi tường minh bị thiếu không được coi là tín hiệu tiêu cực** mà cần xử lý bằng giá trị trung tính hoặc chuẩn hóa lại trọng số.

## 4. Xếp hạng Widget, Giải thích Đề xuất (Explainable Recommendation) và Đánh giá HCI

- **Hybrid Weighted Ranking & Recency Decay:** Các phương pháp kết hợp tuyến tính có trọng số giữa độ ưu tiên vai trò ($R$), hành vi ngầm định ($I$) và phản hồi tường minh ($E$) cho phép kiểm soát cold-start tốt, minh bạch về mặt toán học và dễ giải thích trực tiếp từng yếu tố đóng góp (Burke, 2002; Ricci et al., 2015).
- **Giải thích đề xuất (Explainability):** Tintarev & Masthoff (2015) chứng minh giải thích trung thực về lý do gợi ý giúp cải thiện mức độ tin tưởng (*Trust*), nhận thức hữu ích và tỷ lệ chấp nhận đề xuất (*Acceptance Rate*).
- **Đánh giá thực nghiệm HCI & IR:** Cần kết hợp đồng thời chỉ số hiệu năng tác vụ (Task Completion Time, Task Success Rate, Click/Filter Count), chỉ số tâm lý–khả dụng chuẩn hóa (**SUS** — Brooke, 1996; **Raw NASA-TLX** — Hart, 2006), và chỉ số xếp hạng (**NDCG@k**, **Precision@k** — Järvelin & Kekäläinen, 2002) trên **Ground Truth độc lập** để tránh rò rỉ nhãn vòng tròn (*target leakage*).

---

## 5. Bảng đối chiếu các công trình liên quan (O1 Comparison Table)

| Công trình / Nhóm nghiên cứu | Lĩnh vực | Tín hiệu sử dụng | Cơ chế thích ứng & An toàn | Giải thích (XAI) | Đánh giá thực nghiệm | Hạn chế so với đề tài này |
|---|---|---|---|---|---|---|
| **Gajos et al. (2006)** — *SUPPLE / Split Interfaces* | Adaptive UI (HCI) | Tần suất sử dụng + mô hình thiết bị | Tối ưu bố cục theo chi phí thao tác | Không tập trung | User study (thời gian, lỗi, hài lòng) | Không xét RBAC đa vai trò và phản hồi tường minh kết hợp. |
| **Verbert et al. (2013); Matcha et al. (2020)** | Learning Analytics Dashboards | Vai trò (GV/SV) cố định | Giao diện tĩnh hoặc theo vai trò | Không | Khảo sát & nghiên cứu tình huống | Chưa học hành vi cá nhân hóa khác nhau giữa 2 người cùng vai trò. |
| **Hu et al. (2008)** — *Implicit Feedback CF* | Recommender Systems | Hành vi ngầm định (click/view) | Matrix Factorization trọng số tin cậy | Không | Offline IR (Precision/Recall) | Thiếu kiểm soát bố cục UI, thiếu ràng buộc RBAC và cold-start vai trò. |
| **Tintarev & Masthoff (2015)** | Explainable Recommender | Hồ sơ sở thích + lý do theo thuộc tính | Giải thích mục tiêu minh bạch/tin tưởng | Có (trọng tâm) | User study (Trust, Satisfaction) | Không giải quyết bài toán sắp xếp bố cục lưới Dashboard đa widget. |
| **Kang & McAuley (2018)** — *SASRec* | Sequential Recommendation | Chuỗi tương tác dài | Self-Attention Transformer | Hạn chế (hộp đen) | Offline NDCG@k, Hit@k | Yêu cầu dữ liệu chuỗi lớn, kém giải thích; được xếp vào *Future Work*. |
| **Đề tài hiện tại (`AdaptiveDashboardResearch`)** | Adaptive Educational Dashboard (HCI + IR) | **Vai trò ($R$) + Implicit ($I$) + Explicit ($E$) + Recency** | **RBAC cứng + Cold-start D1 + Preview/Accept/Undo + Bảo vệ widget ghim/bắt buộc** | **Có (`D2_ON` vs `D2_OFF`), giải thích trung thực theo thành phần $R/I/E$** | **Within-subject 12-block (`D0/D1/D2_OFF/D2_ON`) + Ablation `A0–A3` + Ground Truth độc lập `G-03`** | Cỡ mẫu mục tiêu 24–36 người (tính thăm dò); dữ liệu nghiệp vụ mô phỏng. |

---

## 6. Tài liệu tham khảo chính (References — kiểu author-year, sắp theo tên tác giả)

Brooke, J. (1996). SUS: A 'quick and dirty' usability scale. In *Usability Evaluation in Industry* (pp. 189–194). Taylor & Francis.

Burke, R. (2002). Hybrid recommender systems: Survey and experiments. *User Modeling and User-Adapted Interaction*, 12(4), 331–370.

Gajos, K. Z., Czerwinski, M., Tan, D. S., & Weld, D. S. (2006). Exploring the design space for adaptive graphical user interfaces. *Proceedings of AVI 2006*, 201–208.

Hart, S. G. (2006). NASA-Task Load Index (NASA-TLX); 20 years later. *Proceedings of the Human Factors and Ergonomics Society Annual Meeting*, 50(9), 904–908.

Hu, Y., Koren, Y., & Volinsky, C. (2008). Collaborative filtering for implicit feedback datasets. *Proceedings of IEEE ICDM 2008*, 263–272.

Jameson, A. (2008). Adaptive interfaces and agents. In *The Human-Computer Interaction Handbook* (2nd ed., pp. 433–458). Lawrence Erlbaum Associates.

Jannach, D., Lerche, L., & Zanker, M. (2018). Recommending based on implicit feedback. In *Social Information Access* (pp. 510–569). Springer.

Järvelin, K., & Kekäläinen, J. (2002). Cumulated gain-based evaluation of IR techniques. *ACM Transactions on Information Systems (TOIS)*, 20(4), 422–446.

Kang, W.-C., & McAuley, J. (2018). Self-attentive sequential recommendation. *Proceedings of IEEE ICDM 2018*, 197–206. *(Tham chiếu hướng mở rộng Future Work)*.

Matcha, W., Uzir, N. A., Gasevic, D., & Pardo, A. (2020). A systematic review of empirical studies on learning analytics dashboards: A self-regulated learning perspective. *IEEE Transactions on Learning Technologies*, 13(2), 226–245.

Ricci, F., Rokach, L., & Shapira, B. (2015). *Recommender Systems Handbook* (2nd ed.). Springer.

Shneiderman, B. (2020). Human-centered AI: Reliable, safe & trustworthy. *International Journal of Human–Computer Interaction*, 36(6), 495–504.

Tintarev, N., & Masthoff, J. (2015). Explaining recommendations: Design and evaluation. In *Recommender Systems Handbook* (pp. 353–382). Springer.

Verbert, K., Duval, E., Klerkx, J., Govaerts, S., & Santos, J. L. (2013). Learning analytics dashboard applications. *American Behavioral Scientist*, 57(10), 1500–1509.

> **Ghi chú trích dẫn:** toàn văn tài liệu dùng kiểu **author-year** nhất quán (không đánh số); danh mục sắp theo bảng chữ cái tên tác giả. Không bổ sung tài liệu tham khảo nào chưa được xác minh.
