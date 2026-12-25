# PHASE 3.3A – BROWSER & M10 CSV VERIFICATION REPORT

**Dự án:** Adaptive Dashboard Research  
**Thời điểm kiểm tra:**
- Lượt 1 (M10 CSV trên Excel 16.0): 2026-12-08 (20:38–20:44 UTC+7)
- Lượt 2 (Retry Browser Technical Dry-Run trên Chrome thật): 2026-12-08 (20:54–20:58 UTC+7)  
**Chế độ:** Kiểm thử xác minh — **0 file source code bị sửa**, **0 migration chạy**, **0 thay đổi live DB**, **0 Git commit/push**.

---

## 1. TỔNG QUAN

| Nhóm kiểm tra | Kết quả | Tóm tắt thực tế |
|---|---|---|
| **M10 CSV Verification trên Microsoft Excel 16.0** (`dataset=results` & `dataset=surveys`) | **PASS** | Mở trực tiếp cả 2 file CSV bằng **Microsoft Excel 16.0** thật; UTF-8 BOM hợp lệ, tách đúng 18 cột (`results`, 109/109 dòng khớp DB) và 34 cột (`surveys`, 58/58 dòng khớp DB), tiếng Việt hiển thị chuẩn không lỗi font, có `RoleCode` và `ConditionOrder`. |
| **Browser Technical Dry-Run trên Chrome thật (BR-01 → BR-05)** | **PASS** | Chạy lại bằng profile Chrome test cô lập `C:\Temp\ChromePilotTest` (`127.0.0.1:9222`, `Chrome/158.0.8127.108`), không đụng profile Chrome chính. Cả 5 kịch bản `BR-01`–`BR-05` đạt kết quả thực tế đúng kỳ vọng, **0 lỗi JS console**, đầy đủ **8 ảnh chụp màn hình** lưu tại `docs/evidence/phase-3.3a/`. |

---

## 2. XÁC NHẬN MÔI TRƯỜNG, CHROME CÔ LẬP VÀ DATABASE

- **Git status (read-only):** Giữ nguyên trạng thái trước khi kiểm tra (`.gitignore`, `README.md` không bị ghi đè; 0 lệnh commit/push/reset/checkout).
- **Database kiểm thử đã xác minh:** `adaptive_dashboard_test_isolated` trên `127.0.0.1:5443` (container `adaptive-dashboard-postgres-test`, volume `adaptive_dashboard_test_data`).
- **Database live (`adaptive_dashboard_db`):** **0 kết nối, 0 thao tác, không chỉnh sửa `.env` live.**
- **An toàn Chrome (Lượt 2 – Retry):**
  - Không đóng, không thay đổi, không đọc cookie/password/token từ profile Chrome chính của người dùng.
  - Khởi chạy instance Chrome test độc lập với `--user-data-dir=C:\Temp\ChromePilotTest --remote-debugging-port=9222 --remote-debugging-address=127.0.0.1` (`Chrome/158.0.8127.108`), xác minh endpoint `http://127.0.0.1:9222/json/version` trước khi chạy và đóng sạch instance Chrome test trong khối `finally` ngay sau khi hoàn tất.
- **Tài khoản sử dụng:** Chỉ tài khoản test độc lập (`iso.student.test` cho luồng thí sinh Within-Subject; `iso.leader.test` cho M10 Dashboard & CSV export); không dùng participant thật, không ghi mật khẩu/token/connection string trong báo cáo.
- **Server tạm phục vụ kiểm thử:** Backend (`127.0.0.1:5000`, trỏ `adaptive_dashboard_test_isolated`) và Frontend Vite (`127.0.0.1:5173`) đã được tắt sạch sẽ sau khi hoàn tất phiên kiểm tra.

---

## 3. BROWSER TEST MATRIX (MỤC 2A–2E – RETRY TRÊN CHROME THẬT)

| Mã | Nội dung kiểm tra | Các bước thực hiện | Kết quả mong đợi | Kết quả thực tế trên Chrome 158 (1440×920) | Trạng thái | Thời điểm |
|---|---|---|---|---|---|---|
| **BR-01** | Đăng nhập & khởi tạo phiên (`PILOT`, `ConditionOrder`, `D0/D1/D2`) | Mở `http://127.0.0.1:5173`, đăng nhập `iso.student.test`, mở `ExperimentModal`, tạo phiên `PILOT` với `ConditionOrder = D2->D0->D1`, `ShowExplanations = OFF` | Hiển thị đúng `Role`, `Phase`, `ConditionOrder`, thứ tự `1. D2`, `2. D0`, `3. D1` | Hiển thị chính xác `Phase: PILOT`, `Thứ tự: D2->D0->D1`, `Giải thích (RQ4): Tắt`, stepper `1. D2`, `2. D0`, `3. D1`. **0 lỗi console.** | **PASS** | 20:56 |
| **BR-02** | `ShowExplanations` ON vs OFF trên `RecommendationCard` (`D0/D1/D2`) | Kiểm tra Dashboard khi `ShowExplanations = OFF` ở `D2`, `D0`, `D1`; sau đó tạo phiên `ShowExplanations = ON` kiểm tra lại trên `D2` | OFF ẩn explanation & nút P7.1 rating nhưng giữ `RecommendationCard` & nút thao tác; `D0` ẩn `RecommendationCard`; ON hiện đầy đủ explanation | **OFF trên `D2`:** `hasRecCard = true`, `hasExplanationText = false`, `hasP71RatingBtn = false`, `hasLikeBtn = true`, `hasPreviewBtn = true`. **`D0`:** `d0HidesRecCard = true`. **OFF trên `D1`:** `hasRecCard = true`, `hasExplanationText = false`. **ON trên `D2`:** `hasRecCard = true`, `hasExplanationText = true`. | **PASS** | 20:56–20:57 |
| **BR-03** | Các thao tác Dashboard khi `ShowExplanations = OFF` | Trên `D2` (OFF), bấm `Like` và `Preview` trên `RecommendationCard`; kiểm tra hiển thị/trạng thái kích hoạt của các nút `Pin`, `Hide`, `Save` trên Dashboard | Toàn bộ thao tác Dashboard hoạt động bình thường không phụ thuộc cờ `ShowExplanations` | `likeClicked = true`, `previewClicked = true`, `previewVisible = true` (modal Preview mở đúng); `pinAvailable = true`, `hideAvailable = true`, `saveAvailable = true`. *(Ghi chú trung thực: Like & Preview được bấm trực tiếp; Pin/Hide/Save được xác minh hiển thị & khả dụng; thao tác kéo-thả chuột Drag không mô phỏng bằng pointer drag trong script tự động.)* | **PASS** *(có ghi chú Drag)* | 20:56 |
| **BR-04** | Khôi phục trạng thái sau Reload & Đăng xuất/Đăng nhập lại (`D0/D1/D2`) | Hoàn thành tác vụ `STU_T1` ở điều kiện `D2`, reload trang (F5), mở lại `ExperimentModal`; tiếp tục đăng xuất → đăng nhập lại `iso.student.test` | Tiến độ `STU_T1`, `ConditionOrder`, `ShowExplanations` được khôi phục nguyên vẹn từ Backend | `beforeReloadDone = true`; sau F5 `restoredAfterReload = true` (giữ nguyên `Hoàn thành (0.96s)`, `D2->D0->D1`, `Giải thích (RQ4): Tắt`); sau Logout → Login lại `restoredAfterLogoutLogin = true`. | **PASS** | 20:57 |
| **BR-05** | Hoàn thành session, xử lý HTTP `409` khi thiếu task/survey & M10 Leadership | Bấm `Hoàn tất phiên` sớm khi mới làm 1/6 task → kiểm tra banner `409`; sau đó hoàn thành đủ 6/6 task (`STU_T1`, `STU_T2` × `D2/D0/D1`) + 3/3 khảo sát (`D2/D0/D1`); đăng nhập `iso.leader.test` mở tab M10 | Hiện banner đỏ `409` liệt kê chính xác task/survey còn thiếu; khi đủ 6/6 task + 3/3 survey tự chuyển `COMPLETED`; Leadership xem được M10 với dữ liệu thật | Banner đỏ `409` hiển thị chính xác `Tác vụ còn thiếu: STU_T1:D0, STU_T1:D1, STU_T2:D0, STU_T2:D1, STU_T2:D2` và `Khảo sát còn thiếu: D0, D1, D2`, trạng thái giữ `IN_PROGRESS`. Sau 6/6 task + 3/3 survey tự động chuyển `COMPLETED` (banner xanh: `Phiên thực nghiệm đã đạt trạng thái COMPLETED`, `1. Tác vụ (6/6)`, `2. Khảo sát P7.2 (3/3)`, SUS 75/100, Raw NASA-TLX 22.5/100, Trust 4.6/5.0). Leadership M10 tải dữ liệu thật (`Pilot: 5 phiên • Main: 52 phiên`, `RQ4 Explain ON/OFF: 51/6`, bảng D0/D1/D2, `A3-HYBRID_WEIGHTED`, nút `CSV Tác vụ`, `CSV Khảo sát`, `CSV Explanation`). *(Ghi chú: kiểm tra 403 ownership giữa 2 user đã được xác minh tự động bằng integration test ở Phase 3.2.)* | **PASS** | 20:57 |

---

## 4. `ShowExplanations` ON/OFF

- **Trạng thái trên trình duyệt thật:** **PASS**
  - Khi `ExperimentSession.ShowExplanations = false` (tắt): `RecommendationCard` trên `D1` và `D2` vẫn hiển thị đầy đủ thẻ gợi ý cùng các nút tương tác (`Like`, `Preview`), nhưng ẩn hoàn toàn phần giải thích (`Explanation`) và cụm đánh giá P7.1.
  - Khi `ExperimentSession.ShowExplanations = true` (bật): `RecommendationCard` trên `D2` hiển thị đầy đủ giải thích.
  - Trên điều kiện `D0` (Fixed Layout): `RecommendationCard` được ẩn hoàn toàn đúng thiết kế nghiên cứu.

---

## 5. `D0/D1/D2` VÀ RELOAD

- **Trạng thái trên trình duyệt thật:** **PASS**
  - Thứ tự counterbalancing `D2 -> D0 -> D1` được hiển thị nhất quán trên header phiên và stepper (`1. D2`, `2. D0`, `3. D1`), không bị hardcode `D0 -> D1 -> D2`.
  - Sau khi hoàn thành `STU_T1` tại `D2`, cả thao tác **Reload (F5)** lẫn **Đăng xuất → Đăng nhập lại** đều khôi phục chính xác trạng thái hoàn thành tác vụ (`Hoàn thành (0.96s)`), `ConditionOrder`, và cờ `ShowExplanations` từ Backend (`GetMySurveyStatus`).

---

## 6. TASK / SURVEY / SESSION LIFECYCLE

- **Trạng thái trên trình duyệt thật:** **PASS**
  - Bấm `Hoàn tất phiên` khi chưa đủ tác vụ/khảo sát: Backend trả HTTP `409 Conflict`, UI hiển thị rõ danh sách từng cặp `TaskCode:Condition` còn thiếu và từng `EvaluatedCondition` khảo sát còn thiếu, giữ phiên ở trạng thái `IN_PROGRESS`.
  - Hoàn thành đủ 6/6 tác vụ (`STU_T1`, `STU_T2` cho cả `D0`, `D1`, `D2`) và 3/3 khảo sát P7.2 (`D0`, `D1`, `D2`): phiên tự động chuyển trạng thái `COMPLETED`, hiển thị banner xác nhận và điểm tổng hợp SUS / Raw NASA-TLX / Trust.
  - Tài khoản Leadership (`iso.leader.test`) truy cập bảng tổng hợp M10 thấy dữ liệu cập nhật trực tiếp từ PostgreSQL test (`Pilot: 5 phiên • Main: 52 phiên`, `RQ4 Explain ON/OFF: 51/6`, có đủ 3 nút xuất `CSV Tác vụ`, `CSV Khảo sát`, `CSV Explanation`).

---

## 7. M10 CSV VERIFICATION BẰNG MICROSOFT EXCEL 16.0 (`results` & `surveys`)

*(Giữ nguyên kết quả PASS từ Lượt 1, không chạy lại không cần thiết.)*

| Mã | Nội dung kiểm tra | Kết quả mong đợi | Kết quả thực tế trên Microsoft Excel 16.0 | Trạng thái | Thời điểm |
|---|---|---|---|---|---|
| **CSV-01** | Tải & mở `dataset=results` bằng Microsoft Excel (`EXCEL.EXE` v16.0) | UTF-8 BOM, tách đúng cột, không dồn 1 cột, có `RoleCode` & `ConditionOrder`, khớp số dòng DB | `HAS_UTF8_BOM = True` (21,344 bytes); Excel mở đúng **18 cột** (`ResultId \| SessionId \| ParticipantCode \| RoleCode \| ConditionOrder \| ExperimentPhase \| ShowExplanations \| Condition \| TaskCode \| DurationMs \| DurationSeconds \| ClickCount \| IsCompleted \| IsSuccessful \| SusScore \| NasaTlxScore \| TrustScore \| RecordedAt`); **109/109 dòng dữ liệu khớp chính xác** `SELECT COUNT(*) FROM "ExperimentResults"` trên `adaptive_dashboard_test_isolated`. | **PASS** | 20:42 |
| **CSV-02** | Tải & mở `dataset=surveys` bằng Microsoft Excel (`EXCEL.EXE` v16.0) | UTF-8 BOM, tách đúng cột, tiếng Việt không lỗi font, có `RoleCode` & `ConditionOrder`, khớp số dòng DB | `HAS_UTF8_BOM = True` (13,779 bytes); Excel mở đúng **34 cột** (`SurveyId \| SessionId \| ParticipantCode \| RoleCode \| ConditionOrder \| ExperimentPhase \| ShowExplanations \| EvaluatedCondition \| Sus1..Sus10 \| SusScore \| NasaMental..NasaFrustration \| NasaTlxScore \| Trust1..Trust5 \| TrustScore \| GeneralComment \| SubmittedAt`); **58/58 dòng dữ liệu khớp chính xác** `SELECT COUNT(*) FROM "ExperimentSurveyResponses"`. Tiếng Việt đọc từ ô Excel nguyên vẹn: `"Giao diện D2 thích ứng rất trực quan và lời giải thích rõ ràng."`, `"Khảo sát D2"`, `"Khảo sát D1"`, `"Khảo sát D0"`. | **PASS** | 20:42 |
| **CSV-03** | Ghi nhận cột `ConditionSequenceIndex` trong CSV `results` | Ghi nhận trung thực hiện trạng, không tự sửa | Xác nhận `ConditionSequenceIndex` **chưa có** trong header 18 cột của CSV `dataset=results` (đã có `ConditionOrder` và `Condition`). Giữ nguyên theo đúng giới hạn Phase 3.3A. | **PARTIAL (Ghi nhận)** | 20:42 |

---

## 8. ẢNH BẰNG CHỨNG (CHROME THẬT – `docs/evidence/phase-3.3a/`)

Toàn bộ **8 ảnh chụp màn hình** thực tế từ Chrome 158 (1440×920, profile cô lập `C:\Temp\ChromePilotTest`) đã được lưu và đối chiếu trực quan:

| # | Kịch bản | File ảnh bằng chứng | Nội dung xác nhận |
|---|---|---|---|
| 1 | **BR-01** | `docs/evidence/phase-3.3a/br01_session_init_off.png` | `ExperimentModal` hiển thị `Phase: PILOT`, `Thứ tự: D2->D0->D1`, `Giải thích (RQ4): Tắt`, stepper `1. D2`, `2. D0`, `3. D1`. |
| 2 | **BR-02 (OFF)** | `docs/evidence/phase-3.3a/br02_show_explanations_off_d2.png` | Dashboard `D2` khi `ShowExplanations = OFF` (ẩn giải thích & P7.1 rating, giữ card & nút thao tác). |
| 3 | **BR-02 (ON)** | `docs/evidence/phase-3.3a/br02_show_explanations_on_d2.png` | Dashboard `D2` khi `ShowExplanations = ON` (DOM xác nhận `hasRecCard = true`, `hasExplanationText = true`). |
| 4 | **BR-03** | `docs/evidence/phase-3.3a/br03_dashboard_actions_preview.png` | Thao tác `Like` + mở modal `Preview` thành công khi `ShowExplanations = OFF`; `Pin`/`Hide`/`Save` khả dụng. |
| 5 | **BR-04** | `docs/evidence/phase-3.3a/br04_after_reload.png` | Sau khi reload F5, `ExperimentModal` khôi phục đúng `Hoàn thành (0.96s)` cho `STU_T1` ở `D2`, giữ nguyên `D2->D0->D1` và `Tắt`. |
| 6 | **BR-05 (409)** | `docs/evidence/phase-3.3a/br05_409_missing_items.png` | Banner đỏ HTTP `409` hiển thị đầy đủ 5 tác vụ còn thiếu và 3 khảo sát còn thiếu (`D0, D1, D2`), giữ `IN_PROGRESS`. |
| 7 | **BR-05 (COMPLETED)** | `docs/evidence/phase-3.3a/br05_completed_session.png` | Banner xanh `COMPLETED`, `1. Tác vụ (6/6)`, `2. Khảo sát P7.2 (3/3)`, `Phiên đã hoàn tất`, SUS 75/100, Raw NASA-TLX 22.5/100, Trust 4.6/5.0. |
| 8 | **BR-05 (M10)** | `docs/evidence/phase-3.3a/br05_m10_leadership.png` | Bảng tổng hợp M10 (`iso.leader.test`) tải dữ liệu thật từ PostgreSQL (`Pilot: 5 phiên • Main: 52 phiên`, `RQ4 Explain ON/OFF: 51/6`, nút `CSV Tác vụ`, `CSV Khảo sát`, `CSV Explanation`). |

---

## 9. CÁC LỖI / VẤN ĐỀ PHÁT HIỆN

1. **Không phát hiện lỗi chức năng hay lỗi JS Console nào trên Chrome thật** xuyên suốt `BR-01` → `BR-05` (`consoleErrors: []`).
2. **Không phát hiện lỗi nào trên M10 CSV khi mở bằng Microsoft Excel 16.0** (UTF-8 BOM, tách cột, tiếng Việt, khớp 100% số lượng bản ghi DB).
3. **Điểm ghi nhận hiện trạng (không phải lỗi mới phát sinh ở 3.3A):**
   - CSV `dataset=results` chưa xuất cột `ConditionSequenceIndex` (đã có `ConditionOrder` và `Condition`; giữ nguyên theo phạm vi Phase 3.3A).
   - Ở `BR-03`, thao tác kéo-thả chuột (Drag) chưa được mô phỏng bằng pointer drag trong script CDP; các nút `Like` & `Preview` đã được bấm trực tiếp và `Pin`/`Hide`/`Save` đã được xác minh hiển thị & khả dụng.

---

## 10. KẾT LUẬN GO / NO-GO CHO BƯỚC TIẾP THEO

- **Kết luận riêng cho Phase 3.3A (Browser Technical Dry-Run + M10 CSV Verification): PASS**
  - **M10 CSV trên Microsoft Excel 16.0:** **PASS** (`results` 109/109 dòng & `surveys` 58/58 dòng, UTF-8 BOM + tiếng Việt chuẩn).
  - **Browser Technical Dry-Run trên Chrome thật (`BR-01` → `BR-05`):** **PASS** (0 lỗi console, 8 ảnh bằng chứng thực tế trên profile cô lập, live DB hoàn toàn nguyên vẹn).
- **Kết luận tổng thể Pilot Readiness: `CONDITIONAL GO`**
  - Về mặt kỹ thuật trên môi trường test cô lập (`adaptive_dashboard_test_isolated`), hệ thống đã sẵn sàng (63/63 backend tests PASS, Frontend/Backend build PASS, M10 Excel PASS, Browser Dry-Run PASS).
  - Trước khi mở **Pilot thật trên môi trường live**, vẫn cần hoàn tất 2 điều kiện quản trị/triển khai ngoài phạm vi Phase 3.3A:
    1. **Chốt các quyết định học thuật với GVHD** (6 câu hỏi Supervisor Decisions đã nêu tại `PHASE-3.2-PILOT-READINESS-REPORT.md`, bao gồm quyết định có cần bổ sung cột `ConditionSequenceIndex` vào CSV `results` hay không).
    2. **Phê duyệt và chạy migration UP thủ công có backup trên live DB (`adaptive_dashboard_db`)** (`000_Phase1_Phase2_PrerequisiteSchema_Up.sql` → `001_GroupA_MultiConditionSurveys_Up.sql`) trước khi thu thập dữ liệu Pilot thật.
