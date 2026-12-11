# G1-FINAL-ACCEPTANCE-REPORT — NGHIỆM THU GIAI ĐOẠN 1 (PRE-PILOT FIX)

- **Ngày lập:** 2026-12-12 (UTC+7)
- **Dự án:** AdaptiveDashboardResearch
- **Phạm vi:** tổng kết toàn bộ Giai đoạn 1 — 11 phase sửa lỗi + 4 follow-up D1–D4 + finalization STEP 1–6.
- **Nguyên tắc:** mọi kết luận dựa trên bằng chứng đã chạy lại thực tế; **KHÔNG tự xác nhận GVHD đã ký QD-1..QD-5** (trạng thái chính thức: `PENDING GVHD APPROVAL`).

---

## 1. TỔNG KẾT PHASE 1.1 – 1.11

| Phase | Nội dung | Kết quả | Bằng chứng |
|---|---|---|---|
| 1.1 | Sửa 10 backend test fail (consent gate + cold-start) | ✅ PASS | 7 helper vá consent; 4 test sửa theo Phase-1.5 rules; suite 177/0/83 |
| 1.2 | Docker initdb tái lập schema | ✅ PASS | Chèn `000_Baseline` vào initdb; volume trống chạy sạch 9 script; 33 bảng + seeder OK |
| 1.3 | Backup + migration 006 lên Live | ✅ PASS | Backup `live_db_pre_006_20261211_215153.dump` (SHA-256 `cd12e609…bc5e57`) đã validate restore 100% parity; 006 áp sạch; preflight exit 0 |
| 1.4 | Cohort PILOT | ✅ PASS | `.env` `EXPERIMENT_ACTIVE_PHASE=PILOT`; backend restart (đã duyệt); container env xác nhận PILOT |
| 1.5–1.10 | D0/D1/D2 isolation, consent gate, telemetry, auto-save, ranking, experiment lock | ✅ PASS | Phủ bởi 178 test PASS: `Phase11_*`, `B1–B13`, `PP_01–PP_09`, `Wave1/Wave2`, `P5`, `Stage1` |
| 1.11 | Integration & regression | ✅ PASS | **3/3 full-suite = 0 FAIL** (chi tiết mục 4); 83 skip đều legacy static-skip theo plan B11 |

## 2. KẾT QUẢ FOLLOW-UP D1–D4

| Mã | Nội dung | Kết quả |
|---|---|---|
| D1 | MatchPercentage: hoãn sửa product, tài liệu hóa | ✅ Bất nhất generation (honest 0–100, `:336-337`) vs reuse (clamp 50–99, `:489`) đã ghi nhận trong `G1-FOLLOWUP-AUDIT-REPORT.md` + QD-3 (bối cảnh) — sửa sau Pilot theo quyết định |
| D2 | Vá 5 helper + test consent | ✅ 5 file (B1/B2/B4/B6/B13) thêm consent; PP_09 (unconsented → consentSkipped, 0 row) |
| D3 | Runbook + QD-3 | ✅ Runbook: bước 006, trạng thái 11/12, mục 4B Exit Criteria, 4C Sự cố & Rollback; QD-3 phản ánh code hiện tại, không tự quyết thay GVHD |
| D4 | .gitignore + 7 nhóm commit | ✅ `data/raw|processed|synthetic`, `results/`, `backend/.tools/` đã ignore; 7 commit thành công (mục 5) |

## 3. KẾT QUẢ FLAKY TESTS

| Test | Cơ chế | Fix (test-only) | Kết quả |
|---|---|---|---|
| `Gap03_D3_D4` | Fixed-GUID fixture race (7 class) | `SemaphoreSlim(1,1)` quanh fixture seed | riêng 1/1; va chạm 12/12 |
| `B8_01` | Phụ thuộc role-wide → reason "Cold Start" | Gieo 1 interaction sạch trước feed | riêng 1/1; va chạm 12/12 |
| `BatchE_03` | TOCTOU snapshot vs API | Bracketing assertion [trước, sau] | riêng 1/1; va chạm 12/12 |
| `Test04_P72` (phát hiện mới) | Ô nhiễm session user fixture cố định giữa các class song song | P7 chuyển **unique users từng test** | P7 riêng 5/5; va chạm 12/12 (trước 10/12) |

## 4. KẾT QUẢ TEST SUITE QUA 3 LẦN (mỗi lần DB sạch mới)

| Lần | PASS | FAIL | SKIP | Duration |
|---|---|---|---|---|
| 1 | 178 | **0** | 83 | 38 s |
| 2 | 178 | **0** | 83 | 38 s |
| 3 | 178 | **0** | 83 | 39 s |

- Không test nào skip trái cấu hình ban đầu (83 skip = legacy đóng băng B11, lý do ghi trong attribute).
- 0 thay đổi production code trong quá trình sửa flaky (fix P0-5 là hạng mục riêng, đã duyệt riêng — mục 8).

## 5. GIT COMMIT HASHES & TRẠNG THÁI REPOSITORY

| # | Hash | Message |
|---|---|---|
| 1 | `f8486ea` | chore: gitignore + README + env templates (Phase 4.3 baseline) |
| 2 | `59a4c8d` | feat(backend): ASP.NET Core API — auth/RBAC, experiments, ranking engine |
| 3 | `382a969` | test(backend): 177 backend tests (unit + isolated-DB integration) |
| 4 | `2617f07` | feat(ai-service): Python evaluation pipeline (ETL, metrics, stats, viz) |
| 5 | `03081b6` | feat(frontend): React 19 dashboard (conditions, consent, telemetry, auto-save) |
| 6 | `a728509` | infra: docker-compose + schema.sql + SQL migrations 000-006 |
| 7 | `e917a50` | docs: research documentation Phase 4.0-4.3 + audit reports + ground-truth template |

- Trước đó: `f3005bd` (Initial commit). **Chưa push** (chờ phê duyệt riêng).
- **Chưa commit (6 file):** `AdminAccountController.cs` + `ExcelImportService.cs` (fix P0-5), `Phase42Wave2Tests.cs` (BatchD_05), `.gitignore` (+`e2e_devmail/`), `G1-DECISIONS-EXECUTION-REPORT.md` (các phần mới), `docker-compose.e2e.yml` (mới). Chờ lệnh commit riêng.

## 6. KẾT QUẢ E2E 13 SMOKE CHECKS (môi trường `adaptive-e2e` tách biệt)

| # | Check | Kết quả |
|---|---|---|
| 1 | Health | ✅ 3 container healthy; `/api/health` đủ features, PG16 |
| 2 | Mock mode OFF | ✅ `VITE_USE_MOCK_API=false`; frontend 200 |
| 3 | Tài khoản thật | ✅ **Sau P0-5 fix:** admin OTP → CreateMember 201 → invitation → accept → login (chuỗi đầy đủ) |
| 4 | Gán điều kiện | ✅ Server gán `D0->D1->D2_OFF->D2_ON`, phase PILOT, `OFF_FIRST` cho participant thật |
| 5 | Khóa mode | ⏭️ Hợp đồng API có test (B1/D-13b PASS); thao tác browser UI chờ chạy tay |
| 6 | D0/D1 chặn adaptive | ✅ Participant tại D0: `recommendationsBlockedByExperiment: true` |
| 7 | LEARNING 180s | ⏭️ Hợp đồng B2 tests PASS; đếm ngược UI chờ chạy tay |
| 8 | D2_OFF ẩn | ⏭️ Hợp đồng B4/PP_05 PASS; render UI chờ chạy tay |
| 9 | D2_ON hiển thị | ⏭️ Hợp đồng B4/PP_05 PASS; chờ chạy tay |
| 10 | Accept/Undo | ⏭️ Hợp đồng B6 PASS; thao tác chuột chờ chạy tay |
| 11 | Session guard | ✅ D-13a hành vi 409 đã kiểm chứng ở tầng test (B13 PASS) |
| 12 | Telemetry | ⏭️ Participant-flow bị chặn trước P0-5 fix — sau fix hợp đồng PP_06 PASS; vòng API E2E chờ đợt vận hành |
| 13 | M10 CSV | ✅ HTTP 200, BOM UTF-8, có `ConditionSequenceIndex`, **0 cột PII** |

**Phát hiện từ diễn tập:** P0-5 (`POST /api/admin/accounts` → 500 do thứ tự trigger) — đã sửa + kiểm chứng 3 tầng (mục 8). Đây là giá trị trực tiếp của E2E: lỗi này tồn tại trên Live và chặn tuyển người tham gia.

## 7. BẰNG CHỨNG LIVE PILOT KHÔNG BỊ ẢNH HƯỞNG

- Trước/sau toàn bộ diễn tập E2E: 3 container live (db/backend/frontend) **Up healthy với uptime liên tục 8–9h — không hề restart**; TLS proxy 200.
- Live DB (read-only): **`ExperimentSessions` = 9 phiên legacy nguyên vẹn** trước và sau.
- Volume live `adaptive_dashboard_postgres_data` còn nguyên; mọi volume/network E2E (`adaptive_dashboard_e2e_*`) đã xóa sạch sau diễn tập.
- Mọi lệnh E2E đều có `-p adaptive-e2e`; config đã xác minh **0 tham chiếu Live**.

## 8. NHỮNG TỒN TẠI VÀ RỦI RO

| # | Tồn tại | Mức | Trạng thái |
|---|---|---|---|
| T1 | MatchPercentage reuse clamp 50–99 ≠ generation honest (display-only) | Medium | **Hoãn theo D1** — sửa sau Pilot; đã ghi trong QD-3 + follow-up report |
| T2 | 4 smoke check UI (5, 7–10) chưa chạy tay trên browser | Low | Cần 1 buổi walk thủ công (~30 phút) trước khi mời người thật; hợp đồng API đã có test |
| T3 | 6 file chưa commit (fix P0-5 + phụ trợ) | Low | Chờ lệnh commit riêng; chưa push gì |
| T4 | Tên nghiên cứu viên trong demo seed data (seeder/tests/docs) | Low | Cố ý; có thể thay mã giả ở đợt dọn dẹp khác |
| T5 | GVHD chưa ký QD-1..QD-5 | **Chặn Pre-Pilot Acceptance** | Hồ sơ `PHASE-4.3-GVHD-DECISION-PACKAGE.md` đã sẵn sàng (đã cập nhật QD-3 khớp code) |

## 9. ĐIỀU KIỆN CÒN CHỜ GVHD (KHÔNG tự xác nhận)

1. **QD-1 (G-03):** giao thức Ground Truth độc lập 76 cặp + quy trình chấm chuyên gia — chặn B10 (đánh giá RQ3).
2. **QD-2 (M-4):** trọng số SEARCH +1.5 / RESIZE +1.0 — chặn trước Main Study.
3. **QD-3 (FIND-A-03):** E=0.5, hiển thị MatchPercentage/score ở D2_OFF — trước Pilot/Main.
4. **QD-4 (DEC-01..06):** khóa RQ1–RQ4/H1–H4, 12 tác vụ 4/4/4, SASRec → Future Work.
5. **QD-5 (STAT-POL-01):** chính sách thống kê (α=0.05, Holm-Bonferroni, missing/outlier) — chặn kiểm định suy luận.

*Trạng thái chính thức của sổ quyết định: `PHASE-3.6-GVHD-DECISION-LOG.md` = 6/6 PENDING; `PHASE-4.3-GVHD-DECISION-PACKAGE.md` = `PENDING GVHD APPROVAL`.*

## 10. KẾT LUẬN

# **PASS WITH CONDITIONS**

**Lý do PASS kỹ thuật:** toàn bộ 11 phase + D1–D4 hoàn tất; 0 lỗi P0 còn tồn (P0-5 phát hiện bởi E2E đã sửa + kiểm chứng); 3/3 full-suite 178/0/83 trên DB sạch; initdb tái lập được; 7 commit thành công; môi trường E2E độc lập hoạt động và Live nguyên trạng qua mọi bước.

**Điều kiện còn lại trước khi tuyên bố sẵn sàng tuyển người tham gia:**
1. GVHD ký duyệt QD-1..QD-5 (hồ sơ đã sẵn).
2. Chạy 4 smoke check UI thủ công (check 5, 7–10) trên môi trường E2E hoặc Live sau khi GVHD duyệt.
3. Commit 6 file còn lại (chờ lệnh).
4. *(Tùy chọn)* push repository sau khi bạn duyệt riêng.

---
*Báo cáo kết thúc Giai đoạn 1. Bước tiếp theo (STEP 7) là kế hoạch READ-ONLY cho Giai đoạn 2 — chờ phê duyệt riêng.*
