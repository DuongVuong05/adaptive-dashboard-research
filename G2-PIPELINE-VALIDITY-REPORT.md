# G2-PIPELINE-VALIDITY-REPORT — GIAI ĐOẠN 2: PIPELINE & SCIENTIFIC VALIDITY

- **Ngày lập:** 2026-12-12 (UTC+7)
- **Nguyên tắc:** phần kỹ thuật thực thi + kiểm chứng; phần khoa học (nhãn Ground Truth, chính sách kiểm định) KHÔNG tự quyết — chờ GVHD ký QD-1/QD-5.

---

## 1. KẾT QUẢ TỪNG PHASE

| Phase | Nội dung | Kết quả | Bằng chứng |
|---|---|---|---|
| 2.1 | Ground Truth Design | ✅ Hạ tầng sẵn sàng / ⏸️ **Nhãn cuối chờ GVHD QD-1** | Template 76 cặp `data/ground_truth/task_widget_relevance_template.csv` (0 dòng dữ liệu — đúng quy trình chờ chấm chuyên gia); giao thức tại `PHASE-4.3-EVALUATION-STEP1-GROUND-TRUTH-PROTOCOL.md` |
| 2.2 | ETL Schema Alignment | ✅ **Phát hiện & sửa lệch schema** | `data_extractor.py` tham chiếu `rf."PreviousAction"` (cột không tồn tại trong schema chính thức — chỉ còn `FeedbackAction`) → đã bỏ; validator chạy sạch trên DB provision mới: **10 bảng, 0 null/duplicate/orphan/mode/algorithm/score-mismatch** |
| 2.3 | Target Leakage Elimination | ✅ **Gate fail-closed chứng minh thực tế** | CLI với GT nguồn vòng tròn → `ValueError: Anti-leakage violation (G-03): forbidden circular ground truth sources detected: ['IMPLICIT_SCORE']`; không có GT → `ranking_evaluation: null` (không bịa số); cleaner chỉ join `IndependentGroundTruth` (đã xác minh `data_cleaner.py:275-336`) |
| 2.4 | Evaluation CLI | ✅ **Sửa 2 lỗi API-mismatch & chạy trọn vẹn** | `extract_all()` → `extract_all_tables()`; `clean_and_build_datasets()` → `clean_all_raw_tables()` + `build_processed_datasets()` (CLI chưa từng chạy được đường `--from-db` — 31 test chỉ phủ đường CSV); sau sửa: `--from-db` trích **2906 results / 822 surveys / 9923 rankings**, chạy stats + xuất chart |
| 2.5 | Statistical Analysis | ✅ Module hoàn chỉnh / ⏸️ **Kiểm định suy luận chờ QD-5 + dữ liệu Pilot** | Summary có descriptives đủ điều kiện (D0/D1/D2_OFF/D2_ON, n, mean, sd, CI 95%); module paired-t/Wilcoxon/Friedman/McNemar/Holm-Bonferroni có code + test (31/31) — chỉ chạy chính thức khi GVHD chốt STAT-POL-01 |
| 2.6 | Visualization & Reporting | ✅ | `fig_duration_by_condition.png` xuất tự động; JSON summary đầy đủ |
| 2.7 | DB & Docker Reproducibility | ✅ (đã chứng minh ở GĐ1) | Initdb volume trống 9 script; E2E môi trường `adaptive-e2e` dựng từ đầu 2 lần thành công |
| 2.8 | Pipeline Integration Testing | ✅ | `validate_experiment_data.py` (P8.1) + `run_full_evaluation.py --from-db` + **31/31 pytest** đều chạy trên schema thật |

## 2. LỖI TÌM ĐƯỢC & ĐÃ SỬA TRONG GĐ2 (chưa commit — chờ lệnh)

| File | Lỗi | Sửa |
|---|---|---|
| `ai-service/evaluation/data_extractor.py` | SELECT cột `PreviousAction` không tồn tại → extractor/validator vỡ với schema chính thức | Bỏ cột (undo-provenance lấy từ Comment metadata + interactions — đã có fallback) |
| `scripts/run_full_evaluation.py` | Gọi `extractor.extract_all()` không tồn tại | → `extract_all_tables()` |
| `scripts/run_full_evaluation.py` | Gọi `cleaner.clean_and_build_datasets()` không tồn tại | → `clean_all_raw_tables()` + `build_processed_datasets()` |

## 3. GATE 2 — KẾT LUẬN

**GATE 2: PASS (kỹ thuật) — có điều kiện (khoa học).**

- ✅ Pipeline xử lý dữ liệu theo schema chính thức (extract → clean → build → stats → viz).
- ✅ Không Target Leakage (gate fail-closed chứng minh thực tế; 31/31 test).
- ✅ Kiểm định có thể tái lập (CLI + seed + provisioning chuẩn).
- ⏸️ Điều kiện khoa học: nhãn G-03 (QD-1) và chính sách STAT-POL-01 (QD-5) **phải do GVHD phê duyệt trước khi chạy đánh giá chính thức trên dữ liệu Pilot** — pipeline sẽ vẫn từ chối hoặc bỏ trống mọi kết quả thiếu chúng (không tự đặt chuẩn khoa học).

## 4. VIỆC CÒN LẠI

1. Commit 3 file pipeline sửa + báo cáo này (chờ lệnh).
2. Sau khi GVHD ký QD-1: tổ chức chấm 76 cặp → đóng băng SHA-256 → chạy `--ground-truth` + `--ground-truth-sha256`.
3. Sau Pilot (GVHD duyệt QD-5): chạy kiểm định suy luận chính thức trên dữ liệu PILOT.
4. Giai đoạn 3 (tài liệu) — chờ phê duyệt riêng.
