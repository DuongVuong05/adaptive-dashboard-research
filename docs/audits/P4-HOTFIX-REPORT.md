# BÁO CÁO KHẮC PHỤC LỖI P4 (P4 HOTFIX REPORT – TARGET 100%)
## Dự án: Adaptive Dashboard Research
**Đường dẫn dự án:** `C:\Users\ADMIN\Documents\AdaptiveDashboardResearch`  
**Cơ sở đối chiếu:** [`P4-TESTING-AUDIT-REPORT.md`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/P4-TESTING-AUDIT-REPORT.md)  
**Phạm vi:** Khắc phục toàn bộ 6 lỗi (`BUG-P4-01` → `BUG-P4-06`) được phát hiện trong báo cáo QA Audit P4, hoàn thiện 100% luồng thu thập hành vi tương tác người dùng phục vụ P5/P6.

---

## 1. TỔNG QUAN 6 LỖI P4 ĐÃ KHẮC PHỤC

| Mã lỗi | Mức độ | Mô tả trong Báo cáo Audit | Trạng thái sau Hotfix |
|---|---|---|---|
| **BUG-P4-01** | **High** | Thiếu API `GET /api/interactions/me` và `GET /api/admin/analytics/events` | **PASS (`100%`)** — Đã triển khai `GET /api/interactions/me` và `GET /api/admin/analytics/events` (phân quyền `[Authorize(Roles = "ADMIN,LEADERSHIP")]`, lọc theo `userId`, `roleId`, `roleCode`, `widgetId`, `widgetCode`, `actionType`, `dashboardMode`, `sessionId`, `from`, `to`, phân trang & thống kê tổng hợp). |
| **BUG-P4-02** | **High** | Lệch định dạng `SessionId` giữa Frontend (`"sess-..."`) và Backend (`Guid.TryParse`) làm sinh `SessionId` ngẫu nhiên mới cho từng sự kiện | **PASS (`100%`)** — Frontend sinh UUID v4 chuẩn (`crypto.randomUUID()`); Backend bổ sung hàm `ResolveConsistentSessionId` chuyển đổi mọi chuỗi phiên bất kỳ thành deterministic UUID qua MD5. |
| **BUG-P4-03** | **Medium** | Chưa chống ghi trùng (Idempotency) khi Client retry cùng `(UserId, SessionId, ClientSequence)` | **PASS (`100%`)** — Đã kiểm tra chống ghi trùng trên cả `/api/interactions/events` và `/api/interactions/batch`, trả về `duplicateSkipped = true` và không cộng dồn điểm 2 lần. |
| **BUG-P4-04** | **Medium** | Chưa đo `DwellTimeMs` tự động trên Frontend & chưa loại trừ thời gian tab bị ẩn (`document.visibilityState`) | **PASS (`100%`)** — Đã tích hợp bộ đo `DwellTimeMs` tự động trong `DashboardContext.tsx`, lắng nghe sự kiện `visibilitychange` để tạm dừng khi `document.hidden === true` và tiếp tục khi tab hiển thị lại. |
| **BUG-P4-05** | **Medium** | `LogBatch` gán cứng `D2` và `UpdatePreferenceScoreAsync` không tăng `ViewCount` / `MeaningfulInteractionCount` | **PASS (`100%`)** — `LogBatch` đọc chính xác `ev.DashboardMode` (`D0`/`D1`/`D2`); `UpdatePreferenceScoreAsync` tăng đúng `ViewCount` (khi `VIEW`), `MeaningfulInteractionCount` (khi thao tác có ý nghĩa) và cộng thưởng `DwellTimeMs >= 3000ms`. |
| **BUG-P4-06** | **Low / Medium** | Dropdown lọc lớp/học phần gửi `'CLICK'` thay vì `'FILTER'`; ô tìm kiếm `SEARCH` chưa debounce | **PASS (`100%`)** — Đã đổi toàn bộ dropdown lọc lớp/học phần/học kỳ sang `'FILTER'` (`+2.0` điểm) và thêm debounce `450ms` cho ô tìm kiếm `'SEARCH'` trên `Header.tsx`. |

---

## 2. DANH SÁCH FILE ĐÃ THAY ĐỔI / THÊM MỚI

1. **Sửa:** [`backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Backend/Controllers/InteractionsController.cs)
   - Bổ sung `ResolveConsistentSessionId`, validation `ActionType` / `DwellTimeMs` / `ClientSequence` / `DashboardMode`, chống ghi trùng `(UserId, SessionId, ClientSequence)`, cập nhật `ViewCount` & `MeaningfulInteractionCount`, và thêm 2 endpoints `GET /api/interactions/me` & `GET /api/admin/analytics/events`.
2. **Sửa:** [`frontend/src/context/DashboardContext.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/context/DashboardContext.tsx)
   - Sinh UUID v4 cho `sessionIdRef` và tích hợp bộ đo `DwellTimeMs` tự động có loại trừ thời gian ẩn tab (`visibilitychange`).
3. **Sửa:** [`frontend/src/components/layout/Header.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/layout/Header.tsx)
   - Bổ sung debounce `450ms` cho sự kiện `SEARCH`.
4. **Sửa:** [`frontend/src/views/LeadershipDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LeadershipDashboard.tsx) & [`frontend/src/views/LecturerDashboard.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/views/LecturerDashboard.tsx)
   - Ghi nhận đúng `ActionType = 'FILTER'` khi người dùng lọc theo lớp, học phần hoặc học kỳ.
5. **Sửa:** [`frontend/src/components/modals/InteractionDrawer.tsx`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/components/modals/InteractionDrawer.tsx), [`frontend/src/api/types/dtos.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/api/types/dtos.ts), [`frontend/src/types/index.ts`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/frontend/src/types/index.ts)
   - Bổ sung `dwellTimeMs` và `sessionId` vào DTO, state và file CSV xuất chuỗi hành vi nghiên cứu.
6. **Thêm mới:** [`backend/AdaptiveDashboard.Tests/InteractionTrackingP4Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/InteractionTrackingP4Tests.cs)
   - Bộ 7 bài kiểm thử tích hợp chuyên sâu cho P4.

---

## 3. KẾT QUẢ KIỂM THỬ & REGRESSION (`67/67 PASS`)

| Bộ kiểm thử | File Test | Số lượng Test | Kết quả | Nội dung kiểm chứng |
|---|---|---:|---|---|
| **P0 – Auth & RBAC** | [`AuthAndRbacP0Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/AuthAndRbacP0Tests.cs) | 9 | **9 PASS / 0 FAIL** | Đăng nhập JWT + HttpOnly Cookie, Logout thu hồi token, RBAC. |
| **P1 – Excel User Import** | [`UserExcelImportP1Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/UserExcelImportP1Tests.cs) | 20 | **20 PASS / 0 FAIL** | Import người dùng từ Excel, preview, phát hiện trùng, gán role. |
| **P2 – Academic & Dashboard Data** | [`AcademicDataP2Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/AcademicDataP2Tests.cs) | 15 | **15 PASS / 0 FAIL** | Lớp `CNTTK23M`, 6 sinh viên, 5 môn học, GPA Dương Văn Vương cao nhất lớp, lịch học từ Thứ 2. |
| **P3 – Widget Catalog & Grid Layout D0/D1** | [`WidgetAndLayoutP3Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/WidgetAndLayoutP3Tests.cs) | 16 | **16 PASS / 0 FAIL** | 15 widgets, 19 quyền, D0/D1, Drag & Resize, Mode validation (`BUG-P3-01`). |
| **P4 – Interaction Tracking** | [`InteractionTrackingP4Tests.cs`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/backend/AdaptiveDashboard.Tests/InteractionTrackingP4Tests.cs) | 7 | **7 PASS / 0 FAIL** | Nhất quán `SessionId`, chống ghi trùng Idempotency khi retry, `LogBatch` bảo toàn `D0`/`D1`/`D2`, cập nhật chính xác `ViewCount` & `MeaningfulInteractionCount`, `GET /api/interactions/me`, phân quyền `403`/`200` trên `GET /api/admin/analytics/events`, validation `400`/`403` cho dữ liệu không hợp lệ. |
| **Frontend Build** | `npm --prefix frontend run build` | — | **PASS (0 errors)** | `tsc -b && vite build` thành công (`0 errors`, `0 warnings`). |

---

## 4. KẾT LUẬN

- Toàn bộ 6 lỗi trong [`P4-TESTING-AUDIT-REPORT.md`](file:///C:/Users/ADMIN/Documents/AdaptiveDashboardResearch/P4-TESTING-AUDIT-REPORT.md) đã được khắc phục hoàn toàn.
- **Giai đoạn P4 đạt `100%`**, cung cấp nguồn dữ liệu hành vi sạch, nhất quán theo phiên (`SessionId`, `ClientSequence`, `DwellTimeMs`, `ViewCount`, `MeaningfulInteractionCount`) và sẵn sàng 100% cho **P5 (User Preference Model & Weighted Ranking)** và **P6 (Adaptive Dashboard D2)**.
