# BÁO CÁO NGHIỆM THU TRIỂN KHAI P7 – ĐÁNH GIÁ EXPLANATION (P7.1) & KHẢO SÁT SAU THỰC NGHIỆM (P7.2: SUS, NASA-TLX, TRUST SCORE)

**Dự án:** AdaptiveDashboardResearch  
**Giai đoạn:** P7 – Recommendation Explanation Evaluation & Post-Experiment Survey  
**Vai trò thực hiện:** Senior Fullstack Engineer + Research Data Engineer  
**Trạng thái:** **HOÀN THÀNH 100% (90/90 Automated Tests PASS • Frontend Build 0 Errors)**

---

## 1. TỔNG QUAN KẾT QUẢ TRIỂN KHAI P7

Giai đoạn **P7** đã được hoàn thiện toàn diện ở cả 3 tầng **PostgreSQL Database**, **ASP.NET Core API** và **React TypeScript Frontend**, phục vụ trực tiếp cho việc thu thập dữ liệu thực nghiệm kiểm định giả thuyết **RQ3/H3** (hiệu quả hoàn thành tác vụ và trải nghiệm sử dụng hệ thống) và **RQ4/H4** (vai trò của lời giải thích Explanation đối với tính hữu ích và mức độ tin tưởng của người dùng):

| Hạng mục | Nội dung triển khai | Trạng thái |
|---|---|---|
| **P7.1 – Recommendation Explanation Feedback** | Mở rộng bảng `RecommendationFeedbacks` (`SessionId`, `UsefulnessScore 1..5`, `TrustScore 1..5`, `Comment`, `EvaluatedAt`), triển khai 3 API (`POST /api/recommendation-feedbacks`, `GET /api/recommendation-feedbacks/me`, `GET /api/experiments/sessions/{sessionId}/recommendation-feedbacks`) và giao diện đánh giá ngay dưới lời giải thích trên Widget `W15` (`RecommendationCard.tsx`). | **100% PASS** |
| **P7.2 – Post-Experiment Survey (SUS + NASA-TLX + Trust Score)** | Mở rộng `ExperimentSessions` (`NasaTlxScore`, `TrustScore`), tạo bảng `ExperimentSurveyResponses` lưu toàn bộ câu trả lời gốc (`Sus1..Sus10`, 6 khía cạnh `NASA-TLX`, `Trust1..Trust5`, `RawAnswersJson`), triển khai 3 API (`POST /api/experiments/sessions/{sessionId}/survey`, `GET /api/experiments/sessions/{sessionId}/survey`, `GET /api/experiments/sessions/me/survey-status`) và giao diện khảo sát đa bước trên `ExperimentModal.tsx`. | **100% PASS** |
| **Research Integrity & Security** | Không tự tạo dữ liệu khảo sát giả; chặn đánh giá Explanation trùng lặp trên cùng một đề xuất (`409 Conflict`); chặn nộp khảo sát trùng lặp trên cùng một phiên thực nghiệm (`409 Conflict`); bảo vệ quyền riêng tư giữa những người tham gia (`403 Forbidden` khi đọc/sửa dữ liệu phiên của người khác). | **100% PASS** |

---

## 2. CHI TIẾT KIẾN TRÚC DATABASE & BACKEND (GIAI ĐOẠN 3)

### 2.1. Mô hình Dữ liệu PostgreSQL (Additive Non-Destructive Schema)
Các thay đổi schema được cập nhật trong [LayoutAndRecommendationEntities.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/LayoutAndRecommendationEntities.cs), [ExperimentEntities.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Entities/ExperimentEntities.cs), [ApplicationDbContext.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Data/ApplicationDbContext.cs) và khởi tạo an toàn bằng `ALTER TABLE ... ADD COLUMN IF NOT EXISTS` / `CREATE TABLE IF NOT EXISTS` trong [AcademicP2Seeder.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Seeding/AcademicP2Seeder.cs#L120-L202) (không xóa hay reset bất kỳ dữ liệu nào):

1. **Bảng `RecommendationFeedbacks` (P7.1):**
   - `SessionId` (`uuid nullable`, FK -> `ExperimentSessions.Id` `ON DELETE SET NULL`)
   - `UsefulnessScore` (`integer nullable`, `CHECK BETWEEN 1 AND 5`)
   - `TrustScore` (`integer nullable`, `CHECK BETWEEN 1 AND 5`)
   - `Comment` (`varchar(500) nullable`)
   - `EvaluatedAt` (`timestamptz nullable`)
   - `FeedbackAction` (`CHECK IN ('ACCEPTED', 'REJECTED', 'IGNORED', 'UNDO', 'EVALUATED')`)
2. **Bảng `ExperimentSessions` & `ExperimentSurveyResponses` (P7.2):**
   - Trên `ExperimentSessions`: Bổ sung `NasaTlxScore (0.0..100.0)` và `TrustScore (1.0..5.0)` bên cạnh `SusScore (0.0..100.0)` và `SatisfactionScore (1.0..5.0)`.
   - Bảng mới `ExperimentSurveyResponses` (Unique Index trên `ExperimentSessionId`):
     - Lưu 10 cột câu trả lời gốc SUS: `Sus1` .. `Sus10` (`1..5`) và `SusScore` (`0..100`).
     - Lưu 6 cột câu trả lời gốc NASA-TLX: `NasaMentalDemand`, `NasaPhysicalDemand`, `NasaTemporalDemand`, `NasaPerformance`, `NasaEffort`, `NasaFrustration` (`0..100`), `NasaScoringMethod = 'RAW_NASA_TLX_MEAN_0_100'`, và `NasaTlxScore` (`0..100`).
     - Lưu 5 cột câu trả lời gốc Trust Score: `Trust1` .. `Trust5` (`1..5`) và `TrustScore` (`1.0..5.0`).
     - Lưu `RawAnswersJson (jsonb)`, `GeneralComment (varchar(1000))`, `SubmittedAt (timestamptz)`.

### 2.2. Công thức Tính điểm Chuẩn Nghiên cứu tại Backend
Được cài đặt tường minh và kiểm thử đơn vị tại [ExperimentsController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs#L76-L152):
1. **System Usability Scale (SUS – John Brooke, 1996):**
   $$\text{SUS} = 2.5 \times \left( \sum_{i \in \{1,3,5,7,9\}} (Q_i - 1) + \sum_{j \in \{2,4,6,8,10\}} (5 - Q_j) \right) \in [0, 100]$$
2. **NASA-TLX (Raw NASA-TLX / RTLX – Byers et al., 1989):**
   $$\text{NASA-TLX} = \frac{\text{MentalDemand} + \text{PhysicalDemand} + \text{TemporalDemand} + \text{Performance} + \text{Effort} + \text{Frustration}}{6.0} \in [0, 100]$$
3. **Trust Score (Recommendation & Explanation Trust Scale):**
   $$\text{TrustScore} = \frac{1}{5} \sum_{k=1}^{5} \text{Trust}_k \in [1.0, 5.0]$$

### 2.3. Danh sách API P7 đã triển khai
- [RecommendationFeedbacksController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/RecommendationFeedbacksController.cs):
  - `POST /api/recommendation-feedbacks`: Lưu đánh giá Explanation (`UsefulnessScore`, `TrustScore`, `Comment`), tự động gắn `SessionId` đang chạy nếu có, chặn đánh giá trùng lặp với `409 Conflict`, chặn đánh giá đề xuất của người khác với `403 Forbidden`.
  - `GET /api/recommendation-feedbacks/me`: Trả về danh sách đánh giá Explanation của người dùng hiện tại kèm điểm trung bình `averageUsefulnessScore` và `averageTrustScore`.
- [ExperimentsController.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs):
  - `POST /api/experiments/sessions`: Tự động đồng bộ `ExperimentSubjectMapping` (`UserId <-> ParticipantCode`) trước khi tạo phiên thực nghiệm thật trong PostgreSQL.
  - `GET /api/experiments/tasks`: Trả về danh sách tác vụ thực nghiệm theo đúng vai trò (`LEADERSHIP`, `LECTURER`, `STUDENT`).
  - `POST /api/experiments/results`: Ghi nhận thời gian hoàn thành tác vụ (`DurationMs`) và số lượt click vào PostgreSQL.
  - `GET /api/experiments/sessions/{sessionId}/recommendation-feedbacks`: Truy xuất các đánh giá Explanation thuộc phiên thực nghiệm (bảo vệ bằng kiểm tra chủ sở hữu phiên hoặc quyền `LEADERSHIP`/`ADMIN`).
  - `POST /api/experiments/sessions/{sessionId}/survey`: Tính điểm và lưu khảo sát sau thực nghiệm vào `ExperimentSurveyResponses` + cập nhật `ExperimentSessions` (chặn nộp trùng với `409 Conflict`, chặn nộp hộ người khác với `403 Forbidden`).
  - `GET /api/experiments/sessions/{sessionId}/survey`: Xem chi tiết câu trả lời gốc và điểm tổng hợp của phiên thực nghiệm.
  - `GET /api/experiments/sessions/me/survey-status`: Kiểm tra trạng thái phiên thực nghiệm và khảo sát hiện tại của người dùng.
  - `GET /api/experiments/metrics` (JSON & CSV): Xuất toàn bộ dữ liệu thực nghiệm kèm `SusScore`, `NasaTlxScore`, `TrustScore` và `explanationFeedbacks`.

---

## 3. CHI TIẾT TRIỂN KHAI FRONTEND (GIAI ĐOẠN 4)

1. **Biểu mẫu Đánh giá Explanation trực tiếp trên Widget `W15` ([RecommendationCard.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/widgets/RecommendationCard.tsx)):**
   - Ngay bên dưới khối **Giải thích (Explanation)** của từng đề xuất, người dùng có nút mở biểu mẫu **Đánh giá mức độ hữu ích & tin tưởng của lời giải thích (P7.1)**.
   - Cho phép chọn điểm **Hữu ích (1–5)**, **Tin tưởng (1–5)**, nhập **Nhận xét**, và gửi lên `POST /api/recommendation-feedbacks`.
   - Sau khi gửi thành công (hoặc khi tải lại trang từ `GET /api/recommendation-feedbacks/me`), thẻ đề xuất hiển thị huy hiệu xanh **"Đã đánh giá giải thích: Hữu ích X/5 • Tin tưởng Y/5"** và khóa không cho gửi trùng lặp.
2. **Trung tâm Thực nghiệm & Khảo sát Sau Thực nghiệm P7.2 ([ExperimentModal.tsx](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/modals/ExperimentModal.tsx)):**
   - Kết nối 100% với PostgreSQL qua [experimentService.ts](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/services/experimentService.ts) (loại bỏ hoàn toàn mock `sess-${Date.now()}`).
   - **Tab 1 – Tác vụ Thực nghiệm:** Hiển thị các tác vụ từ `GET /api/experiments/tasks` phù hợp với từng vai trò (`LEADERSHIP`, `LECTURER`, `STUDENT`), bấm giờ thời gian thực và lưu kết quả thật qua `POST /api/experiments/results`.
   - **Tab 2 – Khảo sát Sau Thực nghiệm P7.2:**
     - Thanh tiến trình hiển thị điểm dự kiến thời gian thực (`SUS`, `NASA-TLX`, `Trust Score`).
     - **Phần A:** Đúng 10 câu hỏi SUS chuẩn thang 1–5.
     - **Phần B:** Đủ 6 khía cạnh NASA-TLX thang 0–100.
     - **Phần C:** 5 câu hỏi Trust Score về Recommendation & Explanation thang 1–5 + ô nhập nhận xét định tính.
     - **Bước xác nhận trước khi gửi:** Hiển thị hộp thoại xác nhận tóm tắt điểm trước khi ghi chính thức vào PostgreSQL.
     - **Màn hình hoàn thành:** Hiển thị thẻ tổng hợp 3 chỉ số `SUS / 100`, `Raw NASA-TLX / 100`, `Trust Score / 5.0` đã lưu trong PostgreSQL và nút tạo phiên thực nghiệm mới nếu muốn chạy lượt thử nghiệm tiếp theo.

---

## 4. KẾT QUẢ KIỂM THỬ TỰ ĐỘNG TOÀN HỆ THỐNG (GIAI ĐOẠN 5 – 90/90 PASS)

Bộ kiểm thử mới [ExperimentEvaluationP7Tests.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/ExperimentEvaluationP7Tests.cs) gồm **6 kịch bản kiểm thử đơn vị và tích hợp chuyên sâu cho P7**:
- `Test01_Unit_Sus_NasaTlx_And_TrustScore_Formulas_MatchResearchStandards`: Kiểm증 chính xác tuyệt đối công thức toán học của SUS (`0..100`), Raw NASA-TLX (`0..100`) và Trust Score (`1.0..5.0`).
- `Test02_P71_SubmitExplanationFeedback_PersistsToPostgreSQL_LinksSession_And_BlocksDuplicatesWith409`: Kiểm thử luồng gửi đánh giá Explanation, tự động liên kết `SessionId`, truy xuất qua `/me` và `/sessions/{sessionId}/recommendation-feedbacks`, và chặn gửi trùng lặp (`409 Conflict`).
- `Test03_P71_ValidationAndSecurity_BlocksOutOfRangeScoresWith400_And_BlocksOtherUserWith403`: Kiểm thử chặn điểm ngoài thang 1–5 (`400 Bad Request`) và chặn đánh giá đề xuất của người dùng khác (`403 Forbidden`).
- `Test04_P72_PostExperimentSurvey_SavesRawAnswers_ComputesScores_UpdatesSession_And_BlocksDuplicateSubmission`: Kiểm thử luồng tạo phiên, hoàn thành tác vụ, nộp khảo sát SUS + NASA-TLX + Trust Score, đối chiếu dữ liệu gốc trong `ExperimentSurveyResponses`, đồng bộ điểm lên `ExperimentSessions`, kiểm tra `/sessions/me/survey-status` và chặn nộp khảo sát trùng (`409 Conflict`).
- `Test05_P72_Security_UserCannotReadOrSubmitSurveyForAnotherParticipantsSession_Returns403`: Kiểm thử bảo mật không cho phép người tham gia đọc hoặc gửi khảo sát vào phiên thực nghiệm của người khác (`403 Forbidden`).
- `Test06_ResearchExport_LeadershipCanRetrieveAggregatedMetricsAndSurveys`: Kiểm thử xuất dữ liệu nghiên cứu JSON và CSV tại `GET /api/experiments/metrics`.

### Bảng Tổng hợp Regression Test Toàn Dự Án (`P0 → P7`)
| Giai đoạn | File Test | Số lượng Test | Kết quả |
|---|---|---|---|
| **P0 – Login & RBAC** | [AuthAndRbacP0Tests.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/AuthAndRbacP0Tests.cs) | 9 | **9/9 PASS** |
| **P1 – Excel User Import** | [UserExcelImportP1Tests.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/UserExcelImportP1Tests.cs) | 20 | **20/20 PASS** |
| **P2 – Academic & Dashboard Data** | [AcademicDataP2Tests.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/AcademicDataP2Tests.cs) | 15 | **15/15 PASS** |
| **P3 – Widget Catalog & D0/D1 Grid** | [WidgetAndLayoutP3Tests.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs) | 16 | **16/16 PASS** |
| **P4 – Interaction Tracking** | [InteractionTrackingP4Tests.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/InteractionTrackingP4Tests.cs) | 7 | **7/7 PASS** |
| **P5 – Preference & Recommendation Engine** | [RecommendationEngineP5Tests.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/RecommendationEngineP5Tests.cs) | 10 | **10/10 PASS** |
| **P6 – Adaptive Dashboard D2 & Preview/Undo** | [AdaptiveDashboardP6Tests.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/AdaptiveDashboardP6Tests.cs) | 7 | **7/7 PASS** |
| **P7 – Explanation Feedback & Survey (SUS/NASA-TLX/Trust)** | [ExperimentEvaluationP7Tests.cs](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/ExperimentEvaluationP7Tests.cs) | 6 | **6/6 PASS** |
| **TỔNG CỘNG** | **8 Bộ Test Tích Hợp** | **90 Tests** | **90/90 PASS (100%)** |
