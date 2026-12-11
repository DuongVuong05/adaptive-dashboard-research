# G1-FOLLOWUP-AUDIT-REPORT — PRE-PILOT / PILOT READINESS FOLLOW-UP AUDIT

- **Ngày lập:** 2026-12-11 (UTC+7)
- **Loại audit:** READ-ONLY — không sửa code, không đổi .env, không migration DB, không restart container, không commit/push, không xóa dữ liệu.
- **Phạm vi:** 4 hạng mục (test B1/B2/B4/B6/B13, PILOT-RUNBOOK, MatchPercentage, Git change inventory).

---

## 1. EXECUTIVE SUMMARY

Hệ thống đã qua Giai đoạn 1 (11 phase) với 176/0/83 backend tests trên DB sạch, initdb tái lập được, live DB đủ migration 006 và cohort PILOT đang hoạt động. Follow-up audit này phát hiện **7 finding** (0 Critical, 2 High, 4 Medium, 1 Low):

1. **[High] MatchPercentage bất nhất giữa đường generation (trung thực 0–100) và reuse (clamp 50–99)** — ảnh hưởng hiển thị cho người tham gia ở D2_ON, có thể làm nhiễu phép đo Trust/Acceptance của RQ4/H4. Không ảnh hưởng dữ liệu DB.
2. **[High] `data/` và `results/` chưa được git-ignore** — `git add -A` sẽ commit dataset nghiên cứu (677 dòng CSV legacy + processed) vào repo.
3. **[Medium] 5 file test (B1/B2/B4/B6/B13) helper tạo user thiếu `ResearchConsent`** — chưa fail (0 lệnh POST /api/interactions) nhưng là mìn chậm.
4. **[Medium] Cổng consent (Phase 1.2) chưa có test chủ động** — mô phỏng user không-đồng-ý chỉ nằm trong test legacy đã SKIP.
5. **[Medium] PILOT-RUNBOOK chưa cập nhật migration 006** (chỉ nhắc 005).
6. **[Low] PILOT-RUNBOOK thiếu tiêu chí bắt đầu/kết thúc Pilot và quy trình rollback.**
7. **[Low] `.pytest_cache` tự git-ignore bằng file nội bộ** — không cần xử lý.

Không phát hiện secrets/credentials/PII trong tập tin sẽ commit (đã quét .env.example, frontend/.env.*, appsettings.json, ai-service, data/*.csv headers).

---

## 2. FINDINGS CHI TIẾT

### Hạng mục 1 — Audit 5 file test (B1, B2, B4, B6, B13)

**Finding 1.1 — Helper thiếu ResearchConsent (Risk: Medium)**

- **Evidence:** `Phase43B1ModeLockTests.cs:143`, `Phase43B2D2LearningTests.cs:142`, `Phase43B4ExplanationLockTests.cs:142`, `Phase43B6AcceptIdempotentUndoTests.cs:138`, `Phase43B13SessionGuardTests.cs:140` — mỗi file có 1 helper `CreateAndLoginTestUserAsync` với khối `new ApplicationUser` không chứa `ResearchConsent`/`ResearchConsentAt`.
- **Tác động hiện tại:** 5 file này có **0** lệnh POST `/api/interactions` (đã đếm) — flow accept/reject/preview/freeze không đi qua cổng consent nên test vẫn xanh. Rủi ro tiềm ẩn: bất kỳ test tương lai nào trong các suite này gọi /api/interactions sẽ nhận 200 OK + `consentSkipped` âm thầm và assert sai.
- **Phân biệt consented/unconsented:** Không có test nào trong 5 file cố ý mô phỏng user không-đồng-ý.

**Finding 1.2 — Cổng consent chưa có test chủ động (Risk: Medium)**

- **Evidence:** Toàn bộ suite không có test ACTIVE nào assert đường `consentSkipped`. Mô phỏng user không-đồng-ý duy nhất nằm ở `AdaptiveDashboardDatabaseTests.cs:166` (comment: "Lecturer2 has ResearchConsent = false by default -> research collection must be rejected") — thuộc test legacy đã SKIP theo plan B11.
- **Tác động:** Cổng Phase 1.2 (yêu cầu đạo đức bắt buộc) đang được bảo vệ gián tiếp (mọi helper consent=true hoạt động), nhưng không có test nào chứng minh user chưa-đồng-ý bị chặn ghi dữ liệu.

**Đề xuất sửa tối thiểu (không áp dụng trong audit này):**
- 5 file: chèn 2 dòng `ResearchConsent = true, ResearchConsentAt = DateTimeOffset.UtcNow` vào khối `new ApplicationUser` — đúng pattern đã áp dụng cho 7 file trong Phase 1.1.
- Bổ sung 1 test ACTIVE cho đường consent-skip (ví dụ trong `Phase43PrePilotTelemetryTests`): tạo user `ResearchConsent=false` → POST /api/interactions → assert response có `consentSkipped = true` và `recordedCount = 0`, DB không có dòng mới.

---

### Hạng mục 2 — Audit PILOT-RUNBOOK

**Finding 2.1 — Runbook chỉ nhắc migration 005, thiếu 006 (Risk: Medium)**

- **Evidence:** `docs/research/phase-4.3-experiment-implementation/PILOT-RUNBOOK.md:14-25` — Bước A chỉ backup + áp `005_Phase43_D2Learning_Up.sql`. Migration `006_Phase43_TelemetryCondition_Up.sql` không xuất hiện ở bất kỳ dòng nào.
- **Thực tế hiện tại:** 006 đã áp lên live DB ngày 11/12/2026 (4 cột DashboardCondition + 4 CK + 2 index; backup `backups/live_db_pre_006_20261211_215153.dump` đã validate restore 100% parity).
- **Đề xuất:** Bổ sung bước A3 (áp 006) kèm ghi chú "đã áp 11/12/2026 — chỉ chạy lại cho triển khai mới"; cập nhật tên mẫu backup `live_db_pre_006_*`.

**Finding 2.2 — Phần cấu hình PILOT hiện đã khớp thực tế (Risk: Low)**

- **Evidence:** Runbook Bước B (dòng 36-42) mô tả mặc định PILOT — hiện `.env` đã `EXPERIMENT_ACTIVE_PHASE=PILOT` và backend container đang chạy với `ExperimentSettings__ActivePhase=PILOT` (đã xác minh `docker inspect`). Đề xuất chỉ thêm 1 dòng ghi nhận ngày chuyển đổi (trước đó từng là MAIN).

**Finding 2.3 — Thiếu tiêu chí bắt đầu/kết thúc Pilot trong runbook (Risk: Low)**

- **Evidence:** Runbook có mục 4 (kết thúc đợt thử nghiệm) là các bước vận hành xuất CSV/backup, nhưng không nêu tiêu chí nghiệm thu Pilot (Exit Criteria DEC-05: 0 lỗi nghiêm trọng, 100% đủ 4 điều kiện, 0 orphan/duplicate, CSV sạch — hiện nằm ở `docs/PHASE-3.6-GVHD-DECISION-LOG.md`). Đề xuất cross-link.

**Finding 2.4 — Thiếu quy trình rollback (Risk: Low)**

- **Evidence:** Down-scripts `00X_*_Down.sql` tồn tại trong `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/` nhưng runbook không nhắc; quy trình restore từ `.dump` đã được validate thực tế ngày 11/12 (DB `restore_validate_20261211_2205`, 33 bảng, 9 phiên). Đề xuất thêm mục rollback ngắn: `pg_restore --no-owner --no-privileges` từ dump + chạy preflight.

---

### Hạng mục 3 — Audit MatchPercentage

**Finding 3.1 — Generation "honest" ≠ Reuse clamp 50–99 (Risk: High)**

- **Evidence:**
  - Đường generation: `RecommendationEngineService.cs:336-337` — `// Phase 1.5 Honest MatchPercentage` → `Math.Clamp(item.FinalScore * 100.0, 0.0, 100.0)`.
  - Đường reuse: `RecommendationEngineService.cs:489` — `Math.Clamp(r.Score * 100.0, 50.0, 99.0)` (sàn 50% cũ vẫn còn).
- **Tác động hiển thị:** Cùng một batch: lần đọc đầu (generation) hiển thị % trung thực (ví dụ 0.44 → 44%); lần đọc sau không có tín hiệu mới (reuse) hiển thị 50%. Người tham gia ở D2_ON thấy con số thay đổi mà không có hành động nào — phá vỡ tính nhất quán của explanation, có thể làm nhiễu **TrustScore và Acceptance Rate của RQ4/H4** (biến phụ thuộc đo trong chính điều kiện này).
- **Tác động dữ liệu nghiên cứu:** Không. Đường reuse chỉ đọc DB; giá trị lưu trong `ContextMetadata.matchPercentage` và cột `Score` đến từ generation (trung thực). M10/CSV exports đọc DB → không bị ảnh hưởng.
- **Đối chiếu test:** `PP_05` (đã sửa Phase 1.1) assert `matchPercentage ∈ [0,99]` chỉ phủ đường generation; không test nào phủ reuse display.
- **Đối chiếu tài liệu:** GVHD package QD-3 vẫn mô tả clamp 50–99 như hiện trạng (`PHASE-4.3-GVHD-DECISION-PACKAGE.md` mục QD-3, bối cảnh 2) — lỗi thời so với patch Phase 1.5.
- **Đề xuất xử lý không sai lệch dữ liệu Pilot:** sửa 1 dòng 489 thành `(int)Math.Round(r.Score * 100.0)` (giữ nguyên khoảng 0–100, không sàn 50). Đây là thay đổi display-only: không migration, không đụng dữ liệu đã thu, an toàn cho dữ liệu Pilot đang thu thập. Đồng thời cập nhật văn bản QD-3 trước khi trình GVHD.

---

### Hạng mục 4 — Git Change Inventory

**Tổng quan:** `git status --porcelain` = 19 mục: `M .gitignore`, `M README.md`, 17 nhóm untracked (`backend/`, `frontend/`, `ai-service/`, `docs/`, `data/`, `results/`, `scripts/`, `docker-compose.yml`, `.env.example`, `.dockerignore`, `requirements.txt`, 7 file audit MD ở gốc). Toàn bộ công trình Phase 4.x vẫn **chưa commit** — repo chỉ có 1 commit ban đầu `f3005bd`.

| Nhóm | Nội dung | Quy mô |
|---|---|---|
| `.gitignore` (M) | Thêm `.dotnet_home/`, `*.tsbuildinfo`, pattern backup `*.dump`/`backups/` (SEC-15) | 11 dòng thêm |
| `README.md` (M) | Viết lại: React 19/.NET 10/PG16, gỡ SASRec/GRU4Rec (khớp DEC-06) | ~50 dòng |
| `backend/` | 83 file .cs (API + tests), schema.sql, SqlMigrations 000–006 + Down + Preflight, Dockerfile, sln | lớn |
| `frontend/` | 53 file src (React 19 + TS + Vite), Dockerfile, nginx.conf, env examples | lớn |
| `ai-service/` | 17 file .py (evaluation pipeline + 31 pytest), Dockerfile | vừa |
| `docs/` | 146 file .md (research phases 4.0–4.3, GVHD package, runbook) | lớn |
| `data/` | ground_truth template + raw/processed CSVs (677 dòng, de-identified: không email/tên, chỉ GUID + ParticipantCode) | nhỏ |
| `results/` | P8-DATA-QUALITY-REPORT.md | 1 file |
| Khác | `docker-compose.yml`, `.env.example` (placeholder), `.dockerignore`, `requirements.txt`, 7 audit MD gốc | nhỏ |

**Finding 4.1 — data/ và results/ chưa được git-ignore (Risk: High)**

- **Evidence:** `.gitignore` hiện chỉ loại `backups/`, `.env*`, build artifacts — **không** loại `data/raw/`, `data/processed/`, `results/`. `git status` liệt kê `?? data/` và `?? results/` → `git add -A` sẽ commit dataset nghiên cứu vào repo.
- **Đánh giá PII:** headers CSV đều là mã hóa (Id/UserId/ParticipantCode, không UserName/Email/FullName); quét email regex trên toàn `data/raw/` = 0 kết quả. Dữ liệu là legacy/synthetic (Nov 25), nhưng chính sách dữ liệu nghiên cứu không nên đưa dataset thô vào git.
- **Đề xuất:** thêm vào `.gitignore`: `data/raw/`, `data/processed/`, `data/synthetic/`, `results/` — giữ tracked `data/ground_truth/*.csv` (template chấm điểm G-03).

**Finding 4.2 — Secrets scan: sạch (Risk: Low — thông tin)**

- `.env` → git-ignored đúng (`.gitignore:2`), chưa từng xuất hiện trong history (đã kiểm `git log --all -- .env` = rỗng).
- `.env.example` → placeholder (`ChangeMe_DevOnly_2026!`, `REPLACE_WITH_...`), `EXPERIMENT_ACTIVE_PHASE=PILOT`.
- `frontend/.env.development` + `frontend/.env.example` → chỉ URL/flag, không secret.
- `backend/.../appsettings.json` → không password/secret/key (chỉ rate-limit config).
- `ai-service/evaluation/database.py` → đọc `PGHOST/PGPASSWORD` từ env, không hardcode.
- `backups/` (chứa dump live 201 KB) → đã được git-ignore.
- `.pytest_cache/` → tự ignore bằng `.gitignore` nội bộ của pytest; không cần xử lý.

**Đề xuất nhóm commit (chờ phê duyệt, chưa thực hiện):**
1. `chore: gitignore + README + env examples + dockerignore` — (.gitignore, README.md, .env.example, .dockerignore)
2. `feat(backend): API + engine + migrations 000-006 + schema.sql` — backend/ (trừ tests)
3. `test(backend): full test suite 176/0/83` — backend/AdaptiveDashboard.Tests/
4. `feat(ai-service): evaluation pipeline + 31 pytest` — ai-service/, scripts/, requirements.txt
5. `feat(frontend): React 19 dashboard` — frontend/ (đã loại node_modules/dist qua .gitignore)
6. `infra: docker-compose (initdb 9 scripts)` — docker-compose.yml
7. `docs: research documentation phases 4.0-4.3` — docs/ + 7 audit MD gốc + data/ground_truth template

---

## 3. RISK SUMMARY

| ID | Finding | Risk |
|---|---|---|
| 3.1 | MatchPercentage reuse clamp 50–99 ≠ generation honest | **High** |
| 4.1 | data/ + results/ chưa git-ignore → dataset có thể bị commit | **High** |
| 1.1 | 5 file test helper thiếu ResearchConsent | Medium |
| 1.2 | Cổng consent chưa có test chủ động (chỉ test legacy SKIP) | Medium |
| 2.1 | Runbook thiếu migration 006 | Medium |
| 2.3 | Runbook thiếu exit criteria Pilot | Low |
| 2.4 | Runbook thiếu quy trình rollback | Low |
| 4.2 | Secrets scan sạch (thông tin) | — |

## 4. RECOMMENDED ACTIONS (theo thứ tự ưu tiên)

1. **Sửa 1 dòng** `RecommendationEngineService.cs:489` → `(int)Math.Round(r.Score * 100.0)` (High, display-only, an toàn cho dữ liệu Pilot).
2. **Bổ sung .gitignore** cho `data/raw/`, `data/processed/`, `data/synthetic/`, `results/` trước khi commit lần đầu (High).
3. **Vá 5 helper test** (B1/B2/B4/B6/B13) + thêm 1 test ACTIVE cho đường consent-skip (Medium).
4. **Cập nhật PILOT-RUNBOOK**: bước A3 cho 006 (+ trạng thái đã áp), ghi chú phase PILOT đã bật 11/12, cross-link exit criteria DEC-05, mục rollback ngắn (Medium/Low).
5. **Cập nhật văn bản QD-3** trong GVHD package (bỏ mô tả clamp 50–99 cũ) trước khi trình GVHD ký.
6. **Commit theo 7 nhóm đề xuất** sau khi xử lý mục 1–2.

## 5. QUYẾT ĐỊNH CẦN CHỦ DỰ ÁN PHÊ DUYỆT

- **D1:** Phê duyệt sửa product code dòng 489 (MatchPercentage reuse) — thay đổi product đầu tiên kể từ audit.
- **D2:** Phê duyệt vá 5 helper test + thêm test consent-gate chủ động.
- **D3:** Phê duyệt cập nhật PILOT-RUNBOOK + văn bản QD-3 (nội dung doc, không sửa thiết kế).
- **D4:** Phê duyệt bổ sung .gitignore (data/results) + ủy quyền thực hiện commit theo 7 nhóm (kèm nội dung message cụ thể sẽ trình trước khi chạy).

---

*Audit kết thúc. Không thực hiện bất kỳ thay đổi nào — chờ phê duyệt của chủ dự án.*
