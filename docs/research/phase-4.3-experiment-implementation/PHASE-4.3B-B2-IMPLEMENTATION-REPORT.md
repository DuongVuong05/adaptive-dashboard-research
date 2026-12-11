# PHASE 4.3B – B2 IMPLEMENTATION REPORT: D2 LEARNING PHASE HOÀN CHỈNH (ESC-04 / M-5)

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-10 (UTC+7)  
**Phạm vi:** Batch B2 của `PHASE-4.3B-IMPLEMENTATION-PLAN.md` — chỉ B2 (không gộp B8 hay batch khác).  
**Cơ sở:** Đặc tả B2 trong plan + audit `PHASE-4.3A-READ-ONLY-AUDIT.md` (ESC-04, M-5).  
**Ràng buộc tuân thủ:** server là nguồn sự thật cho gate; FE chỉ hiển thị + hướng dẫn; không đổi công thức A3 / D0-D1-D2; migration chỉ chạy trên isolated test DB trong phiên này (live DB chờ phê duyệt + backup theo mẫu ROT-01); không commit/push/reset/checkout/stash.

---

## 1. TÓM TẮT KẾT QUẢ

| Hạng mục | Kết quả |
| :--- | :--- |
| Freeze khi điều kiện không phải D2 → 409 | ✅ + test PASS |
| Freeze khi D2Stage không phải LEARNING → 409 | ✅ + test PASS (double freeze) |
| Freeze trước `MinLearningSeconds` (mặc định 180) → 409 kèm remainingSeconds | ✅ + test PASS |
| Freeze đủ thời gian → 200 + `IsProfileFrozen=true` + `D2Stage=EVALUATION` | ✅ + test PASS (backdate clock — deterministic) |
| Vào điều kiện D2 đầu tiên → `D2Stage=LEARNING` + ghi `D2LearningStartedAt` | ✅ + test PASS (cả StartSession tại D2 và AdvanceCondition vào D2) |
| Survey-status trả `d2LearningStartedAt` + `minLearningSeconds` | ✅ (frontend dùng cho đếm ngược) |
| FE: banner LEARNING/EVALUATION + đếm ngược + nút freeze sáng khi đủ thời gian | ✅ typecheck/build PASS |
| FE: interaction gắn nhãn `d2Stage` (server truth) trong metadata | ✅ build PASS |
| Migration 005 trên isolated test DB | ✅ đã áp dụng + preflight block 16 |
| Build backend + frontend | ✅ 0 Error / build OK |
| Regression B1–B7 + Wave2 + P7 | ✅ **40/40 PASS** |

---

## 2. FILE & VỊ TRÍ ĐÃ THAY ĐỔI

### 2.1 Backend

| File | Thay đổi |
| :--- | :--- |
| `Entities/ExperimentEntities.cs` | Thêm `DateTimeOffset? D2LearningStartedAt` trên `ExperimentSession` |
| `Controllers/ExperimentsController.cs` — config | `GetConfiguredMinLearningSeconds()` — đọc `ExperimentSettings:MinLearningSeconds`, mặc định **180** (GVHD duyệt "3–5 phút" của đề cương) |
| `Controllers/ExperimentsController.cs` — StartSession (2 nhánh) | Nếu điều kiện đầu là D2 (block 4/5/10/11) → `D2LearningStartedAt = StartedAt` (đồng hồ LEARNING chạy ngay) |
| `Controllers/ExperimentsController.cs` — AdvanceCondition | Vào điều kiện D2 **đầu tiên** (non-D2 → D2) → reset `D2Stage=LEARNING`, `IsProfileFrozen=false`, `D2LearningStartedAt=now`; chuyển giữa D2_OFF↔D2_ON giữ nguyên giai đoạn |
| `Controllers/ExperimentsController.cs` — FreezeD2Profile | 3 pre-condition 409: (1) điều kiện hiện hành phải là D2; (2) `D2Stage==LEARNING`; (3) `elapsed ≥ MinLearningSeconds`. Legacy row (NULL clock) → đồng hồ chạy lại từ lúc gọi freeze đầu (an toàn nghiên cứu) |
| `Controllers/ExperimentsController.cs` — GetMySurveyStatus | Response thêm `d2LearningStartedAt` + `minLearningSeconds` (cả 2 nhánh hasSession) |
| `Data/SqlMigrations/005_Phase43_D2Learning_Up.sql` (mới) | Additive, idempotent: `ADD COLUMN IF NOT EXISTS "D2LearningStartedAt" timestamptz NULL` + precondition table tồn tại |
| `Data/SqlMigrations/005_Phase43_D2Learning_Down.sql` (mới) | Rollback: drop column |
| `Data/SqlMigrations/000_Preflight_InspectSchemaAndData.sql` | Thêm **block 16**: cột `D2LearningStartedAt` tồn tại + đúng kiểu timestamptz |
| `Data/Migrations/20261209224244_Phase43B2_D2LearningSnapshotSync.cs` (+Designer) | **No-op marker** (quy trình PA-A): snapshot EF khớp `OnModelCreating` sau khi thêm cột — DDL thật do raw SQL 005 quản lý; `has-pending-model-changes` = **No changes** |

### 2.2 Frontend

| File | Thay đổi |
| :--- | :--- |
| `api/types/dtos.ts` | `MySurveyStatusDto` thêm `d2LearningStartedAt?`, `minLearningSeconds?` |
| `context/DashboardContext.tsx` | State `experimentD2Stage` đồng bộ từ survey-status; `logInteraction` tự gắn `metadata.d2Stage` (LEARNING/EVALUATION — server truth) để tách dữ liệu khi phân tích |
| `components/modals/ExperimentModal.tsx` | Banner "🧪 LEARNING — còn Xs" / "🔒 EVALUATION — hồ sơ đã khóa"; ticker đếm ngược 1s; nút freeze chỉ sáng khi đủ thời gian (label hiển thị countdown khi chưa đủ); **non-controlled (legacy/coordinator) giữ nguyên hành vi cũ** (freeze tự do) |

### 2.3 Sync host test (thuộc B2 — các host test freeze ngay để không chờ 3 phút)

`Phase42Wave2Tests`, `Phase43B1ModeLockTests`, `Phase43B4ExplanationLockTests`, `Phase43B7ServerMetricsTests` — thêm `ExperimentSettings:MinLearningSeconds = "0"` (các suite này test vấn đề khác; gate LEARNING do chính suite B2 đảm nhiệm với mặc định 180).

### 2.4 Tests mới — `backend/AdaptiveDashboard.Tests/Phase43B2D2LearningTests.cs` (host giữ mặc định 180)

| Test | Kịch bản | Kết quả |
| :--- | :--- | :--- |
| `B2_01_FreezeAtNonD2Condition_Returns409` | Session provisioning tại D1 → freeze → 409; stage vẫn LEARNING, không frozen | ✅ PASS |
| `B2_02_FreezeBeforeMinLearningSeconds_Returns409` | Session tại D2_OFF, clock vừa bắt đầu → freeze → 409 + `remainingSeconds > 0` | ✅ PASS |
| `B2_03_FreezeAfterMinLearningSeconds_Succeeds_ThenDoubleFreeze409` | Backdate clock 200s → freeze → 200 + EVALUATION + IsProfileFrozen; freeze lần 2 → 409 | ✅ PASS |
| `B2_04_AdvanceIntoFirstD2_SetsLearningStage_AndClock` | Session tại D1, hoàn tất task+survey → advance vào D2_OFF → `D2Stage=LEARNING`, `D2LearningStartedAt` được ghi | ✅ PASS |

---

## 3. KẾT QUẢ KIỂM THỬ THỰC TẾ

| Lệnh | Kết quả |
| :--- | :--- |
| `dotnet test --filter Phase43B2D2LearningTests` (isolated DB) | **4/4 PASS** (9 s) |
| Regression: B1..B7 + Wave2 (Batch C/D/E) + P7 (40 test) | **40/40 PASS** (25 s) |
| `dotnet build AdaptiveDashboard.sln` | **0 Error** |
| Frontend `npm run build` (`tsc -b && vite build`) | ✅ Typecheck + build OK |
| `dotnet ef migrations has-pending-model-changes` | ✅ **No changes** (sau marker B2) |
| Migration 005 trên isolated test DB | ✅ Đã áp dụng (`docker exec ... psql -v ON_ERROR_STOP=1`), cột tồn tại đúng kiểu |

---

## 4. KẾ HOẠCH ÁP DỤNG 005 LÊN LIVE DB (SAU PHÊ DUYỆT — KHÔNG LÀM TRONG PHIÊN NÀY)

1. `pg_dump` backup live DB (mẫu ROT-01).
2. `psql "<live>" -v ON_ERROR_STOP=1 -f Data/SqlMigrations/005_Phase43_D2Learning_Up.sql`.
3. Chạy `000_Preflight_InspectSchemaAndData.sql` — block 16 phải PASS.
4. Khởi động lại backend + health check.

---

## 5. BẰNG CHỨNG RÀNG BUỘC

| Ràng buộc | Bằng chứng |
| :--- | :--- |
| Server là nguồn sự thật | Mọi gate nằm ở FreezeD2Profile (409 có lý do + remainingSeconds); FE chỉ disable nút + hiển thị |
| Non-controlled giữ hành vi cũ | `canFreezeNow = !isControlledProtocol \|\| isD2LearningTimeUp`; test P7 (legacy host) vẫn PASS |
| Không đổi A3 / D0-D1-D2 | Không đụng engine/định nghĩa điều kiện |
| Không chạm live DB | Chỉ container `adaptive-dashboard-postgres-test` (5443); live DB (5442) không đụng |
| Không commit/push/reset/checkout/stash | `git status` giữ nguyên baseline 18 mục |
| Migration additive/idempotent | `ADD COLUMN IF NOT EXISTS` + precondition fail-closed (mẫu 002-004) |

---

## 6. NOT VERIFIED / LƯU Ý

1. **Live DB:** chưa áp dụng 005 (chờ phê duyệt + backup — mục 4).
2. **E2E trình duyệt** (banner đếm ngược, nút freeze, nhãn d2Stage trong interaction thật): thuộc Batch G/B11 — FE mới được xác minh bằng typecheck/build.
3. **Legacy P3/P5** (host cũ thiếu `IEmailService`): tình trạng như các báo cáo trước — thuộc Batch B11.
4. **Legacy IN_PROGRESS session đang ở D2 (pre-005):** `D2LearningStartedAt = NULL` → freeze đầu tiên khởi động lại đồng hồ (chờ đủ 180s) — lựa chọn an toàn cho tính toàn vẹn nghiên cứu, đã ghi chú trong mã.
5. **Full suite:** chưa chạy toàn bộ test project (phạm vi chọn lọc theo rủi ro B2); chạy đầy đủ thuộc Batch B11.

---

## 7. KẾT LUẬN

Batch B2 (ESC-04 / M-5) hoàn tất: D2 bắt buộc qua LEARNING ≥ MinLearningSeconds (mặc định 180s, cấu hình được) trước khi freeze→EVALUATION; server ghi clock khi vào D2 (StartSession + AdvanceCondition); FE hiển thị giai đoạn + đếm ngược + chặn nút freeze; interaction được gắn nhãn d2Stage. Migration 005 đã chạy trên isolated test DB, snapshot EF đồng bộ (marker no-op), preflight mở rộng. Toàn bộ test mới + regression (40/40) PASS. **Dừng tại B2, chờ nghiệm thu trước khi chuyển B8.**
