# Chỉ mục Tài liệu Chuẩn hóa (`docs/INDEX.md`)

Tài liệu này ánh xạ trực tiếp các tài liệu chuẩn hóa mới nhất (đã đồng bộ **Phase 4.4**) với **Kế hoạch triển khai NCKH 24 tuần** để tránh nhầm lẫn với các bản lưu trữ lịch sử (`docs/audits/phase-3-archive/`, `docs/research/phase-4.*`).

| Mục trong Kế hoạch NCKH | Tài liệu chuẩn hóa (Canonical) | Trạng thái |
|---|---|---|
| **Mục I — Bài toán & Câu hỏi nghiên cứu (O1–O6)** | [problem-statement.md](research/problem-statement.md)<br>[research-questions.md](research/research-questions.md) | Đã đồng bộ Stage 3 |
| **Mục I (O1) — Tổng quan & Bảng đối chiếu công trình** | [literature-review.md](research/literature-review.md) | Đã bổ sung 14 trích dẫn & bảng O1 |
| **Mục III (O2, O3) — Hồ sơ sở thích, Công thức & Giả mã** | [behavior-data-design.md](research/behavior-data-design.md) | Đã đồng bộ code & bổ sung giả mã O2/O3 |
| **Mục IV — Kiến trúc & Triển khai kỹ thuật** | [README.md](../README.md)<br>[system-architecture.md](architecture/system-architecture.md) | Khớp Docker + .NET 10 + React 19 + Python |
| **Mục V & VI — Thiết kế thực nghiệm & Kịch bản A/B** | [experiment-plan.md](experiments/experiment-plan.md)<br>[PILOT-RUNBOOK.md](research/phase-4.3-experiment-implementation/PILOT-RUNBOOK.md) | Đã đồng bộ 12-block, 12 tác vụ, D2 Learning, G-03 |
| **Biểu mẫu Pilot & Bộ chấm mù Ground Truth (`PP-08` / BƯỚC 4b)** | [SECONDARY-GT-2A-FORM-PILOT.md](experiments/forms/SECONDARY-GT-2A-FORM-PILOT.md)<br>[PRIMARY-GT-76-BLINDED-ANNOTATION-GUIDE.md](experiments/forms/PRIMARY-GT-76-BLINDED-ANNOTATION-GUIDE.md)<br>[LEADERSHIP-TASK-CLARITY-CHECK-FORM.md](experiments/forms/LEADERSHIP-TASK-CLARITY-CHECK-FORM.md)<br>[manifest_template.json](../data/ground_truth/manifest_template.json) | Đã tạo đủ biểu mẫu & 5 CSV UTF-8 BOM (76 cặp mù, `3A`, `2A`) — sẵn sàng in / gửi chuyên gia |
| **Nghiệm thu Trước Pilot (`PP-06`, `PP-07`, Sign-Off)** | [PRE-PILOT-MANUAL-SMOKE-AND-EXCEL-CHECKLIST.md](experiments/PRE-PILOT-MANUAL-SMOKE-AND-EXCEL-CHECKLIST.md)<br>[PRE-PILOT-ACCEPTANCE-SIGN-OFF.md](experiments/PRE-PILOT-ACCEPTANCE-SIGN-OFF.md) | Sẵn sàng chạy tay ~25 phút (`PP-06`, `PP-07`) và ký biên bản `PP-01..PP-10` |
| **Mục VI.6 — Đạo đức nghiên cứu & Phiếu đồng thuận** | [INFORMED-CONSENT-AND-ETHICS-PROTOCOL.md](experiments/INFORMED-CONSENT-AND-ETHICS-PROTOCOL.md) | Đầy đủ phiếu Consent, Tracking Gate & SOP rút lui |
| **Quản trị GVHD (`QD-1..QD-5`, v1.1)** | [PHASE-4.3-GVHD-DECISION-PACKAGE.md](research/phase-4.3-evaluation-pipeline/PHASE-4.3-GVHD-DECISION-PACKAGE.md)<br>[GVHD-ONE-PAGE-EXECUTIVE-BRIEF.md](research/qd-specifications/GVHD-ONE-PAGE-EXECUTIVE-BRIEF.md) | **`APPROVED BY GVHD (23/12/2026)`** — Đã mở khóa BƯỚC 3 & chấm GT 76 cặp song song |
| **Bộ Đặc tả Quyết định Nghiên cứu (`QD-1..QD-5`)** | [QD-1](research/qd-specifications/QD-1-GROUND-TRUTH-SPEC-PA3-v1.1.md) · [QD-2](research/qd-specifications/QD-2-INTERACTION-WEIGHTS-SPEC-PAD.md) · [QD-3](research/qd-specifications/QD-3-RANKING-AND-D2OFF-SPEC-PATCH6.md) · [QD-4](research/qd-specifications/QD-4-RESEARCH-DECISIONS-AND-RQ-SPEC.md) · [QD-5](research/qd-specifications/QD-5-STATISTICAL-POLICY-AND-PREPILOT-CHECKLIST.md) | 5/5 **`APPROVED BY GVHD (23/12/2026)`** · `V3 = 0/10 NOT EXECUTED` · 8 Source Contracts mở cho BƯỚC 5 |
| **Kiểm toán & Lộ trình hoàn thiện** | [PROJECT-COMPLETION-AUDIT-AND-ROADMAP.md](audits/PROJECT-COMPLETION-AUDIT-AND-ROADMAP.md) | Bản kiểm toán toàn diện (11/12/2026) |
| **Lộ trình các bước cuối (cập nhật)** | [FINAL-STEPS-ROADMAP.md](audits/FINAL-STEPS-ROADMAP.md) | 8 bước cuối hoàn thành dự án & Pilot/Main (23/12/2026, v1.1) — thay thế phần lộ trình của bản kiểm toán |
| **Biên bản nghiệm thu Đợt A (Pre-Pilot)** | [DOT-A-PRE-PILOT-FIX-REPORT.md](audits/DOT-A-PRE-PILOT-FIX-REPORT.md) | 8 hạng mục P0/P1 đã nghiệm thu (24/12/2026) |
| **Mục XI — Dự thảo Báo cáo NCKH (6 chương)** | [FINAL-RESEARCH-REPORT-DRAFT.md](research/FINAL-RESEARCH-REPORT-DRAFT.md) | Hoàn thiện Chương 1–4; Chương 5–6 chờ dữ liệu Pilot/Main |
