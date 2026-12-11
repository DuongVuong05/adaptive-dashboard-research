# PHASE 4.2A – TASK & DATA COLLECTION AUDIT

**Dự án:** Adaptive Dashboard Research  
**File chính kiểm toán:** `backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs`, `backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs`, `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs`, `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`, `backend/AdaptiveDashboard.Backend/Seeding/DatabaseSeeder.cs`, `backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs`, `frontend/src/context/DashboardContext.tsx`.

---

## 1. ĐÁNH GIÁ 6 TIÊU CHÍ TÁC VỤ & THU THẬP DỮ LIỆU

| # | Tiêu chí kiểm toán | Trạng thái | Bằng chứng thực tế (`file:line`) |
|---:|---|---|---|
| 1 | **Mỗi condition có task tương đương không?** | **PARTIAL** | `ExperimentsController.GetTasks:296-312` trả **cùng 1 danh sách tác vụ** cho cả `D0`, `D1`, `D2`. Dù đảm bảo cùng cấu trúc và độ khó, việc dùng y hệt 1 câu hỏi + cùng 1 đáp án trên cả 3 điều kiện gây rủi ro **học thuộc đáp án** (memorization effect) giữa điều kiện 1 → 2 → 3! |
| 2 | **Có cân bằng số lượng task không?** | **FAIL** | `DatabaseSeeder.cs:205-211` + `AcademicP2Seeder.cs:735-744`: `LECTURER` = **4** (`T1–T4`), `LEADERSHIP` = **2** (`LEAD_T1–T2`), `STUDENT` = **2** (`STU_T1–T2`). Thiếu 4 task (`LEA-T2`, `LEA-T3`, `STU-T3`, `STU-T4`) so với phương án cân bằng `4/4/4`. |
| 3 | **Task có cùng độ khó và dữ liệu nghiệp vụ tương đương không?** | **PARTIAL** | Cùng dữ liệu nghiệp vụ giữa `D0`/`D1`/`D2` (PASS), nhưng `T3` (`W08` – SV nguy cơ) hiện trả **0 SV nguy cơ** do cả 6 SV seed ở `AcademicP2Seeder.cs:279-389,518` đều có điểm `5.5–9.5` và chuyên cần $\ge 88\%$; `DueDate` bài tập cố định quanh `2026-11-20`. |
| 4 | **Kết quả task có thể xác minh độc lập không?** | **FAIL** | `ExperimentTask` (`ExperimentEntities.cs:98-113`) thiếu `CorrectAnswer`; `ExperimentResult` thiếu `SubmittedAnswer`; không thể hậu kiểm độc lập xem thí sinh có trả lời đúng thật hay chỉ bấm nút hoàn thành. |
| 5 | **Interaction có thể truy xuất theo `Participant → Session → Condition → Task` không?** | **FAIL** | `UserInteractions` (`BehaviorAndPreferenceEntities.cs:8-54`) chỉ có `UserId`, `RoleId`, `WidgetId`, `SessionId` (UUID phiên trình duyệt ngẫu nhiên ở `DashboardContext.tsx:173`), `DashboardMode` — **KHÔNG có `ExperimentSessionId`**, **KHÔNG có `ExperimentTaskId`**, không thể truy xuất xác định theo `Participant → Session → Condition → Task`. |
| 6 | **Có thiếu event hoặc duplicate event không?** | **PARTIAL** | (a) **Nguy cơ duplicate:** `InteractionsController.cs:154-175` kiểm tra `ClientSequence` ở tầng ứng dụng nhưng **chưa có unique index DB** `(UserId, SessionId, ClientSequence)` (race condition); event không gửi `ClientSequence` không có dedup. (b) **Nguy cơ thiếu/mất âm thầm:** `DashboardContext.tsx:286-288` nuốt lỗi `interactionService.logEvent().catch(...)` vào `console.debug`, không có retry/queue hay cảnh báo người dùng khi mất mạng. |

---

## 2. CHI TIẾT CÁC PHÁT HIỆN (FINDINGS)

### FIND-DC-01 — CRITICAL (P0) — `UserInteractions` thiếu liên kết `ExperimentSessionId` và `ExperimentTaskId`
- **File path:** `backend/AdaptiveDashboard.Backend/Entities/BehaviorAndPreferenceEntities.cs`, `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs`, `frontend/src/context/DashboardContext.tsx`
- **Class / Method / Line:** `UserInteraction:8-54`, `InteractionsController.LogEvent:105-206`, `DashboardContext.tsx:173, 275-288`
- **Hiện trạng thực tế:** Mọi event tương tác trên Dashboard gắn với `sessionIdRef.current` (UUID ngẫu nhiên tạo khi mount React, thay đổi mỗi khi F5 reload), hoàn toàn tách rời với `ExperimentSessions.Id` và `ExperimentTasks.Id`.
- **Expected behavior:** Mỗi tương tác phát sinh trong phiên thực nghiệm phải có thể truy xuất xác định theo chuỗi `ParticipantCode → ExperimentSessionId → DashboardCondition → ExperimentTaskId` (server tự suy từ phiên `IN_PROGRESS` active của `userId`, kết hợp `ExperimentTaskId` đang chạy nếu có).
- **Gap:** Không thể tính `Click/Filter Count` thực tế cho từng tác vụ, không thể tách hành vi của `PILOT` và `MAIN` trong `UserInteractions`, và không thể ghép chính xác chuỗi tương tác vào từng phiên thực nghiệm.
- **Mức độ nghiêm trọng:** **CRITICAL (P0)**
- **Đề xuất sửa:** Thêm 2 cột nullable `ExperimentSessionId` (FK → `ExperimentSessions.Id`) và `ExperimentTaskId` (FK → `ExperimentTasks.Id`) vào `UserInteractions` + `Recommendations`; server tự điền `ExperimentSessionId` từ phiên `IN_PROGRESS` active của user trong `InteractionsController` (Batch E).
- **Acceptance criteria:** Mọi `UserInteraction` phát sinh khi có phiên `IN_PROGRESS` đều có `ExperimentSessionId != null`, truy vấn được 100% theo `Participant → Session → Condition → Task` và lọc được theo `ExperimentPhase`.
- **Dependencies:** Batch C + Batch E (cần migration SQL mới additive).

### FIND-DC-02 — HIGH (P0) — Thiếu bộ tác vụ cân bằng `4/4/4` và thiếu dữ liệu SV nguy cơ (`T3`/`W08`)
- **File path:** `backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs`
- **Method / Line:** `EnsureSchemaAndSeedAsync`, dòng `279-389, 518, 735-744`
- **Hiện trạng thực tế:** Chỉ seed `4/2/2` task; `W08` (SV nguy cơ) có 0 SV đạt điều kiện vắng > 20% & điểm < 4.0; các tài khoản nghiên cứu `STUDENT`/`LECTURER` mới tạo không tự có dữ liệu học vụ gắn kèm.
- **Expected behavior:** Cân bằng số lượng tác vụ (nếu GVHD duyệt `4/4/4`), mọi tác vụ đều có dữ liệu nghiệp vụ thật với đáp án khác 0 rõ ràng, và mọi tài khoản nghiên cứu đều thấy dữ liệu đầy đủ.
- **Gap:** Không thể hoàn thiện thực nghiệm công bằng trên cả 3 vai trò.
- **Mức độ nghiêm trọng:** **HIGH (P0)**
- **Đề xuất sửa:** Seed 4 task bổ sung (`LEA-T2`, `LEA-T3`, `STU-T3`, `STU-T4`), bổ sung bản ghi SV nguy cơ cho `W08` và tài liệu/quy trình gắn dữ liệu học vụ cho tài khoản nghiên cứu (Batch D).
- **Acceptance criteria:** Cả 3 vai trò có bộ task đầy đủ, mỗi task có đáp án xác định khác rỗng trong `D0`, `D1`, `D2`.
- **Dependencies:** Phê duyệt `DEC-02` từ GVHD.

### FIND-DC-03 — HIGH (P1) — Nguy cơ rò rỉ Ground Truth & thiếu lọc `ExperimentPhase` trong `M10`
- **File path:** `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` & `ai-service/data_cleaner.py`
- **Method / Line:** `ExperimentsController.GetMetrics:1704-1748` (`recommendationStats`/`interactionStats`), `ExperimentsController.GetMetrics:1676` (CSV header thiếu `ConditionSequenceIndex`), `ExperimentsController.SubmitPostExperimentSurvey:997` (`SatisfactionScore = computedTrust`), `ai-service/data_cleaner.py:345-362`
- **Hiện trạng thực tế:**
  1. `recommendationStats` và `interactionStats` trong M10 không lọc theo `phase=PILOT|MAIN` (trộn số liệu Pilot với Main).
  2. Header CSV `dataset=results` chưa có cột `ConditionSequenceIndex`.
  3. `SatisfactionScore` vẫn gán trùng `computedTrust`.
  4. `data_cleaner.py:345-362` từng suy ground truth từ chính tín hiệu interaction/explicit — **vi phạm nguyên tắc không dùng dữ liệu cùng ranking algorithm làm Ground Truth**.
- **Expected behavior:** Mọi chỉ số M10 lọc triệt để theo `phase`; CSV `results` xuất `ConditionSequenceIndex`; `SatisfactionScore` tách khỏi `TrustScore`; đánh giá offline (`NDCG@K`, `Precision@K`, `MRR@K`) bắt buộc dùng **nhãn relevance độc lập** (từ `TargetWidgetId` tác vụ khách quan hoặc gán nhãn chuyên gia độc lập, có cutoff thời gian).
- **Gap:** Nguy cơ sai lệch thống kê và phản biện học thuật về vòng lặp chứng minh (*circular validation*).
- **Mức độ nghiêm trọng:** **HIGH (P1)**
- **Đề xuất sửa:** Lọc `phase` triệt để qua `ExperimentSessionId` (sau Batch E), thêm cột `ConditionSequenceIndex` vào CSV `results`, tách `SatisfactionScore` theo `DEC-01`, và khóa nguyên tắc nhãn relevance độc lập trong giai đoạn Python Evaluation (Phase 4.3).
- **Acceptance criteria:** M10 `?phase=MAIN` có 0 bản ghi Pilot trong mọi bảng thống kê; CSV `results` có `ConditionSequenceIndex`; `SatisfactionScore` không còn copy từ `TrustScore`.
- **Dependencies:** Batch E + quyết định `DEC-01` & `DEC-05`.

### FIND-DC-04 — MEDIUM (P1) — Duplicate event race & `ExperimentSurveyResponses` còn lưu `UserId` trực tiếp
- **File path:** `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs` & `backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs`
- **Method / Line:** `InteractionsController.cs:154-175`, `ExperimentSurveyResponse:55` (`UserId`)
- **Hiện trạng thực tế:** Dedup `ClientSequence` chỉ kiểm tra trong C# `AnyAsync` trước khi `Add` (không có partial unique index DB `(UserId, SessionId, ClientSequence) WHERE ClientSequence IS NOT NULL`); đồng thời `ExperimentSurveyResponses` lưu cả `UserId` và `ParticipantCode` (giảm mức cô lập ẩn danh so với `ExperimentSessions`).
- **Expected behavior:** Có unique index DB chống race duplicate interaction; bảo toàn chuẩn ẩn danh trên mọi tập export nghiên cứu.
- **Gap:** Nguy cơ ghi trùng event khi mạng retry song song.
- **Mức độ nghiêm trọng:** **MEDIUM (P1)**
- **Đề xuất sửa:** Thêm partial unique index cho `(UserId, SessionId, ClientSequence)` trong migration Batch E; giữ nguyên quy tắc không xuất `UserId` ra CSV/M10.
- **Acceptance criteria:** Gửi 2 request song song cùng `(UserId, SessionId, ClientSequence)` chỉ lưu đúng 1 dòng trong `UserInteractions`.
- **Dependencies:** Batch E.
