# PHASE 4.1 – BÁO CÁO KHẮC PHỤC BẢO MẬT & TOÀN VẸN DỮ LIỆU (SECURITY & DATA INTEGRITY REMEDIATION)

**Dự án:** Adaptive Dashboard Research  
**Đề tài:** Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng  
**Phiên bản báo cáo:** v2 (cập nhật sau đợt xác minh độc lập & kiểm thử lại, 2026-12-09)  
**Thời điểm hoàn tất đợt 1:** 2026-12-09 08:58 UTC+7 — **Thời điểm xác minh & kiểm thử lại (đợt 2):** 2026-12-09 (sau 10:00 UTC+7)  
**Cơ sở đối chiếu:** Bộ báo cáo kiểm toán Phase 4.0 (`docs/research/phase-4.0-audit/`) — Security Audit, Bug & Gap Register, Implementation Roadmap, Final Readiness Report.  
**Nguyên tắc tuân thủ:** Không kết nối/ghi live DB `adaptive_dashboard_db`, không chạy migration trên live DB, không in bất kỳ secret/password/OTP/token nào ra terminal/báo cáo, không triển khai SASRec, không thay đổi thiết kế giao diện frontend, không thao tác Git (`commit`/`push`/`reset`/`checkout`/`stash`), không ghi đè/xóa thay đổi đang tồn tại.

---

## 1. DANH SÁCH LỖI P0 ĐÃ XÁC NHẬN & XỬ LÝ

| Mã Roadmap | Mã Bug (4.0) | Mức độ | Mô tả lỗi | Trạng thái sau Phase 4.1 |
|---|---|---|---|---|
| **P1-01** | B-01 / SEC-04 | **CRITICAL** | Khóa ký JWT hard-code trong `appsettings.json` và `docker-compose.yml` | **PASS** *(đã sửa, xác minh & regression test; đợt 2 bổ sung đồng bộ 7 file test còn dùng khóa cũ)* |
| **P1-02** | B-02 / SEC-05 | **CRITICAL** | Mật khẩu admin mặc định hard-code và bị ghi đè mỗi lần khởi động | **PASS** *(đã sửa, xác minh & regression test)* |
| **P1-03** | B-03 / SEC-06 | **HIGH** | OTP nằm trong subject email; body chứa OTP/reset link bị ghi ra log khi SMTP trống | **PASS** *(đã sửa, xác minh & regression test)* |
| **P1-06** | B-16 / SEC-01 | **MEDIUM** | IDOR `GET /api/schedules`: tài khoản `STUDENT` thiếu profile nhận toàn bộ thời khóa biểu (fail-open) | **PASS** *(đã sửa fail-closed & có integration test)* |
| **P1-10** | B-10 | **HIGH** | 8 lớp test fallback trực tiếp về `adaptive_dashboard_db` khi thiếu biến môi trường test DB | **PASS** *(100% fallback đã loại bỏ; fail-closed allowlist; đợt 2 chứng minh thực nghiệm fail-closed)* |
| **P1-13** | B-09 / B-11 | **HIGH** | `LIKE`/`DISLIKE` bị tính trùng 2 lần (cả `ImplicitScore` và `ExplicitScore`); `Accept`/`Reject` không cập nhật `ExplicitScore` | **PASS** *(đã sửa tách tín hiệu & idempotent; công thức A3 và trọng số giữ nguyên)* |
| **P1-08** | G-08 | **P0 Doc** | `README.md` và tài liệu kiến trúc mô tả sai lệch về "thuật toán AI" / `Role-aware SASRec` | **PASS** *(đợt 2 bổ sung: 4 nhãn "AI" trong `frontend-design.md`, tên khóa học/bài tập demo chứa "SASRec", comment mã nguồn, ghi chú trạng thái 2 design doc; báo cáo lịch sử giữ nguyên)* |

---

## 2. NGUYÊN NHÂN GỐC

1. **P1-01 (JWT):** Trước Phase 4.1, `appsettings.json` và `docker-compose.yml` có khóa ký mặc định, thiếu cơ chế fail-fast từ chối khóa bị lộ. *(Đợt 2: 7 file test vẫn còn hằng số chép nguyên khóa cũ đã lộ — đã đồng bộ sang `TestOnlyJwtKey`.)*
2. **P1-02 (Admin Bootstrap):** `AdminBootstrapService` từng đặt mật khẩu mặc định và ghi đè lại `PasswordHash` của admin hiện hữu mỗi lần khởi động.
3. **P1-03 (OTP/Reset Log):** `SmtpEmailService` đưa OTP vào subject và ghi nguyên nội dung HTML email ra log/console khi thiếu cấu hình SMTP.
4. **P1-06 (IDOR Student):** Trong `SchedulesController.GetSchedules` (`SchedulesController.cs:42-63`), mệnh đề lọc `query.Where(s => s.AcademicClassId == student.AcademicClassId)` nằm trong `if (student != null)` nên khi `student == null` truy vấn chạy không có filter.
5. **P1-10 (Test DB Safety):** 8 file test cũ dùng toán tử `??` trỏ thẳng về `Database=adaptive_dashboard_db` — `dotnet test` mặc định có thể ghi dữ liệu vào DB thật.
6. **P1-13 (Preference Signal Integrity):** `DashboardContext.giveWidgetFeedback` gửi đồng thời cả `logInteraction(feedback, code)` lẫn `preferenceService.submitFeedback`, trong khi `InteractionsController.UpdatePreferenceScoreAsync` cũng cộng `+3/−3` cho `LIKE`/`DISLIKE` vào `ImplicitScore`; đồng thời `RecommendationsController.AcceptRecommendation`/`RejectRecommendation` không cập nhật `UserPreferences.ExplicitScore`.
7. **P1-08 (Misleading Labels):** `README.md` (dòng 14–24), `docs/architecture/frontend-design.md` (4 nhãn "AI"), tên khóa học/bài tập demo `Trí tuệ nhân tạo (SASRec)`, comment mã nguồn và 2 design doc mô tả SASRec như mục tiêu đang hiện hữu — trong khi thuật toán thực tế là **Role-aware Hybrid Weighted Ranking (A3)**.

---

## 3. FILE VÀ METHOD ĐÃ SỬA / XÁC MINH

### A. Xác minh đã triển khai trong working tree (P1-01 → P1-03)
- `backend/AdaptiveDashboard.Backend/Security/JwtSigningKeyResolver.cs` (`ResolveSigningKey`, `CompromisedSigningKeys`) — độ phân giải duy nhất: `ADAPTIVE_JWT_KEY` → `JWT_SECRET` → `Jwt:Key`; fail-fast khi thiếu / < 32 bytes / trùng khóa lộ.
- `backend/AdaptiveDashboard.Backend/Program.cs:85` — gọi `JwtSigningKeyResolver.ResolveSigningKey` khi khởi động.
- `backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs:911-951` (`GenerateJwtToken`) — dùng chung resolver, không còn khóa cục bộ.
- `backend/AdaptiveDashboard.Backend/appsettings.json` — không còn `Jwt:Key`; `docker-compose.yml:45` ép `${JWT_SECRET:?...}` (compose fail-fast khi thiếu), dòng 52 `ADMIN_PASSWORD` không có giá trị mặc định.
- `backend/AdaptiveDashboard.Backend/Services/AdminBootstrapService.cs` — `BootstrapInitialAdminAsync`: no-op khi admin đã tồn tại (không ghi đè hash/trạng thái); fail-fast khi Production thiếu `ADMIN_PASSWORD`; `ValidateAdminPasswordPolicy` từ chối mật khẩu mặc định cũ + kiểm tra chính sách ≥8 ký tự (hoa/thường/số/đặc biệt); không in giá trị mật khẩu.
- `backend/AdaptiveDashboard.Backend/Services/SmtpEmailService.cs` — `SendAdminLoginOtpAsync` (subject không chứa OTP), `SendEmailAsync` (không log body khi SMTP trống; hỗ trợ `DEV_MAIL_CATCHER_DIR` opt-in, tắt ở Production).

### B. Đã sửa trực tiếp trong Phase 4.1 (P1-06, P1-10, P1-13)
- `backend/AdaptiveDashboard.Backend/Controllers/SchedulesController.cs` — `GetSchedules`: fail-closed khi `roleCode == STUDENT` và `student == null` (trả `403` nếu truyền `classCode`, trả `totalCount = 0` nếu không truyền); `GetMySchedule` cũng trả rỗng an toàn.
- `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs` — `UpdatePreferenceScoreAsync`: `LIKE`/`DISLIKE` **không** cập nhật `ImplicitScore` (chỉ qua kênh explicit); giữ đúng trọng số nghiên cứu (`VIEW +0.1`, `CLICK +1.0`, `FILTER +2.0`, `PIN +3.0`, `MOVE +1.0`, `HIDE -2.0`).
- `backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs` — `WidgetsController.SubmitFeedback`: cập nhật idempotent `ExplicitScore` clamp `[-3.0, 3.0]` (không cộng dồn khi bấm lặp); `RATING` không đụng `ImplicitScore`; `RESET` đưa `ExplicitScore = null` (trung lập `0.5`, không thành `DISLIKE`).
- `backend/AdaptiveDashboard.Backend/Controllers/RecommendationsController.cs` — `AcceptRecommendation`/`RejectRecommendation`/`ApplyRecommendationExplicitFeedbackAsync`: `+1.5`/`−1.5` vào `ExplicitScore` **đúng một lần** (guard `wasAlreadyAccepted`/`wasAlreadyRejected`), clamp `[-3.0, 3.0]`.
- `frontend/src/context/DashboardContext.tsx` — `giveWidgetFeedback`: chỉ gửi duy nhất 1 kênh explicit `preferenceService.submitFeedback`, không gọi `logInteraction(feedback, code)` *(không thay đổi thiết kế giao diện)*.
- `backend/AdaptiveDashboard.Tests/TestInfrastructureFixtureHelper.cs` — `TryValidateTestConnectionString`, `ResolveIsolatedTestConnectionStringOrThrow` (fail-closed, host allowlist `localhost`/`127.0.0.1`/`::1`, tên DB phải chứa `test`, chặn `adaptive_dashboard_db`/`postgres`/`template*`, không in mật khẩu), `AssertTargetingIsolatedTestDatabase`, `TestOnlyJwtKey`.
- 8 file test loại bỏ hoàn toàn fallback DB thật: `AcademicDataP2Tests.cs`, `AdaptiveDashboardDatabaseTests.cs`, `AdaptiveDashboardP6Tests.cs`, `AuthAndRbacP0Tests.cs`, `InteractionTrackingP4Tests.cs`, `RecommendationEngineP5Tests.cs`, `UserExcelImportP1Tests.cs`, `WidgetAndLayoutP3Tests.cs`.
- Công thức A3 giữ nguyên: `RecommendationEngineService.cs:53-55,258-262` — `S = 0.4R + 0.4I + 0.2E`; `NormalizeExplicitScore` thiếu dữ liệu → trung lập `0.5` (không thành DISLIKE).

### C. BỔ SUNG TRONG ĐỢT XÁC MINH 2 (2026-12-09)

**P1-01 — đồng bộ khóa JWT trong test:**
- 7 file test thay `TestJwtKey` (khóa cũ đã lộ) bằng `TestInfrastructureFixtureHelper.TestOnlyJwtKey`: `AcademicDataP2Tests.cs:28`, `AdaptiveDashboardP6Tests.cs:27`, `AuthAndRbacP0Tests.cs:28`, `InteractionTrackingP4Tests.cs:27`, `RecommendationEngineP5Tests.cs:27`, `UserExcelImportP1Tests.cs:29`, `WidgetAndLayoutP3Tests.cs:27`.
- Xác minh: chuỗi khóa cũ giờ **chỉ còn** trong denylist `JwtSigningKeyResolver.CompromisedSigningKeys` (đúng mục đích chặn) — không còn trong bất kỳ source/config/test nào khác; 2 file backup SQL không chứa khóa.

**P1-08 — gỡ nhãn sai bản chất còn sót:**
- `docs/architecture/frontend-design.md` — 4 nhãn: "Thẻ Đề xuất AI" → "Thẻ Đề xuất thích ứng (Recommendation Card)" kèm ghi chú do A3 sinh ra; "Luồng sự kiện AI" → "Luồng sự kiện hành vi"; "Khung đề xuất Widget AI" → "…thích ứng (Role-aware Hybrid Weighted Ranking A3)"; "đề xuất AI với độ tương thích cao" → "đề xuất thích ứng (A3)".
- `backend/AdaptiveDashboard.Backend/Services/ExcelImportService.cs:421,464` — tên khóa học demo `Trí tuệ nhân tạo (SASRec)` → `Trí tuệ nhân tạo`; tên bài tập `Cài đặt mô hình gợi ý tuần tự SASRec` → `Bài tập về mô hình gợi ý tuần tự` (mã `IT3150`/`AI_LAB1` giữ nguyên).
- `frontend/src/views/RoleSubView.tsx` (3 dòng) — cùng tên khóa học demo đổi thành `Trí tuệ nhân tạo` (chỉ sửa nội dung nhãn, không đổi thiết kế).
- `backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs:3-8,32-35`; `Data/ApplicationDbContext.cs:208`; `Services/AdaptiveDashboardDomainService.cs:378-383` — comment mã nguồn làm rõ: SASRec là hướng nghiên cứu mở rộng **chưa triển khai**; trích xuất chuỗi hành vi phục vụ pipeline dữ liệu nghiên cứu.
- `docs/research/behavior-data-design.md`, `docs/research/sequence-model-design.md` — thêm ghi chú trạng thái Phase 4.1: đây là thiết kế hướng tới mô hình chuỗi (tương lai); thuật toán đang chạy là A3 (không xóa nội dung lịch sử).
- Giữ nguyên (đúng mục đích): DB check constraint `CK_Recommendations_ModelName` và `schema.sql` chứa giá trị legacy `SASRec`/`RoleAwareSASRec` (tương thích đọc lịch sử, có chú thích ở `DomainConstants.cs:122-126`, `database-schema.md:101`, `data_cleaner.py:74-76`); 2 file backup SQL lịch sử; các báo cáo audit cũ.

---

## 4. GIẢI PHÁP ĐÃ TRIỂN KHAI (tóm tắt kỹ thuật)

- **JWT:** không có khóa mặc định trong repo; 1 điểm giải quyết duy nhất (`JwtSigningKeyResolver`) dùng chung cho khởi động và cấp token; fail-fast 3 lớp (thiếu / < 32 bytes / trùng khóa lộ); khóa cũ bị thu hồi, yêu cầu xoay vòng (rotate).
- **Admin bootstrap:** idempotent — chỉ tạo admin khi chưa tồn tại; không bao giờ ghi đè mật khẩu/trạng thái tài khoản hiện có; mật khẩu phải đến từ env ngoài source; từ chối mật khẩu mặc định cũ; Production fail-fast khi chưa bootstrap mà thiếu `ADMIN_PASSWORD`.
- **Email/OTP:** OTP không vào subject; body chứa OTP/link không bao giờ vào log; dev dùng mail catcher cục bộ opt-in (`DEV_MAIL_CATCHER_DIR`, mặc định tắt ở Production); luồng xác minh email & reset password giữ nguyên hợp đồng.
- **IDOR schedules:** fail-closed — STUDENT thiếu profile không bao giờ nhận dữ liệu của sinh viên khác; query layer luôn bị ràng buộc bởi `AcademicClassId` của chính user.
- **Test DB safety:** mọi integration test đi qua `ResolveIsolatedTestConnectionStringOrThrow()`; thiếu env → ném ngoại lệ dừng test (fail-closed); host allowlist + tên DB bắt buộc chứa `test` + danh sách cấm; không in mật khẩu trong thông báo lỗi.
- **Preference integrity:** LIKE/DISLIKE là tín hiệu explicit duy nhất (không chạm ImplicitScore); RATING tách biệt; Accept/Reject cập nhật ExplicitScore đúng 1 lần (idempotent); trọng số nghiên cứu và công thức A3 giữ nguyên; thiếu explicit → trung lập 0.5.
- **Nhãn thuật toán:** mọi tài liệu hiện hành mô tả đúng A3/POPULARITY/RECENCY_AWARE; SASRec chỉ xuất hiện dưới dạng "chưa triển khai / hướng mở rộng / legacy".

---

## 5. REGRESSION TESTS ĐÃ BỔ SUNG

**`backend/AdaptiveDashboard.Tests/Phase41SecurityAndIntegrityTests.cs`** — 6 test:
1. `P1_01_JwtSigningKeyResolver_RejectsMissingShortAndCompromisedKeys_AcceptsStrongKey`
2. `P1_02_AdminBootstrap_RejectsCompromisedAndWeakPasswords_WithoutLeakingValue`
3. `P1_03_SmtpEmailService_NeverLogsOtpOrResetToken_WhenSmtpMissing`
4. `P1_10_TestDatabaseGuard_RejectsMissingLiveRemoteAndNonTestDatabases_WithoutExposingPassword`
5. `P1_06_StudentWithoutProfile_GetsEmptyList_And403WhenRequestingClassCode` (integration, isolated DB)
6. `P1_13_PreferenceSignals_LikeDoesNotMutateImplicit_AndAcceptUpdatesExplicitOnce` (integration: LIKE không đổi ImplicitScore; RATING chỉ đổi ExplicitScore; LIKE lặp idempotent ở +3.0; Accept gọi 2 lần chỉ cộng +1.5 một lần)

Các test trên phủ cả trường hợp hợp lệ và không hợp lệ (thiếu/ngắn/trùng khóa; mật khẩu yếu/mặc định; SMTP trống; DB thiếu/live/từ xa/không chứa "test"; student không profile có/không kèm classCode; lặp API).

---

## 6. KẾT QUẢ KIỂM THỬ THỰC TẾ (ĐỢT XÁC MINH 2, 2026-12-09)

**Môi trường:** PostgreSQL test cô lập `adaptive_dashboard_test_isolated` tại `127.0.0.1:5443` (container `adaptive-dashboard-postgres-test`); live DB `adaptive_dashboard_db` **không bị chạm**.

- **Backend Build (`dotnet build backend/AdaptiveDashboard.sln`):** **PASS — 0 Error(s)** (13.4s, 19 warning cũ không liên quan).
- **Frontend Build (`npm --prefix frontend run build` — `tsc -b && vite build`):** **PASS — 0 Error(s)** (6.8s).
- **Bộ kiểm thử đã chạy trên isolated DB (71 tests):** **71 / 71 PASS — 0 FAIL — 0 SKIPPED** (45s, RC=0):
  - `Phase41SecurityAndIntegrityTests`: **6 / 6 PASS**.
  - `Gap03WidgetMetadataTests`: **2 / 2 PASS**.
  - `Phase2GroupATests` (Unit01–10 + Integration01–06): **16 / 16 PASS**.
  - `Phase1RbacDataScopeTests` (Scenario01–08): **8 / 8 PASS**.
  - `ExperimentEvaluationP7Tests` (Test01–06): **6 / 6 PASS**.
  - `Phase1UnitTests` (16) + `Phase2UnitTests` (4) + `RealAccountAndSecurityUnitTests` (13): **33 / 33 PASS**.
- **Chứng minh fail-closed P1-10 (thực nghiệm):** chạy `AcademicDataP2Tests` **không có** biến môi trường test DB → **15/15 FAIL** ngay tại constructor với thông báo `Isolated test PostgreSQL connection string is required via ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION ... Fallback to live/default database is disabled (fail-closed)` — không có bất kỳ kết nối/ghi nào xảy ra.
- **Bộ test chưa chạy & lý do:** 8 lớp test legacy (`P0`–`P6` & `AdaptiveDashboardDatabaseTests`) không chạy vì thiết kế cũ phụ thuộc các tài khoản `*.demo` đã bị vô hiệu hóa ở Phase 2 (đã ghi nhận từ đợt 1). Cả 8 lớp đều đã đi qua `ResolveIsolatedTestConnectionStringOrThrow()` — bằng chứng fail-closed ở trên lấy chính từ `AcademicDataP2Tests`. Các lớp `Phase42Wave1/2Tests` thuộc phạm vi Phase 4.2, không thuộc phạm vi kiểm thử này.

---

## 7. NHỮNG LỖI CHƯA XỬ LÝ (NGOÀI PHẠM VI PHASE 4.1)

- **Bảo mật hạ tầng / P1:** `P1-04` (HTTPS/HSTS/ForwardedHeaders — B-04), `P1-05` (Rate Limiting `AddRateLimiter` — B-05), `P1-07` (cắt phạm vi transcript cho Lecturer ngoài môn dạy — B-17), `B-15` (Identity password validator cho reset/invitation), `B-19` (persistent token revocation / SecurityStamp check), `SEC-13` (fallback connection string PostgreSQL trong `Program.cs:54-59` — nằm ngoài danh sách P0 được duyệt, cần xử lý ở Phase 4.2 cùng với P1-04/P1-05).
- **Thực nghiệm & Đánh giá (Phase 2 & Phase 3 Roadmap):** `P2-01` (server-side Latin Square), `P2-02` (`ExperimentSessionId` trên `UserInteractions`), `P2-03` (ẩn `RecommendationCard` ở `D1`), `P2-04` (`D2` Learning Phase + profile freeze), `P2-06` (`CorrectAnswer` server-side), `P2-07` (tách `SatisfactionScore`), `P2-08` (task `4/4/4`), `P3-01..P3-03` (independent ground truth + Python `NDCG@K`/`Precision@K`/`MRR@K` + thống kê suy luận).

---

## 8. RỦI RO CÒN TỒN TẠI

1. **Xoay khóa bắt buộc (Key Rotation):** Khóa JWT cũ và mật khẩu admin mặc định cũ đã từng tồn tại trong lịch sử source code — **bắt buộc thu hồi và sinh mới** trên mọi môi trường triển khai (`.env` production/staging) trước khi đưa người dùng thật vào hệ thống. *(Phase 4.2B đã ghi nhận: `.env` local hiện vẫn giữ giá trị `JWT_SECRET` cũ → backend fail-fast đúng thiết kế; người vận hành phải rotate trước Pilot.)*
2. **File backup SQL trong `backend/` (`NV-01`):** 2 file backup SQL cũ trong cây nguồn chưa được kiểm tra/gỡ bỏ — cần rà soát riêng để tránh lộ hash mật khẩu/PII trước khi commit công khai (đã xác nhận 2 file này **không** chứa khóa JWT cũ).
3. **Live DB `adaptive_dashboard_db`:** Chưa chạy migration trên live DB theo quy tắc an toàn (`NOT VERIFIED` — thuộc thao tác của người vận hành).
4. **Fallback connection string DB (SEC-13):** vẫn còn giá trị fallback phát triển trong `Program.cs` — đã ghi nhận, cần xử lý ở Phase 4.2 (ngoài phạm vi P0 đã duyệt của Phase 4.1).

---

## 9. HƯỚNG DẪN CẤU HÌNH SECRET & TEST DATABASE AN TOÀN

### A. Cấu hình Secret (môi trường thật / Docker)
1. Sinh khóa JWT ngẫu nhiên tối thiểu 32 bytes (khuyến nghị 48 bytes base64): `openssl rand -base64 48`, gán vào biến môi trường `JWT_SECRET` (hoặc `ADAPTIVE_JWT_KEY`). Compose đã ép `${JWT_SECRET:?...}` — thiếu là từ chối khởi động. Không dùng lại khóa cũ đã lộ (`AdaptiveDashboardResearch_JwtSigningKey_2026_...`).
2. Chỉ đặt `ADMIN_EMAIL` và `ADMIN_PASSWORD` (mật khẩu mạnh ≥ 8 ký tự gồm chữ hoa, chữ thường, chữ số, ký tự đặc biệt; khác `AdminSecure_2026!@#` cũ) cho lần khởi tạo admin đầu tiên; các lần khởi động sau bootstrap là no-op, không ghi đè mật khẩu hiện có.
3. Cấu hình `SMTP_HOST`, `SMTP_PORT`, `SMTP_USERNAME`, `SMTP_PASSWORD` ở Production. Trong Development nếu chưa có SMTP, đặt `DEV_MAIL_CATCHER_DIR` (thư mục cục bộ ngoài repo) để bắt file `.eml` — OTP/token không bao giờ vào log.

### B. Chạy Test trên PostgreSQL Cô Lập
- Dùng container riêng (ví dụ `adaptive-dashboard-postgres-test`, cổng `127.0.0.1:5443`, database `adaptive_dashboard_test_isolated` — đang chạy sẵn).
- Đặt biến môi trường `ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION` trỏ tới `Host=127.0.0.1;Port=5443;Database=adaptive_dashboard_test_isolated;Username=<test_user>;Password=<test_password>` trước khi chạy `dotnet test`. Nếu bỏ trống biến này hoặc trỏ tới `adaptive_dashboard_db`, host từ xa, hay DB không chứa `test` trong tên — test **dừng ngay** (fail-closed), không tự chuyển sang database thật.
- Nếu chưa có container test: `docker run -d --name adaptive-dashboard-postgres-test -e POSTGRES_DB=adaptive_dashboard_test_isolated -e POSTGRES_USER=adaptive_test_user -e POSTGRES_PASSWORD=<mật_khẩu_test_riêng> -p 127.0.0.1:5443:5432 postgres:16-alpine`.

---

## 10. CHECKLIST NGHIỆM THU PHASE 4.1

| Tiêu chí nghiệm thu | Trạng thái | Bằng chứng |
|---|---|---|
| Không còn JWT secret hard-code đang được sử dụng; fail-fast khi thiếu/yếu/trùng khóa lộ | **PASS** | `JwtSigningKeyResolver.cs`, `Program.cs:85`, `AuthController.cs:915`, `appsettings.json`, `docker-compose.yml:45`; grep toàn repo: khóa cũ chỉ còn trong denylist; 7 file test đã đổi sang `TestOnlyJwtKey`; `P1_01` PASS |
| Admin bootstrap không có mật khẩu mặc định và không ghi đè password hiện có | **PASS** | `AdminBootstrapService.cs:69-118,166-187`, `P1_02` PASS |
| OTP / reset token / reset URL không bị log khi SMTP trống | **PASS** | `SmtpEmailService.cs:25-27,265-310`, `AuthController.cs` chỉ log email, `P1_03` PASS |
| Student thiếu profile không thể truy cập lịch học ngoài quyền (`GET /api/schedules`) | **PASS** | `SchedulesController.cs:42-78,181-184`, `P1_06` PASS (200 rỗng / 403 khi hỏi classCode) |
| Test không thể vô tình kết nối DB thật (fail-closed + allowlist) | **PASS** | `TestInfrastructureFixtureHelper.cs`, 8 file test legacy đã xóa fallback, `P1_10` PASS; thực nghiệm: thiếu env → 15/15 fail với thông báo an toàn, 0 kết nối |
| Preference không bị tính trùng `LIKE`/`DISLIKE`, `RATING` tách implicit, `Accept`/`Reject` cập nhật explicit 1 lần; trọng số & công thức A3 giữ nguyên | **PASS** | `InteractionsController.cs:821-848`, `PreferencesController.cs:243-256`, `RecommendationsController.cs:417-424,604-614,660-696`, `DashboardContext.tsx:723-738`, `RecommendationEngineService.cs:53-55,258-262`, `P1_13` PASS |
| Không còn nhãn AI/SASRec sai bản chất trong tài liệu hiện hành | **PASS** | `README.md`, `frontend-design.md` (4 nhãn), `database-schema.md:101`, `system-architecture.md:76`, 2 design doc (ghi chú trạng thái), comment mã nguồn, tên dữ liệu demo; báo cáo lịch sử giữ nguyên |
| Live DB `adaptive_dashboard_db` chưa bị chạm / chưa chạy migration | **PASS** | Đợt 2 chỉ chạy test trên `adaptive_dashboard_test_isolated` (127.0.0.1:5443); 0 kết nối, 0 migration trên live DB |
| Xoay khóa JWT & mật khẩu admin trên môi trường vận hành thực tế | **NOT VERIFIED** | Thuộc thao tác quản trị môi trường thật của người vận hành (`.env` local hiện vẫn giữ khóa cũ → backend đã fail-fast đúng thiết kế, người vận hành phải rotate) |

**KẾT LUẬN CHUNG: PASS** đối với 7/7 tiêu chí trong phạm vi Phase 4.1 (đã có bằng chứng code + test thực chạy). Mục xoay khóa trên môi trường thật được đánh dấu **NOT VERIFIED** (không thuộc khả năng xác minh từ phía mã nguồn — là hành động của người vận hành) và được nêu rõ trong danh sách rủi ro bắt buộc xử lý trước Pilot.
