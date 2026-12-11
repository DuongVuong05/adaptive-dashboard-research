# PHASE 3.4 – KẾ HOẠCH TRIỂN KHAI PILOT STUDY (PILOT EXECUTION PLAN)

**Dự án:** AdaptiveDashboardResearch  
**Mục đích:** Cung cấp quy trình và checklist vận hành đầy đủ (Trước – Trong – Sau Pilot) cho Database, Tài khoản nghiên cứu, Kiểm thử tiền Pilot và Quy trình thu thập dữ liệu.  
**Lưu ý bắt buộc:** Đây là **tài liệu kế hoạch**. KHÔNG thực thi bất kỳ lệnh migration, tạo tài khoản hay ghi dữ liệu nào lên hệ thống thật (`adaptive_dashboard_db`) khi chưa có **phê duyệt chính thức của GVHD** (từ `PHASE-3.4-GVHD-DECISION-REQUEST.md`).

---

## C1. KẾ HOẠCH DATABASE (BACKUP – MIGRATION – VERIFY – ROLLBACK)

### 1. Xác định các migration UP còn thiếu trên Live DB (`adaptive_dashboard_db`)

Theo kiểm định Phase 3.2 và thư mục `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/`:

| Thứ tự | File SQL | Trạng thái trên Test DB cô lập (`5443`) | Trạng thái trên Live DB (`5442`) | Chức năng chính |
|---:|---|---|---|---|
| 0 | `000_Preflight_InspectSchemaAndData.sql` | Đã chạy (read-only) | **Chưa chạy** | Kiểm tra read-only schema, constraint, index và 0 dữ liệu lỗi/trùng. |
| 1 | `000_Phase1_Phase2_PrerequisiteSchema_Up.sql` | **Đã áp dụng (COMMIT)** | **CHƯA ÁP DỤNG** | Mở rộng `CK_Recommendations_ModelName` thêm `'RecencyAwareRanking'`; thêm cột `ExperimentSessions."ExperimentPhase"` (`DEFAULT 'MAIN'`, `CHECK IN ('PILOT','MAIN')`) và `ExperimentSessions."ShowExplanations"` (`DEFAULT true`). |
| 2 | `001_GroupA_MultiConditionSurveys_Up.sql` | **Đã áp dụng (COMMIT)** | **CHƯA ÁP DỤNG** | Nâng cấp `ExperimentSurveyResponses` từ 1–1 lên 1–N theo `(ExperimentSessionId, EvaluatedCondition)`: thêm `CK_ExperimentSurveyResponses_EvaluatedCondition`, xóa index cũ `IX_ExperimentSurveyResponses_ExperimentSessionId`, tạo unique index mới `IX_ExperimentSurveyResponses_Session_Condition`. |

> **Phụ thuộc bắt buộc:**
> - Phải chạy `000_Phase1_Phase2_PrerequisiteSchema_Up.sql` **TRƯỚC** `001_GroupA_MultiConditionSurveys_Up.sql`.
> - Không chạy `000_Baseline_P2_P7_Security_Bootstrap.sql` lên live DB đã có dữ liệu (file đó chỉ dành cho DB mới hoàn toàn).
> - **Bắt buộc chạy bằng `psql -v ON_ERROR_STOP=1 -f <file.sql>`** (giữ nguyên mã hóa UTF-8); **tuyệt đối không** dùng PowerShell 5.1 `Get-Content | docker exec -i ... psql` để tránh lỗi encoding.

### 2. Quy trình Backup bằng `pg_dump` và Kiểm tra khả năng Restore

*(Chỉ thực hiện sau khi GVHD phê duyệt và dừng tạm Backend đang kết nối live DB.)*

- [ ] **Bước 1 – Tạm dừng ứng dụng ghi vào live DB** (ngừng Backend live để bảo đảm bản dump nhất quán).
- [ ] **Bước 2 – Tạo bản backup định dạng custom (`-F c`):**
  ```powershell
  pg_dump -h 127.0.0.1 -p 5442 -U <LIVE_DB_USER> -d adaptive_dashboard_db -F c -Z 6 -f "backups\adaptive_dashboard_db_pre_pilot_$(Get-Date -Format 'yyyyMMdd_HHmmss').dump"
  ```
- [ ] **Bước 3 – Kiểm tra tính toàn vẹn file backup (`pg_restore --list`):**
  ```powershell
  pg_restore --list "backups\adaptive_dashboard_db_pre_pilot_<TIMESTAMP>.dump" | Measure-Object -Line
  ```
  - Xác nhận file kích thước > 0 bytes, không báo lỗi CRC/header, liệt kê đủ các bảng cốt lõi (`AspNetUsers`, `ExperimentSessions`, `ExperimentResults`, `ExperimentSurveyResponses`, `Recommendations`).
- [ ] **Bước 4 – Diễn tập Restore vào một DB kiểm chứng tạm (khuyến nghị mạnh):**
  - Tạo DB tạm trên instance test (`127.0.0.1:5443`), chạy `pg_restore -d <temp_verify_db> <backup.dump>` và đối chiếu `COUNT(*)` của các bảng chính trước khi chạy migration trên live DB.
- [ ] **Bước 5 – Sao lưu bản backup ra vị trí lưu trữ thứ hai** (ngoài máy chạy Docker) và lưu checksum SHA-256.

### 3. Quy trình Chạy Migration UP & Kiểm tra Schema sau Migration

- [ ] **Bước 1 – Preflight read-only trước migration:**
  ```powershell
  psql -h 127.0.0.1 -p 5442 -U <LIVE_DB_USER> -d adaptive_dashboard_db -v ON_ERROR_STOP=1 -f backend\AdaptiveDashboard.Backend\Data\SqlMigrations\000_Preflight_InspectSchemaAndData.sql
  ```
  - **Điều kiện đi tiếp:** Precondition A (invalid `EvaluatedCondition`) = **0 dòng**; Precondition B (duplicate `(ExperimentSessionId, EvaluatedCondition)`) = **0 dòng**. Nếu > 0 dòng → **DỪNG NGAY**, xử lý thủ công trước khi tiếp tục.
- [ ] **Bước 2 – Áp dụng Migration `000` UP:**
  ```powershell
  psql -h 127.0.0.1 -p 5442 -U <LIVE_DB_USER> -d adaptive_dashboard_db -v ON_ERROR_STOP=1 -f backend\AdaptiveDashboard.Backend\Data\SqlMigrations\000_Phase1_Phase2_PrerequisiteSchema_Up.sql
  ```
- [ ] **Bước 3 – Áp dụng Migration `001` UP:**
  ```powershell
  psql -h 127.0.0.1 -p 5442 -U <LIVE_DB_USER> -d adaptive_dashboard_db -v ON_ERROR_STOP=1 -f backend\AdaptiveDashboard.Backend\Data\SqlMigrations\001_GroupA_MultiConditionSurveys_Up.sql
  ```
- [ ] **Bước 4 – Kiểm tra Schema sau Migration:**
  Chạy lại `000_Preflight_InspectSchemaAndData.sql` và xác nhận đủ 5 tiêu chí:
  1. Bảng `ExperimentSessions` có cột `"ExperimentPhase"` (`varchar(20)`, `NOT NULL`, default `'MAIN'`) và `"ShowExplanations"` (`boolean`, `NOT NULL`, default `true`).
  2. Constraint `"CK_Recommendations_ModelName"` chứa `'RecencyAwareRanking'` cùng các giá trị cũ.
  3. Constraint `"CK_ExperimentSessions_ExperimentPhase"` kiểm tra `IN ('PILOT', 'MAIN')`.
  4. Constraint `"CK_ExperimentSurveyResponses_EvaluatedCondition"` kiểm tra `IN ('D0', 'D1', 'D2')`.
  5. Index `"IX_ExperimentSurveyResponses_Session_Condition"` tồn tại (UNIQUE trên `(ExperimentSessionId, EvaluatedCondition)`) và index cũ `"IX_ExperimentSurveyResponses_ExperimentSessionId"` đã được gỡ bỏ.

### 4. Kế hoạch Rollback An toàn

- **Tình huống A – Lỗi phát sinh ngay khi đang chạy script UP:**  
  Cả hai script `000_*_Up.sql` và `001_*_Up.sql` đều bọc trong `BEGIN; ... COMMIT;` kèm precondition guards; PostgreSQL tự động `ROLLBACK` toàn bộ giao dịch nếu có lỗi, không để lại trạng thái nửa vời.
- **Tình huống B – Cần hoàn tác sau khi đã `COMMIT` nhưng CHƯA có dữ liệu Pilot mới:**  
  Chạy theo thứ tự ngược lại:
  1. `psql -v ON_ERROR_STOP=1 -f backend\AdaptiveDashboard.Backend\Data\SqlMigrations\001_GroupA_MultiConditionSurveys_Down.sql`
  2. `psql -v ON_ERROR_STOP=1 -f backend\AdaptiveDashboard.Backend\Data\SqlMigrations\000_Phase1_Phase2_PrerequisiteSchema_Down.sql`
  *(Lưu ý an toàn: cả hai script `Down` đều có cơ chế bảo vệ dữ liệu `RAISE EXCEPTION` — tự động từ chối rollback nếu đã có phiên chứa > 1 khảo sát, hoặc đã có dòng `RecencyAwareRanking`, `PILOT`, `ShowExplanations = false` để tuyệt đối không làm mất dữ liệu.)*
- **Tình huống C – Đã phát sinh dữ liệu mới nhưng cần quay về trạng thái trước Pilot:**  
  Dừng Backend và phục hồi toàn phần từ file backup `pg_dump` đã xác minh ở Mục C1.2 (`pg_restore --clean --if-exists -d adaptive_dashboard_db <backup.dump>`).

---

## C2. TÀI KHOẢN VÀ DỮ LIỆU NGHIÊN CỨU

- [ ] **Không sử dụng tài khoản demo (`*.demo`) cho nghiên cứu thật:** Vô hiệu hóa hoặc tách biệt hoàn toàn mọi tài khoản demo khỏi danh sách cấp phát cho người tham gia Pilot.
- [ ] **Tạo tài khoản nghiên cứu độc lập theo từng vai trò (`LEADERSHIP`, `LECTURER`, `STUDENT`):**
  - Mỗi người tham gia Pilot được cấp 01 tài khoản riêng (active, verified, mật khẩu mạnh ngẫu nhiên, đổi/thu hồi sau Pilot).
  - Số lượng tài khoản theo từng vai trò: **[CHỜ GVHD XÁC NHẬN tại Quyết định 4]**.
- [ ] **Phân quyền & cô lập dữ liệu:**
  - Người tham gia (`STUDENT`, `LECTURER`) chỉ được truy cập phiên thực nghiệm của chính mình (`VerifySessionAccessAsync` trả `403` cho phiên người khác) và không truy cập được bảng tổng hợp M10 (`[Authorize(Roles = "LEADERSHIP,ADMIN")]`).
  - Tài khoản quản trị/điều phối nghiên cứu (`ADMIN` / `LEADERSHIP` riêng của nhóm nghiên cứu) dùng để theo dõi tiến độ và xuất M10 CSV.
- [ ] **Quy ước tạo mã định danh ẩn danh (`ParticipantCode`):**
  - Định dạng đề xuất: `PILOT_<ROLE>_<SEQ>` (ví dụ: `PILOT_LEAD_01`, `PILOT_LEC_01`, `PILOT_STU_01`) — phân biệt tuyệt đối với `MAIN_<ROLE>_<SEQ>`.
  - Bảng ánh xạ giữa danh tính thật và `ParticipantCode` lưu **ngoại tuyến có bảo vệ mật khẩu**, tuyệt đối không đưa PII vào báo cáo hoặc file CSV phân tích.
- [ ] **Quy trình phân tách / reset dữ liệu thử nghiệm:**
  - Mọi phiên Pilot bắt buộc gắn `ExperimentPhase = 'PILOT'` để bộ lọc M10 CSV (`?phase=PILOT` vs `?phase=MAIN`) tách bạch hoàn toàn.
  - Nếu cần dọn dữ liệu kiểm thử kỹ thuật (smoke test) trước khi đón người tham gia Pilot thật, chỉ xóa bản ghi thuộc tài khoản smoke test đã gắn nhãn rõ (ví dụ `SMOKE_*`), không `TRUNCATE` bảng chứa dữ liệu nghiên cứu.

---

## C3. CHECKLIST KIỂM THỬ TRƯỚC PILOT (PRE-PILOT SMOKE TEST)

Thực hiện **01 lượt kiểm thử đầy đủ** bằng tài khoản smoke test riêng ngay sau khi migration Live DB hoàn tất và trước khi đón người tham gia đầu tiên:

- [ ] **PT-01 – Login / Logout & RBAC:** Đăng nhập/đăng xuất thành công cho đủ 3 vai trò; xác nhận `STUDENT`/`LECTURER` bị chặn truy cập M10 (`403`).
- [ ] **PT-02 – Khởi tạo phiên `PILOT` & `ConditionOrder`:** Tạo phiên `PILOT` với `ConditionOrder` khác mặc định (ví dụ `D2->D0->D1`); xác nhận stepper hiển thị đúng `1. D2`, `2. D0`, `3. D1`.
- [ ] **PT-03 – Chuyển đổi 3 điều kiện `D0 / D1 / D2`:** Xác nhận `D0` cố định và ẩn `RecommendationCard`; `D1` hiển thị bố cục theo vai trò; `D2` bật chế độ thích ứng đầy đủ.
- [ ] **PT-04 – `ShowExplanations` ON vs OFF:** Xác nhận `OFF` ẩn giải thích và cụm đánh giá P7.1 nhưng giữ nguyên thẻ gợi ý và nút thao tác; `ON` hiển thị đầy đủ giải thích.
- [ ] **PT-05 – Thao tác Drag thực tế bằng chuột trên `D2` *(Hạng mục bắt buộc bổ sung từ ghi chú Phase 3.3A)*:** Dùng chuột kéo-thả trực tiếp widget trên lưới React Grid Layout ở chế độ `D2`, bấm `Save`, reload trang xác nhận vị trí mới được lưu và nút `Undo` khôi phục đúng bố cục trước đó; đồng thời xác nhận `D0` khóa kéo-thả.
- [ ] **PT-06 – Hoàn thành tác vụ & khảo sát + HTTP `409`:** Bấm `Hoàn tất phiên` sớm xác nhận hiện banner `409` liệt kê chính xác task/survey còn thiếu; hoàn thành đủ toàn bộ task × 3 điều kiện + 3 khảo sát P7.2 xác nhận tự chuyển `COMPLETED`.
- [ ] **PT-07 – Reload & Khôi phục phiên:** Làm dở 1 tác vụ, bấm F5 và thử Đăng xuất → Đăng nhập lại; xác nhận không mất tiến độ, `ConditionOrder` và `ShowExplanations`.
- [ ] **PT-08 – M10 Dashboard:** Đăng nhập tài khoản điều phối (`LEADERSHIP`/`ADMIN`), mở bảng tổng hợp M10 xác nhận số liệu cập nhật đúng theo bộ lọc `PILOT`.
- [ ] **PT-09 – Export CSV & Mở bằng Microsoft Excel:** Tải cả 2 file `dataset=results&phase=PILOT` và `dataset=surveys&phase=PILOT`, mở trực tiếp trên Microsoft Excel xác nhận UTF-8 BOM, tách cột đúng, tiếng Việt nguyên vẹn, khớp 100% số dòng DB.

---

## C4. QUY TRÌNH VẬN HÀNH NGHIÊN CỨU (TRƯỚC – TRONG – SAU PILOT)

### 1. Trước phiên Pilot (Pre-Session)
- [ ] Chuẩn bị **Phiếu thông tin & Đồng thuận tham gia (Informed Consent)** và tài liệu hướng dẫn thao tác trung lập (không tiết lộ giả thuyết nghiên cứu để tránh *demand characteristics*).
- [ ] Chuẩn bị **Bảng phân bổ điều phối** gồm: `ParticipantCode`, `Role`, `ConditionOrder` (theo quyết định Latin Square của GVHD), cờ `ShowExplanations` (`ON`/`OFF`).
- [ ] Kiểm tra trình duyệt người tham gia (khuyến nghị Chrome/Edge bản mới, màn hình $\ge 1366 \times 768$, tắt extension chặn API).

### 2. Trong phiên Pilot (During Session)
- [ ] **Bước 1 – Hướng dẫn ngắn (3–5 phút):** Giải thích mục tiêu chung, quyền dừng bất cứ lúc nào, cách mở `ExperimentModal`, cách bấm `Bắt đầu` và `Hoàn tất` từng tác vụ.
- [ ] **Bước 2 – Thực hiện lần lượt 3 điều kiện (`D0 / D1 / D2`) theo đúng `ConditionOrder` được phân bổ:**
  - Người tham gia hoàn thành toàn bộ tác vụ của điều kiện hiện tại → nộp ngay **Khảo sát P7.2 (SUS + Raw NASA-TLX + Trust)** cho chính điều kiện đó trước khi chuyển sang điều kiện tiếp theo.
  - Điều phối viên chỉ hỗ trợ khi có sự cố kỹ thuật, không chỉ đáp án tác vụ.
- [ ] **Bước 3 – Hoàn tất phiên & Phỏng vấn ngắn sau phiên (Debriefing 3–5 phút):**
  - Xác nhận banner xanh `COMPLETED` trên `ExperimentModal`.
  - Ghi nhận phản hồi định tính về độ rõ ràng của đề bài tác vụ, giao diện, giải thích và thời lượng thực tế.

### 3. Xử lý sự cố & phiên bị gián đoạn
- **Mất mạng tạm thời / Tải lại trang (F5) / Đóng nhầm tab:** Yêu cầu người tham gia đăng nhập lại đúng tài khoản; mở `ExperimentModal` kiểm tra hệ thống đã khôi phục tự động toàn bộ tác vụ và khảo sát đã nộp trước đó và tiếp tục từ bước đang dở.
- **Gián đoạn không thể tiếp tục:** Đánh dấu phiên là `ABORTED` (hệ thống đã có cơ chế khóa không cho ghi đè lên phiên `ABORTED`), ghi rõ nguyên nhân vào nhật ký sự cố và không tính vào tập `COMPLETED`.
- **Quy trình ghi nhận lỗi (Incident Log):** Ghi nhận đầy đủ: Thời điểm, `ParticipantCode`, Vai trò, Điều kiện (`D0/D1/D2`), Bước xảy ra lỗi, Ảnh chụp màn hình / mã HTTP, Phân loại mức độ:
  - **P0 (Nghiêm trọng):** HTTP 500, mất dữ liệu, lỗi bảo mật/RBAC → **Tạm dừng Pilot ngay để điều tra**.
  - **P1 (Trung bình):** Lỗi hiển thị UI không làm mất dữ liệu → Ghi nhận và đánh giá sau phiên.
  - **P2 (Nhỏ):** Góp ý câu chữ đề bài/UX → Tổng hợp vào báo cáo sau Pilot.

### 4. Sau Pilot (Post-Pilot – Bảo vệ & Lưu trữ dữ liệu)
- [ ] Xuất đầy đủ 2 file M10 CSV (`dataset=results&phase=PILOT` và `dataset=surveys&phase=PILOT`) + tạo bản backup `pg_dump` ngay sau khi kết thúc Pilot.
- [ ] Kiểm tra chất lượng dữ liệu bằng `scripts/validate_experiment_data.py` và đối chiếu trên Microsoft Excel (0 orphan, 0 duplicate, đúng `ConditionSequenceIndex`, đúng `ShowExplanations`).
- [ ] Lưu trữ tập dữ liệu đã ẩn danh hóa tách biệt với bảng ánh xạ danh tính người tham gia.
- [ ] Lập **Báo cáo tổng kết Pilot** đối chiếu với **Tiêu chí chuyển giai đoạn (Quyết định 5)** trình GVHD phê duyệt trước khi khóa phiên bản và chuyển sang **Main Study** *(cỡ mẫu Main Study: **[CHỜ GVHD XÁC NHẬN]**)*.
