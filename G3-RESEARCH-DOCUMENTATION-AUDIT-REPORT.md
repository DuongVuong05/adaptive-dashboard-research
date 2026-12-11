# G3-RESEARCH-DOCUMENTATION-AUDIT-REPORT — GIAI ĐOẠN 3: RESEARCH DOCUMENTATION

- **Ngày lập:** 2026-12-12 (UTC+7)
- **Loại audit:** READ-ONLY — không sửa code/tài liệu/cấu hình, không commit, không tự quyết QD-1..5, không tạo GT, không điền số liệu giả, không chạy kiểm định suy luận, không đụng Live PILOT.

---

## 1. TỔNG QUAN 7 PHASES

| Phase | Nội dung | Trạng thái |
|---|---|---|
| 3.1 | Literature Review | **PASS** (ghi chú nhỏ) |
| 3.2 | Problem Statement | **PARTIAL** (2 chỗ lỗi thời) |
| 3.3 | Experiment Plan | **PARTIAL** (thiếu 2 mục) |
| 3.4 | GVHD Decision Package | **PASS cấu trúc** (6/6 PENDING — chờ chữ ký) |
| 3.5 | Research Ethics | **PARTIAL** (thiếu retention/deletion) |
| 3.6 | Technical Documentation | **PARTIAL** (3 chỗ lệch code) |
| 3.7 | Final Research Report | **PASS** (Ch5–6 trung thực `[CHỜ DỮ LIỆU]`) |

## 2. DANH SÁCH TÀI LIỆU ĐÃ KIỂM TRA

`docs/research/literature-review.md` · `docs/research/problem-statement.md` · `docs/research/research-questions.md` · `docs/experiments/experiment-plan.md` · `docs/experiments/INFORMED-CONSENT-AND-ETHICS-PROTOCOL.md` · `docs/PHASE-3.5-GVHD-FINAL-DECISION-REQUEST.md` · `docs/PHASE-3.6-GVHD-DECISION-LOG.md` · `docs/research/phase-4.3-evaluation-pipeline/PHASE-4.3-GVHD-DECISION-PACKAGE.md` · `docs/architecture/{system-architecture,api-design,database-schema,frontend-design}.md` · `docs/research/FINAL-RESEARCH-REPORT-DRAFT.md` · `docs/PHASE-3.7-EXPERIMENT-PROTOCOL-PROPOSAL.md` · `docs/PHASE-3.7-ROLE-TASK-CATALOG.md` (tổng 146 file .md trong docs/, spot-check toàn bộ cây).

## 3. KẾT QUẢ CHI TIẾT TỪNG PHASE

### 3.1 Literature Review — PASS (minor)

- 14 tài liệu tham khảo đầy đủ và **truy xuất được** (Brooke 1996; Burke 2002; Gajos 2006; Hart 2006; Hu 2008; Jameson 2008; Jannach 2018; Järvelin & Kekäläinen 2002; Kang & McAuley 2018; Matcha 2020; Ricci 2015; Shneiderman 2020; Tintarev & Masthoff 2015; Verbert 2013) — đều là công trình chuẩn mực, có nguồn xác thực.
- Bảng so sánh O1 (5 công trình + hàng đề tài) đầy đủ cột: tín hiệu, cơ chế, XAI, đánh giá, hạn chế.
- Liên hệ với RQ1–RQ4 rõ ràng; phân biệt "đã công bố" vs nhận định nhóm ✅; SASRec xếp Future Work đúng.
- **Ghi chú nhỏ:** trích dẫn trong văn bản dùng author-year (Gajos et al., 2006) trong khi danh mục đánh số [1]–[14] — nên thống nhất một kiểu (đánh số).

### 3.2 Problem Statement — PARTIAL

- Bối cảnh / vấn đề / kịch bản Giảng viên A–B / định hướng A3 (công thức 0.4R+0.4I+0.2E) / 4 mục tiêu / phạm vi — đầy đủ, khớp hệ thống thực tế ✅.
- **Thiếu hiển thị rõ Research Gap** (khoảng trống nghiên cứu) và **đóng góp dự kiến** dưới dạng mục riêng (hiện nằm rải rác).
- **`docs/research/research-questions.md` §3 lỗi thời (2 chỗ):**
  - dòng 35: "hiện `ExperimentsController.cs:908` đang gán trùng `session.SatisfactionScore = computedTrust`" — code đã sửa (DEC-02, dòng 1809 hiện ghi "NEVER copy").
  - dòng 45: "cần tách sạch tín hiệu `LIKE`/`DISLIKE` … khỏi `ImplicitScore`" — code đã sửa (`InteractionsController.cs:880-881`).
  - dòng 43–46 (bảng trạng thái RQ3): "chưa có script Python đánh giá offline + bộ nhãn relevance" — đã có (GĐ2 xác minh CLI + template).

### 3.3 Experiment Plan — PARTIAL

- ✅ Within-subject D0/D1/D2; 12 block cân bằng; tách LEARNING/EVALUATION; Pilot 5–8 người & Main 24–36 (có lý giải); biến độc lập/phụ thuộc; định nghĩa vận hành mọi chỉ số + bảng kiểm định (Shapiro-Wilk, paired-t/Wilcoxon, Friedman, McNemar, Holm-Bonferroni, CI bootstrap, sensitivity analysis).
- ❌ **Thiếu tiêu chuẩn chọn người tham gia (Participant Eligibility).**
- ❌ **Thiếu mục Threats to Validity** (internal/external/construct/conclusion validity).
- ✅ Quy trình thu thập dữ liệu có (telemetry + consent gate + M10).

### 3.4 GVHD Decision Package — PASS cấu trúc (PENDING chữ ký)

- QD-1..QD-5 đầy đủ: nội dung, phương án, căn cứ, tác động code/pipeline, rủi ro nếu chưa chốt — kiểm tra lại toàn bộ ✅. QD-3 đã được cập nhật phản ánh code hiện tại (GĐ1).
- Sổ `PHASE-3.6-GVHD-DECISION-LOG.md`: **6/6 PENDING** — không có dấu hiệu tự phê duyệt nào ✅.
- Cần chữ ký: phiếu `PHASE-4.3-GVHD-DECISION-PACKAGE.md` (khu vực ký + ngày phê duyệt) — do GVHD thực hiện.

### 3.5 Research Ethics — PARTIAL

- ✅ Informed Consent đầy đủ (mẫu phiếu in/trực tuyến, checkbox, mã ẩn danh ParticipantCode).
- ✅ Quyền rút lui (nút Opt-out → `ResearchConsent=false`; SOP hủy dữ liệu → ABORTED + loại khỏi MAIN + nhật ký ẩn danh).
- ✅ Tối thiểu hóa dữ liệu; bảo mật qua mã ẩn danh.
- ❌ **Thiếu chính sách Retention & Deletion** (thời gian lưu trữ dữ liệu, thời điểm xóa/ẩn danh hóa vĩnh viễn sau nghiên cứu).
- ❌ **Thiếu mô tả quyền truy cập dữ liệu** (ai được xem dữ liệu thô: nghiên cứu viên? GVHD? phạm vi từng vai trò).

### 3.6 Technical Documentation — PARTIAL

- ✅ `system-architecture.md`, `frontend-design.md`: khớp; SASRec đã dọn đúng thành Future Work (DEC-06-6A hoàn tất).
- ❌ **`architecture/database-schema.md:129`**: `DashboardCondition (VARCHAR(10)): D0, D1, D2` — lỗi thời: schema hiện có **5 giá trị** `D0/D1/D2/D2_OFF/D2_ON` (CHECK của migration 006) trên **4 bảng** (Recommendations, RecommendationFeedbacks, UserInteractions, WidgetFeedbacks) + ExperimentResults.
- ❌ **`architecture/database-schema.md:114`**: mô tả `SatisfactionScore` là "mức độ hài lòng" — mâu thuẫn DEC-01/02 (giữ `SatisfactionScore` null riêng biệt, hài lòng đo bằng SUS/NASA-TLX/Trust độc lập).
- ❌ **`architecture/api-design.md` §2.1**: chỉ liệt kê `/auth/login`, `/auth/me`, `/auth/switch-role` — **thiếu** `/auth/consent`, `/auth/verify-otp`, `/auth/resend-otp`, `/auth/accept-invitation`, `/auth/invitation-details`, `/auth/forgot-password`, `/auth/reset-password`, `/auth/resend-verification`, `/auth/verify-email`, `/auth/logout`, `/admin/accounts/*` (tất cả đã triển khai).
- ✅ ETL/Evaluation CLI: đã có tài liệu Phase 4.3 evaluation-pipeline + báo cáo GĐ2 (khớp sau sửa 3 lỗi pipeline).
- ✅ Docker deployment: `DATABASE-PROVISIONING.md` + PILOT-RUNBOOK (đã cập nhật GĐ1) + compose e2e.

### 3.7 Final Research Report — PASS

- Đủ 6 chương; Ch1–4 hoàn thiện; **Ch5–6 giữ `[CHỜ DỮ LIỆU PILOT & MAIN STUDY]`** và Ch6 ghi rõ "báo cáo trung thực cả kết quả ủng hộ lẫn trái giả thuyết" ✅ — không điền số liệu giả.
- Nhất quán với research-questions (RQ1–RQ4/H1–H4), công thức A3, G-03, QD-5.

## 4. NỘI DUNG ĐÃ CÓ & TÁI SỬ DỤNG ĐƯỢC

Toàn bộ 14 tài liệu tham khảo + bảng O1 · kịch bản Giảng viên A–B · công thức A3 + quy tắc an toàn · bảng chỉ số–kiểm định đầy đủ · QD package nguyên vẹn · mẫu phiếu đồng thuận · SOP rút lui · 4 tài liệu kiến trúc · draft báo cáo Ch1–4.

## 5. NỘI DUNG THIẾU / MÂU THUẪN (tóm tắt)

Thiếu: Research Gap (mục riêng), đóng góp dự kiến (mục riêng), Participant Eligibility, Threats to Validity, Retention/Deletion, Data Access, 10 endpoint trong api-design.
Mâu thuẫn: research-questions §3 (3 chỗ), database-schema (2 chỗ), api-design §2.1.

## 6. DANH SÁCH CẦN CHỈNH SỬA (file:line cụ thể — CHƯA sửa, chờ duyệt)

| # | File | Vị trí | Nội dung cần sửa |
|---|---|---|---|
| 1 | `docs/research/research-questions.md` | dòng 35 | Xóa mô tả "gán trùng SatisfactionScore" (đã sửa ở code) |
| 2 | `docs/research/research-questions.md` | dòng 45 | Cập nhật "LIKE/DISLIKE đã tách khỏi ImplicitScore" |
| 3 | `docs/research/research-questions.md` | dòng 43–46 | Cập nhật bảng trạng thái RQ3: script offline + template GT đã có |
| 4 | `docs/architecture/database-schema.md` | dòng 129 | DashboardCondition: 5 giá trị (D0/D1/D2/D2_OFF/D2_ON) × 4 bảng telemetry + ExperimentResults |
| 5 | `docs/architecture/database-schema.md` | dòng 114 | SatisfactionScore: giữ null riêng biệt (DEC-01/02) |
| 6 | `docs/architecture/api-design.md` | §2.1 | Bổ sung 10 endpoint auth/consent/admin đã triển khai |
| 7 | `docs/experiments/experiment-plan.md` | mục 3 | Thêm Participant Eligibility + Threats to Validity |
| 8 | `docs/experiments/INFORMED-CONSENT-AND-ETHICS-PROTOCOL.md` | mục 3 | Thêm Retention & Deletion policy + Data Access |
| 9 | `docs/research/literature-review.md` | toàn văn | Thống nhất kiểu trích dẫn (author-year ↔ đánh số) |

## 7. BẢNG QD-1..QD-5 & TRẠNG THÁI PHÊ DUYỆT

| Mã | Nội dung | Trạng thái (2026-12-12) |
|---|---|---|
| QD-1 (G-03) | Ground Truth độc lập 76 cặp | `PENDING GVHD APPROVAL` — chặn B10/RQ3 |
| QD-2 (M-4) | Trọng số SEARCH +1.5 / RESIZE +1.0 | `PENDING GVHD APPROVAL` — chặn trước Main |
| QD-3 (FIND-A-03) | E=0.5; ẩn MatchPercentage/score ở D2_OFF | `PENDING GVHD APPROVAL` (văn bản đã khớp code) |
| QD-4 (DEC-01..06) | Khóa RQ/H, 12 tác vụ 4/4/4, SASRec→Future Work | `PENDING GVHD APPROVAL` |
| QD-5 (STAT-POL-01) | Chính sách thống kê | `PENDING GVHD APPROVAL` — chặn kiểm định suy luận |

**KHÔNG tự đánh dấu APPROVED** — chỉ thay đổi khi có xác nhận trực tiếp của GVHD.

## 8. VIỆC CẦN GVHD QUYẾT ĐỊNH

1. Ký QD-1..QD-5 (phiếu trình đã sẵn sàng).
2. Duyệt tiêu chuẩn chọn người tham gia (Pilot 5–8: sinh viên ngành nào? năm mấy? ràng buộc gì).
3. Duyệt chính sách lưu trữ/xóa dữ liệu (mốc thời gian cụ thể).
4. Xác nhận bảng kiểm định (mục 6 experiment-plan) trước khi chạy suy luận.

## 9. ĐỀ XUẤT THỨ TỰ TRIỂN KHAI (sau khi được duyệt)

1. Sửa 9 mục mục 6 (tài liệu) — ước 1 buổi.
2. Trình GVHD ký QD-1..QD-5.
3. Sau QD-1: tổ chức chấm 76 cặp → đóng băng SHA-256.
4. Sau QD-5 + Pilot: chạy pipeline đánh giá chính thức.
5. Commit tài liệu cập nhật (chờ lệnh riêng).

## 10. KẾT LUẬN MỨC ĐỘ SẴN SÀNG CỦA GĐ3

**GĐ3: 60% sẵn sàng — không chặn Pre-Pilot Acceptance, nhưng chưa thể nghiệm thu GĐ3.**

- Nền tảng tài liệu vững (3.1, 3.4, 3.7 PASS; 3.2–3.3–3.5–3.6 PARTIAL với 9 mục sửa cụ thể, không có mâu thuẫn khoa học nào).
- Mọi thiếu sót là **bổ sung/đồng bộ văn bản**, không ảnh hưởng tính đúng đắn khoa học đã chốt.
- Sau khi GVHD ký QD-1..QD-5 và 9 mục sửa được duyệt → GĐ3 đạt điều kiện nghiệm thu.
