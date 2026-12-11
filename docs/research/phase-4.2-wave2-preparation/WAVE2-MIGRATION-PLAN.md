# WAVE 2 MIGRATION PLAN (ISOLATED TEST DATABASE ONLY)

**Dự án:** Adaptive Dashboard Research  
**Giai đoạn:** Phase 4.2B – Wave 2 Preparation (**STRICT READ-ONLY PLAN – CHƯA TẠO FILE SQL, CHƯA CHẠY MIGRATION**)  
**Thư mục đích dự kiến (khi được phê duyệt):** `backend/AdaptiveDashboard.Backend/Data/SqlMigrations/`  
**Cơ sở dữ liệu đích DUY NHẤT cho Wave 2:** `adaptive_dashboard_test_isolated` tại `127.0.0.1:5443` (container `adaptive-dashboard-postgres-test`).  
**Cơ sở dữ liệu TUYỆT ĐỐI CẤM CHẠM:** `adaptive_dashboard_db` (live DB).

---

## 1. QUY TẮC AN TOÀN MIGRATION BẮT BUỘC

1. **Additive-Only (Không phá hủy dữ liệu):** Mọi migration Wave 2 chỉ thêm cột (nullable hoặc có `DEFAULT`), mở rộng tập giá trị CHECK constraint (giữ nguyên mọi giá trị cũ như `'D2'`), thêm FK (`ON DELETE SET NULL`) và thêm index. **Tuyệt đối không `DROP TABLE`, `TRUNCATE`, `DELETE`, hay thu hẹp kiểu dữ liệu.**
2. **Thủ công có kiểm soát (No Auto-DDL):** Tiếp tục bảo toàn quy tắc `Unit06` — `AcademicP2Seeder` và app startup **KHÔNG bao giờ chạy DDL**; mọi script SQL thực thi thủ công theo cặp `Up` / `Down` bọc trong 1 transaction nguyên tử `BEGIN; ... COMMIT;`.
3. **Fail-Closed Preconditions:** Mỗi file `Up` phải bắt đầu bằng khối `DO $$ ... RAISE EXCEPTION 'PRECONDITION FAILED: ...' END $$;` kiểm tra bảng tồn tại, chuỗi migration trước đã áp dụng, và 0 bản ghi vi phạm trước khi tạo constraint/unique index.
4. **Backup trước khi chạy:** Trước khi áp dụng bất kỳ script nào trên `adaptive_dashboard_test_isolated`, chụp backup `pg_dump` (file cục bộ trong thư mục scratch/backup riêng) để có thể khôi phục tức thời.
5. **Giữ nguyên cơ chế bảo vệ Phase 4.1 (`P1-10`):** Không thay đổi connection string hoặc né `TestInfrastructureFixtureHelper.ResolveIsolatedTestConnectionStringOrThrow()`.

---

## 2. CHUỖI 3 MIGRATION DỰ KIẾN (THEO ĐÚNG QUY ƯỚC `000` → `004`)

### Hiện trạng đã áp dụng trên `adaptive_dashboard_test_isolated`
- `000_Baseline_P2_P7_Security_Bootstrap.sql` (đã áp dụng)
- `000_Phase1_Phase2_PrerequisiteSchema_Up.sql` (đã áp dụng)
- `001_GroupA_MultiConditionSurveys_Up.sql` (đã áp dụng)

### Danh sách 3 migration mới dự kiến cho Đợt 2

| STT | Tên file dự kiến (`Up` & `Down`) | Batch tương ứng | Bảng tác động | Thay đổi DDL chính | Khả năng chạy lại (Idempotent) |
|---:|---|---|---|---|---|
| 1 | `002_Phase42_ExperimentControl_Up.sql`<br>`002_Phase42_ExperimentControl_Down.sql` | **Batch C** | `ExperimentSessions`<br>`ExperimentResults`<br>`ExperimentSurveyResponses` | Mở rộng `ConditionOrder` (`varchar(50)`), thêm `AlgorithmVersion`, `D2Stage`, `IsProfileFrozen`, `ProfileFrozenAt`, `D2ExplanationOrder`; mở rộng CHECK conditions sang `('D0','D1','D2','D2_OFF','D2_ON')` và `ConditionSequenceIndex` sang `BETWEEN 1 AND 4`. | **CÓ** (`IF NOT EXISTS`, `DROP CONSTRAINT IF EXISTS`) |
| 2 | `003_Phase42_TaskValidation_Up.sql`<br>`003_Phase42_TaskValidation_Down.sql` | **Batch D** | `ExperimentTasks`<br>`ExperimentResults` | Thêm `AnswerValidationType`, `CorrectAnswer`, `AnswerTolerance`, `AnswerOptionsJson`, `ValidationEvaluatorKey` *(+ `ConditionVariantsJson` nếu duyệt M1)* trên `ExperimentTasks`; thêm `SubmittedAnswer`, `ExpectedAnswerSnapshot`, `StartedAt` trên `ExperimentResults`; thêm `CK_ExperimentTasks_AnswerValidationType`. | **CÓ** |
| 3 | `004_Phase42_InteractionSessionLinkage_Up.sql`<br>`004_Phase42_InteractionSessionLinkage_Down.sql` | **Batch E** | `UserInteractions`<br>`Recommendations` | Thêm FK nullable `ExperimentSessionId`, `ExperimentTaskId` trên `UserInteractions`; thêm FK nullable `ExperimentSessionId` trên `Recommendations`; tạo partial unique index `IX_UserInteractions_User_Session_ClientSeq_Unique` (`WHERE "ClientSequence" IS NOT NULL`) và 2 partial non-unique indexes lọc phase/session. | **CÓ** (kèm precondition 0 duplicate) |

---

## 3. ĐẶC TẢ DDL CHI TIẾT VÀ CHIẾN LƯỢC ROLLBACK (`Up` / `Down`)

### 3.1 Migration `002_Phase42_ExperimentControl` (Batch C)
- **Preconditions (`Up`):**
  - Kiểm tra tồn tại 3 bảng `"ExperimentSessions"`, `"ExperimentResults"`, `"ExperimentSurveyResponses"` và index `"IX_ExperimentSurveyResponses_Session_Condition"` (xác nhận `001` đã áp dụng).
- **DDL (`Up`):**
  ```sql
  BEGIN;
  -- 1. ExperimentSessions
  ALTER TABLE "ExperimentSessions" ALTER COLUMN "ConditionOrder" TYPE varchar(50);
  ALTER TABLE "ExperimentSessions" ADD COLUMN IF NOT EXISTS "AlgorithmVersion" varchar(50) NOT NULL DEFAULT 'A3-HYBRID_WEIGHTED';
  ALTER TABLE "ExperimentSessions" ADD COLUMN IF NOT EXISTS "D2Stage" varchar(20) NOT NULL DEFAULT 'LEARNING';
  ALTER TABLE "ExperimentSessions" ADD COLUMN IF NOT EXISTS "IsProfileFrozen" boolean NOT NULL DEFAULT false;
  ALTER TABLE "ExperimentSessions" ADD COLUMN IF NOT EXISTS "ProfileFrozenAt" timestamptz NULL;
  ALTER TABLE "ExperimentSessions" ADD COLUMN IF NOT EXISTS "D2ExplanationOrder" varchar(20) NULL;

  ALTER TABLE "ExperimentSessions" DROP CONSTRAINT IF EXISTS "CK_ExperimentSessions_CurrentCondition";
  ALTER TABLE "ExperimentSessions" ADD CONSTRAINT "CK_ExperimentSessions_CurrentCondition"
      CHECK ("CurrentCondition" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON'));

  ALTER TABLE "ExperimentSessions" DROP CONSTRAINT IF EXISTS "CK_ExperimentSessions_D2Stage";
  ALTER TABLE "ExperimentSessions" ADD CONSTRAINT "CK_ExperimentSessions_D2Stage"
      CHECK ("D2Stage" IN ('LEARNING', 'EVALUATION'));

  ALTER TABLE "ExperimentSessions" DROP CONSTRAINT IF EXISTS "CK_ExperimentSessions_D2ExplanationOrder";
  ALTER TABLE "ExperimentSessions" ADD CONSTRAINT "CK_ExperimentSessions_D2ExplanationOrder"
      CHECK ("D2ExplanationOrder" IS NULL OR "D2ExplanationOrder" IN ('OFF_FIRST', 'ON_FIRST'));

  -- 2. ExperimentResults
  ALTER TABLE "ExperimentResults" DROP CONSTRAINT IF EXISTS "CK_ExperimentResults_Condition";
  ALTER TABLE "ExperimentResults" ADD CONSTRAINT "CK_ExperimentResults_Condition"
      CHECK ("DashboardCondition" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON'));

  ALTER TABLE "ExperimentResults" DROP CONSTRAINT IF EXISTS "CK_ExperimentResults_SeqIndex";
  ALTER TABLE "ExperimentResults" ADD CONSTRAINT "CK_ExperimentResults_SeqIndex"
      CHECK ("ConditionSequenceIndex" BETWEEN 1 AND 4);

  -- 3. ExperimentSurveyResponses
  ALTER TABLE "ExperimentSurveyResponses" DROP CONSTRAINT IF EXISTS "CK_ExperimentSurveyResponses_EvaluatedCondition";
  ALTER TABLE "ExperimentSurveyResponses" ADD CONSTRAINT "CK_ExperimentSurveyResponses_EvaluatedCondition"
      CHECK ("EvaluatedCondition" IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON'));
  COMMIT;
  ```
- **Rollback Strategy (`002_Down.sql`):**
  - **Data-protection guard:** Từ chối rollback (`RAISE EXCEPTION 'ABORT ROLLBACK: ...'`) nếu tồn tại bất kỳ dòng nào có `D2_OFF`, `D2_ON`, `ConditionSequenceIndex = 4`, `IsProfileFrozen = true`, hoặc `length("ConditionOrder") > 30`.
  - Nếu sạch dữ liệu mới → khôi phục nguyên CHECK constraints cũ (`IN ('D0','D1','D2')`, `BETWEEN 1 AND 3`), xóa 5 cột mới và trả `ConditionOrder` về `varchar(30)`.

### 3.2 Migration `003_Phase42_TaskValidation` (Batch D)
- **Preconditions (`Up`):**
  - Kiểm tra tồn tại `"ExperimentTasks"` và `"ExperimentResults"`.
- **DDL (`Up`):**
  ```sql
  BEGIN;
  ALTER TABLE "ExperimentTasks" ADD COLUMN IF NOT EXISTS "AnswerValidationType" varchar(30) NOT NULL DEFAULT 'NONE';
  ALTER TABLE "ExperimentTasks" ADD COLUMN IF NOT EXISTS "CorrectAnswer" varchar(255) NULL;
  ALTER TABLE "ExperimentTasks" ADD COLUMN IF NOT EXISTS "AnswerTolerance" double precision NULL;
  ALTER TABLE "ExperimentTasks" ADD COLUMN IF NOT EXISTS "AnswerOptionsJson" jsonb NULL;
  ALTER TABLE "ExperimentTasks" ADD COLUMN IF NOT EXISTS "ValidationEvaluatorKey" varchar(80) NULL;
  -- (Tùy chọn nếu phê duyệt Phương án M1 chống ghi nhớ:)
  -- ALTER TABLE "ExperimentTasks" ADD COLUMN IF NOT EXISTS "ConditionVariantsJson" jsonb NULL;

  ALTER TABLE "ExperimentTasks" DROP CONSTRAINT IF EXISTS "CK_ExperimentTasks_AnswerValidationType";
  ALTER TABLE "ExperimentTasks" ADD CONSTRAINT "CK_ExperimentTasks_AnswerValidationType"
      CHECK ("AnswerValidationType" IN ('NONE', 'MULTIPLE_CHOICE', 'NUMERIC_EXACT', 'NUMERIC_TOLERANCE', 'TEXT_NORMALIZED'));

  ALTER TABLE "ExperimentResults" ADD COLUMN IF NOT EXISTS "SubmittedAnswer" varchar(500) NULL;
  ALTER TABLE "ExperimentResults" ADD COLUMN IF NOT EXISTS "ExpectedAnswerSnapshot" varchar(255) NULL;
  ALTER TABLE "ExperimentResults" ADD COLUMN IF NOT EXISTS "StartedAt" timestamptz NULL;
  COMMIT;
  ```
- **Rollback Strategy (`003_Down.sql`):**
  - **Data-protection guard:** Từ chối rollback nếu có bản ghi `ExperimentResults` đã lưu `SubmittedAnswer IS NOT NULL` hoặc `ExpectedAnswerSnapshot IS NOT NULL`.
  - Nếu sạch → drop CHECK constraint và drop các cột additive theo thứ tự ngược lại.

### 3.3 Migration `004_Phase42_InteractionSessionLinkage` (Batch E)
- **Preconditions (`Up`):**
  - Kiểm tra tồn tại 4 bảng `"UserInteractions"`, `"Recommendations"`, `"ExperimentSessions"`, `"ExperimentTasks"`.
  - **Kiểm tra trùng lặp `ClientSequence`:**
    ```sql
    DO $$
    DECLARE dup_groups integer;
    BEGIN
      SELECT COUNT(*) INTO dup_groups
      FROM (
        SELECT "UserId", "SessionId", "ClientSequence"
        FROM "UserInteractions"
        WHERE "ClientSequence" IS NOT NULL
        GROUP BY "UserId", "SessionId", "ClientSequence"
        HAVING COUNT(*) > 1
      ) t;
      IF dup_groups > 0 THEN
        RAISE EXCEPTION 'PRECONDITION FAILED: Found % duplicate (UserId, SessionId, ClientSequence) groups in UserInteractions.', dup_groups;
      END IF;
    END $$;
    ```
- **DDL (`Up`):**
  ```sql
  BEGIN;
  ALTER TABLE "UserInteractions" ADD COLUMN IF NOT EXISTS "ExperimentSessionId" uuid NULL;
  ALTER TABLE "UserInteractions" ADD COLUMN IF NOT EXISTS "ExperimentTaskId" uuid NULL;
  ALTER TABLE "Recommendations" ADD COLUMN IF NOT EXISTS "ExperimentSessionId" uuid NULL;

  ALTER TABLE "UserInteractions" DROP CONSTRAINT IF EXISTS "FK_UserInteractions_ExperimentSessions_ExperimentSessionId";
  ALTER TABLE "UserInteractions" ADD CONSTRAINT "FK_UserInteractions_ExperimentSessions_ExperimentSessionId"
      FOREIGN KEY ("ExperimentSessionId") REFERENCES "ExperimentSessions" ("Id") ON DELETE SET NULL;

  ALTER TABLE "UserInteractions" DROP CONSTRAINT IF EXISTS "FK_UserInteractions_ExperimentTasks_ExperimentTaskId";
  ALTER TABLE "UserInteractions" ADD CONSTRAINT "FK_UserInteractions_ExperimentTasks_ExperimentTaskId"
      FOREIGN KEY ("ExperimentTaskId") REFERENCES "ExperimentTasks" ("Id") ON DELETE SET NULL;

  ALTER TABLE "Recommendations" DROP CONSTRAINT IF EXISTS "FK_Recommendations_ExperimentSessions_ExperimentSessionId";
  ALTER TABLE "Recommendations" ADD CONSTRAINT "FK_Recommendations_ExperimentSessions_ExperimentSessionId"
      FOREIGN KEY ("ExperimentSessionId") REFERENCES "ExperimentSessions" ("Id") ON DELETE SET NULL;

  CREATE UNIQUE INDEX IF NOT EXISTS "IX_UserInteractions_User_Session_ClientSeq_Unique"
      ON "UserInteractions" ("UserId", "SessionId", "ClientSequence")
      WHERE "ClientSequence" IS NOT NULL;

  CREATE INDEX IF NOT EXISTS "IX_UserInteractions_ExperimentSession_Task"
      ON "UserInteractions" ("ExperimentSessionId", "ExperimentTaskId", "OccurredAt")
      WHERE "ExperimentSessionId" IS NOT NULL;

  CREATE INDEX IF NOT EXISTS "IX_Recommendations_ExperimentSessionId"
      ON "Recommendations" ("ExperimentSessionId")
      WHERE "ExperimentSessionId" IS NOT NULL;
  COMMIT;
  ```
- **Rollback Strategy (`004_Down.sql`):**
  - **Data-protection guard:** Từ chối rollback nếu có bản ghi `UserInteractions` hoặc `Recommendations` đã gắn `ExperimentSessionId IS NOT NULL` hoặc `ExperimentTaskId IS NOT NULL`.
  - Nếu sạch → drop 3 index, drop 3 FK, drop 3 cột theo thứ tự ngược lại.

---

## 4. ĐÁNH GIÁ BACKWARD COMPATIBILITY & QUY TRÌNH THỰC THI KHI ĐƯỢC DUYỆT

| Khía cạnh | Đánh giá tương thích ngược |
|---|---|
| Dữ liệu `ExperimentSessions` / `ExperimentResults` / `ExperimentSurveyResponses` cũ | **100% tương thích** — giá trị `'D2'` và `ConditionSequenceIndex 1..3` vẫn hợp lệ; cột mới đều có `DEFAULT` an toàn hoặc `NULL`. |
| Dữ liệu `UserInteractions` & `Recommendations` cũ | **100% tương thích** — tương tác ngoài phiên thực nghiệm tiếp tục lưu với `ExperimentSessionId = NULL`, `ExperimentTaskId = NULL`. |
| Đồng bộ `ApplicationDbContextModelSnapshot.cs` | Cập nhật `ApplicationDbContext.cs` tương ứng 1:1 với 3 SQL migrations để EF Core LINQ sinh đúng SQL và `Phase2GroupATests.Unit05` (kiểm tra model metadata) tiếp tục PASS 100%. |
| Live DB `adaptive_dashboard_db` | **KHÔNG áp dụng trong Wave 2.** Chỉ sau khi Wave 2 + Batch G E2E đạt 100% PASS và có lệnh phê duyệt riêng từ người dùng (kèm `pg_dump` live DB + kế hoạch Pilot), chuỗi `000→004` mới được lên lịch triển khai. |

### Quy trình thực thi an toàn trên `adaptive_dashboard_test_isolated` (chỉ khi user phê duyệt Batch C/D/E)
1. Xác minh `SELECT current_database(), inet_server_port();` trả đúng `adaptive_dashboard_test_isolated` / `5443`.
2. Backup test DB bằng `pg_dump` trước mỗi migration (`002`, `003`, `004`).
3. Áp dụng tuần tự từng migration đúng lúc triển khai Batch tương ứng (`002` cùng Batch C → test PASS → `003` cùng Batch D → test PASS → `004` cùng Batch E → test PASS).
4. Kiểm chứng idempotency bằng cách chạy lại `Up` lần 2 (0 lỗi) và kiểm tra schema qua `\d+` / `information_schema`.
