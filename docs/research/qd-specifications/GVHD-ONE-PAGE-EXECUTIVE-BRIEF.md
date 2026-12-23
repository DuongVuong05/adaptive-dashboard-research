# TÓM TẮT 1 TRANG TRÌNH GIẢNG VIÊN HƯỚNG DẪN (EXECUTIVE BRIEF — BƯỚC 1)

- **Đề tài:** Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng (`AdaptiveDashboardResearch`)
- **Ngày lập:** 2026-12-23 (UTC+7)
- **Tài liệu chính cần ký duyệt:** [`PHASE-4.3-GVHD-DECISION-PACKAGE.md`](../phase-4.3-evaluation-pipeline/PHASE-4.3-GVHD-DECISION-PACKAGE.md) (**v1.1**)
- **Bộ đặc tả kỹ thuật chi tiết kèm theo:** `docs/research/qd-specifications/QD-1..QD-5*.md`
- **Trạng thái hiện tại:** **`APPROVED BY GVHD (2026-12-23)`** — GVHD đã phê duyệt nguyên vẹn toàn bộ phương án khuyến nghị (`QD-1..QD-5`, Eligibility, Retention 12 tháng / hủy khóa 30 ngày, ngưỡng Main `θ_vis=0.50`, `θ_dur=1000ms`, `M-1 Top-4`). Hệ thống kỹ thuật đã nghiệm thu Giai đoạn 1–3 (**178/0/83** backend tests, **31/31** Python pytest, Live DB đã áp migrations `000–006` và bật `EXPERIMENT_ACTIVE_PHASE=PILOT`). Bước kế tiếp: hoàn tất **BƯỚC 0** (4 UI smoke + Excel CSV) và **BƯỚC 3** (Pre-Pilot Acceptance) trước khi mời người tham gia Pilot Study.

---

## 5 Nhóm Quyết định Trình GVHD Xem Xét & Ký Duyệt *(Mọi mục đều đã có phương án khuyến nghị sẵn — chỉ cần tick hoặc sửa)*

| Mã | Quyết định cần chốt | Phương án khuyến nghị tóm tắt |
|---|---|---|
| **QD-1 (`G-03`)** | Ground Truth độc lập cho RQ3 | **PA-3 v1.1 (2 trục độc lập, không gộp):** (1) Primary GT = 76 cặp `(Role, Task, AllowedWidget)`, rubric `{0, 1, 2}`, 2 chuyên gia chấm mù + `ADJUDICATOR_01` hòa giải ($\kappa_w \ge 0.60$), hướng `3A` + `primary_focus_task_mapping` lập trước khi xem ranking (chấm **song song với Pilot**); (2) Secondary GT = phiếu `2A` ngoài hệ thống thang `0–2` ngay sau phiên; tách SHA-256 & 3 cohort. |
| **QD-2 (`M-4`)** | Trọng số hành vi (`SEARCH +1.5`, `RESIZE +1.0`) | **PA-D:** Giữ nguyên 8 trọng số hiện hành trên Live PILOT (`AlgorithmVersion = A3-HYBRID_WEIGHTED`, cấm sửa trọng số sau khi xem Pilot); chạy Offline Weight Sensitivity (`W_BASE`, `W_CORE6`, `W_UNIFORM`, `W_CAP20`) trên dữ liệu **MAIN** đã đóng băng + 3 biện pháp bảo vệ `UserPreferences` trước Main. |
| **QD-3 (`FIND-A-03`)** | `E = 0.5`, `MatchIndex` & độ sạch `D2_OFF` (RQ4) | Giữ `A3` ($0.4R + 0.4I + 0.2E$) & $E = 0.5$ khi thiếu Explicit (không renormalize). **Live PILOT giữ đóng băng** (dùng `AcceptanceRate_Proxy`/`PreviewRate_Proxy`, cấm so ngang Main). **Trước Main (BƯỚC 5):** bỏ sàn `50%` `MatchIndex` `:489`, ẩn Tab M5 + `403` `/api/preferences/me`, trung tính UI `D2_OFF`, sửa batch frozen & `forceRefresh`, thêm bảng append-only `DecisionEventHistory` + Impression Telemetry 10 trường (đề xuất `θ_vis = 0.50`, `θ_dur = 1000 ms`, Top-4 đồng bộ `M-1`). |
| **QD-4 (`DEC-01..06`, `RQ1–RQ4`)** | Khung học thuật, câu chữ RQ/H & phạm vi vai trò | Gắn banner `SUPERSEDED` lên sổ Phase 3.6 cũ; xác nhận `DEC-01..05` đã triển khai (`SatisfactionScore` tách biệt, 12 tác vụ `4/4/4`, 12 block within-subjects `D2_OFF/D2_ON`); sửa câu chữ **`RQ2/H2`** đúng thực tế code (**online `D2` = `A3` thuần**; `RECENCY_AWARE`/`POPULARITY` chạy offline `RQ3`; `SASRec` → Future Work). **Vai trò:** Pilot định lượng `LECTURER` + `STUDENT` (6–8 người, tránh lỗi `F3-08` `LEADERSHIP` miễn khóa) + 1–2 buổi rà soát đề `LEA-T1..T4` định tính; Main tuyển đủ **3 vai trò** + tách quyền coordinator `LEADERSHIP` ở BƯỚC 5. |
| **QD-5 (`STAT-POL-01`, `QD-5b`)** | Chính sách thống kê, Carryover, Power & 8 chỉ số | Primary Outcomes rõ ràng cho từng RQ (tách `H2a: D1 vs D2_OFF`, `H2b: D1 vs D2_ON`; H4 `Raw NASA-TLX` Safety Check + 95% CI với biên đề xuất $\Delta_{\text{TLX}} = +5.0/100$); $\alpha = 0.05$ hai phía; Friedman + Shapiro-Wilk/Paired-$t$/Wilcoxon/McNemar + Holm-Bonferroni theo 3 Test Families (`F1/F2/F3`); Missing/Failed/Outliers (`3×IQR`, không xóa); Carryover (phân tầng + Hills-Armitage + first-period bổ trợ `D2_OFF(OFF_FIRST)` vs `D2_ON(ON_FIRST)`); Power Analysis sau Pilot chốt $N$ bội số 12 (ưu tiên 36); đồng bộ `QD-5b` với QD-3. |

## 2 Mục Đạo đức & Bảo vệ Dữ liệu Cần GVHD Tick Chốt (Mục 3b/3c Phiếu Consent)
- **Lưu trữ & Xóa dữ liệu (Retention/Deletion):** Đề xuất giữ dữ liệu ẩn danh (`ParticipantCode`) **12 tháng sau khi bảo vệ nghiệm thu**, sau đó xóa dữ liệu thô cấp bản ghi và chỉ giữ số liệu tổng hợp.
- **Hủy khóa định danh (Họ tên ↔ `ParticipantCode`):** Chỉ điều phối viên giữ ngoài hệ thống và hủy **tối đa 30 ngày sau khi đóng Main Study** và kiểm tra xong toàn vẹn dữ liệu.

## Lộ trình Ngay Sau Khi GVHD Ký Duyệt (Xem `FINAL-STEPS-ROADMAP.md` v1.1)
1. **Song song trước ký (BƯỚC 0):** Chạy tay 4 UI smoke checks trên trình duyệt + mở 2 file M10 CSV trên Excel.
2. **Ngay sau ký (BƯỚC 3–4):** Pre-Pilot Acceptance → Chạy **Pilot 5–8 người thật** (trên Live PILOT đóng băng) **song song** chấm **GT 76 cặp** → Power Analysis chốt cỡ mẫu Main.
3. **Trước Main (BƯỚC 5–7):** Triển khai đồng bộ 1 lần các bản vá Pre-Main & chạy kiểm chứng `V3-01..V3-10` + `V1a–V4` → Đóng băng RC → Chạy **Main Study (24–36 người mới)** → Phân tích & Bảo vệ.
