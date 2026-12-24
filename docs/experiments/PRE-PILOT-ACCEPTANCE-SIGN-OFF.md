# BIÊN BẢN NGHIỆM THU TRƯỚC PILOT (PRE-PILOT ACCEPTANCE SIGN-OFF — BƯỚC 3)

- **Dự án:** AdaptiveDashboardResearch
- **Ngày khởi tạo biên bản:** `2026-12-23` (UTC+7) — **cập nhật:** `2026-12-24` (`PP-06`, `PP-07` PASS)
- **Mục đích:** Xác nhận toàn bộ **10 điều kiện `PP-01` → `PP-10`** trước khi chính thức mời 6–8 người tham gia (`3–4 LECTURER` + `3–4 STUDENT`) thực hiện Pilot Study (BƯỚC 4a) song song với 2 chuyên gia chấm mù 76 cặp Primary GT (BƯỚC 4b).
- **Trạng thái hiện tại của cổng Pre-Pilot:** **`8/10 PASS — AWAITING PP-08 (PRINT/GOOGLE FORM) & PP-09 (CREATE 6–8 PILOT_* ACCOUNTS)`** *(toàn bộ cổng kỹ thuật đã xanh 100%; chỉ còn chuẩn bị phiếu & tạo 6–8 tài khoản thật để ký `GO FOR PILOT STUDY`).*

---

## 1. BẢNG ĐỐI CHIẾU 10 ĐIỀU KIỆN PRE-PILOT (`PP-01` → `PP-10`)

| Mã | Hạng mục kiểm chứng | Nguồn bằng chứng | Trạng thái cập nhật (`2026-12-23`) | Kết quả chốt cuối |
|---|---|---|---|---|
| **PP-01** | GVHD phê duyệt trọn bộ `QD-1..QD-5`, Eligibility (`PA3-A`/`PA4-M1`), Retention/Deletion (12 tháng lưu ẩn danh, 30 ngày hủy khóa định danh), ngưỡng Main (`θ_vis=0.50`, `θ_dur=1000ms`, `M-1` Top-4), $\Delta_{\text{TLX}}=+5.0/100$ | [PHASE-4.3-GVHD-DECISION-PACKAGE.md](../research/phase-4.3-evaluation-pipeline/PHASE-4.3-GVHD-DECISION-PACKAGE.md) (v1.1), commit `a6bdd36` | **`APPROVED BY GVHD (2026-12-23)`** | `[x] PASS` |
| **PP-02** | Bộ kiểm thử tự động: Backend `179/0/83` (gồm `BatchD_06` cho `P0-6`), Frontend `tsc -b && vite build` (`0` lỗi, gồm `P0-7`) & Python `31/31 pytest` | [G1-FINAL-ACCEPTANCE-REPORT.md](../../G1-FINAL-ACCEPTANCE-REPORT.md) (§4), [G2-PIPELINE-VALIDITY-REPORT.md](../../G2-PIPELINE-VALIDITY-REPORT.md), chạy hồi quy `2026-12-24` | **`PASS (2026-12-24)`** *(Live PILOT đóng băng sau bản vá `P0-6`/`P0-7`)* | `[x] PASS` |
| **PP-03** | Backup Live DB (`live_db_pre_005_*`, `live_db_pre_006_*`) + migrations `000–006` + `EXPERIMENT_ACTIVE_PHASE=PILOT` | Preflight `000_Preflight_InspectSchemaAndData.sql` exit `0` (blocks 8–17 PASS trên `default_transaction_read_only=on`), `ActivePhase=PILOT` | **`PASS (2026-12-23)`** | `[x] PASS` |
| **PP-04** | Xác minh read-only **12 active tasks** (`4/4/4`: `LEA-T1..T4`, `T1..T4`, `STU-T1..T4`), 12/12 có `ConditionVariantsJson`, ma trận 76 cặp, 9 phiên legacy nguyên vẹn, 0 phiên `PILOT`, 16 demo accounts `DEMO_DISABLED` | Truy vấn read-only Live DB ngày `2026-12-23` | **`PASS (2026-12-23)`** | `[x] PASS` |
| **PP-05** | 8/13 E2E Smoke Checks tầng API/Infra (`#1–4`, `#6`, `#11`, `#13`) | [G1-FINAL-ACCEPTANCE-REPORT.md](../../G1-FINAL-ACCEPTANCE-REPORT.md) (§6) | **`PASS`** | `[x] PASS` |
| **PP-06** | **4 UI Smoke Checks thủ công** trên trình duyệt (`#5`, `#7`, `#8–9`, `#10`) + `#12` telemetry flow qua HTTPS (`adaptive-tls-proxy`) | Phiên Dry-Run `12e966e8-1862-4297-b974-3e3a78d352cd` (`SUBJ_9FEB1C49`, `LECTURER`, `COMPLETED`, `16/16` tasks, `4/4` surveys, `59` interactions, `91` recs) + ảnh bằng chứng `#5,#7,#8,#9,#10,#12` ngày `2026-12-24` | **`PASS (2026-12-24)`** | `[x] PASS` |
| **PP-07** | Tải & mở trực tiếp 2 M10 CSV (`results`, `surveys`, `phase=PILOT`) bằng **Microsoft Excel** (UTF-8 BOM tiếng Việt sạch, đủ `ConditionSequenceIndex 1..4`, **0 cột PII**) | Ảnh mở trực tiếp trên Microsoft Excel ngày `2026-12-24`: `results` 16 dòng + `surveys` 4 dòng, `ConditionSequenceIndex 1..4`, `ShowExplanations` chuẩn, **0 cột PII** | **`PASS (2026-12-24)`** | `[x] PASS` |
| **PP-08** | Hoàn thiện `PILOT-RUNBOOK.md` + chuẩn bị đủ bản in/Google Form: phiếu Consent, phiếu Secondary GT `2A`, bộ chấm mù 76 cặp Primary GT, phiếu walkthrough `TASK_CLARITY_CHECK` (`LEA-T1..T4`) | [forms/](forms/SECONDARY-GT-2A-FORM-PILOT.md), [data/ground_truth/](../../data/ground_truth/manifest_template.json) (`LINKS_CHECKED=32, BROKEN=0`) | **`READY — PENDING PRINT / GOOGLE FORM COPY`** | `[ ] PASS  [ ] FAIL` |
| **PP-09** | Tạo **6–8 tài khoản thật `PILOT_*`** (`3–4 LECTURER` + `3–4 STUDENT`, trạng thái `ACTIVE`, đã xác thực email, **0 tài khoản demo**, **không đưa `LEADERSHIP` vào mẫu định lượng**) + lập bảng ánh xạ PII ngoài hệ thống | [PILOT-RUNBOOK.md](../research/phase-4.3-experiment-implementation/PILOT-RUNBOOK.md) (§1) | **`NOT EXECUTED`** | `[ ] PASS  [ ] FAIL` |
| **PP-10** | Khóa tiêu chí thoát Pilot (*Exit Criteria*): `0 lỗi P0`, `>= 5` phiên `COMPLETED`, tỷ lệ hoàn thành `>= 90%` đủ 4 điều kiện, `0 orphan/duplicate`, CSV mở sạch Excel, giữ code freeze | [QD-5-STATISTICAL-POLICY-AND-PREPILOT-CHECKLIST.md](../research/qd-specifications/QD-5-STATISTICAL-POLICY-AND-PREPILOT-CHECKLIST.md) (§3), [PILOT-RUNBOOK.md](../research/phase-4.3-experiment-implementation/PILOT-RUNBOOK.md) (§4B) | **`APPROVED BY GVHD (2026-12-23)`** | `[x] PASS` |

---

## 2. GHI NHẬN VẬN HÀNH & RÀNG BUỘC AN TOÀN TRONG SUỐT ĐỢT PILOT

1. **Đóng băng Live PILOT (Code Freeze):** Không sửa source code, trọng số `QD-2`, công thức `A3`, `MatchPercentage` `:489` (ghi nhận `W3-1`), cold-start `forceRefresh` (ghi nhận `W3-4`) hay schema trong suốt Pilot. Toàn bộ nâng cấp kỹ thuật thực hiện ở **BƯỚC 5 (Pre-Main)** sau khi đánh giá Pilot, chốt Power Analysis và xác nhận đủ 8 mục *Source Contract*.
2. **Kiểm soát HTTPS:** Đảm bảo container `adaptive-tls-proxy` đang chạy (`Up`) trước mọi phiên Pilot vì `SECURITY_ENFORCE_HTTPS=true`.
3. **Kiểm soát độ sạch `D2_OFF` (`E3-2`):** Nhắc trực tiếp từng người tham gia **không mở ngăn kéo `InteractionDrawer` (Tab M5 Hồ sơ sở thích)** trong điều kiện `D2_OFF`; nếu xảy ra, ghi nhận vào Attrition Log để loại phiên đó khỏi RQ4.
4. **Cô lập vai trò `LEADERSHIP` (`PA3-A` / `E3-1`):** Không đưa người dùng `LEADERSHIP` vào mẫu Pilot định lượng; 1–2 buổi góp ý `LEA-T1..T4` chỉ dùng phiếu [LEADERSHIP-TASK-CLARITY-CHECK-FORM.md](forms/LEADERSHIP-TASK-CLARITY-CHECK-FORM.md) (định tính tách biệt).
5. **Cô lập dữ liệu Dry-Run & Legacy:**
   - Nếu chạy `PP-06`/`PP-07` trên Live PILOT, bắt buộc ghi mã phiên `DRYRUN_*` vào bảng loại trừ dưới đây để loại khỏi tập Pilot 5–8 người.
   - Ghi nhớ 9 phiên legacy từ tháng 10–11/2026 mang `ExperimentPhase='MAIN'` (`D2ExplanationOrder IS NULL`) không ảnh hưởng `?phase=PILOT`, nhưng sẽ cần lọc riêng ở Main Study.
6. **Chấm Ground Truth song song (BƯỚC 4b):** Gửi độc lập [expert_01_76_pairs_blinded.csv](../../data/ground_truth/expert_01_76_pairs_blinded.csv) và [expert_02_76_pairs_blinded.csv](../../data/ground_truth/expert_02_76_pairs_blinded.csv) kèm [PRIMARY-GT-76-BLINDED-ANNOTATION-GUIDE.md](forms/PRIMARY-GT-76-BLINDED-ANNOTATION-GUIDE.md) cho 2 chuyên gia song song trong thời gian chạy Pilot.

---

## 3. BẢNG GHI NHẬN PHIÊN DRY-RUN / LOẠI TRỪ (NẾU CHẠY `PP-06` TRÊN LIVE)

| Mã tài khoản thử | `ExperimentSessionId` / `Code` | Vai trò | Mục đích | Ghi chú loại khỏi mẫu Pilot |
|---|---|---|---|---|
| `DRYRUN_LEC_01` (`SUBJ_9FEB1C49`) | `12e966e8-1862-4297-b974-3e3a78d352cd` | `LECTURER` | Dry-run `PP-06` / `PP-07` (`COMPLETED`) | Excluded — Technical Dry-Run only (khóa tài khoản sau test) |
| `ADMIN` (`SUBJ_D3FE48C8`) | `902ca091-7339-47d4-af76-c6a27008b39a` | `LEADERSHIP` | Phiên nháp thử mở Modal (`ABORTED`) | Excluded — Aborted technical test session |

---

## 4. QUYẾT ĐỊNH NGHIỆM THU CỔNG PRE-PILOT (GO / NO-GO)

> **Quy tắc mở cổng:** Chỉ đánh dấu **`GO FOR PILOT STUDY`** khi **10/10 tiêu chí (`PP-01` → `PP-10`)** đều ở trạng thái **`PASS`** và không có lỗi P0 nào phát sinh trong lượt chạy `PP-06`/`PP-07`.

- **Kết luận cuối cùng:** `[ ] GO FOR PILOT STUDY   [ ] NO-GO (Cần xử lý lỗi phát sinh)`
- **Ngày nghiệm thu:** `____ / ____ / 2026`
- **Người thực hiện kiểm thử & điều phối viên:** `______________________`
- **Ghi chú phát sinh (nếu có):** `__________________________________________________________________`
