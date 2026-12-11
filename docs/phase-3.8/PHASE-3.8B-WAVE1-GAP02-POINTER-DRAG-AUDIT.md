# PHASE 3.8B – WAVE 1: GAP-02 POINTER DRAG READ-ONLY AUDIT

**Dự án:** AdaptiveDashboardResearch  
**Thời điểm kiểm tra:** 2026-12-08 (22:28 UTC+7)  
**Chế độ:** **STRICT READ-ONLY AUDIT** — 0 file source code bị sửa, 0 migration chạy, 0 kết nối live DB.

---

## 1. PHẠM VI KIỂM TRA & MÔI TRƯỜNG XÁC MINH

- **Trình duyệt & profile cô lập:** Google Chrome `Chrome/158.0.8127.108` chạy độc lập với `--user-data-dir=C:\Temp\ChromePilotTest --remote-debugging-port=9222 --remote-debugging-address=127.0.0.1` (không đụng profile Chrome chính).
- **Database kiểm thử đã xác minh:** `adaptive_dashboard_test_isolated` trên `127.0.0.1:5443` (container `adaptive-dashboard-postgres-test`). **0 kết nối tới `adaptive_dashboard_db`.**
- **Tài khoản kiểm thử:** Tài khoản test độc lập `ISO_STU_001` (không xuất mật khẩu/token/connection string).
- **Server tạm phục vụ kiểm thử:** Backend (`http://127.0.0.1:5000`, trỏ test DB cô lập) và Frontend (`http://localhost:5173`) đã được tắt sạch sẽ ngay sau khi hoàn tất phiên kiểm tra.

---

## 2. FILE VÀ METHOD THỰC TẾ ĐÃ KIỂM TRA (CODE AUDIT)

| File | Method / Vị trí dòng | Vai trò & Bằng chứng thực tế |
|---|---|---|
| `frontend/src/components/grid/DashboardGrid.tsx` | `isEditable` (dòng 69), `rglLayouts` (dòng 90–151), `handleDragStop` (dòng 153–177), `ResponsiveGridLayout` (dòng 626–640), `.widget-drag-handle` (dòng 669) | `isEditable = dashboardMode !== 'D0' && !isLayoutLocked && !isPreviewMode`; đặt `static: !isEditable` trên từng item, `isDraggable={isEditable}`, `isResizable={isEditable}`, `draggableHandle=".widget-drag-handle"`; khi `onDragStop` phát sinh `logInteraction('MOVE', ...)` và gọi `updateGridLayout(..., true)`. |
| `frontend/src/context/DashboardContext.tsx` | `persistWidgetsToBackend` (dòng 472–498), `updateGridLayout` (dòng 500–532), `saveCurrentLayout` (dòng 534–536), `undoLayout` (dòng 538–555) | `saveCurrentLayout` gọi `PUT /api/dashboard/layout`; `undoLayout` gọi `POST /api/dashboard/layout/undo?mode=...` và khôi phục `items`, `version`, `canUndo`. *(Ghi nhận kỹ thuật: tại dòng 509–529, `setWidgets(prev => { nextWidgetsSnapshot = next; return next; })` chạy bất đồng bộ trong React 18+ nên `nextWidgetsSnapshot.length` bằng 0 ngay thời điểm kiểm tra `if (autoSave && nextWidgetsSnapshot.length > 0)` → autoSave không bắn ngay khi thả chuột, mà chỉ lưu DB khi người dùng bấm nút **Lưu bố cục**.)* |
| `backend/AdaptiveDashboard.Backend/Controllers/DashboardController.cs` | `GetLayout` (dòng 274–375), `SaveLayout` (dòng 435–604), `UndoLayout` (dòng 606–694) | `D0` trả `isLocked: true, isDraggable: false, isResizable: false` và từ chối `PUT /api/dashboard/layout` với HTTP `400` (dòng 460–463); `SaveLayout` lưu `PositionX`, `PositionY`, `Width`, `Height` vào `DashboardLayoutItems` và tăng `VersionNumber` kèm `ParentLayoutId`; `UndoLayout` vô hiệu hóa bản hiện tại và kích hoạt lại `ParentLayoutId`. |

---

## 3. KẾT QUẢ KIỂM THỬ POINTER DRAG THỰC TẾ TRÊN CHROME 158

### A. Kịch bản D2 (Widget kéo: `W12`)

| Bước | Thao tác thực tế | Phiên bản DB (`version`) | `canUndo` | Tọa độ DB của `W12` (`posX, posY, w, h`) | Tọa độ DOM của `W12` (`x, y, w, h`) | Ảnh bằng chứng |
|---|---|---:|---|---|---|---|
| **1. Trước Drag** | Mở Dashboard `D2` | `2` | `true` | `(0, 0, 6, 4)` | `(304, 393, 531, 512)` | `docs/evidence/phase-3.8b/gap02_d2_before_drag.png` |
| **2. Sau Pointer Drag** | Kéo chuột thật (`Input.dispatchMouseEvent`: `mousePressed` → 25 bước `mouseMoved` `+620px, +380px` → `mouseReleased`) trên `.widget-drag-handle` của `W12` | `2` *(chưa auto-save do React 18 batching)* | `true` | `(0, 0, 6, 4)` *(DB trước khi bấm Save)* | **`(851, 393, 531, 512)`** *(đã chuyển sang cột phải)* | `docs/evidence/phase-3.8b/gap02_d2_after_drag.png` |
| **3. Sau Save + Reload (F5)** | Bấm **Lưu bố cục** (`saveClicked = true`) → `Page.reload` (F5) → Mở lại `D2` | **`3`** | `true` | **`(6, 0, 6, 4)`** (`W14` dồn lên `(0,0)`) | **`(851, 393, 531, 512)`** *(giữ chính xác 100%)* | `docs/evidence/phase-3.8b/gap02_d2_after_save_reload.png` |
| **4. Sau Undo (Lần 1)** | Bấm **Hoàn tác (Undo)** (`undo1Clicked = true`) | **`2`** | `true` | **`(0, 0, 6, 4)`** | **`(304, 393, 531, 512)`** *(khôi phục chính xác pixel & tọa độ DB trước kéo)* | `docs/evidence/phase-3.8b/gap02_d2_after_undo.png` |
| **5. Kiểm chứng thêm Undo (Lần 2)** | Bấm **Hoàn tác (Undo)** lần 2 (`undo2Clicked = true`) | `1` | `false` | `(0, 4, 6, 4)` (bố cục mặc định `v1`) | `(304, 921, 531, 512)` | *(Xác nhận chuỗi `ParentLayoutId` hoạt động đến gốc)* |

### B. Kịch bản D0 (Widget thử kéo: `W10`)

| Bước | `isLocked` / `isDraggable` (API) | CSS Class | Tọa độ DB `W10` | Tọa độ DOM `W10` (`x, y, w, h`) | Ảnh bằng chứng |
|---|---|---|---|---|---|
| **Trước thử Drag** | `true` / `false` | `react-grid-item static` (`isStaticClass = true`) | `(0, 0, 6, 4)` | `(304, 354, 531, 512)` | — |
| **Sau thử Pointer Drag** (`+620px, +380px`, 20 bước) | `true` / `false` | `react-grid-item static` | `(0, 0, 6, 4)` *(không đổi)* | **`(304, 354, 531, 512)`** *(không dịch chuyển 1 pixel)* | `docs/evidence/phase-3.8b/gap02_d0_locked.png` |

### C. Lỗi Console & Network/API
- **JavaScript Console Errors:** **`0`** (`consoleErrors: []`).
- **API Errors (`HTTP >= 400` sau khi đăng nhập):** **`0`** (`apiErrors: []`).

---

## 4. ĐÁNH GIÁ 6 TIÊU CHÍ GAP-02

| STT | Tiêu chí đánh giá | Trạng thái | Bằng chứng xác minh |
|---:|---|---|---|
| 1 | `D2` drag hoạt động bằng chuột thật | **PASS** | `W12` dịch chuyển từ DOM `x=304` sang `x=851` qua 25 bước `mouseMoved`. |
| 2 | `Save` thành công | **PASS** | `PUT /api/dashboard/layout` tăng `version: 2 -> 3`, lưu `W12` tại `posX=6, posY=0`. |
| 3 | `Reload` (F5) giữ đúng vị trí | **PASS** | Sau F5, `W12` giữ nguyên `version: 3`, DB `(6, 0)` và DOM `(851, 393)`. |
| 4 | `Undo` hoạt động đúng | **PASS** | Bấm `Hoàn tác (Undo)` 1 lần khôi phục chính xác `version: 3 -> 2`, `W12` về `(0, 0)` và DOM `(304, 393)`. |
| 5 | `D0` khóa drag | **PASS** | API `isLocked=true, isDraggable=false`, CSS `static`, thử kéo chuột thật không đổi 1 pixel hay tọa độ DB. |
| 6 | Không có lỗi JavaScript/API nghiêm trọng | **PASS** | `consoleErrors: []`, `apiErrors: []`. |

**Tổng kết GAP-02:** **6 / 6 PASS — 0 FAIL — 0 BLOCKED — 0 NOT VERIFIED.**

---

## 5. LỖI PHÁT HIỆN, NGUYÊN NHÂN & ĐỀ XUẤT CHO GIAI ĐOẠN SAU

1. **Phát hiện hành vi tinh tế (Non-blocking, không làm fail chức năng Save/Undo):**
   - **Vị trí:** `frontend/src/context/DashboardContext.tsx:507-529` (`updateGridLayout`).
   - **Hiện tượng:** `handleDragStop` truyền `autoSave = true`, nhưng do `setWidgets(prev => { nextWidgetsSnapshot = next; return next; })` được React 18 batch bất đồng bộ, biến `nextWidgetsSnapshot` vẫn rỗng ở dòng 527 nên `autoSave` thực tế không tự gọi `PUT /api/dashboard/layout` ngay khi thả chuột. Nhờ vậy, khi người dùng bấm nút **Lưu bố cục**, hệ thống chỉ tạo đúng 1 version mới (`v2 -> v3`) và bấm **Undo** 1 lần quay đúng về `v2` (không bị tạo 2 version trùng nhau).
   - **Đề xuất giai đoạn sau (Optional cleanup):** Nếu ý định thiết kế là **chỉ lưu khi bấm nút "Lưu bố cục"** (tránh double-versioning), đổi rõ tham số `autoSave` ở `DashboardGrid.tsx:175,201` sang `false` để code tường minh với hành vi thực tế.
   - **File dự kiến ảnh hưởng (nếu dọn):** `frontend/src/components/grid/DashboardGrid.tsx`, `frontend/src/context/DashboardContext.tsx`.
   - **Rủi ro & Dependencies:** Rất thấp; không phụ thuộc GVHD.
