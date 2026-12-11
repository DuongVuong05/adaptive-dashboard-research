# PHASE 3.8A – KẾ HOẠCH TRIỂN KHAI KỸ THUẬT CHO 11 GAP (IMPLEMENTATION PLAN)

**Dự án:** AdaptiveDashboardResearch  
**Mục đích:** Lập kế hoạch triển khai chi tiết cho **11 GAP (`GAP-01` → `GAP-11`)** từ Phase 3.7 để làm cơ sở cho Phase 3.8B.  
**Chế độ:** **DOCUMENTATION ONLY** — chưa sửa bất kỳ dòng code hay SQL nào. Mọi đường dẫn chưa kiểm tra trực tiếp đều ghi rõ **`UNKNOWN`** theo quy tắc trung thực.

---

## PHẦN A – CÁC GAP TRƯỚC PILOT (PRE-PILOT: `GAP-01` → `GAP-08`)

---

### GAP-01: Backup / Restore và Live DB Migration (`adaptive_dashboard_db`)
1. **Mục tiêu:** Sao lưu an toàn toàn bộ live DB, xác minh khả năng khôi phục và áp dụng 2 migration UP còn thiếu lên `adaptive_dashboard_db`.
2. **File/module dự kiến ảnh hưởng:**
   - `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Preflight_InspectSchemaAndData.sql`
   - `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/000_Phase1_Phase2_PrerequisiteSchema_Up.sql`
   - `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/001_GroupA_MultiConditionSurveys_Up.sql`
   - Rollback scripts: `001_GroupA_MultiConditionSurveys_Down.sql`, `000_Phase1_Phase2_PrerequisiteSchema_Down.sql`
3. **Công việc cần thực hiện:** Dừng Backend live → chạy `pg_dump -F c` → xác minh `pg_restore --list` & diễn tập restore trên DB tạm → chạy `000_Preflight` → chạy `000_Prerequisite_Up` → chạy `001_GroupA_Up` bằng `psql -v ON_ERROR_STOP=1 -f` (UTF-8) → chạy lại `000_Preflight` post-check.
4. **Dependencies:** Hoàn tất tất cả thay đổi schema (nếu có từ `GAP-06`, `GAP-07`, `GAP-08`) + phê duyệt riêng trước khi chạm live DB.
5. **Test cần chạy:** Preflight/Post-check SQL schema, kiểm tra restore trên DB tạm, Pre-Pilot Smoke Test `PT-01`→`PT-09`.
6. **Database impact:** **Trực tiếp trên Live DB `adaptive_dashboard_db`** (additive: thêm cột `ExperimentPhase`, `ShowExplanations`, mở rộng constraint, nâng cấp unique index khảo sát 1–1 → 1–N).
7. **Rủi ro:** Lỗi encoding nếu dùng PowerShell pipe; dữ liệu cũ có giá trị không hợp lệ làm fail precondition; gián đoạn dịch vụ nếu không dừng Backend trước.
8. **Điều kiện nghiệm thu:** Có file `.dump` đã verify restore + SHA-256; cả 2 script UP `COMMIT` 0 lỗi; Post-check xác nhận đủ 5 tiêu chí schema.
9. **Có cần GVHD xác nhận hay không:** **CÓ** (phê duyệt mở giai đoạn Pilot).
10. **Có cần người dùng phê duyệt trước khi thực hiện hay không:** **BẮT BUỘC CÓ** (phê duyệt riêng cho thao tác live DB).

---

### GAP-02: Kiểm thử Pointer Drag thực tế trên `D2` (`PT-05`)
1. **Mục tiêu:** Xác minh trực tiếp bằng thao tác kéo-thả chuột (pointer drag) trên trình duyệt thật rằng `D2` cho phép kéo-thả widget, lưu (`Save`), giữ nguyên vị trí sau reload và hoàn tác (`Undo`), đồng thời `D0` khóa kéo-thả.
2. **File/module dự kiến ảnh hưởng:**
   - Kiểm thử trên: `frontend/src/components/grid/DashboardGrid.tsx`, `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs` (không sửa code trừ khi phát hiện bug).
3. **Công việc cần thực hiện:** Chạy kịch bản pointer drag thực tế trên Chrome thật (profile test cô lập `C:\Temp\ChromePilotTest`) trỏ vào `adaptive_dashboard_test_isolated`, chụp ảnh bằng chứng trước/sau Drag, sau Save+Reload và sau Undo; kiểm tra `D0` không kéo được.
4. **Dependencies:** Không bị chặn bởi GVHD (có thể chạy độc lập trên test DB cô lập; sau đó chạy lại trên môi trường triển khai trong `PT-05`).
5. **Test cần chạy:** Browser E2E Pointer Drag (`D2` Drag → Save → F5 Reload → Undo; `D0` drag blocked), 0 JS console errors.
6. **Database impact:** Không có trên Live DB (chỉ ghi `DashboardLayouts` trên test DB cô lập).
7. **Rủi ro:** Lỗi sự kiện chuột trên React Grid Layout hoặc mất tọa độ `PosX/PosY` khi reload nếu có bug chưa phát hiện.
8. **Điều kiện nghiệm thu:** Có ảnh bằng chứng thực tế xác nhận tọa độ thay đổi được lưu đúng sau F5, `Undo` phục hồi đúng bố cục gốc, và `D0` khóa hoàn toàn.
9. **Có cần GVHD xác nhận hay không:** **KHÔNG.**
10. **Có cần người dùng phê duyệt trước khi thực hiện hay không:** **CÓ** (cho phép thực thi Phase 3.8B trên test DB cô lập).

---

### GAP-03: Đồng bộ Metadata `W12 / W13 / W15`
1. **Mục tiêu:** Khắc phục lỗi `AcademicP2Seeder.cs:759-762` ghi đè tên/mô tả DB của `W12`, `W13`, `W15` sai lệch so với kế hoạch gốc (`W12 = Tiến độ học tập cá nhân`, `W13 = Lịch học`, `W15 = Công việc ưu tiên`) và `DashboardController.StandardWidgetTitles`.
2. **File/module dự kiến ảnh hưởng:**
   - `backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs` (dòng 747–764)
   - `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/` (có thể cần script SQL cập nhật dữ liệu `Widgets` nếu áp dụng lên DB đã seed — `UNKNOWN` tên file migration mới cho đến Phase 3.8B)
3. **Công việc cần thực hiện:** Chuẩn hóa câu lệnh `UPDATE "Widgets"` trong `AcademicP2Seeder.cs:759-762` khớp 100% với `DatabaseSeeder.cs:164-168` và bảng II.2 của kế hoạch gốc; xác minh hiển thị nhất quán ở cả API catalog lẫn DB.
4. **Dependencies:** Không bị chặn bởi quyết định học thuật (là lỗi drift so với kế hoạch gốc).
5. **Test cần chạy:** `dotnet build`, `63/63` backend tests trên test DB cô lập, truy vấn kiểm tra `SELECT "Code","Name","Description" FROM "Widgets" WHERE "Code" IN ('W12','W13','W15')`.
6. **Database impact:** Cập nhật dữ liệu (`UPDATE` 3 dòng `Name`/`Description` bảng `"Widgets"`, không đổi schema).
7. **Rủi ro:** Rất thấp (chỉ sửa văn bản mô tả sai).
8. **Điều kiện nghiệm thu:** Cả DB `"Widgets"`, `DatabaseSeeder.cs`, `AcademicP2Seeder.cs` và `DashboardController.cs` đồng nhất 100% tên 15 widgets theo bảng II.2 kế hoạch gốc.
9. **Có cần GVHD xác nhận hay không:** **KHÔNG** (khôi phục đúng tài liệu gốc).
10. **Có cần người dùng phê duyệt trước khi thực hiện hay không:** **CÓ** (phê duyệt bắt đầu Phase 3.8B).

---

### GAP-04: Bổ sung `ExperimentTasks` còn thiếu cho phương án `4/4/4`
1. **Mục tiêu:** Bổ sung 4 tác vụ còn thiếu (`LEA-T2`→W02, `LEA-T3`→W03, `STU-T3`→W12, `STU-T4`→W13) và thống nhất quy ước mã tác vụ (`LEA-T1..T4`, `T1..T4`, `STU-T1..T4`) nếu phương án `4/4/4` được GVHD phê duyệt.
2. **File/module dự kiến ảnh hưởng:**
   - `backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs` (dòng 735–744)
   - `backend/AdaptiveDashboard.Backend/Seeding/DatabaseSeeder.cs` (dòng 205–213)
   - `backend/AdaptiveDashboard.Tests/Phase2GroupATests.cs`, `ExperimentEvaluationP7Tests.cs` (cập nhật kỳ vọng số lượng task theo role nếu thay đổi)
   - Script SQL seed dữ liệu mới (nếu tách riêng — `UNKNOWN` tên file cho đến Phase 3.8B)
3. **Công việc cần thực hiện:** Sau khi GVHD duyệt nội dung đề bài 12 tác vụ, thêm 4 bản ghi `ExperimentTasks` idempotent (`ON CONFLICT DO NOTHING`), không làm hỏng FK của `ExperimentResults` lịch sử.
4. **Dependencies:** **Phụ thuộc `DEC-02`** (GVHD phê duyệt `4/4/4` và nội dung câu hỏi) + `GAP-03` (tên `W12`/`W13` chuẩn) + `GAP-05` (dữ liệu nghiệp vụ đủ cho `W02`/`W03`/`W12`/`W13`).
5. **Test cần chạy:** `dotnet test` toàn bộ suite (`Phase2GroupATests`, `ExperimentEvaluationP7Tests`), kiểm tra `GET /api/experiments/tasks` trả đúng 4 task cho mỗi vai trò và `EvaluateSessionCompletionReadiness` yêu cầu đủ $4 \times 3 = 12$ kết quả + 3 khảo sát.
6. **Database impact:** Thêm 4 dòng vào bảng `"ExperimentTasks"` (không xóa/đè task cũ đang có FK).
7. **Rủi ro:** Đổi `TaskCode` của task cũ đang có `ExperimentResults` có thể ảnh hưởng truy vấn lịch sử; phải bảo toàn UUID/FK hoặc chỉ thêm mới.
8. **Điều kiện nghiệm thu:** Mỗi vai trò (`LEADERSHIP`, `LECTURER`, `STUDENT`) có đủ 4 tác vụ active, khớp widget mục tiêu và hoàn thành được trong cả `D0/D1/D2`.
9. **Có cần GVHD xác nhận hay không:** **BẮT BUỘC CÓ (`DEC-02`).**
10. **Có cần người dùng phê duyệt trước khi thực hiện hay không:** **CÓ.**

---

### GAP-05: Chuẩn bị Business Data và Research Accounts
1. **Mục tiêu:** Bảo đảm dữ liệu nghiệp vụ đầy đủ, nhất quán, có đáp án xác định cho cả 12 tác vụ (đặc biệt bổ sung SV nguy cơ cho `W08`/`T3`, cập nhật `DueDate` bài tập phù hợp thời điểm Pilot) và chuẩn bị quy trình tạo tài khoản nghiên cứu độc lập (gắn `Student`/`Enrollments`/`Grades`/`AcademicClass` cho `PILOT_STU_*` và `LecturerUserId` cho `PILOT_LEC_*`).
2. **File/module dự kiến ảnh hưởng:**
   - `backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs`
   - `backend/AdaptiveDashboard.Backend/Controllers/AdminAccountController.cs` (kiểm tra quy trình tạo tài khoản thật — chi tiết bên trong hiện `UNKNOWN`, cần kiểm tra ở Phase 3.8B)
   - Script tạo tài khoản/dữ liệu Pilot riêng (dự kiến mới — `UNKNOWN`)
3. **Công việc cần thực hiện:** Chuẩn hóa dữ liệu SV nguy cơ (chuyên cần < 80% / điểm < 4.0) để `W08` có số liệu > 0; chuẩn hóa hạn nộp bài tập; thiết kế quy trình gắn hồ sơ học vụ cho tài khoản `STUDENT`/`LECTURER` nghiên cứu mới; bảo đảm không dùng tài khoản demo (`*.demo`).
4. **Dependencies:** **Phụ thuộc `DEC-02`** (danh mục tác vụ) và **`DEC-04`** (cỡ mẫu Pilot).
5. **Test cần chạy:** RBAC tests (`Phase1RbacDataScopeTests`), kiểm tra API `W01–W15` cho từng tài khoản test của 3 vai trò xác nhận có dữ liệu thật và đáp án rõ ràng.
6. **Database impact:** Ghi dữ liệu nghiệp vụ giả lập chuẩn & tài khoản nghiên cứu (chỉ thực hiện trên Live DB sau khi có phê duyệt riêng).
7. **Rủi ro:** Tài khoản SV mới không có bản ghi `Student`/`Enrollments` dẫn đến `W10–W13` rỗng; dữ liệu `DueDate` quá hạn gây nhiễu tác vụ `T4`/`STU-T2`.
8. **Điều kiện nghiệm thu:** Tài khoản độc lập ở cả 3 vai trò hiển thị đủ dữ liệu thật trên mọi widget được phân quyền; `W08` có số SV nguy cơ xác định > 0; 0 tài khoản demo hoạt động.
9. **Có cần GVHD xác nhận hay không:** **CÓ (`DEC-04` về cỡ mẫu & `DEC-02` về dữ liệu đề bài).**
10. **Có cần người dùng phê duyệt trước khi thực hiện hay không:** **BẮT BUỘC CÓ** (tạo tài khoản/dữ liệu thật).

---

### GAP-06: Server-side `CorrectAnswer` Validation
1. **Mục tiêu:** Triển khai cơ chế xác thực đáp án phía server cho `ExperimentTasks` theo đúng bảng schema kế hoạch gốc (dòng 243), loại bỏ việc tin tưởng mù quáng `IsSuccessful` do client gửi.
2. **File/module dự kiến ảnh hưởng:**
   - `backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs` (`ExperimentTask`, `ExperimentResult`)
   - `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` (`SubmitResult`, dòng 44, 393)
   - `frontend/src/api/types/dtos.ts`, `frontend/src/api/services/experimentService.ts`, `frontend/src/components/modals/ExperimentModal.tsx`
   - Migration SQL mới (`002_*_Up.sql` / `_Down.sql` — `UNKNOWN` tên chính thức cho đến Phase 3.8B)
3. **Công việc cần thực hiện:** Thêm cột `CorrectAnswer` (và tùy chọn `AnswerNormalizationRule`) vào `ExperimentTasks`, thêm `SubmittedAnswer` vào `ExperimentResults`; trong `SubmitResult`, Backend chuẩn hóa và đối chiếu `SubmittedAnswer` với `CorrectAnswer` để tự tính `IsSuccessful` (bỏ qua giá trị `IsSuccessful` client gửi); cập nhật UI `ExperimentModal` có ô nhập/chọn đáp án trước khi nộp tác vụ.
4. **Dependencies:** **Phụ thuộc `DEC-02`** (GVHD duyệt bộ câu hỏi & đáp án chuẩn) + `GAP-04` + `GAP-05`.
5. **Test cần chạy:** Unit test so khớp đáp án (đúng/sai/hoa-thường/khoảng trắng/số thập phân), Integration test xác nhận client gửi `isSuccessful: true` với đáp án sai vẫn bị Backend ghi `IsSuccessful = false`, Browser smoke test.
6. **Database impact:** **Cần Migration SQL mới** (thêm cột nullable `CorrectAnswer` trên `ExperimentTasks`, `SubmittedAnswer` trên `ExperimentResults` — additive, không phá vỡ dữ liệu cũ).
7. **Rủi ro:** Chuẩn hóa chuỗi tiếng Việt/số thập phân quá chặt có thể chấm sai đáp án đúng (ví dụ `7,5` vs `7.5` hoặc khoảng trắng thừa).
8. **Điều kiện nghiệm thu:** 100% lượt nộp tác vụ được Backend tự tính `IsSuccessful` từ `SubmittedAnswer` vs `CorrectAnswer`; client không thể tự giả mạo `IsSuccessful = true`.
9. **Có cần GVHD xác nhận hay không:** **BẮT BUỘC CÓ (`DEC-02`).**
10. **Có cần người dùng phê duyệt trước khi thực hiện hay không:** **BẮT BUỘC CÓ** (thay đổi code + schema migration).

---

### GAP-07: Tách `TrustScore` và `SatisfactionScore`
1. **Mục tiêu:** Chấm dứt việc gán trùng `session.SatisfactionScore = computedTrust` tại `ExperimentsController.cs:908`, tách bạch hoàn toàn biến `TrustScore` (độ tin cậy) và `SatisfactionScore` (mức độ hài lòng).
2. **File/module dự kiến ảnh hưởng:**
   - `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` (dòng 908 và phần nhận/xuất survey)
   - `backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs` (nếu thêm cột câu hỏi Satisfaction riêng — tùy lựa chọn `DEC-01`)
   - `frontend/src/components/modals/ExperimentModal.tsx`, `frontend/src/api/types/dtos.ts`, `frontend/src/api/services/experimentService.ts` (nếu thêm câu hỏi Satisfaction)
   - Migration SQL mới (chỉ cần nếu chọn Phương án 1 thêm cột câu hỏi riêng — `UNKNOWN` tên file)
3. **Công việc cần thực hiện:** Bỏ dòng gán `session.SatisfactionScore = computedTrust`; triển khai thang đo `SatisfactionScore` độc lập (1–3 câu Likert 1–5) hoặc giữ `SatisfactionScore = null` / loại khỏi báo cáo theo đúng lựa chọn của GVHD ở `DEC-01`.
4. **Dependencies:** **Phụ thuộc trực tiếp `DEC-01`** (GVHD chọn Phương án 1 hay 2).
5. **Test cần chạy:** Unit/Integration test xác nhận `SatisfactionScore` không bị sao chép từ `TrustScore`; kiểm tra M10 CSV `surveys` trên Excel.
6. **Database impact:** Không có nếu chọn bỏ gán trùng; có migration additive nếu thêm cột câu hỏi Satisfaction riêng.
7. **Rủi ro:** Làm tăng số câu hỏi khảo sát (hiện 21 câu × 3 điều kiện = 63 câu) nếu thêm quá nhiều câu Satisfaction.
8. **Điều kiện nghiệm thu:** `TrustScore` và `SatisfactionScore` độc lập 100% trong Backend, DB và CSV xuất ra.
9. **Có cần GVHD xác nhận hay không:** **BẮT BUỘC CÓ (`DEC-01`).**
10. **Có cần người dùng phê duyệt trước khi thực hiện hay không:** **CÓ.**

---

### GAP-08: Tách `D2` Learning Phase và Evaluation Phase (Khóa Profile)
1. **Mục tiêu:** Triển khai đúng yêu cầu kế hoạch gốc (dòng 313) và `DEC-06`: tách **Learning Phase** (thu thập hành vi xây dựng `UserPreferences`) khỏi **Evaluation Phase** (**khóa `UserPreferences` profile** trước khi đánh giá, không dùng tương tác trong Evaluation Phase để thay đổi profile trong cùng lượt đánh giá).
2. **File/module dự kiến ảnh hưởng:**
   - `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs` (kiểm tra cờ khóa cập nhật `UserPreferences` khi phiên đang ở Evaluation Phase)
   - `backend/AdaptiveDashboard.Backend/Controllers/PreferencesController.cs` (kiểm tra khóa `ExplicitScore` trong Evaluation Phase nếu cần)
   - `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` & `Entities/ExperimentEntities.cs` (lưu trạng thái stage `LEARNING` / `EVALUATION` hoặc cờ `IsProfileFrozen` — chi tiết thiết kế chờ Phase 3.8B)
   - `frontend/src/components/modals/ExperimentModal.tsx`, `frontend/src/context/DashboardContext.tsx`
   - Migration SQL mới nếu thêm cột trên `ExperimentSessions` (`UNKNOWN` tên file cho đến Phase 3.8B)
3. **Công việc cần thực hiện:** Thiết kế luồng 2 bước rõ ràng cho `D2`: (1) Learning Phase (cho phép ghi nhận tương tác, cập nhật `UserPreferences`, xem/chấp nhận gợi ý); (2) bấm chuyển sang Evaluation Phase → Backend bật khóa profile (vẫn log `UserInteractions` có gắn metadata `EVALUATION` để đo `ClickCount`, nhưng **không** cập nhật `UserPreferences` và không đổi đề xuất trong suốt lượt đánh giá).
4. **Dependencies:** **Phụ thuộc `DEC-06`** (và `DEC-04` nếu Explainability ON/OFF chạy within-subject trên `D2`).
5. **Test cần chạy:** Integration test xác nhận tương tác trong Learning Phase cập nhật `UserPreferences`, còn tương tác sau khi chuyển sang Evaluation Phase vẫn ghi vào `UserInteractions` nhưng **không** làm thay đổi `UserPreferences.ImplicitScore`/`ExplicitScore`/`PreferenceScore`.
6. **Database impact:** Có thể cần thêm 1 cột trạng thái (`D2Stage` / `IsProfileLocked`) trên `ExperimentSessions` (additive).
7. **Rủi ro:** Người tham gia quên chuyển từ Learning Phase sang Evaluation Phase; cần nút chuyển trạng thái rõ ràng trên UI.
8. **Điều kiện nghiệm thu:** Đảm bảo không rò rỉ dữ liệu Evaluation Phase vào preference profile trong cùng lượt đánh giá; có test tự động chứng minh.
9. **Có cần GVHD xác nhận hay không:** **BẮT BUỘC CÓ (`DEC-06`).**
10. **Có cần người dùng phê duyệt trước khi thực hiện hay không:** **BẮT BUỘC CÓ.**

---

## PHẦN B – CÁC GAP TRƯỚC MAIN STUDY (PRE-MAIN: `GAP-09` → `GAP-11`)

---

### GAP-09: Python Offline Evaluation `A0–A3` & Tách tín hiệu `LIKE`/`DISLIKE`
1. **Mục tiêu:** Xây dựng pipeline đánh giá offline bằng Python cho `A0`, `A1`, `A2`, `A3` (+ `POPULARITY`, `RECENCY_AWARE`) tính `NDCG@K`, `Precision@K`, `MRR@K` ($K=3,5$) trên **independent relevance labels** và tách sạch explicit feedback `LIKE`/`DISLIKE` khỏi implicit feedback.
2. **File/module dự kiến ảnh hưởng:**
   - `backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs` (dòng 673–674: xem xét không cộng `LIKE`/`DISLIKE` vào `ImplicitScore`)
   - `scripts/` (các script hiện có: `extract_experiment_data.py`, `prepare_experiment_dataset.py`, `validate_experiment_data.py`; dự kiến thêm script mới `evaluate_ablation_offline.py` và `analyze_experiment_stats.py` — tên chính thức `UNKNOWN` cho đến Phase 3.8B)
3. **Công việc cần thực hiện:** Chuẩn hóa định dạng file nhãn relevance độc lập (không lấy ranking score làm ground truth); tách tập theo người dùng (*user-level split*); viết script Python tái tạo xếp hạng `A0–A3`/`POPULARITY`/`RECENCY_AWARE` và tính `NDCG@K`, `Precision@K`, `MRR@K` kèm kiểm định thống kê (Wilcoxon/Friedman, CI 95%, effect size).
4. **Dependencies:** **Phụ thuộc `DEC-05`** (phê duyệt phương pháp independent relevance labels) + dữ liệu tương tác sạch từ Pilot/Main.
5. **Test cần chạy:** Unit test Python (pytest) kiểm tra công thức `NDCG@K`, `Precision@K`, `MRR@K` trên tập mẫu cố định; kiểm tra xác nhận 0 rò rỉ ranking score vào ground truth; kiểm tra tách sạch `LIKE`/`DISLIKE` khỏi `ImplicitScore`.
6. **Database impact:** Không thay đổi schema (chỉ đọc dữ liệu xuất từ PostgreSQL/CSV).
7. **Rủi ro:** Nhãn relevance không độc lập gây thiên lệch xác nhận; lẫn `LIKE`/`DISLIKE` vào `ImplicitScore` làm sai lệch kết quả so sánh `A1` vs `A2` vs `A3`.
8. **Điều kiện nghiệm thu:** Script chạy tái lập được (reproducible), tạo bảng kết quả `A0–A3` và biểu đồ khoa học; xác minh rõ bằng chứng code trước khi tuyên bố PASS.
9. **Có cần GVHD xác nhận hay không:** **BẮT BUỘC CÓ (`DEC-05`).**
10. **Có cần người dùng phê duyệt trước khi thực hiện hay không:** **CÓ.**

---

### GAP-10: `ConditionSequenceIndex` trong CSV `results` và Latin Square Automation
1. **Mục tiêu:** Xuất trực tiếp cột `ConditionSequenceIndex` trong header M10 CSV `dataset=results` và tự động hóa phân bổ cân bằng `ConditionOrder` (3 thứ tự Latin Square hoặc 6 permutations theo `DEC-03`) ở Backend cho Main Study.
2. **File/module dự kiến ảnh hưởng:**
   - `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs` (`StartSession`, `GetMetrics` dòng 1602–1622)
   - `frontend/src/components/modals/ExperimentModal.tsx` (hiển thị thứ tự được Backend gán tự động cho Main Study)
   - `backend/AdaptiveDashboard.Tests/Phase2GroupATests.cs`, `Phase2UnitTests` (cập nhật test header CSV & auto-assignment)
3. **Công việc cần thực hiện:** Thêm cột `ConditionSequenceIndex` vào CSV `dataset=results` (giữ UTF-8 BOM); cài bộ đếm vòng xoay cân bằng theo `RoleId` cho `ExperimentPhase = MAIN` trong `StartSession`.
4. **Dependencies:** **Phụ thuộc `DEC-03`** (chốt 3 Latin Square vs 6 permutations) và **`DEC-05`** (Exit Criteria).
5. **Test cần chạy:** Integration test `Integration06` xác nhận header CSV có `ConditionSequenceIndex` đúng giá trị; test tạo 6/9 phiên liên tiếp cùng role xác nhận phân bổ cân bằng đều giữa các thứ tự; mở kiểm tra CSV trên Microsoft Excel.
6. **Database impact:** Không cần thay đổi schema (`ConditionSequenceIndex` đã tồn tại trên `ExperimentResults`).
7. **Rủi ro:** Race condition khi nhiều thí sinh bấm bắt đầu cùng lúc nếu không đếm/gán trong transaction.
8. **Điều kiện nghiệm thu:** CSV `results` mở trên Excel hiển thị đúng cột `ConditionSequenceIndex`; phân bổ `ConditionOrder` cân bằng tự động trong Main Study.
9. **Có cần GVHD xác nhận hay không:** **CÓ (`DEC-03`, `DEC-05`).**
10. **Có cần người dùng phê duyệt trước khi thực hiện hay không:** **CÓ.**

---

### GAP-11: Loại bỏ tài liệu `SASRec` lỗi thời
1. **Mục tiêu:** Loại bỏ hoàn toàn các tham chiếu lỗi thời nhắc đến `RoleAwareSASRec` / `SASRec` như thành phần đang chạy trong 2 tài liệu kiến trúc phụ, đảm bảo toàn bộ bộ tài liệu mô tả thống nhất thuật toán thực tế (`A3 = 0.4R+0.4I+0.2E` + Recency half-life 7 ngày).
2. **File/module dự kiến ảnh hưởng:**
   - `docs/architecture/database-schema.md` (dòng 101)
   - `docs/architecture/frontend-design.md` (dòng 10, 52)
   - `docs/research/problem-statement.md` (dòng 28) & `docs/research/behavior-data-design.md` (dòng 5) — kiểm tra đồng bộ ghi chú *Future Work*
   - `docs/research/sequence-model-design.md` (kiểm tra nội dung hiện tại — `UNKNOWN` chi tiết dòng, cần đọc ở Phase 3.8B)
3. **Công việc cần thực hiện:** Chuyển mọi tham chiếu `SASRec`/`RoleAwareSASRec` sang ghi chú rõ là hướng mở rộng tương lai (*Future Work*) hoặc giá trị tương thích đọc lịch sử trong DB constraint; giữ nguyên mô tả thuật toán thực tế.
4. **Dependencies:** **Phụ thuộc `DEC-06`** (GVHD phê duyệt chuẩn hóa RQ/H theo thuật toán thực tế).
5. **Test cần chạy:** Rà soát toàn văn `Select-String` tìm `SASRec` trong `docs/` xác nhận không còn câu nào mô tả `SASRec` là đã triển khai.
6. **Database impact:** Không (giữ nguyên legacy values trong `CK_Recommendations_ModelName` để tương thích đọc).
7. **Rủi ro:** Không đáng kể.
8. **Điều kiện nghiệm thu:** 100% tài liệu trong `docs/` thống nhất mô tả thuật toán thực tế, 0 mâu thuẫn với mã nguồn.
9. **Có cần GVHD xác nhận hay không:** **CÓ (`DEC-06`).**
10. **Có cần người dùng phê duyệt trước khi thực hiện hay không:** **CÓ.**
