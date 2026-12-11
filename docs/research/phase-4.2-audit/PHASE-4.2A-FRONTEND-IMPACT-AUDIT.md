# PHASE 4.2A – FRONTEND IMPACT AUDIT (MINIMAL, ZERO-REDESIGN SCOPE)

**Dự án:** Adaptive Dashboard Research  
**Nguyên tắc bảo toàn:** Giữ nguyên 100% thiết kế giao diện hiện có — **KHÔNG** thay đổi `Header`, `Sidebar`, 15 widgets `W01–W15`, `DashboardLayouts`, cấu trúc trực quan của `RecommendationCard`, chu trình `Preview → Accept → Save → Undo`, hay các thao tác `Drag`, `Pin`, `Hide`, `Like`, `Dislike` trên `D2`. Không thêm UI library hay thay đổi chart.

---

## 1. BẢNG ĐÁNH GIÁ TÁC ĐỘNG TỪNG FILE FRONTEND

| File Frontend | Cần sửa ở Phase 4.2B? | Vị trí dòng | Tác động đến thiết kế UI? | Nội dung cần điều chỉnh tối thiểu |
|---|---|---|---|---|
| `frontend/src/components/layout/Header.tsx` | **KHÔNG** | — | Không | Bảo toàn 100%. |
| `frontend/src/components/layout/Sidebar.tsx` | **KHÔNG** | — | Không | Bảo toàn 100%. |
| `frontend/src/components/grid/WidgetRenderer.tsx` & 15 widgets `W01–W15` | **KHÔNG** | — | Không | Bảo toàn 100%. |
| `frontend/src/components/grid/DashboardGrid.tsx` | **CÓ (Batch A)** | Dòng `69`, `764–813`, `877` | **Không đổi layout/style** — chỉ chỉnh điều kiện ẩn/hiện theo `dashboardMode` | (1) Dòng 877: đổi `dashboardMode !== 'D0'` → `dashboardMode === 'D2'` để `D1` không hiện `RecommendationCard`. (2) Dòng 764–813: chỉ hiện `Like`/`Dislike` khi `dashboardMode === 'D2'`. (3) Dòng 69: khóa `isEditable` trên `D1` (`dashboardMode === 'D2' && ...`) nếu chốt `D1` là Role-based không kéo-thả. |
| `frontend/src/components/widgets/RecommendationCard.tsx` | **CÓ (Batch A, B, F)** | Dòng `51`, `61–73`, `110`, `171`, `210–250`, `356` | **Không đổi bố cục thẻ** | (1) Chỉ gọi `getRecommendations` khi `dashboardMode === 'D2'`. (2) Bỏ hoặc gắn cờ `isMetaAction: true` cho `logInteraction('CLICK', ...)` tại dòng 110 (`Reject`) và dòng 171 (`P7.1`) để không làm nhiễu `ImplicitScore`. (3) Khóa dropdown đổi thuật toán khi thí sinh đang trong phiên thực nghiệm `IN_PROGRESS`. (4) Xử lý sạch trường hợp Backend trả `reason = null` khi `ShowExplanations = false`. |
| `frontend/src/context/DashboardContext.tsx` | **CÓ (Batch B, E)** | Dòng `143`, `240–291`, `621–675` | **Không ảnh hưởng UI** | (1) Lưu `activeExperimentSessionId` & `activeExperimentTaskId` (đồng bộ từ `ExperimentModal` / `GetMySurveyStatus`) và truyền kèm vào `LogInteractionRequestDto`. (2) Gắn cờ `isMetaAction: true` (hoặc không gửi `VIEW`/`CLICK` gắn `widgetCode`) tại dòng 621, 640, 661, 675 (`Preview`/`Accept`/`Reject`/`Cancel`) để không cộng nhiễu `ImplicitScore`. (3) Giữ nguyên `giveWidgetFeedback` đã sửa ở Phase 4.1 (không gọi `logInteraction`). |
| `frontend/src/components/modals/ExperimentModal.tsx` | **CÓ (Batch C, D, F)** | Dòng `157–164`, `265–299`, `371–460` | **Thay đổi nhỏ có kiểm soát bên trong Modal** | (1) Ẩn/khóa selector chọn tay `ConditionOrder`/`ExperimentPhase`/`ShowExplanations` cho vai trò thí sinh (`STUDENT`/`LECTURER`), hiển thị cấu hình do server cấp phát. (2) Khóa nhảy bước condition trước khi hoàn thành condition hiện tại theo `ConditionOrder`. (3) Bổ sung ô nhập/chọn đáp án (`submittedAnswer`) cho tác vụ đang chạy thay cho hardcode `isSuccessful: true` (dòng 447). (4) Bổ sung bước xác nhận chuyển `Learning Phase → Evaluation Phase` khi ở `D2` (nếu GVHD duyệt Batch C/E). |
| `frontend/src/api/types/dtos.ts` | **CÓ (Batch C, D, E)** | DTOs `LogInteractionRequestDto`, `SubmitExperimentResultRequestDto`, `MySurveyStatusDto` | Không | Bổ sung các field optional mới (`experimentSessionId?`, `experimentTaskId?`, `isMetaAction?`, `submittedAnswer?`, `d2Stage?`), giữ tương thích ngược 100%. |
| `frontend/src/api/services/experimentService.ts` | **CÓ (Batch C, D)** | `startSession`, `completeTask` | Không | Truyền thêm `submittedAnswer` (và gọi endpoint `startTask` / `freezeD2Profile` nếu triển khai). |

---

## 2. XÁC NHẬN AN TOÀN GIAO DIỆN

- **15 widgets `W01–W15`:** 0 dòng sửa.
- **`Preview → Accept → Save → Undo` và `Drag / Pin / Hide / Like / Dislike` trên `D2`:** Bảo toàn 100% luồng hoạt động đã đạt `6/6 PASS` ở Phase 3.8B (`GAP-02`) và `5/5 PASS` ở Phase 3.3A.
- **Không cài thêm thư viện UI/Chart** và **không thay đổi design system / CSS**.
