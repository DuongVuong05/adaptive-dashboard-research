# PHASE 4.2 – BÁO CÁO KIỂM TOÁN ĐỘC LẬP & LẬP KẾ HOẠCH KHẮC PHỤC BẢO MẬT (READ-ONLY)

**Dự án:** Adaptive Dashboard Research  
**Đề tài:** Nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng  
**Giai đoạn:** Phase 4.2 – Security Remediation Planning (READ-ONLY)  
**Ngày kiểm toán:** 2026-12-09 (UTC+7)  
**Cơ sở đối chiếu:** Báo cáo nghiệm thu Phase 4.1 (`docs/research/phase-4.1-security-data-integrity/PHASE-4.1-SECURITY-REMEDIATION-REPORT.md`), Phase 4.0 Security Audit (`docs/research/phase-4.0-audit/PHASE-4.0-SECURITY-AUDIT.md`) và kiểm tra độc lập trực tiếp trên mã nguồn, cấu hình Docker/Nginx, trạng thái Git và metadata môi trường hiện tại.  
**Chế độ tuân thủ:** **READ-ONLY tuyệt đối** — Không sửa source code, không xóa/di chuyển file SQL backup, không chỉnh sửa `.env`/secret, không in bất kỳ giá trị secret/password/PII/hash nào ra báo cáo, không chạy migration, không kết nối live DB `adaptive_dashboard_db`, không thao tác Git, không thay đổi Frontend, không ghi đè báo cáo Phase 4.1.

---

## 1. EXECUTIVE SUMMARY

Sau khi Phase 4.1 xử lý dứt điểm 7/7 lỗi P0 (JWT hard-code, Admin bootstrap mặc định, OTP/reset log, IDOR `/api/schedules`, cách ly DB test fail-closed, toàn vẹn tín hiệu sở thích A3, chuẩn hóa nhãn thuật toán) với kết quả **71/71 Backend tests PASS** và **0 lỗi build (Backend + Frontend)**, cuộc kiểm toán độc lập Phase 4.2 (READ-ONLY) đã xác minh trực tiếp **5 nhóm vấn đề bảo mật còn tồn đọng** trước khi triển khai Pilot/Main trên môi trường thật:

| # | Mã vấn đề | Mức độ rủi ro | Trạng thái hiện tại (xác minh thực tế) | Loại xử lý |
| :-: | :--- | :---: | :--- | :--- |
| 1 | **SEC-13** — DB connection string fallback trong `Program.cs` | **MEDIUM** *(nâng từ LOW)* | `Program.cs:58` vẫn fallback hard-code kèm `Password=ChangeMe_DevOnly_2026!`; `LoadDotEnvFiles()` (`Program.cs:43`) ghi đè biến môi trường đã truyền sẵn; `docker-compose.yml` chưa ép `:?` cho `POSTGRES_PASSWORD`. | Code + Compose + Test |
| 2 | **P1-04 (B-04 / SEC-07)** — HTTPS chưa được xử lý đầy đủ | **HIGH** | Pipeline thiếu `UseForwardedHeaders`, `UseHsts`, cơ chế ép HTTPS cấu hình được; `AuthController` đặt `Secure = Request.IsHttps` (sai về `false` sau TLS proxy); `frontend/nginx.conf:29` ghi đè `X-Forwarded-Proto` bằng `$scheme` (`http`); không có security headers. | Code + Nginx + Compose + Test + Vận hành |
| 3 | **P1-05 (B-05 / SEC-08)** — Rate limiting chưa triển khai đầy đủ | **HIGH** | **0** cấu hình `AddRateLimiter`/`UseRateLimiter` toàn repo; cả 9 endpoint `[AllowAnonymous]` của `AuthController` đều thiếu giới hạn tần suất theo IP; `forgot-password` và `resend-verification` (dù comment L673 ghi *"Có rate limit chống spam"*) không có bất kỳ giới hạn/cooldown nào → nguy cơ email-bomb SMTP & DoS khóa tài khoản. | Code + Test |
| 4 | **SEC-15 (NV-01)** — 2 file SQL backup còn trong source tree | **HIGH** *(rủi ro lộ dữ liệu trước commit)* | `backend/backup_adaptive_dashboard_db.sql` (164.8 KB) và `backend/backup_pre_cleanup.sql` (173.1 KB) hiện untracked trong Git, **chứa tổng cộng 10 PBKDF2 password hashes (`AQAAAA...`), email, họ tên, dữ liệu sinh viên và `ExperimentSubjectMappings` (phá ẩn danh `ParticipantCode ↔ UserId`)**; `.gitignore` **chưa chặn** `backend/backup_*.sql`. | Vận hành + `.gitignore` |
| 5 | **ROT-01 (SEC-04 / SEC-05 / SEC-16)** — Secret & mật khẩu môi trường thật chưa xác minh đã rotate | **CRITICAL** *(chặn triển khai)* | Kiểm tra an toàn metadata `.env` (không in giá trị): `JWT_SECRET` **vẫn trùng khóa cũ đã bị thu hồi** (`CompromisedJwt=True` → backend fail-fast đúng thiết kế Phase 4.1); `POSTGRES_PASSWORD` **vẫn trùng giá trị mặc định `ChangeMe_DevOnly_2026!`**; `ADMIN_PASSWORD` khác giá trị cũ nhưng **chưa xác minh hash trong live DB** (vì `AdminBootstrapService` là no-op khi admin đã tồn tại); `FRONTEND_BASE_URL` vẫn dùng `http://`. | Vận hành bắt buộc + Guard code nhỏ |

### Kết luận điều hành
- **Không được phép triển khai Pilot/Main trước khi hoàn tất cả 5 hạng mục.**
- **Hai phát hiện kiến trúc sống còn** cần kiểm soát chặt khi triển khai để không làm hỏng hệ thống hiện có:
  1. **Quan hệ phụ thuộc bắt buộc `P1-04 → P1-05`:** Trong Docker Compose, toàn bộ lưu lượng vào `backend:5000` đi qua `frontend` (Nginx) trên mạng nội bộ `10.88.0.0/24`. Nếu triển khai Rate Limiting (P1-05) theo `RemoteIpAddress` mà **chưa có `UseForwardedHeaders()` tin cậy subnet `10.88.0.0/24`** (P1-04), mọi người dùng sẽ bị gộp chung vào 1 bucket IP duy nhất của container Nginx.
  2. **Bẫy gãy healthcheck Docker khi bật HTTPS:** `docker-compose.yml` mặc định `ASPNETCORE_ENVIRONMENT=Production`, lắng nghe `http://+:5000`, và chạy healthcheck `curl -f http://localhost:5000/api/health`. Nếu bật `UseHttpsRedirection()` vô điều kiện theo `IsProduction()`, healthcheck sẽ nhận `307` → container `backend` báo `unhealthy` → `frontend` không thể khởi động. Do đó, cơ chế ép HTTPS **bắt buộc điều khiển qua cấu hình tường minh (`Security:EnforceHttps`)** và loại trừ nội bộ `/api/health`.
- **Tác động Frontend (React/TS):** **0 thay đổi bắt buộc trên source React/TS** nếu Backend trả `HTTP 429` kèm JSON `{ "message": "...", "retryAfterSeconds": ... }` (vì `frontend/src/api/client.ts:101-141` đã tự động parse `errorDetails?.message` cho mọi mã lỗi `!response.ok`) và dùng đường dẫn tương đối `VITE_API_BASE_URL=/api` trong bản build Docker.

---

## 2. BẢNG ĐÁNH GIÁ TỔNG HỢP TỪNG VẤN ĐỀ

| Mã | File / Class / Method chính | Nguyên nhân gốc | Mức rủi ro | Phạm vi ảnh hưởng (BE / FE / Docker / Deploy) | Phương án khắc phục tối thiểu | Nguy cơ phá vỡ chức năng hiện có |
| :--- | :--- | :--- | :---: | :--- | :--- | :--- |
| **SEC-13** | `Program.cs:54-59`, `Program.cs:15-50` (`LoadDotEnvFiles`), `docker-compose.yml:12,43,116`, `.env.example:10` | Giữ chuỗi kết nối dev mặc định kèm mật khẩu trong `Program.cs`; `LoadDotEnvFiles` ghi đè biến môi trường sẵn có; Compose không ép `POSTGRES_PASSWORD:?`. | **MEDIUM** | **BE:** `Program.cs` + tạo `DatabaseConnectionStringResolver`. **FE:** Không. **Docker:** `docker-compose.yml`, `.env.example`. **Deploy:** Bắt buộc cấu hình env khi `dotnet run`/`dotnet ef`/Compose. | Xóa fallback hard-code; tách `DatabaseConnectionStringResolver` fail-fast khi thiếu/lỗi cú pháp/trùng mật khẩu mặc định lộ (`ChangeMe_DevOnly_2026!`); sửa `LoadDotEnvFiles` không ghi đè env đã set; thêm `:?` vào `docker-compose.yml`. | **Cao nếu thiếu phối hợp:** `dotnet run` cục bộ hoặc Docker Compose với `.env` cũ sẽ fail-fast ngay lập tức cho đến khi rotate `POSTGRES_PASSWORD` hoặc đặt `ADAPTIVE_DASHBOARD_DB_CONNECTION`. |
| **P1-04** | `Program.cs:99,205-214,223-239`, `AuthController.cs:790-796,953-964` (`Logout`, `AppendAccessTokenCookie`), `AdminAccountController.cs:308,692`, `frontend/nginx.conf:1-40`, `docker-compose.yml:41-42,60-64` | Thiết kế ban đầu cho HTTP local; thiếu `ForwardedHeaders`, thiếu `HSTS`/ép HTTPS có cấu hình, `nginx.conf:29` ghi đè `X-Forwarded-Proto`, thiếu security headers. | **HIGH** | **BE:** `Program.cs`, `AuthController.cs`. **FE:** Chỉ `frontend/nginx.conf` (0 sửa React/TS). **Docker/Deploy:** `docker-compose.yml`, reverse proxy TLS ngoài (Caddy/Nginx/LB), `FRONTEND_BASE_URL=https://...`. | Thêm `UseForwardedHeaders` (chỉ tin cậy loopback + `10.88.0.0/24` / danh sách proxy cấu hình) đặt đầu pipeline; thêm `UseHsts` + ép HTTPS theo cờ `Security:EnforceHttps` (trừ `/api/health`); cập nhật `Secure = Request.IsHttps \|\| enforceHttps`; sửa `nginx.conf` bảo toàn `X-Forwarded-Proto` + thêm security headers; hỗ trợ `CORS_ALLOWED_ORIGINS`. | **Rất cao nếu cấu hình sai:** Bật `UseHttpsRedirection` vô điều kiện ở `Production` sẽ làm gãy healthcheck `http://localhost:5000/api/health` và gãy Docker Compose chạy HTTP local; đặt `Secure=true` trên LAN IP HTTP sẽ khiến trình duyệt loại bỏ cookie phiên. |
| **P1-05** | `Program.cs:203-239`, `AuthController.cs:60-770` (9 endpoint `[AllowAnonymous]` + `SwitchRole`), `appsettings.json`, `frontend/src/api/client.ts:101-142` | Chưa cấu hình `AddRateLimiter`/`UseRateLimiter` của ASP.NET Core 10; thiếu cooldown ở `ForgotPassword` & `ResendVerification`. | **HIGH** | **BE:** `Program.cs`, `AuthController.cs`, `appsettings.json`, tạo `RateLimitingExtensions.cs`. **FE:** 0 sửa code (nhờ `client.ts` đọc JSON `message` khi 429). **Docker/Deploy:** Phụ thuộc P1-04 `ForwardedHeaders` để lấy đúng IP client qua Nginx. | Dùng `Microsoft.AspNetCore.RateLimiting` có sẵn trong .NET 10 (0 NuGet mới): chính sách riêng cho `auth-login`, `auth-email-trigger`, `auth-token-verify`, `auth-authenticated`; đặt `RejectionStatusCode = 429` + trả JSON `{ message, retryAfterSeconds }` + header `Retry-After`; `[DisableRateLimiting]` cho `/api/health`; giữ nguyên không siết `/api/interactions/*`; bổ sung cooldown 60s cho `forgot-password`/`resend-verification`. | **Trung bình–Cao trong phòng máy thực nghiệm:** Nếu thiếu `ForwardedHeaders` hoặc đặt ngưỡng `/login` quá thấp cho IP NAT dùng chung của phòng máy (24–36 sinh viên), người tham gia thật sẽ bị chặn 429; nếu đặt global limiter quá thấp sẽ làm rớt silent telemetry `/api/interactions/events` (`interactionService.ts:14-16`). |
| **SEC-15** | `backend/backup_adaptive_dashboard_db.sql` (164.8 KB), `backend/backup_pre_cleanup.sql` (173.1 KB), `.gitignore`, `.dockerignore:28` | Dump PostgreSQL tạm (2026-11-24) còn nằm trong cây nguồn; `.gitignore` không chặn `backend/backup_*.sql`. | **HIGH** *(trước commit)* | **BE / FE / Docker / Test:** 0 ảnh hưởng (không có tham chiếu nào; `schema.sql` phải giữ nguyên). **Git / Repo:** Rủi ro lộ 10 password hash + PII + mapping ẩn danh nếu chạy `git add .`. | Người vận hành di chuyển 2 file ra kho sao lưu mã hóa ngoài repo (hoặc xóa nếu không còn cần); thêm `backend/backup_*.sql`, `*.sql.bak`, `*.dump` vào `.gitignore` (giữ nguyên `backend/schema.sql` và `Data/SqlMigrations/*.sql`). | **Rất thấp:** Chỉ cần đảm bảo **không** xóa nhầm `backend/schema.sql` (đang được mount tại `docker-compose.yml:18`). |
| **ROT-01** | `.env` (untracked), `JwtSigningKeyResolver.cs:25-57`, `AdminBootstrapService.cs:21-24,69-81`, `AuthController.cs:582-669`, `Program.cs:15-50`, `docker-compose.yml:12,43,45,52` | Phase 4.1 đã harden code nhưng chưa xoay khóa trên `.env` và live DB thật theo phạm vi an toàn. | **CRITICAL** | **BE:** Sửa `LoadDotEnvFiles` không ghi đè env đã set. **FE:** Không. **Docker / Live DB / Deploy:** Bắt buộc xoay `JWT_SECRET`, `POSTGRES_PASSWORD` (cả `ALTER USER` trong PostgreSQL lẫn `.env`), mật khẩu admin trong live DB (qua luồng reset), kiểm tra `SMTP_PASSWORD` & `FRONTEND_BASE_URL`. | Thực hiện Runbook xoay khóa có kiểm chứng cho người vận hành; xóa `ADMIN_PASSWORD` khỏi `.env` sau khi admin đã tồn tại; xác nhận backend khởi động thành công không báo lỗi fail-fast và đăng nhập admin + 2FA OTP hoạt động với mật khẩu mới. | **Cao (dự kiến có chủ đích):** Xoay `JWT_SECRET` buộc tất cả phiên đăng nhập cũ đăng nhập lại; đổi `POSTGRES_PASSWORD` chỉ trong `.env` mà quên `ALTER USER` trong volume `adaptive_dashboard_postgres_data` sẽ khiến backend không kết nối được DB. |

---

## 3. EVIDENCE TỪ SOURCE CODE & PHÂN TÍCH CHI TIẾT TỪNG VẤN ĐỀ

### 3.1. SEC-13 — Database Connection String Fallback trong `Program.cs`

#### 1) File, class, method liên quan
- `backend/AdaptiveDashboard.Backend/Program.cs:54-59` — Top-level startup statements khởi tạo `connectionString` cho `AddDbContext<ApplicationDbContext>`.
- `backend/AdaptiveDashboard.Backend/Program.cs:15-50` — Hàm cục bộ `LoadDotEnvFiles()` nạp file `.env`.
- `backend/AdaptiveDashboard.Backend/appsettings.json:10-12` — `"ConnectionStrings": { "DefaultConnection": "" }`.
- `docker-compose.yml:12,43,116` — Cấu hình `POSTGRES_PASSWORD` cho `db`, `backend` (`ConnectionStrings__DefaultConnection`), và `ai-service` (`PGPASSWORD`).
- `.env.example:8-11` — Mẫu cấu hình PostgreSQL vẫn ghi `POSTGRES_PASSWORD=ChangeMe_DevOnly_2026!`.
- `backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs` — Đã xác minh **không có** `OnConfiguring` fallback và **không có** `IDesignTimeDbContextFactory` hard-code.
- `ai-service/evaluation/database.py:37-78` (`DatabaseConfig.from_environment`) — Đã xác minh **không hard-code mật khẩu** (`password` mặc định `""`) và nạp `.env` với `override=False` (L46, L51).

#### 2) Evidence từ source code
`backend/AdaptiveDashboard.Backend/Program.cs:54-59`:
```csharp
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    connectionString = Environment.GetEnvironmentVariable("ADAPTIVE_DASHBOARD_DB_CONNECTION")
        ?? "Host=localhost;Port=5432;Database=adaptive_dashboard_db;Username=adaptive_user;Password=ChangeMe_DevOnly_2026!";
}
```
`backend/AdaptiveDashboard.Backend/Program.cs:41-44` *(phát hiện phụ quan trọng)*:
```csharp
if (!string.IsNullOrEmpty(key))
{
    Environment.SetEnvironmentVariable(key, val);
}
```
`docker-compose.yml:12,43`:
```yaml
POSTGRES_PASSWORD: ${POSTGRES_PASSWORD}
...
ConnectionStrings__DefaultConnection: Host=db;Port=5432;Database=${POSTGRES_DB:-adaptive_dashboard_db};Username=${POSTGRES_USER:-adaptive_user};Password=${POSTGRES_PASSWORD}
```

#### 3) Nguyên nhân và mức độ rủi ro
- **Nguyên nhân:** Chuỗi fallback phục vụ phát triển ban đầu chưa được loại bỏ khi chuyển sang mô hình secret ngoài repo ở Phase 4.1. Đồng thời `LoadDotEnvFiles()` ghi đè vô điều kiện lên `Environment` của tiến trình, khiến biến môi trường truyền từ shell/CI bị giá trị cũ trong `.env` chép đè.
- **Mức độ rủi ro:** **MEDIUM** (nâng từ LOW ở Phase 4.0) vì:
  1. Giá trị `ChangeMe_DevOnly_2026!` trong `Program.cs:58` hiện **trùng khớp** với `POSTGRES_PASSWORD` trong `.env` cục bộ (`Placeholder=True`, độ dài 22 ký tự — xác minh qua metadata an toàn).
  2. Trên máy host hiện tại, cổng `5432` đang thuộc một container PostgreSQL của dự án khác (`DOCKER-NETWORK-REMEDIATION-REPORT.md:30`), còn PostgreSQL của dự án này chạy ở cổng `5442` — fallback về `localhost:5432` dễ gây kết nối nhầm hoặc lỗi khó chẩn đoán.
  3. Không nhất quán với nguyên tắc fail-fast đã áp dụng cho JWT (`JwtSigningKeyResolver`) và Admin (`AdminBootstrapService`).

#### 4) Phạm vi ảnh hưởng
- **Backend:** Chỉ ảnh hưởng giai đoạn bootstrap tại `Program.cs` và khi chạy lệnh `dotnet ef` / `dotnet run` trực tiếp trên host.
- **Frontend:** Không ảnh hưởng.
- **Docker & triển khai:** `docker-compose.yml:43` đã tự lắp ghép `ConnectionStrings__DefaultConnection` từ env; chỉ cần siết `${POSTGRES_PASSWORD:?...}` để fail-fast khi thiếu.

#### 5) Phương án khắc phục tối thiểu
1. Tạo lớp tĩnh `backend/AdaptiveDashboard.Backend/Security/DatabaseConnectionStringResolver.cs` (tương đồng kiến trúc `JwtSigningKeyResolver`):
   - Thứ tự ưu tiên: `configuration.GetConnectionString("DefaultConnection")` → `Environment.GetEnvironmentVariable("ADAPTIVE_DASHBOARD_DB_CONNECTION")`.
   - Nếu rỗng/null → ném `InvalidOperationException` (fail-fast, hướng dẫn cấu hình, **tuyệt đối không in mật khẩu**).
   - Parse bằng `NpgsqlConnectionStringBuilder`: bắt buộc `Host`, `Database`, `Username`, `Password` khác rỗng.
   - Chặn danh sách mật khẩu mặc định đã lộ `CompromisedDbPasswords = ["ChangeMe_DevOnly_2026!"]` (bắt buộc chặn ở mọi môi trường hoặc tối thiểu khi `IsProduction()` — khuyến nghị **chặn ở mọi môi trường** nhất quán với `JwtSigningKeyResolver` và `AdminBootstrapService`, đồng thời ngoại lệ duy nhất không nằm trong resolver vì các integration test dùng `TestInfrastructureFixtureHelper` với DB cô lập riêng).
2. Thay thế `Program.cs:54-59` bằng `DatabaseConnectionStringResolver.ResolveConnectionString(builder.Configuration)`.
3. Sửa `Program.cs:41-44` (`LoadDotEnvFiles`): chỉ gọi `Environment.SetEnvironmentVariable(key, val)` khi `string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key))` (tương đương `override=False`).
4. Cập nhật `docker-compose.yml:12,43,116`: đổi `${POSTGRES_PASSWORD}` thành `${POSTGRES_PASSWORD:?POSTGRES_PASSWORD must be set (no default password).}`.
5. Cập nhật `.env.example:10`: đổi `ChangeMe_DevOnly_2026!` thành `REPLACE_WITH_STRONG_POSTGRES_PASSWORD`.

#### 6) Các test cần bổ sung/cập nhật
- Unit tests trong `Phase42SecurityRemediationTests.cs` (không cần kết nối DB):
  - Từ chối khi cả `DefaultConnection` và `ADAPTIVE_DASHBOARD_DB_CONNECTION` đều rỗng.
  - Từ chối chuỗi sai cú pháp hoặc thiếu `Host`/`Database`/`Username`/`Password`.
  - Từ chối khi `Password=ChangeMe_DevOnly_2026!` (thông báo lỗi **không** lộ chuỗi mật khẩu).
  - Chấp nhận chuỗi hợp lệ có mật khẩu mạnh (ưu tiên `ConnectionStrings:DefaultConnection` trước `ADAPTIVE_DASHBOARD_DB_CONNECTION`).

#### 7) Nguy cơ phá vỡ chức năng hiện có
- **Docker Compose với `.env` chưa xoay mật khẩu:** Sẽ fail-fast ngay khi khởi động cho đến khi người vận hành xoay `POSTGRES_PASSWORD` (cả trong PostgreSQL volume lẫn `.env`).
- **Chạy `dotnet run` hoặc `dotnet ef` trực tiếp trên host:** Cần đặt `ADAPTIVE_DASHBOARD_DB_CONNECTION` hoặc `ConnectionStrings__DefaultConnection` (vì `.env` chỉ định nghĩa `POSTGRES_*`, không định nghĩa `ConnectionStrings__DefaultConnection`).
- **71 tests hiện có:** Không bị ảnh hưởng vì toàn bộ integration tests khởi tạo `WebApplication` riêng qua `TestInfrastructureFixtureHelper.ResolveIsolatedTestConnectionStringOrThrow()`.

---

### 3.2. P1-04 (B-04 / SEC-07) — HTTPS chưa được xử lý đầy đủ

#### 1) File, class, method liên quan
- `backend/AdaptiveDashboard.Backend/Program.cs:99` (`AddJwtBearer`: `options.RequireHttpsMetadata = builder.Environment.IsProduction();`).
- `backend/AdaptiveDashboard.Backend/Program.cs:205-214` (`AddCors` — hard-code 3 origin `http://localhost:*`).
- `backend/AdaptiveDashboard.Backend/Program.cs:223-239` (middleware pipeline — thiếu `UseForwardedHeaders`, `UseHsts`, cơ chế ép HTTPS).
- `backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs:790-796` (`Logout` — xóa cookie với `Secure = Request.IsHttps`) và `953-964` (`AppendAccessTokenCookie` — ghi cookie `adaptive_access_token` với `Secure = Request.IsHttps`).
- `backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs:615-619, 737-741` & `AdminAccountController.cs:308-312, 692-696` (sinh link email reset/invitation từ `FRONTEND_BASE_URL`, mặc định `http://localhost:3005`).
- `frontend/nginx.conf:1-40` (nghe thuần HTTP port `3000`, dòng `29`: `proxy_set_header X-Forwarded-Proto $scheme;`, thiếu security headers).
- `docker-compose.yml:41-42,60-64,88-90` (`ASPNETCORE_URLS: http://+:5000`, `ASPNETCORE_ENVIRONMENT: Production`, `BACKEND_PORT: 5005:5000`, healthcheck `curl -f http://localhost:5000/api/health`).

#### 2) Evidence từ source code
`backend/AdaptiveDashboard.Backend/Program.cs:223-239`:
```csharp
var app = builder.Build();

app.UseCors("AdaptiveCorsPolicy");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Ok(new ...)).AllowAnonymous();

app.MapControllers();
```
`backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs:953-964`:
```csharp
private void AppendAccessTokenCookie(string tokenString, DateTime expiresAt)
{
    Response.Cookies.Append(AuthClaimsExtensions.AccessTokenCookieName, tokenString, new CookieOptions
    {
        HttpOnly = true,
        Secure = Request.IsHttps,
        SameSite = SameSiteMode.Lax,
        Expires = new DateTimeOffset(expiresAt, TimeSpan.Zero),
        IsEssential = true,
        Path = "/"
    });
}
```
`frontend/nginx.conf:20-33`:
```nginx
    location /api/ {
        proxy_pass http://backend:5000/api/;
        ...
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
```
`docker-compose.yml:41-42,61-65`:
```yaml
      ASPNETCORE_URLS: http://+:5000
      ASPNETCORE_ENVIRONMENT: ${ASPNETCORE_ENVIRONMENT:-Production}
...
    ports:
      - "${BACKEND_PORT:-5005}:5000"
    healthcheck:
      test: ["CMD-SHELL", "curl -f http://localhost:5000/api/health || exit 1"]
```

#### 3) Nguyên nhân và mức độ rủi ro
- **Nguyên nhân:**
  1. `RequireHttpsMetadata` ở `Program.cs:99` **không có tác dụng ép HTTPS cho API** vì ứng dụng dùng khóa đối xứng HS256 (`IssuerSigningKey`), không tải metadata OIDC từ `Authority`.
  2. Không có `UseForwardedHeaders()`: khi triển khai sau TLS Reverse Proxy (Nginx/Caddy/Cloudflare/LB trường học) chuyển tiếp qua HTTP nội bộ vào `backend:5000`, ASP.NET Core luôn thấy `Request.Scheme == "http"` và `Request.IsHttps == false` → cookie `adaptive_access_token` **mất cờ `Secure`**; đồng thời `RemoteIpAddress` luôn là IP của container Nginx (`10.88.0.x`), làm sai lệch rate limiting P1-05.
  3. `frontend/nginx.conf:29` đặt `proxy_set_header X-Forwarded-Proto $scheme;` — nếu có TLS proxy bên ngoài gửi `X-Forwarded-Proto: https` tới container Nginx cổng 3000, Nginx sẽ **ghi đè ngược lại thành `http`**!
  4. Không có `Strict-Transport-Security` (HSTS), không có chính sách chặn/chuyển hướng yêu cầu HTTP thuần khi ở chế độ TLS, và không có security headers cơ bản (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`).
- **Mức độ rủi ro:** **HIGH** — Lộ mật khẩu đăng nhập, OTP, JWT (cả trong JSON body lẫn cookie `adaptive_access_token`), và dữ liệu học vụ/thực nghiệm nếu người tham gia Pilot/Main truy cập qua mạng Wi-Fi trường học không mã hóa TLS.

#### 4) Phạm vi ảnh hưởng
- **Backend:** `Program.cs` (ForwardedHeaders, HSTS, HTTPS enforcement theo cấu hình, CORS mở rộng theo cấu hình), `AuthController.cs` (đồng bộ cờ `Secure` khi `EnforceHttps=true`).
- **Frontend:** Chỉ sửa `frontend/nginx.conf` (bảo toàn `X-Forwarded-Proto`, thêm security headers). **Không cần sửa bất kỳ file React/TypeScript nào** vì `frontend/Dockerfile:15` build với `ARG VITE_API_BASE_URL=/api` (tương đối, tự theo `https://` của trang chủ).
- **Docker & triển khai:** Cập nhật `docker-compose.yml` (thêm biến cấu hình `SECURITY_ENFORCE_HTTPS`, `SECURITY_TRUSTED_PROXIES`/`SECURITY_TRUSTED_NETWORKS=10.88.0.0/24`); khuyến nghị không publish trực tiếp port `5005` ra `0.0.0.0` ở Production (bind `127.0.0.1:5005:5000` hoặc bỏ publish ngoài vì Frontend Nginx đã proxy `/api/` qua mạng nội bộ); bố trí TLS termination ở lớp biên (Caddy/Nginx TLS với chứng chỉ thật hoặc chứng chỉ nội bộ tin cậy cho Pilot).

#### 5) Phương án khắc phục tối thiểu
1. **Tạo cấu hình tập trung `SecurityTransportOptions`** (đọc từ `Security:*` hoặc env):
   - `EnforceHttps` (`bool`, env `SECURITY_ENFORCE_HTTPS`, mặc định `false` để không làm gãy Docker HTTP cục bộ; **bắt buộc `true`** trên Staging/Pilot/Production có TLS).
   - `EnableHsts` (`bool`, mặc định theo `EnforceHttps`), `HstsMaxAgeDays` (mặc định `365`).
   - `TrustedNetworks` (mặc định `10.88.0.0/24` trong Docker Compose, cộng sẵn loopback của ASP.NET Core; **tuyệt đối không xóa sạch `KnownNetworks`/`KnownProxies` để tin cậy mọi IP Internet**, tránh giả mạo `X-Forwarded-For` vượt P1-05 và giả mạo `X-Forwarded-Proto`).
   - `ForwardLimit` (mặc định `2` để hỗ trợ chuỗi `Outer TLS Proxy → Frontend Nginx → Backend`).
2. **Thứ tự middleware trong `Program.cs`:**
   - Gọi `app.UseForwardedHeaders()` **đầu tiên** (trước HSTS, HTTPS guard, CORS, RateLimiter, Auth).
   - Khi `EnforceHttps == true`:
     - Bật `app.UseHsts()` (gửi `Strict-Transport-Security` khi `Request.IsHttps == true`).
     - Thêm middleware kiểm tra HTTPS cho các route API **trừ `/api/health`** (để Docker healthcheck nội bộ `curl -f http://localhost:5000/api/health` luôn PASS): nếu `!ctx.Request.IsHttps` → từ chối với `400 Bad Request` / `426 Upgrade Required` (JSON tiếng Việt rõ ràng) hoặc `UseHttpsRedirection()` khi Kestrel có bind cổng HTTPS. *(Lý do ưu tiên từ chối rõ ràng cho API sau reverse proxy thay vì `UseHttpsRedirection` mù: Kestrel trong container chỉ mở `http://+:5000` không có `https_port`, nên `UseHttpsRedirection` không biết cổng đích hoặc phát cảnh báo `Failed to determine the https port for redirect`; việc redirect 301 HTTP→HTTPS cho trình duyệt phải nằm ở TLS Reverse Proxy biên cổng 80→443, còn Backend ở chế độ `EnforceHttps=true` từ chối mọi request không đến qua `X-Forwarded-Proto: https` trừ `/api/health`.)*
3. **Cookie `Secure` trong `AuthController.cs` (`AppendAccessTokenCookie` & `Logout`):**
   - Đặt `Secure = Request.IsHttps || enforceHttps` (từ `SecurityTransportOptions`), giữ nguyên `HttpOnly = true`, `SameSite = SameSiteMode.Lax`, `Path = "/"`. Nhờ `UseForwardedHeaders()`, sau TLS proxy `Request.IsHttps` tự động là `true`.
4. **Cập nhật `frontend/nginx.conf`:**
   - Bảo toàn `X-Forwarded-Proto` từ TLS proxy bên ngoài (nếu có):
     ```nginx
     set $forwarded_proto $http_x_forwarded_proto;
     if ($forwarded_proto = '') {
         set $forwarded_proto $scheme;
     }
     proxy_set_header X-Forwarded-Proto $forwarded_proto;
     ```
   - Thêm security headers tối thiểu: `X-Content-Type-Options "nosniff"`, `X-Frame-Options "SAMEORIGIN"`, `Referrer-Policy "strict-origin-when-cross-origin"`.
5. **CORS (`Program.cs:205-214`):**
   - Đọc thêm danh sách origin cho phép từ `CORS_ALLOWED_ORIGINS` (phân tách dấu phẩy) và `FRONTEND_BASE_URL` (nếu hợp lệ), giữ 3 origin `localhost` cho môi trường Development.

#### 6) Các test cần bổ sung/cập nhật
- Integration tests trong `Phase42SecurityRemediationTests.cs` (trên host test cấu hình middleware parity):
  - **ForwardedHeaders trusted proxy:** Gửi `X-Forwarded-Proto: https` + `X-Forwarded-For: 203.0.113.10` từ trusted loopback/network → `Request.IsHttps == true`, `Set-Cookie` của `/api/auth/login` có cờ `Secure` + `HttpOnly` + `SameSite=Lax`, và `RemoteIpAddress` phân giải đúng `203.0.113.10`.
  - **Untrusted proxy header spoofing:** Khi `KnownProxies`/`KnownNetworks` không chứa IP gửi → `X-Forwarded-Proto: https` giả mạo bị bỏ qua (`Request.IsHttps == false`).
  - **EnforceHttps = true:** Request HTTP thuần tới `/api/auth/login` bị chặn (không cho lọt qua); `/api/health` vẫn trả `200 OK`; request có `X-Forwarded-Proto: https` từ proxy tin cậy nhận `Strict-Transport-Security` (HSTS) và xử lý bình thường.
  - **EnforceHttps = false (local HTTP mode):** Request HTTP thuần vẫn hoạt động bình thường, không làm hỏng luồng dev cục bộ.

#### 7) Nguy cơ phá vỡ chức năng hiện có
- **Cao nhất (đã phòng ngừa bằng thiết kế ở trên):**
  1. Nếu bật `UseHttpsRedirection()` theo `IsProduction()` không có cờ `SECURITY_ENFORCE_HTTPS` và không loại trừ `/api/health` → **vỡ hoàn toàn Docker Compose cục bộ** (`adaptive_dashboard_backend` unhealthy, `frontend` không khởi động được).
  2. Nếu đặt `Secure = true` cứng khi chạy `http://192.168.x.x:3005` không TLS → trình duyệt chặn cookie `adaptive_access_token` (tuy frontend vẫn còn in-memory Bearer token cho đến khi F5, refresh trang sẽ mất phiên).
  3. Nếu quên cấu hình `FRONTEND_BASE_URL=https://<domain>` khi lên môi trường thật → email đặt lại mật khẩu / thư mời sẽ chứa link `http://localhost:3005/...`.

---

### 3.3. P1-05 (B-05 / SEC-08) — Rate Limiting chưa được triển khai đầy đủ

#### 1) File, class, method liên quan
- `backend/AdaptiveDashboard.Backend/Program.cs:203-239` — Chưa đăng ký `AddRateLimiter` và chưa gắn `UseRateLimiter`.
- `backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs` — **Toàn bộ 9 endpoint `[AllowAnonymous]`**:
  1. `POST /api/auth/login` (`Login`, L60–284) — chỉ có lockout 5 lần sai/15 phút ở DB (L117–121), không có rate limit theo IP.
  2. `POST /api/auth/verify-otp` (`VerifyOtp`, L290–392) — chỉ có 5 lần thử/challenge, không có rate limit theo IP.
  3. `POST /api/auth/resend-otp` (`ResendOtp`, L398–461) — có cooldown 60s & tối đa 3 lần/challenge, không có rate limit theo IP.
  4. `GET /api/auth/invitation-details` (`GetInvitationDetails`, L466–510) — không có rate limit.
  5. `POST /api/auth/accept-invitation` (`AcceptInvitation`, L515–576) — không có rate limit.
  6. `POST /api/auth/forgot-password` (`ForgotPassword`, L581–623) — **không có rate limit và không có cooldown gửi mail**.
  7. `POST /api/auth/reset-password` (`ResetPassword`, L628–669) — không có rate limit.
  8. `POST /api/auth/resend-verification` (`ResendVerification`, L675–760) — **không có rate limit và không có cooldown** (trái ngược hoàn toàn với chú thích L673: *"Có rate limit chống spam"*).
  9. `GET /api/auth/verify-email` (`VerifyEmailToken`, L765–770) — gọi lại `GetInvitationDetails`, không có rate limit.
- `backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs:846-909` (`SwitchRole`, `[Authorize]`) — tùy chọn áp giới hạn mức trung bình theo UserId.
- `frontend/src/api/client.ts:101-142` — Đã xác minh: khi `!response.ok`, tự động parse JSON `errorDetails?.message` và ném `ApiError(message, response.status, errorDetails)`.
- `frontend/src/api/services/interactionService.ts:10-40` — **Lưu ý quan trọng:** `logEvent` (`/interactions/events`) và `logBatch` (`/interactions/batch`) bắt ngoại lệ và chỉ `console.warn` rồi bỏ qua — nếu bị rate limit nhầm sẽ **mất dữ liệu hành vi thực nghiệm âm thầm**.

#### 2) Evidence từ source code
- Tìm kiếm `RateLimit|EnableRateLimiting|DisableRateLimiting` toàn bộ `backend/AdaptiveDashboard.Backend/` trả về **0 kết quả**.
- `backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs:671-677`:
```csharp
/// <summary>
/// Gửi lại liên kết xác thực/thư mời kích hoạt email cho thành viên chưa kích hoạt.
/// Có rate limit chống spam, vô hiệu hóa token cũ và sinh token mới ngẫu nhiên.
/// </summary>
[AllowAnonymous]
[HttpPost("resend-verification")]
public async Task<IActionResult> ResendVerification(...)
```
*(Thực tế trong thân hàm L678–760 không có bất kỳ kiểm tra thời gian chờ hay giới hạn tần suất nào.)*
- `backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs:581-623` (`ForgotPassword`): mỗi lần gọi tạo 1 bản ghi `PasswordResetToken` mới và gọi `_emailService.SendPasswordResetAsync(...)` ngay lập tức, không giới hạn.

#### 3) Nguyên nhân và mức độ rủi ro
- **Nguyên nhân:** Middleware `Microsoft.AspNetCore.RateLimiting` (tích hợp sẵn trong .NET 10, không cần cài thêm gói NuGet) chưa từng được tích hợp vào `Program.cs` và các action nhạy cảm của `AuthController`.
- **Mức độ rủi ro:** **HIGH**:
  - **Email-bomb / khóa tài khoản SMTP Gmail:** Kẻ tấn công gọi lặp `/api/auth/forgot-password` hoặc `/api/auth/resend-verification` làm cạn hạn mức gửi mail Gmail (500 mail/ngày) và làm gián đoạn hoàn toàn 2FA OTP cho Admin giữa phiên Pilot/Main.
  - **Credential stuffing & vũ khí hóa Lockout (DoS):** Kẻ tấn công thử 5 mật khẩu sai cho danh sách email sinh viên/giảng viên để khóa đồng loạt tài khoản trong 15 phút.
  - **Brute-force / dò token:** Gọi liên tục `/api/auth/verify-otp`, `/api/auth/invitation-details`, `/api/auth/reset-password`, `/api/auth/accept-invitation`.

#### 4) Phạm vi ảnh hưởng
- **Backend:** `Program.cs`, `appsettings.json`, `AuthController.cs`, thêm lớp helper `Security/RateLimitingExtensions.cs`.
- **Frontend:** **0 thay đổi code React/TypeScript** (chỉ cần Backend trả HTTP `429 Too Many Requests` kèm JSON `{ message, retryAfterSeconds }` và header `Retry-After` thì `client.ts:104,138` tự hiển thị thông báo tiếng Việt trên `LoginPage` và các modal Quên mật khẩu / Gửi lại xác thực).
- **Docker & triển khai:** **Phụ thuộc chặt vào P1-04 (`UseForwardedHeaders`)** để phân tách IP người dùng thực phía sau Nginx `10.88.0.0/24`. Ngoài ra cần tính đến **môi trường phòng máy đại học dùng chung 1 IP NAT** khi tổ chức thực nghiệm 24–36 người đồng thời.

#### 5) Phương án khắc phục tối thiểu
1. **Dùng `Microsoft.AspNetCore.RateLimiting` tích hợp sẵn của .NET 10** qua lớp tập trung `Security/RateLimitingExtensions.cs` (dễ tái sử dụng trong integration tests, cấu hình ngưỡng từ `appsettings.json` mục `RateLimiting` kèm giá trị mặc định an toàn):
   - Đặt `options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;` *(mặc định của ASP.NET Core là 503 — bắt buộc đổi sang 429!)*.
   - Cấu hình `options.OnRejected` ghi header `Retry-After` (giây) và trả JSON chuẩn khớp hợp đồng `client.ts`:
     ```json
     {
       "message": "Bạn đã gửi quá nhiều yêu cầu. Vui lòng thử lại sau ít phút.",
       "retryAfterSeconds": 60
     }
     ```
2. **Thiết kế 3 named policies rõ ràng + không gây nghẽn phòng máy NAT:**
   - **`auth-login`** (gắn cho `POST /api/auth/login`):
     - Sliding Window (hoặc Fixed Window) theo IP client (`RemoteIpAddress` đã qua `UseForwardedHeaders`): **30 yêu cầu / 1 phút / IP** (hoặc cấu hình được qua `RateLimiting:LoginPermitLimit`, `QueueLimit = 0`). Ngưỡng này đủ rộng cho 24–36 sinh viên cùng đăng nhập trong phòng máy dùng chung 1 IP NAT trong 1–2 phút, trong khi vẫn chặn script brute-force tốc độ cao; kết hợp cơ chế khóa 5 lần sai/15 phút theo tài khoản đang có.
   - **`auth-email-trigger`** (gắn cho `POST /api/auth/forgot-password`, `POST /api/auth/resend-verification`, `POST /api/auth/resend-otp`):
     - Fixed Window theo IP client: **5 yêu cầu / 5 phút / IP** (`QueueLimit = 0`).
     - **Bổ sung per-user cooldown 60 giây tại tầng ứng dụng** cho `ForgotPassword` (kiểm tra `PasswordResetTokens.CreatedAt` gần nhất của user trong 60s → vẫn trả `200 OK` generic chống enumeration nhưng **không gửi thêm email**!) và `ResendVerification` (kiểm tra `AccountInvitations.CreatedAt` gần nhất trong 60s → trả `429` hoặc thông báo chờ 60s). Khắc phục luôn sự mâu thuẫn với comment dòng 673!
   - **`auth-token-verify`** (gắn cho `POST /api/auth/verify-otp`, `POST /api/auth/reset-password`, `POST /api/auth/accept-invitation`, `GET /api/auth/invitation-details`, `GET /api/auth/verify-email`):
     - Fixed Window theo IP client: **15 yêu cầu / 5 phút / IP** (`QueueLimit = 0`).
3. **Bảo vệ luồng nghiệp vụ & vận hành không bị ảnh hưởng:**
   - Gắn `.DisableRateLimiting()` cho `GET /api/health` (`Program.cs:229`).
   - **Không áp dụng GlobalLimiter chặt** lên `/api/interactions/*`, `/api/dashboard/*`, `/api/recommendations/*`, `/api/experiments/*` để tuyệt đối không làm rớt sự kiện hành vi trong phiên thực nghiệm D0/D1/D2.
4. **Thứ tự middleware trong `Program.cs`:**
   - `UseForwardedHeaders()` → (HSTS / HTTPS guard) → `UseCors("AdaptiveCorsPolicy")` → `UseRateLimiter()` → `UseAuthentication()` → `UseAuthorization()` → `MapGet("/api/health").DisableRateLimiting()` → `MapControllers()`.
   - *(Đặt `UseCors` trước `UseRateLimiter` đảm bảo response 429 vẫn có CORS header ở chế độ dev; đặt `UseRateLimiter` trước `UseAuthentication` giúp chặn sớm request spam mà không gây tải truy vấn DB tại `OnTokenValidated`.)*

#### 6) Các test cần bổ sung/cập nhật
- Integration tests trong `Phase42SecurityRemediationTests.cs` (cấu hình ngưỡng thấp xác định qua `IConfiguration`, ví dụ `PermitLimit = 3`, để chạy nhanh và không tạo race condition):
  - Gửi vượt ngưỡng vào `POST /api/auth/login` → request thứ `N+1` trả `429 Too Many Requests`, có header `Retry-After` và JSON chứa `message` + `retryAfterSeconds`.
  - Gửi vượt ngưỡng vào `POST /api/auth/forgot-password` và `POST /api/auth/resend-verification` → trả `429`; đồng thời kiểm tra cooldown 60s không gửi email lần 2 khi gọi liên tiếp trong cửa sổ 60s.
  - Gửi vượt ngưỡng vào `POST /api/auth/verify-otp` và `GET /api/auth/invitation-details` → trả `429`.
  - Hai client có `X-Forwarded-For` khác nhau qua trusted proxy dùng **2 bucket độc lập** (IP A bị 429 không làm IP B bị chặn).
  - `GET /api/health` không bao giờ trả `429` dù gọi lặp nhiều lần.
  - `POST /api/interactions/events` không bị ảnh hưởng bởi các policy của Auth.

#### 7) Nguy cơ phá vỡ chức năng hiện có
- **Phòng máy dùng chung NAT:** Nếu đặt ngưỡng `auth-login` quá thấp (vd 5 req/phút/IP), 30 sinh viên đăng nhập đồng loạt đầu buổi thực nghiệm sẽ dính `429`. Khắc phục bằng ngưỡng mặc định hợp lý (`30 req/phút/IP`) và cho phép điều chỉnh qua biến môi trường `RateLimiting__LoginPermitLimit` mà không cần sửa code.
- **Tích hợp test suite cũ:** Vì tất cả các lớp test tích hợp hiện có tự dựng `WebApplication` riêng (không gọi `Program.cs`), 71 tests hiện có không bị phá vỡ; các test mới sẽ gắn `AddAdaptiveRateLimiting(...)` có kiểm soát.

---

### 3.4. SEC-15 (NV-01) — Hai file SQL backup còn trong source tree

#### 1) File, metadata và bằng chứng kiểm tra an toàn (không in PII/hash)
Hai file dump PostgreSQL 16.15 nằm trực tiếp tại thư mục `backend/`:

| File | Kích thước | Số dòng | Trạng thái Git | Bảng chứa dữ liệu nhạy cảm đã xác minh (chỉ thống kê số dòng) |
| :--- | :---: | :---: | :---: | :--- |
| `backend/backup_adaptive_dashboard_db.sql` | 164,794 bytes | 2,003 | Untracked (`?? backend/`) | `AspNetUsers`: **4 dòng (4 hash mật khẩu Identity `AQAAAA...`, email, họ tên, `SecurityStamp`)**; `ExperimentSubjectMappings`: **1 dòng** *(liên kết trực tiếp `ParticipantCode ↔ UserId`)*; `ExperimentSessions`: 1; `DashboardLayouts`: 1; `Widgets`: 15. |
| `backend/backup_pre_cleanup.sql` | 173,144 bytes | 2,028 | Untracked (`?? backend/`) | `AspNetUsers`: **6 dòng (6 hash mật khẩu Identity `AQAAAA...`, email, họ tên, `SecurityStamp`)**; `Students`: **2 dòng**; `Enrollments`: 2; `Grades`: 1; `ExperimentSubjectMappings`: **2 dòng**; `ExperimentResults`: 3; `UserInteractions`: 8; `Recommendations`: 2. |

- **Xác minh Git history:** Commit duy nhất hiện tại (`f3005bd`) chỉ chứa `.gitignore` và `README.md`. Hai file SQL backup **chưa đi vào lịch sử Git** — đây là thời điểm vàng để dọn sạch trước khi commit!
- **Xác minh lỗ hổng `.gitignore`:** `.gitignore` hiện tại (33 dòng) **không có quy tắc bỏ qua** `backend/backup_*.sql` hoặc `*.dump`/`*.bak`. (Chỉ `.dockerignore:28` có `backend/*.sql`.)
- **Xác minh tham chiếu mã nguồn:** Tìm kiếm toàn bộ `backend/`, `frontend/`, `ai-service/`, `scripts/`, `docker-compose.yml` cho thấy **0 tham chiếu** tới hai file backup này. Chỉ duy nhất `backend/schema.sql` được mount trong `docker-compose.yml:18`.

#### 2) Nguyên nhân và mức độ rủi ro
- **Nguyên nhân:** File `pg_dump` thủ công sinh ra trong đợt phát triển/dọn dẹp ngày 2026-11-24 được lưu thẳng vào `backend/` và bị bỏ quên; thiếu luật chặn trong `.gitignore`.
- **Mức độ rủi ro:** **HIGH (rủi ro rò rỉ dữ liệu & đạo đức nghiên cứu trước khi commit/nộp mã nguồn)**:
  - Lộ 10 bản ghi `PasswordHash` (PBKDF2-HMAC-SHA256/SHA512) có thể bị tấn công dò mật khẩu ngoại tuyến.
  - Lộ dữ liệu cá nhân (email, họ tên, thông tin sinh viên, điểm số) và bảng ánh xạ `ExperimentSubjectMappings` làm phá vỡ tính ẩn danh của đối tượng tham gia nghiên cứu.

#### 3) Phạm vi ảnh hưởng
- **Backend / Frontend / Docker / Tests:** **Không có bất kỳ ảnh hưởng runtime/build/test nào**, miễn là giữ nguyên `backend/schema.sql` và thư mục `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/`.
- **Git & lưu trữ:** Giảm ~338 KB rác trong repo và ngăn chặn hoàn toàn rò rỉ dữ liệu vào lịch sử Git.

#### 4) Phương án khắc phục tối thiểu
1. **Thao tác người vận hành (sau khi duyệt):**
   - Kiểm tra xem 2 snapshot ngày 2026-11-24 còn giá trị đối chiếu lịch sử hay không.
   - Nếu cần giữ: **di chuyển** sang thư mục lưu trữ riêng ngoài repository (được mã hóa/phân quyền, không đồng bộ Git).
   - Nếu không cần: **xóa vĩnh viễn** khỏi `backend/`.
   - **Tuyệt đối không động vào `backend/schema.sql`.**
2. **Gia cố `.gitignore`:** Bổ sung nhóm quy tắc chặn file dump/backup database:
   ```gitignore
   # Database backups & dumps (keep schema.sql and SqlMigrations/*.sql tracked)
   backend/backup_*.sql
   *backup*.sql
   *.sql.bak
   *.dump
   backups/
   ```

#### 5) Test & xác minh
- Không cần unit test mới; xác minh bằng lệnh read-only sau khi xử lý:
  - Không còn file `backend/backup_*.sql` trong working tree.
  - `git status --ignored` xác nhận pattern `.gitignore` chặn file giả lập `backend/backup_test.sql` nhưng **vẫn giữ** `backend/schema.sql` và `Data/SqlMigrations/*.sql` được theo dõi.
  - `docker compose config` vẫn trỏ hợp lệ tới `./backend/schema.sql`.

#### 6) Nguy cơ phá vỡ chức năng hiện có
- **Rất thấp (gần như bằng 0)** nếu pattern `.gitignore` không viết quá rộng kiểu `*.sql` (viết `*.sql` sẽ vô tình ẩn luôn `backend/schema.sql` và toàn bộ 12 file trong `Data/SqlMigrations/`!).

---

### 3.5. ROT-01 (SEC-04 / SEC-05 / SEC-16) — Xác minh Xoay khóa JWT & Mật khẩu trên Môi trường Thật

#### 1) File, class, method và trạng thái hiện tại
- `.env` (gốc dự án — untracked, được `.gitignore:2` bỏ qua, **không nằm trong commit `f3005bd`**).
- `backend/AdaptiveDashboard.Backend/Security/JwtSigningKeyResolver.cs:25-57` (`CompromisedSigningKeys`, `ResolveSigningKey`).
- `backend/AdaptiveDashboard.Backend/Services/AdminBootstrapService.cs:21-24,69-81,166-187` (`CompromisedAdminPasswords`, `BootstrapInitialAdminAsync`, `ValidateAdminPasswordPolicy`).
- `backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs:581-669` (`ForgotPassword`, `ResetPassword`) — **đã xác minh toàn bộ controller không có endpoint `change-password`**, nên xoay mật khẩu tài khoản admin đã tồn tại đi qua luồng `forgot-password → reset-password` (hoặc quy trình quản trị có kiểm soát).
- `backend/AdaptiveDashboard.Backend/Program.cs:15-50` (`LoadDotEnvFiles` — ghi đè env hệ thống bằng `.env`).

#### 2) Evidence kiểm toán metadata `.env` (an toàn — 0 giá trị bí mật bị in)
Kết quả kiểm tra chỉ dựa trên thuộc tính cấu trúc của file `.env` hiện tại:

| Biến trong `.env` | Có giá trị? | Độ dài | Phát hiện kiểm toán | Kết luận |
| :--- | :---: | :---: | :--- | :---: |
| `JWT_SECRET` | Có | 70 | **`CompromisedJwt = True`** (trùng khớp chính xác khóa cũ đã lộ trước Phase 4.1) | **CHƯA ROTATE — FAIL** |
| `POSTGRES_PASSWORD` | Có | 22 | **`Placeholder = True`** (trùng khớp giá trị mặc định `ChangeMe_DevOnly_2026!`) | **CHƯA ROTATE — FAIL** |
| `ADMIN_PASSWORD` | Có | 11 | `CompromisedAdmin = False` (khác `AdminSecure_2026!@#`), **nhưng chưa xác minh hash trong live DB** | **CHƯA XÁC MINH TRÊN LIVE DB** |
| `SMTP_PASSWORD` | Có | 16 | Có cấu hình (khả năng là Gmail App Password thật) — cần giữ bí mật tuyệt đối, không in/commit | **CẦN BẢO VỆ / ĐÁNH GIÁ XOAY NẾU TỪNG LỘ** |
| `FRONTEND_BASE_URL` | Có | 21 | Bắt đầu bằng `http://` (không phải `https://`) | **CHƯA SẴN SÀNG TLS PILOT/PROD** |

#### 3) Nguyên nhân và mức độ rủi ro
- **Nguyên nhân:** Phase 4.1 chỉ sửa mã nguồn và không được phép sửa `.env` hay live DB `adaptive_dashboard_db`. Ngoài ra có **2 hiểu nhầm vận hành dễ mắc phải**:
  1. Sửa `POSTGRES_PASSWORD` trong `.env` **không tự động đổi mật khẩu user `adaptive_user`** bên trong PostgreSQL volume đã khởi tạo (`adaptive_dashboard_postgres_data`) — bắt buộc chạy `ALTER USER` song song.
  2. Sửa `ADMIN_PASSWORD` trong `.env` **không đổi mật khẩu admin đang tồn tại trong live DB** vì `AdminBootstrapService.cs:75-81` đã được thiết kế thành **NO-OP** khi tài khoản admin tồn tại (chống lỗi ghi đè B-02).
- **Mức độ rủi ro:** **CRITICAL (Deployment Blocker)**:
  - Backend **không thể khởi động** với `.env` hiện tại (đúng cơ chế fail-fast của `JwtSigningKeyResolver`).
  - Live DB trên cổng `5442` có nguy cơ vẫn dùng mật khẩu công khai `ChangeMe_DevOnly_2026!`.
  - Chưa có bằng chứng mật khẩu admin trong live DB đã khác mật khẩu cũ bị lộ.

#### 4) Phạm vi ảnh hưởng
- **Backend:** Chỉ sửa 1 điểm nhỏ (`LoadDotEnvFiles` không ghi đè env đã set — gộp trong Batch 1 cùng SEC-13).
- **Frontend:** Không ảnh hưởng (người dùng đang giữ JWT cũ sẽ tự nhận 401 và chuyển về màn hình đăng nhập khi xoay `JWT_SECRET`).
- **Docker & Live DB:** Cần khởi động lại `backend` (và `ai-service` nếu dùng), đồng bộ mật khẩu PostgreSQL bằng `ALTER USER`, đổi mật khẩu admin thực trong live DB, và xóa trống `ADMIN_PASSWORD` khỏi `.env` sau khi bootstrap hoàn tất.

#### 5) Phương án khắc phục tối thiểu & kiểm chứng
- Thực hiện đầy đủ **Runbook vận hành tại Mục 8** (không sửa `.env` tự động từ agent).
- Lưu ý phụ (từ Phase 4.0 SEC-09): `AuthController.ResetPassword` (`AuthController.cs:637`) hiện chỉ kiểm tra độ dài ≥ 8 ký tự, nên khi người vận hành đặt mật khẩu admin mới qua luồng reset, bắt buộc chọn mật khẩu mạnh ≥ 12 ký tự (chữ hoa, chữ thường, số, ký tự đặc biệt).

---

## 4. REMEDIATION PLAN THEO TỪNG BATCH

Thứ tự triển khai được thiết kế theo quan hệ phụ thuộc kỹ thuật (`SEC-13` → `P1-04` → `P1-05` → `SEC-15` → `ROT-01`), mỗi batch nhỏ gọn, độc lập kiểm thử, giảm thiểu rủi ro hồi quy:

### Batch 1 — Loại bỏ DB Connection Fallback & Chuẩn hóa Nạp Biến Môi Trường (`SEC-13`)
- **Mục tiêu:** Loại bỏ 100% chuỗi kết nối + mật khẩu DB hard-code trong mã nguồn; ngăn `.env` ghi đè biến môi trường hệ thống; ép fail-fast ở cả Backend lẫn Docker Compose.
- **File dự kiến sửa / thêm:**
  - *(Mới)* `backend/AdaptiveDashboard.Backend/Security/DatabaseConnectionStringResolver.cs`
  - `backend/AdaptiveDashboard.Backend/Program.cs` (L41–44 `LoadDotEnvFiles`, L54–59 resolve DB connection string)
  - `docker-compose.yml` (L12, L43, L116: thêm `:?` cho `POSTGRES_PASSWORD`)
  - `.env.example` (L10: đổi placeholder `POSTGRES_PASSWORD`, bổ sung ghi chú `ADAPTIVE_DASHBOARD_DB_CONNECTION` cho chạy host)
  - *(Mới)* `backend/AdaptiveDashboard.Tests/Phase42SecurityRemediationTests.cs` (nhóm test SEC-13)
- **Dependency:** Không có (làm trước tiên).
- **Lưu ý phối hợp:** Cần thông báo rõ cho người vận hành chạy Batch 5A (xoay `POSTGRES_PASSWORD`) trước khi `docker compose up`.

### Batch 2 — ForwardedHeaders, HTTPS/HSTS có cấu hình, Cookie `Secure` & Nginx Headers (`P1-04`)
- **Mục tiêu:** Nhận diện chính xác `X-Forwarded-Proto` & `X-Forwarded-For` từ trusted proxy (`10.88.0.0/24` + loopback); hỗ trợ ép HTTPS & HSTS qua cấu hình `Security:EnforceHttps` mà không làm vỡ healthcheck Docker hoặc dev HTTP; sửa `nginx.conf` không ghi đè `X-Forwarded-Proto`.
- **File dự kiến sửa / thêm:**
  - *(Mới)* `backend/AdaptiveDashboard.Backend/Security/SecurityTransportOptions.cs` + helper extension cấu hình `ForwardedHeaders` / `HSTS` / HTTPS guard
  - `backend/AdaptiveDashboard.Backend/Program.cs` (đăng ký `SecurityTransportOptions`, `UseForwardedHeaders()` đầu pipeline, `UseHsts()` + HTTPS guard trừ `/api/health`, CORS đọc thêm `CORS_ALLOWED_ORIGINS`)
  - `backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs` (`AppendAccessTokenCookie` & `Logout`: `Secure = Request.IsHttps || enforceHttps`)
  - `backend/AdaptiveDashboard.Backend/appsettings.json` (thêm section `Security` với giá trị mặc định an toàn)
  - `frontend/nginx.conf` (bảo toàn `$http_x_forwarded_proto` fallback `$scheme`; thêm `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`)
  - `docker-compose.yml` (thêm biến `SECURITY_ENFORCE_HTTPS`, `SECURITY_TRUSTED_NETWORKS`, tài liệu hóa mẫu cấu hình TLS reverse proxy)
  - `.env.example` (thêm biến `SECURITY_ENFORCE_HTTPS=false` và chú thích bật `true` + `FRONTEND_BASE_URL=https://...` khi lên Pilot/Production)
  - Cập nhật `backend/AdaptiveDashboard.Tests/Phase42SecurityRemediationTests.cs` (nhóm test P1-04)
- **Dependency:** Sau Batch 1; **bắt buộc hoàn thành trước Batch 3** để P1-05 lấy đúng IP client sau Nginx.

### Batch 3 — Rate Limiting cho Auth Endpoints & Chống Spam Email (`P1-05`)
- **Mục tiêu:** Bảo vệ toàn bộ 9 endpoint `[AllowAnonymous]` của `AuthController` bằng ASP.NET Core Rate Limiting tích hợp sẵn (.NET 10); bổ sung cooldown 60s chống email-bomb cho `ForgotPassword` & `ResendVerification`; trả `429` JSON tiếng Việt chuẩn tương thích `frontend/src/api/client.ts` (không sửa React/TS); miễn trừ `/api/health` và không làm nhiễu `/api/interactions/*`.
- **File dự kiến sửa / thêm:**
  - *(Mới)* `backend/AdaptiveDashboard.Backend/Security/RateLimitingExtensions.cs` (chính sách `auth-login`, `auth-email-trigger`, `auth-token-verify`, đọc cấu hình từ `RateLimiting:*`, `RejectionStatusCode = 429`, `OnRejected` trả `Retry-After` + JSON `{ message, retryAfterSeconds }`)
  - `backend/AdaptiveDashboard.Backend/Program.cs` (`AddAdaptiveRateLimiting`, `UseRateLimiter`, `.DisableRateLimiting()` trên `/api/health`)
  - `backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs` (gắn `[EnableRateLimiting(...)]` lên 9 endpoint ẩn danh; thêm cooldown 60s cho `ForgotPassword` và `ResendVerification`)
  - `backend/AdaptiveDashboard.Backend/appsettings.json` (thêm section `RateLimiting` với ngưỡng thân thiện phòng máy NAT)
  - Cập nhật `backend/AdaptiveDashboard.Tests/Phase42SecurityRemediationTests.cs` (nhóm test P1-05)
- **Dependency:** **Bắt buộc sau Batch 2** (`UseForwardedHeaders`).

### Batch 4 — Dọn 2 File SQL Backup & Gia cố `.gitignore` (`SEC-15`)
- **Mục tiêu:** Không còn dump DB chứa password hash/PII/mapping ẩn danh trong cây nguồn và chặn tái phát trước mọi thao tác `git add`.
- **File dự kiến thay đổi:**
  - `.gitignore` (thêm `backend/backup_*.sql`, `*backup*.sql`, `*.sql.bak`, `*.dump`, `backups/`)
  - *(Thao tác người vận hành)* Di chuyển ra kho lưu trữ mã hóa ngoài repo hoặc xóa `backend/backup_adaptive_dashboard_db.sql` và `backend/backup_pre_cleanup.sql` (giữ nguyên `backend/schema.sql`).
- **Dependency:** Độc lập code (có thể thực hiện ngay sau phê duyệt hoặc song song Batch 1–3, **bắt buộc trước bất kỳ `git commit` nào**).

### Batch 5 — Xoay Secret Môi Trường Thật & Nghiệm thu Triển khai TLS (`ROT-01`)
- **Mục tiêu:** Đưa trạng thái `ROT-01` từ `NOT VERIFIED` sang `VERIFIED` trước khi mở Pilot.
- **Phạm vi:** 100% thao tác vận hành trực tiếp của người quản trị hệ thống (chi tiết từng bước tại **Mục 8**):
  - Xoay `JWT_SECRET` trong `.env`.
  - Xoay `POSTGRES_PASSWORD` đồng bộ cả trong PostgreSQL (`ALTER USER`) lẫn `.env`.
  - Xoay mật khẩu Admin trong live DB qua luồng reset + kiểm tra đăng nhập 2FA OTP + xóa trống `ADMIN_PASSWORD` khỏi `.env`.
  - Cấu hình TLS Reverse Proxy + `FRONTEND_BASE_URL=https://...` + `SECURITY_ENFORCE_HTTPS=true` cho môi trường Pilot/Production.
- **Dependency:** Thực hiện ngay sau khi Batch 1–4 đã pass toàn bộ build & test.

---

## 5. TEST STRATEGY

### 5.1. Nguyên tắc bắt buộc
- **100% chạy trên PostgreSQL test cô lập** (`127.0.0.1:5443`, DB `adaptive_dashboard_test_isolated`, qua `ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION`); tuyệt đối không chạm `adaptive_dashboard_db`.
- **Không dùng `WebApplicationFactory<Program>` khi chưa tách cấu hình:** Kiểm tra thực tế cho thấy `AdaptiveDashboard.Tests.csproj` không cài `Microsoft.AspNetCore.Mvc.Testing` và toàn bộ các test tích hợp hiện tại dựng host `WebApplication.CreateBuilder()` cục bộ. Do đó, thiết kế các extension/resolver dùng chung (`DatabaseConnectionStringResolver`, `SecurityTransportExtensions`, `RateLimitingExtensions`) để **cả `Program.cs` và test host đều gọi cùng một logic thật** (tránh trùng lặp code và tránh lệch hành vi giữa test và production).

### 5.2. Danh mục Test mới cần bổ sung (`Phase42SecurityRemediationTests.cs`)

| Mã Test | Hạng mục | Loại | Kịch bản kiểm thử | Kỳ vọng PASS |
| :--- | :---: | :---: | :--- | :--- |
| `SEC13_Resolver_RejectsMissingInvalidAndCompromisedDbPassword` | SEC-13 | Unit | Thiếu env & config; chuỗi lỗi cú pháp; thiếu Password; dùng `ChangeMe_DevOnly_2026!` | Ném `InvalidOperationException`; thông báo lỗi **không** chứa giá trị mật khẩu |
| `SEC13_Resolver_AcceptsValidConnectionString_WithPrecedence` | SEC-13 | Unit | Cung cấp `ConnectionStrings:DefaultConnection` và `ADAPTIVE_DASHBOARD_DB_CONNECTION` hợp lệ | Trả đúng chuỗi ưu tiên `DefaultConnection`, fallback sang `ADAPTIVE_DASHBOARD_DB_CONNECTION` |
| `P1_04_ForwardedHeaders_TrustedProxy_SetsIsHttpsAndSecureCookie` | P1-04 | Integration | Gửi `POST /api/auth/login` qua host bật `UseForwardedHeaders` với `X-Forwarded-Proto: https` từ proxy tin cậy | `Set-Cookie` chứa `adaptive_access_token`, `HttpOnly`, `Secure`, `SameSite=Lax` |
| `P1_04_ForwardedHeaders_UntrustedHeader_Ignored` | P1-04 | Integration | Gửi `X-Forwarded-Proto: https` khi proxy không nằm trong danh sách tin cậy | Header giả bị bỏ qua (`Request.IsHttps == false`) |
| `P1_04_EnforceHttps_BlocksPlainHttpApi_AllowsHealthAndForwardedHttps` | P1-04 | Integration | Bật `EnforceHttps=true`: gọi HTTP tới `/api/auth/login`, `/api/health`, và HTTPS forwarded tới `/api/auth/login` | HTTP `/api/auth/login` bị từ chối (400/426); `/api/health` trả `200`; HTTPS forwarded trả HSTS + xử lý hợp lệ |
| `P1_05_LoginRateLimit_Returns429JsonWithRetryAfter_PerClientIp` | P1-05 | Integration | Cấu hình ngưỡng thấp (`PermitLimit=3`), gửi 4 request từ IP A và 1 request từ IP B (qua `X-Forwarded-For` tin cậy) | Request 4 của IP A trả `429` + header `Retry-After` + JSON `{ message, retryAfterSeconds }`; IP B vẫn xử lý bình thường |
| `P1_05_EmailTriggerEndpoints_EnforceRateLimitAnd60sCooldown` | P1-05 | Integration | Gọi liên tiếp `forgot-password` và `resend-verification` cho cùng email trong 60s và vượt ngưỡng IP | Cooldown 60s chặn gửi email lần 2 (đếm qua `SpyEmailService`); vượt ngưỡng IP trả `429` |
| `P1_05_TokenVerifyEndpoints_EnforceRateLimit_AndHealthIsExempt` | P1-05 | Integration | Gọi vượt ngưỡng `verify-otp` / `invitation-details` → `429`; gọi lặp `/api/health` 20 lần | Auth trả `429`; `/api/health` luôn `200 OK` |

### 5.3. Regression Test & Build Verification (bắt buộc sau mỗi Batch)
1. **Backend Build:** `dotnet build backend/AdaptiveDashboard.sln` → **0 Errors**.
2. **Regression Suite (Phase 4.1 baseline):** Chạy lại toàn bộ **71 tests hiện có** trên isolated DB (`127.0.0.1:5443`) + toàn bộ test mới `Phase42SecurityRemediationTests` → **100% PASS, 0 FAIL, 0 SKIPPED**.
3. **Frontend Build:** `npm --prefix frontend run build` (`tsc -b && vite build`) → **0 Errors** (xác nhận không làm ảnh hưởng Frontend).
4. **Docker Config Validation:** `docker compose config` → hợp lệ, kiểm chứng `POSTGRES_PASSWORD:?` và `JWT_SECRET:?` fail-fast khi biến trống, `./backend/schema.sql` giữ nguyên.

---

## 6. RISK ASSESSMENT (ĐÁNH GIÁ RỦI RO TRIỂN KHAI)

| # | Rủi ro | Mức độ | Khả năng xảy ra | Biện pháp giảm thiểu |
| :-: | :--- | :---: | :---: | :--- |
| R1 | **Healthcheck Docker `backend` thất bại khi bật HTTPS** (`curl -f http://localhost:5000/api/health` nhận 307/4xx → `frontend` không khởi động) | **HIGH** | Cao nếu dùng `UseHttpsRedirection()` mặc định | Dùng cờ `SECURITY_ENFORCE_HTTPS` (mặc định `false` cho local HTTP), miễn trừ tường minh `/api/health` khỏi HTTPS guard, để redirect 80→443 ở TLS proxy biên. |
| R2 | **Toàn bộ người dùng dùng chung 1 Rate-Limit Bucket** do mọi request qua Nginx đều có `RemoteIpAddress = 10.88.0.x` | **HIGH** | Chắc chắn xảy ra nếu làm P1-05 trước P1-04 | Triển khai Batch 2 (`UseForwardedHeaders` tin cậy `10.88.0.0/24`) **trước** Batch 3; viết test xác minh 2 `X-Forwarded-For` khác nhau có 2 bucket độc lập. |
| R3 | **Chặn nhầm sinh viên trong phòng máy dùng chung 1 IP NAT** khi thực nghiệm 24–36 người đồng thời | **HIGH** | Trung bình–Cao trong buổi Pilot/Main | Đặt ngưỡng `auth-login` hợp lý (`30 req/phút/IP`, có thể tăng qua biến môi trường `RateLimiting__LoginPermitLimit` không cần build lại); giữ lockout 5 lần sai/15 phút ở tầng tài khoản. |
| R4 | **Rớt âm thầm telemetry thực nghiệm** nếu rate limiter chặn `/api/interactions/events` (`interactionService.ts:14-16` chỉ `console.warn`) | **HIGH** | Trung bình nếu dùng `GlobalLimiter` quá chặt | Chỉ gắn `[EnableRateLimiting]` lên các endpoint `AuthController`; không áp global limiter chặt lên `/api/interactions/*`, `/api/dashboard/*`, `/api/experiments/*`. |
| R5 | **Giả mạo `X-Forwarded-For` / `X-Forwarded-Proto`** để vượt rate limit hoặc đánh lừa cờ HTTPS | **MEDIUM** | Cao nếu xóa sạch `KnownNetworks`/`KnownProxies` | Chỉ tin cậy loopback + CIDR mạng proxy tường minh (`10.88.0.0/24` / IP TLS proxy biên), `ForwardLimit = 2`, không mở port `5005` trực tiếp ra Internet ở Production. |
| R6 | **Mất kết nối DB sau khi xoay `POSTGRES_PASSWORD`** do chỉ sửa `.env` mà quên `ALTER USER` trong PostgreSQL volume hiện hữu | **HIGH** | Cao nếu không theo runbook | Runbook Mục 8 yêu cầu chạy `ALTER USER` trong DB trước/đồng thời cập nhật `.env` và kiểm tra kết nối ngay bằng `docker compose up` + `/api/health`. |
| R7 | **Lầm tưởng đổi `ADMIN_PASSWORD` trong `.env` sẽ đổi mật khẩu Admin live DB** (trong khi `AdminBootstrapService` là no-op) | **HIGH** | Cao nếu bỏ qua cơ chế Phase 4.1 | Runbook Mục 8 hướng dẫn xoay mật khẩu Admin live DB bằng luồng `forgot-password → reset-password` thực tế và kiểm chứng đăng nhập + 2FA OTP. |
| R8 | **Xóa nhầm `backend/schema.sql` hoặc chặn nhầm `SqlMigrations/*.sql`** khi xử lý SEC-15 | **MEDIUM** | Thấp nếu cẩn thận | Chỉ xóa/di chuyển đúng 2 file `backup_adaptive_dashboard_db.sql` và `backup_pre_cleanup.sql`; dùng pattern cụ thể trong `.gitignore`, **không** dùng `*.sql`. |

---

## 7. ACCEPTANCE CRITERIA (TIÊU CHÍ NGHIỆM THU PHASE 4.2)

| # | Mã | Tiêu chí nghiệm thu cụ thể | Bằng chứng kiểm chứng bắt buộc |
| :-: | :--- | :--- | :--- |
| 1 | **SEC-13** | Không còn connection string hoặc mật khẩu DB hard-code trong `Program.cs` hay toàn bộ source Backend; thiếu cấu hình hoặc dùng `ChangeMe_DevOnly_2026!` → fail-fast không lộ mật khẩu; `LoadDotEnvFiles` không ghi đè env đã set; `docker-compose.yml` ép `POSTGRES_PASSWORD:?`. | Diff `Program.cs`, `DatabaseConnectionStringResolver.cs`, `docker-compose.yml`; grep toàn repo 0 kết quả `ChangeMe_DevOnly_2026!` ngoài denylist; unit tests `SEC13_*` PASS. |
| 2 | **P1-04** | `UseForwardedHeaders` cấu hình trusted proxy/network đặt đầu pipeline; `Security:EnforceHttps=true` bật HSTS, chặn HTTP API thuần, giữ `/api/health` trả `200`, đặt cookie `adaptive_access_token` có cờ `Secure` sau TLS proxy; `frontend/nginx.conf` bảo toàn `X-Forwarded-Proto` và có security headers; chế độ HTTP local (`EnforceHttps=false`) vẫn hoạt động bình thường. | Diff `Program.cs`, `AuthController.cs`, `frontend/nginx.conf`, `docker-compose.yml`; integration tests `P1_04_*` PASS. |
| 3 | **P1-05** | Toàn bộ 9 endpoint `[AllowAnonymous]` trong `AuthController` có rate limiting theo IP qua `AddRateLimiter`/`UseRateLimiter`; `ForgotPassword` & `ResendVerification` có thêm cooldown 60s chống spam SMTP; phản hồi vượt ngưỡng là `HTTP 429` kèm `Retry-After` và JSON `{ message, retryAfterSeconds }`; `/api/health` miễn trừ; `/api/interactions/*` không bị siết. | Diff `Program.cs`, `AuthController.cs`, `RateLimitingExtensions.cs`, `appsettings.json`; integration tests `P1_05_*` PASS. |
| 4 | **SEC-15** | Không còn `backend/backup_adaptive_dashboard_db.sql` và `backend/backup_pre_cleanup.sql` trong source tree; `.gitignore` chặn `backend/backup_*.sql`, `*.dump`, `*.sql.bak`; `backend/schema.sql` và `Data/SqlMigrations/*.sql` còn nguyên vẹn. | Kiểm tra file hệ thống, `.gitignore`, `git status`, `docker compose config`. |
| 5 | **ROT-01** | Trên môi trường triển khai thật/local `.env`: `JWT_SECRET` đã xoay sang khóa ngẫu nhiên ≥ 32 bytes (khác khóa cũ); `POSTGRES_PASSWORD` đã xoay đồng bộ trong cả PostgreSQL lẫn `.env`; mật khẩu Admin trong live DB đã xác minh đổi sang mật khẩu mạnh mới và đăng nhập 2FA OTP thành công; `ADMIN_PASSWORD` không còn lưu thừa trong `.env` sau bootstrap; khi triển khai Pilot/Prod có TLS thì `FRONTEND_BASE_URL=https://...` và `SECURITY_ENFORCE_HTTPS=true`. | Biên bản xác nhận của người vận hành (metadata check không in secret, kiểm chứng backend boot `200 /api/health` + đăng nhập admin 2FA OTP). |
| 6 | **Regression** | Toàn bộ 71 tests Phase 4.1 + toàn bộ test mới Phase 4.2 đạt **100% PASS** trên isolated DB; Backend build **0 Errors**; Frontend build **0 Errors**; live DB `adaptive_dashboard_db` không bị test/migration tự động chạm tới; không sửa thiết kế giao diện Frontend. | Log `dotnet build`, `dotnet test`, `npm --prefix frontend run build`. |

---

## 8. NHỮNG VIỆC CẦN NGƯỜI VẬN HÀNH THỰC HIỆN (OPERATOR RUNBOOK)

> **Lưu ý an toàn:** Toàn bộ các thao tác dưới đây tác động đến `.env`, live database, file backup và hạ tầng TLS thật — **chỉ do người vận hành thực hiện trực tiếp**, không ủy quyền ghi secret vào báo cáo hay lịch sử chat/Git.

### 8.1. Xoay khóa JWT (`JWT_SECRET`)
1. Sinh khóa ngẫu nhiên mới tối thiểu 48 bytes:
   ```bash
   openssl rand -base64 48
   ```
   *(Hoặc trên PowerShell Windows: `[Convert]::ToBase64String((1..48 | ForEach-Object { Get-Random -Minimum 0 -Maximum 256 }) -as [byte[]])` — khuyến nghị dùng `System.Security.Cryptography.RandomNumberGenerator.GetBytes(48)`.)*
2. Cập nhật `JWT_SECRET=<giá_trị_mới>` trong `.env` (thay thế hoàn toàn khóa cũ đã bị thu hồi).
3. Khởi động lại container `adaptive_dashboard_backend` và xác nhận log khởi động **không** còn ném ngoại lệ `JwtSigningKeyResolver`. Tất cả phiên JWT cũ sẽ tự động bị vô hiệu hóa.

### 8.2. Xoay mật khẩu PostgreSQL (`POSTGRES_PASSWORD`) đồng bộ với Live DB
1. **Sao lưu dữ liệu live DB ra ngoài repo** trước khi thay đổi (ví dụ `C:\Backups\AdaptiveDashboard\...`, tuyệt đối không lưu trong thư mục dự án).
2. Sinh mật khẩu mạnh mới (≥ 20 ký tự, không trùng `ChangeMe_DevOnly_2026!`, tránh ký tự `;` để an toàn với Npgsql connection string).
3. Đổi mật khẩu trực tiếp trong container PostgreSQL hiện tại **trước hoặc ngay cùng lúc** khi cập nhật `.env`:
   ```sql
   ALTER USER adaptive_user WITH PASSWORD '<mật_khẩu_mới_từ_người_vận_hành>';
   ```
4. Cập nhật `POSTGRES_PASSWORD=<mật_khẩu_mới>` trong `.env` (và cập nhật `ADAPTIVE_DASHBOARD_DB_CONNECTION` nếu có chạy tool/script từ host).
5. Khởi động lại `backend` (và `ai-service` nếu đang chạy), xác nhận `GET /api/health` trả `200 OK` và truy vấn dữ liệu bình thường.
6. *(Khuyến nghị bảo mật bổ sung cho SEC-14)*: Khi triển khai server thật, đổi port publish của `db` trong override compose sang `127.0.0.1:5442:5432` hoặc bỏ publish ra host để không lộ cổng PostgreSQL ra mạng LAN.

### 8.3. Xác minh & Xoay mật khẩu Quản trị viên (Admin) trong Live DB
1. Nhắc lại: `AdminBootstrapService` **không ghi đè** mật khẩu của tài khoản admin đã tồn tại — chỉ sửa `ADMIN_PASSWORD` trong `.env` là **không đủ**.
2. Sau khi xác nhận cấu hình SMTP (`SMTP_HOST/PORT/USERNAME/PASSWORD/FROM_EMAIL`) hoạt động:
   - Mở giao diện đăng nhập → chọn **Quên mật khẩu** cho tài khoản admin (`ADMIN_EMAIL`) → nhận email liên kết đặt lại mật khẩu → đặt mật khẩu mới mạnh (≥ 12 ký tự gồm chữ hoa, chữ thường, chữ số, ký tự đặc biệt; khác hoàn toàn `AdminSecure_2026!@#` và khác mọi mật khẩu đã từng lưu trong `.env` cũ).
3. Đăng nhập lại bằng tài khoản admin với mật khẩu mới và hoàn tất bước xác thực **2FA OTP qua email**.
4. Sau khi xác nhận admin đã tồn tại và đăng nhập thành công, đặt trống `ADMIN_PASSWORD=` trong `.env` để giảm thiểu bề mặt lưu trữ mật khẩu tĩnh.
5. Kiểm tra `SMTP_PASSWORD` (Gmail App Password): nếu nghi ngờ từng bị lộ ra ngoài máy vận hành, thu hồi App Password cũ trên Google Account và cấp App Password mới.

### 8.4. Dọn 2 file SQL Backup khỏi Source Tree (`SEC-15`)
1. Kiểm tra 2 file `backend/backup_adaptive_dashboard_db.sql` và `backend/backup_pre_cleanup.sql`:
   - Di chuyển sang thư mục lưu trữ ngoại tuyến/mã hóa ngoài repo nếu cần lưu chứng cứ lịch sử, **hoặc** xóa vĩnh viễn nếu không còn nhu cầu.
   - Đảm bảo **giữ nguyên** `backend/schema.sql`.
2. Sau khi Batch 4 cập nhật `.gitignore`, chạy `git status` để chắc chắn không còn file `.sql` backup nào xuất hiện ở trạng thái untracked/staged trước khi thực hiện commit trong tương lai.

### 8.5. Triển khai HTTPS (TLS Termination) trước Pilot/Main (`P1-04`)
1. Bố trí lớp TLS Reverse Proxy biên (Caddy tự động Let's Encrypt, hoặc Nginx TLS, hoặc reverse proxy của nhà trường) nghe cổng `443` (chuyển hướng `301` từ cổng `80` sang `443`), cấu hình header:
   - `X-Forwarded-Proto: https`
   - `X-Forwarded-For: <client_ip>`
   - `Strict-Transport-Security: max-age=31536000`
   - Chuyển tiếp nội bộ tới `http://127.0.0.1:3005` (`adaptive_dashboard_frontend`).
2. Không mở cổng `5005` (`backend`) trực tiếp ra mạng công cộng/LAN trường học.
3. Trong `.env` môi trường Pilot/Production, cập nhật:
   - `FRONTEND_BASE_URL=https://<ten-mien-trien-khai>`
   - `SECURITY_ENFORCE_HTTPS=true`
   - `SECURITY_TRUSTED_NETWORKS=10.88.0.0/24` (bổ sung IP proxy biên nếu không nằm trên loopback/subnet Docker)
4. Kiểm chứng bằng trình duyệt/DevTools trên môi trường thật:
   - Truy cập `http://<domain>` tự chuyển hướng sang `https://<domain>`.
   - Đăng nhập thành công và cookie `adaptive_access_token` hiển thị đủ thuộc tính `HttpOnly`, `Secure`, `SameSite=Lax`.
   - Response header có `Strict-Transport-Security`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`.

---

## 9. XÁC NHẬN CHẾ ĐỘ READ-ONLY & ĐIỀU KIỆN TIẾP THEO

- Báo cáo này được lập hoàn toàn dưới chế độ **READ-ONLY**: 0 file mã nguồn bị sửa, 0 file SQL backup bị xóa/di chuyển, `.env` và báo cáo Phase 4.1 được bảo toàn nguyên vẹn, 0 migration và 0 kết nối live DB, 0 thay đổi Git.
- **Trạng thái hiện tại:** **DỪNG VÀ CHỜ PHÊ DUYỆT** từ chủ dự án/GVHD cho từng Batch (Batch 1 → Batch 5) trước khi thực hiện bất kỳ chỉnh sửa mã nguồn hoặc cấu hình nào.
