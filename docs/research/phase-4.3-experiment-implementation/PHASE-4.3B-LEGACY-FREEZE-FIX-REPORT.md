# PHASE 4.3B – LEGACY SESSION FREEZE BUG FIX REPORT

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-10 (UTC+7)  
**Phạm vi:** Sửa lỗi tương thích phiên legacy (`D2LearningStartedAt == null`) trong `FreezeD2Profile` + bổ sung regression/concurrency tests trên isolated test DB.  
**Nguyên tắc tuân thủ:** Không truy cập/ghi Live DB, không migration, không sửa frontend/Docker Compose/env, không build/deploy image production, không restart container, không thao tác Git.

---

## 1. Root Cause (Nguyên nhân gốc)

Tại `ExperimentsController.FreezeD2Profile` (`POST /api/experiments/sessions/{sessionId}/d2-stage/freeze`), mã nguồn trước khi sửa thực hiện:

```csharp
var minLearningSeconds = GetConfiguredMinLearningSeconds();
var learningStartedAt = session.D2LearningStartedAt ?? DateTimeOffset.UtcNow;
var elapsedSeconds = (DateTimeOffset.UtcNow - learningStartedAt).TotalSeconds;
if (elapsedSeconds < minLearningSeconds)
{
    return Conflict(...);
}
```

**Bốn vấn đề phát sinh với các phiên legacy (tạo trước migration `005`, đang có `D2LearningStartedAt = NULL`, ví dụ 5 phiên `IN_PROGRESS` cũ ở điều kiện `D2` / `LEARNING`):**

1. **Không persist timestamp khởi tạo:** Biểu thức `session.D2LearningStartedAt ?? DateTimeOffset.UtcNow` chỉ gán vào biến cục bộ `learningStartedAt`, **không** gán vào `session.D2LearningStartedAt`, **không** gọi `SaveChangesAsync`, và **không** commit transaction trước khi trả `409 Conflict` (`await using var tx` tự rollback khi dispose).
2. **Kẹt HTTP `409 Conflict` vĩnh viễn:** Với cấu hình mặc định production (`MinLearningSeconds = 180`), `elapsedSeconds` luôn ≈ `0 < 180`. Mỗi lần người dùng thử freeze lại — kể cả sau khi đã chờ quá 180 giây — server vẫn đọc `D2LearningStartedAt = NULL`, tự tính lại `DateTimeOffset.UtcNow`, và trả `409 Conflict` với `remainingSeconds = 180` mãi mãi.
3. **Mốc thời gian không nhất quán giữa các request:** Mỗi request tự tạo một mốc `UtcNow` tạm thời khác nhau trong bộ nhớ rồi hủy bỏ; endpoint `GET /api/experiments/sessions/me/survey-status` cũng tiếp tục trả `d2LearningStartedAt = null`, nên đồng hồ đếm ngược trên UI không bao giờ có mốc thời gian server cho phiên legacy.
4. **Kể cả khi `MinLearningSeconds = 0`:** Phiên legacy chuyển sang `EVALUATION` nhưng cột `D2LearningStartedAt` trong DB vẫn bị bỏ trống `NULL`.

---

## 2. Danh sách file thay đổi

Chỉ có **2 file code/test** được chỉnh sửa và **1 file báo cáo** được tạo mới (không thay đổi file nào ngoài phạm vi):

| File | Loại thay đổi | Phạm vi |
| :--- | :--- | :--- |
| `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` | Sửa (+25 / -5 dòng, dòng 1909–1955) | Persist `D2LearningStartedAt` cho phiên legacy trong `FreezeD2Profile` |
| `backend/AdaptiveDashboard.Tests/Phase43B2D2LearningTests.cs` | Bổ sung (+208 dòng, dòng 372–579) | Thêm 4 regression & concurrency tests (`B2_05`–`B2_08`) |
| `docs/research/phase-4.3-experiment-implementation/PHASE-4.3B-LEGACY-FREEZE-FIX-REPORT.md` | Tạo mới | Báo cáo này |

---

## 3. Mô tả chi tiết thay đổi

Trong `ExperimentsController.FreezeD2Profile` (`backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`, dòng 1909–1955):

1. **Chuẩn hóa mốc thời gian một lần (`var now = DateTimeOffset.UtcNow;`):** Dùng thống nhất một mốc `now` cho cả khởi tạo `D2LearningStartedAt`, tính `elapsedSeconds`, và gán `ProfileFrozenAt ??= now`, loại bỏ sai số lệch giữa các lần gọi `DateTimeOffset.UtcNow`.
2. **Khởi tạo & persist mốc LEARNING cho phiên legacy bên trong giao dịch khóa dòng (`SELECT ... FOR UPDATE`):**
   - `FreezeD2Profile` đã mở giao dịch có khóa hàng `SELECT "Id" FROM "ExperimentSessions" WHERE "Id" = {sessionId} FOR UPDATE` thông qua `BeginSessionSerializedTransactionAsync` trước khi đọc entity `session`.
   - Khi `session.D2LearningStartedAt == null`: gán `session.D2LearningStartedAt = now` và đánh dấu `initializedLegacyLearningClock = true`.
   - Khi `elapsedSeconds < minLearningSeconds`: nếu `initializedLegacyLearningClock == true`, gọi `await _db.SaveChangesAsync(ct)` và `await tx.CommitAsync(ct)` **trước khi** trả `409 Conflict`. `D2Stage` giữ nguyên `LEARNING`, `IsProfileFrozen` giữ nguyên `false`, `ProfileFrozenAt` giữ nguyên `null`.
   - Khi `elapsedSeconds >= minLearningSeconds`: cập nhật `D2Stage = EVALUATION`, `IsProfileFrozen = true`, `ProfileFrozenAt ??= now`, rồi lưu và commit trong cùng một transaction (bảo toàn `D2LearningStartedAt` đã có hoặc vừa khởi tạo khi `MinLearningSeconds = 0`).
3. **An toàn đồng thời (Concurrency safety):**
   - Với 2 request gọi đồng thời vào cùng phiên legacy (`D2LearningStartedAt = NULL`), request thứ 2 bị chặn tại `SELECT ... FOR UPDATE` cho tới khi request thứ 1 commit mốc `T1`.
   - Sau khi request 1 commit, PostgreSQL `READ COMMITTED` trả bản ghi đã commit (`D2LearningStartedAt = T1 != null`) cho request 2; request 2 không ghi đè `T1`, cùng trả `409 Conflict` khi chưa đủ `minLearningSeconds`, và không bao giờ tạo trạng thái không nhất quán hoặc bypass thời gian học.
4. **Không thay đổi ngoài phạm vi:**
   - Phiên mới đã có `D2LearningStartedAt != null` (từ `StartSession` hoặc `AdvanceCondition`) đi qua nhánh không ghi đè — giữ nguyên 100% hành vi hiện hành.
   - Không đổi API contract HTTP 409 / HTTP 200, không đổi quy trình D0/D1/D2, không đổi Latin Square / counterbalancing 12 block.

---

## 4. Test Cases & Kết quả

Mọi bài kiểm thử chạy hoàn toàn trên database test cô lập `adaptive_dashboard_test_isolated` (`127.0.0.1:5443`, container `adaptive-dashboard-postgres-test`), qua validator fail-closed `TestInfrastructureFixtureHelper.ResolveIsolatedTestConnectionStringOrThrow()`.

### 4.1. Suite `Phase43B2D2LearningTests` (8/8 PASS — 4 test cũ + 4 test mới)

| Test Case | Kịch bản kiểm chứng | Kết quả |
| :--- | :--- | :---: |
| `B2_01_FreezeAtNonD2Condition_Returns409` | Freeze ở điều kiện không phải D2 → `409` | **PASS** |
| `B2_02_FreezeBeforeMinLearningSeconds_Returns409` | Phiên mới chưa đủ 180s → `409` kèm `remainingSeconds > 0` | **PASS** |
| `B2_03_FreezeAfterMinLearningSeconds_Succeeds_ThenDoubleFreeze409` | Phiên đủ 180s → `200`, freeze lần 2 → `409` | **PASS** |
| `B2_04_AdvanceIntoFirstD2_SetsLearningStage_AndClock` | Chuyển vào D2 lần đầu ghi `D2Stage=LEARNING` và `D2LearningStartedAt` | **PASS** |
| `B2_05_LegacyNullTimestamp_FirstFreeze_PersistsClockAndReturns409_WithoutEarlyFreeze` *(mới)* | Phiên legacy (`D0->D1->D2`, `D2`, `D2LearningStartedAt = null`): lần 1 trả `409` (không freeze sớm, không bypass 180s), persist `D2LearningStartedAt` xuống DB, `GET /api/experiments/sessions/me/survey-status` trả đúng mốc đó; lần 2 ngay sau đó vẫn `409` và không ghi đè mốc đã lưu | **PASS** |
| `B2_06_LegacyNullTimestamp_CanFreezeAfterMinLearningSecondsElapsed` *(mới)* | Phiên legacy khởi tạo & persist mốc ở lần gọi 1 (`409`), sau khi đủ `>= 180s` (backdate deterministic `-200s`) gọi freeze → `200 OK`, `D2Stage=EVALUATION`, `IsProfileFrozen=true`, `ProfileFrozenAt != null`, giữ nguyên `D2LearningStartedAt` | **PASS** |
| `B2_07_NewSessionWithExistingTimestamp_NotOverwrittenOnEarlyOrSuccessfulFreeze` *(mới)* | Phiên mới có sẵn `D2LearningStartedAt` (`-45s`): gọi freeze sớm → `409` (`elapsedSeconds >= 40`, `remainingSeconds <= 140`) không ghi đè mốc gốc; sau khi đủ thời gian → `200 OK` vẫn không ghi đè mốc | **PASS** |
| `B2_08_LegacyNullTimestamp_ConcurrentFreezeRequests_ConsistentSingleTimestampAndNoBypass` *(mới)* | Hai request đồng thời (`Task.WhenAll`) vào cùng phiên legacy `D2LearningStartedAt = null` → cả 2 trả `409`, 0 lỗi 500, không bypass, hội tụ đúng 1 mốc `D2LearningStartedAt` duy nhất (kiểm tra thêm request thứ 3 không đổi mốc); sau khi đủ 180s, 2 request freeze đồng thời → đúng **1 `200 OK`** và **1 `409 Conflict`** | **PASS** |

- **Tổng kết suite `Phase43B2D2LearningTests`:** `Failed: 0, Passed: 8, Skipped: 0, Total: 8` (8.07s).

### 4.2. Regression Sweep toàn bộ nhóm Experiment / Freeze D2

Lệnh chạy:
`dotnet test backend\AdaptiveDashboard.Tests\AdaptiveDashboard.Tests.csproj --no-build --filter "FullyQualifiedName~Phase43B|FullyQualifiedName~Phase42Wave2Tests|FullyQualifiedName~ExperimentEvaluationP7Tests" --verbosity minimal`

- **Kết quả:** **`Failed: 0, Passed: 55, Skipped: 0, Total: 55`** (30s).

---

## 5. Build Result

Lệnh chạy: `dotnet build backend\AdaptiveDashboard.sln --no-restore -p:UseSharedCompilation=false`

- **Kết quả:** **`Build succeeded — 0 Error(s)`** (7.25s; các warning còn lại đều là warning có sẵn của dependency/legacy file, không phát sinh bất kỳ warning mới nào trên 2 file đã sửa).

---

## 6. Xác nhận tuân thủ giới hạn bắt buộc

| Hạng mục ràng buộc | Trạng thái | Bằng chứng |
| :--- | :---: | :--- |
| Không truy cập hoặc ghi Live DB (`adaptive_dashboard_db`) | **ĐẠT** | Không chạy bất kỳ câu lệnh `psql`/EF/app nào tới `adaptive_dashboard_db` (port `5442`); toàn bộ test chạy với fail-closed validator tới `adaptive_dashboard_test_isolated` (port `5443`). |
| Không chạy migration trên bất kỳ database nào | **ĐẠT** | Không chạm file trong `Data/Migrations/` hay `Data/SqlMigrations/`, không chạy `psql` migration hay `ef database update`. |
| Không sửa frontend, Docker Compose hoặc cấu hình `.env` | **ĐẠT** | Kiểm tra timestamp file sửa đổi từ đầu tác vụ: chỉ có `ExperimentsController.cs`, `Phase43B2D2LearningTests.cs` và báo cáo này. |
| Không build/deploy image production, không restart container | **ĐẠT** | `StartedAt` giữ nguyên trên `adaptive_dashboard_db` (`2026-12-09T10:55:53Z`), `adaptive_dashboard_backend` (`2026-12-09T12:30:12Z`), `adaptive_dashboard_frontend` (`2026-12-09T12:32:01Z`), `adaptive-dashboard-postgres-test` (`2026-12-08T10:31:24Z`). |
| Không bật PILOT, không tạo tài khoản người tham gia | **ĐẠT** | Không đụng cấu hình runtime hoặc tài khoản Live. |
| Không commit, push, reset, checkout hoặc stash Git | **ĐẠT** | `git status --short` giữ nguyên baseline 18 mục, không chạy lệnh ghi Git nào. |
| Không để lộ mật khẩu hoặc connection string | **ĐẠT** | Không in/ghi mật khẩu hay chuỗi kết nối ra terminal, log hoặc báo cáo. |

---

**Trạng thái:** Hoàn tất Bước 1–5. **Đang DỪNG — chờ phê duyệt riêng trước khi chuyển sang giai đoạn Build & Deploy.**
