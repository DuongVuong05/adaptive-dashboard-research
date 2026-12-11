# PHASE 4.0 — TEST COVERAGE AUDIT

**Lưu ý an toàn:** Không chạy test trong đợt kiểm toán này (có nguy cơ ghi vào DB thật — xem mục 3). Đánh giá dựa trên đọc mã nguồn test.

---

## 1. TỔNG QUAN BỘ TEST

| Thông số | Giá trị |
|---|---|
| Tổng số lớp test | 15 |
| Tổng test methods | 152 (`[Fact]`/`[Theory]`/custom isolated-fact) |
| Số case thực thi | 160 (2 Theory × 5 InlineData trong `Phase1UnitTests`) |
| Framework | xUnit 2.9.2 + coverlet 6.0.2 |
| DB mode | **Real PostgreSQL** — không dùng InMemory/Moq; 8 lớp fallback về DB thật; 4 nguồn gated bằng env var; 36 methods DB-free |

## 2. BẢNG CHẤT LƯỢNG TỪNG FILE TEST

| File | Số test | DB mode | Chất lượng assertion | Ghi chú |
|---|---|---|---|---|
| `AcademicDataP2Tests.cs` | 15 | **Live fallback** | Mạnh | API học thuật 3 role; student IDOR 403; lecturer ngoài phạm vi 403; seeder idempotent |
| `AdaptiveDashboardDatabaseTests.cs` | 10 | **Live fallback** | Mạnh schema | T10 phụ thuộc 3 bản ghi `EXP_P001` không do seeder tạo → **fail trên DB sạch** |
| `AdaptiveDashboardP6Tests.cs` | 7 | **Live fallback** | Trung bình-mạnh | Preview/accept/reject/pin/mandatory/undo; preview IDOR 403 |
| `AuthAndRbacP0Tests.cs` | 9 | **Live fallback** | Mạnh HTTP, yếu parity | 401/role-tamper/logout revocation; STUDENT chặn metrics; **JWT event test KHÔNG dùng helper production-parity, đăng nhập bằng tài khoản demo** |
| `ExperimentEvaluationP7Tests.cs` | 6 | Gated (`ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION`), **skip nếu thiếu** | Mạnh formula/survey/IDOR; metrics hời hợt | Metrics test chỉ check header tồn tại, không check giá trị/filter |
| `Gap03WidgetMetadataTests.cs` | 2 | Gated isolated | Mạnh | W12/W13/W15 metadata chính xác, idempotent |
| `InteractionTrackingP4Tests.cs` | 7 | **Live fallback** | Trung bình-mạnh | Session/idempotent/batch/mode/preference/admin RBAC |
| `Phase1RbacDataScopeTests.cs` | 8 | Gated isolated | Mạnh | STUDENT personal-only; foreign 403; lecturer scope |
| `Phase1UnitTests.cs` | 8 methods (16 case) | DB-free | Mạnh unit math | Công thức A0-A3, half-life 7 ngày, reject SASRec alias, entity default, W01-W15 titles |
| `Phase2GroupATests.cs` | 17 (11 unit + 6 integration) | Unit DB-free; integration gated isolated | Mạnh | Unique index survey, duplicate 409, non-owner 403, ABORTED 409, ConditionSequenceIndex D2→D0→D1, CSV header |
| `Phase2UnitTests.cs` | 4 | DB-free | Trung bình | D0 vs D1 order, session default, cold-start formula, CSV escape |
| `RealAccountAndSecurityUnitTests.cs` | 13 | DB-free | **YẾU/tautological** | Nhiều test mô phỏng logic local thay vì gọi code production (vd `ValidateUserAccess` local 409-436); chỉ 1 test reflect AdminAccountController |
| `RecommendationEngineP5Tests.cs` | 10 | **Live fallback** | Mạnh formula/API | A0-A3 chính xác, cold start, 6 thuật toán persist, batch reuse, IDOR 403 |
| `UserExcelImportP1Tests.cs` | 20 | **Live fallback** | Mạnh | Import Excel, admin-only 403, rollback, idempotent |
| `WidgetAndLayoutP3Tests.cs` | 16 | **Live fallback** | Mạnh | Quyền widget, D0 locked, D1 role layout, drag/undo, isolation |

## 3. AN TOÀN CỦA BỘ TEST — KHÔNG AN TOÀN THEO MẶC ĐỊNH (B-10)

- **8 lớp (≈94 test methods) fallback về DB thật** `localhost:5432/adaptive_dashboard_db` khi env var `ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION` trống — không kiểm tra tên DB an toàn.
- **2 tên env var khác nhau** cho cùng mục đích: `ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION` vs `ADAPTIVE_DASHBOARD_ISOLATED_TEST_DB_CONNECTION` — đặt thiếu 1 biến là một phần suite vẫn ghi DB thật.
- **Gated tests skip âm thầm** khi thiếu env var → kết quả "65/65 PASS" (như Phase 3.8D ghi nhận) có thể không chạy toàn bộ test thực nghiệm.
- Bằng chứng DB thật đã bị test ghi: P8 report ghi nhận dữ liệu đến từ "quá trình vận hành và kiểm thử tích hợp của các tài khoản nghiên cứu".
- Không có test appsettings; cô lập chỉ dựa vào env var + `AssertTargetingIsolatedTestDatabase` (chỉ các lớp gated dùng).

**Kết luận:** không được chạy `dotnet test` khi chưa đặt cả 2 env var trỏ DB test cô lập và đã áp SQL migration thủ công.

## 4. KHOẢNG TRỐNG KIỂM THỬ (đối chiếu yêu cầu)

| # | Khoảng trống | Đánh giá |
|---|---|---|
| T-01 | **Phase separation (PILOT/MAIN)**: không test filter phase; không ai bắt bug `recommendationStats`/`interactionStats` bỏ qua phase | ❌ THIẾU |
| T-02 | **Randomization/Latin Square**: không có (server không có chức năng để test) | ❌ THIẾU |
| T-03 | **Thứ tự điều kiện bắt buộc**: không test ràng buộc nộp theo ConditionOrder (code cũng không có) | ❌ THIẾU |
| T-04 | **Completed-session immutability**: không test ghi result sau COMPLETED (code cho phép) | ❌ THIẾU |
| T-05 | **Cross-role task**: không test student nộp task lecturer (code không chặn `task.RoleId`) | ❌ THIẾU |
| T-06 | **Abort qua API**: không có endpoint abort; test phải sửa DB trực tiếp | ❌ THIẾU |
| T-07 | **Race duplicate survey tại DB layer**: chỉ test 409 qua API; không test unique index chịu concurrent insert | ❌ THIẾU |
| T-08 | **Ranking quality (NDCG/Precision/MRR)**: không có test nào | ❌ THIẾU |
| T-09 | **Cold start end-to-end**: có unit formula, không có held-out dataset | ⚠ PARTIAL |
| T-10 | **Explicit/implicit semantics**: không test nhãn heuristic cleaner đúng với bản ghi | ❌ THIẾU |
| T-11 | **Varied ranking dataset**: chỉ toy inputs cố định | ❌ THIẾU |
| T-12 | **Pilot vs Main purity trong Python**: Python không có phase field | ❌ THIẾU |
| T-13 | **Validator Python bug (business key survey thiếu condition)**: không test | ❌ THIẾU |
| T-14 | **Consent semantics**: không test tự động set consent | ❌ THIẾU |
| T-15 | **De-identification (UserId trong survey)**: không test | ❌ THIẾU |
| T-16 | **RBAC ma trận đầy đủ**: thiếu ADMIN/LEADERSHIP write attempt, lecturer gọi metrics (phải 403), participant-code impersonation | ⚠ PARTIAL |
| T-17 | **Test dữ liệu thiếu/real-data**: không có fixture đa user đầy đủ | ❌ THIẾU |
| T-18 | **Negative case mạnh**: có một số (403/409/400) ✓ | ✓ CÓ |

## 5. ĐÁNH GIÁ CHUNG

- **Điểm mạnh:** unit test khóa công thức ranking (đúng giá trị từng nhánh), RBAC STUDENT/IDOR cơ bản, unique index survey, seeder idempotent, D0/D1 behavior, cold-start formula.
- **Điểm yếu chính:** (1) an toàn DB thật không được đảm bảo; (2) gated tests skip âm thầm tạo cảm giác PASS giả; (3) 1 lớp test yếu/tautological (`RealAccountAndSecurityUnitTests`); (4) toàn bộ mảng đánh giá khoa học chưa có gì để test; (5) test không phát hiện được các lỗi nghiệp vụ BW-01, BW-02, B-09, B-10, B-12, B-13 đã tìm thấy trong kiểm toán này.

**Không được coi "65/65 PASS" là bằng chứng hệ thống đúng** — PASS chỉ chứng minh các kịch bản đã viết, không chứng minh các kịch bản chưa viết.
