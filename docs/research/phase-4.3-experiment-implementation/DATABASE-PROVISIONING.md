# DATABASE PROVISIONING — QUY TRÌNH CHUẨN (Phase 4.3B.1, PA-D)

**Dự án:** Adaptive Dashboard Research  
**Ngày:** 2026-12-09 (UTC+7)  
**Cơ sở:** `PHASE-4.3A1-MIGRATION-AND-TEST-CONSISTENCY-AUDIT.md` (17 nhóm object drift EF ↔ raw SQL) + đặc tả PA-D của `PHASE-4.3B-IMPLEMENTATION-PLAN.md`.  
**Nguyên tắc:** Raw SQL migrations `Data/SqlMigrations/000..004` là **nguồn chân lý** của schema. EF Core chỉ đóng vai trò initial schema + snapshot đã đồng bộ (no-op marker migration). **Tài liệu này không chứa bất kỳ secret/connection string thật nào** — mọi giá trị dùng biến môi trường `ADAPTIVE_DASHBOARD_DB_CONNECTION` do người vận hành tự cung cấp.

---

## 0. Cảnh báo bắt buộc (đọc trước khi làm)

| # | Cảnh báo | Lý do |
| :--- | :--- | :--- |
| W-1 | **KHÔNG** dùng `Migrate()` / `--migrate-and-seed` để dựng schema mới. | Migration EF duy nhất áp dụng DDL là initial (26 bảng); 17 nhóm object còn lại chỉ có trong raw SQL. DB dựng bằng `Migrate()` sẽ **thiếu cột** (`AccountStatus`, linkage 004, TaskValidation 003...) → login bị chặn, runtime vỡ 500. |
| W-2 | `--migrate-and-seed` **chỉ** được chạy sau khi đã áp đủ raw SQL 000..004. | Seeder khởi động đụng cột `AspNetUsers.AccountStatus`/`IsDemoAccount` (000_Baseline) — DB chưa có cột này sẽ throw. |
| W-3 | Chạy `pg_dump` backup **trước** khi áp bất kỳ migration nào lên database có dữ liệu. | Mẫu ROT-01 của dự án. |
| W-4 | Raw SQL **không bao giờ** tự chạy khi ứng dụng khởi động. | Phải chạy thủ công theo đúng thứ tự dưới đây, từng script một, có kiểm tra kết quả. |
| W-5 | Migration no-op marker `Phase43B1_SnapshotSync` **không áp dụng** lên database. | File này chỉ để khóa snapshot EF; `__EFMigrationsHistory` phải giữ **đúng 1 dòng** (initial). |
| W-6 | Mọi lệnh `psql` dưới đây phải có `-v ON_ERROR_STOP=1`. | Dừng ngay khi script đầu tiên lỗi, tránh trạng thái nửa vời. |

---

## 1. Sáu bước provisioning chuẩn

Biến môi trường dùng chung cho mọi bước:

```bash
# Do người vận hành thiết lập — KHÔNG ghi giá trị thật vào tài liệu/repo.
export ADAPTIVE_DASHBOARD_DB_CONNECTION="<chuỗi kết nối PostgreSQL của database đích>"
export ADAPTIVE_JWT_KEY="<khóa JWT ≥ 32 bytes, không trùng khóa cũ đã lộ>"
```

### Bước 1 — Tạo database rỗng

```bash
psql "${ADAPTIVE_DASHBOARD_DB_CONNECTION}" -c "SELECT 1;"   # kiểm tra kết nối trước
# Tạo database mới (kết nối tới server bằng chuỗi kết nối hành chính, thay <db_name>):
createdb -h <host> -p <port> -U <admin_user> <db_name>
```

### Bước 2 — Áp EF Core InitialMigration (đúng 1 dòng history)

```bash
cd backend/AdaptiveDashboard.Backend
dotnet ef database update 20261123144734_InitialAdaptiveDashboardSchema
```

- Kết quả: 26 bảng nền + `__EFMigrationsHistory` có **đúng 1 dòng** `20261123144734_InitialAdaptiveDashboardSchema`.
- **Không** chạy `dotnet ef database update` không target (sẽ kéo theo cả migration no-op marker — không gây DDL nhưng làm history lệch chuẩn 1 dòng mà preflight kiểm tra).

### Bước 3 — Raw SQL 000_Prerequisite + 000_Baseline

```bash
psql "${ADAPTIVE_DASHBOARD_DB_CONNECTION}" -v ON_ERROR_STOP=1 \
  -f Data/SqlMigrations/000_Phase1_Phase2_PrerequisiteSchema_Up.sql

psql "${ADAPTIVE_DASHBOARD_DB_CONNECTION}" -v ON_ERROR_STOP=1 \
  -f Data/SqlMigrations/000_Baseline_P2_P7_Security_Bootstrap.sql
```

### Bước 4 — Raw SQL 001 → 004 (theo đúng thứ tự, precondition fail-closed nội bộ)

```bash
for f in 001_GroupA_MultiConditionSurveys_Up \
         002_Phase42_ExperimentControl_Up \
         003_Phase42_TaskValidation_Up \
         004_Phase42_InteractionSessionLinkage_Up; do
  psql "${ADAPTIVE_DASHBOARD_DB_CONNECTION}" -v ON_ERROR_STOP=1 \
    -f "Data/SqlMigrations/${f}.sql" || { echo "FAILED: ${f}"; exit 1; }
done
```

- 001 phải chạy trước 002 (002 có precondition kiểm tra index của 001); 004 chạy cuối.

### Bước 5 — Preflight fail-closed (Phase 4.3B.1, PA-B)

```bash
psql "${ADAPTIVE_DASHBOARD_DB_CONNECTION}" -v ON_ERROR_STOP=1 \
  -f Data/SqlMigrations/000_Preflight_InspectSchemaAndData.sql
```

- Script **chỉ SELECT + RAISE EXCEPTION** (100% read-only, chạy lại được nhiều lần).
- Xác minh: toàn bộ object 000_Prerequisite/000_Baseline/001/002/003/004 (cột, check constraint, partial index, FK ON DELETE SET NULL), không có dữ liệu ngoài domain (CurrentCondition / SeqIndex / Phase / D2Stage / AnswerValidationType...), `__EFMigrationsHistory` đúng 1 dòng initial.
- Bất kỳ thông báo `PREFLIGHT ... FAILED` nào ⇒ **dừng, không khởi động ứng dụng**, xử lý thủ công.

### Bước 6 — Khởi động backend + health check

```bash
cd backend/AdaptiveDashboard.Backend
# Khởi động bình thường (KHÔNG kèm --migrate-and-seed):
dotnet run
# Hoặc trong Docker Compose theo cấu hình sẵn có.
```

```bash
# Health check (endpoint không yêu cầu HTTPS):
curl -s http://localhost:<port>/api/health
# Kỳ vọng: {"status":"healthy", ...}
```

- Lần khởi động đầu tiên, seeder `EnsureSchemaAndSeedAsync` tự seed dữ liệu nền (roles, admin bootstrap, academic demo, 12 ExperimentTasks...) — đây là DML seed, **không phải** DDL migration.

---

## 2. Ma trận trách nhiệm schema

| Tầng | Phạm vi | Ai chạy | Khi nào |
| :--- | :--- | :--- | :--- |
| EF initial migration | 26 bảng nền + Identity | `dotnet ef database update <initial>` | Bước 2 — mỗi DB mới đúng 1 lần |
| Raw SQL `000..004` | 17 nhóm object còn lại (nguồn chân lý) | `psql ... -v ON_ERROR_STOP=1` | Bước 3-4 — thủ công, sau backup |
| No-op marker `Phase43B1_SnapshotSync` | Khóa snapshot EF (0 DDL) | **Không ai** — không áp dụng | — |
| Preflight | Verify fail-closed | `psql ... -v ON_ERROR_STOP=1` | Bước 5 — trước mỗi lần khởi động môi trường mới |
| Seeder (startup) | DML seed idempotent | Ứng dụng tự chạy | Bước 6 — mọi lần khởi động |

## 3. Chú giải kỹ thuật ngắn

- **`--migrate-and-seed`**: chỉ hợp lệ trên DB đã provision đủ 000..004 (W-2). Sau PA-C, lỗi `MigrateAsync` sẽ **log Critical và ném exception** (không còn nuốt im lặng).
- **Down-scripts**: `000_Phase1_Phase2_PrerequisiteSchema_Down.sql`, `001_..._Down.sql`, `002_..._Down.sql`, `003_..._Down.sql`, `004_..._Down.sql` — dùng khi cần rollback thủ công, không có cơ chế tự động.
- **Isolated test DB**: môi trường thử nghiệm chuẩn của dự án cũng phải provision theo đúng 6 bước này trước khi chạy integration test.
