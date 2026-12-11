# WAVE 2 TEST PLAN (BATCH C, BATCH D, BATCH E & BATCH G PREVIEW)

**Dự án:** Adaptive Dashboard Research  
**Giai đoạn:** Phase 4.2B – Wave 2 Preparation (**PLAN ONLY – CHƯA CHẠY TEST GHI DB**)  
**Môi trường kiểm thử duy nhất:** `adaptive_dashboard_test_isolated` (`127.0.0.1:5443`), bắt buộc thông qua `TestInfrastructureFixtureHelper.ResolveIsolatedTestConnectionStringOrThrow()`.  
**Baseline hiện tại phải bảo toàn 100%:** **79 / 79 PASS** (`0 FAIL, 0 SKIPPED`) gồm Phase 1/2 Unit, Phase 2 Group A, Phase 1 RBAC Scenario01–08, RealAccount & Security, P7 Evaluation, GAP-03 Metadata, Phase 4.1 Security/Integrity, và Phase 4.2 Wave 1 (Batch A, B, F).

---

## 1. MA TRẬN KIỂM THỬ THEO TỪNG BATCH CỦA ĐỢT 2

### 1.1 Batch C Tests (`Phase42Wave2BatchCTests` — dự kiến +6 tests)

| Test ID | Loại | Mục tiêu kiểm chứng | Điều kiện PASS |
|---|---|---|---|
| `BatchC_01` | Integration (Concurrency) | Phân bổ cân bằng 6 hoán vị × 2 thứ tự `D2-OFF`/`D2-ON` (`12` block) cho 12 tài khoản `STUDENT` liên tiếp (và 6 phiên đồng thời) | Phân bổ đủ 12 cấu hình (`1` mỗi cấu hình), 0 lệch block, 0 deadlock. |
| `BatchC_02` | Integration (Security) | Thí sinh thường gửi `ExperimentPhase`, `ConditionOrder`, `ShowExplanations` giả mạo | Server bỏ qua client override, ép theo cấu hình pha & block server; `AlgorithmVersion = "A3-HYBRID_WEIGHTED"`. |
| `BatchC_03` | Integration (State Machine) | Thí sinh cố nhảy cóc nộp task/survey cho condition thứ 2 khi chưa xong condition thứ 1; gọi `advance-condition` sớm | Trả `HTTP 409 Conflict` cho mọi thao tác vượt bước; chỉ cho qua condition kế tiếp sau khi xong đủ task + survey bước hiện tại. |
| `BatchC_04` | Integration (`D2` 2-Phase & DEC-05) | `D2` Learning → gọi `freeze` (`IsProfileFrozen = true`) → tương tác trong `D2_OFF` & `D2_ON` | Tương tác trong `EVALUATION` được lưu ở `UserInteractions` nhưng `UserPreferences` bất biến 100%; `D2_OFF` vs `D2_ON` trả cùng thứ tự xếp hạng `A3` & điểm số, chỉ khác `showExplanations` (`false`/`true`), `reason` (`null`/text) và P7.1 (`409`/`200`). |
| `BatchC_05` | Integration (DEC-02) | Nộp đủ khảo sát SUS/NASA-TLX/Trust cho cả 4 condition (`D0`, `D1`, `D2_OFF`, `D2_ON`) | `ExperimentSurveyResponses` lưu đúng 4 dòng tách biệt; `ExperimentSessions.SatisfactionScore` vẫn là **`NULL`** (không bị gán `computedTrust`). |
| `BatchC_06` | Regression (Legacy Compatibility) | Phiên 3-condition cũ (`D0->D1->D2`) vẫn hoàn tất đúng logic sẵn có | Toàn bộ `Phase2GroupATests` & `ExperimentEvaluationP7Tests` PASS mà không gãy tương thích. |

### 1.2 Batch D Tests (`Phase42Wave2BatchDTests` — dự kiến +7 tests)

| Test ID | Loại | Mục tiêu kiểm chứng | Điều kiện PASS |
|---|---|---|---|
| `BatchD_01` | Unit | Chuẩn hóa & chấm điểm 4 kiểu (`MULTIPLE_CHOICE`, `NUMERIC_EXACT`, `NUMERIC_TOLERANCE`, `TEXT_NORMALIZED`) | Xử lý chuẩn `"12 SV"`, `"86,7%"`, `"3.14/4.0"`, `"Phòng Lab B104"` → `true`; giá trị vượt dung sai (`±0.51`, `±0.06`) hoặc sai mã → `false`. |
| `BatchD_02` | Integration (Security) | `GET /api/experiments/tasks` cho cả 3 vai trò (`LEADERSHIP`, `LECTURER`, `STUDENT`) | Mỗi vai trò trả đúng **4 tasks** (`4/4/4 = 12`), có `answerValidationType` & `answerOptions`, **0 rò rỉ `correctAnswer` / `validationEvaluatorKey`** trong JSON payload. |
| `BatchD_03` | Integration (Anti-Tamper) | Client gửi `submittedAnswer` SAI kèm `isSuccessful = true` và `errorCount = 0` | Server bỏ qua `isSuccessful` client, lưu `IsSuccessful = false`, `SubmittedAnswer`, `ExpectedAnswerSnapshot`; gửi đáp án đúng lưu `IsSuccessful = true`. |
| `BatchD_04` | Integration (Lock & Race) | Nộp lại tác vụ đã `IsCompleted = true` (tuần tự & 2 request đồng thời) | Tuần tự: trả `HTTP 409 Conflict`, giữ nguyên bản ghi gốc. Song song: chính xác 1 `200 OK` + 1 `409 Conflict`, 0 lỗi `500`. |
| `BatchD_05` | Integration (`StartTask`) | Gọi `POST .../start` → đợi 200ms → gọi `POST /results` | Server lưu `StartedAt` và tính `DurationMs >= 180` phía server (không tin `durationMs = 1` do client giả mạo). |
| `BatchD_06` | Integration (`W08` Synthetic Data) | Chạy idempotent seed trên isolated DB → gọi `GET /api/dashboard/overview`, `/statistics`, `/assignments` | `W01`: `12 SV` (`warningCount = 3`); `W02`: `passRate = 86.7%`; `W03`/`W07`: `IT003` thấp nhất duy nhất; `W04`: `KTPMK23A` GPA4 > `CNTTK23M`; `W05`/`W06`: `IT004` có `PENDING` sớm nhất & tỷ lệ nộp thấp nhất; `W08`: trả đúng **3 SV nguy cơ cao** (`SYN2450001..003`). |
| `BatchD_07` | Integration (RBAC Preservation) | Chạy lại `Phase1RbacDataScopeTests` Scenario01–08 sau khi bổ sung dữ liệu tổng hợp W08 | 8/8 RBAC scenarios PASS; không rò rỉ dữ liệu giữa các sinh viên hay giữa các giảng viên. |

### 1.3 Batch E Tests (`Phase42Wave2BatchETests` — dự kiến +5 tests)

| Test ID | Loại | Mục tiêu kiểm chứng | Điều kiện PASS |
|---|---|---|---|
| `BatchE_01` | Integration (Linkage) | Log interaction & gọi `GET /api/recommendations` trong phiên `IN_PROGRESS` (có `experimentTaskId`) vs ngoài phiên | Trong phiên: `UserInteractions.ExperimentSessionId`, `ExperimentTaskId` và `Recommendations.ExperimentSessionId` được server gán chính xác. Ngoài phiên: `NULL`. Gửi `experimentTaskId` của vai trò khác bị từ chối/bỏ qua. |
| `BatchE_02` | Integration (Concurrency & Partial Unique Index) | Gửi 2 request `POST /api/interactions` (và `POST /api/interactions/batch`) đồng thời cùng `(UserId, SessionId, ClientSequence)` | Partial unique index PostgreSQL chặn race; đúng 1 bản ghi trong DB, 0 lỗi `500`, request thứ 2 nhận `duplicateSkipped = true`. Event có `ClientSequence = NULL` vẫn insert nhiều lần bình thường. |
| `BatchE_03` | Integration (M10 Phase Isolation) | Tạo 1 phiên `PILOT` + 1 phiên `MAIN` có interactions, recommendations, results, surveys riêng | `GET /api/experiments/metrics?phase=PILOT` chỉ chứa số liệu `PILOT` trên cả 5 mục (`sessions`, `results`, `surveys`, `recommendationStats`, `interactionStats`); `?phase=MAIN` chỉ chứa `MAIN`. |
| `BatchE_04` | Integration (CSV & Excel Contract) | Gọi `GET /api/experiments/metrics?format=csv&dataset=results` và `dataset=surveys` | `dataset=results` chứa cột `ConditionSequenceIndex` (`1..4`), `RoleCode`, `ConditionOrder`, `DashboardCondition`, `ExperimentPhase`, UTF-8 BOM, **0 cột `UserId`/PII**. |
| `BatchE_05` | Migration Verification | Kiểm tra idempotency `002→004` trên `adaptive_dashboard_test_isolated` & `Unit06` (0 DDL trong Seeder) | Chạy lại `002/003/004_Up.sql` lần 2 không lỗi; `Unit06` PASS. |

---

## 2. KIỂM THỬ BUILD, FRONTEND VÀ BƯỚC E2E (BATCH G SAU ĐỢT 2)

Sau mỗi Batch (C → D → E) bắt buộc chạy tuần tự:
1. `dotnet build backend/AdaptiveDashboard.Tests/AdaptiveDashboard.Tests.csproj --no-restore` (`0 Error(s)`).
2. `npm --prefix frontend run build` (`tsc -b && vite build`, `0 Error(s)`).
3. Chạy toàn bộ bộ test active trên `adaptive_dashboard_test_isolated` (`79` cũ + test mới từng Batch, kỳ vọng **~97 / 97 PASS, 0 FAIL, 0 SKIPPED** sau Batch E).
4. **Bước Batch G (sau khi hoàn tất & nghiệm thu C, D, E):**
   - Browser E2E dry-run trên profile Chrome cô lập `C:\Temp\ChromePilotTest` với cả 3 vai trò (`LEADERSHIP`, `LECTURER`, `STUDENT`):
     - Xác minh `D0` (khóa hoàn toàn), `D1` (khóa chỉnh sửa & cá nhân hóa), `D2` (`Learning` → nút `Freeze Profile` → `D2_OFF` → `D2_ON` với `reason` tắt/bật và P7.1 khóa/mở).
     - Nhập đáp án thật trên 12 tasks (`4/4/4`), kiểm tra `HTTP 409` khi nộp lại, reload giữa chừng giữ nguyên trạng thái, hoàn tất 4 survey và gọi `/complete`.
   - Tải 2 file CSV M10 (`results` & `surveys`) và mở kiểm chứng trực tiếp trên **Microsoft Excel 16.0** (kiểm tra cột `ConditionSequenceIndex`, tiếng Việt UTF-8, số dòng khớp DB).
