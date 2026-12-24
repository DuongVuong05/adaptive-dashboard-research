# ĐỢT A — BÁO CÁO NGHIỆM THU (PRE-PILOT P0/P1 REMEDIATION)

- **Ngày thực hiện:** 2026-12-24 (UTC+7)
- **Phạm vi:** 8 hạng mục Đợt A theo MASTER PROMPT REMEDIATION EXECUTION — **0 migration, 0 thay đổi schema 000–006, 0 đụng Live DB (5442), 0 đụng 16 tài khoản DEMO_DISABLED, 0 thay đổi QD-1..5 (A3 = 0.4R+0.4I+0.2E, 8 trọng số giữ nguyên), KHÔNG gộp GT / KHÔNG trộn PILOT–MAIN.**
- **Trạng thái:** DỪNG CHỜ DUYỆT — chưa commit, chưa push; chưa làm bất kỳ việc nào thuộc Đợt B/C.

---

## 1. TÓM TẮT DIFF (16 file sửa + 1 file test mới, +445/−133 dòng)

| # | Hạng mục | File | Nội dung chính |
|---|---|---|---|
| A1 | P0-A Consent | `ExperimentsController.cs` | GET `/api/experiments/sessions/me/survey-status` **100% read-only** (`AsNoTracking`, không tạo mapping, không cấp consent; `participantCode` fallback từ `AnonymizedSubjectCode`); `EnsureUserSubjectMappingAsync` bỏ auto `ResearchConsent=true`; `StartSession` **fail-closed 403** khi chưa đồng ý |
| A1 | P0-A Consent | `AuthController.cs` | `PUT /api/auth/consent` opt-out: chỉ ghi `user.ResearchConsent=false` + timestamps — **không ghi `ConsentVerified=false`** (hết 23514 → 500; mapping lịch sử giữ nguyên để bảo toàn FK phiên cũ) |
| A2 | P0-B Survey | `dtos.ts` + `ExperimentModal.tsx` | 21 mục SUS/NASA-TLX/Trust khởi tạo `null`, reset khi chuyển điều kiện/bắt đầu phiên; chip "Chưa chọn"; tiến độ x/10·y/6·z/5; **chặn submit khi <21/21 kèm danh sách thiếu**; điểm chỉ hiển thị khi đủ |
| A3 | P0-C Telemetry | `interactionService.ts` + `DashboardContext.tsx` | Không trả `success:true` giả khi POST lỗi; retry nhẹ ≤2 lần; cờ `telemetrySyncWarning` + banner cảnh báo trên DashboardGrid |
| A4 | ClickCount | `DashboardContext.tsx` + `DashboardGrid.tsx` + `WidgetRenderer.tsx` + `Header.tsx` + `Sidebar.tsx` | Dispatch `experiment:dashboard-interaction` cho mọi tương tác thật (`!isMetaAction && !== VIEW`) — **đưa lên trước consent gate**; card widget bắt CLICK tổng quát (guard `button/select/input/textarea/a`); `stopPropagation` hàng W09/W15; toàn bộ chrome (Header/Sidebar/menu/mode-switch/logo/help) gắn `isMetaAction:true`; ExperimentModal chỉ đếm CLICK/FILTER/SEARCH (DEC-02) |
| A5 | Mode sync | `DashboardContext.tsx` + `ExperimentModal.tsx` | Sau F5: đồng bộ `setDashboardMode` từ `currentCondition` server khi phiên controlled IN_PROGRESS; `handleAdvanceCondition` tự về tab TASKS |
| A6 | Mock isolation | `Sidebar.tsx` + `RoleSubView.tsx` | Khóa menu phụ mock theo vai trò (LECTURER: Khóa học/Sinh viên/Thống kê/Báo cáo; LEADERSHIP/STUDENT tương ứng) khi `hasActiveExperimentSession` + tooltip; RoleSubView hiện banner "quay về Tổng quan" |
| A7 | Block balance | `ExperimentControlService.cs` | `AllBalancedBlocks` đảo **xen kẽ cặp OFF_FIRST/ON_FIRST** cho từng hoán vị (giữ nguyên đủ 12 block duy nhất) → N = 6..8 ở Pilot cân bằng 3–4/3–4; N = 12/24/36 vẫn phủ 12/12 |
| A11 | Anonymization | `AdminAccountController.cs` + `ExcelImportService.cs` + `UserExcelImportService.cs` | **Không bao giờ dùng StudentCode làm AnonymizedSubjectCode** — sinh `SUBJ_<8-hex>` độc lập; import sinh viên tương tự; import admin giữ ParticipantCode riêng nhưng sinh mã khi thiếu |

*(Chi tiết từng thay đổi xem `git diff` — 16 file trên + file test mới dưới đây.)*

## 2. REGRESSION TESTS MỚI — `backend/AdaptiveDashboard.Tests/Phase43PilotFixP0Tests.cs` (4/4 PASS)

| Test | Khẳng định |
|---|---|
| `PilotA_01_SurveyStatusGet_IsReadOnly_NoMappingCreated_NoAutoConsent` | GET survey-status **không** tạo mapping, **không** tự bật `ResearchConsent` (trước và sau khi consent qua PUT) |
| `PilotA_02_OptOutAfterMapping_Returns200_And_BlocksTelemetry_And_StartSessionFailClosed` | StartSession khi chưa đồng ý → **403**; sau opt-out → **200 sạch**, `ConsentVerified` giữ nguyên, mọi sự kiện `consentSkipped` + 0 dòng `UserInteractions` |
| `PilotA_03_CreateMember_StudentCode_IsNot_AnonymizedSubjectCode` | `CreateMember` với StudentCode → `AnonymizedSubjectCode ≠ StudentCode`, bắt đầu bằng `SUBJ_` |
| `PilotA_04_BlockAssignment_FirstSixBalanced_ThreeOff_ThreeOn_And_TwelveCoverAll` | Cấu trúc mảng: 12 block unique, 6 OFF + 6 ON, **6 block đầu = 3/3**, mọi cửa sổ 6 liên tiếp = 3/3; phương thức thật `AssignNextBalancedBlockAsync` đối chiếu từng pick với đặc tả trong tx `REPEATABLE READ` + ROLLBACK (deterministic, miễn nhiễm test song song, không để lại dữ liệu) |

**Ghi chú sửa test cũ (test-only):** `BatchC_01` (Phase42Wave2Tests) — bỏ assertion "12 phiên liên tiếp = 12 distinct" vốn flaky khi các test class khác ghi phiên LECTURER/PILOT song song (QA F-05); tính chất "phủ 12/12" được chứng minh xác định tại `PilotA_04`. Các assertion phase=PILOT, A3-HYBRID_WEIGHTED, chống client override giữ nguyên.

## 3. KẾT QUẢ KIỂM CHỨNG THỰC TẾ (đã chạy, không ước lượng)

| Kiểm chứng | Kết quả | Bằng chứng |
|---|---|---|
| Backend full suite trên isolated DB `adaptive_dashboard_test_isolated` (127.0.0.1:5443, reset sạch + provision 9 script + seed trước khi chạy) | **183 Passed / 0 Failed / 83 Skipped (266)** | 1 lần chạy cuối 1m13s sau chu kỳ reset; 4 test mới chạy riêng 4/4 PASS |
| Frontend build `npm --prefix frontend run build` (tsc -b && vite build) | **0 Error** | Build 13.22s, chỉ còn cảnh báo chunk-size cũ |
| Python pipeline `pytest ai-service/tests` | **31/31 PASS** | 39.52s, Python 3.10.7 (không có thay đổi Python trong Đợt A — chạy để xác nhận không hồi quy) |
| Live DB / Live PILOT | **Không đụng** — 4 container live không restart; 16 tài khoản DEMO_DISABLED giữ nguyên | `docker ps` trước/sau; mọi thao tác DB chỉ trên container `adaptive-dashboard-postgres-test` (cổng 5443), container này đã được **stop trở về trạng thái ban đầu** sau khi chạy |
| DB schema | **0 migration mới** — chỉ reset schema test theo đúng 9 script hiện hữu | Không file SQL nào thay đổi |

## 4. ĐỀ XUẤT COMMIT (CHỜ DUYỆT — chưa thực hiện)

```
fix(pilot-a): pre-pilot P0/P1 remediation — consent integrity, survey defaults, telemetry reliability, click capture, mode sync, mock isolation, block balance, anonymization

- A1: consent fail-closed — GET survey-status read-only (no mapping/consent side effects);
  StartSession 403 without consent; opt-out no longer 500 (CHECK-safe), tracking gate intact
- A2: SUS/NASA-TLX/Trust start unanswered (null), 21/21 required before submit, progress display
- A3: interactionService no fake success; retry ≤2; telemetrySyncWarning banner
- A4: real dashboard interactions feed task clickCount (CLICK/FILTER/SEARCH per DEC-02);
  chrome actions marked isMetaAction; generic widget-card CLICK capture
- A5: dashboardMode re-synced from server condition after F5; advance condition returns to TASKS
- A6: mock sub-views locked during experiment sessions (sidebar + RoleSubView banner)
- A7: AllBalancedBlocks interleaved OFF_FIRST/ON_FIRST → 3/3 balance at N=6..8, 12/12 at N≥12
- A11: AnonymizedSubjectCode never derived from StudentCode (SUBJ_<8-hex>)
- tests: Phase43PilotFixP0Tests (4 regression); BatchC_01 flaky-assert moved to PilotA_04

Verified: backend 183/0/83 on fresh isolated DB; frontend build 0 errors; pytest 31/31.
No DB migration; no schema change; Live PILOT untouched.

Co-Authored-By: Claude Code <noreply@anthropic.com>
```

*Danh sách file: 16 file M + `backend/AdaptiveDashboard.Tests/Phase43PilotFixP0Tests.cs` (??) — không có file ngoài phạm vi; không stage, không commit, không push.*

## 5. DỪNG TẠI ĐÂY

- ✅ Đợt A hoàn tất và kiểm chứng đầy đủ.
- ⏸️ **Chờ chủ dự án duyệt commit** (nội dung đề xuất ở mục 4).
- 🚫 Đợt B (B1–B5) và Đợt C **chưa thực hiện** — chỉ được bắt đầu sau khi có lệnh duyệt riêng, hoàn tất Pilot Evaluation và chốt đủ 8 mục Source Contract theo FINAL-STEPS-ROADMAP BƯỚC 5.
