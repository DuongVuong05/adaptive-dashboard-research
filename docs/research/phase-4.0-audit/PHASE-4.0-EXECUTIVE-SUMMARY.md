# PHASE 4.0 — EXECUTIVE SUMMARY
## Comprehensive Source Code, Business Workflow, Security & Research Compliance Audit

- **Ngày kiểm toán:** 2026-12-09
- **Chế độ:** READ-ONLY (không sửa/không tạo file mã nguồn, không chạy migration, không thay đổi DB, không thay đổi Git working tree)
- **Phạm vi:** Toàn bộ repository `AdaptiveDashboardResearch` (backend .NET 10, frontend React 19, ai-service Python, tests, docs, data, deployment)
- **Phương pháp:** 5 luồng kiểm toán song song + kiểm chứng trực tiếp các bằng chứng then chốt (file:line)
- **Trạng thái Git:** Chỉ có 1 commit ban đầu (`f3005bd`); toàn bộ mã nguồn, docs, dữ liệu hiện ở trạng thái **untracked/uncommitted**. `.gitignore` và `README.md` có thay đổi chưa commit (được bảo toàn nguyên trạng trong quá trình kiểm toán).

---

## 1. TỔNG QUAN SỐ LIỆU

| Hạng mục | Số lượng |
|---|---|
| File backend C# đã kiểm toán | 30 (controllers, services, entities, seeders, program) + 3 migration EF + 6 SQL migration thủ công |
| File frontend TS/TSX đã kiểm toán | ~50 |
| File test đã kiểm toán | 15 lớp test, 152 test methods (160 case chạy) |
| File Python (ai-service + scripts) | 9 |
| Widget đã kiểm toán | 15 (W01–W15) |
| Vai trò đã kiểm toán | 4 (LEADERSHIP, LECTURER, STUDENT, ADMIN) |
| Thuật toán ranking đã kiểm toán | 6 nhánh (A0, A1, A2, A3, POPULARITY, RECENCY_AWARE) |
| Điều kiện thực nghiệm đã kiểm toán | 3 (D0, D1, D2) |
| Endpoint đã truy vết | ~60 |

## 2. THỐNG KÊ TRẠNG THÁI (ĐÁNH GIÁ THEO 4 GIAI ĐOẠN TRIỂN KHAI)

| Giai đoạn | PASS | PARTIAL | FAIL | NOT VERIFIED |
|---|---|---|---|---|
| GĐ1 — Tính đúng đắn & bảo mật (5 yêu cầu) | 1 | 2 | 2 | 0 |
| GĐ2 — Hoàn thiện thực nghiệm (5 yêu cầu) | 1 | 4 | 0 | 0 |
| GĐ3 — Đánh giá khoa học (7 yêu cầu) | 1 | 1 | 5 | 0 |
| GĐ4 — Tài liệu & thực nghiệm (6 yêu cầu) | 0 | 3 | 2 | 1 |
| **Tổng (23 yêu cầu)** | **3 (13%)** | **10 (43%)** | **9 (39%)** | **1 (4%)** |

(Cách tính: từng yêu cầu trong kế hoạch 4 giai đoạn của đề bài được chấm điểm dựa trên bằng chứng implementation; chi tiết tại `PHASE-4.0-REQUIREMENT-TRACEABILITY.md`. Không phải ước lượng cảm tính.)

## 3. THỐNG KÊ LỖI THEO MỨC ĐỘ

| Mức độ | Số lượng |
|---|---|
| CRITICAL | 2 |
| HIGH | 8 |
| MEDIUM | 12 |
| LOW | 8 |
| **Tổng bug (đã xác nhận)** | **30** |
| Research Gaps (G-01..G-12) | 12 |

Chi tiết: `PHASE-4.0-BUG-GAP-REGISTER.md`. Các lỗi CRITICAL/HIGH:

| ID | Mức | Vấn đề |
|---|---|---|
| B-01 | CRITICAL | Khóa ký JWT hard-code trong `appsettings.json` + fallback trong docker-compose → giả mạo token |
| B-02 | CRITICAL | Mật khẩu admin mặc định hard-code + bị ghi đè mỗi lần khởi động ứng dụng |
| B-03 | HIGH | OTP/link đặt lại mật khẩu bị ghi ra log khi SMTP chưa cấu hình (cấu hình mặc định) |
| B-04 | HIGH | Không ép HTTPS/HSTS; cookie không có `Secure` trên HTTP; JWT trả trong body JSON |
| B-05 | HIGH | Không rate limiting; khóa tài khoản 5 lần/15 phút có thể bị lợi dụng DoS; các endpoint ẩn danh không giới hạn |
| B-06 | HIGH | Điều kiện thực nghiệm (phase/order/condition) do client tự chọn — không có Latin Square, không counterbalancing, không kiểm soát server-side |
| B-07 | HIGH | D1 hiển thị RecommendationCard (lẽ ra chỉ D2); D2 mặc định KHÔNG thích ứng theo hành vi — chỉ áp dụng khi người dùng chủ động Preview+Accept |
| B-08 | HIGH | `IsSuccessful` do client khai báo (luôn `true` ở frontend); `clickCount` không đo click thật — dữ liệu task không khách quan |
| B-09 | HIGH | LIKE/DISLIKE bị tính 2 lần (cả ImplicitScore lẫn ExplicitScore) do frontend gửi đồng thời 2 request |
| B-10 | HIGH | Bộ test mặc định có thể **ghi vào database thật** (8/15 lớp test fallback về `adaptive_dashboard_db` khi thiếu env var) |

## 4. ĐÁNH GIÁ TỔNG THỂ

### 4.1 Điều đã hoàn thành tốt

1. **Thuật toán A3 triển khai đúng công thức nghiên cứu:** `S(u,w) = 0.4R + 0.4I + 0.2E` được cài đặt chính xác tại `RecommendationEngineService.cs:53-55,256-260`, có kiểm chứng bằng unit test. Trọng số implicit feedback đúng giá trị tham chiếu đề cương (View +0.1, Click +1, Filter +2, Pin +3, Hide −2, Drag→MOVE/RESIZE +1).
2. **RBAC nền tảng vững:** Mọi request đều được xác thực lại với DB (jti, vai trò, trạng thái tài khoản) tại `Program.cs:141-191`; STUDENT bị khóa chặt ở các endpoint học thuật (không thể giả mạo ID sinh viên khác).
3. **15 widget đều tồn tại, có phân quyền và hiển thị dữ liệu từ PostgreSQL** (qua 3 endpoint overview/statistics/assignments) — không phải mock.
4. **Unique Index khảo sát `(ExperimentSessionId, EvaluatedCondition)` đã có** ở model (`ApplicationDbContext.cs:545-547`), SQL migration và API trả 409 — đáp ứng yêu cầu GĐ2.
5. **Pipeline Python đọc DB ở chế độ read-only** (`conn.set_session(readonly=True)`), có 10 kiểm tra chất lượng dữ liệu, xuất CSV + báo cáo Markdown.
6. **D0 đúng bản chất:** layout cố định sắp theo mã widget, khóa kéo thả, không lưu version.
7. **Mô tả trung thực trong docs Phase 3.8:** các tài liệu gần nhất thừa nhận không có SASRec/Deep Learning — không tô vẽ.

### 4.2 Điều chưa đạt / còn tồn đọng

1. **Không có SASRec/RoleAwareSASRec** — chỉ là nhãn lịch sử. Hệ thống hiện tại là **Weighted Ranking thủ công 6 nhánh** (A0–A3, POPULARITY, RECENCY_AWARE). README hiện tại vẫn mô tả D2 là "gợi ý thuật toán AI" và tiêu đề "Role-aware Adaptive Dashboard" — **sai bản chất, cần gỡ nhãn**.
2. **D2 chưa "thích ứng"**: layout D2 mặc định giống hệt D1 (xếp theo RolePriorityOrder). Ranking chỉ ảnh hưởng khi người dùng bấm Preview → Accept. Không có Learning Phase (profile freeze).
3. **Điều kiện thực nghiệm không được kiểm soát server-side**: phase, thứ tự điều kiện, condition đều do client gửi; tương tác không gắn ExperimentSessionId; không thể quy kết hành vi về đúng điều kiện thực nghiệm.
4. **Không có đánh giá khoa học**: NDCG@k, Precision@k, Mean/SD/95% CI, effect size, Wilcoxon/t-test **đều chưa có code**. Ground truth hiện tại là heuristic suy từ chính tín hiệu hành vi (vòng lặp chứng minh).
5. **Dữ liệu hiện tại là dữ liệu demo/test**, 0 người tham gia có đủ cặp D0+D1+D2; chưa từng có Pilot.
6. **2 lỗi bảo mật CRITICAL** (JWT key hard-code, admin password reset mỗi lần khởi động) + **IDOR** ở `/api/schedules` (STUDENT không có profile thấy toàn bộ thời khóa biểu).
7. **Chưa khóa phiên bản**: toàn bộ dự án chưa được commit (chỉ 1 commit ban đầu).

### 4.3 Kết luận ngắn

Hệ thống là một **khung nghiên cứu chức năng khá đầy đủ ở tầng nghiệp vụ và RBAC**, có **thuật toán weighted ranking đúng công thức** và **hạ tầng thực nghiệm cơ bản (session/task/survey/unique index)**. Tuy nhiên nó **chưa đạt chuẩn khoa học cho thực nghiệm** (kiểm soát điều kiện, ground truth độc lập, thống kê suy luận), **chưa có dữ liệu người thật**, và còn **các lỗi bảo mật nghiêm trọng cần xử lý trước khi mở cho người dùng thật**.

**Trạng thái Pilot: NOT READY** (chi tiết: `PHASE-4.0-FINAL-READINESS-REPORT.md`).

---

## 5. DANH MỤC 12 BÁO CÁO

| # | File | Nội dung |
|---|---|---|
| 1 | PHASE-4.0-EXECUTIVE-SUMMARY.md | Tóm tắt điều hành (file này) |
| 2 | PHASE-4.0-ARCHITECTURE-AUDIT.md | Kiến trúc, layer, dependency, dead code |
| 3 | PHASE-4.0-BUSINESS-WORKFLOW-AUDIT.md | Luồng nghiệp vụ end-to-end, nguồn dữ liệu |
| 4 | PHASE-4.0-SECURITY-AUDIT.md | Bảo mật, RBAC, IDOR/BOLA |
| 5 | PHASE-4.0-WIDGET-AUDIT.md | 15 widget W01–W15 |
| 6 | PHASE-4.0-ALGORITHM-AUDIT.md | Nội dung nghiên cứu 3: ranking, preference, layout, explanation |
| 7 | PHASE-4.0-EXPERIMENT-AUDIT.md | Experiment sessions, survey, PILOT/MAIN, metrics |
| 8 | PHASE-4.0-TEST-COVERAGE-AUDIT.md | Chất lượng và khoảng trống kiểm thử |
| 9 | PHASE-4.0-REQUIREMENT-TRACEABILITY.md | Ma trận truy vết yêu cầu → implementation |
| 10 | PHASE-4.0-BUG-GAP-REGISTER.md | Danh sách lỗi và khoảng trống |
| 11 | PHASE-4.0-IMPLEMENTATION-ROADMAP.md | Lộ trình 4 giai đoạn khắc phục |
| 12 | PHASE-4.0-FINAL-READINESS-REPORT.md | Quyết định Pilot readiness và khuyến nghị cuối |
