# API Design – Thiết kế giao diện lập trình ứng dụng RESTful

## 1. Tổng quan

Tài liệu quy định chi tiết các API Endpoints của Backend ASP.NET Core Web API (.NET 10). Mọi API tuân thủ tiêu chuẩn RESTful, sử dụng định dạng JSON, kiểm tra quyền truy cập nghiêm ngặt tại Backend dựa trên JWT Claims và hỗ trợ kịch bản nghiên cứu khoa học D0/D1/D2.

Base URL: `/api`

---

## 2. Danh mục API Endpoints

### 2.1. Authentication & Danh tính (`/api/auth`)

| Method | Endpoint | Quyền | Mô tả |
|---|---|---|---|
| `POST` | `/api/auth/login` | Public | Đăng nhập bằng Username/Password. Với tài khoản Admin: trả `requiresOtp: true` + `challengeToken` (OTP gửi qua email/SMTP). |
| `POST` | `/api/auth/verify-otp` | Public | Xác thực OTP 2FA cho Admin — body `{ challengeToken, otp }` → trả `{ success, token }`. |
| `POST` | `/api/auth/resend-otp` | Public | Gửi lại OTP cho challenge hiện tại — body `{ challengeToken }`. |
| `GET` | `/api/auth/me` | Authenticated | Trích xuất thông tin người dùng hiện tại từ Claims. |
| `POST` | `/api/auth/switch-role` | Authenticated | Chuyển đổi vai trò làm việc đang kích hoạt (nếu có nhiều vai trò hợp lệ). |
| `POST` | `/api/auth/consent` | Authenticated | Cập nhật đồng thuận thu thập dữ liệu nghiên cứu — body `{ consent: bool }`; trả `researchConsent`/`researchConsentAt`. Cổng đạo đức: khi `false`, `/api/interactions` bỏ qua ghi nhận (`consentSkipped`). |
| `GET` | `/api/auth/invitation-details` | Public | Xem chi tiết lời mời kích hoạt tài khoản — query `token`. |
| `POST` | `/api/auth/accept-invitation` | Public | Kích hoạt tài khoản thành viên — body `{ token, password, confirmPassword }`. |
| `GET` | `/api/auth/verify-email` | Public | Xác thực email bằng token (query `token` — tương đương xem invitation-details). |
| `POST` | `/api/auth/forgot-password` | Public | Yêu cầu đặt lại mật khẩu — body `{ email }`. |
| `POST` | `/api/auth/reset-password` | Public | Đặt lại mật khẩu — body `{ token, newPassword, confirmPassword }`. |
| `POST` | `/api/auth/resend-verification` | Public | Gửi lại email xác thực — body `{ email }`. |
| `POST` | `/api/auth/logout` | Authenticated | Thu hồi token (ITokenRevocationService). |

> **Quản lý tài khoản (`/api/admin/accounts` — chỉ `ADMIN`):** `GET /` (danh sách), `POST /` (tạo thành viên — body `{ fullName, email, role, department?, userCode?, studentCode? }`, trả 201 + gửi thư mời), `GET /{id}`, `PUT /{id}`, `DELETE /{id}`, `POST /{id}/resend-invitation`, `POST /{id}/revoke-invitation`, `POST /test-email`.

### 2.2. Dashboard & Layouts (`/api/dashboard`)

| Method | Endpoint | Quyền | Mô tả |
|---|---|---|---|
| `GET` | `/api/dashboard/widgets` | Authenticated | Lấy danh sách 15 widget theo quyền của vai trò hiện tại |
| `GET` | `/api/dashboard/layout?mode={D0\|D1\|D2}` | Authenticated | Lấy bố cục Dashboard theo chế độ nghiên cứu |
| `PUT` | `/api/dashboard/layout` | Authenticated | Cập nhật vị trí, kích thước widget (chỉ áp dụng ở D2) |
| `POST` | `/api/dashboard/layout/undo` | Authenticated | Hoàn tác bố cục về phiên bản cha trước đó (`ParentLayoutId`) |
| `POST` | `/api/dashboard/layout/reset` | Authenticated | Khôi phục bố cục chuẩn mặc định theo vai trò (D1) |

### 2.3. Thu thập tương tác hành vi (`/api/interactions`)

| Method | Endpoint | Quyền | Mô tả |
|---|---|---|---|
| `POST` | `/api/interactions/events` | Authenticated | Ghi nhận 1 sự kiện hành vi (`VIEW`, `CLICK`, `FILTER`, `PIN`, `HIDE`) |
| `POST` | `/api/interactions/batch` | Authenticated | Ghi nhận danh sách sự kiện hàng loạt (giảm tải mạng) |
| `GET` | `/api/interactions/history` | Authenticated | Lấy nhật ký tương tác gần đây phục vụ minh chứng nghiên cứu |

### 2.4. Sở thích & Phản hồi (`/api/preferences` & `/api/widgets`)

| Method | Endpoint | Quyền | Mô tả |
|---|---|---|---|
| `GET` | `/api/preferences/me` | Authenticated | Lấy hồ sơ sở thích $P(u,w)$ của người dùng hiện tại |
| `POST` | `/api/widgets/{id}/feedback` | Authenticated | Ghi nhận phản hồi trực tiếp (Rating 1–5, Like/Dislike) |

### 2.5. Đề xuất thích ứng (`/api/recommendations`)

| Method | Endpoint | Quyền | Mô tả |
|---|---|---|---|
| `GET` | `/api/recommendations` | Authenticated | Lấy danh sách widget được đề xuất xếp hạng cho D2 kèm `Explanation` |
| `POST` | `/api/recommendations/{id}/accept` | Authenticated | Chấp nhận đề xuất widget, sinh phiên bản bố cục mới |
| `POST` | `/api/recommendations/{id}/reject` | Authenticated | Từ chối đề xuất widget |

### 2.6. Quản lý phiên thực nghiệm (`/api/experiments`)

| Method | Endpoint | Quyền | Mô tả |
|---|---|---|---|
| `POST` | `/api/experiments/sessions` | Authenticated | Khởi tạo phiên thực nghiệm cho mã người tham gia ẩn danh (`EXP_Pxxx`) |
| `GET` | `/api/experiments/tasks` | Authenticated | Lấy danh sách tác vụ đánh giá (T1, T2, T3, T4) theo vai trò |
| `POST` | `/api/experiments/results` | Authenticated | Ghi nhận kết quả tác vụ: thời gian (DurationMs), click count, hoàn thành |
| `GET` | `/api/experiments/metrics` | Admin / Researcher | Xuất toàn bộ dữ liệu thực nghiệm dạng JSON/CSV phục vụ phân tích Python |

---

## 3. Cấu trúc dữ liệu chi tiết (DTOs)

### 3.1. Request: Ghi nhận sự kiện hành vi
```json
{
  "widgetId": "81000000-0000-0000-0000-000000000001",
  "actionType": "FILTER",
  "sessionId": "a0000000-0000-0000-0000-000000000001",
  "dashboardMode": "D2",
  "dwellTimeMs": 3500,
  "clientSequence": 12,
  "metadata": "{\"filterApplied\": \"semester_2_2024\"}"
}
```

### 3.2. Response: Danh sách đề xuất thích ứng kèm giải thích
```json
{
  "userId": "20000000-0000-0000-0000-000000000003",
  "mode": "D2",
  "recommendations": [
    {
      "id": "91000000-0000-0000-0000-000000000001",
      "widgetId": "80000000-0000-0000-0000-000000000006",
      "widgetCode": "W06",
      "widgetName": "Tỷ lệ nộp bài",
      "score": 0.88,
      "rank": 1,
      "explanation": "Được ưu tiên do bạn đã lọc dữ liệu và tương tác 5 lần trong các phiên gần đây (+2.0/lần)",
      "status": "PENDING"
    }
  ]
}
```

### 3.3. Request: Lưu kết quả tác vụ thực nghiệm
```json
{
  "sessionId": "71000000-0000-0000-0000-000000000001",
  "taskId": "72000000-0000-0000-0000-000000000001",
  "taskCode": "T1",
  "dashboardCondition": "D2",
  "durationMs": 8420,
  "clickCount": 3,
  "isCompleted": true,
  "isSuccessful": true
}
```
