# BÁO CÁO TRIỂN KHAI PHASE 3.1 (SHOWEXPLANATIONS + CONDITIONSEQUENCEINDEX + M10 CSV + RESEARCH DOCS)

**Dự án:** Adaptive Dashboard Research  
**Trạng thái:** Hoàn thành Phase 3.1A & 3.1B trong đúng phạm vi phê duyệt (**63/63 Backend Tests PASS, 0 FAIL, 0 SKIPPED; Backend Build PASS; Frontend Build PASS**).

---

## 1. TỔNG QUAN THAY ĐỔI

1. **Phase 3.1A – `ShowExplanations`:** Nối dữ liệu `ExperimentSession.ShowExplanations` từ Backend (`GET /api/experiments/sessions/me/survey-status`) qua `DashboardContext` xuống `RecommendationCard.tsx` để thực sự ẩn/hiện phần lời giải thích (và phần đánh giá giải thích P7.1) mà không ẩn `RecommendationCard` hay ảnh hưởng `Preview → Accept → Save → Undo`, `Like`/`Dislike`, Drag/Pin/Hide hoặc ranking.
2. **Phase 3.1A – `ConditionSequenceIndex`:** Thay thế hardcode `D0=1, D1=2, D2=3` trong `ExperimentsController.SubmitResult` bằng hàm `TryResolveConditionSequenceIndex` tính đúng vị trí 1-based theo `ExperimentSession.ConditionOrder`, từ chối `400 BadRequest` nếu `ConditionOrder` null/trùng/thiếu/sai định dạng mà không tự đoán.
3. **Phase 3.1B – M10 CSV:** Bổ sung đúng 2 cột `RoleCode` và `ConditionOrder` (từ `ExperimentSession` & `AspNetRoles`) vào M10 CSV (`dataset=results` và `dataset=surveys`), kèm UTF-8 BOM để Excel mở chuẩn tiếng Việt, giữ nguyên toàn bộ cột cũ và bộ lọc `phase`.
4. **Phase 3.1B – Đồng bộ tài liệu nghiên cứu:** Bổ sung mục đối chiếu thực tế trong `docs/research/research-questions.md` và cập nhật `docs/architecture/system-architecture.md` sử dụng đúng tên **Role-aware Hybrid Weighted Ranking** (`A3 = 0.4R + 0.4I + 0.2E`), **Recency-aware Decay** (half-life 7 ngày), phân biệt rõ `SASRec`/Deep Learning chưa triển khai mà không tự ý sửa câu chữ RQ/H.

---

## 2. DANH SÁCH FILE ĐÃ SỬA (7 FILE TRONG PHẠM VI ĐƯỢC DUYỆT)

1. `backend/AdaptiveDashboard.Backend/Controllers/ExperimentsController.cs`
2. `backend/AdaptiveDashboard.Tests/Phase2GroupATests.cs`
3. `frontend/src/context/DashboardContext.tsx`
4. `frontend/src/components/widgets/RecommendationCard.tsx`
5. `frontend/src/components/modals/ExperimentModal.tsx`
6. `docs/research/research-questions.md`
7. `docs/architecture/system-architecture.md`

*(Xác nhận không ghi đè các thay đổi trước đó trên `.gitignore` và `README.md`; không chạm `SatisfactionScore`/`TrustScore`, thuật toán `A0–A3`, 15 widgets `W01–W15`, Header, Sidebar, Dashboard layout.)*

---

## 3. LUỒNG TRUYỀN `ShowExplanations` TRƯỚC VÀ SAU

- **Trước Phase 3.1:** `ExperimentSession.ShowExplanations` chỉ dừng ở `ExperimentModal.tsx`; `RecommendationCard.tsx` luôn hiển thị block `Giải thích (Explanation): {item.reason}` bất kể `ShowExplanations = false`.
- **Sau Phase 3.1:**
  `ExperimentSession.ShowExplanations` (PostgreSQL)
  → `GET /api/experiments/sessions/me/survey-status`
  → `DashboardContext` (`showExplanations`, mặc định `true` ngoài ExperimentSession, tự đồng bộ lại khi đăng nhập hoặc reload trang)
  ↔ `ExperimentModal` (cập nhật ngay `setShowExplanations` khi load phiên hoặc tạo phiên mới)
  → `RecommendationCard.tsx` (bọc khối Explanation + P7.1 evaluation trong `{showExplanations && (<>...</>)}`; giữ nguyên toàn bộ thẻ khuyến nghị, điểm xếp hạng, Like/Dislike, Preview/Accept/Reject).

---

## 4. CÁCH TÍNH `ConditionSequenceIndex`

- Bổ sung `ExperimentsController.TryResolveConditionSequenceIndex(string? conditionOrder, string? condition, out int sequenceIndex, out string? errorMessage)`:
  - Tách `ConditionOrder` theo `"->"`, `","`, `";"`, hoặc khoảng trắng.
  - Bắt buộc chứa đúng 3 điều kiện không trùng lặp `{ D0, D1, D2 }`.
  - Trả về vị trí 1-based (`idx + 1`) của `condition` trong `ConditionOrder` (ví dụ `D2->D0->D1` → `D2=1, D0=2, D1=3`; `D1,D2,D0` → `D1=1, D2=2, D0=3`).
  - Nếu `ConditionOrder` null/rỗng/trùng/thiếu hoặc `condition` không hợp lệ → `SubmitResult` trả **`400 BadRequest`**, không tự đoán và không ghi dữ liệu sai. Không thay đổi dữ liệu kết quả lịch sử và không đụng transaction `FOR UPDATE`.

---

## 5. M10 CSV TRƯỚC VÀ SAU

- **Dataset `results`:**
  - *Trước:* `ResultId,SessionId,ParticipantCode,ExperimentPhase,ShowExplanations,Condition,TaskCode,...`
  - *Sau:* `ResultId,SessionId,ParticipantCode,RoleCode,ConditionOrder,ExperimentPhase,ShowExplanations,Condition,TaskCode,...`
- **Dataset `surveys`:**
  - *Trước:* `SurveyId,SessionId,ParticipantCode,ExperimentPhase,ShowExplanations,EvaluatedCondition,Sus1,...`
  - *Sau:* `SurveyId,SessionId,ParticipantCode,RoleCode,ConditionOrder,ExperimentPhase,ShowExplanations,EvaluatedCondition,Sus1,...`
- Bổ sung UTF-8 BOM (`Encoding.UTF8.GetPreamble()`) + `Content-Type: text/csv; charset=utf-8` giúp mở trực tiếp bằng Excel không lỗi tiếng Việt; giữ nguyên toàn bộ cột cũ và bộ lọc `?phase=PILOT|MAIN`.

---

## 6. TÀI LIỆU NGHIÊN CỨU ĐÃ ĐỒNG BỘ

- `docs/research/research-questions.md`: giữ nguyên câu chữ RQ1–RQ3 và H1–H3 theo quy tắc bảo toàn học thuật (chờ giảng viên phê duyệt nếu muốn sửa nguyên văn RQ2/H2); bổ sung Mục 4 (*Đối chiếu thuật toán đã triển khai thực tế*) mô tả chính xác **Role-aware Hybrid Weighted Ranking** (`A3 = 0.4R + 0.4I + 0.2E`), **Recency-aware Decay** (half-life 7 ngày), và khẳng định `SASRec`/Transformer/Deep Learning chưa triển khai.
- `docs/architecture/system-architecture.md`: cập nhật Mục 2.4 phân biệt rõ thuật toán đã triển khai ở Backend với hướng nghiên cứu mở rộng tương lai.

---

## 7. KẾT QUẢ BACKEND BUILD

- Lệnh: `dotnet build backend\AdaptiveDashboard.sln --no-restore -m:1 -nr:false -p:UseSharedCompilation=false`
- Kết quả: **PASS** — `0 Error(s)` (15 cảnh báo có sẵn từ trước, không phát sinh cảnh báo mới).

---

## 8. KẾT QUẢ FRONTEND BUILD

- Lệnh: `npm --prefix frontend run build` (`tsc -b && vite build`)
- Kết quả: **PASS** — `✓ built in 7.41s`, `0 Error(s)`.

---

## 9. KẾT QUẢ TOÀN BỘ REGRESSION TESTS (TRÊN `adaptive_dashboard_test_isolated`)

- Lệnh chạy trên `Host=127.0.0.1;Port=5443;Database=adaptive_dashboard_test_isolated;Username=adaptive_test_user;Password=<REDACTED>`:
  **Tổng cộng: 63 / 63 PASS — 0 FAIL — 0 SKIPPED (100%, 51.04s)**
  - `Phase2GroupATests` Unit01–Unit10 (gồm `Unit10` mới test `TryResolveConditionSequenceIndex`): **10/10 PASS**
  - `Phase2GroupATests` Integration01–06 (gồm `Integration04` concurrency `FOR UPDATE`, `Integration05` Group B/C, và **`Integration06` mới** test `ConditionSequenceIndex` theo `D2->D0->D1`, `D1->D2->D0`, từ chối `ConditionOrder` lỗi `400`, và M10 CSV `RoleCode` + `ConditionOrder`): **6/6 PASS**
  - `Phase1RbacDataScopeTests` Scenario01–08: **8/8 PASS**
  - `ExperimentEvaluationP7Tests` Test01–06: **6/6 PASS**
  - `Phase1UnitTests` (16) + `Phase2UnitTests` (4) + `RealAccountAndSecurityUnitTests` (13): **33/33 PASS**

---

## 10. CÁC LỖI / HẠNG MỤC CÒN TỒN TẠI (NGOÀI PHẠM VI PHASE 3.1)

1. `frontend/package.json` chưa cài đặt test runner (Vitest/Playwright) nên chưa có automated UI component test cho `RecommendationCard` (đã verify type-check `tsc -b` + production bundle `vite build` và đề xuất chạy smoke-test trình duyệt ở bước Pilot Dry-Run).
2. Các mục ngoài phạm vi được giữ nguyên theo yêu cầu: `SatisfactionScore`/`TrustScore`, số lượng task theo role, tự động phân bổ Latin Square, migration lên live DB, offline Python metrics (`MRR`/`NDCG`/`Precision@K`), và sửa nguyên văn câu chữ RQ2/H2 (cần quyết định học thuật).

---

## 11–14. CÁC XÁC NHẬN AN TOÀN BẮT BUỘC

- **11. Xác nhận không thay đổi live database:** **ĐẠT** — 0 kết nối, 0 thao tác lên `adaptive_dashboard_db`.
- **12. Xác nhận không chạy migration:** **ĐẠT** — 0 migration chạy lên live DB hay thay đổi schema PostgreSQL.
- **13. Xác nhận không sửa `.env` live:** **ĐẠT** — `.env` live giữ nguyên 100%.
- **14. Xác nhận không commit/push:** **ĐẠT** — 0 lệnh Git `commit`, `push`, `checkout`, `reset`, `stash`.
