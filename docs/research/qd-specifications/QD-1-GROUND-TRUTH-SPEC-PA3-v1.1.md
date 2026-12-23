# QD-1 — ĐẶC TẢ KỸ THUẬT GROUND TRUTH ĐỘC LẬP (`G-03` — `PA-3 v1.1`)

- **Dự án:** AdaptiveDashboardResearch
- **Ngày xuất bản:** 2026-12-23 (UTC+7)
- **Trạng thái đặc tả:** **`APPROVED BY GVHD (2026-12-23)`** *(chốt toàn bộ `PA-3 v1.1`; mở khóa chấm mù 76 cặp song song với Pilot)*
- **Trạng thái triển khai & thực thi:** Hạ tầng anti-leakage fail-closed đã có (`ai-service/evaluation/ranking_metrics.py`, `data_cleaner.py`, `31/31 pytest`); **nhãn chuyên gia 76 cặp chưa chấm (`0/76`)**; hỗ trợ tách 2 trục & 3 cohort trong `ranking_metrics.py` thuộc **BƯỚC 5 (Pre-Main)**.
- **Nguyên tắc quản trị:** Không thay đổi Live PILOT; mọi kết quả đánh giá RQ3 chỉ chạy sau khi đóng băng nhãn và `SHA-256`.

---

## 1. Mục tiêu và Lựa chọn Phương án

- **Phương án chốt nội bộ:** **`PA-3 — Dual-Axis Clean Ground Truth (v1.1)`**.
- **Cơ sở phương pháp luận:** Cân bằng giữa tính độc lập tuyệt đối của nhãn chuyên gia (loại bỏ triệt để Target Leakage từ `UserPreferences`, `LIKE`, `PIN`, `CLICK`, `Recommendations.Status`) và khả năng phản ánh mức độ hữu ích cá nhân hóa theo từng người dùng.
- **Quy tắc bất biến:** **Tuyệt đối không gộp hai trục Ground Truth thành một điểm duy nhất.**
  - **Primary GT (`Role–Task–Widget`):** Đánh giá mức độ phù hợp với nhiệm vụ đào tạo theo chuyên gia mù.
  - **Secondary GT (`User–Widget`):** Phân tích mức độ hữu ích đối với từng cá nhân qua phiếu đánh giá độc lập ngoài hệ thống.
- **Lệnh cấm tuyệt đối:** Không sử dụng `LIKE`, `DISLIKE`, `PIN`, `CLICK`, `ImplicitScore`, `ExplicitScore` hay `Recommendations.Status` làm nhãn Ground Truth cho đánh giá xếp hạng RQ3 (`FORBIDDEN_GROUND_TRUTH_SOURCES`).

---

## 2. Đặc tả Trục 1 — Primary Ground Truth (`Role–Task–Widget`)

| Thuộc tính | Quy tắc chốt nội bộ (`PA-3 v1.1`) |
|---|---|
| **Không gian gán nhãn** | **76 cặp `(Role, Task, AllowedWidget)`** = `LEADERSHIP` ($4 \times 6 = 24$) + `LECTURER` ($4 \times 7 = 28$) + `STUDENT` ($4 \times 6 = 24$). |
| **Thang Rubric 3 mức** | **`0`** = Không phù hợp; **`1`** = Hỗ trợ ngữ cảnh / ít phù hợp; **`2`** = Thiết yếu / rất phù hợp trực tiếp với tác vụ. |
| **Ngưỡng nhị phân & Gain** | Ngưỡng chính **`rel >= 2`** (strict) + phân tích độ nhạy **`rel >= 1`**; DCG dùng exponential gain $2^{\text{rel}} - 1 \in \{0, 1, 3\}$. |
| **Chuyên gia & Che mù** | **2 chuyên gia độc lập** (`EXPERT_01`, `EXPERT_02`) chấm mù hoàn toàn (không biết thứ hạng, điểm ranking, trọng số hay dữ liệu hành vi); **người thứ 3 (`ADJUDICATOR_01`)** hòa giải 100% cặp bất đồng. **Không lấy trung bình cộng.** |
| **Định danh nhãn cuối** | Dòng đã chốt gắn `Annotator = ADJUDICATOR_CONSENSUS`, `AnnotationSource = CONSENSUS_ADJUDICATED`. |
| **Số dòng dự kiến CSV** | **`228` dòng** = $76 \times 2$ (hai chuyên gia độc lập) $+ 76$ (nhãn consensus cuối). |
| **Độ đồng thuận (IRR)** | Báo cáo đầy đủ tỷ lệ khớp tuyệt đối, ma trận nhầm lẫn và **Quadratic Weighted Cohen's $\kappa_w$** (ngưỡng chấp nhận **$\kappa_w \ge 0.60$**, mục tiêu **$\ge 0.70$**). |

### Quy tắc Sinh & Đánh giá Ranking theo Task — Hướng **`3A` (`Task-Focused Profile Evaluation`)**

- Không sửa 6 thuật toán cốt lõi (`POPULARITY`, `A0`, `A1`, `A2`, `A3`, `RECENCY_AWARE`) và không thay đổi Live PILOT.
- Mỗi bảng xếp hạng chỉ được đối chiếu với **`PrimaryFocusTaskCode`** đã được xác định **độc lập trước khi xem kết quả ranking**, lưu cố định trong file **`primary_focus_task_mapping_v1.0.0.csv`**.
- **Cấm:** Không suy luận `PrimaryFocusTaskCode` từ `LIKE`/`PIN`/`CLICK` hay hành vi đầu vào của thuật toán; không ép gán Task nếu hồ sơ không có Task trọng tâm xác định trước (trường hợp đó chỉ đánh giá trên Secondary GT); **không nhân bản 1 bảng xếp hạng dashboard để giả định đại diện cho cả 4 tác vụ**.
- **2 Điều kiện giới hạn bắt buộc công bố:**
  1. *Giới hạn diễn giải của hướng `3A`:* Vì thuật toán không nhận `TaskCode` làm đầu vào, kết quả `3A` chỉ đo mức độ phù hợp giữa bảng xếp hạng cá nhân hiện tại và Task trọng tâm đã xác định — **không được tuyên bố đây là thuật toán Task-aware**.
  2. *Minh bạch cỡ mẫu hợp lệ:* Phải báo cáo tách biệt `N_primary_eligible` (số hồ sơ có `PrimaryFocusTaskCode` hợp lệ) và `N_primary_excluded` (số hồ sơ không đủ điều kiện tính Primary GT).

---

## 3. Đặc tả Trục 2 — Secondary Ground Truth (`User–Widget`, Hướng **`2A`**)

- **Kênh thu thập:** Google Form hoặc phiếu giấy **bên ngoài hệ thống** (không sửa Frontend, Backend hay Database Live PILOT).
- **Cấu trúc phiếu:** Hiển thị 6–7 widget được phép của đúng vai trò theo **thứ tự bảng chữ cái** (tránh mỏ neo thứ hạng), thang đánh giá **`0–2`**, gắn **`ParticipantCode`** và **`ExperimentSessionCode`**, **không** hiển thị thứ hạng, điểm số hay tên thuật toán `A0–A3`.
- **Thời điểm thu:** Ngay sau khi kết thúc phiên thực nghiệm.
- **Giới hạn bắt buộc ghi nhận:** Secondary GT thu sau phiên vẫn có thể chịu ảnh hưởng dư âm từ trải nghiệm Dashboard trước đó (post-session exposure carryover); báo cáo minh bạch trong phần *Threats to Validity*.

---

## 4. Phân tách 3 Lớp Dữ liệu, 3 Cohort & Chỉ số Xếp hạng

- **Chỉ số đánh giá RQ3:** **`NDCG@K`**, **`Precision@K`**, **`MRR@K`** với $K \in \{1, 3, 5\}$.
- **3 Lớp dữ liệu tuyệt đối không trộn lẫn:**
  1. **`PILOT`:** Chỉ dùng kiểm chứng pipeline và tính khả thi; **không gộp vào `MAIN`**.
  2. **`MAIN`:** Dữ liệu chính thức kiểm định **RQ3 / H3**.
  3. **`Deterministic Scenario`:** Kiểm thử kỹ thuật thuật toán (vd. kịch bản Giảng viên A vs B); không tính là dữ liệu người dùng thật.
- **3 Cohort báo cáo riêng trong `MAIN` (không loại bỏ nhóm cold-start khỏi mọi phân tích và không gộp thành 1 con số duy nhất không giải thích):**
  1. **`Cold-start`:** `MeaningfulInteractionCount < 2 AND ExplicitCount == 0`.
  2. **`Overall (warm)`:** `MeaningfulInteractionCount >= 2 OR ExplicitCount >= 1`.
  3. **`Explicit-active`:** Tập con của `Overall (warm)` có `ExplicitCount >= 1` (tránh kết luận sai về đóng góp của Explicit Feedback khi hầu hết user chưa đánh giá tường minh).

---

## 5. Cấu trúc File Đóng băng & `manifest.json` (Tách SHA-256)

Lưu tách biệt hoàn toàn (không gộp 2 trục vào 1 bảng) và khóa SHA-256 thành **4 snapshot độc lập** trong `manifest.json` để tránh lỗi đổi hash khi bổ sung dữ liệu đợt mới:

1. `primary_role_task_widget_v1.0.0.csv` → snapshot `primary_gt` (228 dòng, SHA-256 riêng).
2. `primary_focus_task_mapping_v1.0.0.csv` → snapshot `primary_focus_task_mapping` (SHA-256 riêng).
3. `secondary_user_widget_pilot_v1.0.0.csv` → snapshot `secondary_gt_pilot` (cột bắt buộc có `ParticipantCode`, `ExperimentSessionCode`, `WidgetCode`, `UtilityScore_0_2`, SHA-256 riêng).
4. `secondary_user_widget_main_v1.0.0.csv` → snapshot `secondary_gt_main` (SHA-256 riêng).

Mỗi entry trong `manifest.json` lưu: `file_path`, `sha256`, `rubric_version`, `frozen_at_utc`, `gt_version`, `row_count`, và trạng thái phê duyệt GVHD.

---

## 6. Trạng thái Phê duyệt GVHD (`APPROVED BY GVHD — 2026-12-23`)

1. `[x]` Đã phê duyệt phương án **`PA-3 v1.1`** (2 trục độc lập, rubric `{0, 1, 2}`, ngưỡng `rel >= 2` chính + `rel >= 1` độ nhạy).
2. `[x]` Đã phê duyệt cơ chế 2 chuyên gia chấm mù + `ADJUDICATOR_01` hòa giải ($\kappa_w \ge 0.60$), hướng `3A` + `primary_focus_task_mapping`, và phiếu `2A` ngoài hệ thống.
3. `[x]` Đã phê duyệt triển khai chấm 76 cặp **song song với Pilot** (BƯỚC 4b của `FINAL-STEPS-ROADMAP.md`).
