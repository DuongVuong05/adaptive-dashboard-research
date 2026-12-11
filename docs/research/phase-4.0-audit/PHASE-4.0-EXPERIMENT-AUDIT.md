# PHASE 4.0 — EXPERIMENT AUDIT

Đối chiếu toàn bộ module thực nghiệm với chuẩn khoa học: D0/D1/D2, PILOT/MAIN, Survey, Metrics.

---

## 1. D0/D1/D2 COMPLIANCE (PHẦN E)

### 1.1 Implementation thực tế

| Điều kiện | Backend | Frontend | Đánh giá |
|---|---|---|---|
| **D0** — Dashboard cố định | `GET /dashboard/layout?mode=D0` trả baseline in-memory: sắp theo `Widget.Code` ASC, `isLocked=true`, không draggable/resizable, version=1, **không persist**; `PUT` bị reject | Ẩn toolbar save/undo; chặn drag/resize (`DashboardGrid.tsx:69`); RecommendationCard **không render** (`:877`) | **PASS** — cố định thật |
| **D1** — Dashboard theo vai trò | Layout persist theo `(UserId, RoleId, D1)`; baseline sắp theo `RolePriorityOrder`; cho phép kéo thả/save/undo | Kéo thả được; toolbar đầy đủ; **NHƯNG RecommendationCard CÓ render** (`DashboardGrid.tsx:877` chỉ loại D0) | **PARTIAL** — vi phạm: D1 là điều kiện "không thích ứng" nhưng vẫn hiện card gợi ý + nút "Xem trước D2" → nhiễm điều kiện thực nghiệm (B-07a) |
| **D2** — Vai trò + hành vi | Layout persist `(UserId, RoleId, D2)`; **baseline mặc định GIỐNG D1** (RolePriorityOrder) — ranking KHÔNG tự động áp dụng; chỉ đổi layout khi user Preview→Accept (`AI_ADAPTATION`) | Card gợi ý + Preview/Accept/Reject | **PARTIAL** — "thích ứng" là thủ công, không có Learning Phase tự động; chưa có profile freeze |

### 1.2 Kiểm tra phân biệt thực nghiệm

| Kiểm tra | Kết quả |
|---|---|
| D0/D1/D2 có phân biệt được không? | ⚠ Phân biệt **một phần**: D0 khóa cứng (khác biệt rõ) ✓; D1 vs D2 khác nhau CHỈ ở việc hiện/ẩn panel gợi ý + khả năng Preview/Accept — **layout ban đầu giống hệt nhau**; D2 không tự thay đổi gì nếu user không thao tác |
| D0/D1 có vô tình hiện RecommendationCard không? | D0: không ✓. D1: **CÓ** ❌ |
| D1 có bị ảnh hưởng bởi hành vi không? | Layout D1 do user tự kéo; **không** bị ranking tự động đổi ✓ — nhưng card gợi ý hiển thị kết quả ranking → gây nhiễu |
| D2 dùng kết quả ranking giả? | ❌ dùng ranking thật (A3 default) — nhưng chỉ khi Accept |
| Cùng nguồn dữ liệu nghiệp vụ? | ✓ cùng overview/statistics/assignments |
| Khác biệt widget ngoài phạm vi? | ❌ không — cùng bộ widget theo role |
| Khác biệt quyền giữa 3 điều kiện? | ✓ không — cùng RBAC |
| Preview/Accept/Reject/Save/Undo/persist/visibility | Preview ✓, Accept ✓ (tạo version), Reject ✓ (status), Save ✓, Undo ✓ (layout), persist ✓, recommendation visibility ⚠ (D1 lộ) |
| D2 không Explanation vs có Explanation | ⚠ **Chưa phải 2 điều kiện thực nghiệm độc lập** — `ShowExplanations` chỉ ẩn UI; ranking/layout/preview giống hệt; API vẫn trả+lưu `reason`; thiết kế within/between-subjects chưa chốt (Phase 3.8A tự ghi nhận mâu thuẫn) |

### 1.3 Đối chiếu định nghĩa README vs đề cương

- **README (chưa commit):** D0 = layout mặc định cố định; D1 = tùy biến thủ công kéo thả; D2 = thích ứng tự động từ "thuật toán AI".
- **Đề cương/Phase docs:** D0 = cố định; D1 = theo vai trò; D2 = vai trò + hành vi.
- **Mã nguồn (`DomainConstants.cs:27-31`):** `D0Fixed`, `D1RoleBased`, `D2RoleAndBehavior` — khớp đề cương.
- → README **không khớp** với đề cương và mã nguồn (D1 trong README là "tùy biến thủ công" — thực chất mã nguồn cho phép kéo thả ở cả D1 và D2). **Cần thống nhất 1 định nghĩa duy nhất.**

## 2. EXPERIMENT SESSIONS (G1)

| Endpoint | Trạng thái | Ghi chú |
|---|---|---|
| POST `/experiments/sessions` | ⚠ | Nhận `InitialCondition` (D0/D1, else D2), `ConditionOrder` (default "D0→D1→D2"), `ExperimentPhase` (chỉ đúng "PILOT" là PILOT, **mọi giá trị khác → MAIN**), `ShowExplanations`. **Không random hóa, không Latin Square, không counterbalancing, không kiểm tra thứ tự** |
| GET `/experiments/tasks` | ✓ | Task theo role (ADMIN→LEADERSHIP) |
| POST `/experiments/results` | ⚠ | Chỉ chặn ABORTED; **không chặn ghi sau COMPLETED**; condition client gửi không cần khớp `CurrentCondition`; không cần theo đúng thứ tự; `IsSuccessful` do client khai báo; task lookup **không check `task.RoleId` khớp session role** (student có thể nộp task giảng viên nếu biết code); không có `CorrectAnswer` server-side |
| POST `/sessions/{id}/survey` | ✓/⚠ | Bắt buộc đủ 3 nhóm (SUS/NASA-TLX/Trust); unique (session, condition) → 409; condition fallback `CurrentCondition`→D2; **không bắt buộc hoàn thành task trước**; không bắt buộc đúng thứ tự |
| POST `/sessions/{id}/complete` | ✓ | Chỉ complete khi đủ task 3 điều kiện + survey D0,D1,D2; idempotent |
| GET survey/survey-status/metrics | ✓ | metrics chỉ LEADERSHIP/ADMIN |
| Consent | ⚠ | **Tự động set `ResearchConsent=true` + `ConsentVerified=true`** khi bắt đầu session (`ExperimentsController.cs:158-206`) — không có bước thu thập đồng thuận tường minh |

**Participant Code:** dùng code từ `AnonymizedSubjectCode`, hoặc client gửi, hoặc `SUBJ_{userId[..8]}`. Frontend mặc định `SUBJ_USER` (`ExperimentModal.tsx:157`) — **rủi ro trùng mã nếu không cấu hình**.

## 3. PILOT vs MAIN (G3)

| Khía cạnh | Kết quả |
|---|---|
| ExperimentPhase | ✓ Có cột `ExperimentPhase` (PILOT/MAIN) trong `ExperimentSessions` |
| Phase do ai quyết định? | ❌ **Client tự chọn** (dropdown frontend) — không có cơ chế chặn participant chọn MAIN khi đang là Pilot |
| Latin Square / counterbalancing | ❌ không có (client gửi order tùy ý; docs GAP-10 thừa nhận) |
| Metrics filter theo phase | ⚠ JSON filter có hiệu lực cho results/surveys/feedbacks; **NHƯNG `recommendationStats` + `interactionStats` KHÔNG lọc theo phase** (trả tổng mọi phase) |
| CSV export | ⚠ CSV results/surveys có cột phase; **thiếu `ConditionSequenceIndex` trong CSV results** (JSON có); CSV feedbacks không có cột phase |
| Python pipeline | ❌ **Không extract `ExperimentPhase`** — sau khi vào Python, Pilot và Main **không thể phân biệt** |
| Dữ liệu hiện tại | 9 sessions (1 seed cũ `EXP_P001` + 8 test), 0 người có đủ cặp D0+D1+D2; nguồn là demo/test accounts (P8 report thừa nhận) |

**Verdict: Pilot/Main chỉ là nhãn + filter một phần. Không đủ điều kiện phân tách khoa học.**

## 4. SURVEY (G4)

| Mục | Kết quả |
|---|---|
| SUS (10 câu, 0-100) | ✓ `Math.Round(sum×2.5, 2)` (`ExperimentsController.cs:90-111`) |
| NASA-TLX (6 chiều, mean 0-100) | ✓ raw mean (`:116-135`), lưu `NasaScoringMethod="RAW_NASA_TLX_MEAN_0_100"` |
| Trust (5 câu, 1-5) | ✓ mean (`:140-156`) |
| Unique Index `(ExperimentSessionId, EvaluatedCondition)` | ✓ **ĐÃ CÓ**: EF model `ApplicationDbContext.cs:545-547`, SQL `000_Baseline_...sql:124-125` + `001_GroupA_...Up.sql:66-67`, API 409, test xác nhận — **PASS yêu cầu GĐ2** |
| 1 người gửi theo từng điều kiện? | ✓ (3 survey/3 condition cho 1 session) |
| Sửa/gửi lại? | ❌ không cho sửa; gửi lại bị 409 ✓ đúng thiết kế |
| Lưu EvaluatedCondition? | ✓ |
| De-identification | ⚠ survey lưu cả `UserId` lẫn `ParticipantCode` — giả danh một phần (B-22) |
| Session-level score | ⚠ "last survey wins" — `SusScore/NasaTlxScore/TrustScore` bị ghi đè bởi điều kiện mới nhất; `SatisfactionScore` bị ghi đè bằng `TrustScore` mới nhất (GAP-07 đã biết, vẫn chưa tách) |
| Validator Python | ❌ **BUG**: business key survey khai `["ExperimentSessionId"]` bỏ sót `EvaluatedCondition` (`data_validator.py:250`) → dataset đúng chuẩn 3-condition sẽ bị báo duplicate sai |

## 5. METRICS VÀ ĐÁNH GIÁ (G5)

### 5.1 Đã có (descriptive)

- `GET /experiments/metrics` (LEADERSHIP/ADMIN): completion rate, per-condition means (thời gian, success, clicks, survey scores), recommendation status/acceptance rate, interaction counts; CSV export (BOM UTF-8).
- Python pipeline: extract/clean/10 checks/sample-size readiness (N≥5 gate) + 4 dataset CSV.

### 5.2 CHƯA CÓ (đều NOT IMPLEMENTED — có bằng chứng)

| Metric/Stat | Trạng thái |
|---|---|
| Task Completion Time (server đo) | ⚠ client đo (`DurationMs`) — không có server timer |
| Task Success Rate khách quan | ❌ `IsSuccessful` client-trusted, không `CorrectAnswer` |
| Acceptance Rate | ✓ (từ `RecommendationFeedbacks`) |
| **NDCG@k** | ❌ không có code |
| **Precision@k** | ❌ không có code |
| **MRR@k** | ❌ không có code |
| Mean/SD/95% CI | ❌ |
| Effect Size | ❌ |
| Wilcoxon Signed-Rank / Paired t-test | ❌ |
| Multiple comparison correction | ❌ |
| Ground Truth độc lập | ❌ — heuristic `GradedRelevance` suy từ chính tín hiệu (accept/explicit/interaction/pin/mandatory) → **vòng lặp chứng minh**: ranking sinh thứ tự, chính phản hồi với thứ tự đó được dùng làm nhãn |
| Chuẩn hóa position bias | ❌ |

**Bằng chứng:** grep toàn repo không có NDCG/Precision/Wilcoxon/t-test code; `data_exporter.py:243` chỉ là đoạn văn "có thể tính được"; docs Phase 3.7/3.8 tự ghi nhận GAP-09.

### 5.3 Dữ liệu hiện có không đủ để kết luận khoa học

- 0 người có đủ cặp D0+D1+D2 (P8 report dòng 59); 3 survey/3 results đều D2 của 1 participant test.
- 419 recommendation: A3=239 (3 users), các baseline khác 36 mỗi loại (1 user) — **mất cân bằng trầm trọng**, feedback chỉ có A3 (29 rows) → không thể so sánh thuật toán công bằng.
- Không có cutoff thời gian tách "learning" vs "evaluation".

## 6. KẾT LUẬN EXPERIMENT

- **Đã có:** khung session/task/survey/unique index/CSV/descriptive metrics — nền tảng cơ bản khá đầy đủ.
- **Thiếu nghiêm trọng:** kiểm soát điều kiện server-side (phase/order/condition), Latin Square, CorrectAnswer, ground truth độc lập, toàn bộ thống kê suy luận, tách Pilot/Main triệt để, D2 Learning Phase, định nghĩa D2 có/không Explanation.
- **Chưa có dữ liệu người thật nào.** Toàn bộ dữ liệu hiện tại là sản phẩm kiểm thử tích hợp.
