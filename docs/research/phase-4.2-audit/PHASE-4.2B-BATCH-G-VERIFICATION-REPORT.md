# PHASE 4.2B – BATCH G VERIFICATION REPORT
## Browser E2E (Chrome Cô Lập) & Microsoft Excel 16.0 M10 CSV Verification

**Dự án:** Adaptive Dashboard Research  
**Thời điểm kiểm thử:** 2026-12-09 (13:35–15:40 UTC+7)  
**Chế độ:** Kiểm thử xác minh E2E (0 file source code bị sửa trong Batch G, 0 migration mới, 0 chạm live DB `adaptive_dashboard_db`, 0 lệnh ghi Git).  
**Kết luận tổng thể Batch G:** **`PARTIAL PASS (5/6 PASS, 1/6 PARTIAL – Phát hiện 2 lỗi Frontend thực tế chỉ lộ diện khi chạy Chrome E2E)`**

---

## 1. XÁC NHẬN AN TOÀN MÔI TRƯỜNG & DỮ LIỆU

- **Cơ sở dữ liệu kiểm thử duy nhất:** `adaptive_dashboard_test_isolated` trên `127.0.0.1:5443` (container `adaptive-dashboard-postgres-test`), được xác minh trực tiếp qua `pg_stat_activity` (`2` kết nối `adaptive_test_user` → `adaptive_dashboard_test_isolated`).
- **Cơ sở dữ liệu live (`adaptive_dashboard_db`):** **0 kết nối, 0 migration, 0 thao tác đọc/ghi.** Không sửa `.env`.
- **An toàn Chrome:** Khởi chạy instance Chrome test độc lập `Chrome/158.0.8127.108` với `--user-data-dir=C:\Temp\ChromePilotTest --remote-debugging-port=9222 --remote-debugging-address=127.0.0.1`, không chạm profile Chrome chính, tự động đóng sạch sau khi hoàn tất.
- **Tài khoản kiểm thử:** Chỉ dùng 3 tài khoản test cô lập có sẵn trong test DB:
  - `STUDENT`: `ISO_STU_002` (phiên mới tạo: `da883b88-6902-4662-a5f8-d8ec57ae3b21`, `SUBJ_TEST_STU_02`)
  - `LECTURER`: `iso.lecturer1.test`
  - `LEADERSHIP`: `iso.leader.test`
- **Server tạm kiểm thử:** Backend (`127.0.0.1:5000`, `EnforceControlledProtocol=true`, `ActivePhase=PILOT`) và Frontend Vite (`127.0.0.1:5173`) đã được **tắt sạch** sau khi kết thúc kiểm thử.
- **Lỗi JavaScript Console xuyên suốt phiên Chrome E2E:** **`0` (`consoleErrors: []`)**.

---

## 2. MA TRẬN KẾT QUẢ KIỂM CHỨNG BATCH G (`BG-01` → `BG-06`)

| Mã | Hạng mục kiểm thử | Kết quả thực tế trên Chrome 158 / Excel 16.0 / PostgreSQL Test | Trạng thái | Ảnh / Bằng chứng |
|---|---|---|---|---|
| **BG-01** | Khóa `D0` & `D1` (DEC-01 – Zero Personalization) | Trên cả `D0` và `D1`: `hasRecCard = false`, `hasLikeBtn = false`, `hasSaveLayoutBtn = false`, `hasUndoLayoutBtn = false`, `hasPreviewBtn = false`. Banner khóa hiển thị đúng: `D1` (`Chế độ D1 – Bố cục theo vai trò (Khóa chỉnh sửa & cá nhân hóa)`) và `D0` (`Chế độ D0 – Bố cục cố định`). | **PASS** | `bg01_d0_locked.png`, `bg01_d1_locked.png` |
| **BG-02** | Phiên Controlled 4 điều kiện, Server Counterbalancing & M1 API (`DEC-04`, `W2-Q1`) | `ISO_STU_002` được server tự cấp `D1->D2_OFF->D2_ON->D0`, `Phase = PILOT`, `AlgorithmVersion = A3-HYBRID_WEIGHTED`, `D2Stage = LEARNING`, `stepperCount = 4`, `lockedStepperCount = 3` (khóa nhảy cóc), ẩn UI coordinator override với `STUDENT`, đủ 4 tác vụ `STU-T1..STU-T4`, API `GET /tasks?condition=` trả 4 đề bài M1 khác nhau cho `D0/D1/D2_OFF/D2_ON` và `0` rò rỉ `correctAnswer`. *(Ghi nhận lỗi UI `BUG-BG-02` bên dưới.)* | **PASS** *(ghi nhận BUG-BG-02 ở UI)* | `bg02_controlled_session_init.png` |
| **BG-03** | `D2` 2-Phase (`LEARNING → Freeze → EVALUATION`) & `D2_OFF` vs `D2_ON` (`DEC-05`) | - `LEARNING → Freeze`: Nút `Khóa hồ sơ D2 → Đánh giá` hiển thị đúng, mở `Preview` trong `LEARNING` thành công, bấm Freeze chuyển `EVALUATION` (`Đã khóa hồ sơ sở thích D2`), mở khóa 4 tác vụ.<br>- `D2_OFF`: `hasRecCard = true`, `algDropdownLocked = true (A3)`, `hasExplanationText = false`, `hasP71RatingBtn = false`, `Like/Preview/Save/Undo = true`.<br>- **`D2_ON` (LỖI THỰC TẾ `BUG-BG-01`):** Khi bấm `Sang điều kiện tiếp (D2_ON)` mà **không F5 reload**, `RecommendationCard` vẫn giữ cache `reason = null` từ `D2_OFF` (`hasExplanationText = false`, `hasP71RatingBtn = false`). | **PARTIAL (Phát hiện `BUG-BG-01`)** | `bg03_d2_frozen_evaluation.png`, `bg03_d2_off_no_explanation.png`, `bg03_d2_on_with_explanation.png` |
| **BG-04** | Luồng đủ 4 điều kiện, Server Validation, Non-Spoiler (`V1`), `HTTP 409`, F5 Reload & DB Linkage (`DEC-02`, `DEC-03`, `Batch E`) | - Nộp sớm `Hoàn tất phiên` → hiện banner đỏ `409` liệt kê rõ `Tác vụ còn thiếu` & `Khảo sát còn thiếu`.<br>- Reload `F5` trên `http://localhost:5173` → khôi phục 100% phiên, điều kiện hiện tại và tác vụ đã khóa.<br>- Nộp lại tác vụ đã hoàn thành qua API → **`HTTP 409 Conflict`**. Phản hồi UI không spoiler (`allNonSpoiler = true`).<br>- Hoàn tất đủ **16/16 tác vụ** + **4/4 khảo sát** → tự chuyển **`COMPLETED`**. Kiểm tra DB cho phiên `da883b88-...`: `SatisfactionScore = NULL`, `16/16` kết quả có `ExpectedAnswerSnapshot` và `ConditionSequenceIndex = 1..4`, `4/4` khảo sát (`D1,D2_OFF,D2_ON,D0`), **`UserInteractions = 59` (32 có `ExperimentTaskId`)**, **`Recommendations = 6`** gắn `ExperimentSessionId`. | **PASS** | `bg04_409_early_complete.png`, `bg04_after_reload.png`, `bg04_completed_4conditions.png` |
| **BG-05** | Đa vai trò (`LECTURER`, `LEADERSHIP`) & Bảng M10 (`W2-Q3`) | - `iso.lecturer1.test`: Dashboard tải sạch (không còn hardcode `CNTTK23M`), `ExperimentModal` hiển thị đủ **4 tác vụ `T1..T4`**.<br>- `iso.leader.test`: Hiển thị đủ **4 tác vụ `LEA-T1..LEA-T4`**, có quyền coordinator override; tab **`Nghiên cứu (M10)`** hiển thị đúng số liệu thật từ PostgreSQL (`Pilot: 138 • Main: 219`, `Bản ghi tác vụ: 651 • Khảo sát: 260`, đủ 5 dòng `D0/D1/D2/D2_OFF/D2_ON`, `A3-HYBRID_WEIGHTED`, đủ 3 nút CSV). | **PASS** | `bg05_lecturer_4tasks.png`, `bg05_leadership_m10.png` |
| **BG-06** | Xác minh M10 CSV trên **Microsoft Excel 16.0** (`results`, `surveys`, `results&phase=PILOT`) | Mở trực tiếp cả 3 file bằng **`EXCEL.EXE v16.0` (COM Automation)**:<br>- **`results`:** `129,246 bytes`, `UTF-8 BOM = True`, **19 cột** (có **`ConditionSequenceIndex`**), **`651 / 651` dòng khớp DB**, `0` cột `UserId`/PII; phiên Batch G có đủ `16` dòng (`D1:seq=1`, `D2_OFF:seq=2`, `D2_ON:seq=3`, `D0:seq=4`).<br>- **`surveys`:** `61,504 bytes`, `UTF-8 BOM = True`, **34 cột**, **`260 / 260` dòng khớp DB**, `0` cột `UserId`/PII; tiếng Việt đọc trực tiếp từ ô Excel nguyên vẹn 100% (`"Đánh giá thực nghiệm điều kiện D2_ON – Batch G (tiếng Việt UTF-8)"`).<br>- **`results&phase=PILOT`:** `155` dòng, **`NON_PILOT_LEAK = 0`**. | **PASS** | Output Excel 16.0 COM + đối chiếu `SELECT COUNT(*)` |

---

## 3. CÁC LỖI THỰC TẾ PHÁT HIỆN TRONG BATCH G (CHƯA TỰ SỬA)

### Lỗi 1 (`BUG-BG-01` – Mức độ: **HIGH / Blocker cho RQ4 & DEC-05**)
- **Vị trí:** `frontend/src/components/widgets/RecommendationCard.tsx` (dòng 109).
- **Hiện tượng trên Chrome:** Khi người tham gia ở `D2_OFF` bấm `Sang điều kiện tiếp (D2_ON) →`, `dashboardMode` vẫn giữ `'D2'` còn `showExplanations` đổi từ `false → true`. Tuy nhiên, `useCallback` của `fetchRecommendationsAndFeedbacks` chỉ phụ thuộc `[currentRole, dashboardMode, selectedAlgorithm]` (**thiếu `showExplanations`**), nên `RecommendationCard` **không gọi lại `/api/recommendations`**; kết quả `apiShowExplanations` bị kẹt `false` và `item.reason` bị kẹt `null` cho đến khi người dùng tự tải lại trang (F5).
- **Cách khắc phục tối thiểu (1 dòng):** Bổ sung `showExplanations` vào dependency array của `fetchRecommendationsAndFeedbacks` tại `RecommendationCard.tsx:109` (`[currentRole, dashboardMode, selectedAlgorithm, showExplanations]`).

### Lỗi 2 (`BUG-BG-02` – Mức độ: **MEDIUM / Ảnh hưởng hiển thị biến thể M1 `W2-Q1`**)
- **Vị trí:** `frontend/src/components/modals/ExperimentModal.tsx` (dòng 293–299 và 347–361).
- **Hiện tượng trên Chrome:** Backend `GET /api/experiments/tasks?condition=D2_OFF` trả đúng đề bài biến thể M1, nhưng trong `ExperimentModal.tsx`, `loadExperimentData()` gọi `experimentService.getTasks()` **không truyền `condition`** rồi gọi `setTasks(taskList)` sau khi `Promise.all` hoàn tất — ghi đè lại kết quả của `useEffect([isOpen, selectedCondition])` bằng đề bài gốc.
- **Cách khắc phục tối thiểu (2–3 dòng):** Trong `loadExperimentData()`, gọi `experimentService.getTasks(initialCond)` sau khi đã đọc `statusDto` (không gọi `getTasks()` không tham số song song với `getMySurveyStatus()`).

### Ghi nhận phụ (Không chặn chức năng cốt lõi)
1. **Cosmetic text (`ExperimentModal.tsx:1097`):** Banner `COMPLETED` vẫn ghi tĩnh `đủ tất cả tác vụ ở D0, D1, D2 và đủ 3 khảo sát D0, D1, D2` kể cả khi phiên controlled đã hoàn tất đủ 4 điều kiện (`16/16` tác vụ, `4/4` khảo sát); đồng thời nút `Tạo phiên thực nghiệm mới` trong thẻ khảo sát đã nộp nên ẩn với thí sinh không phải coordinator (`isCoordinatorRole`).
2. **Origin Cookie khi chạy local dev:** Frontend `client.ts` mặc định gọi `http://localhost:5000/api`; để phiên `HttpOnly` cookie sống sót qua F5 reload trên trình duyệt, cần mở Frontend tại **`http://localhost:5173`** (cùng site `localhost`) thay vì `http://127.0.0.1:5173`.
3. **File `.env` local (Phase 4.1 B-01 reminder):** Khi khởi động Backend trực tiếp bằng `.env` hiện có, `JwtSigningKeyResolver` đã **fail-fast đúng thiết kế** vì `.env` vẫn còn giữ giá trị `JWT_SECRET` cũ từng bị lộ ở Phase 4.0 (Batch G vượt qua an toàn bằng biến môi trường tạm `ADAPTIVE_JWT_KEY` chỉ trong phiên test, không sửa `.env`). Trước khi chạy Pilot thật, người quản trị bắt buộc xoay vòng (`rotate`) `JWT_SECRET` trong `.env`.

---

## 4. KẾT LUẬN & ĐỀ XUẤT BƯỚC TIẾP THEO

- **Excel 16.0 CSV Verification (`BG-06`):** **100% PASS** (`ConditionSequenceIndex` có mặt và chính xác 1..4, UTF-8 tiếng Việt sạch, 651/651 results & 260/260 surveys khớp DB, 0 PII, 0 rò rỉ phase `PILOT`).
- **Browser E2E (`BG-01` → `BG-05`):** **4/5 PASS, 1/5 PARTIAL** — kiểm chứng thành công toàn bộ cơ chế khóa `D0/D1`, phân bổ 4 điều kiện từ server, `D2 Freeze`, `409` lock, F5 reload, `SatisfactionScore = NULL`, liên kết `UserInteractions.ExperimentTaskId` & `Recommendations.ExperimentSessionId`, 4/4/4 tasks và M10 UI; đồng thời **bắt trúng 2 lỗi frontend thực tế (`BUG-BG-01`, `BUG-BG-02`)** trước khi ra Pilot.
- **Đề xuất:** Nếu anh/chị phê duyệt, tôi sẽ vá đúng **2 lỗi nhỏ** (`RecommendationCard.tsx:109` + `ExperimentModal.tsx:293–299` và dòng chữ banner `COMPLETED` 4 điều kiện), build lại Frontend và chạy re-verify nhanh `BG-02`/`BG-03` trên Chrome cô lập để đưa **Batch G lên 6/6 PASS** trước khi đóng gói hoàn tất Phase 4.2B!
