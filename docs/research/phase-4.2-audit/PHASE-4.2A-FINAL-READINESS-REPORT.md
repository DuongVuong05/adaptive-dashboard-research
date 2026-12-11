# PHASE 4.2A – FINAL READINESS REPORT

**Dự án:** Adaptive Dashboard Research  
**Thời điểm hoàn tất:** 2026-12-09 (09:14 UTC+7)  
**Chế độ thực hiện:** **STRICT READ-ONLY AUDIT** — 0 file source code bị sửa, 0 frontend bị sửa, 0 schema/migration/DB bị thay đổi, 0 test suite chạy, 0 thao tác Git, 0 lộ secret.

---

## 1. BÁO CÁO TỔNG THỂ MỨC ĐỘ SẴN SÀNG

| Khía cạnh | Trạng thái sau Phase 4.1 | Đánh giá sau Audit Phase 4.2A | Blocker chính |
|---|---|---|---|
| **Bảo mật & Toàn vẹn tín hiệu cơ sở (P0 Phase 4.1)** | **PASS** (`71/71` tests PASS) | **READY** | Không (chỉ cần xoay khóa JWT thực tế khi deploy). |
| **Cô lập 3 điều kiện `D0 / D1 / D2`** | Chưa xử lý | **NOT READY (P0)** | `FIND-D-01` (`D1` hiện `RecommendationCard`), `FIND-D-02` (`Like`/`Dislike` rò rỉ vào `D0`/`D1`), `FIND-D-03` (`D2` thiếu 2 pha Learning → Evaluation). |
| **Thuật toán `A0–A3`, `POPULARITY`, `RECENCY_AWARE`** | Đã cài ở Backend | **READY WITH FIXES (P1)** | `FIND-A-01` (meta-UI `Reject`/`Preview`/`P7.1` cộng nhiễu `+1` vào `ImplicitScore`), `FIND-A-02` (`RECENCY_AWARE` null timestamp), `FIND-A-04` (`ADMIN` mapping), `FIND-A-05` (khóa dropdown thuật toán khi đang làm thí nghiệm). |
| **Kiểm soát thực nghiệm (Experiment Control)** | Client-controlled | **NOT READY (P0)** | `FIND-E-01` (Client chọn `ConditionOrder`/`Phase`/`ShowExplanations`), `FIND-E-02` (thiếu `CorrectAnswer`, `isSuccessful` hardcode `true`), `FIND-E-03` (`SubmitResult` upsert ghi đè), `FIND-E-04` (`ShowExplanations=false` vẫn trả `reason` ở API). |
| **Thu thập dữ liệu & Tác vụ** | Chưa liên kết session | **NOT READY (P0)** | `FIND-DC-01` (`UserInteractions` thiếu `ExperimentSessionId`/`ExperimentTaskId`), `FIND-DC-02` (thiếu 4 task `4/4/4` & SV nguy cơ `W08`), `FIND-DC-03` (M10 thiếu lọc `phase` ở stats + thiếu `ConditionSequenceIndex` CSV + `SatisfactionScore` trùng `TrustScore`). |

---

## 2. THỨ TỰ THỰC HIỆN ĐỀ XUẤT CHO PHASE 4.2B

1. **Đợt 1 (Không cần migration DB — rủi ro thấp, hiệu quả ngay):**
   - **Batch A** (`D0/D1/D2` isolation) → **Batch B** (làm sạch nhiễu meta-UI & tinh chỉnh thuật toán) → **Batch F** (chặn trả `reason` & P7.1 ở Backend khi `ShowExplanations = false`).
2. **Đợt 2 (Có migration SQL additive trên Test DB cô lập — sau khi người dùng/GVHD duyệt quyết định):**
   - **Batch C** (Server-side Latin Square, kiểm soát `ExperimentPhase`, `D2` Learning → Evaluation khóa profile, tách `SatisfactionScore`) → **Batch D** (`CorrectAnswer` server-side, khóa `409` nộp trùng, đủ tác vụ `4/4/4` & dữ liệu SV nguy cơ `W08`) → **Batch E** (`ExperimentSessionId` / `ExperimentTaskId` trên `UserInteractions`, partial unique index dedup, M10 lọc `phase` triệt để + cột `ConditionSequenceIndex` trên CSV).
3. **Đợt 3 (Kiểm định đầu-cuối):**
   - **Batch G** (Full automated regression suite trên `adaptive_dashboard_test_isolated` + Browser E2E dry-run + M10 Excel check).

---

## 3. CÁC QUYẾT ĐỊNH CẦN NGƯỜI DÙNG / GVHD PHÊ DUYỆT TRƯỚC KHI TRIỂN KHAI PHASE 4.2B

1. **Phạm vi khóa chỉnh sửa ở `D1` (Batch A):** Xác nhận `D1` (Role-based Dashboard) có **khóa hoàn toàn kéo-thả / ghim / ẩn / `SaveLayout`** (đúng với `Ke_hoach_NCKH_Adaptive_Dashboard.md:86` và `experiment-plan.md:18`) hay vẫn cho phép kéo-thả thủ công và chỉ ẩn `RecommendationCard` + `Like`/`Dislike`?
2. **Cơ chế `SatisfactionScore` (`DEC-01` – Batch C):** Chọn tách bỏ hẳn gán trùng `session.SatisfactionScore = computedTrust` (dùng SUS + Raw NASA-TLX + TrustScore) hay bổ sung thêm 1–3 câu Likert 1–5 đo `SatisfactionScore` độc lập vào khảo sát P7.2?
3. **Bộ tác vụ `4/4/4` & đáp án `CorrectAnswer` (`DEC-02` – Batch D):** Phê duyệt bổ sung 4 tác vụ (`LEA-T2`→W02, `LEA-T3`→W03, `STU-T3`→W12, `STU-T4`→W13), bổ sung bản ghi SV nguy cơ cho `W08`/`T3`, và chốt dạng câu trả lời `CorrectAnswer` (nhập giá trị chuẩn hóa hay trắc nghiệm chọn đáp án) + có khóa nộp lại (`409`) khi task đã `IsCompleted` không?
4. **Cơ chế Counterbalancing (`DEC-03` – Batch C):** Server tự động gán theo **3 thứ tự Latin Square** (`D0->D1->D2`, `D1->D2->D0`, `D2->D0->D1`) hay **6 hoán vị đầy đủ**? Và có bắt buộc hoàn thành condition hiện tại mới mở khóa condition kế tiếp trong `ExperimentModal` không?
5. **Thiết kế `ShowExplanations ON/OFF` (`DEC-04` – Batch F):** Triển khai **between-subjects** (mỗi thí sinh nhận `ON` hoặc `OFF` trên `D2` — không đổi cấu trúc phiên) hay **within-subjects** (mỗi thí sinh làm cả `D2-OFF` và `D2-ON` — đòi hỏi mở rộng cấu trúc phiên sang 4 điều kiện)?
6. **Phê duyệt thứ tự triển khai Batch A → G** (có cho phép làm trước Đợt 1 gồm Batch A + B + F không cần migration ngay khi duyệt, trong lúc chốt chi tiết Đợt 2 gồm Batch C + D + E hay triển khai gộp sau khi chốt hết?).

---

## 4. XÁC NHẬN AN TOÀN PHASE 4.2A

- **Source code Backend / Frontend:** **0 file bị sửa.**
- **Database Schema / Migration / Data:** **0 thay đổi, 0 kết nối DB.**
- **Test suite:** **Không chạy** theo đúng quy tắc Section 1.
- **`.env` / secrets / Git / báo cáo cũ:** **0 thay đổi, 100% nguyên vẹn.**

**ĐANG DỪNG — CHỜ PHÊ DUYỆT PHASE 4.2A IMPLEMENTATION ROADMAP VÀ CÁC QUYẾT ĐỊNH TRÊN.**
