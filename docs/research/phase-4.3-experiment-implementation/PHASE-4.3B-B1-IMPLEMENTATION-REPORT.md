# PHASE 4.3B – B1 IMPLEMENTATION REPORT: KHÓA ĐIỀU HƯỚNG CHẾ ĐỘ TRONG PHIÊN CONTROLLED (ESC-01 / ESC-10 phần mode / M-7)

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-09 (UTC+7)  
**Phạm vi:** Batch B1 của `PHASE-4.3B-IMPLEMENTATION-PLAN.md` — chỉ B1 (không gộp B6 hay batch khác).  
**Cơ sở:** Đặc tả B1 trong plan + audit `PHASE-4.3A-READ-ONLY-AUDIT.md` (ESC-01, ESC-10 phần mode, M-7; gap F10: StartTask tin `DashboardCondition` client).  
**Ràng buộc tuân thủ:** không migration/schema change, không đổi công thức A3 / nghiệp vụ D0-D1-D2, không thêm thư viện frontend mới, giữ ngoại lệ researcher/coordinator, không kết nối live DB, không commit/push/reset/checkout/stash.

---

## 1. TÓM TẮT KẾT QUẢ

| Hạng mục | Kết quả |
| :--- | :--- |
| Backend: StartTask ép `session.CurrentCondition` khi controlled | ✅ + test PASS |
| Backend: client gửi điều kiện khác → **409 Conflict** | ✅ + test PASS |
| Backend: ngoại lệ researcher/coordinator (ADMIN/LEADERSHIP) override | ✅ + test PASS |
| Frontend: gate `requestDashboardMode` tại context (1 điểm) | ✅ + typecheck/build PASS |
| Frontend: Header/Sidebar khóa nút chế độ + thông báo "Chế độ do thực nghiệm kiểm soát" | ✅ + build PASS |
| Frontend: ExperimentModal payload dùng điều kiện thực tế từ server | ✅ + build PASS |
| Default mode ngoài session giữ `'D1'` | ✅ (không đổi) |
| Build backend + frontend | ✅ 0 Error / build OK |

---

## 2. FILE & VỊ TRÍ ĐÃ THAY ĐỔI

### 2.1 Backend — `Controllers/ExperimentsController.cs` (StartTask)

Thay khối `string condition = (request?.DashboardCondition ?? session.CurrentCondition ?? "D2")...` bằng:

- `enforceControlled && !isCoordinator` (coordinator = ADMIN/LEADERSHIP):
  - client gửi `DashboardCondition` khác `session.CurrentCondition` → **409** kèm `currentCondition` + `requestedCondition`;
  - ngược lại `condition = session.CurrentCondition` (server truth, kể cả khi client bỏ trống).
- Trường hợp còn lại (không controlled hoặc coordinator): giữ nguyên hành vi cũ.

### 2.2 Frontend — `src/context/DashboardContext.tsx`

| Vị trí | Thay đổi |
| :--- | :--- |
| State mới | `controlledProtocolActive`, `experimentSessionLayoutMode` — đồng bộ từ `getMySurveyStatus()` (chỉ bật khi session IN_PROGRESS + controlledProtocolActive) |
| `requestDashboardMode(mode)` | Wrapper gate duy nhất: trong phiên controlled, chỉ cho phép chế độ trùng layout mode của điều kiện hiện hành; trả `false` khi bị chặn (console.warn) |
| `experimentModeControlled` | Cờ hiển thị cho Header/Sidebar |
| Helper `toLayoutDashboardMode` | Map D2_OFF/D2_ON/D2 → 'D2', D0 → 'D0', D1 → 'D1' |
| Provider | Xuất 3 thành phần mới; `setDashboardMode` giữ nguyên cho luồng đồng bộ nội bộ do server điều khiển (modal) |

### 2.3 Frontend — `src/components/layout/Header.tsx` & `Sidebar.tsx`

- Chuyển nút đổi chế độ sang `requestDashboardMode`; chỉ log interaction khi áp dụng thành công.
- Khi `experimentModeControlled`: nút chế độ khác điều kiện hiện hành bị khóa (cursor not-allowed, opacity, tooltip "Chế độ do thực nghiệm kiểm soát — chỉ cho phép điều kiện hiện hành của phiên."); Header hiển thị badge **"🔒 Chế độ do thực nghiệm kiểm soát"**.

### 2.4 Frontend — `src/components/modals/ExperimentModal.tsx`

- Thêm `effectiveCondition = isControlledProtocol && surveyStatus?.currentCondition ? surveyStatus.currentCondition : selectedCondition` — điều kiện thực tế do server quyết định.
- Thay `selectedCondition` bằng `effectiveCondition` trong toàn bộ payload thực nghiệm: `startTask`, `completeTask.dashboardCondition`, `submitSurvey.evaluatedCondition`, `getSessionSurvey`, message xác nhận và metadata `logInteraction`. (Khi không controlled — coordinator/legacy — vẫn dùng `selectedCondition`, giữ quyền tự do.)

> **Diễn giải đặc tả:** plan ghi "gửi `dashboardCondition` lấy từ mode thực tế (đồng bộ qua context) thay vì `selectedCondition`". Dùng `dashboardMode` (context) sẽ làm mất phân biệt D2_OFF/D2_ON (cùng map về 'D2') → sai dữ liệu thực nghiệm. Vì vậy tôi dùng **`surveyStatus.currentCondition`** (server truth đã đồng bộ) — đúng tinh thần "không tin selectedCondition client".

### 2.5 Tests — `backend/AdaptiveDashboard.Tests/Phase43B1ModeLockTests.cs` (mới)

| Test | Kịch bản | Kết quả |
| :--- | :--- | :--- |
| `B1_01_Participant_StartTask_MismatchedCondition409_SameConditionOk` | Participant đi hết điều kiện 0 (có freeze nếu D2) → advance: StartTask với điều kiện cũ → **409**; không kèm điều kiện → ghi đúng CurrentCondition; kèm điều kiện khớp → 200 | ✅ PASS |
| `B1_02_Coordinator_StartTask_OverrideStillAllowed` | LEADERSHIP với session override (D0 hiện hành) → StartTask `dashboardCondition=D1` → 200, ghi D1 | ✅ PASS |

---

## 3. KẾT QUẢ KIỂM THỬ THỰC TẾ

| Lệnh | Kết quả |
| :--- | :--- |
| `dotnet test --filter Phase43B1ModeLockTests` (isolated DB @ 127.0.0.1:5443) | **2/2 PASS** (4 s) |
| Regression: B1 + B3 + B4 + B5 + Wave2 (Batch C/D/E, gồm BatchD_03 StartTask) + P7 | **29/29 PASS** (16 s) |
| `dotnet build AdaptiveDashboard.sln` | **0 Error** |
| Frontend `npm run build` (`tsc -b && vite build`) | ✅ Typecheck + build OK (cảnh báo chunk size tồn tại từ trước) |

---

## 4. BẰNG CHỨNG RÀNG BUỘC

| Ràng buộc | Bằng chứng |
| :--- | :--- |
| Không migration/schema | Không file Migration/SqlMigrations nào được chạm |
| Không đổi công thức A3 / D0-D1-D2 | Chỉ chặn điều hướng và ép điều kiện — không đụng logic xếp hạng hay định nghĩa điều kiện |
| Không thêm thư viện frontend | `package.json` không đổi |
| Ngoại lệ coordinator giữ nguyên | B1_02 PASS; điều kiện `roleCode is not (Admin or Leadership)` sao chép nguyên mẫu từ StartSession/GET feed |
| Chỉ dùng isolated test DB | Fail-closed validator; không chạm live DB (5442) |
| Bảo toàn thay đổi hiện có | `git status` giữ nguyên baseline 18 mục, không commit/push/reset/checkout/stash |

---

## 5. NOT VERIFIED / LƯU Ý

1. **E2E trình duyệt** (bấm Header đổi mode trong phiên → bị chặn): thuộc Batch G/B11 (cần Chrome profile cô lập) — ở B1 chỉ xác minh qua gate context + build; hành vi giao diện chưa test trên trình duyệt thật.
2. **Live DB:** không kết nối (đúng ràng buộc).
3. **Legacy P3/P5** (host cũ thiếu `IEmailService`): tình trạng như các báo cáo trước — thuộc Batch B11.
4. **`setDashboardMode` raw vẫn được export** cho luồng đồng bộ nội bộ của ExperimentModal (server-driven: load/select/advance đều đặt đúng điều kiện hiện hành). Các điểm người dùng bấm (Header/Sidebar) đã chuyển hết sang `requestDashboardMode`. Nếu muốn khóa tuyệt đối ở tầng type, có thể tách `setDashboardMode` thành internal cho modal ở phase sau.
5. **Full suite:** chưa chạy toàn bộ test project (phạm vi chọn lọc theo rủi ro B1); chạy đầy đủ thuộc Batch B11.

---

## 6. KẾT LUẬN

Batch B1 (ESC-01 / ESC-10 phần mode / M-7) hoàn tất: participant không còn đường đổi chế độ ngoài điều kiện hiện hành của phiên controlled (gate UI tại context + ép server tại StartTask với 409), coordinator giữ quyền override, payload thực nghiệm luôn dùng điều kiện thực tế từ server. Toàn bộ test mới + regression liên quan PASS; frontend typecheck + build OK. **Dừng tại B1, chờ nghiệm thu trước khi chuyển B6.**
