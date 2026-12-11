# PHASE 3.7 – XÁC MINH DANH MỤC TÁC VỤ THEO VAI TRÒ (PHƯƠNG ÁN 4/4/4)

**Dự án:** AdaptiveDashboardResearch  
**Mục tiêu:** Xác minh khả năng triển khai **12 tác vụ theo phương án 4/4/4** (`LEADERSHIP`: 4, `LECTURER`: 4, `STUDENT`: 4) cùng 3 widget không gắn tác vụ chính (`W09`, `W14`, `W15`) dựa trực tiếp trên mã nguồn (`DatabaseSeeder.cs`, `AcademicP2Seeder.cs`, `DashboardController.cs`, `AcademicController.cs`, `SchedulesController.cs`, `WidgetRenderer.tsx`, `ExperimentsController.cs`).  
**Chế độ:** **READ-ONLY** — chỉ ghi nhận `PASS` / `GAP`, tuyệt đối không sửa code hay DB.

---

## 1. BẢNG XÁC MINH 12 TÁC VỤ THEO 6 TIÊU CHÍ BẮT BUỘC

*6 tiêu chí kiểm tra cho từng tác vụ:*
1. **Widget tồn tại** (DB `Widgets` + `WidgetRenderer.tsx`).
2. **API trả đúng dữ liệu** (`DashboardController` / `AcademicController` / `SchedulesController`).
3. **Quyền truy cập hợp lệ** (`WidgetRolePermissions`).
4. **Xác định được đáp án đúng** (dữ liệu thực tế đủ rõ & cơ chế kiểm tra đáp án).
5. **Ghi nhận `TaskCompletionTime`, `Success`, `ClickCount`** (`POST /api/experiments/results`).
6. **Thực hiện tương đương trong `D0`, `D1`, `D2`** (cùng dữ liệu nghiệp vụ, khác bố cục/thích ứng).

### A. Vai trò `LEADERSHIP` (4 tác vụ đề xuất: `LEA-T1` → `LEA-T4`)

| Mã đề xuất | Tác vụ & Widget mục tiêu | (1) Widget | (2) API & Dữ liệu | (3) RBAC | (4) Đáp án đúng | (5) Time/Success/Click | (6) D0/D1/D2 | Trạng thái & GAP cụ thể |
|---|---|---|---|---|---|---|---|---|
| **LEA-T1** | Tổng số sinh viên – **W01** | **PASS** (`DatabaseSeeder:151`, `WidgetRenderer:56`) | **PASS** (`/api/dashboard/overview`, `/leadership/overview`) | **PASS** (`IsAllowed=true`, `Mandatory=true`, Priority 1) | **GAP (Server Check):** Dữ liệu có số SV rõ ràng, nhưng `ExperimentTask` chưa có cột `CorrectAnswer` kiểm tra phía server (`IsSuccessful` do client gửi). | **PASS** (Time/Click) / **GAP** (Success tự báo cáo) | **PASS** | **PARTIAL** — Đã seed dưới mã `LEAD_T1` (`AcademicP2Seeder:738`); thiếu `CorrectAnswer` server-side. |
| **LEA-T2** | Tỷ lệ hoàn thành học phần – **W02** | **PASS** (`DatabaseSeeder:152`, `WidgetRenderer:174`, `BarChartWidget`) | **PASS** (`/api/dashboard/overview`, `/statistics`) | **PASS** (`IsAllowed=true`, `Mandatory=true`, Priority 2) | **GAP:** Chưa seed tác vụ trong `ExperimentTasks`; thiếu `CorrectAnswer` server-side. | **PASS** (Time/Click) / **GAP** (chưa seed task) | **PASS** | **GAP** — Widget & API sẵn sàng, nhưng **chưa có bản ghi trong `ExperimentTasks`**. |
| **LEA-T3** | Xu hướng kết quả học tập – **W03** | **PASS** (`DatabaseSeeder:153`, `WidgetRenderer:178`, `LineChartWidget`) | **PASS** (`/api/dashboard/overview`, `/statistics`) | **PASS** (`IsAllowed=true`, Priority 3) | **GAP:** Chưa seed tác vụ trong `ExperimentTasks`; thiếu `CorrectAnswer` server-side. | **PASS** (Time/Click) / **GAP** (chưa seed task) | **PASS** | **GAP** — Widget & API sẵn sàng, nhưng **chưa có bản ghi trong `ExperimentTasks`**. |
| **LEA-T4** | Thống kê khoa/lớp – **W04** | **PASS** (`DatabaseSeeder:154`, `WidgetRenderer:182`, `DonutChartWidget`) | **PASS** (`/api/dashboard/overview`, `/api/academic/classes`) | **PASS** (`IsAllowed=true`, Priority 4) | **GAP (Server Check):** Dữ liệu so sánh lớp (`CNTTK23M` vs `KTPMK23A`) có sẵn, nhưng thiếu `CorrectAnswer` server-side. | **PASS** (Time/Click) / **GAP** (Success tự báo cáo) | **PASS** | **PARTIAL** — Đã seed dưới mã `LEAD_T2` (`AcademicP2Seeder:739`); cần chuẩn hóa mã sang `LEA-T4` nếu chọn `4/4/4`. |

---

### B. Vai trò `LECTURER` (4 tác vụ gốc giữ nguyên: `T1` → `T4` + Xác minh `W09`)

| Mã gốc | Tác vụ & Widget mục tiêu | (1) Widget | (2) API & Dữ liệu | (3) RBAC | (4) Đáp án đúng | (5) Time/Success/Click | (6) D0/D1/D2 | Trạng thái & GAP cụ thể |
|---|---|---|---|---|---|---|---|---|
| **T1** | Lớp có tỷ lệ nộp bài thấp nhất – **W06** | **PASS** (`DatabaseSeeder:157`, `WidgetRenderer:294`) | **PASS** (`/api/dashboard/overview`, `/assignments`) | **PASS** (`IsAllowed=true`, Priority 2) | **GAP (Server Check):** Dữ liệu có nhưng thiếu `CorrectAnswer` server-side. | **PASS** (Time/Click) / **GAP** (Success tự báo cáo) | **PASS** | **PARTIAL** — Đã seed `T1` (`DatabaseSeeder:207`); thiếu xác thực đáp án server-side. |
| **T2** | Học phần có điểm TB thấp nhất – **W07** | **PASS** (`DatabaseSeeder:158`, `WidgetRenderer:337`) | **PASS** (`/api/dashboard/overview`, `/grades`) | **PASS** (`IsAllowed=true`, Priority 3) | **GAP (Server Check):** Dữ liệu 5 học phần `IT001–IT005` rõ ràng (`IT003` thấp nhất theo seed), thiếu `CorrectAnswer` server-side. | **PASS** (Time/Click) / **GAP** (Success tự báo cáo) | **PASS** | **PARTIAL** — Đã seed `T2` (`DatabaseSeeder:208`); thiếu xác thực đáp án server-side. |
| **T3** | Số sinh viên có nguy cơ – **W08** | **PASS** (`DatabaseSeeder:159`, `WidgetRenderer:399`) | **PASS** (API có) / **GAP (Dữ liệu seed)** | **PASS** (`IsAllowed=true`, `Mandatory=true`, Priority 4) | **GAP (Dữ liệu & Server Check):** Trong `AcademicP2Seeder.cs:279-389,518`, cả 6 SV seed đều có điểm `5.5–9.5` và chuyên cần `>= 88%` → số SV vắng >20% & điểm <4.0 hiện bằng **0** (cần bổ sung bản ghi SV nguy cơ giả lập để đáp án có ý nghĩa). | **PASS** (Time/Click) / **GAP** (Success tự báo cáo) | **PASS** | **GAP** — Đã seed `T3` (`DatabaseSeeder:209`), nhưng **dữ liệu seed thiếu SV nguy cơ thực sự** + thiếu `CorrectAnswer` server-side. |
| **T4** | Bài tập đến hạn gần nhất – **W05** | **PASS** (`DatabaseSeeder:156`, `WidgetRenderer:223`) | **PASS** (`/api/dashboard/overview`, `/assignments`) | **PASS** (`IsAllowed=true`, `Mandatory=true`, Priority 1) | **GAP (Server Check):** Có 10 bài tập seed (`IT001–IT005`, `IT004/IT005` hạn +5 ngày), thiếu `CorrectAnswer` server-side. | **PASS** (Time/Click) / **GAP** (Success tự báo cáo) | **PASS** | **PARTIAL** — Đã seed `T4` (`DatabaseSeeder:210`); cần đảm bảo ngày hạn bài tập không bị quá khứ so với ngày chạy Pilot. |
| *(Chức năng)* | **W09 – Lịch giảng dạy** *(giữ nguyên trong phạm vi)* | **PASS** (`DatabaseSeeder:160`, `WidgetRenderer:457`) | **PASS** (`/api/schedules/my`, 6 ca dạy `T2–T6` seed ở `AcademicP2Seeder:585-653`) | **PASS** (`IsAllowed=true`, `Mandatory=true`, Priority 5) | N/A (không phải tác vụ chính trong `T1–T4`, vẫn truy cập bình thường và ghi nhận tương tác). | Ghi nhận interaction đầy đủ | **PASS** | **PASS (lưu ý: tài khoản GV nghiên cứu mới phải được gán `LecturerUserId` cho học phần/lịch dạy để W09 có dữ liệu).** |

---

### C. Vai trò `STUDENT` (4 tác vụ đề xuất: `STU-T1` → `STU-T4`)

| Mã đề xuất | Tác vụ & Widget mục tiêu | (1) Widget | (2) API & Dữ liệu | (3) RBAC | (4) Đáp án đúng | (5) Time/Success/Click | (6) D0/D1/D2 | Trạng thái & GAP cụ thể |
|---|---|---|---|---|---|---|---|---|
| **STU-T1** | Kết quả học tập cá nhân – **W10** | **PASS** (`DatabaseSeeder:162`, `WidgetRenderer:568`) | **PASS** (`/api/dashboard/overview`, `/grades`) / **GAP (Account Data)** | **PASS** (`IsAllowed=true`, `Mandatory=true`, Priority 1) | **GAP:** Đã seed `STU_T1`, nhưng tài khoản SV nghiên cứu mới tạo phải được gắn bản ghi `Student` + `Enrollments` + `Grades` thì W10 mới có điểm để tra cứu; thiếu `CorrectAnswer` server-side. | **PASS** (Time/Click) / **GAP** (Success tự báo cáo) | **PASS** | **PARTIAL** — Đã seed `STU_T1`; cần quy trình seed dữ liệu học tập cho tài khoản `PILOT_STU_*`. |
| **STU-T2** | Bài tập sắp đến hạn – **W11** | **PASS** (`DatabaseSeeder:163`, `WidgetRenderer:695`) | **PASS** (`/api/dashboard/overview`, `/assignments`) | **PASS** (`IsAllowed=true`, `Mandatory=true`, Priority 2) | **GAP:** Đã seed `STU_T2`; cần liên kết `Enrollments` cho tài khoản `PILOT_STU_*` và cập nhật `DueDate` phù hợp thời điểm Pilot; thiếu `CorrectAnswer` server-side. | **PASS** (Time/Click) / **GAP** (Success tự báo cáo) | **PASS** | **PARTIAL** — Đã seed `STU_T2`. |
| **STU-T3** | Tiến độ học tập cá nhân – **W12** | **PASS (UI)** / **GAP (DB Metadata)** (`AcademicP2Seeder:759` ghi đè tên DB W12 thành `'Lịch học trong tuần'`, dù `WidgetRenderer:740` & `DashboardController:34` vẫn render W12 là Tiến độ học tập) | **PASS** (`/api/dashboard/overview`) | **PASS** (`IsAllowed=true`, Priority 3) | **GAP:** **Chưa seed `STU-T3` trong `ExperimentTasks`**; cần gắn dữ liệu `Student`/`Enrollments` cho tài khoản `PILOT_STU_*`; thiếu `CorrectAnswer` server-side. | **PASS** (Time/Click) / **GAP** (chưa seed task) | **PASS** | **GAP** — Widget & API tồn tại, nhưng **chưa seed task** + **lệch tên/mô tả DB ở `AcademicP2Seeder:759`**. |
| **STU-T4** | Lịch học – **W13** | **PASS (UI)** / **GAP (DB Metadata)** (`AcademicP2Seeder:760` ghi đè tên DB W13 thành `'Gợi ý học tập cá nhân hóa'`, dù `WidgetRenderer:458` & `DashboardController:35` vẫn render W13 là Lịch học) | **PASS** (`/api/schedules/my`, 6 ca học `CNTTK23M`) | **PASS** (`IsAllowed=true`, `Mandatory=true`, Priority 4) | **GAP:** **Chưa seed `STU-T4` trong `ExperimentTasks`**; cần gắn `AcademicClassId` cho tài khoản `PILOT_STU_*`; thiếu `CorrectAnswer` server-side. | **PASS** (Time/Click) / **GAP** (chưa seed task) | **PASS** | **GAP** — Widget & API tồn tại, nhưng **chưa seed task** + **lệch tên/mô tả DB ở `AcademicP2Seeder:760`**. |

---

### D. Hai Widget dùng chung cả 3 vai trò (`W14` & `W15`)

| Mã | Tên theo Kế hoạch gốc | Quyền RBAC (`WidgetRolePermissions`) | API & Render (`WidgetRenderer.tsx`) | Ghi nhận GAP |
|---|---|---|---|---|
| **W14** | Thông báo | **PASS** — Cả 3 vai trò (`LEADERSHIP` P5, `LECTURER` P6, `STUDENT` P5; `IsMandatory=true`). | **PASS** — `AnnouncementWidget.tsx`, 3 thông báo seed ở `AcademicP2Seeder:700-730`, lọc theo `TargetRole`. | Không có GAP chức năng. |
| **W15** | Công việc ưu tiên | **PASS** — Cả 3 vai trò (`LEADERSHIP` P6, `LECTURER` P7, `STUDENT` P6). | **PASS** — `WidgetRenderer.tsx:869-1041` dựng danh sách công việc ưu tiên từ dữ liệu thật theo từng vai trò. | **GAP nhỏ metadata DB:** `AcademicP2Seeder.cs:762` ghi đè tên DB `W15` thành `'Hoạt động gần đây'` (cần đồng bộ lại thành `'Công việc ưu tiên'`). |

---

## 2. KẾT LUẬN KHẢ THI PHƯƠNG ÁN 4/4/4 (`PROPOSED DESIGN – PENDING GVHD APPROVAL`)

- **Về mặt kiến trúc Widget & API:** **HOÀN TOÀN KHẢ THI** — cả 12 widget mục tiêu (`W01–W04`, `W05–W08`, `W10–W13`) cùng `W09`, `W14`, `W15` **đều đã tồn tại, có phân quyền hợp lệ và render được dữ liệu thật trong cả `D0`, `D1`, `D2`**.
- **Những gì còn thiếu để vận hành thực tế `4/4/4`:**
  1. Bổ sung **4 bản ghi tác vụ** còn thiếu vào `ExperimentTasks` (`LEA-T2`→W02, `LEA-T3`→W03, `STU-T3`→W12, `STU-T4`→W13) và thống nhất mã `LEA-T1/T4` vs `LEAD_T1/T2`.
  2. Sửa lỗi ghi đè tên/mô tả DB của `W12`, `W13`, `W15` trong `AcademicP2Seeder.cs:759-762`.
  3. Chuẩn bị **dữ liệu nghiệp vụ giả lập chuẩn** cho tài khoản nghiên cứu mới (gắn `Student`/`Enrollments`/`Grades`/`AcademicClass` cho `PILOT_STU_*`, gắn `LecturerUserId` cho `PILOT_LEC_*`, bổ sung sinh viên nguy cơ để `T3`/`W08` có đáp án > 0, và điều chỉnh `DueDate` bài tập phù hợp thời điểm thực nghiệm).
  4. Bổ sung cơ chế xác thực đáp án khách quan (cột `CorrectAnswer` hoặc rubric chấm đáp án chuẩn hóa) thay vì chỉ dựa vào `IsSuccessful` do client gửi.
