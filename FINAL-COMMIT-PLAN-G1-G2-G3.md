# FINAL-COMMIT-PLAN-G1-G2-G3 — KẾ HOẠCH COMMIT TỔNG HỢP (READ-ONLY)

- **Ngày:** 2026-12-12 (UTC+7)
- **Trạng thái:** KẾ HOẠCH — chưa `git add`, chưa commit, chưa push. Chờ người dùng duyệt từng nhóm.

---

## 1. GIT STATUS TỔNG THỂ (chạy lại tươi)

- `git status --porcelain -uall` = **19 mục** (không phải 21 như ước lượng trước — Git là nguồn chân lý): **14 modified + 5 untracked**, **0 staged**.
- `git diff --stat`: 14 file, +281/−32.

```
 M .gitignore
 M G1-DECISIONS-EXECUTION-REPORT.md
 M ai-service/evaluation/data_extractor.py
 M backend/AdaptiveDashboard.Backend/Controllers/AdminAccountController.cs
 M backend/AdaptiveDashboard.Backend/Services/ExcelImportService.cs
 M backend/AdaptiveDashboard.Tests/Phase42Wave2Tests.cs
 M docs/architecture/api-design.md
 M docs/architecture/database-schema.md
 M docs/experiments/INFORMED-CONSENT-AND-ETHICS-PROTOCOL.md
 M docs/experiments/experiment-plan.md
 M docs/research/literature-review.md
 M docs/research/problem-statement.md
 M docs/research/research-questions.md
 M scripts/run_full_evaluation.py
?? G1-FINAL-ACCEPTANCE-REPORT.md
?? G2-PIPELINE-VALIDITY-REPORT.md
?? G3-DOCUMENTATION-REMEDIATION-REPORT.md
?? G3-RESEARCH-DOCUMENTATION-AUDIT-REPORT.md
?? docker-compose.e2e.yml
```

## 2. KIỂM TRA AN TOÀN (đã chạy, kết quả)

| Kiểm tra | Kết quả |
|---|---|
| `.env`, `.env.e2e`, `e2e_devmail/`, `backups/`, `data/raw|processed|synthetic`, `results/`, `backend/.tools/` bị ignore | ✅ 9/9 quy tắc khớp `git check-ignore -v` |
| `data/ground_truth/` | ✅ chỉ template 3 dòng (header + 2 comment), trackable, **không đụng** |
| Secrets/dump/dataset trong 19 mục | ✅ 0 (danh sách không chứa env/dump/CSV dataset/binary) |
| QD-1..QD-5 | ✅ giữ nguyên `PENDING` (decision log còn 14 nhắc PENDING; package không nằm trong danh sách thay đổi) |
| Chương 5–6 báo cáo cuối | ✅ giữ nguyên `[CHỜ DỮ LIỆU PILOT & MAIN STUDY]` (file không nằm trong danh sách thay đổi) |
| Ground Truth chưa phê duyệt | ✅ không có dữ liệu GT nào được thêm vào repo |
| Dữ liệu pipeline → kết quả nghiên cứu | ✅ các báo cáo chỉ mô tả quy trình; không có số liệu Pilot/Main giả định |

## 3. CÁC NHÓM COMMIT ĐỀ XUẤT

### Nhóm 1 — `fix(backend): P0-5 ActiveRoleId trigger ordering + regression test` (3 file)

| File | Thay đổi |
|---|---|
| `backend/AdaptiveDashboard.Backend/Controllers/AdminAccountController.cs` | CreateMember: lưu user (ActiveRoleId=null) → lưu UserRoles → gán ActiveRoleId → lưu (+12/−?) |
| `backend/AdaptiveDashboard.Backend/Services/ExcelImportService.cs` | Import sinh viên: cùng thứ tự an toàn trigger (+6) |
| `backend/AdaptiveDashboard.Tests/Phase42Wave2Tests.cs` | Thêm regression `BatchD_05_AdminCreateMember_…` (+37) |

- **Message:** `fix(backend): P0-5 ActiveRoleId trigger ordering + regression test`
- **Dependency:** không phụ thuộc nhóm nào; nhóm 3 (docs) mô tả behavior này.
- **Rủi ro/review:** product code — đã được bạn phê duyệt riêng và kiểm chứng 3 tầng (suite 178/0/83, E2E 201, chuỗi participant hoàn chỉnh).

### Nhóm 2 — `fix(ai-service): ETL schema alignment + evaluation CLI --from-db` (2 file)

| File | Thay đổi |
|---|---|
| `ai-service/evaluation/data_extractor.py` | Bỏ cột ảo `PreviousAction` (schema chính thức chỉ có `FeedbackAction`; undo-provenance qua Comment metadata + interactions) |
| `scripts/run_full_evaluation.py` | `extract_all()` → `extract_all_tables()`; cleaner API 2 bước (`clean_all_raw_tables` + `build_processed_datasets`) |

- **Message:** `fix(ai-service): align ETL with official schema + wire evaluation CLI --from-db`
- **Dependency:** không; cần commit trước nhóm 5 (báo cáo G2 dẫn chứng).
- **Rủi ro/review:** pipeline code — 31/31 pytest xanh sau sửa; validator 0 vi phạm trên DB chuẩn; CLI `--from-db` chạy trọn vẹn.

### Nhóm 3 — `docs: GĐ3 documentation remediation` (7 file)

| File | Thay đổi |
|---|---|
| `docs/research/research-questions.md` | Đồng bộ §3 với code (SatisfactionScore, LIKE/DISLIKE, trạng thái RQ1/3/4) |
| `docs/research/problem-statement.md` | Thêm 1.6 Research Gap + 1.7 Contributions |
| `docs/research/literature-review.md` | Thống nhất kiểu trích dẫn author-year |
| `docs/architecture/database-schema.md` | DashboardCondition 5 giá trị × 4 bảng; SatisfactionScore theo DEC-01/02 |
| `docs/architecture/api-design.md` | Bổ sung 10 endpoint auth + nhóm admin/accounts |
| `docs/experiments/experiment-plan.md` | Thêm 3b Eligibility (PENDING GVHD) + 3c Threats to Validity |
| `docs/experiments/INFORMED-CONSENT-AND-ETHICS-PROTOCOL.md` | Thêm 3b Retention/Deletion + 3c Data Access (DRAFT, PENDING GVHD) |

- **Message:** `docs: GĐ3 research documentation remediation (9 items)`
- **Dependency:** nội dung phản ánh code nhóm 1–2 → commit SAU nhóm 1, 2.
- **Rủi ro/review:** không có thay đổi khoa học; mọi quyết định GVHD giữ nhãn PENDING/DRAFT.

### Nhóm 4 — `infra: E2E compose override + mail catcher ignore` (2 file)

| File | Thay đổi |
|---|---|
| `docker-compose.e2e.yml` | Mới — override môi trường `adaptive-e2e` (container/port/volume/network riêng, DEV_MAIL_CATCHER_DIR) |
| `.gitignore` | Thêm `e2e_devmail/` |

- **Message:** `infra: isolated E2E compose override (adaptive-e2e) + mail catcher ignore`
- **Dependency:** không. **Không chứa secret** (đã xác minh — secrets nằm trong `.env.e2e` đã git-ignored).
- **Rủi ro/review:** config-only; chạy E2E thật 2 lần thành công, Live không đụng.

### Nhóm 5 — `docs(reports): GĐ1/GĐ2/GĐ3 acceptance & audit reports` (5 file)

| File | Thay đổi |
|---|---|
| `G1-FINAL-ACCEPTANCE-REPORT.md` | Mới — nghiệm thu GĐ1 |
| `G2-PIPELINE-VALIDITY-REPORT.md` | Mới — Gate 2 |
| `G3-RESEARCH-DOCUMENTATION-AUDIT-REPORT.md` | Mới — audit GĐ3 |
| `G3-DOCUMENTATION-REMEDIATION-REPORT.md` | Mới — kết quả sửa 9 mục |
| `G1-DECISIONS-EXECUTION-REPORT.md` (M) | Các phần E–J bổ sung trong ngày |

- **Message:** `docs(reports): GĐ1 acceptance + GĐ2 pipeline + GĐ3 documentation reports`
- **Dependency:** commit cuối cùng (tham chiếu kết quả các nhóm trên).
- **Rủi ro/review:** không; chỉ ghi nhận bằng chứng, không chứa số liệu nghiên cứu.

## 4. ĐỐI CHIẾU TEST EVIDENCE (177 vs 178)

- **177/0/83 (260 test):** trạng thái sau Phase 1.1 + PP_09 — dùng trong các báo cáo giữa phiên.
- **178/0/83 (261 test):** số mới nhất — **+1 test `BatchD_05_AdminCreateMember_…`** (regression P0-5, thêm trong GĐ1 finalization). Không phải chênh lệch do tổng hợp — là test mới thực sự.
- **Bằng chứng ổn định:** 3× full suite 177/0/83 (GĐ1 STEP 1) + 3× 178/0/83 (nghiệm thu GĐ1, mỗi lần DB sạch mới) + P7 riêng 5/5 + nhóm va chạm 12/12 + 31/31 pytest (GĐ2, chạy lại 2 lần trong ngày). Đủ bằng chứng về độ ổn định trong cửa sổ kiểm chứng.

## 5. THỨ TỰ COMMIT ĐỀ XUẤT

1 → 2 → 4 → 3 → 5 (fix trước, docs theo sau, reports cuối).

## 6. RỦI RO CÒN TỒN TẠI

| Rủi ro | Mức | Ghi chú |
|---|---|---|
| Commit product fix (nhóm 1) không kèm re-run suite ngay trước commit | Thấp | Đã có 178/0/83 sau fix; khi commit tôi sẽ chạy lại suite 1 lần nữa để chốt hash ↔ bằng chứng |
| CRLF warnings (Git Bash) | Không đáng kể | Cảnh báo hiển thị, không ảnh hưởng nội dung |
| Chưa push | — | Chờ phê duyệt riêng; không push trong kế hoạch này |

## 7. DANH SÁCH CẦN NGƯỜI DÙNG XÁC NHẬN

1. Duyệt 5 nhóm + 5 message (hoặc chỉnh message).
2. Xác nhận thứ tự commit 1→2→4→3→5.
3. Xác nhận chạy lại backend suite trước khi commit nhóm 1 (khuyến nghị: CÓ).
4. Xác nhận KHÔNG push trong đợt này.
5. *(Tùy chọn)* gộp nhóm 4 vào nhóm 1 nếu muốn ít commit hơn.

---
*Kế hoạch kết thúc — chờ duyệt từng nhóm, không tự thực hiện.*
