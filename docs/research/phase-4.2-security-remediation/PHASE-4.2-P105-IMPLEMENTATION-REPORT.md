# PHASE 4.2 – BATCH P1-05: RATE LIMITING — BÁO CÁO NGHIỆM THU

**Dự án:** Adaptive Dashboard Research  
**Batch:** P1-05 (B-05 / SEC-08) — Rate limiting cho 9 endpoint Auth, chống spam email OTP, cooldown 60s, HTTP 429 đúng hợp đồng client  
**Thời điểm thực hiện:** 2026-12-09 (UTC+7)  
**Cơ sở đối chiếu:** `PHASE-4.2-READ-ONLY-AUDIT-REPORT.md` mục 3.3 (P1-05) — triển khai đúng phương án khắc phục tối thiểu.  
**Nguyên tắc:** Không ảnh hưởng `/api/interactions/*` (dữ liệu hành vi thực nghiệm); `/api/health` không bao giờ 429; không sửa Frontend; không commit/push.

---

## 1. TÓM TẮT TRIỂN KHAI

| Hạng mục | Trước | Sau |
| :--- | :--- | :--- |
| Rate limiter | **0** cấu hình toàn repo | `AddAdaptiveRateLimiting` (built-in .NET, không NuGet mới); `RejectionStatusCode = 429`; `OnRejected` → header `Retry-After` + JSON `{ message, retryAfterSeconds }` khớp `client.ts` |
| 9 endpoint Auth ẩn danh | Không giới hạn | Gắn 3 policy theo bảng dưới |
| Cooldown email | Không có | `forgot-password`: 60s/user — trả generic 200 **không gửi thêm email** (chống enumeration); `resend-verification`: 60s/user — trả **429** + `retryAfterSeconds` (khắc phục luôn comment L673 "Có rate limit chống spam" vốn không có thật) |
| `/api/health` | — | `.DisableRateLimiting()` — không bao giờ 429 |
| `/api/interactions/*` | — | **Không** global limiter, không policy nào gắn → không mất sự kiện hành vi |

## 2. PHÂN BỔ POLICY (theo đúng thiết kế audit)

| Policy | Ngưỡng (mặc định, điều chỉnh được) | Endpoint |
| :--- | :--- | :--- |
| `auth-login` (sliding window/IP) | 30 req / 1 phút / IP | `POST /api/auth/login` |
| `auth-email-trigger` (fixed window/IP) | 5 req / 5 phút / IP + cooldown 60s/user | `POST /api/auth/forgot-password`, `POST /api/auth/resend-verification`, `POST /api/auth/resend-otp` |
| `auth-token-verify` (fixed window/IP) | 15 req / 5 phút / IP | `POST /api/auth/verify-otp`, `POST /api/auth/reset-password`, `POST /api/auth/accept-invitation`, `GET /api/auth/invitation-details`, `GET /api/auth/verify-email` |

- Ngưỡng qua env `RateLimiting__*` (đã khai trong `docker-compose.yml` + `appsettings.json`), đủ rộng cho phòng máy NAT 24–36 người.
- `QueueLimit = 0` (từ chối ngay, không xếp hàng).
- Partition theo `RemoteIpAddress` — IP thật đảm bảo bởi `UseForwardedHeaders` (P1-04, phụ thuộc đã thỏa).
- Thứ tự middleware (Program.cs): `UseForwardedHeaders` → HSTS/HTTPS guard → `UseCors` → **`UseRateLimiter`** → `UseAuthentication` → `UseAuthorization` → `/api/health` (DisableRateLimiting) → controllers. Chặn sớm trước khi chạm DB (`OnTokenValidated`).

## 3. FILE ĐÃ THAY ĐỔI

| File | Thay đổi |
| :--- | :--- |
| `backend/AdaptiveDashboard.Backend/Security/RateLimitingExtensions.cs` | **Mới** — `RateLimitPolicies` (3 tên policy) + `AddAdaptiveRateLimiting` (429, OnRejected JSON, 3 policy) |
| `backend/AdaptiveDashboard.Backend/Program.cs` | Đăng ký `AddAdaptiveRateLimiting`; `app.UseRateLimiter()` sau `UseCors`; `/api/health` thêm `.DisableRateLimiting()` |
| `backend/AdaptiveDashboard.Backend/Controllers/AuthController.cs` | 9 attribute `[EnableRateLimiting(...)]`; cooldown 60s cho `ForgotPassword` (generic 200, không gửi email) và `ResendVerification` (429 + retryAfterSeconds) |
| `backend/AdaptiveDashboard.Backend/appsettings.json` | Mục `RateLimiting` (ngưỡng mặc định) |
| `docker-compose.yml` | Env `RateLimiting__*` (điều chỉnh không cần sửa code) |
| `backend/AdaptiveDashboard.Tests/Phase42SecurityRemediationTests.cs` | **Mới** — 6 test P1-05 (mục 4) |

## 4. KẾT QUẢ KIỂM THỬ

**`Phase42SecurityRemediationTests` — 6/6 test P1-05 PASS:**

| Test | Kết quả |
| :--- | :---: |
| `P105_RateLimit_Returns429_WithRetryAfterHeader_AndJsonContract` — vượt ngưỡng → 429 + header `Retry-After` + JSON `{message, retryAfterSeconds}` | **PASS** |
| `P105_RateLimit_TwoClientIps_UseIndependentBuckets` — 2 IP qua trusted proxy dùng 2 bucket độc lập (A bị 429 không ảnh hưởng B) | **PASS** |
| `P105_HealthEndpoint_NeverReturns429` — 12 request liên tiếp → tất cả 200 | **PASS** |
| `P105_InteractionsEndpoints_AreNotRateLimitedByAuthPolicies` — 8 request liên tiếp `POST /api/interactions/events` → luôn 401 (chưa đăng nhập), **không bao giờ 429** | **PASS** |
| `P105_ForgotPassword_Cooldown60s_SendsEmailOnlyOnce` (isolated DB) — 2 lần gọi trong 60s → đều 200 generic nhưng chỉ **1** `PasswordResetToken` được tạo (email chỉ gửi 1 lần) | **PASS** |
| `P105_ResendVerification_Cooldown60s_Returns429` (isolated DB) — lần 2 trong 60s → 429 + `retryAfterSeconds ≥ 1` | **PASS** |

- **Backend build:** 0 Error(s).
- **Regression tổng:** **92/92 PASS** (12 mới + 80 Phase 4.1/SEC-13) trên isolated DB — không phá vỡ test cũ; live DB không bị chạm.
- `docker compose config -q` → **VALID**.

## 5. GIT STATUS

Trước/sau Batch: cấu trúc `git status --short` không đổi; không `git add`/commit/push.

## 6. VẤN ĐỀ CÒN TỒN TẠI

1. Ngưỡng `auth-login` 30/phút/IP là chính sách mặc định cho phòng máy NAT; với triển khai Internet công cộng nên hạ ngưỡng qua env `RateLimiting__LoginPermitLimit` (đã hỗ trợ sẵn, không cần sửa code).
2. Cooldown email 60s kiểm tra theo thời gian của bản ghi gần nhất (không khóa cứng theo request giả mạo — kẻ tấn công không có email thật của user vẫn bị chặn bởi policy theo IP).
3. Chưa có CAPTCHA (ngoài phạm vi batch).

## 7. KẾT LUẬN: **P1-05 — PASS**
