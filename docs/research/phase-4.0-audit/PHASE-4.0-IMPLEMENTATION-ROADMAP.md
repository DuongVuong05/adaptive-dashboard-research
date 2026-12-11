# PHASE 4.0 — IMPLEMENTATION ROADMAP

Lộ trình khắc phục theo 4 giai đoạn. **Báo cáo này chỉ mô tả công việc dự kiến — không thực hiện sửa code trong đợt kiểm toán này** (theo quy tắc READ-ONLY Phase 4.0). Mỗi task ghi rõ file/method dự kiến sửa, dependency, rủi ro, test bổ sung, điều kiện nghiệm thu, ưu tiên.

---

## PHASE 1 — CORRECTNESS & SECURITY (chặn trước Pilot)

| Task | Mục tiêu | File/Method cần sửa | Mô tả thay đổi dự kiến | Dependency | Rủi ro | Test bổ sung | Điều kiện nghiệm thu | Ưu tiên |
|---|---|---|---|---|---|---|---|---|
| **P1-01** | Xóa khóa ký JWT hard-code (B-01) | `appsettings.json`, `docker-compose.yml`, `Program.cs:83-89` | Bỏ `Jwt:Key` khỏi repo; bắt buộc `JWT_SECRET`/`ADAPTIVE_JWT_KEY` từ env; fail-fast khi thiếu hoặc trùng giá trị mặc định | — | Ảnh hưởng token đang hoạt động (buộc đăng nhập lại) | Test khởi động fail khi thiếu key; test token cũ bị reject sau xoay khóa | Không còn key trong repo; app không khởi động nếu thiếu env | **P0** |
| **P1-02** | Bỏ mật khẩu admin mặc định + không ghi đè khi khởi động (B-02) | `AdminBootstrapService.cs:33-41,66-93` | Fail-fast khi thiếu `ADMIN_PASSWORD`; chỉ tạo admin khi chưa tồn tại; **không** ghi đè hash/trạng thái tài khoản đã có | P1-01 | Mất quyền admin nếu quên env → cần cơ chế khôi phục riêng | Test bootstrap idempotent; test không đổi mật khẩu sau lần đầu | Restart không đổi mật khẩu admin | **P0** |
| **P1-03** | Không log OTP/token email (B-03) | `SmtpEmailService.cs:25,263-282` | Bỏ `Console.WriteLine`/log body; bỏ OTP khỏi subject; khi SMTP thiếu → log cảnh báo KHÔNG chứa secret | — | — | Unit test không có OTP trong log message | Log không chứa OTP/link | **P0** |
| **P1-04** | HTTPS/HSTS/ForwardedHeaders (B-04) | `Program.cs:240-258`, `docker-compose.yml`, `nginx.conf` | `UseForwardedHeaders` + `UseHttpsRedirection` + HSTS ở production; cookie `Secure` đúng sau proxy | — | Cấu hình nginx hiện tại | — | Cookie có Secure; redirect hoạt động | **P0** |
| **P1-05** | Rate limiting (B-05) | `Program.cs` | `AddRateLimiter` per-IP (login/reset/otp/invitation) + giữ per-account lockout | — | — | Test 429 sau N request | Trả 429 sau ngưỡng | **P1** |
| **P1-06** | Sửa IDOR `/api/schedules` (B-16) | `SchedulesController.cs:42-62` | Fail-closed: `student == null` → 403/empty | — | Không | Integration test: STUDENT không profile → 403/empty | Student không profile không thấy dữ liệu | **P0** |
| **P1-07** | Chặn lecturer đọc transcript ngoài quan hệ (B-17) | `StudentImportController.cs:230-320` | Chỉ trả điểm của khóa học có quan hệ trực tiếp (dạy/cố vấn); cắt thông tin ngoài phạm vi | — | Ảnh hưởng UI lecturer | Test: lecturer 1 khóa chỉ thấy điểm khóa đó | Không lộ điểm khóa học ngoài quan hệ | **P1** |
| **P1-08** | Gỡ nhãn "AI"/RoleAwareSASRec sai bản chất (G-08) | `README.md:14-17`, `docs/architecture/*`, `data_cleaner.py:74-76` | README/docs mô tả đúng: "Weighted Ranking thủ công A0–A3 + POPULARITY + RECENCY_AWARE"; dữ liệu cũ mang nhãn legacy → thêm chú thích hoặc migration chuẩn hóa | — | Không | — | 100% tài liệu khớp thuật toán thực tế | **P0** |
| **P1-09** | Đồng bộ W10/W11/W14 metadata + live DB (REQ-12) | `AcademicP2Seeder.cs:758-761`, `DashboardController.cs:21-38` | Quyết định tên chuẩn; cập nhật DB live qua SQL idempotent (sau khi backup); đồng bộ preview (dùng canonical title) | Backup DB trước | Drift UI | `Gap03WidgetMetadataTests` mở rộng cho W10/W11/W14 | 3 nguồn (DB/API/FE) khớp nhau | **P1** |
| **P1-10** | Sửa LIKE/DISLIKE double-count (B-09) | `DashboardContext.tsx:697-706`, `InteractionsController.cs:664-677` | Chọn 1 kênh: LIKE/DISLIKE chỉ là explicit (bỏ khỏi interaction weights) hoặc ngược lại; document trong luận án | P1-08 | Đổi thang điểm → phải reset preference cũ | Unit test 1 click → chỉ đổi 1 score | I và E không cùng tăng 1 lần click | **P0** |
| **P1-11** | Không để UI đánh giá nhiễu implicit (B-13) | `DashboardContext.tsx:621-692`, `RecommendationCard.tsx:110,171` | Bỏ logInteraction CLICK/VIEW cho accept/reject/preview/explanation-eval; hoặc gắn `IsEvaluation=true` để lọc khi ranking | P1-10 | — | Test: accept không tăng ImplicitScore | Event đánh giá không vào I | **P1** |
| **P1-12** | Accept/Reject cập nhật explicit preference (B-11) | `RecommendationsController.cs:351-376,533-553` | Accept → +ΔE, Reject → −ΔE (clamp [-3,3]); lưu `RecommendationFeedback` như hiện tại | P1-10 | Thay đổi hành vi ranking D2 | Unit + integration test | E phản ánh accept/reject | **P1** |
| **P1-13** | Kiểm thử Ranking & RBAC trên DB test riêng bắt buộc (B-10) | 8 lớp test (fallback), `TestInfrastructureFixtureHelper.cs` | Fail-fast khi env var trống; thống nhất 1 tên biến; kiểm tra tên DB chứa "test"; CI script chạy với DB cô lập | — | Một số test cũ fail trên DB sạch (T10) | — | `dotnet test` không env var → fail ngay, không ghi DB thật | **P0** |

## PHASE 2 — EXPERIMENT FUNCTIONALITY

| Task | Mục tiêu | File/Method | Mô tả | Dependency | Rủi ro | Test | Nghiệm thu | Ưu tiên |
|---|---|---|---|---|---|---|---|---|
| **P2-01** | Server kiểm soát điều kiện thực nghiệm (B-06) | `ExperimentsController.cs:236-287` | Bỏ phase/order từ client (hoặc chỉ chấp nhận với role researcher); server gán theo Latin Square theo ParticipantCode; lưu `ConditionSequenceIndex` | — | Dữ liệu session cũ không hợp lệ | Integration test order gán đúng | Client không đổi được điều kiện | **P0** |
| **P2-02** | Gắn ExperimentSessionId vào interaction/recommendation (B-07c) | `BehaviorAndPreferenceEntities.cs`, `InteractionsController.cs`, `RecommendationsController.cs` | Thêm cột + migration; server tự điền từ session active của user | P2-01 | Migration DB | Test interaction có session | Mọi hành vi quy kết được về condition | **P0** |
| **P2-03** | D1 ẩn RecommendationCard; D2 hiện (B-07a) | `DashboardGrid.tsx:877` | Render card chỉ khi `dashboardMode === 'D2'` | — | Không | E2E test | D1 không thấy gợi ý thích ứng | **P0** |
| **P2-04** | D2 Learning Phase + áp dụng ranking tự động (B-07b, G-10) | `DashboardController.cs` (layout D2), `RecommendationEngineService` | Phase học 3-5 phút → đóng băng profile → tạo layout D2 từ ranking (hoặc giữ nguyên nếu user đã Accept); theo thiết kế D2 hai pha của Phase 3.7/3.8A | P2-02, P1-12 | Đổi bản chất D2 — cần GVHD chốt | Test profile freeze | D2 tự thích ứng sau Learning Phase | **P1** |
| **P2-05** | D2 có/không Explanation thành điều kiện độc lập (G-04) | `RecommendationsController.cs`, `RecommendationCard.tsx` | Khi `ShowExplanations=false`: backend không trả `reason` (hoặc trả rỗng) + không ghi explanation vào batch đó | — | Thiết kế within/between-subject cần GVHD quyết | Test API không trả reason | 2 biến thể khác nhau về dữ liệu | **P1** |
| **P2-06** | CorrectAnswer server-side + đo lường khách quan (B-08) | `ExperimentEntities.cs`, `ExperimentsController.cs:317-486`, `ExperimentModal.tsx` | Bảng task có `CorrectAnswer`; server so đối chiếu kết quả; server đo duration (start/end server-side); đếm click thật | P2-01 | Đổi API contract | Test success do server tính | Không còn client-trusted IsSuccessful | **P0** |
| **P2-07** | Tách SatisfactionScore khỏi TrustScore (GAP-07) | `ExperimentsController.cs:994-997` | `SatisfactionScore` = giá trị riêng (VD trung bình SUS hoặc khảo sát riêng); không copy Trust | — | — | Test | 2 trường độc lập | **P1** |
| **P2-08** | Hoàn thiện task 4/4/4 (G-09) | `AcademicP2Seeder.cs:738-741` | Seed LEA-T2/T3, STU-T3/T4 + dữ liệu nghiệp vụ cho tài khoản nghiên cứu + sinh viên nguy cơ cho W08 | — | — | Test task đủ cho 3 role | 4 task/role hoạt động | **P0** |
| **P2-09** | Tách PILOT/MAIN triệt để (G-05) | `ExperimentsController.cs:1704-1748`, `data_extractor.py:273-297` | Lọc phase cho mọi stats; Python extract phase; CSV feedbacks có phase | — | — | Test filter phase | Không trộn Pilot/Main ở mọi báo cáo | **P1** |
| **P2-10** | UI trang hồ sơ sở thích + lịch sử layout | frontend | Tách tab Preference/History từ drawer thành trang riêng; thêm trang lịch sử layout (version list + view) | — | Không | — | Xem được P/I/E chi tiết + lịch sử layout | **P2** |
| **P2-11** | Sửa validator Python business key survey (bug) | `data_validator.py:250` | Business key = `["ExperimentSessionId","EvaluatedCondition"]` | — | — | Unit test validator với dataset 3-condition | Không báo duplicate sai | **P2** |

## PHASE 3 — SCIENTIFIC EVALUATION

| Task | Mục tiêu | File | Mô tả | Dependency | Rủi ro | Test | Nghiệm thu | Ưu tiên |
|---|---|---|---|---|---|---|---|---|
| **P3-01** | Ground truth độc lập (G-03) | `ai-service/evaluation/` + docs | Quy trình gán nhãn relevance độc lập (chuyên gia/task objective); cutoff thời gian học/đánh giá; tách biệt hoàn toàn khỏi tín hiệu ranking | GVHD chốt quy trình | Chi phí gán nhãn | Unit test nhãn độc lập | Nhãn không suy từ chính tín hiệu | **P0** |
| **P3-02** | NDCG@k, Precision@k (K=3,5) (G-01) | `scripts/evaluate_ablation_offline.py` (mới) | Dùng ranking_dataset + nhãn P3-01 | P3-01 | — | Golden dataset test | Kết quả tái lập được | **P0** |
| **P3-03** | Thống kê suy luận (G-02) | `scripts/analyze_experiment_stats.py` (mới) | Mean, SD, 95% CI, effect size, paired t-test/Wilcoxon (+Holm-Bonferroni) cho RQ1-RQ4 | P3-01, dữ liệu Pilot | N nhỏ ở Pilot | Unit test từng công thức | Output bảng + biểu đồ | **P0** |
| **P3-04** | Acceptance Rate + bảng tổng hợp | backend metrics + Python | Đã có một phần; chuẩn hóa định nghĩa + cột phase | P2-09 | — | — | Báo cáo chuẩn | **P1** |
| **P3-05** | Pipeline xuất biểu đồ | `data_exporter.py` | matplotlib/altair charts (bar, boxplot, line) | P3-03 | — | — | Có biểu đồ trong report | **P2** |

## PHASE 4 — DOCUMENTATION & EXPERIMENTS

| Task | Mục tiêu | File | Mô tả | Dependency | Rủi ro | Nghiệm thu | Ưu tiên |
|---|---|---|---|---|---|---|---|
| **P4-01** | README + docs/research chuẩn hóa | `README.md`, `docs/` | Mô tả thuật toán thật (A0–A3/POPULARITY/RECENCY_AWARE), định nghĩa D0/D1/D2 thống nhất 1 nguồn (đề cương) | P1-08 | — | Không còn mâu thuẫn định nghĩa | **P1** |
| **P4-02** | Viết thuật toán chuẩn cho Chương 3 | `docs/research/*` | Đặc tả toán học đầy đủ: R/I/E, chuẩn hóa, trọng số, decay, tie-break, kèm bằng chứng code | P1-10..12 | — | Khớp 100% code | **P1** |
| **P4-03** | Pilot 5–8 người | vận hành | Sau khi P1 + P2-01..08 xong; thu thập dữ liệu, sửa lỗi Pilot | Tất cả P1/P2 | — | Dữ liệu đủ cặp D0+D1+D2 | **P0** (sau P1/P2) |
| **P4-04** | Khóa phiên bản | Git | Commit toàn bộ + tag `pilot-1.0`; backup DB trước Pilot | — | — | Tag tồn tại | **P0** |
| **P4-05** | Main 24–36 | vận hành | Sau Pilot + sửa lỗi + khóa phiên bản | P4-03/04 | — | — | **P2** |

---

## GHI CHÚ QUAN TRỌNG

1. **Không task nào ở trên được thực hiện trong Phase 4.0 này** — đây là kế hoạch đề xuất; chờ phê duyệt (GVHD/người quản lý) trước khi chuyển sang Phase 4.1.
2. Các thay đổi liên quan D2 (P2-04, P2-05) và ground truth (P3-01) **phải có quyết định học thuật từ GVHD** (đã được Phase 3.8A đặt thành DEC-01..06 nhưng chưa được duyệt).
3. Trước mọi thay đổi DB live: backup + ghi lại trạng thái (Phase 3.8 đã làm với test DB cô lập).
4. Ưu tiên P0 = chặn trước khi có bất kỳ người dùng thật nào chạm hệ thống.
