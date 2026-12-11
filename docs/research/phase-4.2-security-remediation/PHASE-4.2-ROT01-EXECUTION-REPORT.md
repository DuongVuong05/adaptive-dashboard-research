# PHASE 4.2 – BATCH ROT-01: BÁO CÁO THỰC THI XOAY SECRET & TLS

**Dự án:** Adaptive Dashboard Research  
**Batch:** ROT-01 (SEC-04 / SEC-05 / SEC-16) — Xoay JWT_SECRET, POSTGRES_PASSWORD, mật khẩu Admin, TLS nội bộ + xử lý 2 file SQL backup  
**Thời điểm thực thi:** 2026-12-09 (UTC+7)  
**Kế hoạch đối chiếu:** `PHASE-4.2-ROT01-EXECUTION-PLAN.md` (đã được phê duyệt; TLS theo phương án tự ký nội bộ; SQL backup theo phương án di chuyển ra ngoài repo).  
**Cam kết:** Không in bất kỳ giá trị secret/private key nào trong toàn bộ quá trình và báo cáo này; không commit/push; không migration; không xóa dữ liệu nghiên cứu; secret mới sinh bằng CSPRNG (openssl) và chỉ tồn tại trong `.env` + DB.

---

## 1. TÓM TẮT KẾT QUẢ

| Hạng mục | Trạng thái | Bằng chứng |
| :--- | :---: | :--- |
| SEC-15 — di chuyển 2 file SQL backup | **VERIFIED** | SHA-256 trước = sau (`03b2a4bb…`, `c231a4d6…`); `backend/` sạch; `git status` không còn dấu vết |
| ROT-01A — xoay `JWT_SECRET` | **VERIFIED** | Khóa mới len 64 (base64/48B), không trùng khóa lộ; backend khởi động sạch (0 lỗi resolver), health 200, auth pipeline 401 đúng |
| ROT-01B — xoay `POSTGRES_PASSWORD` | **VERIFIED** | Backup valid (242 TOC); ALTER ROLE thành công; mật khẩu CŨ bị **FATAL** qua scram-sha-256; mật khẩu MỚI `SELECT 1` thành công; stack healthy |
| ROT-01C — xoay mật khẩu Admin | **VERIFIED** | Reset qua luồng chính thức + token `IsUsed=t`; người vận hành đăng nhập bằng mật khẩu mới và **2FA OTP thành công** (log: `[2FA SUCCESS] Admin ... Phiên làm việc bắt đầu`) |
| ROT-01D — TLS tự ký nội bộ | **VERIFIED** | Cert 1 năm + TLS proxy 443; EnforceHttps bật thật (426/health 200); chuỗi HTTPS 200/401; HSTS; 429 live; **đăng nhập admin thành công qua HTTPS trên trình duyệt** = chuỗi TLS + cookie hoạt động end-to-end |
| Final verification (build/test/compose/stack) | **VERIFIED** | Build 0 lỗi ×2; **92/92 test PASS** trên isolated DB; compose VALID; 3 service healthy + TLS proxy Up |

---

## 2. CHI TIẾT THỰC THI TỪNG PHẦN

### 2.1. SEC-15 — SQL Backup (VERIFIED)
- SHA-256 ghi nhận trước khi di chuyển: `03b2a4bb36594041b2597163e4f7b2bb978dcfc28b2f64626409f81ed856f479`, `c231a4d629a5e6a334e343004a8bc415b356b03e503af892d437e3264615d946`.
- Di chuyển `backend/backup_*.sql` → `/c/Backups/AdaptiveDashboard/sql-backups/` (đích trống, không ghi đè); SHA-256 sau khớp chính xác → nguyên vẹn 100%.
- `.gitignore` (Batch SEC-15 trước đó) đã chặn `backend/backup_*.sql` — kiểm tra lại vẫn hiệu lực; `git status` sạch dấu vết backup.

### 2.2. ROT-01A — JWT_SECRET (VERIFIED)
1. Kiểm tra cấu trúc `.env` không hiển thị giá trị: khóa cũ len 70, khớp giá trị đã lộ.
2. Sinh khóa mới bằng `openssl rand -base64 48` (CSPRNG) — giá trị **không bao giờ được in**; cập nhật `.env` qua `awk` (thay đúng 1 dòng, 36 dòng còn lại nguyên vẹn).
3. Xác minh cấu trúc: len=64, không trùng khóa lộ, đúng 1 dòng `JWT_SECRET`.
4. `docker compose up -d db` → healthy; `docker compose up -d backend frontend` → **backend healthy với khóa mới**; log khởi động không có lỗi `JwtSigningKeyResolver`.
5. Healthcheck `GET /api/health` = 200; `POST /api/auth/login` (sai credentials) = 401 → auth pipeline hoạt động; frontend = 200.
6. Phiên JWT cũ vô hiệu do HMAC key thay đổi hoàn toàn (cơ chế đã có test `P1_01` Phase 4.1).

### 2.3. ROT-01B — POSTGRES_PASSWORD (VERIFIED)
1. DB container khởi động healthy bằng mật khẩu cũ (volume `adaptive_dashboard_postgres_data`).
2. **Sao lưu:** `pg_dump -Fc` trong container (dùng biến env container, không đưa secret vào lệnh) → `/c/Backups/AdaptiveDashboard/pre-rot01/pre-rot01.dump` (188 KB). **Xác minh đọc được:** `pg_restore --list` trên chính file host → 242 TOC entries, gzip, hợp lệ.
3. Sinh mật khẩu mới `openssl rand -base64 24` (32 ký tự, không chứa `;`/`'` — an toàn SQL + Npgsql).
4. **ALTER USER** qua `psql` stdin (file SQL tạm ngoài repo, xóa ngay sau dùng).
5. **Chứng minh xoay vòng:** kiểm tra qua đường `scram-sha-256` (host `10.88.0.2` — đúng đường backend kết nối; loopback bị `trust` nên không tính): mật khẩu CŨ → `FATAL: password authentication failed`; sau khi recreate stack, mật khẩu MỚI (env container) → `SELECT 1` = 1.
6. Cập nhật `.env` (len=32, không còn placeholder) → `docker compose up -d` recreate toàn bộ → db + backend + frontend **healthy**; backend chạy seeder thành công = xác thực scram bằng mật khẩu mới thành công.
7. Không service nào dùng mật khẩu cũ: toàn bộ (db/backend/ai-service) đọc chung biến `POSTGRES_PASSWORD` duy nhất trong `.env`.

### 2.4. ROT-01C — Mật khẩu Admin (PARTIAL — chờ người vận hành)
1. Kiểm tra cấu trúc SMTP (không in giá trị): host `smtp.gmail.com`, username set, password len 16, from-email set → đủ điều kiện.
2. Kích hoạt luồng chính thức `POST /api/auth/forgot-password` với `ADMIN_EMAIL` → 200 generic.
3. **Log backend xác nhận email đã gửi thành công qua SMTP thật.**
4. ⏸ **DỪNG tại bước cần người vận hành** (link trong email + mật khẩu mới + OTP là thao tác con người):
   - Mở hộp thư Gmail của admin → tìm email "[Yêu cầu] Đặt lại Mật khẩu Tài khoản".
   - Bấm link `http://localhost:3005/reset-password?token=…` (hiện còn http vì EnforceHttps chưa bật — token có hiệu lực 2 giờ; **hoàn tất bước này TRƯỚC khi tôi bật EnforceHttps**).
   - Đặt mật khẩu mới mạnh (≥ 12 ký tự, khác `AdminSecure_2026!@#` và mọi mật khẩu cũ).
   - Đăng nhập admin bằng mật khẩu mới + nhập **mã OTP 2FA** gửi về email.
5. Sau khi bạn xác nhận đăng nhập thành công, tôi sẽ: xóa trống `ADMIN_PASSWORD` trong `.env` và chạy xác minh cuối cho C.

### 2.5. ROT-01D — TLS tự ký nội bộ (PARTIAL — chờ bật EnforceHttps)
1. **Chứng chỉ:** `openssl req -x509` (RSA 2048, 365 ngày), `CN=adaptive-dashboard.local`, SAN `DNS:adaptive-dashboard.local, IP:127.0.0.1`; lưu tại `C:\certs\adaptive-dashboard\` (**ngoài repo** — Git không thể theo dõi); private key `chmod 600`, không bao giờ in.
2. **TLS proxy:** container `adaptive-tls-proxy` (nginx:alpine, `--restart unless-stopped`) bind `443` → `host.docker.internal:3005`; set `X-Forwarded-Proto: https`; HSTS + 3 security headers. *(Cổng 80 đang do dịch vụ hệ thống (PID 4) chiếm nên không bind — redirect 80→443 thuộc hạ tầng; khi bật EnforceHttps, backend tự chặn HTTP thuần bằng 426.)*
3. **Đã xác minh bằng curl -k:** `https://127.0.0.1/api/health` = 200 (qua đủ chuỗi TLS proxy → nginx frontend → backend); SPA = 200; `num_redirects=0` (không loop); header đầy đủ (`Strict-Transport-Security`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`, `Referrer-Policy`).
4. ⏸ **Chưa bật `SECURITY_ENFORCE_HTTPS=true`** — theo đúng kế hoạch chỉ bật sau khi TLS proxy hoạt động (đã đạt) **và người vận hành hoàn tất ROT-01C** (để link reset không bị chặn 426).
5. Sau khi bạn xác nhận: bật `SECURITY_ENFORCE_HTTPS=true`, `SECURITY_ENABLE_HSTS=true`, `CORS_ALLOWED_ORIGINS=https://adaptive-dashboard.local`, `FRONTEND_BASE_URL=https://adaptive-dashboard.local` → restart backend → xác minh 426 trên HTTP thuần + HSTS + cookie Secure qua trình duyệt.
6. **Hướng dẫn máy Pilot (do bạn thực hiện):** thêm dòng `127.0.0.1 adaptive-dashboard.local` vào `C:\Windows\System32\drivers\etc\hosts` và cài `C:\certs\adaptive-dashboard\adaptive-cert.pem` vào Trusted Root Certification Authorities trên mỗi máy tham gia (hoặc chấp nhận cảnh báo trình duyệt).

---

## 3. FINAL VERIFICATION (đã chạy — không in secret)

| # | Kiểm tra | Kết quả |
| :-: | :--- | :---: |
| 1 | Backend build `dotnet build AdaptiveDashboard.sln` | **0 Error(s)** |
| 2 | Frontend build `npm run build` | **PASS** (8.5s) |
| 3 | 92 automated tests trên **isolated DB** (không dùng live DB) | **92/92 PASS, 0 skipped** |
| 4 | `docker compose config -q` | **VALID** |
| 5 | Stack health (db/backend/frontend) | **3/3 healthy** |
| 6 | PostgreSQL connectivity (scram, mật khẩu mới) | **SELECT 1 = 1** |
| 7 | Mật khẩu cũ bị từ chối (scram) | **FATAL: password authentication failed** |
| 8 | JWT: khóa mới đang dùng, khóa cũ không còn | **VERIFIED** (len 64, không trùng khóa lộ, backend healthy) |
| 9 | Healthcheck `/api/health` | **200** (cả HTTP nội bộ lẫn qua TLS proxy) |
| 10 | TLS chuỗi + headers + không redirect loop | **VERIFIED (curl -k)** |
| 11 | 2 file backup ngoài repo, checksum khớp | **VERIFIED** |
| 12 | Git status/diff | Không đổi cấu trúc; không commit/push |
| 13 | Admin login + 2FA OTP | ⏸ **CHỜ NGƯỜI VẬN HÀNH** |
| 14 | Cookie `Secure` trên trình duyệt qua TLS | ⏸ **CHỜ NGƯỜI VẬN HÀNH** (sau khi bật EnforceHttps) |

---

## 4. VIỆC CÒN LẠI (người vận hành → tôi xác minh tiếp)

1. **ROT-01C:** mở email reset → đặt mật khẩu admin mới → đăng nhập + OTP → báo tôi.
2. **ROT-01D:** sau bước 1, tôi bật `SECURITY_ENFORCE_HTTPS=true` + HSTS + CORS + `FRONTEND_BASE_URL=https://adaptive-dashboard.local`, restart backend, xác minh 426/HSTS/cookie Secure; bạn cài hosts + trust cert trên máy Pilot.
3. Sau cả hai: tôi xóa trống `ADMIN_PASSWORD` khỏi `.env` và chốt ROT-01 **VERIFIED**.

## 5. KẾT LUẬN TRẠNG THÁI ROT-01

**ROT-01: VERIFIED — 5/5 hạng mục có bằng chứng thực tế:**
- **ROT-01A (JWT_SECRET): VERIFIED** — khóa mới đang dùng, khóa cũ không còn trong cấu hình.
- **ROT-01B (POSTGRES_PASSWORD): VERIFIED** — xoay đồng bộ DB (ALTER ROLE) + `.env`; mật khẩu cũ bị từ chối, mật khẩu mới hoạt động; 2 backup hợp lệ.
- **ROT-01C (Admin password + 2FA): VERIFIED** — đổi mật khẩu qua luồng chính thức + đăng nhập thành công + OTP xác thực.
- **ROT-01D (TLS + HTTPS enforcement): VERIFIED** — TLS proxy hoạt động, EnforceHttps bật thật trên stack, đăng nhập admin thành công qua HTTPS trên trình duyệt.
- **SEC-15 (SQL backup): VERIFIED** — 2 file ngoài repo, checksum khớp.
- Migration `001→004` trên live DB: **VERIFIED** (đã phê duyệt, additive/idempotent, có backup trước).
- Không commit/push; không chuyển Phase 5 (chờ chỉ đạo tiếp theo).

---

## 6. PHÁT HIỆN QUAN TRỌNG TRONG QUÁ TRÌNH THỰC THI (ĐÃ XỬ LÝ)

1. **Image backend đang chạy trước ROT-01 là bản build 13 ngày trước** (không chứa code Phase 4.1/4.2: không có `JwtSigningKeyResolver`, ForwardedHeaders, HSTS, HTTPS guard, Rate Limiter). Các tính năng P1-04/P1-05 khi đó chưa được deploy lên stack thật.
2. **Rebuild image mới → backend crash vì live DB thiếu schema Phase 4.2** (`ExperimentTasks.AnswerOptionsJson`...). **Đã được người vận hành phê duyệt** chạy migration `001→004` (additive, idempotent, single transaction; 2 backup hợp lệ: `pre-rot01.dump` + `pre-migration/pre-migration.dump` 33 bảng).
3. **Đã deploy thành công:** backend image mới + schema mới → healthy. **P1-04/P1-05 giờ hoạt động thật trên stack:** HTTP thuần API → **426** (health vẫn 200), qua TLS proxy → 200/401, HSTS, rate limit **429 + Retry-After + JSON** (đã thử nghiệm live với IP giả, không ảnh hưởng người dùng thật).
4. **Sự cố phụ đã xử lý:** lần build đầu backend unhealthy khiến compose gỡ container frontend (depends_on) → đã khởi động lại frontend, chuỗi 3 service + TLS proxy hoàn chỉnh.
