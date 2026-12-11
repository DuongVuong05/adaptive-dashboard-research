# PHASE 4.3A.1 – MIGRATION & TEST CONSISTENCY AUDIT (READ-ONLY, phụ trợ cho PHASE-4.3A)

**Ngày:** 2026-12-09 (UTC+7) — **Chế độ:** READ-ONLY tuyệt đối (0 sửa file, 0 chạy test DB, 0 migration, 0 chạm live DB).  
**Phạm vi:** Đối chiếu 3 tầng — Raw SQL migrations (`Data/SqlMigrations/000..004`) ↔ EF `OnModelCreating` (`ApplicationDbContext.cs`) ↔ EF migration + snapshot (`Data/Migrations/20261123144734_Initial...` + `ApplicationDbContextModelSnapshot.cs`) — và đánh giá độ phủ test của `Phase42Wave2Tests.cs`.

---

## 1. KẾT LUẬN CHÍNH

1. **Schema raw SQL 000→004 khớp hoàn toàn với `OnModelCreating`** (chuỗi constraint 001→002 được precondition fail-closed bảo vệ) → có thể tiếp tục Phase 4.3B trên DB đã provision đúng.
2. **EF snapshot drift nghiêm trọng (17 nhóm object):** snapshot + migration EF duy nhất **không biết** tới: toàn bộ bảng `ExperimentSurveyResponses`, `TeachingSchedules`, `Notifications`, `LoginOtpChallenges`, `AccountInvitations`, `PasswordResetTokens`; cột `AccountStatus/IsDemoAccount/InvitedAt/ActivatedAt` (AspNetUsers); cột linkage `ExperimentSessionId/ExperimentTaskId` (UserInteractions, Recommendations); cột `SessionId/UsefulnessScore/TrustScore/EVALUATED` (RecommendationFeedbacks); cột D2 (ExperimentSessions); cột TaskValidation (ExperimentTasks).
3. **Kịch bản nguy hiểm:** (a) DB mới dựng chỉ bằng `Migrate()`/`--migrate-and-seed` → thiếu 17 nhóm object → hàng loạt 500, **login bị chặn toàn bộ** (JWT OnTokenValidated query `AccountStatus/IsDemoAccount`); (b) `dotnet ef migrations add` trong tương lai sẽ sinh migration xung đột với raw SQL (drift bom chậm); (c) `Program.cs:296-298` nuốt exception MigrateAsync âm thầm.
4. **Test còn thiếu 4 mục ưu tiên Cao** (mục 3) và `Phase2GroupATests.Unit07` chỉ bảo vệ 000/001, chưa bảo vệ 002/003/004 (`:451-459`).

## 2. BẢNG DRIFT CHÍNH (chi tiết 17 nhóm — trích 10 nhóm quan trọng nhất)

| Đối tượng | OnModelCreating | Raw SQL | EF snapshot |
| :--- | :--- | :--- | :--- |
| Bảng `ExperimentSurveyResponses` + unique `(SessionId, EvaluatedCondition)` | `:564-597` | 000 `:116,124-125`; 001 `:55-67` | **THIẾU hoàn toàn** |
| Check `EvaluatedCondition` | 5 giá trị `:568-570` | 000/001 (3 gt) → 002 (5 gt) `:78-83` | **THIẾU** |
| `UserInteractions.ExperimentSessionId/TaskId` + partial index | `:232-234,251-259` | 004 `:43-59,76-78` | **THIẾU** |
| `Recommendations.ExperimentSessionId` + partial index | `:418-420,437-440` | 004 `:62-69,80-82` | **THIẾU** |
| `RecommendationFeedbacks` mở rộng (SessionId/Usefulness/Trust/EVALUATED) | `:443-483` | 000_Baseline `:55-70` | **THIẾU** (initial chỉ 6 cột, check thiếu EVALUATED `:711`) |
| `ExperimentSessions` mở rộng (Phase/ShowExplanations/D2Stage/freeze/5 giá trị) | `:507-562` | 000_Prereq `:59-85`; 002 `:28-63` | **THIẾU** (initial check 3 gt `:678`) |
| `ExperimentTasks` TaskValidation (6 cột) | `:605-618` | 003 `:21-44` | **THIẾU** |
| `AspNetUsers.AccountStatus/IsDemoAccount/...` | `:93` | 000_Baseline `:129-132` | **THIẾU** |
| 5 bảng bảo mật/business (TeachingSchedules, Notifications, LoginOtpChallenges, AccountInvitations, PasswordResetTokens) | `:826-935` | 000_Baseline | **THIẾU toàn bộ** |
| Unique 3 cột `ExperimentResults` | `:654` | schema.sql:502 | CÓ (initial `:981-983`) |

**Thứ tự provision đúng (đã chứng minh):** EF initial (26 bảng) → 000_Prerequisite → 000_Baseline → 001 → 002 → 003 → 004 → seed.

## 3. TEST CÒN THIẾU (đối chiếu `Phase42Wave2Tests.cs`)

| # | Test thiếu | Ưu tiên |
|---|---|---|
| 1 | `LogBatch` linkage ExperimentSessionId/ExperimentTaskId từng event (LogEvent đã có — `BatchE_01`) | Cao |
| 2 | Session `COMPLETED`/`ABORTED` không được link (filter `Status==InProgress` ở `InteractionsController.cs:790` chưa được kiểm chứng) | Cao |
| 3 | FK `ON DELETE SET NULL` (xóa session/task → cột về NULL trên interactions/recommendations) | Cao |
| 4 | StartTask với condition khác `CurrentCondition` (đang được phép — gap F10 của 4.3A) | Cao |
| 5 | Preview/adapt + batch reuse mang `ExperimentSessionId` (gap ESC-05) | Trung bình |
| 6 | Unit07 mở rộng verify 002/003/004 tồn tại + nội dung | Thấp |
| 7 | Nhiều session IN_PROGRESS đồng thời → latest thắng | Thấp |

## 4. PHƯƠNG ÁN KHẮC PHỤC (CHƯA TRIỂN KHAI — chờ phê duyệt)

- **PA-A (khuyến nghị):** Giữ **raw SQL là nguồn chân lý**; đồng bộ `ApplicationDbContextModelSnapshot.cs` + Designer cho khớp `OnModelCreating` (chỉ sửa file snapshot/designer, **không** tạo migration áp dụng lên DB đã có raw SQL) — mục đích: `ef migrations add` tương lai không còn diff. Cần phê duyệt vì đụng file migration.
- **PA-B:** Mở rộng `000_Preflight_InspectSchemaAndData.sql` kiểm tra tồn tại cột/bảng/constraint của 002/003/004, chặn startup nếu thiếu (thay vì vỡ runtime).
- **PA-C:** Mở rộng `Phase2GroupATests.Unit07` cho 002/003/004 + bổ sung 4 test ưu tiên Cao ở mục 3.
- **Không khuyến nghị:** chuyển EF-managed lúc này (mất down-scripts + precondition guard, rủi ro dữ liệu).
- **Quyết định cần người dùng:** (1) PA-A có được phép sửa snapshot/Designer; (2) PA-B có được thay đổi hành vi khởi động; (3) xác nhận giữ raw SQL làm nguồn chân lý; (4) cho phép chạy integration test trên isolated DB (đã provision đủ 000-004) để có bằng chứng thực chạy.

*Báo cáo phụ trợ của `PHASE-4.3A-READ-ONLY-AUDIT.md` — không thay thế báo cáo chính.*
