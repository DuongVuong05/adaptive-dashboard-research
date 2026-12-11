# PHASE 4.3B.1 – IMPLEMENTATION REPORT: DATABASE SAFETY (PA-A/B/C/D)

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-09 (UTC+7)  
**Phạm vi:** Phase 4.3B.1 = Batch B12 của `PHASE-4.3B-IMPLEMENTATION-PLAN.md` (ESC-13 / G-4 mở rộng) — Database Safety.  
**Cơ sở:** `PHASE-4.3A1-MIGRATION-AND-TEST-CONSISTENCY-AUDIT.md` (17 nhóm object drift EF ↔ raw SQL) + đặc tả PA-A/B/C/D đã được phê duyệt.  
**Ràng buộc tuân thủ:** không kết nối/thay đổi live DB, không chạy migration lên database, chỉ build & verify offline, không sửa frontend, không đổi thuật toán A3 / trọng số 0.4R+0.4I+0.2E / nghiệp vụ D0-D1-D2, không commit/push/reset/checkout/stash, không ghi đè thay đổi chưa commit.

---

## 1. TÓM TẮT KẾT QUẢ

| PA | Nội dung | Trạng thái |
| :--- | :--- | :---: |
| PA-A | EF Snapshot — no-op marker migration 3 bước + review 17 nhóm object | ✅ HOÀN TẤT |
| PA-B | SQL Preflight mở rộng 000→004 + dữ liệu domain + EF history | ✅ HOÀN TẤT |
| PA-C | Fail-fast `Program.cs:293-304` (LogCritical + throw) | ✅ HOÀN TẤT |
| PA-D | `DATABASE-PROVISIONING.md` (6 bước chuẩn) | ✅ HOÀN TẤT |
| Verify | `dotnet build` + `has-pending-model-changes` offline | ✅ PASS |

**Kết quả build:** `dotnet build AdaptiveDashboard.sln` → **0 Error, 24 Warning** (toàn bộ warning tồn tại từ trước: nullable CS8602, ASPDEPR005, NU1902/NU1903 — không do Phase 4.3B.1).

**Kết quả snapshot:** `dotnet ef migrations has-pending-model-changes` → **"No changes have been made to the model since the last migration."**

---

## 2. FILE ĐÃ SỬA / TẠO MỚI (chỉ trong phạm vi PA-A/B/C/D)

| # | File | Hành động | Thuộc |
| :--- | :--- | :--- | :--- |
| 1 | `backend/AdaptiveDashboard.Backend/Data/Migrations/20261209140059_Phase43B1_SnapshotSync.cs` | **Tạo mới** — no-op marker: `Up()`/`Down()` rỗng, comment đầy đủ 17 nhóm object do raw SQL quản lý | PA-A |
| 2 | `backend/AdaptiveDashboard.Backend/Data/Migrations/20261209140059_Phase43B1_SnapshotSync.Designer.cs` | **Tạo mới** — Designer sinh tự động (mô hình đầy đủ sau đồng bộ) | PA-A |
| 3 | `backend/AdaptiveDashboard.Backend/Data/Migrations/ApplicationDbContextModelSnapshot.cs` | **Ghi đè** — snapshot tái sinh khớp `OnModelCreating` (1882 → 2565 dòng, đủ 17 nhóm object) | PA-A |
| 4 | `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Preflight_InspectSchemaAndData.sql` | **Mở rộng** — giữ nguyên phần 1-7 (inspection), thêm phần 8-15 fail-closed (chỉ SELECT + RAISE EXCEPTION) | PA-B |
| 5 | `backend/AdaptiveDashboard.Backend/Program.cs` | **Sửa** đúng khu vực 293-304: bỏ `catch { }`, thay `LogCritical` + `throw` | PA-C |
| 6 | `docs/research/phase-4.3-experiment-implementation/DATABASE-PROVISIONING.md` | **Tạo mới** — 6 bước provisioning + 6 cảnh báo W-1..W-6 | PA-D |

**Baseline git bảo toàn:** `git status` trước và sau phiên giống hệt nhau về top-level (2 modified + 16 untracked). Không commit/push/reset/checkout/stash. Không file frontend nào bị chạm. Không đụng A3, trọng số, D0/D1/D2.

---

## 3. ĐÁNH GIÁ CHỈ TIÊU NGHIỆM THU DB-01 → DB-12

| # | Chỉ tiêu | Kết quả | Bằng chứng |
| :--- | :--- | :---: | :--- |
| DB-01 | Snapshot EF đồng bộ với `OnModelCreating` | ✅ PASS | `dotnet ef migrations has-pending-model-changes` → "No changes" |
| DB-02 | No-op marker: `Up()`/`Down()` rỗng + comment lý do 17 nhóm object | ✅ PASS | `20261209140059_Phase43B1_SnapshotSync.cs` (69 dòng, thân rỗng) |
| DB-03 | Không áp dụng migration lên database nào (không `database update`) | ✅ PASS | Không có lệnh `database update` nào được chạy; chỉ `migrations add` (offline) |
| DB-04 | Snapshot chứa đủ 17 nhóm object đã drift | ✅ PASS | Review toàn bộ diff sinh ra + grep snapshot: `ExperimentSurveyResponses`, `TeachingSchedules`, `Notifications`, `LoginOtpChallenges`, `AccountInvitations`, `PasswordResetTokens`, `AccountStatus`/`IsDemoAccount`/`InvitedAt`/`ActivatedAt`, linkage `ExperimentSessionId`/`ExperimentTaskId` (UserInteractions, Recommendations), `SessionId`/`UsefulnessScore`/`TrustScore`/`EVALUATED` (RecommendationFeedbacks), D2 columns (ExperimentSessions), TaskValidation 6 cột (ExperimentTasks), `ConditionOrder` varchar(50), check 5 giá trị, SeqIndex 1..4, Students `DateOfBirth`/`Gender` — đều xuất hiện |
| DB-05 | Preflight kiểm tra object 000_Prerequisite/000_Baseline/001/002/003/004 (cột, check constraint, partial index, FK) | ✅ PASS (nội dung) | Blocks 8-13 của preflight: cột 8a/9b/9c/9f/9g/11a/12a/12c/13a/13b; check 8b/9d/11c-11g/12b; index 9e/10/13d/13e; FK ON DELETE SET NULL 13c (`confdeltype='n'`) |
| DB-06 | Preflight kiểm tra dữ liệu ngoài domain (CurrentCondition/SeqIndex/Phase/D2Stage/AnswerValidationType) | ✅ PASS (nội dung) | Block 14a-14h: 8 kiểm tra domain, RAISE EXCEPTION khi có dòng ngoài domain |
| DB-07 | Preflight kiểm tra `__EFMigrationsHistory` đúng 1 dòng initial | ✅ PASS (nội dung) | Block 15: bảng tồn tại + COUNT=1 + MigrationId = `20261123144734_InitialAdaptiveDashboardSchema` |
| DB-08 | Không còn `catch { }` nuốt lỗi migration; LogCritical + throw; không log connection string | ✅ PASS | `Program.cs:298-313`: `catch (Exception ex) { app.Logger.LogCritical(ex, "[MIGRATION] ..."); throw; }` — message không chứa connection string |
| DB-09 | Raw SQL migration không tự chạy khi startup | ✅ PASS | Review `Program.cs` + `AcademicP2Seeder.EnsureSchemaAndSeedAsync` — seeder không còn DDL ("Schema/DDL execution intentionally removed", dòng 88-89); PA-C không thêm cơ chế tự chạy nào |
| DB-10 | `DATABASE-PROVISIONING.md` đủ 6 bước + cảnh báo `--migrate-and-seed` sau raw SQL + dùng `ADAPTIVE_DASHBOARD_DB_CONNECTION`, không secret | ✅ PASS | File 6 bước chuẩn; W-1/W-2/W-5; không chứa giá trị secret thật |
| DB-11 | Build PASS; không sửa frontend; không đụng live DB; không commit/push | ✅ PASS | Build 0 Error; git status baseline bảo toàn; không lệnh ghi nào lên git |
| DB-12 | `ef migrations add` tương lai không còn diff ngoài ý muốn | ✅ PASS | DB-01 (No changes) — diff tương lai giờ chỉ sinh từ thay đổi `OnModelCreating` thật sự |

---

## 4. CHI TIẾT TRIỂN KHAI

### 4.1 PA-A — EF Snapshot (no-op marker migration, 3 bước)

1. **Design-time env giả hợp lệ** (không kết nối — `migrations add` không bao giờ mở kết nối):
   - `ADAPTIVE_DASHBOARD_DB_CONNECTION="Host=127.0.0.1;Port=5432;Database=adaptive_dashboard_design_time_only;Username=design_time;Password=design_time_only"` (giá trị giả, chỉ để resolver parse được)
   - `ADAPTIVE_JWT_KEY` = chuỗi ngẫu nhiên ≥32 bytes (chỉ tồn tại trong env của lệnh, không ghi vào file nào)
2. `dotnet ef migrations add Phase43B1_SnapshotSync --output-dir Data/Migrations` → sinh `20261209140059_Phase43B1_SnapshotSync.cs/.Designer.cs` + snapshot tái sinh. Diff sinh ra khớp chính xác 17 nhóm object của audit 4.3A.1 (đã review từng khối: 5 bảng bảo mật/business, AspNetUsers 4 cột, RecommendationFeedbacks 5 cột + 3 check, ExperimentSessions 9 cột + 4 check, ExperimentTasks 6 cột + check, ExperimentResults 3 cột + 2 check, linkage 004 + 3 partial index + 4 FK SET NULL, Students 2 cột, ModelName 7 giá trị, ConditionOrder varchar(50), unique (SessionId, Condition)).
3. **Xóa rỗng thân `Up()`/`Down()`** của migration mới, giữ comment liệt kê đủ 17 nhóm + lý do raw SQL là nguồn chân lý. Designer giữ nguyên (đây là mô hình tại thời điểm migration).
4. **Verify offline:** `has-pending-model-changes` = **No changes** ✅ — mục tiêu "`ef migrations add` tương lai không còn diff" đạt được.
5. **Không** chạy `database update` lên bất kỳ database nào (đúng đặc tả).

### 4.2 PA-B — SQL Preflight mở rộng

`000_Preflight_InspectSchemaAndData.sql` giữ nguyên phần inspection 1-7 (thuần SELECT báo cáo), thêm phần **fail-closed 8-15** (DO blocks chỉ SELECT + RAISE EXCEPTION, không ALTER/CREATE/UPDATE/DELETE):

- **8** — 000_Prerequisite: cột `ExperimentPhase`/`ShowExplanations`; `CK_Recommendations_ModelName` đủ 7 model name.
- **9** — 000_Baseline: 6 bảng (TeachingSchedules, Notifications, LoginOtpChallenges, AccountInvitations, PasswordResetTokens, ExperimentSurveyResponses); AspNetUsers 4 cột; RecommendationFeedbacks 5 cột + 3 check (EVALUATED, Usefulness 1-5, Trust 1-5) + index SessionId; ExperimentSessions NasaTlxScore/TrustScore; Students DateOfBirth/Gender.
- **10** — 001: unique `(ExperimentSessionId, EvaluatedCondition)` hợp lệ; index legacy 1-1 `IX_ExperimentSurveyResponses_ExperimentSessionId` phải **không còn**.
- **11** — 002: 5 cột controlled-protocol; `ConditionOrder` varchar(50); 5 check 5-giá-trị (CurrentCondition, Results.Condition, SurveyResponses.EvaluatedCondition); D2Stage; D2ExplanationOrder; SeqIndex 1..4.
- **12** — 003: 6 cột TaskValidation + check AnswerValidationType; ExperimentResults SubmittedAnswer/ExpectedAnswerSnapshot/StartedAt.
- **13** — 004: linkage columns; 3 FK ON DELETE SET NULL (kiểm `confdeltype='n'`); partial unique index `IX_UserInteractions_User_Session_ClientSeq_Unique`; 2 partial analytics index.
- **14** — Dữ liệu ngoài domain (8 kiểm tra a-h): CurrentCondition, ExperimentPhase, D2Stage, D2ExplanationOrder, DashboardCondition, ConditionSequenceIndex, EvaluatedCondition, AnswerValidationType → RAISE EXCEPTION nếu tồn tại dòng ngoài domain.
- **15** — `__EFMigrationsHistory` tồn tại, **đúng 1 dòng** `20261123144734_InitialAdaptiveDashboardSchema`.

### 4.3 PA-C — Fail-fast `Program.cs:293-304`

- Bỏ `try { await db.Database.MigrateAsync(); } catch { /* Ignore pending model warning */ }`.
- Thay bằng `catch (Exception ex) { app.Logger.LogCritical(ex, "[MIGRATION] EF Core migration failed ..."); throw; }` — message hướng dẫn chạy raw SQL 000..004 + link DATABASE-PROVISIONING.md, **không chứa connection string**.
- Không thêm bất kỳ cơ chế tự chạy raw SQL nào khi startup (raw SQL chỉ chạy thủ công — giữ nguyên thỏa thuận).

### 4.4 PA-D — DATABASE-PROVISIONING.md

6 bước chuẩn: **(1)** tạo DB rỗng → **(2)** EF initial (target đúng `20261123144734_...`) → **(3)** raw SQL 000_Prerequisite + 000_Baseline → **(4)** raw SQL 001→004 (mỗi script `-v ON_ERROR_STOP=1`, loop dừng ngay khi lỗi) → **(5)** preflight fail-closed → **(6)** khởi động + health check. Kèm 6 cảnh báo W-1..W-6 (đặc biệt: `--migrate-and-seed` chỉ chạy sau raw SQL vì seeder chạm `AccountStatus`; marker migration không bao giờ áp dụng; history luôn 1 dòng). Toàn bộ dùng biến `ADAPTIVE_DASHBOARD_DB_CONNECTION` — **không secret thật** trong tài liệu.

---

## 5. CÁC MỤC NOT VERIFIED (giới hạn bắt buộc của phiên)

| # | Mục | Lý do |
| :--- | :--- | :--- |
| NV-1 | Preflight chạy thực tế trên PostgreSQL | Bị cấm kết nối bất kỳ database nào trong phiên này — cú pháp PL/pgSQL chưa được server thực thi kiểm chứng (chỉ review tĩnh) |
| NV-2 | Hành vi runtime của PA-C (LogCritical + throw khi MigrateAsync lỗi) | Cần chạy ứng dụng với DB — vi phạm ràng buộc offline |
| NV-3 | Integration tests (92 test hiện có) | Đúng chỉ đạo: chưa chạy vì chưa xác nhận database cô lập |
| NV-4 | Kiểm tra 17 nhóm object trên database thật | Chỉ đối chiếu 3 tầng file (raw SQL ↔ OnModelCreating ↔ snapshot) — đúng bản chất offline của PA-A |

---

## 6. QUAN SÁT & RỦI RO NGOÀI PHẠM VI (không xử lý trong phiên này)

1. **Delta model-vs-raw-SQL còn lại (vô hại, mang tính ghi nhận):** mô hình EF sau đồng bộ còn chứa 3 index theo convention của FK (`IX_UserInteractions_ExperimentTaskId`, `IX_AccountInvitations_InvitedByUserId`, `IX_TeachingSchedules_CourseId`) và FK `FK_RecommendationFeedbacks_ExperimentSessions_SessionId` mà raw SQL không tạo. Các object này chỉ tồn tại trong model/snapshot, **không bao giờ được áp dụng** (marker no-op + raw SQL là nguồn chân lý) → không ảnh hưởng runtime. Nếu muốn model khớp tuyệt đối raw SQL, cần quyết định riêng ở phase sau (thêm cấu hình suppress convention — ngoài phạm vi PA-A).
2. **`Program.cs:43` vẫn giữ `Ignore(RelationalEventId.PendingModelChangesWarning)`** — từng được thêm để triệt tiêu warning drift cũ. Sau PA-A drift đã hết nên dòng này trở nên thừa; gỡ nó sẽ phục hồi khả năng cảnh báo drift trong tương lai. Nằm ngoài khu vực PA-C (293-304) nên **không sửa** — đề xuất cân nhắc ở phase sau.
3. **NuGet warning NU1902/NU1903:** `System.Security.Cryptography.Pkcs 10.0.0` có advisory moderate + high — tồn tại từ trước phiên này, liên quan bảo mật package, đề xuất bản vá ở một phase khác.
4. **Preflight khối 15 vs `--migrate-and-seed`:** nếu operator lỡ chạy `Migrate()` toàn phần, history sẽ có 2 dòng (initial + marker) → preflight báo lỗi đúng thiết kế (fail-closed) — đây là hành vi mong muốn, đã ghi rõ trong PA-D (W-2/W-5).

---

## 7. KẾT LUẬN

Phase 4.3B.1 hoàn tất đúng đặc tả PA-A/B/C/D, toàn bộ 12 chỉ tiêu DB-01..DB-12 PASS ở mức có thể kiểm chứng offline; các mục cần database thật được đánh dấu NOT VERIFIED rõ ràng. **Không chuyển sang Phase 4.3B.2** — chờ nghiệm thu.
