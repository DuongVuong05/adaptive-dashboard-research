# PHASE 4.2A – EXECUTIVE SUMMARY (CONTROLLED RESEARCH ALGORITHM & EXPERIMENT AUDIT)

**Dự án:** Adaptive Dashboard Research  
**Thời điểm kiểm toán:** 2026-12-09 (09:10 UTC+7)  
**Chế độ thực hiện:** **STRICT READ-ONLY AUDIT** — Không sửa source code, không sửa frontend, không sửa schema/migration/DB, không chạy test suite, không thao tác Git, không đọc/in secret.  
**Tiền đề:** Phase 4.1 (Security & Data Integrity Remediation) đã xử lý các lỗi P0 bảo mật và toàn vẹn tín hiệu (`71/71` tests PASS trên `adaptive_dashboard_test_isolated`).

---

## 1. KẾT LUẬN TỔNG QUAN

Kiểm toán truy vết trực tiếp từ **UI → API → Service → Database** cho thấy hệ thống đã có nền tảng thuật toán **Role-aware Hybrid Weighted Ranking (`A0–A3`, `POPULARITY`, `RECENCY_AWARE`)** và hạ tầng phiên thực nghiệm **Within-Subject (`D0/D1/D2`, 1–N survey, `SELECT ... FOR UPDATE`)** hoạt động tốt, **NHƯNG vẫn tồn tại 6 khoảng trống khoa học cốt lõi (P0/P1)** làm mất tính cô lập giữa các điều kiện và khả năng kiểm soát thực nghiệm nếu chạy Pilot/Main Study ngay lập tức:

| Miền kiểm toán | Đánh giá | Phát hiện trọng yếu (đã xác minh bằng `file:line`) |
|---|---|---|
| **1. Cô lập điều kiện `D0 / D1 / D2`** | **FAIL (P0)** | `DashboardGrid.tsx:877` hiển thị `RecommendationCard` (gọi `A3`) ở cả **D1** lẫn **D2**; `DashboardGrid.tsx:764-813` cho bấm `Like`/`Dislike` ngay trong **D0** & **D1**; `D2` chưa có Learning Phase → Profile Freeze → Evaluation Phase. |
| **2. Thuật toán `A0–A3`, `POPULARITY`, `RECENCY_AWARE`** | **PARTIAL (P1)** | Toàn bộ 6 thuật toán đã cài đặt thực tế trong `RecommendationEngineService.cs:65-317` (không có `SASRec`); còn lỗi meta-UI (`Preview`/`Accept`/`Reject`/`P7.1`) cộng nhiễu `+1 CLICK` vào `ImplicitScore`, `RECENCY_AWARE` gán `decayFactor=0` khi `LastInteractedAt==null`, `E=0.5` không chuẩn hóa lại trọng số, và chưa có script Python tính offline `NDCG@K`/`Precision@K`/`MRR@K`. |
| **3. Kiểm soát thực nghiệm (Experiment Control)** | **FAIL (P0)** | `ConditionOrder`, `ExperimentPhase`, `ShowExplanations`, `DurationMs`, `ClickCount` và `IsSuccessful` (hardcode `true` tại `ExperimentModal.tsx:447`) hiện do **client tự chọn/tự khai báo**; chưa có Latin Square server-side và chưa có cột `CorrectAnswer`. |
| **4. Thu thập dữ liệu & Tác vụ** | **FAIL (P0)** | `UserInteractions` không có khóa ngoại `ExperimentSessionId` và `ExperimentTaskId` (chỉ có UUID trình duyệt ngẫu nhiên); bộ tác vụ hiện `4/2/2` thiếu 4 task cho `4/4/4`; `T3`/`W08` có 0 SV nguy cơ trong seed; `SubmitResult:421-439` ghi đè kết quả cũ thay vì khóa; `SatisfactionScore` còn gán trùng `TrustScore` (`ExperimentsController.cs:997`). |
| **5. Giải thích (`ShowExplanations ON/OFF`)** | **PARTIAL (P1)** | `RecommendationCard.tsx:356` đã ẩn giải thích & P7.1 khi `OFF`, nhưng `GET /api/recommendations` vẫn sinh, lưu và trả trường `reason` trong JSON payload ngay cả khi phiên có `ShowExplanations = false`. |
| **6. Tác động Frontend** | **LOW IMPACT (SAFE)** | Hoàn thiện toàn bộ `D0/D1/D2` & Experiment Control chỉ cần chỉnh sửa khu trú trên 6 file frontend (`DashboardGrid`, `RecommendationCard`, `DashboardContext`, `ExperimentModal`, `dtos.ts`, `experimentService.ts`), **bảo toàn 100%** Header, Sidebar, 15 widgets `W01–W15`, và chu trình `Preview → Accept → Save → Undo`. |

---

## 2. PHÂN BỔ BỘ 8 BÁO CÁO PHASE 4.2A (`docs/research/phase-4.2-audit/`)

1. `PHASE-4.2A-EXECUTIVE-SUMMARY.md` — Tóm tắt điều hành (tài liệu này).
2. `PHASE-4.2A-D0-D1-D2-AUDIT.md` — Truy vết đầy đủ `D0`, `D1`, `D2` từ UI → API → Service → DB.
3. `PHASE-4.2A-ALGORITHM-AUDIT.md` — Kiểm định logic thực thi 6 thuật toán (`A0–A3`, `POPULARITY`, `RECENCY_AWARE`).
4. `PHASE-4.2A-EXPERIMENT-CONTROL-AUDIT.md` — Phân loại 15 hạng mục kiểm soát thực nghiệm (Server / Client / Partially / Not implemented).
5. `PHASE-4.2A-DATA-COLLECTION-AUDIT.md` — Kiểm toán tác vụ, truy vết `Participant → Session → Condition → Task`, dedup & ground truth.
6. `PHASE-4.2A-FRONTEND-IMPACT-AUDIT.md` — Phạm vi thay đổi tối thiểu ở Frontend, bảo toàn toàn bộ UI hiện có.
7. `PHASE-4.2A-IMPLEMENTATION-ROADMAP.md` — Lộ trình triển khai chia 7 batch nhỏ (**Batch A** → **Batch G**).
8. `PHASE-4.2A-FINAL-READINESS-REPORT.md` — Báo cáo sẵn sàng tổng hợp, thứ tự thực hiện và danh sách quyết định chờ phê duyệt.

---

## 3. KẾT LUẬN SẴN SÀNG TRIỂN KHAI PHASE 4.2

- **Trạng thái hiện tại:** **CHƯA SẴN SÀNG CHẠY PILOT** — cần triển khai tuần tự **Batch A → Batch G** trong Phase 4.2B (theo `PHASE-4.2A-IMPLEMENTATION-ROADMAP.md`) sau khi được người dùng phê duyệt lộ trình và các quyết định học thuật còn mở.
