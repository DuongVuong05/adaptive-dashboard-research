# PHASE 4.0 — BUG & GAP REGISTER

Đánh số thống nhất toàn bộ hệ thống báo cáo Phase 4.0. Tất cả mục này đã được **xác nhận bằng đọc mã nguồn** (file:line); các nghi vấn chưa xác minh được ghi rõ.

---

## 1. BUGS (30)

### 1.1 CRITICAL (2)

| ID | Module | File:Line | Vấn đề | Tác động | Nguyên nhân | Khắc phục |
|---|---|---|---|---|---|---|
| **B-01** | Auth | `appsettings.json:14`; `docker-compose.yml:44`; `Program.cs:83-89`; `AuthController.cs:911-949` | Khóa ký JWT HMAC hard-code trong repo (chỉ kiểm tra độ dài ≥32B). Lecturer user ID bị lộ qua API (`AcademicController.cs:340`, `SchedulesController.cs:126,193`) | Giả mạo token bất kỳ user nào biết GUID; vượt cả OTP admin | Không ép `JWT_SECRET` từ env; fallback mặc định được commit | Bắt buộc env secret, fail-fast khi dùng giá trị mặc định; xoay khóa; xóa khỏi repo |
| **B-02** | Auth/Seed | `AdminBootstrapService.cs:13,33-41,66-93`; `AcademicP2Seeder.cs:89` | Mật khẩu admin mặc định hard-code; mọi lần khởi động đều **ghi đè** hash mật khẩu admin + ép ACTIVE + gán ADMIN | Chiếm quyền admin (kết hợp B-03 = full chain); mất mọi thay đổi mật khẩu thủ công | Seeder chạy unconditionally, thiết kế bootstrap "đồng bộ" mật khẩu | Không mật khẩu mặc định (fail-fast); chỉ bootstrap khi chưa có admin; không ghi đè tài khoản đã tồn tại |

### 1.2 HIGH (8)

| ID | Module | File:Line | Vấn đề | Tác động | Khắc phục |
|---|---|---|---|---|---|
| **B-03** | Email/Auth | `SmtpEmailService.cs:25,263-282`; `docker-compose.yml:55-56` | OTP nằm trong subject email; khi SMTP chưa cấu hình (mặc định compose) toàn bộ body email (chứa OTP + link reset/invitation) được `LogInformation` + `Console.WriteLine` | Ai đọc log lấy OTP/link còn hạn → chiếm tài khoản | Bỏ log body; bắt buộc SMTP ở production; OTP không vào subject |
| **B-04** | Transport | `Program.cs:240-258`; `AuthController.cs:953-964`; `docker-compose.yml:41,61` | Không `UseHttpsRedirection`/HSTS/ForwardedHeaders; cookie `Secure=Request.IsHttps` → false trên HTTP; JWT trả trong body JSON | Chặn bắt token/cookie trên HTTP; cookie không Secure sau proxy TLS | Thêm HTTPS/HSTS/ForwardedHeaders; cấu hình proxy chuẩn |
| **B-05** | Auth | `AuthController.cs:100-126,466-770` (không `AddRateLimiter` toàn repo) | Không rate limiting IP/global; khóa tài khoản 5 lần sai/15 phút có thể bị kẻ tấn công dùng để **khóa người khác**; endpoint ẩn danh không giới hạn | Credential stuffing; DoS khóa tài khoản; email-bomb; brute-force token | `AddRateLimiter` per-IP + per-account; CAPTCHA |
| **B-06** | Experiment | `ExperimentsController.cs:245-266,371-383,623-643`; `ExperimentModal.tsx:157-163` | Phase/condition/order đều do **client tự chọn**; không Latin Square, không counterbalancing, không random hóa; không kiểm tra điều kiện đúng thứ tự | Dữ liệu thực nghiệm không kiểm soát được; không thể kết luận khoa học | Server gán điều kiện (Latin Square theo participant); từ chối giá trị client |
| **B-07** | D0/D1/D2 | (a) `DashboardGrid.tsx:877` — RecommendationCard render ở **D1** lẫn D2; (b) `DashboardController.cs:258-272` — baseline D2 = D1 (RolePriorityOrder), ranking chỉ áp khi user Preview→Accept, không Learning Phase; (c) `BehaviorAndPreferenceEntities.cs:8-49` — interaction không có `ExperimentSessionId` | (a) điều kiện D1 bị nhiễm gợi ý thích ứng; (b) D2 không "thích ứng" thực chất; (c) không quy kết được hành vi về điều kiện | (a) chỉ render card khi mode D2; (b) D2 tự áp dụng ranking sau Learning Phase (profile freeze); (c) thêm FK session + ghi từ server |
| **B-08** | Experiment | `ExperimentModal.tsx:418,440-448,1022-1025`; `ExperimentsController.cs:385-393` | `isSuccessful: true` luôn đúng từ frontend; `clickCount` chỉ tăng khi gõ ghi chú; duration do client đo; **không có `CorrectAnswer` server-side** | Chỉ số task success không khách quan — phá hỏng toàn bộ đánh giá hiệu quả | Server-side CorrectAnswer (GAP-06 Phase 3.7 đã ghi); server đo duration; đếm click thật |
| **B-09** | Preference | `DashboardContext.tsx:697-706`; `InteractionsController.cs:673-674`; `PreferencesController.cs:179-185` | 1 cú LIKE/DISLIKE gửi **2 request**: implicit (+3/−3) VÀ explicit (+3/−3) → tín hiệu bị tính 2 lần | Bóp méo mô hình S=0.4R+0.4I+0.2E; không còn phân biệt implicit/explicit | FE chỉ gửi 1 kênh theo thiết kế; tách hẳn LIKE/DISLIKE khỏi interaction event |
| **B-10** | Tests | 8 lớp test (≈94 methods) fallback connection string DB thật khi thiếu `ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION` | Chạy `dotnet test` mặc định **ghi dữ liệu vào DB thật** (đã từng xảy ra — P8 report); gated tests skip âm thầm tạo PASS giả | Fail-fast khi env var trống; thống nhất 1 tên biến; bắt buộc tên DB chứa "test" |

### 1.3 MEDIUM (12)

| ID | Module | File:Line | Vấn đề | Tác động | Khắc phục |
|---|---|---|---|---|---|
| **B-11** | Preference | `RecommendationsController.cs:351-376,533-553` | Accept/Reject recommendation **không cập nhật** `UserPreference` (ExplicitScore) — trong khi mô hình nghiên cứu xem Accept/Reject là explicit feedback | E không phản ánh quyết định người dùng; D2 không học từ accept/reject | Accept → +E, Reject → −E (hoặc bản ghi feedback riêng có trọng số) |
| **B-12** | Layout | `RecommendationsController.cs:501-574` | Reject sau Accept chỉ đổi status — layout `AI_ADAPTATION` **vẫn active**; không có undo cho quyết định | Trạng thái mâu thuẫn: REJECTED nhưng layout vẫn áp dụng | Reject sau accept → hoàn tác layout về parent; thêm endpoint undo quyết định |
| **B-13** | Interaction | `DashboardContext.tsx:621-664`; `RecommendationCard.tsx:110,171` | Chính UI đánh giá (preview→VIEW +0.1, accept/reject→CLICK +1, đánh giá explanation→CLICK +1) **làm nhiễu** tín hiệu implicit nó đang đo | Tương quan giả: widget được reject lại tăng hạng vì +1 CLICK | Không log interaction cho hành động đánh giá; hoặc gắn nhãn loại trừ |
| **B-14** | Preference | `PreferencesController.cs:91-93` vs `:230-233` | 2 "reset" không tương đương: `/preferences/reset` xóa cả I lẫn E; feedback RESET chỉ xóa E | Hành vi không nhất quán, khó lý giải trong luận án | Thống nhất 1 semantic; document rõ |
| **B-15** | Auth | `AuthController.cs:523-526,636-639` | Accept-invitation và reset-password chỉ kiểm tra length ≥ 8 — **bỏ qua policy Identity** (digit/upper/lower/symbol) | Mật khẩu yếu (`aaaaaaaa`) được chấp nhận | Dùng validator của Identity |
| **B-16** | IDOR | `SchedulesController.cs:42-62` | STUDENT **không có profile** (`student == null`) → `GET /api/schedules` trả **toàn bộ** thời khóa biểu (fail-open) | Lộ lịch học, lớp, giảng viên toàn trường | Fail-closed: trả 403/empty khi không có profile |
| **B-17** | BOLA | `StudentImportController.cs:230-320` | Lecturer dạy 1 khóa (hoặc cố vấn lớp) đọc **toàn bộ transcript** mọi khóa học + thông tin cá nhân sinh viên | Over-exposure dữ liệu sinh viên | Chỉ trả dữ liệu khóa học có quan hệ trực tiếp |
| **B-18** | Auth | `AuthController.cs:610-616,728-746` | Token reset/invitation đặt trong URL query string | Leak qua history/referer/log trước khi dùng | Fragment hash hoặc POST |
| **B-19** | Auth | `TokenRevocationService.cs:16-62`; `AuthController.cs:628-669,895` | Revocation in-memory (mất khi restart); reset mật khẩu **không revoke** JWT cũ; không refresh token; switch-role cấp 12h | Token đánh cắp sống 8-12h sau khi đổi mật khẩu | Bảng revoked-token / SecurityStamp check; JWT ngắn + refresh |
| **B-20** | Ranking | `RecommendationEngineService.cs:242-248` | RECENCY_AWARE: chưa tương tác → `decayFactor=0` (= decay vô hạn) — không phân biệt "chưa dùng" với "dùng từ rất lâu" | Widget mới bị phạt ngang widget bỏ quên 1 triệu ngày | decayFactor=1 khi không có timestamp |
| **B-21** | Ranking | `RecommendationEngineService.cs:150-158,256-260` | Thiếu explicit feedback → E=0.5 cố định, **không chuẩn hóa lại** trọng số → mọi widget nhận +0.10 nền, tổng trọng hiệu dụng 0.8 | Điểm tuyệt đối bị thổi phồng; thiếu E khác biệt không đáng kể so với E trung lập | Renormalize α/(α+β) khi E thiếu, hoặc bỏ số hạng E |
| **B-22** | Experiment | `ExperimentsController.cs:938-939` | Survey lưu cả `UserId` lẫn `ParticipantCode`; Python extractor cũng chọn cả 2 cột | Giả danh bị phá một phần | Bỏ UserId khỏi bảng survey (chỉ giữ mapping) |

### 1.4 LOW (8)

| ID | Module | File:Line | Vấn đề | Tác động | Khắc phục |
|---|---|---|---|---|---|
| **B-23** | Preference | `InteractionsController.cs:647-654` vs `RecommendationEngineService.cs:256-260` | `PreferenceScore` hiển thị (0.5I+0.5E) **khác** công thức ranking (0.4R+0.4I+0.2E) — 2 thang đo | Người dùng/nhà nghiên cứu so sánh nhầm | Ghi rõ 2 khái niệm trong UI + luận án |
| **B-24** | Widget | `WidgetRenderer.tsx:869-1040` | W15 không có bảng `Tasks`/endpoint backend — frontend tự tổng hợp | Không có logic ưu tiên thật; khó tái lập | Thêm bảng Task + endpoint theo vai trò |
| **B-25** | Frontend | `interactionService.ts:10-23`; `layoutService.ts:11-20`; `preferenceService.ts:5-15`; `DashboardContext.tsx:789` | Service trả "success giả"/null khi backend lỗi; fallback mock âm thầm; `errorMessage` không ai hiển thị | Mất dữ liệu nghiên cứu mà UI vẫn "xanh"; lỗi backend nhìn như "không có dữ liệu" | Propagate lỗi; hiển thị banner; không fake success |
| **B-26** | Business | `StudentImportController.cs:251-267` | "TB lớp" tính từ query đã lọc về 1 sinh viên → hiển thị điểm của chính sinh viên đó | Dữ liệu W10 sai ngữ nghĩa | Query TB lớp riêng trước khi lọc |
| **B-27** | Layout | `DashboardController.cs:510-531` | Save thủ công: clamp từng trục, **không kiểm tra chồng lấn / PosX+Width≤12**; pin không được bảo vệ | Layout vỡ; widget pin bị thay đổi trái thiết kế | Validate bound + overlap; chặn unpin widget đã pin |
| **B-28** | Interaction | `InteractionsController.cs:154-175,249-299` | Duplicate guard chỉ khi có `ClientSequence`; không unique index DB → race ghi trùng | Event trùng làm sai I | Unique index (UserId, SessionId, ClientSequence) |
| **B-29** | RBAC | `RecommendationsController.cs:99-104` vs `:200`; `InteractionsController.cs:130` | ADMIN map→LEADERSHIP ở preview/accept/layout/preference nhưng **không** ở ranking feed/interaction → ADMIN nhận batch rỗng + 403 tương tác | Trải nghiệm/权限 không nhất quán cho ADMIN | Thống nhất 1 chính sách (map hoặc cấp permission ADMIN) |
| **B-30** | Data | `AcademicP2Seeder.cs:91-780`; `Program.cs:244-255` | Seeder chạy mọi lần khởi động, tạo dữ liệu học thuật giả và UPDATE tên widget bằng raw SQL; dữ liệu giả **không phân biệt được** với dữ liệu thật | Dữ liệu báo cáo bị trộn demo; khởi động là hành động ghi DB | Gate seeding theo env (`SEED_DEMO_DATA=true`); đánh dấu IsDemo trên bản ghi |

---

## 2. RESEARCH GAPS (12) — chưa triển khai, cần cho luận án

| ID | Gap | Bằng chứng | Ảnh hưởng giai đoạn |
|---|---|---|---|
| **G-01** | Không có code NDCG@k/Precision@k/MRR@k | grep toàn repo; `docs/phase-3.8/PHASE-3.8A-REPORT.md:47` tự ghi | GĐ3 |
| **G-02** | Không có thống kê suy luận (t-test/Wilcoxon/CI 95%/effect size) | Không có code; numpy/scipy khai báo không dùng | GĐ3 |
| **G-03** | Ground truth là heuristic suy từ chính tín hiệu (accept/explicit/interaction/pin) — vòng lặp chứng minh; không nhãn độc lập, không cutoff thời gian | `data_cleaner.py:345-362` | GĐ3 |
| **G-04** | "D2 không Explanation" chỉ ẩn UI (`ShowExplanations`) — ranking/layout/preview giống hệt; API vẫn trả+lưu reason; chưa phải điều kiện thực nghiệm độc lập | `RecommendationCard.tsx:356`; `ExperimentEntities.cs:31` | GĐ2 |
| **G-05** | Phase filter không triệt để: `recommendationStats`/`interactionStats` bỏ qua phase; Python không extract `ExperimentPhase` | `ExperimentsController.cs:1704-1748`; `data_extractor.py:273-297` | GĐ2/GĐ3 |
| **G-06** | Explanation là template heuristic, không phải phân rã đóng góp feature | `RecommendationEngineService.cs:262-277` | Chương 3 |
| **G-07** | `ai-service` không chứa ML (không model/training/inference/checkpoint); backend không gọi nó | 6 file data-pipeline; grep backend | Chương 3 |
| **G-08** | README còn ghi "thuật toán AI"/"Role-aware Adaptive Dashboard"; dữ liệu cũ mang nhãn `RoleAwareSASRec` (session seed `EXP_P001`, backup SQL, `data_cleaner.py:74-76`) | `README.md:14-17` | GĐ1/GĐ4 |
| **G-09** | Bộ task 4/4/4 chưa đủ: thiếu LEA-T2, LEA-T3, STU-T3, STU-T4 | `PHASE-3.7-ROLE-TASK-CATALOG.md:66`; `AcademicP2Seeder.cs:738-741` chỉ thêm LEAD_T1/T2, STU_T1/T2 | GĐ2 |
| **G-10** | Chưa có D2 Learning Phase (3-5 phút làm quen, đóng băng profile trước Evaluation) | `docs/PHASE-3.7-EXPERIMENT-PROTOCOL-PROPOSAL.md:28-36` (đề xuất) — không có code | GĐ2 |
| **G-11** | Chưa có dữ liệu người thật: 0 người có đủ cặp D0+D1+D2; Pilot chưa tổ chức | `results/P8-DATA-QUALITY-REPORT.md:59` | GĐ4 |
| **G-12** | Chưa khóa phiên bản: toàn bộ dự án untracked, chỉ 1 commit ban đầu | `git status` | GĐ4 |

---

## 3. NGHI VẤN CHƯA XÁC MINH (NOT VERIFIED)

| ID | Nghi vấn | Lý do chưa xác minh |
|---|---|---|
| NV-01 | Nội dung 2 file backup SQL trong cây nguồn (có thể chứa hash mật khẩu + dữ liệu cá nhân) | Chưa đọc nội dung theo nguyên tắc không lộ dữ liệu nhạy cảm |
| NV-02 | Giá trị `.env` thật có override mọi default không an toàn hay không | Không đọc secret |
| NV-03 | Live database hiện tại có metadata W12/W13/W15 đã sửa chưa | Phase 3.8D chỉ sửa test DB cô lập; không kết nối DB theo quy tắc read-only |
| NV-04 | Test suite chạy end-to-end có PASS không (65/65 như Phase 3.8D ghi) | Không chạy test vì nguy cơ ghi DB thật (B-10) |
| NV-05 | Behavior cookie SameSite/CSRF trên môi trường production thực | Chưa deploy/không có bằng chứng vận hành |
| NV-06 | Có lịch trình tự động chạy pipeline Python ngoài repo không | Không có scheduler trong repo; không kiểm tra được ngoài repo |

---

## 4. BẢNG ĐỐI CHIẾU ID (tham chiếu chéo giữa các báo cáo)

| ID tại báo cáo khác | ID chuẩn (register) | Báo cáo nguồn |
|---|---|---|
| SEC-01 | B-16 | Security Audit |
| SEC-02 | B-17 | Security Audit |
| SEC-03 | B-29 (một phần) | Security Audit |
| SEC-04 | B-01 | Security Audit |
| SEC-05 | B-02 | Security Audit |
| SEC-06 | B-03 | Security Audit |
| SEC-07 | B-04 | Security Audit |
| SEC-08 | B-05 | Security Audit |
| SEC-09 | B-15 | Security Audit |
| SEC-10 | B-19 | Security Audit |
| SEC-11 | (mục riêng trong Security Audit) | Security Audit |
| SEC-12 | B-18 | Security Audit |
| BW-01 | B-16 | Business Workflow Audit |
| BW-02 | B-26 | Business Workflow Audit |
| BW-03/BW-04 | B-30 (liên quan) | Business Workflow Audit |
| BW-05/BW-06 | B-25 | Business Workflow Audit |
| BW-07 | (mục riêng: workflow gap) | Business Workflow Audit |
| BW-09 | B-08 | Business Workflow Audit |
| BW-10 | B-11, B-12 | Business Workflow Audit |
| BW-11 | B-02 | Business Workflow Audit |
| AL-01 | (mục riêng trong Algorithm Audit — clamp MatchPercentage 50..99, liên quan B-21) | Algorithm Audit |
| AL-02..AL-07 | (mục riêng trong Algorithm Audit) | Algorithm Audit |
| T-01..T-18 | (khoảng trống test) | Test Coverage Audit |
| G-01..G-12 | (research gaps) | Register này |
