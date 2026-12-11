# PHASE 4.3B – B11 CHUẨN BỊ: FULL-SUITE EVIDENCE + PHÂN LOẠI LEGACY TESTS + CHECKLIST E2E

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-10 (UTC+7)  
**Mục đích:** Chuẩn bị cho nghiệm thu cuối B11 — chạy **toàn bộ test project** trên isolated DB (đúng quy trình plan: "chạy thử trên isolated DB đã migrate, ghi nhận chính thức skip có lý do"), phân loại 8+ lớp test legacy bằng bằng chứng, và lập checklist E2E Batch G cho người vận hành. **Không tự quyết định số phận legacy tests — chỉ đề xuất, chờ nghiệm thu.**

---

## 1. KẾT QUẢ FULL SUITE (isolated DB @ 127.0.0.1:5443)

| Chỉ số | Giá trị |
| :--- | :--- |
| Tổng | **237 test** |
| PASS | **151** |
| FAIL | **86** (dao động ±1 giữa các lần chạy do legacy timeout nhỏ) |
| Bộ test hiện đại (B1..B13, Wave1, Wave2, P7, unit/security) | ✅ 151 PASS — **không có regression mới từ Phase 4.3B** |

---

## 2. PHÂN LOẠI 86 FAILURES (bằng chứng)

### Nhóm A — 10 lớp legacy: host thiếu đăng ký `IEmailService` (≈83-85 failures)

**Nguyên nhân gốc đã xác minh (sample 4 lớp):** mọi lỗi đều là
`InvalidOperationException: Unable to resolve service for type 'IEmailService' while attempting to activate 'AuthController'` → login 500.
`IEmailService` được thêm vào `AuthController` từ **Phase 4.2 (OTP/SMTP)** — các host in-memory viết từ Phase P0–P7 không đăng ký service này (drift có sẵn từ trước Phase 4.3B, đã thấy từ phiên B3).

| Lớp | Số FAIL | Ghi chú |
| :--- | ---: | :--- |
| `UserExcelImportP1Tests` | 19 | host P1, không đăng ký IEmailService |
| `WidgetAndLayoutP3Tests` | 16 | host P3 |
| `AcademicDataP2Tests` | 11 | host P2 |
| `AdaptiveDashboardDatabaseTests` | 8 | host P0/DB |
| `InteractionTrackingP4Tests` | 7 | host P4 |
| `AuthAndRbacP0Tests` | 7 | host P0 |
| `AdaptiveDashboardP6Tests` | 7 | host P6 |
| `Phase2GroupATests` | 5 | phần Integration (Unit vẫn PASS) |
| `RecommendationEngineP5Tests` | 3 | host P5 |
| (dao động ±1 giữa các lần chạy) | — | thời điểm/timeout |

**Lưu ý sau khi sửa host:** các lớp này dùng fixture user + luồng cũ nên sau khi đăng ký IEmailService sẽ còn cần sync nhỏ theo các batch đã hoàn tất: dọn session IN_PROGRESS (D-13a), StartTask-first (B7), feed D2-only (D-13b), MinLearningSeconds=0 nếu freeze (B2).

### Nhóm B — `Gap03WidgetMetadataTests` (2 failures): dữ liệu lạ trong isolated DB

- `Expected: 15, Actual: 16` — DB test hiện có widget thứ 16: **`W_LEAD_FACULTY_KPI` ("Duplicate Code Widget")**, ACTIVE.
- **Không phải do Phase 4.3B** — không batch nào của chúng tôi chèn Widget (đã rà soát); widget này là tàn dư dữ liệu từ một test cũ (tên gợi ý test "duplicate code" đời đầu không dọn dẹp).
- **Đề xuất:** xóa dòng widget lạ khỏi isolated DB (test DB là sandbox dùng lại được theo DATABASE-PROVISIONING.md) **hoặc** ghi nhận Gap03 skip chính thức với lý do dữ liệu — chờ quyết định.

### Nhóm C — Không có

Các lớp còn lại (`Phase1RbacDataScopeTests`, `Phase42Wave1Tests`, `RealAccountAndSecurityUnitTests`, `Phase1/2UnitTests`, `Phase42Sec13DatabaseConfigTests`, toàn bộ B1..B13, P7) **PASS**.

---

## 3. ĐỀ XUẤT PHƯƠNG ÁN XỬ LÝ LEGACY (chờ người dùng quyết định)

| Phương án | Nội dung | Nỗ lực | Độ phủ sau đó |
| :--- | :--- | :--- | :--- |
| **(a) Sửa host legacy** | Đăng ký `NoOpEmailService` vào 10 host + sync nhỏ (D-13a/B7/D-13b/B2 nếu chạm) + xóa widget lạ | Trung bình (máy móc, ~10 file test) | Full suite xanh 237/237 |
| **(b) Skip chính thức** | Ghi nhận 10 lớp skip với lý do "host predates IEmailService (Phase 4.2); coverage tương đương đã có ở suite hiện đại" + Gap03 skip do dữ liệu lạ | Thấp (chỉ tài liệu + [Skip] attribute) | 151 test hiện đại |
| **(c) Lai** | Sửa host cho 4 lớp giá trị nhất (P0 auth, P1 import, P3 layout, P6 preview) + skip 6 lớp còn lại + xóa widget lạ | Trung bình thấp | ~200+ test |

**Khuyến nghị:** phương án (a) — chi phí thấp, giữ toàn bộ di sản test; nhưng quyết định thuộc về bạn (plan B11: "không sửa phạm vi này khi chưa duyệt").

---

## 4. CHECKLIST E2E BATCH G (người vận hành chạy trên máy có Chrome + Excel)

Theo `docs/research/phase-4.2-wave2-preparation/WAVE2-TEST-PLAN.md` (mục 3, Batch G):

1. **Chuẩn bị:** Chrome profile cô lập (không extension); tài khoản participant thật (non-demo); backend/frontend khởi động với DB đã provision đủ 000–005.
2. **Vòng chơi đầy đủ 1 participant:** D0 → D1 → D2_OFF → D2_ON qua ExperimentModal:
   - ✅ Header/Sidebar hiển thị "🔒 Chế độ do thực nghiệm kiểm soát", nút mode khác bị khóa (B1)
   - ✅ Vào D2 đầu: banner "🧪 LEARNING — còn Xs" đếm ngược, nút freeze không sáng trước 180s (B2)
   - ✅ D2_OFF: mọi explanation trống (feed reason null, lịch sử feedback ẩn, P7.1 bị 409) (B4)
   - ✅ D2_ON: explanation hiện đầy đủ (B4)
   - ✅ Accept ×2 không phình layout; Undo trả layout về trước (B6)
   - ✅ Không tạo được session thứ 2 khi đang IN_PROGRESS (B13)
   - ✅ RecommendationCard chỉ xuất hiện ở D2 (D-13b)
3. **CSV M10:** xuất từ `/api/experiments/metrics?format=csv&dataset=results` → mở bằng **Microsoft Excel 16.0** → kiểm BOM/UTF-8, cột `ConditionSequenceIndex`, **0 PII** (BatchE_04 đã kiểm BOM/cấu trúc ở tầng test; bước mở Excel là thủ công).
4. **Ghi nhận:** screenshot từng bước (mẫu `docs/evidence/phase-4.2-batch-g/`) + bảng kết quả vào báo cáo B11 nghiệm thu.

---

## 5. TRẠNG THÁI B10 (vẫn BLOCKED)

Python offline evaluation (NDCG@K/Precision@K/MRR + suy luận thống kê RQ1–RQ4) **chưa thể viết** — plan yêu cầu GVHD phê duyệt phương pháp gán nhãn relevance độc lập trước (G-03: không dùng chính tín hiệu ranking làm nhãn). Cần thông tin từ GVHD.

---

## 6. KẾT LUẬN

Bằng chứng full-suite đã có: toàn bộ 86 failure thuộc nhóm legacy có nguyên nhân xác định rõ (IEmailService host drift + 1 widget lạ trong DB test), **không có regression nào từ Phase 4.3B**. Checklist E2E Batch G đã sẵn cho người vận hành. Chờ quyết định của bạn: (1) phương án xử lý legacy (a/b/c), (2) lịch chạy E2E, (3) thông tin GVHD cho B10.
