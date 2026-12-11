# PHASE 4.2 – BATCH ROT-01: KẾ HOẠCH XOAY SECRET & TLS (OPERATOR RUNBOOK)

**Dự án:** Adaptive Dashboard Research  
**Batch:** ROT-01 (SEC-04 / SEC-05 / SEC-16) — Xoay secret thực tế, đồng bộ PostgreSQL volume, xoay mật khẩu Admin, thiết lập TLS, xác minh lại toàn bộ  
**Thời điểm lập kế hoạch:** 2026-12-09 (UTC+7)  
**Cơ sở đối chiếu:** `PHASE-4.2-READ-ONLY-AUDIT-REPORT.md` mục 3.5 & mục 8 (Operator Runbook); các batch SEC-13, P1-04, P1-05, SEC-15 đã hoàn tất PASS (92/92 test, build 0 lỗi).  
**Cảnh báo an toàn tuyệt đối:** Batch này chạm `.env`, live DB và hạ tầng TLS thật. **Secret không được sinh/ghi qua chat hoặc báo cáo** — người vận hành tự sinh giá trị mới trên máy của mình. Không commit `.env`; không in secret ra terminal khi có người khác nhìn; sao lưu trước mọi thay đổi.

---

## 1. TRẠNG THÁI ĐẦU VÀO (đã xác minh code-side, không in giá trị)

| Hạng mục | Trạng thái trước ROT-01 | Cơ chế code hỗ trợ |
| :--- | :--- | :--- |
| `JWT_SECRET` trong `.env` | Vẫn là khóa cũ đã lộ (Phase 4.0 B-01) — backend hiện **fail-fast** nếu chạy trực tiếp với khóa này | `JwtSigningKeyResolver` (Phase 4.1): từ chối khóa cũ, bắt buộc ≥ 32 bytes |
| `POSTGRES_PASSWORD` trong `.env` | Vẫn là placeholder `ChangeMe_DevOnly_2026!` (audit ROT-01 FAIL) | `DatabaseConnectionStringResolver` (SEC-13): Production bắt buộc password; compose `:?` fail-fast khi trống |
| Mật khẩu Admin live DB | Chưa xác minh trên live DB; `ADMIN_PASSWORD` trong `.env` khác mặc định cũ nhưng **không đồng nghĩa đã xoay** | `AdminBootstrapService` (Phase 4.1): no-op với admin đã tồn tại — phải xoay qua luồng reset |
| TLS | Chưa có TLS termination; `SECURITY_ENFORCE_HTTPS` chưa bật | P1-04 đã sẵn sàng: ForwardedHeaders + HSTS + HTTPS guard + cookie Secure |
| Live DB volume | Tồn tại (`adaptive_dashboard_postgres_data`); container main stack hiện không chạy | — |

---

## 2. ROT-01A — XOAY `JWT_SECRET`

1. Người vận hành sinh khóa mới trên máy mình: `openssl rand -base64 48` (hoặc `pwsh -c "[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))"`). **Không dán giá trị vào chat/báo cáo.**
2. Cập nhật `JWT_SECRET=<giá_trị_mới>` trong `.env` (thay hoàn toàn khóa cũ).
3. Khởi động lại backend: `docker compose up -d --build backend` (hoặc restart toàn bộ stack).
4. Xác minh: log khởi động không ném ngoại lệ; `GET /api/health` = 200. Mọi phiên JWT cũ tự động vô hiệu (đăng nhập lại toàn bộ người dùng).

## 3. ROT-01B — XOAY `POSTGRES_PASSWORD` ĐỒNG BỘ VOLUME

1. **Sao lưu trước:** dump live DB ra **ngoài repo** (ví dụ `C:\Backups\AdaptiveDashboard\pre-rot01\`), tuyệt đối không đặt trong thư mục dự án (SEC-15 đã chặn Git nhưng không để lộ bản sao mới).
2. Sinh mật khẩu mạnh ≥ 20 ký tự, **tránh ký tự `;` `'` `"`** (an toàn với Npgsql/PowerShell), không trùng placeholder cũ.
3. Khởi động DB với mật khẩu cũ hiện tại: `docker compose up -d db` (đợi healthy).
4. Đổi mật khẩu trong chính DB (bằng mật khẩu cũ):
   ```bash
   docker exec -it adaptive_dashboard_db psql -U adaptive_user -d adaptive_dashboard_db \
     -c "ALTER USER adaptive_user WITH PASSWORD '<mật_khẩu_mới>';"
   ```
5. Cập nhật `POSTGRES_PASSWORD=<mật_khẩu_mới>` trong `.env` (backend và ai-service đều đọc chung biến này qua compose — không cần sửa file khác).
6. Khởi động lại toàn bộ: `docker compose up -d`; xác minh `GET /api/health` = 200 và đăng nhập/đọc dữ liệu bình thường.
7. *(Khuyến nghị SEC-14)*: ở môi trường thật, bind `127.0.0.1:5442:5432` cho service `db` (override) để không lộ cổng PostgreSQL ra LAN.

## 4. ROT-01C — XOAY MẬT KHẨU ADMIN LIVE DB

1. Nhắc lại cơ chế: `AdminBootstrapService` **không ghi đè** admin đã tồn tại — chỉ sửa `ADMIN_PASSWORD` trong `.env` là không đủ.
2. Điều kiện: SMTP phải hoạt động (`SMTP_HOST/PORT/USERNAME/PASSWORD/FROM_EMAIL` — hiện đã cấu hình theo audit).
3. Trình duyệt → trang đăng nhập → **Quên mật khẩu** với email admin → mở link trong email → đặt mật khẩu mới mạnh (≥ 12 ký tự, khác `AdminSecure_2026!@#` và mọi mật khẩu cũ từng dùng).
4. Đăng nhập lại bằng mật khẩu mới + hoàn tất **2FA OTP qua email** (xác minh luôn luồng OTP sau Batch P1-05).
5. Đặt `ADMIN_PASSWORD=` (trống) trong `.env` — giảm bề mặt lưu mật khẩu tĩnh.
6. Nếu nghi ngờ `SMTP_PASSWORD` (Gmail App Password) từng lộ: thu hồi trên Google Account và cấp App Password mới.

## 5. ROT-01D — THIẾT LẬP TLS (TLS Termination) — **phương án đã chọn: chứng chỉ TỰ KÝ nội bộ cho Pilot**

1. **Sinh chứng chỉ tự ký** (trên máy vận hành, thư mục ngoài repo, ví dụ `C:\certs\adaptive-dashboard\`):
   ```bash
   mkdir -p /c/certs/adaptive-dashboard
   openssl req -x509 -newkey rsa:2048 -nodes -days 365 \
     -keyout /c/certs/adaptive-dashboard/adaptive-key.pem \
     -out /c/certs/adaptive-dashboard/adaptive-cert.pem \
     -subj "/CN=adaptive-dashboard.local/O=AdaptiveDashboardResearch" \
     -addext "subjectAltName=DNS:adaptive-dashboard.local,IP:127.0.0.1"
   ```
2. **Chạy TLS proxy nội bộ** — hai lựa chọn (đều do bạn thực thi):
   - **2a. Nginx TLS trên host** (không đổi compose): tạo file cấu hình `C:\certs\adaptive-dashboard\tls-proxy.conf`:
     ```nginx
     server {
         listen 80;
         server_name adaptive-dashboard.local;
         return 301 https://$host$request_uri;
     }
     server {
         listen 443 ssl;
         server_name adaptive-dashboard.local;
         ssl_certificate     C:/certs/adaptive-dashboard/adaptive-cert.pem;
         ssl_certificate_key C:/certs/adaptive-dashboard/adaptive-key.pem;
         add_header Strict-Transport-Security "max-age=31536000" always;
         add_header X-Content-Type-Options "nosniff" always;
         add_header X-Frame-Options "SAMEORIGIN" always;
         add_header Referrer-Policy "strict-origin-when-cross-origin" always;
         location / {
             # host.docker.internal = máy chạy Docker (Docker Desktop Windows/macOS)
             proxy_pass http://host.docker.internal:3005;
             proxy_http_version 1.1;
             proxy_set_header Host $host;
             proxy_set_header X-Real-IP $remote_addr;
             proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
             proxy_set_header X-Forwarded-Proto https;
         }
     }
     ```
     Chạy: `docker run -d --name adaptive-tls-proxy -p 80:80 -p 443:443 -v C:/certs/adaptive-dashboard:/etc/nginx/certs:ro -v C:/certs/adaptive-dashboard/tls-proxy.conf:/etc/nginx/conf.d/default.conf:ro nginx:alpine`
     *(Chuỗi chuyển tiếp: client → tls-proxy (set `X-Forwarded-Proto: https`) → frontend nginx (bảo toàn header nhờ sửa P1-04) → backend. Backend chỉ thấy frontend nginx trong mạng tin cậy `10.88.0.0/24` — không cần thêm trusted proxy; `ForwardLimit=2` đủ cho chuỗi 2 hop.)*
   - **2b. Nginx TLS trong compose** (cần thêm 1 service — xin phê duyệt trước khi tôi sửa `docker-compose.yml`).
3. **Cài trust chứng chỉ trên các máy tham gia Pilot** (self-signed): import `adaptive-cert.pem` vào Trusted Root của Windows/macOS/Linux của từng máy (hoặc trình duyệt chấp nhận cảnh báo).
4. Không mở cổng `5005` (backend) ra mạng công cộng/LAN.
5. Cập nhật `.env`:
   - `FRONTEND_BASE_URL=https://adaptive-dashboard.local`
   - `SECURITY_ENFORCE_HTTPS=true`
   - `SECURITY_ENABLE_HSTS=true`
   - `CORS_ALLOWED_ORIGINS=https://adaptive-dashboard.local`
6. Kiểm chứng bằng DevTools trên máy đã trust cert: `http://adaptive-dashboard.local` → redirect `https://`; cookie `adaptive_access_token` có `HttpOnly` + `Secure` + `SameSite=Lax`; response có `Strict-Transport-Security`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`.

## 6. XÁC MINH LẠI TOÀN BỘ SAU ROT-01 (checklist)

| # | Hạng mục xác minh | Cách thực hiện |
| :-: | :--- | :--- |
| 1 | Backend build | `dotnet build backend/AdaptiveDashboard.sln` → 0 errors |
| 2 | Test suite | 92/92 PASS trên isolated test DB (`adaptive_dashboard_test_isolated` @ 127.0.0.1:5443) — không chạm live DB |
| 3 | Compose config | `docker compose config -q` VALID; `JWT_SECRET`/`POSTGRES_PASSWORD` fail-fast khi trống |
| 4 | Stack khỏe | `docker compose up -d` → cả 3 service healthy; `GET /api/health` = 200 |
| 5 | Đăng nhập thật | Admin: login + 2FA OTP thành công bằng mật khẩu mới; member: login bình thường |
| 6 | Khóa cũ vô hiệu | JWT cấp trước rotate bị reject (đăng nhập lại bắt buộc) |
| 7 | Rate limit/P1-04 | Gửi > ngưỡng request → 429 + `Retry-After` + JSON; `/api/health` không bao giờ 429 |
| 8 | TLS | Mục 5.5 ở trên |
| 9 | `.env` cuối cùng | `ADMIN_PASSWORD=` trống; 0 giá trị cũ/placeholder; `.env` không bị Git theo dõi |
| 10 | SQL backup | Đã di chuyển/xóa theo quyết định SEC-15; `git status` sạch dấu vết backup |

---

## 7. QUYẾT ĐỊNH ĐÃ CHỐT (2026-12-09)

1. **Thực thi ROT-01:** người vận hành **tự chạy theo runbook này**; Claude xác minh lại toàn bộ sau khi hoàn tất.
2. **TLS:** **chứng chỉ tự ký nội bộ** cho Pilot (xem mục 5).
3. **2 file SQL backup:** **di chuyển ra ngoài repo** (lệnh bên dưới — do bạn chạy):
   ```bash
   mkdir -p /c/Backups/AdaptiveDashboard/sql-backups
   mv backend/backup_adaptive_dashboard_db.sql backend/backup_pre_cleanup.sql /c/Backups/AdaptiveDashboard/sql-backups/
   ```
   Sau khi di chuyển, tôi sẽ xác minh `git status` + `.gitignore` + `docker compose config` không bị ảnh hưởng.
4. **Secret mới:** bạn tự sinh (JWT 48 bytes base64; POSTGRES ≥ 20 ký tự; Admin ≥ 12 ký tự) — không gửi qua chat. **Khuyến nghị tự chạy trực tiếp, không dùng `!` cho lệnh chứa secret.**

## 8. KẾT LUẬN TRẠNG THÁI

- **Đã sẵn sàng code-side 100%:** SEC-13, P1-04, P1-05, SEC-15 đều PASS; ROT-01 không cần thêm thay đổi mã nguồn nào — chỉ còn thao tác vận hành.
- **Trạng thái ROT-01 hiện tại: CHỜ PHÊ DUYỆT & GIÁ TRỊ SECRET MỚI TỪ NGƯỜI VẬN HÀNH.**
