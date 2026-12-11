# PHASE 4.2 – BATCH SEC-13: DATABASE CONFIGURATION SECURITY — BÁO CÁO NGHIỆM THU

**Dự án:** Adaptive Dashboard Research  
**Đề tài:** Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng  
**Batch:** SEC-13 — Bảo mật cấu hình kết nối cơ sở dữ liệu  
**Thời điểm thực hiện:** 2026-12-09 (UTC+7)  
**Cơ sở đối chiếu:** `docs/research/phase-4.2-security-remediation/PHASE-4.2-READ-ONLY-AUDIT-REPORT.md` (mục 3.1 — SEC-13) và `PHASE-4.0-SECURITY-AUDIT.md` (SEC-13).  
**Nguyên tắc tuân thủ:** Không migration; không kết nối/thay đổi live DB; không sửa mật khẩu PostgreSQL trong volume; không chỉnh sửa `.env`; không rotate secret (thuộc ROT-01); không sửa Frontend; không đổi công thức A3; không đổi dữ liệu nghiên cứu; không xóa/di chuyển file SQL backup; không commit/push; không ghi đè báo cáo Phase 4.1/4.2 trước đó; bảo toàn mọi thay đổi Git đang tồn tại.

---

## 1. EXECUTIVE SUMMARY

Batch SEC-13 xử lý 3 lỗ hổng cấu hình database do kiểm toán Phase 4.2 xác nhận:

| Mã | Vấn đề | Trước Batch | Sau Batch |
| :--- | :--- | :--- | :--- |
| SEC-13.1 | Fallback connection string hard-code kèm mật khẩu mặc định `ChangeMe_DevOnly_2026!` trong `Program.cs` | Fallback `Host=localhost;Port=5432;...;Password=ChangeMe_DevOnly_2026!` | **Đã loại bỏ hoàn toàn** — chuyển sang `DatabaseConnectionStringResolver` fail-fast, không có giá trị mặc định |
| SEC-13.2 | `LoadDotEnvFiles()` ghi đè biến môi trường hệ thống; nạp `.env` cả trong Production | `Environment.SetEnvironmentVariable(key, val)` vô điều kiện, mọi môi trường | **Đã sửa** — `DotEnvLoader` chỉ điền biến chưa tồn tại (OS/Docker/CI ưu tiên cao hơn), Production **không** tự nạp `.env` |
| SEC-13.3 | `docker-compose.yml` không bắt buộc `POSTGRES_PASSWORD` | `${POSTGRES_PASSWORD}` (cho phép rỗng) | **Đã sửa** — fail-fast `${POSTGRES_PASSWORD:?...}`; đồng thời sửa lỗi YAML tiềm ẩn ở dòng `JWT_SECRET` khiến `docker compose config` fail |

Kết quả: **Backend build 0 lỗi · 9/9 unit tests SEC-13 PASS · 80/80 bộ test chọn lọc (71 cũ + 9 mới) PASS trên isolated test DB · `docker compose config` VALID · fail-fast đã chứng minh thực nghiệm.** Không có regression, không có fallback sang live DB, không secret nào bị in ra.

---

## 2. CÁC FILE ĐÃ THAY ĐỔI

| File | Loại | Nội dung thay đổi |
| :--- | :--- | :--- |
| `backend/AdaptiveDashboard.Backend/Security/DatabaseConnectionStringResolver.cs` | **Mới** | Resolver tập trung cho connection string (mục 4) |
| `backend/AdaptiveDashboard.Backend/Security/DotEnvLoader.cs` | **Mới** | Loader `.env` an toàn (mục 3-B) |
| `backend/AdaptiveDashboard.Backend/Program.cs` | Sửa | Bỏ fallback hard-code; thay `LoadDotEnvFiles` cũ bằng `DotEnvLoader`; nối resolver |
| `backend/AdaptiveDashboard.Tests/Phase42Sec13DatabaseConfigTests.cs` | **Mới** | 9 unit tests phủ 8 trường hợp bắt buộc |
| `docker-compose.yml` | Sửa | `POSTGRES_PASSWORD: ${POSTGRES_PASSWORD:?...}` (fail-fast); sửa lỗi YAML `: ` trong message `JWT_SECRET` (lỗi tiềm ẩn từ Phase 4.1 khiến `docker compose config` fail ngay cả khi chưa sửa SEC-13) |
| `docs/research/phase-4.2-security-remediation/PHASE-4.2-SEC13-IMPLEMENTATION-REPORT.md` | **Mới** | Báo cáo này |

**Không thay đổi:** Frontend, công thức A3, `TestInfrastructureFixtureHelper` (đường test DB cô lập giữ nguyên), `.env`, `.env.example`, `appsettings.json`, file SQL backup, schema.sql, SqlMigrations.

---

## 3. CHI TIẾT XỬ LÝ TỪNG VẤN ĐỀ

### A. SEC-13.1 — Database Connection Fallback (Batch A)

- **Trước:** `Program.cs:54-59` — `GetConnectionString("DefaultConnection")` → env → `?? "Host=localhost;Port=5432;Database=adaptive_dashboard_db;Username=adaptive_user;Password=ChangeMe_DevOnly_2026!"`.
- **Sau:** `Program.cs` gọi `DatabaseConnectionStringResolver.Resolve(builder.Configuration, builder.Environment.EnvironmentName)` — **không còn bất kỳ chuỗi kết nối mặc định nào trong mã nguồn** (grep xác nhận chuỗi fallback đã biến mất khỏi toàn repo ngoài phần tài liệu kiểm toán).
- **Khảo sát toàn bộ nơi lấy connection string** (chỉ đọc, không in giá trị): ứng dụng thật chỉ có 1 điểm duy nhất (`Program.cs`); các lớp test dùng `TestInfrastructureFixtureHelper` fail-closed riêng (giữ nguyên); `Phase2GroupATests.cs:225` là chuỗi model-inspection với credentials giả (không mở kết nối, không phải fallback DB thật — giữ nguyên).
- Không thay đổi database provider (vẫn Npgsql/PostgreSQL) và không thay đổi cấu trúc dữ liệu.

### B. SEC-13.2 — LoadDotEnvFiles (Batch B)

- **Trước:** mọi môi trường đều nạp `.env` và `SetEnvironmentVariable` **ghi đè** giá trị hệ thống.
- **Sau:** `DotEnvLoader.LoadDotEnvFiles(baseDirectory, environmentName)`:
  - Production → `return false`, không đọc bất kỳ file `.env` nào.
  - Development/Testing → nạp file `.env` đầu tiên tồn tại trong 5 vị trí ứng viên (giữ nguyên danh sách vị trí cũ), mỗi biến chỉ được **điền khi chưa tồn tại** trong process environment (OS/Docker/CI/CD ưu tiên tuyệt đối).
  - Không có bất kỳ lệnh log giá trị nào trong loader.
- `Program.cs` truyền tên môi trường từ `DOTNET_ENVIRONMENT`/`ASPNETCORE_ENVIRONMENT` — giữ nguyên thứ tự nạp **trước** `CreateBuilder` để không làm hỏng luồng cấu hình hiện có.

### C. SEC-13.3 — Docker Compose (Batch C)

- `POSTGRES_PASSWORD: ${POSTGRES_PASSWORD:?POSTGRES_PASSWORD must be set (no default database password) - generate one with "openssl rand -base64 24"}` — PostgreSQL **không thể** khởi động với mật khẩu rỗng.
- **Tính nhất quán:** db service (dòng 14), backend `ConnectionStrings__DefaultConnection` (dòng 45) và ai-service `PGPASSWORD` (dòng 118) đều dùng chung `${POSTGRES_PASSWORD}` — 1 nguồn duy nhất, không mật khẩu literal trong file.
- **Phát hiện & sửa lỗi YAML tiềm ẩn:** message interpolation chứa `: ` (dấu hai chấm + khoảng trắng) khiến `docker compose config` fail ở dòng 14 (mới) và dòng 45 (`JWT_SECRET`, tồn tại từ Phase 4.1). Đã chuẩn hóa cả hai message về dạng trích dẫn không chứa `: ` — `docker compose config -q` giờ VALID.

---

## 4. THIẾT KẾ DATABASECONNECTIONSTRINGRESOLVER

```csharp
public static class DatabaseConnectionStringResolver
{
    public const string ConnectionStringEnvVar = "ADAPTIVE_DASHBOARD_DB_CONNECTION";

    public static bool IsProductionEnvironment(string? environmentName); // equals "Production" (ignore case)

    public static string Resolve(IConfiguration configuration, string? environmentName)
    {
        // 1. env ADAPTIVE_DASHBOARD_DB_CONNECTION
        //    ?? configuration.GetConnectionString("DefaultConnection")
        // 2. blank  -> throw (fail-fast, không có giá trị mặc định)
        // 3. parse  -> NpgsqlConnectionStringBuilder; lỗi định dạng -> throw (không in giá trị)
        // 4. Production && Password rỗng -> throw (Production bắt buộc có mật khẩu;
        //    Development cho phép trust auth cục bộ không mật khẩu)
        // 5. trả về chuỗi gốc
    }
}
```

- **Quy tắc ưu tiên cấu hình:** `ADAPTIVE_DASHBOARD_DB_CONNECTION` (env) > `ConnectionStrings:DefaultConnection` (IConfiguration: user-secrets / `ConnectionStrings__DefaultConnection` từ compose / appsettings). Không tồn tại nguồn thứ ba.
- **Fail-fast:** thiếu cấu hình → ném `InvalidOperationException` ngay khi khởi động (đúng nguyên tắc fail-closed đã áp dụng cho JWT ở Phase 4.1).
- **Phân biệt môi trường:** Production bắt buộc password trong chuỗi kết nối; Development cho phép không password (local trust). Testing không bị ảnh hưởng — test project không gọi resolver này mà dùng `TestInfrastructureFixtureHelper` fail-closed riêng.
- **Không lộ secret:** mọi message lỗi chỉ chứa tên biến và hướng dẫn, **không bao giờ** chứa giá trị chuỗi kết nối, mật khẩu, host, username hay database name.

---

## 5. QUY TẮC ƯU TIÊN CẤU HÌNH (tổng hợp sau Batch)

| Nguồn | Độ ưu tiên | Ghi chú |
| :--- | :---: | :--- |
| Biến môi trường hệ thống / Docker / CI-CD | **1 (cao nhất)** | `DotEnvLoader` không bao giờ ghi đè |
| `.env` file | 2 | Chỉ điền biến còn trống; chỉ trong Development/Testing; Production không nạp |
| `IConfiguration` (`appsettings.json`, user-secrets) | 3 | Riêng connection string: env `ADAPTIVE_DASHBOARD_DB_CONNECTION` vẫn thắng `ConnectionStrings:DefaultConnection` |
| Giá trị mặc định hard-code | **Không tồn tại** | Đã loại bỏ (JWT từ Phase 4.1, DB từ Batch này) |

---

## 6. KẾT QUẢ UNIT TESTS

**`Phase42Sec13DatabaseConfigTests` — 9/9 PASS** (90 ms, không kết nối DB):

| Test | Trường hợp bắt buộc | Kết quả |
| :--- | :--- | :---: |
| `Resolver_MissingConnectionString_FailsFast_WithNoFallbackToLiveDatabase` | (1) thiếu CS fail-fast; (8) không fallback live DB | **PASS** |
| `Resolver_ValidConnectionString_FromEnvVar_ResolvesSuccessfully` | (2) CS hợp lệ khởi tạo thành công | **PASS** |
| `Resolver_ValidConnectionString_FromConfiguration_ResolvesSuccessfully` | (2) qua `ConnectionStrings:DefaultConnection` | **PASS** |
| `Resolver_Production_RequiresPassword_ButAcceptsConfiguredPassword` | Phân biệt Production/Development | **PASS** |
| `DotEnvLoader_ExistingEnvVar_IsNotOverridden` | (3) env đã tồn tại không bị `.env` ghi đè | **PASS** |
| `DotEnvLoader_MissingEnvVar_ReceivesValueFromDotEnv_InDevelopment` | (4) env chưa tồn tại nhận giá trị từ `.env` ở Development | **PASS** |
| `DotEnvLoader_Production_DoesNotLoadDotEnv` | (5) Production không tự nạp `.env` | **PASS** |
| `Resolver_ErrorMessages_NeverContainSecretValues` | (6) không secret trong exception (host/user/db/password sentinel đều không lọt vào message) | **PASS** |
| `IsolatedTestDatabaseGuard_StillRejectsLiveDatabase_AndAllowsIsolatedDatabase` | (7) test env vẫn dùng isolated DB | **PASS** |

---

## 7. KẾT QUẢ INTEGRATION TESTS (isolated database)

- Môi trường: PostgreSQL test cô lập `adaptive_dashboard_test_isolated` @ `127.0.0.1:5443` (container `adaptive-dashboard-postgres-test`); live DB `adaptive_dashboard_db` **không bị chạm**.
- **80/80 PASS — 0 FAIL — 0 SKIPPED** (43 s): 71 test của bộ chọn lọc Phase 4.1 + 9 test SEC-13 mới. Không có regression nào từ việc sửa `Program.cs`/compose.

---

## 8. BACKEND BUILD

`dotnet build backend/AdaptiveDashboard.sln` → **0 Error(s)**, 19 Warning(s) (cảnh báo nullable tồn tại từ trước, không liên quan Batch).

---

## 9. GIT STATUS TRƯỚC VÀ SAU

**Trước Batch SEC-13** (kết thúc Batch SEC-15): `M .gitignore`, `M README.md`; untracked: `backend/`, `docs/`, `docker-compose.yml`, `frontend/`, `.env.example`, `ai-service/`, `data/`, `results/`, `scripts/`, `requirements.txt`, các audit report gốc repo.

**Sau Batch SEC-13:** cấu trúc `git status --short` **giống hệt** trước Batch (không phát sinh mục mới ngoài phạm vi — các file sửa nằm trong các thư mục untracked sẵn có; `git diff --stat` chỉ hiển thị `.gitignore` + `README.md` là 2 file tracked đã sửa từ trước). Không `git add`, không commit, không push.

Các file thực tế đã sửa trong Batch (đã liệt kê mục 2) đều nằm trong: `backend/AdaptiveDashboard.Backend/` (2 file mới + Program.cs), `backend/AdaptiveDashboard.Tests/` (1 file mới), `docker-compose.yml`, `docs/research/phase-4.2-security-remediation/` (báo cáo này).

**Kiểm tra an toàn bổ sung:**
- SHA-256 2 file SQL backup **không đổi** (`03b2a4bb…`, `c231a4d6…`) — không xóa/di chuyển/sửa.
- `docker compose config -q` → **VALID (rc=0)** với `.env` hiện có; `POSTGRES_PASSWORD=` (rỗng) → **error interpolation rc=15** (fail-fast, không in giá trị).
- `.env` và `.env.example` không bị đụng tới.

---

## 10. CÁC VẤN ĐỀ CÒN TỒN TẠI

1. **ROT-01 chưa thực hiện:** mật khẩu PostgreSQL hiện tại của `.env` vẫn là giá trị placeholder (đã biết từ audit) và `JWT_SECRET` vẫn là khóa cũ đã lộ — resolver/loader mới chỉ **chặn** hành vi nguy hiểm (fallback, ghi đè, thiếu cấu hình), còn việc **xoay giá trị thật** thuộc Batch ROT-01 (đổi `JWT_SECRET`, `POSTGRES_PASSWORD` đồng bộ volume, mật khẩu Admin, TLS).
2. **`.env.example` vẫn giữ `POSTGRES_PASSWORD=ChangeMe_DevOnly_2026!`** làm mẫu — không sửa trong Batch này (theo giới hạn "không chỉnh sửa .env"; `.env.example` sẽ được cân nhắc ở ROT-01 kèm hướng dẫn tạo mật khẩu riêng).
3. **P1-04 / P1-05** (HTTPS/ForwardedHeaders, Rate Limiting) — các Batch tiếp theo, không thực hiện ở đây.
4. Chạy app trực tiếp (không qua Docker) tại local: cần đặt `ADAPTIVE_DASHBOARD_DB_CONNECTION` (hoặc chạy `ASPNETCORE_ENVIRONMENT=Development` với `.env`) — hành vi fail-fast mới là có chủ đích.

---

## 11. KẾT LUẬN

| Tiêu chí nghiệm thu | Trạng thái |
| :--- | :---: |
| Fallback connection string chứa mật khẩu hard-code bị loại bỏ; fail-fast khi thiếu cấu hình | **PASS** |
| `LoadDotEnvFiles` không ghi đè env hệ thống; Production không tự nạp `.env` | **PASS** |
| `POSTGRES_PASSWORD` bắt buộc fail-fast trong compose; nhất quán DB↔Backend | **PASS** |
| 8/8 trường hợp test bắt buộc được phủ bởi unit tests | **PASS** |
| Backend build 0 lỗi; 80/80 tests PASS (9 mới + 71 cũ) trên isolated DB | **PASS** |
| Không fallback live DB; test DB cô lập không bị ảnh hưởng; không secret trong log/exception | **PASS** |
| Không migration, không sửa live DB/.env/volume, không rotate (chờ ROT-01), không sửa Frontend/A3 | **PASS** |

**KẾT LUẬN: BATCH SEC-13 — PASS.**

*Dừng tại đây theo điều kiện kết thúc Batch — chờ kiểm tra và phê duyệt trước khi chuyển sang Batch P1-04 (HTTPS & Reverse Proxy).*
