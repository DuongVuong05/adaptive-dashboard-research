# PHASE 4.3C – STEP 1D: READ-ONLY NGINX DYNAMIC DNS REVIEW REPORT

**Dự án:** Adaptive Dashboard Research  
**Thời điểm kiểm toán:** 2026-12-10 13:28–13:32 (UTC+7)  
**Phạm vi:** Kiểm toán READ-ONLY cấu hình `frontend/nginx.conf` và xác minh tính đúng đắn của phương án DNS động đề xuất ở STEP 1B (kèm kiểm thử `nginx -t` + định tuyến URI trong container `nginx:alpine` cô lập, không tác động bất kỳ container đang chạy nào).

---

## 1. Cấu hình hiện tại (Đã xác minh thực tế)

### 1.1. Tệp `frontend/nginx.conf` (duy nhất trong repo)
- **Tệp thực tế:** `frontend/nginx.conf` (được copy vào `/etc/nginx/conf.d/default.conf` trong `frontend/Dockerfile:27`, chạy trên `nginx:alpine` — hiện tại `nginx/1.31.6`).
- **Khối `location /api/` hiện tại (dòng 27–45):**
  ```nginx
    location /api/ {
        proxy_pass http://backend:5000/api/;
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection 'upgrade';
        proxy_set_header Host $http_host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        set $forwarded_proto $http_x_forwarded_proto;
        if ($forwarded_proto = '') {
            set $forwarded_proto $scheme;
        }
        proxy_set_header X-Forwarded-Proto $forwarded_proto;
        proxy_cache_bypass $http_upgrade;
        proxy_read_timeout 60s;
        proxy_connect_timeout 10s;
    }
  ```

### 1.2. Đối chiếu Docker Compose, Service Name, Port & Docker DNS
- **Service name (`docker-compose.yml:33`):** `backend` (`container_name: adaptive_dashboard_backend`).
- **Port nội bộ backend (`docker-compose.yml:43`):** `ASPNETCORE_URLS: http://+:5000` (khớp `5000` trong `proxy_pass`).
- **Network (`docker-compose.yml:154–162`):** `adaptive_dashboard_network` (bridge IPv4-only, subnet `10.88.0.0/24`, gateway `10.88.0.1`).
- **DNS bên trong `adaptive_dashboard_frontend` (xác minh trực tiếp):**
  - `/etc/resolv.conf`: `nameserver 127.0.0.11`, `options ndots:0`.
  - `nslookup backend 127.0.0.11` → `Server: 127.0.0.11:53`, `Name: backend`, `Address: 10.88.0.3`.
- **Frontend API base URL (`frontend/Dockerfile:15` & `frontend/src/api/client.ts:26`):** `VITE_API_BASE_URL=/api` — mọi request API của SPA đi qua tiền tố `/api/`.

---

## 2. Phân tích rủi ro kỹ thuật (6 điểm bắt buộc)

### 2.1. Vì sao `proxy_pass http://backend:5000/api/;` gặp lỗi khi IP container thay đổi
- Trong Nginx Open Source, khi `proxy_pass` chứa **hostname tĩnh** (không có biến Nginx), Nginx gọi phân giải DNS **đúng 1 lần duy nhất lúc khởi động/reload master process** và lưu cứng địa chỉ IPv4 nhận được (`10.88.0.3:5000`) vào cấu trúc upstream trong bộ nhớ.
- Khi `adaptive_dashboard_backend` được recreate/deploy lại và IPAM của Docker cấp IP mới (ví dụ `10.88.0.5`), container `adaptive_dashboard_frontend` vẫn tiếp tục kết nối tới IP cũ `10.88.0.3:5000` → lỗi `connect() failed` / timeout → trả **`502 Bad Gateway` / `504 Gateway Timeout`** vĩnh viễn cho mọi `/api/*` cho tới khi `frontend` bị restart hoặc reload.
- Ngoài ra, nếu tại thời điểm `frontend` khởi động mà tên `backend` tạm thời chưa phân giải được, Nginx dùng hostname tĩnh sẽ thoát lỗi ngay lúc startup (`host not found in upstream "backend"`).

### 2.2. Tác dụng chính xác của `resolver 127.0.0.11 valid=10s ipv6=off;`
- **`127.0.0.11`:** Địa chỉ Docker Engine embedded DNS nội bộ trên user-defined bridge network (đã xác minh trùng khớp 100% với `/etc/resolv.conf` và `nslookup` bên trong `adaptive_dashboard_frontend`).
- **`valid=10s`:** Ghi đè TTL phản hồi DNS để Nginx chỉ cache IP trong tối đa **10 giây**. Đây là tham số cực kỳ quan trọng vì Docker embedded DNS mặc định trả TTL `600s` (10 phút) cho tên service; nếu thiếu `valid=10s`, Nginx sẽ giữ IP cũ suốt 10 phút sau khi recreate `backend`.
- **`ipv6=off`:** Mạng `adaptive_dashboard_network` là IPv4-only (`10.88.0.0/24`). Tắt tra cứu bản ghi `AAAA` tránh trễ hoặc lỗi không cần thiết trên môi trường không có IPv6.
- **Điều kiện kích hoạt:** Chỉ thị `resolver` **hoàn toàn bị bỏ qua** nếu `proxy_pass` vẫn viết dạng tĩnh `http://backend:5000/api/;` — nó **chỉ có hiệu lực** khi `proxy_pass` chứa biến.

### 2.3. Kiểm tra cách sử dụng biến `$backend_upstream`
- Khai báo `set $backend_upstream http://backend:5000;` kết hợp `proxy_pass $backend_upstream;` buộc Nginx sử dụng module `resolver` để phân giải lại `backend` mỗi khi hết hạn `10s`.
- Đặt `set $backend_upstream` và `resolver` ngay trong `location /api/` giới hạn đúng phạm vi API proxy (không ảnh hưởng `location /` phục vụ file tĩnh SPA).
- Không cần khai báo khối `upstream {}` (trên Nginx Open Source, khối `upstream` tĩnh cũng chỉ phân giải DNS 1 lần lúc khởi động, không hỗ trợ cờ `resolve` động của Nginx Plus).

### 2.4. Xác minh cấu trúc URI khi chuyển từ static `proxy_pass` sang variable-based `proxy_pass`
| Khía cạnh | Static `proxy_pass http://backend:5000/api/;` (Hiện tại) | Variable `set $backend_upstream http://backend:5000; proxy_pass $backend_upstream;` (Đề xuất) | Anti-pattern CẦN TRÁNH (`proxy_pass $backend_upstream/api/;`) |
| :--- | :--- | :--- | :--- |
| Quy tắc Nginx (`ngx_http_proxy_module`) | Có phần URI `/api/` → chuẩn hóa URI, thay tiền tố `/api/` bằng `/api/` rồi nối phần còn lại + query string | Biến **không có phần URI** → chuyển nguyên vẹn **`$request_uri`** gốc (gồm `/api/...`, query string, percent-encoding) sang `http://backend:5000` | Biến **kèm phần URI `/api/`** → Nginx **thay toàn bộ request URI** thành đúng chuỗi `/api/`, **cắt mất mọi path con → 404 toàn bộ API!** |
| `GET /api/health` | `/api/health` | `/api/health` (**giống hệt**) | `/api/` (**LỖI 404**) |
| `GET /api/experiments/metrics?format=csv&dataset=results&phase=PILOT` | `/api/experiments/metrics?format=csv&dataset=results&phase=PILOT` | `/api/experiments/metrics?format=csv&dataset=results&phase=PILOT` (**giống hệt**) | `/api/` (**LỖI 404**) |
| `POST /api/experiments/sessions/{id}/d2-stage/freeze` | `/api/experiments/sessions/{id}/d2-stage/freeze` | `/api/experiments/sessions/{id}/d2-stage/freeze` (**giống hệt**) | `/api/` (**LỖI 404**) |
| Percent-encoding (`?q=Nguyen%20Van%20A&tag=a%2Fb`) | Chuẩn hóa rồi mã hóa lại | Giữ nguyên `$request_uri` gốc (**an toàn hơn cho ASP.NET Core routing**, tránh decode kép `%2F`) | `/api/` (**LỖI 404**) |
| Tương tác với `if ($forwarded_proto = '')` trong cùng `location /api/` | Hoạt động bình thường | **Đã kiểm chứng thực tế trên `nginx/1.31.6`:** hoạt động chính xác ở cả 2 nhánh (có và không có header `X-Forwarded-Proto: https`) | — |

### 2.5. Phân tích WebSocket / SignalR / SSE
- Quét toàn bộ mã nguồn `backend/AdaptiveDashboard.Backend/**/*.cs` và `frontend/src/**/*.{ts,tsx}` cho các mẫu `UseWebSockets`, `MapHub`, `AddSignalR`, `new WebSocket`, `EventSource`, `wss://`: **`0` kết quả** — hệ thống hiện tại **không sử dụng WebSocket/SignalR/SSE**.
- Các dòng hiện có (`proxy_http_version 1.1;`, `proxy_set_header Upgrade $http_upgrade;`, `proxy_set_header Connection 'upgrade';`) vẫn tương thích hoàn toàn với `proxy_pass $backend_upstream;` và đã được kiểm chứng giữ nguyên header `Upgrade: websocket` + `Connection: upgrade` trong test cô lập.
- *(Ghi chú cải tiến tùy chọn mức thấp cho tương lai: dòng `proxy_set_header Connection 'upgrade';` hiện gửi `Connection: upgrade` trên cả request HTTP thường; Kestrel đã và đang xử lý bình thường nên không cần mở rộng phạm vi sửa sang khối `map` ở `http {}` lúc này để giữ diff tối thiểu 3 dòng.)*

---

## 3. Unified Diff đề xuất hoàn chỉnh (CHƯA ÁP DỤNG)

```diff
--- a/frontend/nginx.conf
+++ b/frontend/nginx.conf
@@ -25,7 +25,9 @@ server {
 
     # Reverse proxy: forward /api/* requests to internal backend service via Docker DNS
     location /api/ {
-        proxy_pass http://backend:5000/api/;
+        resolver 127.0.0.11 valid=10s ipv6=off;
+        set $backend_upstream http://backend:5000;
+        proxy_pass $backend_upstream;
         proxy_http_version 1.1;
         proxy_set_header Upgrade $http_upgrade;
         proxy_set_header Connection 'upgrade';
```

---

## 4. Kết quả kiểm thử cô lập (Không tác động container đang chạy)

Tất cả kiểm thử chạy bằng container tạm `docker run --rm --network none` trên image `nginx:alpine` (`nginx/1.31.6`, đã có sẵn trên máy) với cấu hình đặt trong thư mục scratch riêng (tuyệt đối không sửa `frontend/nginx.conf` hay container nào).

### 4.1. Kiểm tra cú pháp `nginx -t` trên bản đề xuất đầy đủ
- **Lệnh:** `docker run --rm --network none -v "<scratch>/nginx_proposed.conf:/etc/nginx/conf.d/default.conf:ro" nginx:alpine nginx -t`
- **Exit code:** **`0`**
- **Output:**
  ```text
  nginx: the configuration file /etc/nginx/nginx.conf syntax is ok
  nginx: configuration file /etc/nginx/nginx.conf test is successful
  ```
- **Ghi nhận thêm:** `nginx -t` vượt qua ngay cả trong `--network none` (không có DNS cho `backend`), xác nhận container `frontend` mới sẽ không bị crash startup nếu `backend` tạm thời chưa phân giải được.

### 4.2. Kiểm thử định tuyến URI, Query String, `X-Forwarded-Proto` và WebSocket Headers
Chạy `nginx/1.31.6` tạm trong `--network none` với mock upstream cổng `5000` phản hồi lại chính xác `$request_uri`, `$uri`, `$args`, `$http_host`, `$http_x_forwarded_proto`, `$http_upgrade`, `$http_connection`:

| Case | Request gửi vào `:3000` | Kết quả upstream nhận tại `:5000` | Trạng thái |
| :--- | :--- | :--- | :---: |
| 1. Plain HTTP health (kích hoạt nhánh `if ($forwarded_proto = '')`) | `GET /api/health` | `UPSTREAM_REQUEST_URI=/api/health \| XFP=http \| HOST=127.0.0.1:3000` (HTTP `200`) | **PASS** |
| 2. HTTPS sau TLS proxy (nhánh giữ nguyên `X-Forwarded-Proto`) | `GET /api/health` + `X-Forwarded-Proto: https` | `UPSTREAM_REQUEST_URI=/api/health \| XFP=https \| HOST=127.0.0.1:3000` (HTTP `200`) | **PASS** |
| 3. Query string M10 CSV | `GET /api/experiments/metrics?format=csv&dataset=results&phase=PILOT` + `XFP: https` | `UPSTREAM_REQUEST_URI=/api/experiments/metrics?format=csv&dataset=results&phase=PILOT \| ARGS=format=csv&dataset=results&phase=PILOT \| XFP=https` (HTTP `200`) | **PASS** |
| 4. Nested REST path (Freeze D2) | `GET /api/experiments/sessions/11111111-2222-3333-4444-555555555555/d2-stage/freeze` | `UPSTREAM_REQUEST_URI=/api/experiments/sessions/11111111-2222-3333-4444-555555555555/d2-stage/freeze` (HTTP `200`) | **PASS** |
| 5. Percent-encoded query | `GET /api/users/search?q=Nguyen%20Van%20A&tag=a%2Fb` | `UPSTREAM_REQUEST_URI=/api/users/search?q=Nguyen%20Van%20A&tag=a%2Fb` (HTTP `200`) | **PASS** |
| 6. WebSocket upgrade headers | `GET /api/ws-check` + `Upgrade: websocket` + `Connection: upgrade` | `UPSTREAM_REQUEST_URI=/api/ws-check \| UPGRADE=websocket \| CONN=upgrade` (HTTP `200`) | **PASS** |

---

## 5. Kết luận đánh giá

### **KẾT LUẬN: PASS** *(Phương án unified diff 3 dòng cho `frontend/nginx.conf` đã được xác minh chính xác về cú pháp `nginx -t`, giữ nguyên 100% URI/query/header/WebSocket routing, và giải quyết triệt để rủi ro DNS cache / HTTP 502 khi recreate container backend về sau).*

- **Lưu ý thực thi ở bước triển khai:**
  - Nếu được phê duyệt áp dụng diff 3 dòng vào `frontend/nginx.conf` **trước STEP 2 (BUILD)**, image `frontend` mới sẽ có cơ chế DNS động ngay từ lần deploy ở STEP 5.
  - Riêng trong cửa sổ chuyển tiếp **giữa STEP 4 (deploy `backend` mới) và STEP 5 (deploy `frontend` mới)**, container `frontend` *đang chạy cũ* vẫn dùng cấu hình tĩnh cũ — nên sau khi STEP 4 đạt healthcheck, cần tiến hành STEP 5 sớm để hoàn tất chuyển đổi sang `frontend` mới có DNS động.

---

### Xác nhận tuân thủ giới hạn READ-ONLY
- Không sửa `frontend/nginx.conf` hay `docker-compose.yml`.
- Không build, không deploy, không restart/reload/recreate bất kỳ container nào.
- Không ghi Live DB, không thực hiện thao tác Git.

**Đang DỪNG sau STEP 1D — chờ phê duyệt của người dùng.**
