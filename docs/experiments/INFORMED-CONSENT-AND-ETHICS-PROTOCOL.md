# Tài liệu Đạo đức Nghiên cứu & Phiếu Đồng thuận (Informed Consent & Ethics Protocol — Phase 3.5)

## 1. Nguyên tắc Đạo đức Nghiên cứu

Nghiên cứu **AdaptiveDashboardResearch** tuân thủ đầy đủ 5 nguyên tắc đạo đức khi thực nghiệm với người tham gia (sinh viên, giảng viên, lãnh đạo):

1. **Đồng thuận tự nguyện trên cơ sở đầy đủ thông tin (Informed Consent):** Người tham gia chỉ bị ghi nhận hành vi tương tác sau khi đã đọc rõ mục đích nghiên cứu và bấm xác nhận đồng ý.
2. **Tối thiểu hóa dữ liệu (Data Minimization):** Chỉ thu thập các sự kiện tương tác giao diện (`VIEW`, `CLICK`, `FILTER`, `PIN`, `HIDE`, `MOVE`, `RESIZE`, `SEARCH`), phản hồi đánh giá widget/đề xuất, thời gian hoàn thành tác vụ và câu trả lời khảo sát `SUS`/`NASA-TLX`/`Trust`. **Tuyệt đối không thu thập** mật khẩu, nội dung cá nhân nhạy cảm hay dữ liệu ngoài phạm vi Dashboard.
3. **Ẩn danh hóa (Anonymization):** Toàn bộ dữ liệu xuất phân tích (`M10 CSV`, `data/processed/*.csv`) chỉ sử dụng mã ẩn danh (`ParticipantCode` trong `ExperimentSubjectMappings`), tách biệt hoàn toàn khỏi họ tên/email thật.
4. **Quyền từ chối và rút lui bất kỳ lúc nào (Right to Opt-out / Withdraw):** Người tham gia có thể từ chối tham gia ngay từ đầu hoặc tắt ghi nhận bất kỳ lúc nào trong quá trình sử dụng mà không chịu bất kỳ ảnh hưởng nào đến điểm số hay công việc.
5. **Minh bạch dữ liệu nghiệp vụ:** Toàn bộ dữ liệu điểm số, lớp học, sinh viên nguy cơ trong môi trường demo/thực nghiệm là **dữ liệu giả lập phục vụ nghiên cứu**, không sử dụng hồ sơ đào tạo thật của cá nhân khi chưa có phép bằng văn bản.

---

## 2. Cơ chế Thực thi Kỹ thuật (Technical Enforcement — Đã triển khai ở Giai đoạn 1)

| Lớp hệ thống | Cơ chế kiểm soát đạo đức | File triển khai |
|---|---|---|
| **Backend API** | Endpoint `PUT/POST /api/auth/consent` cho phép người dùng tự bật/tắt `ResearchConsent` và đồng bộ `ExperimentSubjectMappings.ConsentVerified`. | `backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs` |
| **Backend Tracking Gate** | `InteractionsController.LogEvent` và `LogBatch` kiểm tra `user.ResearchConsent` trước khi xử lý; nếu `false` → trả về `consentSkipped = true, recordedCount = 0`, **không ghi `UserInteractions`** và **không cập nhật `UserPreferences`**. Truyền `requireResearchConsent: true` xuống `AdaptiveDashboardDomainService`. | `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs` |
| **Import mặc định an toàn** | Tài khoản import từ Excel mặc định khởi tạo `ResearchConsent = false, ResearchConsentAt = null` (không tự động đồng thuận thay người dùng). | `backend/AdaptiveDashboard.Backend/Services/ExcelImportService.cs` |
| **Frontend UI** | `ConsentModal.tsx` hiển thị phiếu đồng thuận cho người dùng chưa đồng ý, cung cấp 2 lựa chọn rõ ràng (*Đồng ý* / *Từ chối Opt-out*), và giữ nút trạng thái cố định ở góc dưới trái để rút lui bất kỳ lúc nào. `DashboardContext.logInteraction` chặn bắn event khi `!authUser?.researchConsent`. | `frontend/src/components/modals/ConsentModal.tsx`, `frontend/src/context/DashboardContext.tsx` |

---

## 3. Quy trình Xử lý Khi Người tham gia Rút lui (Data Withdrawal SOP)

1. **Rút lui tức thời trên giao diện:** Người tham gia nhấn nút trạng thái đồng thuận ở góc dưới trái → chọn **"Từ chối / Tắt ghi nhận (Opt-out)"**. Hệ thống lập tức cập nhật `ResearchConsent = false` và ngừng mọi ghi nhận hành vi tiếp theo.
2. **Yêu cầu hủy dữ liệu đã ghi trong phiên thực nghiệm:** Nếu người tham gia yêu cầu rút toàn bộ dữ liệu đã tham gia trước khi đóng tập dữ liệu phân tích chính thức:
   - Điều phối viên đối chiếu `ParticipantCode`, đánh dấu phiên `ExperimentSessions.Status = 'ABORTED'`.
   - Loại bỏ toàn bộ bản ghi liên quan đến `ParticipantCode` đó khỏi tập xuất `MAIN` và ghi nhật ký rút lui ẩn danh (chỉ ghi tổng số người rút lui, không ghi danh tính) trong phần *Hạn chế nghiên cứu*.

---

## 3b. Chính sách Lưu trữ & Xóa Dữ liệu (Retention & Deletion Policy) — `APPROVED BY GVHD (2026-12-23)`

> **Trạng thái: `APPROVED BY GVHD (2026-12-23)`** trên `PHASE-4.3-GVHD-DECISION-PACKAGE.md` v1.1:

- **Lưu trữ trong thời gian nghiên cứu:** dữ liệu ẩn danh (`ParticipantCode`, không kèm định danh) được lưu trên PostgreSQL local + bản xuất CSV chỉ lưu trong thư mục `results/`/`data/` (đã git-ignore), chỉ phục vụ phân tích đã duyệt.
- **Sau khi bảo vệ/nghiệm thu đề tài:** Lưu trữ dữ liệu ẩn danh (`ParticipantCode`) trong **12 tháng sau ngày bảo vệ nghiệm thu** để phục vụ đối chiếu/công bố khoa học, sau đó xóa toàn bộ dữ liệu thô cấp bản ghi và chỉ giữ lại số liệu thống kê tổng hợp.
- **Dữ liệu đã công bố:** chỉ công bố kết quả tổng hợp (descriptives/kiểm định), không công bố dữ liệu cá nhân ở mức bản ghi.
- **Sự cố dữ liệu (data breach/nghi ngờ rò rỉ):** dừng thu thập → backup → đánh giá phạm vi → báo cáo GVHD theo quy trình 4C trong `PILOT-RUNBOOK.md`.

## 3c. Quyền Truy cập Dữ liệu (Data Access Policy) — `APPROVED BY GVHD (2026-12-23)`

> **Trạng thái: `APPROVED BY GVHD (2026-12-23)`** trên `PHASE-4.3-GVHD-DECISION-PACKAGE.md` v1.1:

- **Nghiên cứu viên (chủ đề tài):** toàn quyền phân tích trên dữ liệu ẩn danh `PILOT`/`MAIN` (không có khóa định danh ↔ `ParticipantCode`).
- **GVHD:** quyền xem báo cáo tổng hợp và dữ liệu ẩn danh phục vụ giám sát, kiểm tra và nghiệm thu đề tài.
- **Người tham gia:** quyền xem dữ liệu của chính mình (qua `ParticipantCode`), quyền rút lui/opt-out bất kỳ lúc nào; không ai khác ngoài 2 nhóm trên được truy cập dữ liệu thô.
- **Khóa định danh (họ tên ↔ ParticipantCode):** chỉ điều phối viên nắm giữ trong phiếu đăng ký tham gia (ngoài hệ thống), hủy **tối đa 30 ngày sau khi đóng đợt thu thập Main Study** và hoàn tất kiểm tra tính toàn vẹn dữ liệu.

---

## 4. Mẫu Phiếu Thông tin & Đồng thuận Tham gia Thực nghiệm (Bản in / Trực tuyến)

> **ĐỀ TÀI NCKH:** Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng.  
> **Mục đích:** Đánh giá hiệu quả tìm kiếm thông tin, mức độ khả dụng và sự tin tưởng của người dùng đối với các chế độ giao diện Dashboard (`D0`, `D1`, `D2`).  
> **Thời lượng dự kiến:** Khoảng 25–35 phút.  
> **Quy trình:** Bạn sẽ thực hiện các tác vụ tìm kiếm thông tin đơn giản trên dữ liệu đào tạo giả lập ở các chế độ Dashboard khác nhau, sau đó trả lời bảng khảo sát ngắn (`SUS`, `NASA-TLX`, `Trust`).  
> **Bảo mật & Tự nguyện:** Dữ liệu của bạn được mã hóa bằng mã ẩn danh (`ParticipantCode`). Việc tham gia là hoàn toàn tự nguyện; bạn có thể dừng hoặc tắt ghi nhận hành vi bất kỳ lúc nào mà không cần nêu lý do.  
>
> - `[ ]` Tôi đã đọc và hiểu rõ thông tin trên.  
> - `[ ]` Tôi tự nguyện đồng ý tham gia thực nghiệm và cho phép hệ thống ghi nhận hành vi tương tác ẩn danh phục vụ mục đích nghiên cứu khoa học.  
>
> **Mã ẩn danh (`ParticipantCode`):** `________________` — **Ngày:** `____ / ____ / 2026`
