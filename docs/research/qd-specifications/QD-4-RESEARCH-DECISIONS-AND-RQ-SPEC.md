# QD-4 — ĐẶC TẢ KHUNG HỌC THUẬT (`DEC-01..DEC-06`, `RQ1–RQ4` & PHẠM VI VAI TRÒ)

- **Dự án:** AdaptiveDashboardResearch
- **Ngày xuất bản:** 2026-12-23 (UTC+7)
- **Trạng thái đặc tả:** **`APPROVED BY GVHD (2026-12-23)`** *(đã phê duyệt `PA1-B`, `PA2-A`, `PA3-A` Pilot, `PA4-M1` Main, `PA5` và `DEC-01..DEC-06`)*
- **Trạng thái triển khai:** Khung kỹ thuật `DEC-01..DEC-05` đã cài đặt trong mã nguồn Phase 4.2/4.3 (`178/0/83` tests); tách quyền coordinator khỏi `RoleCodes.Leadership` thuộc **BƯỚC 5.6 (Pre-Main)** nếu GVHD chốt tuyển 3 vai trò cho Main Study.

---

## 1. Các Phương án Đã Chốt Nội Bộ (`PA1-B`, `PA2-A`, `PA3-A`, `PA4-M1`, `PA5`)

| Mã | Quyết định nội bộ | Nội dung chi tiết & Lý do |
|---|---|---|
| **`PA1-B`** | Hợp nhất sổ quyết định | Giữ `docs/PHASE-3.6-GVHD-DECISION-LOG.md` làm hồ sơ lịch sử, gắn banner **`SUPERSEDED BY PHASE-4.3-GVHD-DECISION-PACKAGE v1.1`** để tránh GVHD ký nhầm các khuyến nghị cũ (`4/2/2` task, 3 thứ tự Latin Square, between-subjects). |
| **`PA2-A`** | Chuẩn hóa câu chữ `RQ2/H2`, `DEC-06` & `problem-statement.md` | Sửa chính xác theo mã nguồn (`ExperimentsController.cs:303, 310`; `RecommendationEngineService.cs:266-300`): phiên online `D2` vận hành bởi **`A3` thuần** ($0.4R + 0.4I + 0.2E$, không có decay); biến thể **`RECENCY_AWARE`** (half-life 7 ngày) và **`POPULARITY`** chạy đánh giá **offline ablation ở `RQ3`**; **`SASRec` / Deep Learning** chuyển hoàn toàn sang **Future Work**. |
| **`PA3-A`** *(có bổ sung)* | Phạm vi vai trò **Pilot Study** (Live PILOT đóng băng) | Mẫu Pilot định lượng (5–8 người) **chỉ tuyển `LECTURER` + `STUDENT`** (đề xuất 3–4 Giảng viên + 3–4 Sinh viên) để tránh ô nhiễm điều kiện do lỗ hổng `F3-08` (`LEADERSHIP` bị miễn khóa `A3` và miễn chặn `D0`/`D1` tại `RecommendationsController.cs:176-181`, `DashboardController.cs:1955-1964`, `RecommendationCard.tsx:52`). Đồng thời, nếu Main chọn `PA4-M1`, bổ sung **1–2 buổi rà soát độ rõ đề bài định tính (`TASK_CLARITY_CHECK`) cho 4 tác vụ `LEA-T1..T4`**, tách biệt hoàn toàn khỏi dữ liệu định lượng Pilot. |
| **`PA4-M1`** *(khuyến nghị)* | Phạm vi vai trò **Main Study** | Khuyến nghị tuyển đủ **3 vai trò (`LEADERSHIP`, `LECTURER`, `STUDENT`)** để bảo toàn phạm vi đề tài (`problem-statement.md §1.5`), kèm yêu cầu bắt buộc **tách quyền coordinator khỏi `RoleCodes.Leadership` ở BƯỚC 5.6** + test xác minh `V3-09`. *(Phương án dự phòng `PA4-M2`: thu hẹp 2 vai trò nếu GVHD ưu tiên giảm rủi ro sửa code.)* |
| **`PA5`** | Đồng bộ chuẩn phụ | Đồng bộ `experiment-plan.md:88` về thang GT **`{0, 1, 2}`** theo QD-1 nội bộ (giữ nguyên ô phê duyệt GVHD mở trên package), thống nhất cỡ Pilot **`5–8`** (`6–9` là khoảng lịch sử), và đưa kiểm tra read-only 12 tác vụ active trên Live DB (`QD4-08`) vào BƯỚC 3 (Pre-Pilot Acceptance). |

---

## 2. Hợp nhất 6 Quyết định Học thuật (`DEC-01` → `DEC-06`)

*(Ghi chú phân biệt đánh số: `DEC-01..DEC-06` dưới đây là đánh số học thuật Phase 3.6/4.3, tách biệt với comment mã nội bộ Phase 4.2 trong source code như `DEC-02`/`DEC-04`/`DEC-05` sẽ đổi prefix thành `P42-` ở BƯỚC 5.)*

| Mã học thuật | Nội dung đã triển khai & ĐÃ ĐƯỢC GVHD PHÊ DUYỆT (23/12/2026) |
|---|---|
| **`DEC-01`** | Không sao chép `TrustScore` sang `SatisfactionScore` (`SatisfactionScore = null`, `ExperimentsController.cs:1809, 1841`); đo trải nghiệm chủ quan bằng **3 thang đo độc lập**: **SUS (0–100)**, **Raw NASA-TLX (0–100)**, **TrustScore (1–5)**. |
| **`DEC-02`** | Bộ **12 tác vụ cân bằng `4 / 4 / 4`** (`LEADERSHIP`: `LEA-T1..T4`, `LECTURER`: `T1..T4`, `STUDENT`: `STU-T1..T4`; `AcademicP2Seeder.cs:800, 1095-1301`), chấm đúng/sai phía server và biến thể tham số chống học thuộc. |
| **`DEC-03`** | Cân bằng thứ tự tự động phía server bằng **12 block đầy đủ** (`ExperimentControlService.cs:26-43`: 6 hoán vị `{D0, D1, D2}` × 2 thứ tự `{D2_OFF→D2_ON, D2_ON→D2_OFF}`), khóa chọn chế độ thủ công trong phiên. |
| **`DEC-04`** | Thiết kế **within-subjects** cho `D2_OFF` vs `D2_ON` trên cùng hồ sơ `D2` đóng băng (sau pha `D2_LEARNING >= 180s`); **Pilot: 5–8 người** (`PA3-A`); **Main: 24–36 người** (chốt bằng Power Analysis sau Pilot, ưu tiên bội số 12). |
| **`DEC-05`** | 5 tiêu chí thoát Pilot (Exit Criteria: `0 lỗi P0`, `>= 5 phiên COMPLETED` & `>= 90%` đủ 4 điều kiện, `0 orphan/duplicate`, CSV sạch mở Excel, giữ code freeze) & đánh giá Offline Ablation `A0–A3` trên Ground Truth độc lập `G-03`. |
| **`DEC-06`** | Phê duyệt nguyên văn **4 Câu hỏi (`RQ1–RQ4`) & 4 Giả thuyết (`H1–H4`)** đã hiệu chỉnh theo **`PA2-A`** (online `D2` = **`A3` thuần**; offline ablation = `A0, A1, A2, A3, RECENCY_AWARE, POPULARITY`; **`SASRec` / Deep Learning → Future Work**). |

---

## 3. Nguyên văn Chuẩn hóa `RQ1–RQ4` & `H1–H4` (Đề xuất Trình GVHD)

- **RQ1 / H1 (`D0` vs `D1`):** Dashboard cấu hình theo vai trò (`D1`) có cải thiện hiệu quả hoàn thành tác vụ (`DurationMs`, `Task Success Rate`, `ClickCount`) và trải nghiệm (`SUS`, `Raw NASA-TLX`) so với Dashboard cố định (`D0`) trên cùng dữ liệu nghiệp vụ hay không?
- **RQ2 / H2 (`D1` vs `D2_OFF` [`H2a`] và `D1` vs `D2_ON` [`H2b`]):** Dashboard thích ứng kết hợp vai trò và hành vi (`D2`), vận hành bởi **Role-aware Hybrid Weighted Ranking `A3` ($S(u,w) = 0.4R + 0.4I + 0.2E$)**, có cải thiện hiệu quả hoàn thành tác vụ, khả năng tiếp cận thông tin mục tiêu và trải nghiệm sử dụng (giảm tải nhận thức `Raw NASA-TLX`) so với Dashboard chỉ theo vai trò (`D1`) hay không? *(Biến thể Recency-aware Decay half-life 7 ngày được cài đặt trong hệ thống và đánh giá offline trong ablation `RQ3`, không vận hành trong phiên online.)*
- **RQ3 / H3 (Offline Ablation):** Mô hình kết hợp đầy đủ **`A3` ($R + I + E$)** có đạt chất lượng xếp hạng widget (`NDCG@K`, `Precision@K`, `MRR@K`) cao hơn từng cấu hình cơ sở **`A0`** ($R$), **`A1`** ($R + I$) và **`A2`** ($R + E$) (kèm so sánh phụ với `RECENCY_AWARE` và `POPULARITY`) khi đánh giá trên 2 trục Ground Truth độc lập (`G-03`) và 3 cohort hay không?
- **RQ4 / H4 (`D2_OFF` vs `D2_ON`):** Trong điều kiện thích ứng `D2`, việc hiển thị lời giải thích trung thực (`D2_ON`) có làm tăng điểm tin tưởng (`TrustScore` P7.2) và tỷ lệ chấp nhận đề xuất (`AcceptanceRate`) so với ẩn giải thích (`D2_OFF`) mà không làm tăng tải nhận thức (`Raw NASA-TLX` — kiểm tra Safety Check + 95% CI theo **QD-5**) khi giữ nguyên thuật toán `A3`, hồ sơ đóng băng và dữ liệu hay không?

---

## 4. Điểm Bàn giao sang QD-5 & BƯỚC 5

- **Bàn giao sang QD-5 (đã tích hợp vào `QD-5`):** (1) Tách rõ `H2a` (`D1 vs D2_OFF`) và `H2b` (`D1 vs D2_ON`); (2) xử lý vế `Raw NASA-TLX` của `H4` bằng Safety Check + 95% CI ($\Delta_{\text{TLX}}$), không suy diễn từ $p \ge 0.05$; (3) phân tích carryover khi block thưa (`12 block × 3 vai trò`).
- **Bàn giao sang BƯỚC 3 & BƯỚC 5:** Kiểm tra read-only 12 tác vụ active trên Live DB (`QD4-08`) ở BƯỚC 3; tách quyền `LEADERSHIP` (`F3-08`/`V3-09`) và đổi prefix comment mã nội bộ Phase 4.2 (`QD4-05`) ở BƯỚC 5.
