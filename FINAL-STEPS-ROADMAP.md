# FINAL-STEPS-ROADMAP — LỘ TRÌNH CÁC BƯỚC CUỐI HOÀN THÀNH DỰ ÁN & ĐƯA NGƯỜI DÙNG THẬT VÀO THỬ NGHIỆM

- **Phiên bản:** v1.1 — remediation theo rà soát Senior Architect & Research Methodology (5 lỗi logic/quy trình)
- **Ngày cập nhật:** 2026-12-23 (UTC+7)
- **Dự án:** AdaptiveDashboardResearch
- **Thay thế:** phần lộ trình của `PROJECT-COMPLETION-AUDIT-AND-ROADMAP.md` (11/12/2026) và bản FINAL-STEPS-ROADMAP v1.0 (cùng ngày — có vòng lặp phụ thuộc, đã khắc phục).
- **Nguyên tắc quản trị (bất biến):** mọi kết luận dựa trên bằng chứng chạy lại thực tế; **tuyệt đối không tự đánh dấu `APPROVED`** cho bất kỳ quyết định GVHD nào khi chưa có chữ ký/văn bản trực tiếp; **Live PILOT đóng băng** — không sửa code/thuật toán/trọng số giữa đợt thu dữ liệu người thật; không git commit/push khi chưa có lệnh riêng của chủ dự án.

---

## 0. TÓM TẮT — 8 BƯỚC TUYẾN TÍNH (DAG SẠCH, 0 VÒNG LẶP)

Chuỗi phụ thuộc một chiều: **BƯỚC 0/1 (song song, làm ngay) → BƯỚC 2 → BƯỚC 3 → BƯỚC 4 → BƯỚC 5 → BƯỚC 6 → BƯỚC 7**. Mỗi bước sau **chỉ** phụ thuộc các bước trước nó.

| # | Bước | Nội dung gọn | Phụ thuộc | Dự kiến* |
|---|---|---|---|---|
| 0 | Việc kỹ thuật độc lập | 4 UI smoke + mở 2 M10 CSV bằng Excel + rà soát Git | — (làm ngay) | 0.5–1 ngày |
| 1 | Hoàn thiện hồ sơ QD & gửi GVHD 1 lần | Xuất file bộ đặc tả QD-1..QD-5 + cập nhật Decision Package v1.1 + gửi trọn gói | — (làm ngay, song song BƯỚC 0) | 1–2 ngày |
| 2 | **GVHD ký duyệt** (gate cứng) | Ký QD-1..5 + Eligibility + Retention + ngưỡng Main | BƯỚC 1 | Phụ thuộc GVHD |
| 3 | Pre-Pilot Acceptance | 13/13 B11, chữ ký GVHD, tài khoản PILOT_*, phiếu consent + 2A | BƯỚC 0, BƯỚC 2 | 0.5–1 ngày |
| 4 | **Pilot 5–8 người thật** + chấm GT 76 cặp song song + power analysis | Proxy trên Live PILOT đóng băng; κ_w ≥ 0.60 + SHA-256; trình GVHD duyệt cỡ mẫu | BƯỚC 3 | Pilot 1–2 tuần; GT 1–2 tuần (song song) |
| 5 | Kỹ thuật Pre-Main (Step 6) + V3-01..V3-10 & V1a–V4 + đóng băng RC | Đồng bộ 1 lần mọi cải tiến đo lường/chống rò rỉ; regression suite; freeze RC | BƯỚC 4 (+ GVHD duyệt cỡ mẫu) | 3–5 ngày |
| 6 | **Main Study 24–36 người mới** | MAIN phase, đủ 12 block, không trùng Pilot | BƯỚC 5 | 3–6 tuần |
| 7 | Phân tích chính thức, báo cáo & bảo vệ | RQ1–RQ4/H1–H4; weight sensitivity trên MAIN; Chương 5–6; slide | BƯỚC 6 | 2–4 tuần |

*Chỉ mang tính tham chiếu; tổng dự kiến ~2.5–3.5 tháng từ hôm nay (rủi ro lớn nhất là thời gian chờ GVHD ký).

**Mục tiêu cuối theo yêu cầu dự án:** Pilot 5–8 người thật đủ 4 điều kiện `D0 → D1 → D2_OFF → D2_ON` + phiếu Secondary GT (2A); Main 24–36 người mới đủ 12 block; Ground Truth độc lập G-03 (76 cặp, κ_w ≥ 0.60, SHA-256); phân tích đủ RQ1–RQ4/H1–H4; điền Chương 5–6; demo Giảng viên A/B; gói tái lập 1 lệnh và bảo vệ.

---

## 1. BASELINE ĐÃ XÁC MINH (rà soát trực tiếp repo + code ngày 23/12/2026)

| Hạng mục | Trạng thái thực tế | Bằng chứng |
|---|---|---|
| GĐ1 + GĐ2 + GĐ3 | ✅ Hoàn tất, **đã commit đủ 19 file / 5 commit** (`cd0802d`…`d1cbf59`) | `G1-G2-G3-COMMIT-EXECUTION-REPORT.md` |
| Backend tests | ✅ **178/0/83** (3/3 lần trên DB sạch) | `G1-FINAL-ACCEPTANCE-REPORT.md` §4 |
| Python pipeline | ✅ **31/31 pytest** + CLI `--from-db` chạy trọn vẹn, anti-leakage fail-closed | `G2-PIPELINE-VALIDITY-REPORT.md` §1.8, §2.4 |
| Live DB | ✅ Backup `live_db_pre_006_20261211_215153.dump`; áp đủ migration 000–006; `.env` `EXPERIMENT_ACTIVE_PHASE=PILOT` | `backups/`, `.env:41`, G1 §1.3–1.4 |
| E2E 13 smoke checks | ⚠️ 8/13 xanh; **#5, #7, #8, #9, #10 chờ chạy tay trên trình duyệt**; #12 telemetry chờ đợt vận hành | G1 §6 |
| Quyết định GVHD | ⏸️ Decision log **6/6 PENDING**; package **`PENDING GVHD APPROVAL`** (khu vực chữ ký trống) | `docs/PHASE-3.6-GVHD-DECISION-LOG.md`; `PHASE-4.3-GVHD-DECISION-PACKAGE.md:127-133` |
| **F3-08 — LEADERSHIP được miễn khóa điều kiện (như ADMIN)** | ⚠️ **ĐÃ XÁC MINH TRÊN CODE** (3 tầng): backend thuật toán + feed, backend khóa điều kiện phiên, frontend khóa chọn A3 | `RecommendationsController.cs:176-181`; `DashboardController.cs:1955-1964`; `RecommendationCard.tsx:52` |
| Bất nhất MatchPercentage | ⚠️ Đường sinh batch `:337` honest 0–100; **đường reuse `:489` còn clamp 50–99** (hoãn sửa theo D1) | `RecommendationEngineService.cs:337, 489`; `G1-FOLLOWUP-AUDIT-REPORT.md:79` |
| RecommendationFeedbacks | ⚠️ Ràng buộc **unique 1:1 theo RecommendationId** khiến bảng hiện hành **ghi đè tại chỗ (chưa append-only)** — chính là lý do bắt buộc tạo bảng `DecisionEventHistory` append-only riêng ở BƯỚC 5.2 (nhiều sự kiện trên 1 RecommendationId) | `ApplicationDbContext.cs:483` |
| Bộ đặc tả QD-1..QD-3 | ⏸️ **Đã hoàn thiện nội dung trong phiên rà soát kiến trúc (PA-3 v1.1 / PA-D / Patch 6) nhưng CHƯA được ghi thành file trên repo** → bắt buộc xuất file chính thức ở BƯỚC 1 | Rà soát toàn repo 23/12/2026: 0 file chứa các nội dung này |
| Kiểm chứng Pre-Main (V3-01..V3-10) | ⏸️ **0/10 NOT EXECUTED** — chưa có kịch bản kiểm chứng nào được chạy | Hồ sơ rà soát kiến trúc (chưa xuất file) |
| Source Contract Pre-Main | ⏸️ **8 mục `NEEDS SOURCE CONTRACT CONFIRMATION`** — điều kiện tiên quyết của BƯỚC 5 | Hồ sơ rà soát kiến trúc (chưa xuất file) |
| Ground Truth G-03 | ⏸️ Chỉ có template rỗng; **0 cặp đã chấm** | `data/ground_truth/task_widget_relevance_template.csv` |
| Dữ liệu người thật | ⏸️ 0 phiên Pilot, 0 phiên Main (9 phiên legacy giữ nguyên) | G1 §7 |
| Tài liệu nghiên cứu | ✅ Đã khớp code/thiết kế (G3 remediation, 9 mục + 1 bổ sung) | `G3-DOCUMENTATION-REMEDIATION-REPORT.md` |
| Git | ⚠️ Còn 2 file untracked (`FINAL-COMMIT-PLAN-G1-G2-G3.md`, `G1-G2-G3-COMMIT-EXECUTION-REPORT.md`); **chưa push** (remote `origin` đã cấu hình) | `git status` |

---

## 2. BỘ ĐẶC TẢ QD-1..QD-3 ĐÃ RÀ SOÁT NỘI BỘ (ghi nhận chuẩn — xuất file chính thức ở BƯỚC 1)

Nội dung dưới đây đã hoàn thiện trong phiên rà soát kiến trúc nhưng chưa có file trên repo. **BƯỚC 1** sẽ xuất bộ đặc tả chuẩn ra `docs/` và đồng bộ vào `PHASE-4.3-GVHD-DECISION-PACKAGE.md` v1.1 trước khi trình GVHD.

### QD-1 (PA-3 v1.1) — Ground Truth 2 trục độc lập
- **Primary GT:** 76 cặp `(Role, Task, AllowedWidget)`, rubric 3 mức `{0, 1, 2}`, 2 chuyên gia độc lập chấm mù + `ADJUDICATOR_01` hòa giải (228 dòng), κ_w ≥ 0.60, đánh giá theo hướng 3A; file `primary_focus_task_mapping_v1.0.0.csv` lập **trước khi xem bất kỳ kết quả ranking nào**.
- **Secondary GT:** phiếu `(User, Widget)` thang 0–2 bên ngoài hệ thống (2A) ngay sau phiên.
- **Không gộp 2 trục**; tách SHA-256 riêng trong `manifest.json`; báo cáo tách **3 cohort** (Cold-start, Overall warm, Explicit-active); **không gộp dữ liệu PILOT và MAIN**.

### QD-2 (PA-D) — Interaction Weights
- **Giữ nguyên 8 trọng số production trên Live PILOT** (`AlgorithmVersion = A3-HYBRID_WEIGHTED`); **không chỉnh trọng số sau khi nhìn kết quả Pilot** (anti-p-hacking).
- **4 cấu hình Offline Weight Sensitivity** (`W_BASE`, `W_CORE6`, `W_UNIFORM` tắt dwell bonus, `W_CAP20` scale sensitivity) chạy **offline trên dữ liệu MAIN sau khi đóng băng**, kiểm chứng **V1a–V4** (`qd2-canon-v1.0`).

### QD-3 (Patch 6) — Ranking & D2_OFF
- Giữ `A3 = 0.4R + 0.4I + 0.2E`, `E = 0.5` khi `ExplicitScore == null`, **không renormalize**.
- **Live PILOT giữ nguyên đóng băng** (không sửa code trước Pilot); trong Pilot dùng `AcceptanceRate_Proxy` / `PreviewRate_Proxy` trên **N_eligible_to_display (Rank ≤ 4 của CanonicalBatch)**, trả `null/NA` nếu mẫu số = 0, **cấm so sánh trực tiếp với Main Study**.
- Toàn bộ cải tiến đo lường & chống rò rỉ (Impression Telemetry 10 trường + pipeline 2 công đoạn EventId Integrity → CanonicalBatch, bảng append-only `DecisionEventHistory` + 2 unique index + PostgreSQL 23505 recovery + reconciliation, sửa MatchIndex `:489` bỏ sàn 50%, ẩn Tab M5 + `403 GET /api/preferences/me`, trung tính hóa UI D2_OFF, sửa batch frozen, khóa forceRefresh cold-start) thực hiện **đồng bộ 1 lần duy nhất trước Main Study** sau khi chốt đủ **8 mục Source Contract** và có **GVHD Approval**, rồi kiểm chứng **V3-01 → V3-10**.

---

## 3. CÁC BƯỚC CUỐI (THỨ TỰ PHỤ THUỘC MỘT CHIỀU)

### BƯỚC 0 — VIỆC KỸ THUẬT ĐỘC LẬP *(làm ngay — KHÔNG gửi gì cho GVHD ở bước này)*

| Việc | Chi tiết | Đầu ra |
|---|---|---|
| 0.1 | Chạy tay 4 UI smoke trên trình duyệt thật (E2E `adaptive-e2e` hoặc Live): #5 khóa mode, #7 LEARNING đếm ngược 180s, #8 D2_OFF ẩn reason/score/MatchPercentage, #9 D2_ON hiện đủ, #10 Accept/Undo + reload + logout/login | 13/13 checklist B11 có kết quả ghi nhận |
| 0.2 | Tải 2 M10 CSV (results, surveys) và **mở trực tiếp bằng Microsoft Excel** — BOM UTF-8, tiếng Việt, cột `ConditionSequenceIndex`, 0 PII | Ghi nhận PASS/FAIL vào báo cáo 0.1 |
| 0.3 | Rà soát & dọn Git: 2 file untracked còn lại (plan + execution report) — **chỉ commit khi có lệnh riêng của chủ dự án**; push tuyệt đối chờ lệnh | `git status` sạch hoặc danh sách chờ duyệt ghi rõ |

**PASS:** 13/13 B11 đã chạy và ghi kết quả; 2 CSV mở được bằng Excel đúng chuẩn; trạng thái Git được xử lý/xuất trình rõ.

---

### BƯỚC 1 — HOÀN THIỆN & XUẤT FILE BỘ ĐẶC TẢ QD-1..QD-5 + CẬP NHẬT DECISION PACKAGE v1.1 + GỬI 1 LẦN DUY NHẤT *(song song BƯỚC 0)*

| Việc | Chi tiết |
|---|---|
| 1.1 | **Chốt nội bộ nốt các mục còn mở:** QD-3 (chờ xác nhận khóa của chủ dự án); **QD-4** (DEC-01..06 & RQ1–RQ4 + **phạm vi vai trò tuyển LEADERSHIP**); **QD-5** (primary outcome; carryover Condition × ExplanationOrder/Period/Sequence + phân tích bổ trợ first-period `D2_OFF(OFF_FIRST)` vs `D2_ON(ON_FIRST)`; đồng bộ QD-5b; kế hoạch power analysis); **Pre-Pilot Acceptance Checklist** (dẫn chiếu 13 mục B11 + 5 exit criteria `PILOT-RUNBOOK.md:113-117` — không tạo bộ mới) |
| 1.2 | **Xuất bộ đặc tả chuẩn ra file chính thức trong `docs/`**: QD-1 (PA-3 v1.1), QD-2 (PA-D), QD-3 (Patch 6) theo đúng nội dung §2 — các đặc tả này đã hoàn thiện trong phiên rà soát kiến trúc nhưng chưa có file trên repo |
| 1.3 | **Cập nhật đồng bộ `PHASE-4.3-GVHD-DECISION-PACKAGE.md` → v1.1**: đối chiếu QD-1..QD-5 với bộ đặc tả; kèm phương án đề xuất **Eligibility**, **Retention/Deletion**, **ngưỡng θ_vis/θ_dur**, **Top-4 vs Top-6/7** (giữ nhãn PENDING/DRAFT, để trống chữ ký) |
| 1.4 | **Gửi trọn gói 1 lần duy nhất cho GVHD** kèm tóm tắt 1 trang — không gửi bản package thiếu trước khi xong 1.1–1.3 |

**PASS:** Bộ đặc tả đã có file chính thức; package v1.1 nhất quán với bộ đặc tả; hồ sơ đã gửi GVHD đúng 1 lần.

---

### BƯỚC 2 — GVHD KÝ DUYỆT *(GATE CỨNG — chặn mọi tuyển người thật nếu chưa xong)*

- Ký/duyệt: **QD-1..QD-5** + **Eligibility** + **Retention/Deletion** + **ngưỡng Main**.
- Cập nhật `PHASE-3.6-GVHD-DECISION-LOG.md`: từng mục `PENDING → APPROVED/REJECTED` **chỉ khi có chữ ký/văn bản trực tiếp từ GVHD** (tuyệt đối không tự cập nhật trước).
- Nếu GVHD yêu cầu chỉnh sửa → quay lại BƯỚC 1, cập nhật đặc tả + package, trình lại.

**PASS:** 6/6 không còn PENDING với các mục bắt buộc trước Pilot (tối thiểu: QD-3, QD-4, Eligibility, Consent); QD-1/QD-2/QD-5 bắt buộc trước khi chạy đánh giá chính thức/Main (nếu GVHD ký gộp một lượt thì càng tốt).

---

### BƯỚC 3 — PRE-PILOT ACCEPTANCE *(giữ nguyên Live PILOT đóng băng)*

- Kiểm tra chéo: 13/13 B11 ✅ (BƯỚC 0.1), 2 CSV Excel ✅ (0.2), Git đã duyệt (0.3), chữ ký GVHD (BƯỚC 2).
- Chuẩn bị vận hành: tài khoản thật `PILOT_*` (luồng admin OTP → CreateMember → invitation → accept — đã kiểm chứng G1 check #3); phiếu Informed Consent in sẵn; **phiếu Secondary GT (2A) in sẵn**; lịch phiên.
- **Cam kết vận hành — Live PILOT đóng băng:** không sửa code/thuật toán/trọng số trước và trong suốt đợt Pilot. **Lý do kỹ thuật-khoa học:** (1) giữ nguyên baseline **178/0/83 đã nghiệm thu G1** — mọi sửa đổi code lúc này buộc phải chạy lại toàn bộ chuỗi nghiệm thu; (2) Pilot chỉ kiểm chứng **tính khả thi quy trình, độ hiểu đề bài và ước lượng phương sai** — không cần hệ đo lường hoàn chỉnh của Main; mọi cải tiến đo lường/chống rò rỉ được dồn về BƯỚC 5 (đồng bộ 1 lần, sau GVHD Approval).

**PASS:** Mọi điều kiện của G1 "PASS WITH CONDITIONS" đã được gỡ; sẵn sàng tuyển người thật.

---

### BƯỚC 4 — PILOT STUDY (5–8 NGƯỜI THẬT) + CHẤM GROUND TRUTH G-03 SONG SONG + PILOT EVALUATION & POWER ANALYSIS

**4a. Tuyển & vận hành Pilot (trên Live PILOT đóng băng):**
- Tuyển 5–8 người theo Eligibility đã ký; **ký Informed Consent trước khi bật tracking** (từ chối → `consentSkipped`, 0 dòng dữ liệu — hợp đồng PP_09).
- Chạy đủ 4 điều kiện `D0 → D1 → D2_OFF → D2_ON`; thu phiếu **Secondary GT (2A)** ngoài hệ thống ngay sau phiên.
- **E3-1 (kiểm soát loại trừ F3-08):** không đưa bất kỳ tài khoản **LEADERSHIP chưa khóa** vào tập controlled — vai trò này hiện được code miễn khóa thuật toán A3 và miễn chặn D0/D1 (như ADMIN); nếu buộc phải dùng thì ghi rõ loại trừ khỏi mọi phân tích.

**4b. Chấm Ground Truth G-03 — SONG SONG với Pilot** *(không phụ thuộc dữ liệu Pilot; chỉ cần QD-1 đã ký):*
- 2 chuyên gia độc lập chấm mù **76 cặp rubric 0–1–2** + `ADJUDICATOR_01` hòa giải (**228 dòng**); xác minh **κ_w ≥ 0.60**.
- Lập `primary_focus_task_mapping_v1.0.0.csv` **trước khi xem ranking**; khóa **SHA-256 riêng** vào `manifest.json` (Primary và Secondary GT tách riêng).

**4c. Pilot Evaluation & Power Analysis:**
- Chạy pipeline trên dữ liệu Pilot với **`AcceptanceRate_Proxy` / `PreviewRate_Proxy` trên N_eligible_to_display (Rank ≤ 4 của CanonicalBatch)**; trả `null/NA` nếu mẫu số = 0; **cấm so sánh trực tiếp với AcceptanceRate/PreviewRate trên N_actually_displayed của Main Study** (2 công đoạn đo lường Main chưa được triển khai cho đến BƯỚC 5).
- Ghi nhận **W3-1..W3-4** (chất lượng telemetry: đủ trường, đủ điều kiện, 0 orphan/duplicate); kiểm tra thời lượng phiên, độ rõ đề bài, độ khó tương đương.
- **W_BASE parity / pipeline sanity**: chỉ kiểm chứng khả năng tái dựng kỹ thuật của pipeline với cấu hình `W_BASE` — **tuyệt đối không dùng dữ liệu Pilot 5–8 người để chỉnh trọng số production** (anti-p-hacking, theo QD-2 PA-D).
- **Power analysis** từ phương sai Pilot → chốt cỡ mẫu Main (power ≥ 0.80) → **trình GVHD duyệt cỡ mẫu sang Main**.

**PASS (RUNBOOK 5 điều kiện):** ≥ 5 phiên COMPLETED đủ 4 điều kiện; tỷ lệ mất telemetry < 5%; 0 lỗi P0; 0 orphan/duplicate; code freeze giữ nguyên trong đợt; GT κ_w ≥ 0.60 + SHA-256 đóng băng.

---

### BƯỚC 5 — TRIỂN KHAI KỸ THUẬT PRE-MAIN (STEP 6) + KIỂM CHỨNG V3-01..V3-10 & QD-2 V1a–V4 + ĐÓNG BĂNG RELEASE CANDIDATE

**Điều kiện tiên quyết trước khi viết code:** chốt đủ **8 mục Source Contract (`NEEDS SOURCE CONTRACT CONFIRMATION`)** + có **GVHD Approval** cho kế hoạch Pre-Main. Toàn bộ kiểm chứng **V3-01 → V3-10 hiện trạng thái 0/10 NOT EXECUTED** — chỉ được đánh dấu PASS khi đã chạy thực tế.

Triển khai **đồng bộ 1 lần duy nhất** (không rải nhiều đợt) toàn bộ hạng mục:

| # | Hạng mục | Ghi chú |
|---|---|---|
| 5.1 | **Impression Telemetry 10 trường** + pipeline 2 công đoạn **EventId Integrity → CanonicalBatch**; cập nhật `user_acceptance_metrics.py` | Thay cho đo lường proxy của Pilot; chỉ dùng cho Main |
| 5.2 | Bảng append-only **`DecisionEventHistory`** + 2 unique index + **PostgreSQL 23505 recovery** + reconciliation | Ràng buộc unique 1:1 theo RecommendationId trên `RecommendationFeedbacks` (`ApplicationDbContext.cs:483`) khiến bảng hiện hành **ghi đè tại chỗ (chưa append-only)** — đây là lý do bắt buộc tạo bảng `DecisionEventHistory` append-only riêng (nhiều sự kiện trên 1 RecommendationId) |
| 5.3 | **MatchIndex nhánh reuse `:489`**: bỏ sàn 50% (đồng nhất honest 0–100 với `:337`) | Display-only — thực hiện theo D1 sau Pilot |
| 5.4 | Ẩn **InteractionDrawer Tab M5** + trả `403 Forbidden` cho `GET /api/preferences/me` trong D2_OFF/D0/D1; trung tính hóa nhãn UI D2_OFF | |
| 5.5 | Sửa **batch PENDING/IGNORED sinh thừa khi `IsProfileFrozen == true`**; khóa **forceRefresh** cold-start (`RecommendationCard.tsx:308`) | |
| 5.6 | **Tách quyền LEADERSHIP** khỏi `RoleCodes.Leadership` (coordinator riêng) — **chỉ khi QD-4 quyết định Main tuyển LEADERSHIP làm participant** (khắc phục F3-08 cho Main) | |
| 5.7 | **3 biện pháp bảo vệ UserPreferences** (QD-2): immutable freeze snapshot; khóa/audit reset khi freeze; cô lập UserPreferences trong D2_LEARNING | |
| 5.8 | Script **offline weight sensitivity replay QD-2** (`W_BASE`, `W_CORE6`, `W_UNIFORM`, `W_CAP20`) — cài đặt ở đây, **chạy chính thức ở BƯỚC 7 trên dữ liệu MAIN** | |
| 5.9 | Chạy đủ regression: **178/0/83 + 31/31 + test mới cho V3-01..V3-10 & QD-2 V1a–V4**; đồng bộ văn bản (package, `research-questions.md`, `experiment-plan.md`); **đóng băng RC** (commit tag + SHA + `AlgorithmVersion` nhất quán) | |

**PASS:** Suite xanh; V3-01..V3-10 + V1a–V4 có bằng chứng thực thi; RC đã đóng băng; từ đây đến hết Main **không đổi** thuật toán/trọng số/điều kiện (trừ fix P0 có ghi chú + duyệt riêng).

---

### BƯỚC 6 — MAIN STUDY (24–36 NGƯỜI THAM GIA MỚI, KHÔNG TRÙNG PILOT)

- Chuyển `EXPERIMENT_ACTIVE_PHASE=MAIN` (migration/backup theo RUNBOOK — chỉ thực hiện khi có lệnh của chủ dự án).
- Tuyển người tham gia **mới hoàn toàn** theo cỡ mẫu đã được GVHD duyệt (từ power analysis ở 4c); cân bằng đủ **12 block counterbalancing**.
- Consent trước khi tracking; thu phiếu Secondary GT (2A) sau mỗi phiên.
- Giám sát định kỳ: ẩn danh `ParticipantCode`, cân bằng block, 0 đổi thuật toán/trọng số giữa chừng.

**PASS:** Đạt cỡ mẫu mục tiêu (hoặc công bố rõ tính thăm dò nếu dưới 24); block cân bằng; GT không rò rỉ; không gộp dữ liệu PILOT vào MAIN.

---

### BƯỚC 7 — PHÂN TÍCH CHÍNH THỨC, BÁO CÁO & BẢO VỆ

- Chạy kiểm định chính thức cho đủ **RQ1–RQ4 / H1–H4**: mô tả + paired-t/Wilcoxon + Friedman + Holm-Bonferroni + McNemar + effect size + 95% CI.
- **2 trục GT tách biệt + 3 cohort (Cold-start, Overall warm, Explicit-active)** (RQ3); **không gộp PILOT và MAIN**.
- **Offline Weight Sensitivity Analysis QD-2** (`W_BASE`, `W_CORE6`, `W_UNIFORM`, `W_CAP20`) chạy chính thức **offline trên dữ liệu MAIN đã đóng băng**, kiểm chứng **V1a–V4** (`qd2-canon-v1.0`).
- Phân tích **carryover Condition × ExplanationOrder/Period/Sequence** (RQ4) + phân tích bổ trợ first-period `D2_OFF(OFF_FIRST)` vs `D2_ON(ON_FIRST)`.
- Điền hoàn chỉnh **Chương 5 (Kết quả)** và **Chương 6 (Thảo luận & Kết luận)** (thay `[CHỜ DỮ LIỆU PILOT & MAIN STUDY]`); xuất biểu đồ matplotlib; kịch bản demo trực tiếp Giảng viên A/B.
- Báo cáo trung thực cả kết quả ủng hộ lẫn trái giả thuyết + threats to validity (8 đe dọa, `experiment-plan.md` 3c).
- Gói tái lập: mã nguồn + seed + hướng dẫn 1 lệnh + dữ liệu ẩn danh + SHA manifest.

**PASS:** Tái lập được 100% bảng số liệu/biểu đồ; slide sẵn sàng; bảo vệ đề tài.

---

## 4. GATE TỔNG & TRÁCH NHIỆM

| Gate | Điều kiện | Ai xác nhận |
|---|---|---|
| G0 → Pre-Pilot Acceptance | BƯỚC 0 PASS + BƯỚC 2 PASS (chữ ký GVHD) | Chủ dự án (+ GVHD) |
| G1 → Tuyển Pilot | BƯỚC 3 PASS | GVHD + chủ dự án |
| G2 → Chuyển Main | BƯỚC 4 PASS (5/5 exit criteria + κ_w ≥ 0.60 + power analysis) + GVHD duyệt cỡ mẫu | GVHD |
| G3 → Đóng băng RC (trước khi mở Main Study) | **G2 PASS** + BƯỚC 5 PASS (suite xanh, V3-01..V3-10 & V1a–V4 có bằng chứng, SHA ghi nhận) | Chủ dự án |
| G4 → Bảo vệ | BƯỚC 6 PASS + BƯỚC 7 PASS (tái lập 100%) | Chủ dự án + hội đồng |

## 5. RỦI RO & GIẢM THIỂU

| Rủi ro | Mức | Giảm thiểu |
|---|---|---|
| GVHD chậm ký QD | **Cao** (treo toàn bộ) | Gửi trọn gói 1 lần ở BƯỚC 1.4; mọi mục đều có phương án đề xuất để GVHD chỉ tick/sửa |
| **F3-08 — LEADERSHIP lọt vào tập controlled** | Cao | E3-1 ở BƯỚC 4 (loại trừ/kiểm soát); nếu Main tuyển LEADERSHIP → tách quyền coordinator ở BƯỚC 5.6 |
| Ghi nhớ tác vụ giữa các điều kiện (memorization) | Cao | Biến thể tham số tương đương (Set A/B/C/D) + phân tích carryover ở BƯỚC 7 |
| κ_w < 0.60 khi chấm GT | Trung bình | Vòng chấm 2 (làm rõ rubric); hòa giải 100% trước khi tính κ |
| Thiếu người tham gia (< 24 cho Main) | Trung bình | Lịch tuyển sớm; nếu thiếu: công bố thăm dò + CI 95% + effect size |
| Đo lường Main (telemetry/CanonicalBatch) chưa kiểm chứng trên dữ liệu thật trước Main | Trung bình | Proxy + W3-1..W3-4 ở Pilot kiểm chứng dữ liệu nền; toàn bộ V3-01..V3-10 bắt buộc xanh trước khi đóng băng RC |
| Regression khi sửa Pre-Main | Trung bình | Mỗi hạng mục BƯỚC 5 kèm test + suite đầy đủ trên DB sạch; triển khai đồng bộ 1 lần, có SHA RC để quay lui |

## 6. VIỆC LÀM NGAY (3 việc đầu, không cần chờ GVHD)

1. **BƯỚC 0.1–0.2:** chạy 4 UI smoke + mở 2 M10 CSV bằng Excel — khoảng 30–60 phút, cần chủ dự án thao tác tay.
2. **BƯỚC 1:** xuất bộ đặc tả QD-1..QD-3 ra `docs/` + chốt nốt QD-3/QD-4/QD-5 nội bộ + cập nhật Decision Package v1.1, rồi **gửi GVHD trọn gói 1 lần**.
3. **BƯỚC 0.3:** commit 2 file untracked (+ bản lộ trình này) — **chỉ khi có lệnh riêng của chủ dự án**; push chờ lệnh riêng.

---
*Bản lộ trình này thay thế phần "Remediation Roadmap" của `PROJECT-COMPLETION-AUDIT-AND-ROADMAP.md` (11/12/2026) và FINAL-STEPS-ROADMAP v1.0 (23/12/2026). Mọi bước thực thi cụ thể (sửa code, migration, tuyển người) vẫn chờ phê duyệt riêng của chủ dự án theo đúng quy tắc quản trị dự án.*
