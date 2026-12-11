# PHASE 4.0 — REQUIREMENT TRACEABILITY MATRIX

Truy vết từ yêu cầu đề tài → implementation thực tế. Trạng thái: PASS / PARTIAL / FAIL / NOT VERIFIED.

**Cách tính tỷ lệ hoàn thành:** tổng số yêu cầu = 44 dòng dưới đây; PASS = 19 (43%), PARTIAL = 14 (32%), FAIL = 9 (20%), NOT VERIFIED = 2 (5%). (Tỷ lệ này chỉ là chỉ số truy vết của đợt kiểm toán, không phải đánh giá chất lượng.)

---

## A. NGHIỆP VỤ & BẢO MẬT

| ID | Yêu cầu | File/Method | Bằng chứng | Trạng thái | Vấn đề |
|---|---|---|---|---|---|
| REQ-01 | Đăng nhập có xác thực mật khẩu an toàn | `Controllers/AuthController.cs:114` | PBKDF2 Identity `VerifyHashedPassword` | PASS | — |
| REQ-02 | Admin 2FA (OTP email) | `AuthController.cs:170-226,290-392` | OTP 6 số, hash, 5 phút, 5 lần thử | PASS | OTP lộ log khi thiếu SMTP (B-03); hash không salt |
| REQ-03 | Email verification / invitation / reset | `AuthController.cs:466-770` | Token 32B hash SHA-256, expiry | PASS | Token trong URL (B-18); policy yếu (B-15) |
| REQ-04 | JWT đúng chuẩn + validate mỗi request | `Program.cs:83-191`, `AuthController.cs:911-964` | HS256, claims đầy đủ, re-verify DB | PARTIAL | Khóa ký hard-code (B-01); không refresh (B-19) |
| REQ-05 | Khóa tài khoản sai mật khẩu | `AuthController.cs:100-126` | 5 lần → 15 phút | PASS | Không rate-limit IP → DoS (B-05) |
| REQ-06 | RBAC 3 vai trò (LEADERSHIP/LECTURER/STUDENT) | Toàn bộ controller + `Program.cs:195-205` | Attribute + re-verify | PASS | Policy đặt tên không dùng (dead code) |
| REQ-07 | STUDENT chỉ xem dữ liệu chính mình | `AcademicController.cs`, `DashboardController.cs:890-894,1429-1586`, `StudentImportController.cs:220-229` | Ép claims | PASS | — |
| REQ-08 | LECTURER chỉ xem dữ liệu lớp được phân công | `StudentImportController.cs:57-80,230-243`, `AcademicController.cs:23-33` | Scope check | PARTIAL | Over-exposure transcript (B-17) |
| REQ-09 | Toàn bộ dữ liệu học thuật từ DB thật | 12 controller EF LINQ | Truy vết mục B3 | PARTIAL | Seeded data không phân biệt được (B-30); W15 không backend (B-24) |
| REQ-10 | Không mock/hard-code ở widget bắt buộc | `WidgetRenderer.tsx` + 3 API | Dữ liệu qua API | PASS | Fallback mock âm thầm khi API chết (B-25) |

## B. 15 WIDGET

| ID | Yêu cầu | File/Method | Bằng chứng | Trạng thái | Vấn đề |
|---|---|---|---|---|---|
| REQ-11 | W01–W15 đủ metadata + RBAC | `DatabaseSeeder.cs:151-202` | 15 widget × role permissions | PASS | — |
| REQ-12 | W12–W15 đồng bộ tên/mô tả | `AcademicP2Seeder.cs:757-761`, `DashboardController.cs:21-38`, `Gap03WidgetMetadataTests.cs` | Đã sửa Phase 3.8D trên source+test DB | PARTIAL | W10/W11/W14 vẫn drift DB vs API; live DB NOT VERIFIED |
| REQ-13 | Widget hiển thị dữ liệu đúng chức năng | `WidgetRenderer.tsx` per-widget | Truy vết mục C | PARTIAL | W03/W06 không time-series; W15 client-side; W10 TB lớp sai (B-26) |
| REQ-14 | Empty/loading/error state | `DashboardGrid.tsx:562-624` + views | Có view-level | PARTIAL | Lỗi layout/preference bị nuốt (B-25) |

## C. NỘI DUNG NGHIÊN CỨU 3

| ID | Yêu cầu | File/Method | Bằng chứng | Trạng thái | Vấn đề |
|---|---|---|---|---|---|
| REQ-15 | Role Profile từ tài khoản xác thực | `TokenRevocationService.cs:128-157` | claims + DB verify | PASS | ADMIN bất nhất (B-29) |
| REQ-16 | Interaction tracking đầy đủ event | `InteractionsController.cs:19-31,103-206` | 10 event types → DB | PASS | Không ExperimentSessionId (B-07c); race duplicate (B-28) |
| REQ-17 | Trọng số implicit đúng tham chiếu | `InteractionsController.cs:664-677` | View .1/Click 1/Filter 2/Pin 3/Hide −2/Move+Resize 1 | PASS | SEARCH +1.5 ngoài đề cương (cần ghi trong luận án) |
| REQ-18 | Preference P(u,w) ∈ [0,1], chuẩn hóa | `RecommendationEngineService.cs:145-158`, `InteractionsController.cs:647-654` | clamp normalize | PASS | 2 thang đo khác nhau (PreferenceScore vs ranking score) (B-23) |
| REQ-19 | Explicit feedback gồm Accept/Reject | `RecommendationsController.cs:351-376,533-553` | — | **FAIL** | Accept/Reject KHÔNG cập nhật preference (B-11) |
| REQ-20 | Công thức S = αR + βI + γE (α+β+γ=1) | `RecommendationEngineService.cs:53-55,256-260` | 0.4/0.4/0.2 chính xác, có test | PASS | Không renormalize khi thiếu E (B-21); không config được |
| REQ-21 | Recency-aware ranking | `RecommendationEngineService.cs:56,240-249` | half-life 7 ngày | PASS | Cold-start decay=0 discontinuity (B-20) |
| REQ-22 | Layout Recommendation: Preview→Accept→Save→Undo | `RecommendationsController.cs:293-574`, `DashboardController.cs:435-728` | Version + ParentLayoutId | PARTIAL | D2 không tự áp dụng (B-07b); không undo quyết định (B-12); save chồng lấn (B-27) |
| REQ-23 | Explanation phản ánh lý do thật | `RecommendationEngineService.cs:199-277` | Template chứa R/I/E thật | PARTIAL | Không attribution thật; heuristic branch (G-06) |
| REQ-24 | Không gắn nhãn SASRec sai bản chất | `DomainConstants.cs:93-102`, `Phase1UnitTests.cs:71-76` | Legacy constant + reject alias | PARTIAL | README còn "thuật toán AI"; dữ liệu cũ mang nhãn RoleAwareSASRec (G-08) |
| REQ-25 | AI/ML service (SASRec...) nếu tuyên bố | `ai-service/` (6 file) | — | **FAIL** | Không có model/training/inference; ai-service chỉ là data pipeline (G-07) |

## D. THỰC NGHIỆM

| ID | Yêu cầu | File/Method | Bằng chứng | Trạng thái | Vấn đề |
|---|---|---|---|---|---|
| REQ-26 | D0 cố định | `DashboardController.cs:261-272,303-335`, `DashboardGrid.tsx:69` | lock + sort code + không persist | PASS | — |
| REQ-27 | D1 theo vai trò | `DashboardController.cs:337-374` | baseline RolePriorityOrder persist | PASS | **D1 hiện RecommendationCard** (B-07a) — phạm vi điều kiện bị nhiễm |
| REQ-28 | D2 vai trò + hành vi | `RecommendationsController.cs:583-903` | preview/accept theo score | PARTIAL | Baseline D2 = D1; không tự động; không Learning Phase (B-07b) |
| REQ-29 | D2 có/không Explanation | `ExperimentEntities.cs:31`, `RecommendationCard.tsx:356` | ShowExplanations | **FAIL** | Chỉ ẩn UI; không phải 2 điều kiện độc lập (G-04) |
| REQ-30 | Session + task + result + survey + complete | `ExperimentsController.cs:236-1160` | Đủ endpoint | PASS | IsSuccessful client-trusted (B-08); không CorrectAnswer (B-08) |
| REQ-31 | Unique index survey (SessionId, Condition) | `ApplicationDbContext.cs:545-547`, SQL migrations | Có + 409 + test | PASS | — |
| REQ-32 | PILOT/MAIN phân biệt | `ExperimentsController.cs:253-255,1498-1504` | Phase label + partial filter | **FAIL** | Client chọn; stats bỏ phase; Python mất phase (G-05) |
| REQ-33 | Latin Square / counterbalancing | — | — | **FAIL** | Không có (B-06) |
| REQ-34 | NDCG@k / Precision@k | — | — | **FAIL** | Không có code (G-01) |
| REQ-35 | Ground truth độc lập | `data_cleaner.py:345-362` | Heuristic từ chính tín hiệu | **FAIL** | Vòng lặp chứng minh (G-03) |
| REQ-36 | Mean/SD/95%CI/effect size/Wilcoxon/t-test | — | — | **FAIL** | Không có code (G-02) |
| REQ-37 | Python pipeline xuất bảng + biểu đồ | `data_exporter.py:32-248` | CSV + JSON + MD | PARTIAL | Không có biểu đồ; không có thống kê |
| REQ-38 | CSV export + Research Dashboard | `ExperimentsController.cs:1490-1807`, `ResearchDashboardView.tsx` | JSON+CSV, filter phase | PARTIAL | Thiếu ConditionSequenceIndex trong CSV results; stats không lọc phase |

## E. VẬN HÀNH & TÀI LIỆU

| ID | Yêu cầu | File/Method | Bằng chứng | Trạng thái | Vấn đề |
|---|---|---|---|---|---|
| REQ-39 | Kiểm thử Ranking + RBAC trên DB test riêng | Test suite | Xem Test Audit | **FAIL** | 8/15 lớp fallback DB thật (B-10) |
| REQ-40 | README/docs mô tả đúng thuật toán | `README.md:14-17` | "thuật toán AI" | **FAIL** | Sai bản chất (B-32) |
| REQ-41 | Khóa phiên bản (commit) | Git | Chỉ 1 commit ban đầu, toàn bộ untracked | **FAIL** | Không có version lock |
| REQ-42 | Pilot 5-8 người | — | 0 người tham gia thật | **FAIL** | Chưa tổ chức |
| REQ-43 | Main Experiment 24-36 | — | — | NOT VERIFIED | Tương lai |
| REQ-44 | Database test cô lập an toàn | env vars × 2 | Gated helper | PARTIAL | 2 tên biến khác nhau; skip âm thầm |

---

## TỔNG KẾT

| Trạng thái | Số lượng | Tỷ lệ |
|---|---|---|
| PASS | 19 | 43% |
| PARTIAL | 14 | 32% |
| FAIL | 9 | 20% |
| NOT VERIFIED | 2 | 5% |
| **Tổng** | **44** | 100% |

**Nhận xét:** Nền tảng nghiệp vụ (REQ-01→13) đạt tốt; nội dung nghiên cứu 3 đạt phần công thức (REQ-15-18, 20-21) nhưng hổng phần explicit feedback và toàn bộ mảng đánh giá khoa học; thực nghiệm thiếu kiểm soát điều kiện; vận hành thiếu an toàn DB và version lock.
