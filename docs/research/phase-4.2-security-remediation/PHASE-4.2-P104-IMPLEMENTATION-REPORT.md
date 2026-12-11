# PHASE 4.2 – BATCH P1-04: HTTPS & REVERSE PROXY — BÁO CÁO NGHIỆM THU

**Dự án:** Adaptive Dashboard Research  
**Batch:** P1-04 (B-04 / SEC-07) — HTTPS, ForwardedHeaders, HSTS, cookie Secure, Nginx  
**Thời điểm thực hiện:** 2026-12-09 (UTC+7)  
**Cơ sở đối chiếu:** `PHASE-4.2-READ-ONLY-AUDIT-REPORT.md` mục 3.2 (P1-04) — phương án khắc phục tối thiểu được triển khai đúng theo thiết kế đã kiểm toán.  
**Nguyên tắc:** Không làm hỏng healthcheck `/api/health`; không sửa React/TypeScript (chỉ `nginx.conf`); không ép HTTPS mù ở Docker cục bộ; không tin cậy proxy không nằm trong allowlist; không in secret; không commit/push.

---

## 1. TÓM TẮT TRIỂN KHAI

| Hạng mục | Trước | Sau |
| :--- | :--- | :--- |
| ForwardedHeaders | Không có → sau TLS proxy `Request.IsHttps=false`, cookie mất `Secure`, IP sai | `UseForwardedHeaders` chạy **đầu tiên**, chỉ tin proxy trong `SECURITY_TRUSTED_NETWORKS` (mặc định `10.88.0.0/24`) + loopback, `ForwardLimit=2` |
| HSTS | Không có | `UseHsts` khi `EnableHsts=true` (default theo `EnforceHttps`, max-age 365 ngày) |
| Ép HTTPS | Không có | Khi `SECURITY_ENFORCE_HTTPS=true`: mọi route **trừ `/api/health`** bị từ chối `426 Upgrade Required` + JSON nếu `!Request.IsHttps` |
| Cookie Secure | `Secure = Request.IsHttps` (sai sau proxy) | `Secure = Request.IsHttps || EnforceHttps` (nhờ ForwardedHeaders, giá trị đúng sau TLS proxy) |
| Nginx | Ghi đè `X-Forwarded-Proto` bằng `$scheme` (downgrade https→http) | Bảo toàn `X-Forwarded-Proto` từ TLS proxy ngoài; thêm `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy` |
| CORS | Hard-code 3 origin localhost | Thêm `CORS_ALLOWED_ORIGINS` (env) + origin của `FRONTEND_BASE_URL`; giữ 3 origin dev |
| Healthcheck | — | `/api/health` miễn trừ HTTPS guard **và** rate limiter → `curl -f http://localhost:5000/api/health` luôn PASS |

## 2. FILE ĐÃ THAY ĐỔI

| File | Thay đổi |
| :--- | :--- |
| `backend/AdaptiveDashboard.Backend/Security/SecurityTransportOptions.cs` | **Mới** — `EnforceHttps`, `EnableHsts`, `HstsMaxAgeDays`, `TrustedNetworks`, `TrustedProxies`, `ForwardLimit`; đọc env `SECURITY_*` rồi `Security:*` config |
| `backend/AdaptiveDashboard.Backend/Program.cs` | `UseForwardedHeaders` (đầu tiên) → `UseHsts` → HTTPS guard (trừ `/api/health`) → `UseCors` → `UseRateLimiter` → auth; CORS mở rộng theo env |
| `backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs` | `AppendAccessTokenCookie` + `Logout`: `Secure = Request.IsHttps || _transportOptions.EnforceHttps`; inject `IOptions<SecurityTransportOptions>` |
| `frontend/nginx.conf` | Bảo toàn `X-Forwarded-Proto` (map `$http_x_forwarded_proto` → fallback `$scheme`); 3 security headers |
| `backend/AdaptiveDashboard.Backend/appsettings.json` | Mục `Security` với giá trị mặc định an toàn (EnforceHttps=false) |
| `docker-compose.yml` | Env `SECURITY_ENFORCE_HTTPS` / `SECURITY_ENABLE_HSTS` / `SECURITY_HSTS_MAX_AGE_DAYS` / `SECURITY_TRUSTED_NETWORKS` / `SECURITY_TRUSTED_PROXIES` / `SECURITY_FORWARD_LIMIT` / `CORS_ALLOWED_ORIGINS` (mặc định không ép HTTPS cho Docker cục bộ) |
| `backend/AdaptiveDashboard.Tests/Phase42SecurityRemediationTests.cs` | **Mới** — 6 test P1-04 (mục 4) |

## 3. THIẾT KẾ CHI TIẾT

- **Trusted proxies (chống spoof):** `KnownNetworks` = loopback (mặc định ASP.NET) + mạng từ `TrustedNetworks` (mặc định `10.88.0.0/24`); `KnownProxies` từ `TrustedProxies`. Không bao giờ tin `X-Forwarded-*` từ IP ngoài danh sách — đã có test chứng minh header giả mạo bị bỏ qua.
- **HTTPS guard:** middleware inline chỉ kích hoạt khi `EnforceHttps=true`; `/api/health` miễn trừ tuyệt đối để healthcheck Docker `curl http://localhost:5000/api/health` luôn PASS; trả `426` + JSON tiếng Việt thay vì redirect mù (Kestrel trong container không mở cổng HTTPS; redirect 80→443 thuộc TLS proxy biên).
- **Cookie Secure:** đổi thành `Request.IsHttps || EnforceHttps` tại 2 nơi (append lúc login, delete lúc logout); `HttpOnly=true`, `SameSite=Lax`, `Path=/` giữ nguyên.
- **Mặc định an toàn cho dev:** `EnforceHttps=false` → Docker Compose cục bộ qua HTTP không bị vỡ; bật `SECURITY_ENFORCE_HTTPS=true` trên Staging/Pilot/Production có TLS.

## 4. KẾT QUẢ KIỂM THỬ

**`Phase42SecurityRemediationTests` — 6/6 test P1-04 PASS** (4 test middleware + 1 DB-gated cookie + 1 phần của HSTS):

| Test | Kết quả |
| :--- | :---: |
| `P104_ForwardedProto_FromTrustedProxy_IsRespected` — `X-Forwarded-Proto: https` + `X-Forwarded-For: 203.0.113.10` từ trusted → `IsHttps=true`, IP phân giải đúng | **PASS** |
| `P104_ForwardedProto_FromUntrustedProxy_IsIgnored` — proxy ngoài allowlist → header giả mạo bị bỏ qua (`IsHttps=false`, IP=loopback) | **PASS** |
| `P104_EnforceHttps_RejectsPlainHttp_HealthStillWorks_AndHstsEmittedOverHttps` — HTTP thuần → `426` + JSON; `/api/health` → `200`; HTTPS qua proxy tin cậy → `200` + header `Strict-Transport-Security` | **PASS** |
| `P104_EnforceHttpsFalse_PlainHttpStillWorks` — chế độ local HTTP không bị vỡ | **PASS** |
| `P104_LoginCookie_HasSecureFlag_BehindTrustedTlsProxy` (isolated DB) — login qua HTTP thuần: cookie **không** có `Secure`; qua TLS proxy tin cậy: cookie **có** `Secure` + `HttpOnly` + `SameSite=Lax` | **PASS** |
| Phần HSTS của `P104_EnforceHttps...` — header HSTS chỉ xuất hiện trên request HTTPS | **PASS** |

- **Backend build:** 0 Error(s).
- **Regression tổng:** 92/92 PASS (12 test mới P1-04+P1-05 + 80 test Phase 4.1/SEC-13) trên isolated test DB `adaptive_dashboard_test_isolated` @ 127.0.0.1:5443 — live DB không bị chạm.
- `docker compose config -q` → **VALID** (env mới không làm hỏng compose).
- Frontend: **0 thay đổi code React/TypeScript** (chỉ nginx.conf; `VITE_API_BASE_URL=/api` tương đối tự theo scheme của trang chủ).

## 5. GIT STATUS

Trước/sau Batch: cấu trúc `git status --short` không đổi (các file nằm trong untracked `backend/`, `frontend/`, `docker-compose.yml` sẵn có). Không `git add`/commit/push.

## 6. VẤN ĐỀ CÒN TỒN TẠI / VẬN HÀNH

1. **TLS termination chưa được thiết lập** (thuộc ROT-01): cần TLS proxy biên (Caddy/Nginx TLS với chứng chỉ thật hoặc nội bộ tin cậy cho Pilot) + bật `SECURITY_ENFORCE_HTTPS=true`, `SECURITY_ENABLE_HSTS=true`.
2. **Backend port `5005` vẫn publish `0.0.0.0`** (khuyến nghị audit: bind `127.0.0.1:5005` hoặc bỏ publish ở Production) — cần quyết định của người vận hành vì ảnh hưởng thói quen truy cập hiện tại.
3. `FRONTEND_BASE_URL` phải đổi sang `https://<domain>` khi lên môi trường thật để email reset/invitation không còn link `http://localhost:3005`.

## 7. KẾT LUẬN: **P1-04 — PASS**
