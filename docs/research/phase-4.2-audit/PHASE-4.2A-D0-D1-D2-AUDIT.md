# PHASE 4.2A – D0 / D1 / D2 ISOLATION AUDIT (UI → API → SERVICE → DB)

**Dự án:** Adaptive Dashboard Research  
**Chế độ:** STRICT READ-ONLY AUDIT (truy vết trực tiếp qua source code).

---

## 1. BẢNG TRUY VẾT TỔNG HỢP D0 / D1 / D2

| Câu hỏi kiểm toán | **D0 (Fixed)** | **D1 (Role-based)** | **D2 (Role + Behavior)** |
|---|---|---|---|
| **Thứ tự sắp xếp widget khởi tạo (`DashboardController.cs:257-272`)** | `Widget.Code ASC` (cố định danh mục, không tối ưu theo vai trò). | `RolePriorityOrder ASC`, then `Widget.Code ASC`. | Khởi tạo giống `D1` (`RolePriorityOrder ASC`), chỉ thay đổi khi người dùng kéo-thả hoặc bấm `Preview → Accept`. |
| **Gọi `RecommendationEngineService`?** | **KHÔNG** (`RecommendationCard` bị ẩn ở `DashboardGrid.tsx:877`). | **CÓ (LỖI RÒ RỈ!)** — `DashboardGrid.tsx:877` dùng `dashboardMode !== 'D0'` nên `RecommendationCard` vẫn mount trên `D1` và gọi `GET /api/recommendations?algorithm=A3`. | **CÓ** (`RecommendationCard.tsx:66-71` → `RecommendationsController.GetRecommendations` → `RecommendationEngineService`). |
| **Sử dụng `UserPreferences` (Implicit/Explicit)?** | Layout **KHÔNG** đọc; nhưng nút `Like`/`Dislike` trên header widget (`DashboardGrid.tsx:764-813`) vẫn bấm được và ghi `ExplicitScore`! | Layout **KHÔNG** đọc trực tiếp, nhưng `RecommendationCard` hiển thị trên `D1` **ĐỌC** `UserPreferences` để xếp hạng `A3` và nút `Accept` ép chuyển sang `D2`! | **CÓ** — `A3 = 0.4R + 0.4I + 0.2E` đọc cả `ImplicitScore` và `ExplicitScore` từ `UserPreferences`. |
| **Hiển thị `RecommendationCard`?** | **KHÔNG** (`DashboardGrid.tsx:877`). | **CÓ (LỖI P0!)** (`DashboardGrid.tsx:877`). | **CÓ** (`DashboardGrid.tsx:877`). |
| **Cho phép Drag / Resize / Pin / Hide / Save / Undo?** | **KHÔNG** (`isLocked=true`, `static=true`, `SaveLayout:460` trả `400`). | **CÓ (RÒ RỈ!)** — `DashboardGrid.tsx:69` đặt `isEditable = dashboardMode !== 'D0' && !isLayoutLocked && !isPreviewMode`, `SaveLayout:460` chỉ chặn `D0`. | **CÓ** (`Preview` không ghi DB → `Accept` ghi version mới có `ParentLayoutId` → `Save` → `Undo`). |
| **Tự động đổi layout khi người dùng chưa chấp nhận?** | **KHÔNG.** | **KHÔNG.** | **KHÔNG** — `POST /api/recommendations/preview` trả `persisted: false`, chỉ `POST /api/recommendations/{id}/accept` mới ghi `DashboardLayouts`. |

---

## 2. CHI TIẾT CÁC PHÁT HIỆN (FINDINGS)

### FIND-D-01 — CRITICAL (P0) — `D1` bị nhiễm `RecommendationCard` và `RecommendationEngineService` (`A3`)
- **File path:** `frontend/src/components/grid/DashboardGrid.tsx`
- **Component / Line:** `DashboardGrid`, dòng `877`
- **Hiện trạng thực tế:** `{dashboardMode !== 'D0' && (<div ...><RecommendationCard /></div>)}` khiến `RecommendationCard` hiển thị ở cả `D1` và `D2`. Khi mount trên `D1`, `RecommendationCard.tsx:65-71` tự động gọi `GET /api/recommendations?algorithm=A3`, hiển thị gợi ý hành vi, lời giải thích, nút `Preview` và nút `Accept` (khi bấm `Accept`, `DashboardContext.tsx:335-338` còn chuyển thẳng `dashboardMode` từ `D1` sang `D2`).
- **Expected behavior:** `D1` chỉ là *Role-based Dashboard* (thuần `RolePriorityOrder` & `WidgetRolePermissions`), **tuyệt đối không** hiển thị `RecommendationCard` và **không** gọi `RecommendationEngineService`.
- **Gap:** Điều kiện `D1` bị ô nhiễm nặng bởi cơ chế thích ứng hành vi của `D2`, phá vỡ phép so sánh `RQ1` (`D1` vs `D0`) và `RQ2` (`D2` vs `D1`).
- **Mức độ nghiêm trọng:** **CRITICAL (P0)**
- **Đề xuất sửa:** Đổi điều kiện render tại `DashboardGrid.tsx:877` thành `{dashboardMode === 'D2' && (...)}` và bổ sung guard tại `RecommendationCard.tsx:61` chỉ fetch khi `dashboardMode === 'D2'`.
- **Acceptance criteria:** Trên `D1`, không render `RecommendationCard` và 0 request gửi tới `/api/recommendations`.
- **Dependencies:** Không (Batch A).

### FIND-D-02 — HIGH (P0) — Nút `Like`/`Dislike` và quyền chỉnh sửa bố cục rò rỉ sang `D0` và `D1`
- **File path:** `frontend/src/components/grid/DashboardGrid.tsx` & `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs`
- **Component / Method / Line:** `DashboardGrid.tsx:69` (`isEditable`), `DashboardGrid.tsx:764-813` (nút `ThumbsUp`/`ThumbsDown`), `DashboardController.cs:460-463` (`SaveLayout`)
- **Hiện trạng thực tế:**
  1. Nút `Like`/`Dislike` trong `DashboardGrid.tsx:764-813` render ở **mọi chế độ kể cả `D0` và `D1`** (không bọc điều kiện `dashboardMode === 'D2'`), cho phép người tham gia thay đổi `UserPreferences.ExplicitScore` ngay khi đang đánh giá `D0`/`D1`.
  2. `isEditable = dashboardMode !== 'D0' && !isLayoutLocked && !isPreviewMode` (dòng 69) cho phép người dùng kéo-thả, ghim, ẩn và lưu bố cục tùy biến ngay trong `D1`, làm mờ ranh giới giữa `D1` (Role-based cố định theo vai trò) và `D2` (Adaptive có tùy biến).
- **Expected behavior:** Trong `D0` và `D1`, khóa các thao tác phản hồi tường minh `Like`/`Dislike` (chỉ bật ở `D2`), và khóa chỉnh sửa kéo-thả/ghim/ẩn ở `D1` (hoặc chốt rõ với GVHD nếu cho phép tùy biến thủ công ở `D1`).
- **Gap:** Rò rỉ tín hiệu `ExplicitScore` trong `D0`/`D1` và rò rỉ khả năng tùy biến `D2` vào `D1`.
- **Mức độ nghiêm trọng:** **HIGH (P0)**
- **Đề xuất sửa:** Bọc cụm `Like`/`Dislike` trong `{dashboardMode === 'D2' && (...)}`; chốt hành vi `isEditable` của `D1` (`dashboardMode === 'D2'`, cập nhật đồng bộ `DashboardController.GetLayout` & `SaveLayout` trả `isLocked = true` cho `D1` nếu khóa tùy biến).
- **Acceptance criteria:** Trên `D0` và `D1`, không hiển thị `Like`/`Dislike` và không làm biến đổi `UserPreferences.ExplicitScore`; trên `D2`, mọi nút Drag/Pin/Hide/Like/Dislike/Save/Undo hoạt động đầy đủ.
- **Dependencies:** Phê duyệt của GVHD/người dùng về việc khóa kéo-thả trên `D1` (khớp `Ke_hoach_NCKH_Adaptive_Dashboard.md:86` và `experiment-plan.md:18`).

### FIND-D-03 — HIGH (P1) — `D2` chưa có giai đoạn Learning Phase → Profile Freeze → Evaluation Phase
- **File path:** `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs` & `frontend/src/components/modals/ExperimentModal.tsx`
- **Method / Line:** `DashboardController.GetLayout:337-374`, `ExperimentModal.tsx:414-460`
- **Hiện trạng thực tế:** Khi người tham gia vào `D2` lần đầu, `UserPreferences` đang ở trạng thái cold-start ($I = 0, E = \text{null}$), và `DashboardController.GetLayout(mode=D2)` khởi tạo bố cục từ `BuildBaselineItemsForRole(roleWidgets)` — giống hệt `D1` trừ khi người dùng chủ động tương tác rồi bấm `Preview → Accept`. Hơn nữa, không có cơ chế đóng băng `UserPreferences` khi bước vào lượt tính giờ đánh giá tác vụ `D2`.
- **Expected behavior:** Theo `Ke_hoach_NCKH_Adaptive_Dashboard.md:313`, tách rõ **Learning Phase** (thu thập hành vi thật → sinh đề xuất/bố cục thích ứng `D2`) khỏi **Evaluation Phase** (khóa profile, không dùng hành vi trong lượt đánh giá để đổi profile/bố cục giữa chừng).
- **Gap:** Nguy cơ `D2` trên thực tế đo đạc trở thành bản sao của `D1` nếu người tham gia làm thẳng tác vụ mà chưa qua pha học sở thích.
- **Mức độ nghiêm trọng:** **HIGH (P1)**
- **Đề xuất sửa:** Bổ sung trạng thái `D2Stage` (`LEARNING` / `EVALUATION`) + khóa ghi `UserPreferences` khi `D2Stage == EVALUATION` (Batch C/E).
- **Acceptance criteria:** Tương tác trong `LEARNING` cập nhật `UserPreferences`; khi chuyển sang `EVALUATION`, tương tác vẫn ghi vào `UserInteractions` nhưng `UserPreferences` không đổi trong suốt lượt đánh giá.
- **Dependencies:** Phê duyệt thiết kế 2 pha `D2` (`DEC-06`).
