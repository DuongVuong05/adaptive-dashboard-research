# G3-DOCUMENTATION-REMEDIATION-REPORT — SỬA 9 MỤC TÀI LIỆU GĐ3

- **Ngày:** 2026-12-12 (UTC+7)
- **Căn cứ:** mục 6 của `G3-RESEARCH-DOCUMENTATION-AUDIT-REPORT.md` + phê duyệt của chủ dự án (documentation-only).
- **Ràng buộc tuân thủ:** không sửa source code/schema/migration, không sửa .env/compose/Live, không đổi thuật toán/điều kiện, không tạo GT, không đụng dữ liệu Pilot/Main, không tự phê duyệt QD, không git add/commit/push. ✅

---

## 1. DANH SÁCH 9 MỤC ĐÃ XỬ LÝ (+ 1 bổ sung đã duyệt theo mục 2 phê duyệt)

| # | Mục | File | Trạng thái |
|---|---|---|---|
| 1 | SatisfactionScore mô tả lỗi thời | `docs/research/research-questions.md` dòng 35 | ✅ Đã sửa |
| 2 | LIKE/DISLIKE "chưa tách" lỗi thời | `docs/research/research-questions.md` dòng 45 (bảng RQ3) | ✅ Đã sửa |
| 3 | Bảng trạng thái RQ1/RQ3/RQ4 lỗi thời | `docs/research/research-questions.md` dòng 43–48 | ✅ Đã sửa |
| 4 | DashboardCondition domain cũ (3 giá trị) | `docs/architecture/database-schema.md` dòng 113, 129 + bổ sung ghi chú 4 bảng telemetry | ✅ Đã sửa |
| 5 | SatisfactionScore "mức độ hài lòng" | `docs/architecture/database-schema.md` dòng 114 | ✅ Đã sửa |
| 6 | Thiếu 10 endpoint auth + admin/accounts | `docs/architecture/api-design.md` §2.1 | ✅ Đã bổ sung |
| 7 | Thiếu Participant Eligibility + Threats to Validity | `docs/experiments/experiment-plan.md` (mục 3b, 3c mới) | ✅ Đã bổ sung |
| 8 | Thiếu Retention/Deletion + Data Access | `docs/experiments/INFORMED-CONSENT-AND-ETHICS-PROTOCOL.md` (mục 3b, 3c mới — DRAFT) | ✅ Đã bổ sung |
| 9 | Kiểu trích dẫn không nhất quán | `docs/research/literature-review.md` §6 | ✅ Đã thống nhất author-year |
| B1* | Research Gap + Contributions (mục 2 phê duyệt) | `docs/research/problem-statement.md` (mục 1.6, 1.7 mới) | ✅ Đã bổ sung |

*B1 nằm trong phần "Problem Statement" của văn bản phê duyệt (không phải 9 mục gốc).

## 2. NỘI DUNG TRƯỚC/SAU (tóm tắt)

| Mục | Trước | Sau |
|---|---|---|
| 1 | "hiện `ExperimentsController.cs:908` đang gán trùng `session.SatisfactionScore = computedTrust`" | "code hiện tại KHÔNG sao chép TrustScore sang SatisfactionScore (DEC-02 … NEVER copy … cột giữ null); trạng thái PENDING GVHD APPROVAL (QD-4/DEC-01)" |
| 2 | "cần tách sạch tín hiệu LIKE/DISLIKE … khỏi ImplicitScore" | "đã tách (`InteractionsController.cs:880-881`)" |
| 3 | RQ1 "Live DB chờ migration"; RQ3 "chưa có script Python + bộ nhãn"; RQ4 "chờ tách SatisfactionScore" | RQ1 "178/0/83, Live DB đủ 000–006, PILOT active"; RQ3 "pipeline offline đã có (CLI + 31/31 pytest + anti-leakage fail-closed), chờ G-03/QD-1 đóng băng nhãn"; RQ4 "D2_OFF ẩn đồng bộ reason/score/MatchPercentage/preview summary; chờ QD-3/4" |
| 4 | `DashboardCondition: D0, D1, D2` | "5 giá trị `D0/D1/D2/D2_OFF/D2_ON` (CHECK 002/006); ngoài ExperimentResults còn trên 4 bảng telemetry (006)" |
| 5 | "Điểm đo độ khả dụng SUS và mức độ hài lòng" | "SusScore riêng; SatisfactionScore giữ null riêng biệt theo DEC-01/02; hài lòng đo bằng 3 thang độc lập" |
| 6 | Chỉ có login/me/switch-role | Thêm 10 endpoint (verify-otp, resend-otp, consent, invitation-details, accept-invitation, verify-email, forgot/reset-password, resend-verification, logout) + nhóm `/api/admin/accounts` — contract lấy trực tiếp từ controller/DTO |
| 7 | Không có | Mục 3b Eligibility (**PENDING GVHD** — đề xuất, không tự chốt) + 3c Threats to Validity (8 đe dọa × biện pháp, khớp thiết kế đã triển khai) |
| 8 | Không có | Mục 3b Retention/Deletion + 3c Data Access — **DRAFT, PENDING GVHD APPROVAL**, mốc thời gian/đối tượng để trống chờ GVHD |
| 9 | Danh mục đánh số 1–14 | Danh mục author-year sắp theo tên tác giả + ghi chú "không bổ sung tài liệu chưa xác minh" |
| B1 | Không có | 1.6 Research Gap (4 khoảng trống, dẫn 14 tài liệu) + 1.7 Contributions (tách thiết kế/hệ thống vs thực nghiệm dự kiến; tuyên bố trung thực "không khẳng định giả thuyết đã chứng minh") |

## 3. CĂN CỨ ĐỐI CHIẾU

- Endpoint/auth contracts: đọc trực tiếp `AuthController.cs` (routes + DTO: `VerifyOtpRequest(ChallengeToken, Otp)`, `ResendOtpRequest(ChallengeToken)`, `AcceptInvitationRequest(Token, Password, ConfirmPassword)`, `ForgotPasswordRequest(Email)`, `ResetPasswordRequest(Token, NewPassword, ConfirmPassword)`, `UpdateConsentRequest(Consent)`) và `AdminAccountController.cs` (GET/POST/PUT/DELETE + resend/revoke-invitation + test-email).
- Schema: `schema.sql` + `Data/SqlMigrations/006_Phase43_TelemetryCondition_Up.sql` (5-condition CHECK × 4 bảng).
- DEC-01/02: `ExperimentsController.cs` ("DEC-02: NEVER copy computedTrust into SatisfactionScore").
- LIKE/DISLIKE: `InteractionsController.cs:880-881`.
- Trạng thái test/migration/phase: bằng chứng thực thi GĐ1–GĐ2 (178/0/83; live 000–006; PILOT active).

## 4. NỘI DUNG CÒN PENDING GVHD (giữ nguyên nhãn, không tự quyết)

1. QD-1..QD-5 — 6/6 `PENDING` trong decision log; package giữ nguyên khu vực chữ ký.
2. Eligibility: các tiêu chí ngành/năm học/mức bắt buộc — đánh dấu `PENDING GVHD`.
3. Retention/Deletion + Data Access: mốc thời gian lưu/xóa, đối tượng truy cập — `DRAFT — PENDING GVHD APPROVAL`, không điền giá trị cụ thể.
4. Bảng kiểm định chính thức: chờ QD-5.

## 5. KIỂM TRA CHÉO TÍNH NHẤT QUÁN

- Grep các mẫu mô tả cũ trên 7 file đã sửa: **0 sót**.
- Kiểm tra link nội bộ các file đã sửa: **0 link vỡ**.
- Không thêm tài liệu tham khảo mới nào; không đổi kết luận nghiên cứu đã có căn cứ.
- Chương 5–6 báo cáo cuối giữ nguyên `[CHỜ DỮ LIỆU PILOT & MAIN STUDY]` — không chạm.

## 6. DANH SÁCH FILE THAY ĐỔI (Git — CHƯA commit)

```
 M docs/research/research-questions.md
 M docs/research/problem-statement.md
 M docs/research/literature-review.md
 M docs/architecture/database-schema.md
 M docs/architecture/api-design.md
 M docs/experiments/experiment-plan.md
 M docs/experiments/INFORMED-CONSENT-AND-ETHICS-PROTOCOL.md
?? G3-RESEARCH-DOCUMENTATION-AUDIT-REPORT.md   (audit trước)
?? G3-DOCUMENTATION-REMEDIATION-REPORT.md      (báo cáo này)
```

## 7. KẾT LUẬN

# **PASS**

- 9 mục + 1 bổ sung đã duyệt được xử lý đúng phạm vi, có căn cứ đối chiếu trực tiếp từ implementation; không tạo mâu thuẫn mới; các nội dung thuộc thẩm quyền GVHD giữ nguyên nhãn PENDING/DRAFT.
- GĐ3 sau remediation: tài liệu khớp code/thiết kế ở mọi mục đã duyệt; phần còn lại phụ thuộc GVHD (QD-1..5, eligibility, retention).

*Hoàn tất — dừng chờ nghiệm thu, không tự chuyển sang commit.*
