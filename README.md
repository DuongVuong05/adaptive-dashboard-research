# Adaptive Dashboard Research

## 1. Giới thiệu
Nghiên cứu và xây dựng cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác người dùng (**Role-aware Hybrid Weighted Ranking**).

## 2. Công nghệ sử dụng
- **Frontend:** React 19 + TypeScript + Vite + Nginx Reverse Proxy
- **Backend:** ASP.NET Core Web API (.NET 10)
- **Database:** PostgreSQL 16
- **Data & Evaluation Pipeline:** Python 3.10+ (psycopg2, pandas, numpy, scipy)
- **Containerization:** Docker & Docker Compose (Isolated IPAM `10.88.0.0/24`)

## 3. Các điều kiện thực nghiệm và thuật toán xếp hạng
- **D0 (Fixed Dashboard):** Bố cục tham chiếu cố định theo danh mục widget, khóa kéo thả, không thích ứng.
- **D1 (Role-based Dashboard):** Bố cục chuẩn được cấu hình ưu tiên theo vai trò (`LEADERSHIP`, `LECTURER`, `STUDENT`).
- **D2 (Role + Behavior Adaptive Dashboard):** Bố cục thích ứng dựa trên hồ sơ sở thích (hành vi ngầm định + phản hồi tường minh), hỗ trợ Xem trước (Preview), Giải thích (Explanation ON/OFF), Chấp nhận (Accept) và Hoàn tác (Undo).
- **Thuật toán xếp hạng đã triển khai thực tế (`RecommendationEngineService`):**
  - **Role-aware Hybrid Weighted Ranking (`A3`, mặc định):** $S(u,w) = 0.4R + 0.4I + 0.2E$ (40% vai trò, 40% hành vi ngầm định, 20% phản hồi tường minh).
  - **Cấu hình Ablation (`A0–A3`):** `A0` (Role only), `A1` (Role + Implicit), `A2` (Role + Explicit), `A3` (Role + Implicit + Explicit).
  - **Các biến thể đối chứng:** `POPULARITY` (độ phổ biến theo vai trò) và `RECENCY_AWARE` (suy giảm theo thời gian với half-life 7 ngày).
  - *(Lưu ý minh bạch: Các mô hình chuỗi học sâu như `SASRec` / `Role-aware SASRec` / Transformer **chưa được triển khai** trong mã nguồn hiện tại và chỉ là hướng nghiên cứu mở rộng.)*

## 4. Các vai trò người dùng
- **Quản trị viên (`ADMIN`):** Quản lý tài khoản nghiên cứu, phân quyền và import dữ liệu (tài khoản khởi tạo qua biến môi trường `ADMIN_EMAIL` / `ADMIN_PASSWORD`, không có mật khẩu mặc định).
- **Lãnh đạo (`LEADERSHIP`):** Dashboard phân tích học vụ cấp khoa (`W01–W04`, `W14–W15`) và bảng tổng hợp nghiên cứu M10.
- **Giảng viên (`LECTURER`):** Dashboard quản lý lớp học phần (`W05–W09`, `W14–W15`).
- **Sinh viên (`STUDENT`):** Dashboard học tập cá nhân (`W10–W15`) & thực nghiệm khảo sát SUS/Raw NASA-TLX/Trust.
*(Lưu ý bảo mật: Toàn bộ tài khoản demo đã bị vô hiệu hóa; môi trường thực nghiệm sử dụng tài khoản nghiên cứu độc lập.)*

---

## 5. Hướng dẫn triển khai bằng Docker Compose

### 5.1. Chuẩn bị môi trường
1. Cài đặt và bật **Docker Desktop**.
2. Tạo file cấu hình môi trường `.env` từ mẫu:
   ```bash
   cp .env.example .env
   ```
*(Kiểm tra các biến `POSTGRES_PASSWORD`, `JWT_SECRET` trong `.env` nếu cần đổi mật khẩu).*

### 5.2. Cấu hình Cổng & Mạng (Tránh xung đột đa dự án)
| Service | Host Port | Container Port | Giao tiếp nội bộ (Docker DNS) |
| :--- | :---: | :---: | :--- |
| **Frontend (Nginx + React SPA)** | `3005` | `3000` | `http://frontend:3000` |
| **Backend (ASP.NET Core .NET 10)** | `5005` | `5000` | `http://backend:5000` |
| **PostgreSQL 16 Database** | `5442` | `5432` | `db:5432` |
| **Docker Bridge Network** | — | — | `adaptive_dashboard_network` (`10.88.0.0/24`) |

### 5.3. Khởi chạy toàn bộ hệ thống
Khởi chạy đồng thời Database, Backend API và Frontend:
```bash
docker compose up -d --build
```

### 5.4. Địa chỉ truy cập
- **Frontend Web UI:** [http://localhost:3005](http://localhost:3005)
- **Backend API Health Check:** [http://localhost:5005/api/health](http://localhost:5005/api/health)
- **Database PostgreSQL (Host):** `localhost:5442` (`Database: adaptive_dashboard_db`)

### 5.5. Chạy Pipeline dữ liệu thực nghiệm (Tùy chọn)
Pipeline Python chỉ chạy khi cần xử lý dữ liệu nghiên cứu, không chạy tự động khi khởi động hệ sinh thái:
```bash
# Chạy pipeline trích xuất và chuẩn bị dataset đánh giá P8
docker compose --profile tools run --rm ai-service
```

### 5.6. Dừng hệ thống an toàn
```bash
# Dừng container nhưng BẢO LƯU TOÀN BỘ DỮ LIỆU trong volume
docker compose down

# CẢNH BÁO: TUYỆT ĐỐI KHÔNG dùng cờ -v nếu không muốn xóa sạch database
# docker compose down -v  <-- KHÔNG DÙNG CỜ NÀY
```
