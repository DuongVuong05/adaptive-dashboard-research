# HƯỚNG DẪN KIỂM THỬ UI THỦ CÔNG & KIỂM TRA CSV TRÊN EXCEL (`PP-06`, `PP-07`)

- **Dự án:** AdaptiveDashboardResearch
- **Mục tiêu:** Hoàn tất 2 cổng kỹ thuật thủ công cuối cùng trước khi mở tuyển 6–8 người tham gia Pilot:
  - **`PP-06`:** 4 UI Smoke Checks chưa chạy tay từ G1 (`#5`, `#7`, `#8–9`, `#10`) + xác minh `#12` telemetry flow trên trình duyệt thật.
  - **`PP-07`:** Tải và mở trực tiếp 2–3 tệp CSV M10 (`results`, `surveys`, tùy chọn `feedbacks`) bằng **Microsoft Excel** (kiểm tra hiển thị tiếng Việt UTF-8 BOM, cột `ConditionSequenceIndex`, **0 cột PII**).
- **Thời lượng dự kiến:** **~25–30 phút** (1 vòng duy nhất trên Chrome/Edge ẩn danh).
- **Nguyên tắc:** Không sửa source code, không chạy migration, không dùng tài khoản demo (`*.demo`, `DTC*`, `SYN*`).

---

## 0. ĐIỀU KIỆN TIÊN QUYẾT & CẢNH BÁO QUAN TRỌNG VỀ HTTPS / DỮ LIỆU LIVE

### 0.1. Chọn môi trường chạy thử (chọn 1 trong 2)
- **Phương án 1 — Trên Live PILOT (`https://adaptive-dashboard.local`, nhanh nhất, kiểm chứng đúng hạ tầng thật):**
  - Hiện tại `adaptive_dashboard_backend` đang bật **`SECURITY_ENFORCE_HTTPS=true`** (mọi API ngoài `/api/health` sẽ trả **`426 Upgrade Required`** nếu truy cập HTTP trần `http://localhost:3005`).
  - Container **`adaptive-tls-proxy`** (`:443` → `3005`, gắn `X-Forwarded-Proto: https`) đã được ghi nhận ở trạng thái `Exited (0)` lúc kiểm tra `PP-04`.
  - **Trước khi mở trình duyệt**, bật lại proxy TLS:
    ```powershell
    docker start adaptive-tls-proxy
    docker ps --format "table {{.Names}}\t{{.Status}}\t{{.Ports}}"
    ```
  - Xác nhận đủ **4 container** đang chạy: `adaptive_dashboard_db`, `adaptive_dashboard_backend`, `adaptive_dashboard_frontend`, `adaptive-tls-proxy`.
  - **Cô lập dữ liệu Dry-Run:** Dùng **1 tài khoản thử riêng** (ví dụ `DRYRUN_LEC_01`, vai trò `LECTURER`, trạng thái `ACTIVE`, email đã xác thực). Sau khi tạo tài khoản, **bấm nút `Cấp dữ liệu TN`** trên dòng tài khoản ở màn hình `Quản lý tài khoản` (Admin) để cấp 5 học phần benchmark, 3 SV nguy cơ và 3 buổi lịch dạy `W09`. **Tuyệt đối không dùng chung** với 6–8 tài khoản `PILOT_*` thật và **ghi chú loại phiên `DRYRUN_LEC_01` khỏi mẫu Pilot** trong Attrition Log (hiện Live DB có `0` phiên `PILOT`).
- **Phương án 2 — Trên môi trường tách biệt `adaptive-e2e` (giữ Live DB 0 phiên `PILOT`):**
  - Khởi động theo [docker-compose.e2e.yml](../../docker-compose.e2e.yml) (luôn có cờ `-p adaptive-e2e`), truy cập `http://localhost:3006`, xóa sạch volume `adaptive_dashboard_e2e_*` sau khi chụp màn hình bằng chứng.

### 0.2. Chuẩn bị trình duyệt
- Mở **1 cửa sổ Chrome/Edge Profile cô lập (Incognito/Guest)**, tắt mọi ad-blocker/extension, mở sẵn **DevTools (`F12` → tab `Network` & `Console`)** để kiểm tra 0 lỗi 500 / 426 / unhandled exception.
- Chuẩn bị thư mục lưu ảnh chụp bằng chứng (ví dụ `docs/evidence/pre-pilot-smoke-20261223/` — **không lưu ảnh chứa email/họ tên thật lên Git**).

---

## 1. KỊCH BẢN 4 UI SMOKE CHECKS + TELEMETRY (`PP-06`, ~20 PHÚT)

Đăng nhập bằng tài khoản thử `DRYRUN_LEC_01` (`LECTURER`, `ACTIVE`).

### Bước S1 — Đồng thuận (`Consent`) & Khởi tạo phiên Pilot
1. Nếu màn hình yêu cầu đồng thuận nghiên cứu (*Informed Consent*): xác nhận đồng ý → kiểm tra API consent trả `200`.
2. Trên Header, bấm **"Thực nghiệm (T1–T4)"** → bấm **Bắt đầu phiên mới**.
3. **Kiểm tra đạt:**
   - [ ] Modal hiển thị thứ tự **4 điều kiện** do server gán tự động (`D0`, `D1`, `D2_OFF`, `D2_ON` theo 1 trong 12 block) và trạng thái `IN_PROGRESS`.
   - [ ] **Chụp ảnh #1:** Modal vừa tạo phiên.

### Bước S2 — Smoke `#5`: Khóa chế độ & Chặn Adaptive tại `D0` / `D1`
*(Thực hiện khi phiên đang ở điều kiện `D0` hoặc `D1` — nếu block bắt đầu bằng `D2`, kiểm tra Bước S2 khi tới lượt `D0`/`D1`.)*
1. Thu gọn/đóng tạm modal để quan sát Dashboard (xác nhận modal **không che khuất** khu vực làm việc khi thao tác).
2. Kiểm tra Header & Sidebar chuyển chế độ `D0 / D1 / D2`:
   - [ ] Hiển thị nhãn khóa **"🔒 Chế độ do thực nghiệm kiểm soát"** (hoặc tương đương); **không thể bấm đổi** sang mode khác.
3. Kiểm tra khu vực gợi ý (`RecommendationCard`):
   - [ ] **Không hiển thị** thẻ đề xuất thích ứng ở `D0` và `D1` (`recommendationsBlockedByExperiment: true`).
4. Quan sát thứ tự widget giữa `D0` và `D1`:
   - [ ] Bố cục mặc định `D0` (`W05, W06, W07, W08, W09, W14, W15`) và `D1` (`W08, W09, W15, W05, W06, W07, W14`) **khác nhau rõ rệt**.
5. Thực hiện đủ 4 tác vụ `T1–T4` (bấm Start → nhập đáp án → Nộp) + nộp khảo sát điều kiện (`SUS`, `NASA-TLX`, `TrustScore`) → bấm **"Sang điều kiện tiếp"**.
   - [ ] **Chụp ảnh #2:** Banner khóa chế độ ở `D0`/`D1`.

### Bước S3 — Smoke `#7`: Giai đoạn `D2 LEARNING` (Đếm ngược 180 giây)
1. Khi phiên chuyển sang lần đầu vào nhóm `D2` (`D2_OFF` hoặc `D2_ON` tùy `D2ExplanationOrder`):
   - [ ] Xuất hiện banner **"🧪 LEARNING — còn Xs"** đếm ngược từ `180s`.
   - [ ] Nút **"Khóa hồ sơ D2 → Đánh giá"** ở trạng thái **vô hiệu hóa (disabled)** suốt khi bộ đếm `> 0s`.
2. **Trong 3 phút chờ (đồng thời kiểm tra tương tác tạo hồ sơ & `#12` Telemetry):**
   - Tương tác thực tế trên ≥ 3 widget: click xem chi tiết, dùng bộ lọc (`FILTER` trên `W06`/`W07`), ghim (`PIN`), kéo-thả di chuyển (`MOVE`), thay đổi kích thước (`RESIZE`), thử bấm `LIKE` trên 1 widget.
   - Kiểm tra tab `Network`: request ghi nhận tương tác (`/api/interactions/...`) trả **`200/201`**, không lỗi `400/426/500`, có gắn `DashboardMode=D2` & `ExperimentSessionId`.
   - Kiểm tra **auto-save** khi kéo-thả/resize: reload (`F5`) xác nhận bố cục không bị mất hoặc lỗi console React 19.
3. Khi đồng hồ đếm về **`0s`**:
   - [ ] Nút **"Khóa hồ sơ D2 → Đánh giá"** tự động **sáng lên (enabled)**.
   - [ ] Bấm khóa hồ sơ → trạng thái chuyển sang `EVALUATION`, `IsProfileFrozen = true`.
   - [ ] **Chụp ảnh #3:** Banner `LEARNING` đang đếm ngược + nút disabled, và trạng thái sau khi mở khóa.

### Bước S4 — Smoke `#8` & `#9`: Cô lập giải thích `D2_OFF` vs `D2_ON`
*(Tùy `D2ExplanationOrder`, kiểm tra đúng điều kiện đang hiển thị trước rồi đến điều kiện còn lại.)*

- **Tại điều kiện `D2_OFF` (`#8`):**
  - [ ] Thẻ đề xuất **`RecommendationCard` vẫn hoạt động** (có gợi ý widget, nút **Preview / Accept / Reject / Like / Dislike** vẫn dùng được — không biến thành `D1`).
  - [ ] **Ẩn hoàn toàn lời giải thích (`RecommendationReason`)**, không hiện hộp đánh giá chất lượng lời giải thích **P7.1**, không hiện lý do cá nhân hóa trên card.
  - [ ] **Kiểm tra cảnh báo vận hành (`QD-3 E3-2`):** Ghi nhớ trên Live PILOT đóng băng, tab M5 trong `InteractionDrawer` vẫn có thể mở thủ công — xác nhận nhắc trong kịch bản hướng dẫn người tham gia **không mở `InteractionDrawer` Tab M5 trong `D2_OFF`**.
  - [ ] **Chụp ảnh #4:** `RecommendationCard` tại `D2_OFF` (không có explanation/P7.1).

- **Tại điều kiện `D2_ON` (`#9`):**
  - [ ] **`RecommendationCard` hiển thị đầy đủ lời giải thích (`RecommendationReason`)** bằng tiếng Việt có nghĩa (không rỗng, không hiện lỗi chuỗi) và hiện đầy đủ phần đánh giá **P7.1** (Usefulness / Trust).
  - [ ] **Chụp ảnh #5:** `RecommendationCard` tại `D2_ON` (đủ explanation + P7.1).

### Bước S5 — Smoke `#10`: Thao tác `Preview → Accept → Accept lần 2 → Undo`
*(Thực hiện trên 1 đề xuất ở `D2_OFF` hoặc `D2_ON` sau khi hồ sơ đã đóng băng.)*
1. Bấm **Preview** → kiểm tra giao diện xem trước thay đổi bố cục hiển thị rõ ràng, không lỗi console.
2. Bấm **Accept** → kiểm tra bố cục Dashboard cập nhật đúng, đề xuất chuyển trạng thái `ACCEPTED`.
3. Kiểm tra không có tình trạng nhân đôi/phình thẻ widget trên lưới (nếu bấm lại hoặc reload `F5`, số lượng widget vẫn khớp).
4. Bấm **Undo** → kiểm tra bố cục **khôi phục đúng trạng thái trước khi Accept**, không còn widget rác hoặc lỗi layout.
5. **Chụp ảnh #6:** Trước Accept, sau Accept và sau Undo.

### Bước S6 — Smoke `#12` (Telemetry & Hoàn tất phiên) + Guard phiên song song
1. Hoàn tất các tác vụ `T1–T4` và khảo sát của cả `D2_OFF` và `D2_ON`.
2. Xác nhận sau khi nộp khảo sát điều kiện cuối cùng, phiên tự chuyển sang **`COMPLETED`**.
3. Kiểm tra nhanh trên `Network`/Modal:
   - [ ] Thời gian `DurationMs > 0` và `ClickCount >= 0` hợp lý (không bị kẹt 0 hoặc số âm).
   - [ ] **0 lỗi HTTP `500` hoặc `426`** trong suốt phiên.
   - [ ] Kiểm tra hành vi guard phiên song song (`#11` — nếu muốn thử nhanh): tạo thêm phiên mới khi đã `COMPLETED` thì được phép; khi đang `IN_PROGRESS` thì không cho mở 2 phiên đồng thời (409) và nút **"Hủy phiên"** hoạt động sạch (nhớ hủy phiên thừa nếu tạo thử).

---

## 2. KIỂM TRA XUẤT CSV M10 & MỞ TRỰC TIẾP TRÊN MICROSOFT EXCEL (`PP-07`, ~5 PHÚT)

Đăng nhập bằng tài khoản **`ADMIN`** (đăng nhập 2FA OTP theo quy trình hiện hành — lưu ý tài khoản `LEADERSHIP` demo đang `DEMO_DISABLED`).

1. Tải 3 tệp CSV M10 của đợt `PILOT` (qua UI quản trị hoặc gọi trực tiếp qua trình duyệt đã đăng nhập/Bearer token tới HTTPS):
   - `GET /api/experiments/metrics?format=csv&dataset=results&phase=PILOT` → lưu thành `pilot_dryrun_results.csv`
   - `GET /api/experiments/metrics?format=csv&dataset=surveys&phase=PILOT` → lưu thành `pilot_dryrun_surveys.csv`
   - `GET /api/experiments/metrics?format=csv&dataset=feedbacks&phase=PILOT` *(tùy chọn bổ sung)* → lưu thành `pilot_dryrun_feedbacks.csv`
2. **Mở trực tiếp bằng double-click trong Microsoft Excel (Windows):**
   - [ ] **Hiển thị tiếng Việt (UTF-8 BOM):** Tiêu đề/nội dung tiếng Việt đọc rõ ràng, **không bị lỗi font (`Ã¡`, `Ä‘`, `?`)**.
   - [ ] **Tách cột đúng:** Dữ liệu chia đúng từng cột, không dồn toàn bộ vào cột `A`.
   - [ ] **Đủ cột nghiên cứu chính:**
     - `results`: có `ParticipantCode`, `ExperimentPhase` (`PILOT`), `DashboardCondition` (`D0`, `D1`, `D2_OFF`, `D2_ON`), **`ConditionSequenceIndex` (`1..4`)**, `DurationMs`, `ClickCount`, `IsCompleted`, `IsSuccessful`.
     - `surveys`: có `ParticipantCode`, `EvaluatedCondition` (`D0`, `D1`, `D2_OFF`, `D2_ON`), `SusScore`, `NasaTlxScore`, `TrustScore`.
   - [ ] **0 cột PII:** Tuyệt đối **không có** `Email`, `FullName`, `UserName`, `PhoneNumber`, `PasswordHash`.
   - [ ] **0 dòng orphan / duplicate:** Số dòng khớp chính xác phiên `DRYRUN_LEC_01` vừa chạy (4 điều kiện × 4 tác vụ = 16 dòng `results`; 4 dòng `surveys`).
   - [ ] **Chụp ảnh #7:** Màn hình Microsoft Excel đang mở `pilot_dryrun_results.csv` và `pilot_dryrun_surveys.csv`.

---

## 3. BẢNG GHI NHẬN KẾT QUẢ CHẠY THỦ CÔNG

*(Điền trực tiếp sau khi chạy và chuyển tổng hợp sang [PRE-PILOT-ACCEPTANCE-SIGN-OFF.md](PRE-PILOT-ACCEPTANCE-SIGN-OFF.md).)*

- **Ngày chạy:** `____ / ____ / 2026` · **Người thực hiện:** `______________________`
- **Môi trường:** `[ ] Live PILOT (https://adaptive-dashboard.local)   [ ] Isolated E2E (http://localhost:3006)`
- **Mã tài khoản thử:** `DRYRUN___________` · **Mã phiên:** `____________________________________`

| Hạng mục | Kết quả | Thời điểm | Bằng chứng (ảnh / ghi chú lỗi) |
|---|---|---|---|
| TLS Proxy (`adaptive-tls-proxy`) & 0 lỗi 426/500 | `[ ] PASS  [ ] FAIL` | | |
| Smoke `#5` — Khóa chế độ + `D0`/`D1` chặn adaptive & khác bố cục | `[ ] PASS  [ ] FAIL` | | |
| Smoke `#7` — `D2 LEARNING` đếm ngược 180s + khóa/mở nút Freeze | `[ ] PASS  [ ] FAIL` | | |
| Smoke `#8` — `D2_OFF` giữ card/tác vụ nhưng ẩn Explanation & P7.1 | `[ ] PASS  [ ] FAIL` | | |
| Smoke `#9` — `D2_ON` hiện đủ Explanation & P7.1 | `[ ] PASS  [ ] FAIL` | | |
| Smoke `#10` — `Preview → Accept → Reload → Undo` không phình layout | `[ ] PASS  [ ] FAIL` | | |
| Smoke `#12` — Telemetry & `COMPLETED` (`DurationMs`, `ClickCount` hợp lệ) | `[ ] PASS  [ ] FAIL` | | |
| `PP-07` — Mở `results` & `surveys` CSV trên **Microsoft Excel** (UTF-8 BOM, `ConditionSequenceIndex`, 0 PII) | `[ ] PASS  [ ] FAIL` | | |
| Đã ghi chú loại phiên `DRYRUN` khỏi mẫu Pilot định lượng 5–8 người *(nếu chạy trên Live)* | `[ ] DONE  [ ] N/A (E2E)` | | |
