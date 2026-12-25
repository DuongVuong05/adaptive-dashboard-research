-- =============================================================================
-- PRE-FLIGHT INSPECTION + FAIL-CLOSED VERIFICATION SCRIPT
-- Phase 4.3B.1 (PA-B): Two roles —
--   1) Informational inspection (sections 1-7, unchanged from Phase 2):
--      report schema/data state with plain SELECTs.
--   2) Fail-closed verification (sections 8-15, NEW in Phase 4.3B.1):
--      verify the objects introduced by raw SQL migrations 000_Prerequisite,
--      000_Baseline, 001, 002, 003, 004 (columns, check constraints, partial
--      indexes, FKs), verify data stays inside the expected domain, and verify
--      __EFMigrationsHistory contains exactly the EF initial migration row.
--      Violations raise an exception (RAISE EXCEPTION) with a clear message —
--      the script NEVER fixes anything.
-- Safety:  100% READ-ONLY (SELECT + RAISE EXCEPTION only).
--          No ALTER / CREATE / UPDATE / DELETE / INSERT anywhere.
--          Safe to re-run any number of times on any environment.
-- When:    Run AFTER provisioning (EF initial + raw SQL 000..004) per
--          docs/research/phase-4.3-experiment-implementation/DATABASE-PROVISIONING.md.
--          psql invocation: psql "<connection>" -v ON_ERROR_STOP=1 -f 000_Preflight_InspectSchemaAndData.sql
-- =============================================================================

-- =============================================================================
-- PART 1 — INFORMATIONAL INSPECTION (read-only reports)
-- =============================================================================

-- 1. Check current columns on ExperimentSessions (verify ExperimentPhase & ShowExplanations)
SELECT column_name, data_type, is_nullable, column_default
FROM information_schema.columns
WHERE table_schema = 'public'
  AND table_name = 'ExperimentSessions'
  AND column_name IN ('ExperimentPhase', 'ShowExplanations', 'NasaTlxScore', 'TrustScore')
ORDER BY column_name;

-- 2. Check current Check Constraints on Recommendations, ExperimentSessions, ExperimentSurveyResponses
SELECT conrelid::regclass AS table_name, conname AS constraint_name, pg_get_constraintdef(oid) AS definition
FROM pg_constraint
WHERE contype = 'c'
  AND conrelid::regclass::text IN ('"Recommendations"', '"ExperimentSessions"', '"ExperimentSurveyResponses"')
ORDER BY table_name, constraint_name;

-- 3. Check current Indexes on ExperimentSurveyResponses
SELECT indexname, indexdef
FROM pg_indexes
WHERE schemaname = 'public'
  AND tablename = 'ExperimentSurveyResponses'
ORDER BY indexname;

-- 4. Precondition Check A: Invalid EvaluatedCondition values (MUST return 0 rows)
SELECT "Id", "ExperimentSessionId", "ParticipantCode", "EvaluatedCondition"
FROM "ExperimentSurveyResponses"
WHERE "EvaluatedCondition" IS NULL
   OR "EvaluatedCondition" NOT IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON');

-- 5. Precondition Check B: Duplicate (ExperimentSessionId, EvaluatedCondition) pairs (MUST return 0 rows)
SELECT "ExperimentSessionId", "EvaluatedCondition", COUNT(*) AS duplicate_count
FROM "ExperimentSurveyResponses"
GROUP BY "ExperimentSessionId", "EvaluatedCondition"
HAVING COUNT(*) > 1;

-- 6. Check existing Recommendations.ModelName distinct values (ensure legacy compatibility)
SELECT "ModelName", COUNT(*) AS row_count
FROM "Recommendations"
GROUP BY "ModelName"
ORDER BY "ModelName";

-- 7. Check existing ExperimentSurveyResponses count per session & condition
SELECT "EvaluatedCondition", COUNT(*) AS row_count, COUNT(DISTINCT "ExperimentSessionId") AS distinct_sessions
FROM "ExperimentSurveyResponses"
GROUP BY "EvaluatedCondition"
ORDER BY "EvaluatedCondition";

-- =============================================================================
-- PART 2 — FAIL-CLOSED VERIFICATION (Phase 4.3B.1, PA-B)
-- Each block SELECTs only and RAISEs EXCEPTION on the first violated invariant.
-- =============================================================================

-- 8. 000_Phase1_Phase2_PrerequisiteSchema: ExperimentSessions columns +
--    expanded CK_Recommendations_ModelName (7 model names).
DO $$
DECLARE
    v_missing text[];
    v_def text;
BEGIN
    -- 8a. ExperimentSessions must carry ExperimentPhase + ShowExplanations.
    SELECT array_agg(c.expected ORDER BY c.expected)
      INTO v_missing
      FROM (VALUES ('ExperimentPhase'), ('ShowExplanations')) AS c(expected)
     WHERE c.expected NOT IN (
             SELECT column_name
               FROM information_schema.columns
              WHERE table_schema = 'public' AND table_name = 'ExperimentSessions');

    IF v_missing IS NOT NULL AND array_length(v_missing, 1) > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 8a FAILED: "ExperimentSessions" missing column(s): %. Run 000_Phase1_Phase2_PrerequisiteSchema_Up.sql first.',
            array_to_string(v_missing, ', ');
    END IF;

    -- 8b. CK_Recommendations_ModelName must exist and allow all 7 model names.
    SELECT pg_get_constraintdef(oid) INTO v_def
      FROM pg_constraint
     WHERE conname = 'CK_Recommendations_ModelName'
       AND conrelid = 'public."Recommendations"'::regclass;

    IF v_def IS NULL THEN
        RAISE EXCEPTION 'PREFLIGHT 8b FAILED: check constraint "CK_Recommendations_ModelName" missing on "Recommendations".';
    END IF;
    IF position('PopularityBased' in v_def) = 0
       OR position('RoleBased' in v_def) = 0
       OR position('HybridWeightedRanking' in v_def) = 0
       OR position('RecencyAwareRanking' in v_def) = 0
       OR position('GRU4Rec' in v_def) = 0
       OR position('SASRec' in v_def) = 0
       OR position('RoleAwareSASRec' in v_def) = 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 8b FAILED: "CK_Recommendations_ModelName" does not include the expanded 7-name domain. Current: %', v_def;
    END IF;

    -- 8c. CK_ExperimentSessions_ExperimentPhase must exist and allow PILOT/MAIN.
    SELECT pg_get_constraintdef(oid) INTO v_def
      FROM pg_constraint
     WHERE conname = 'CK_ExperimentSessions_ExperimentPhase'
       AND conrelid = 'public."ExperimentSessions"'::regclass;

    IF v_def IS NULL OR position('PILOT' in v_def) = 0 OR position('MAIN' in v_def) = 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 8c FAILED: "CK_ExperimentSessions_ExperimentPhase" missing or malformed. Current: %', v_def;
    END IF;
END $$;

-- 9. 000_Baseline_P2_P7_Security_Bootstrap: business/security tables, AspNetUsers
--    columns, RecommendationFeedbacks extension, ExperimentSessions scores, Students.
DO $$
DECLARE
    v_missing_tables text[];
    v_missing text[];
    v_def text;
BEGIN
    -- 9a. Tables created by 000_Baseline must exist.
    SELECT array_agg(t.expected ORDER BY t.expected)
      INTO v_missing_tables
      FROM (VALUES
              ('TeachingSchedules'), ('Notifications'), ('LoginOtpChallenges'),
              ('AccountInvitations'), ('PasswordResetTokens'), ('ExperimentSurveyResponses')
           ) AS t(expected)
     WHERE to_regclass('public."' || t.expected || '"') IS NULL;

    IF v_missing_tables IS NOT NULL AND array_length(v_missing_tables, 1) > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 9a FAILED: missing table(s): %. Run 000_Baseline_P2_P7_Security_Bootstrap.sql first.',
            array_to_string(v_missing_tables, ', ');
    END IF;

    -- 9b. AspNetUsers account-security columns.
    SELECT array_agg(c.expected ORDER BY c.expected)
      INTO v_missing
      FROM (VALUES ('AccountStatus'), ('IsDemoAccount'), ('InvitedAt'), ('ActivatedAt')) AS c(expected)
     WHERE c.expected NOT IN (
             SELECT column_name
               FROM information_schema.columns
              WHERE table_schema = 'public' AND table_name = 'AspNetUsers');

    IF v_missing IS NOT NULL AND array_length(v_missing, 1) > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 9b FAILED: "AspNetUsers" missing column(s): %', array_to_string(v_missing, ', ');
    END IF;

    -- 9c. RecommendationFeedbacks extended columns.
    SELECT array_agg(c.expected ORDER BY c.expected)
      INTO v_missing
      FROM (VALUES ('SessionId'), ('UsefulnessScore'), ('TrustScore'), ('Comment'), ('EvaluatedAt')) AS c(expected)
     WHERE c.expected NOT IN (
             SELECT column_name
               FROM information_schema.columns
              WHERE table_schema = 'public' AND table_name = 'RecommendationFeedbacks');

    IF v_missing IS NOT NULL AND array_length(v_missing, 1) > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 9c FAILED: "RecommendationFeedbacks" missing column(s): %', array_to_string(v_missing, ', ');
    END IF;

    -- 9d. RecommendationFeedbacks check constraints (FeedbackAction 5 values incl. EVALUATED, score ranges).
    SELECT pg_get_constraintdef(oid) INTO v_def
      FROM pg_constraint
     WHERE conname = 'CK_RecommendationFeedbacks_FeedbackAction'
       AND conrelid = 'public."RecommendationFeedbacks"'::regclass;
    IF v_def IS NULL OR position('EVALUATED' in v_def) = 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 9d FAILED: "CK_RecommendationFeedbacks_FeedbackAction" missing or does not include EVALUATED. Current: %', v_def;
    END IF;

    SELECT pg_get_constraintdef(oid) INTO v_def
      FROM pg_constraint
     WHERE conname = 'CK_RecommendationFeedbacks_UsefulnessScore'
       AND conrelid = 'public."RecommendationFeedbacks"'::regclass;
    IF v_def IS NULL THEN
        RAISE EXCEPTION 'PREFLIGHT 9d FAILED: "CK_RecommendationFeedbacks_UsefulnessScore" missing.';
    END IF;

    SELECT pg_get_constraintdef(oid) INTO v_def
      FROM pg_constraint
     WHERE conname = 'CK_RecommendationFeedbacks_TrustScore'
       AND conrelid = 'public."RecommendationFeedbacks"'::regclass;
    IF v_def IS NULL THEN
        RAISE EXCEPTION 'PREFLIGHT 9d FAILED: "CK_RecommendationFeedbacks_TrustScore" missing.';
    END IF;

    -- 9e. RecommendationFeedbacks index on SessionId.
    IF NOT EXISTS (SELECT 1 FROM pg_indexes
                    WHERE schemaname = 'public' AND tablename = 'RecommendationFeedbacks'
                      AND indexname = 'IX_RecommendationFeedbacks_SessionId') THEN
        RAISE EXCEPTION 'PREFLIGHT 9e FAILED: index "IX_RecommendationFeedbacks_SessionId" missing.';
    END IF;

    -- 9f. ExperimentSessions NasaTlxScore / TrustScore (000_Baseline).
    SELECT array_agg(c.expected ORDER BY c.expected)
      INTO v_missing
      FROM (VALUES ('NasaTlxScore'), ('TrustScore')) AS c(expected)
     WHERE c.expected NOT IN (
             SELECT column_name
               FROM information_schema.columns
              WHERE table_schema = 'public' AND table_name = 'ExperimentSessions');

    IF v_missing IS NOT NULL AND array_length(v_missing, 1) > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 9f FAILED: "ExperimentSessions" missing score column(s): %', array_to_string(v_missing, ', ');
    END IF;

    -- 9g. Students DateOfBirth / Gender (000_Baseline).
    SELECT array_agg(c.expected ORDER BY c.expected)
      INTO v_missing
      FROM (VALUES ('DateOfBirth'), ('Gender')) AS c(expected)
     WHERE c.expected NOT IN (
             SELECT column_name
               FROM information_schema.columns
              WHERE table_schema = 'public' AND table_name = 'Students');

    IF v_missing IS NOT NULL AND array_length(v_missing, 1) > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 9g FAILED: "Students" missing column(s): %', array_to_string(v_missing, ', ');
    END IF;
END $$;

-- 10. 001_GroupA_MultiConditionSurveys: composite unique index present;
--     legacy 1-to-1 unique index on ExperimentSessionId alone must be gone.
DO $$
DECLARE
    v_def text;
BEGIN
    SELECT indexdef INTO v_def
      FROM pg_indexes
     WHERE schemaname = 'public' AND tablename = 'ExperimentSurveyResponses'
       AND indexname = 'IX_ExperimentSurveyResponses_Session_Condition';

    IF v_def IS NULL THEN
        RAISE EXCEPTION 'PREFLIGHT 10 FAILED: unique index "IX_ExperimentSurveyResponses_Session_Condition" missing. Run 001_GroupA_MultiConditionSurveys_Up.sql first.';
    END IF;
    IF position('ExperimentSessionId' in v_def) = 0 OR position('EvaluatedCondition' in v_def) = 0 OR position('UNIQUE' in v_def) = 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 10 FAILED: "IX_ExperimentSurveyResponses_Session_Condition" malformed. Current: %', v_def;
    END IF;

    IF EXISTS (SELECT 1 FROM pg_indexes
                WHERE schemaname = 'public' AND tablename = 'ExperimentSurveyResponses'
                  AND indexname = 'IX_ExperimentSurveyResponses_ExperimentSessionId') THEN
        RAISE EXCEPTION 'PREFLIGHT 10 FAILED: legacy 1-to-1 index "IX_ExperimentSurveyResponses_ExperimentSessionId" still exists — migration 001 did not complete.';
    END IF;
END $$;

-- 11. 002_Phase42_ExperimentControl: controlled-protocol columns, ConditionOrder
--     widened to varchar(50), 5-value domain checks, SeqIndex 1..4.
DO $$
DECLARE
    v_missing text[];
    v_def text;
    v_len integer;
BEGIN
    -- 11a. ExperimentSessions controlled-protocol columns.
    SELECT array_agg(c.expected ORDER BY c.expected)
      INTO v_missing
      FROM (VALUES ('AlgorithmVersion'), ('D2Stage'), ('IsProfileFrozen'),
                   ('ProfileFrozenAt'), ('D2ExplanationOrder')) AS c(expected)
     WHERE c.expected NOT IN (
             SELECT column_name
               FROM information_schema.columns
              WHERE table_schema = 'public' AND table_name = 'ExperimentSessions');

    IF v_missing IS NOT NULL AND array_length(v_missing, 1) > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 11a FAILED: "ExperimentSessions" missing column(s): %. Run 002_Phase42_ExperimentControl_Up.sql first.',
            array_to_string(v_missing, ', ');
    END IF;

    -- 11b. ConditionOrder widened to varchar(50).
    SELECT character_maximum_length INTO v_len
      FROM information_schema.columns
     WHERE table_schema = 'public' AND table_name = 'ExperimentSessions'
       AND column_name = 'ConditionOrder';

    IF v_len IS NULL OR v_len < 50 THEN
        RAISE EXCEPTION 'PREFLIGHT 11b FAILED: "ExperimentSessions"."ConditionOrder" must be varchar(50) (current max length: %).', v_len;
    END IF;

    -- 11c. CK_ExperimentSessions_CurrentCondition must include D2_OFF / D2_ON.
    SELECT pg_get_constraintdef(oid) INTO v_def
      FROM pg_constraint
     WHERE conname = 'CK_ExperimentSessions_CurrentCondition'
       AND conrelid = 'public."ExperimentSessions"'::regclass;
    IF v_def IS NULL OR position('D2_OFF' in v_def) = 0 OR position('D2_ON' in v_def) = 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 11c FAILED: "CK_ExperimentSessions_CurrentCondition" missing or not expanded to 5 values. Current: %', v_def;
    END IF;

    -- 11d. CK_ExperimentSessions_D2Stage (LEARNING/EVALUATION).
    SELECT pg_get_constraintdef(oid) INTO v_def
      FROM pg_constraint
     WHERE conname = 'CK_ExperimentSessions_D2Stage'
       AND conrelid = 'public."ExperimentSessions"'::regclass;
    IF v_def IS NULL OR position('LEARNING' in v_def) = 0 OR position('EVALUATION' in v_def) = 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 11d FAILED: "CK_ExperimentSessions_D2Stage" missing or malformed. Current: %', v_def;
    END IF;

    -- 11e. CK_ExperimentSessions_D2ExplanationOrder (OFF_FIRST/ON_FIRST, nullable).
    SELECT pg_get_constraintdef(oid) INTO v_def
      FROM pg_constraint
     WHERE conname = 'CK_ExperimentSessions_D2ExplanationOrder'
       AND conrelid = 'public."ExperimentSessions"'::regclass;
    IF v_def IS NULL OR position('OFF_FIRST' in v_def) = 0 OR position('ON_FIRST' in v_def) = 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 11e FAILED: "CK_ExperimentSessions_D2ExplanationOrder" missing or malformed. Current: %', v_def;
    END IF;

    -- 11f. CK_ExperimentResults_Condition 5 values + CK_ExperimentResults_SeqIndex 1..4.
    SELECT pg_get_constraintdef(oid) INTO v_def
      FROM pg_constraint
     WHERE conname = 'CK_ExperimentResults_Condition'
       AND conrelid = 'public."ExperimentResults"'::regclass;
    IF v_def IS NULL OR position('D2_OFF' in v_def) = 0 OR position('D2_ON' in v_def) = 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 11f FAILED: "CK_ExperimentResults_Condition" missing or not expanded to 5 values. Current: %', v_def;
    END IF;

    -- PostgreSQL deparses "BETWEEN 1 AND 4" as "(("ConditionSequenceIndex" >= 1) AND ("ConditionSequenceIndex" <= 4))".
    SELECT pg_get_constraintdef(oid) INTO v_def
      FROM pg_constraint
     WHERE conname = 'CK_ExperimentResults_SeqIndex'
       AND conrelid = 'public."ExperimentResults"'::regclass;
    IF v_def IS NULL
       OR (v_def !~ 'BETWEEN[[:space:]]+1[[:space:]]+AND[[:space:]]+4([^0-9]|$)'
           AND NOT (v_def ~ '>=[[:space:]]*1([^0-9]|$)'
                    AND v_def ~ '<=[[:space:]]*4([^0-9]|$)')) THEN
        RAISE EXCEPTION 'PREFLIGHT 11f FAILED: "CK_ExperimentResults_SeqIndex" missing or not enforcing 1..4. Current: %', v_def;
    END IF;

    -- 11g. CK_ExperimentSurveyResponses_EvaluatedCondition 5 values.
    SELECT pg_get_constraintdef(oid) INTO v_def
      FROM pg_constraint
     WHERE conname = 'CK_ExperimentSurveyResponses_EvaluatedCondition'
       AND conrelid = 'public."ExperimentSurveyResponses"'::regclass;
    IF v_def IS NULL OR position('D2_OFF' in v_def) = 0 OR position('D2_ON' in v_def) = 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 11g FAILED: "CK_ExperimentSurveyResponses_EvaluatedCondition" missing or not expanded to 5 values. Current: %', v_def;
    END IF;
END $$;

-- 12. 003_Phase42_TaskValidation: ExperimentTasks validation columns + check;
--     ExperimentResults submit/start columns.
DO $$
DECLARE
    v_missing text[];
    v_def text;
BEGIN
    -- 12a. ExperimentTasks TaskValidation columns.
    SELECT array_agg(c.expected ORDER BY c.expected)
      INTO v_missing
      FROM (VALUES ('AnswerValidationType'), ('CorrectAnswer'), ('AnswerTolerance'),
                   ('AnswerOptionsJson'), ('ValidationEvaluatorKey'), ('ConditionVariantsJson')) AS c(expected)
     WHERE c.expected NOT IN (
             SELECT column_name
               FROM information_schema.columns
              WHERE table_schema = 'public' AND table_name = 'ExperimentTasks');

    IF v_missing IS NOT NULL AND array_length(v_missing, 1) > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 12a FAILED: "ExperimentTasks" missing column(s): %. Run 003_Phase42_TaskValidation_Up.sql first.',
            array_to_string(v_missing, ', ');
    END IF;

    -- 12b. CK_ExperimentTasks_AnswerValidationType (5 validation types).
    SELECT pg_get_constraintdef(oid) INTO v_def
      FROM pg_constraint
     WHERE conname = 'CK_ExperimentTasks_AnswerValidationType'
       AND conrelid = 'public."ExperimentTasks"'::regclass;
    IF v_def IS NULL OR position('NUMERIC_TOLERANCE' in v_def) = 0 OR position('TEXT_NORMALIZED' in v_def) = 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 12b FAILED: "CK_ExperimentTasks_AnswerValidationType" missing or malformed. Current: %', v_def;
    END IF;

    -- 12c. ExperimentResults submit/start columns.
    SELECT array_agg(c.expected ORDER BY c.expected)
      INTO v_missing
      FROM (VALUES ('SubmittedAnswer'), ('ExpectedAnswerSnapshot'), ('StartedAt')) AS c(expected)
     WHERE c.expected NOT IN (
             SELECT column_name
               FROM information_schema.columns
              WHERE table_schema = 'public' AND table_name = 'ExperimentResults');

    IF v_missing IS NOT NULL AND array_length(v_missing, 1) > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 12c FAILED: "ExperimentResults" missing column(s): %', array_to_string(v_missing, ', ');
    END IF;
END $$;

-- 13. 004_Phase42_InteractionSessionLinkage: linkage columns, FKs (ON DELETE SET NULL),
--     partial unique index on UserInteractions, partial indexes for analytics.
DO $$
DECLARE
    v_missing text[];
    v_def text;
    v_confdeltype "char";
BEGIN
    -- 13a. UserInteractions linkage columns.
    SELECT array_agg(c.expected ORDER BY c.expected)
      INTO v_missing
      FROM (VALUES ('ExperimentSessionId'), ('ExperimentTaskId')) AS c(expected)
     WHERE c.expected NOT IN (
             SELECT column_name
               FROM information_schema.columns
              WHERE table_schema = 'public' AND table_name = 'UserInteractions');

    IF v_missing IS NOT NULL AND array_length(v_missing, 1) > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 13a FAILED: "UserInteractions" missing column(s): %. Run 004_Phase42_InteractionSessionLinkage_Up.sql first.',
            array_to_string(v_missing, ', ');
    END IF;

    -- 13b. Recommendations linkage column.
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                    WHERE table_schema = 'public' AND table_name = 'Recommendations'
                      AND column_name = 'ExperimentSessionId') THEN
        RAISE EXCEPTION 'PREFLIGHT 13b FAILED: "Recommendations" missing column "ExperimentSessionId".';
    END IF;

    -- 13c. FKs must exist and be ON DELETE SET NULL (confdeltype = n).
    SELECT confdeltype INTO v_confdeltype
      FROM pg_constraint
     WHERE conname = 'FK_UserInteractions_ExperimentSessions_ExperimentSessionId'
       AND conrelid = 'public."UserInteractions"'::regclass
       AND confrelid = 'public."ExperimentSessions"'::regclass;
    IF v_confdeltype IS NULL THEN
        RAISE EXCEPTION 'PREFLIGHT 13c FAILED: "FK_UserInteractions_ExperimentSessions_ExperimentSessionId" missing.';
    ELSIF v_confdeltype <> 'n' THEN
        RAISE EXCEPTION 'PREFLIGHT 13c FAILED: "FK_UserInteractions_ExperimentSessions_ExperimentSessionId" expected ON DELETE SET NULL, found ''%''.', v_confdeltype;
    END IF;

    SELECT confdeltype INTO v_confdeltype
      FROM pg_constraint
     WHERE conname = 'FK_UserInteractions_ExperimentTasks_ExperimentTaskId'
       AND conrelid = 'public."UserInteractions"'::regclass
       AND confrelid = 'public."ExperimentTasks"'::regclass;
    IF v_confdeltype IS NULL THEN
        RAISE EXCEPTION 'PREFLIGHT 13c FAILED: "FK_UserInteractions_ExperimentTasks_ExperimentTaskId" missing.';
    ELSIF v_confdeltype <> 'n' THEN
        RAISE EXCEPTION 'PREFLIGHT 13c FAILED: "FK_UserInteractions_ExperimentTasks_ExperimentTaskId" expected ON DELETE SET NULL, found ''%''.', v_confdeltype;
    END IF;

    SELECT confdeltype INTO v_confdeltype
      FROM pg_constraint
     WHERE conname = 'FK_Recommendations_ExperimentSessions_ExperimentSessionId'
       AND conrelid = 'public."Recommendations"'::regclass
       AND confrelid = 'public."ExperimentSessions"'::regclass;
    IF v_confdeltype IS NULL THEN
        RAISE EXCEPTION 'PREFLIGHT 13c FAILED: "FK_Recommendations_ExperimentSessions_ExperimentSessionId" missing.';
    ELSIF v_confdeltype <> 'n' THEN
        RAISE EXCEPTION 'PREFLIGHT 13c FAILED: "FK_Recommendations_ExperimentSessions_ExperimentSessionId" expected ON DELETE SET NULL, found ''%''.', v_confdeltype;
    END IF;

    -- 13d. Partial unique index IX_UserInteractions_User_Session_ClientSeq_Unique.
    SELECT indexdef INTO v_def
      FROM pg_indexes
     WHERE schemaname = 'public' AND tablename = 'UserInteractions'
       AND indexname = 'IX_UserInteractions_User_Session_ClientSeq_Unique';
    IF v_def IS NULL THEN
        RAISE EXCEPTION 'PREFLIGHT 13d FAILED: partial unique index "IX_UserInteractions_User_Session_ClientSeq_Unique" missing.';
    END IF;
    IF position('ClientSequence' in v_def) = 0 OR position('WHERE' in v_def) = 0 OR position('UNIQUE' in v_def) = 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 13d FAILED: "IX_UserInteractions_User_Session_ClientSeq_Unique" malformed. Current: %', v_def;
    END IF;

    -- 13e. Partial analytics indexes.
    SELECT indexdef INTO v_def
      FROM pg_indexes
     WHERE schemaname = 'public' AND tablename = 'UserInteractions'
       AND indexname = 'IX_UserInteractions_ExperimentSession_Task';
    IF v_def IS NULL OR position('WHERE' in v_def) = 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 13e FAILED: partial index "IX_UserInteractions_ExperimentSession_Task" missing or not partial. Current: %', v_def;
    END IF;

    SELECT indexdef INTO v_def
      FROM pg_indexes
     WHERE schemaname = 'public' AND tablename = 'Recommendations'
       AND indexname = 'IX_Recommendations_ExperimentSessionId';
    IF v_def IS NULL OR position('WHERE' in v_def) = 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 13e FAILED: partial index "IX_Recommendations_ExperimentSessionId" missing or not partial. Current: %', v_def;
    END IF;
END $$;

-- 14. Data domain verification: no out-of-domain values may exist in the
--     controlled-protocol columns (constraints should already guarantee this;
--     this is a belt-and-braces data check that never mutates anything).
DO $$
DECLARE
    v_bad bigint;
BEGIN
    -- 14a. ExperimentSessions.CurrentCondition
    SELECT COUNT(*) INTO v_bad
      FROM "ExperimentSessions"
     WHERE "CurrentCondition" IS NULL
        OR "CurrentCondition" NOT IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON');
    IF v_bad > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 14a FAILED: found % ExperimentSessions row(s) with out-of-domain CurrentCondition.', v_bad;
    END IF;

    -- 14b. ExperimentSessions.ExperimentPhase
    SELECT COUNT(*) INTO v_bad
      FROM "ExperimentSessions"
     WHERE "ExperimentPhase" IS NULL
        OR "ExperimentPhase" NOT IN ('PILOT', 'MAIN');
    IF v_bad > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 14b FAILED: found % ExperimentSessions row(s) with out-of-domain ExperimentPhase.', v_bad;
    END IF;

    -- 14c. ExperimentSessions.D2Stage
    SELECT COUNT(*) INTO v_bad
      FROM "ExperimentSessions"
     WHERE "D2Stage" IS NULL
        OR "D2Stage" NOT IN ('LEARNING', 'EVALUATION');
    IF v_bad > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 14c FAILED: found % ExperimentSessions row(s) with out-of-domain D2Stage.', v_bad;
    END IF;

    -- 14d. ExperimentSessions.D2ExplanationOrder (nullable)
    SELECT COUNT(*) INTO v_bad
      FROM "ExperimentSessions"
     WHERE "D2ExplanationOrder" IS NOT NULL
       AND "D2ExplanationOrder" NOT IN ('OFF_FIRST', 'ON_FIRST');
    IF v_bad > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 14d FAILED: found % ExperimentSessions row(s) with out-of-domain D2ExplanationOrder.', v_bad;
    END IF;

    -- 14e. ExperimentResults.DashboardCondition
    SELECT COUNT(*) INTO v_bad
      FROM "ExperimentResults"
     WHERE "DashboardCondition" IS NULL
        OR "DashboardCondition" NOT IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON');
    IF v_bad > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 14e FAILED: found % ExperimentResults row(s) with out-of-domain DashboardCondition.', v_bad;
    END IF;

    -- 14f. ExperimentResults.ConditionSequenceIndex (1..4)
    SELECT COUNT(*) INTO v_bad
      FROM "ExperimentResults"
     WHERE "ConditionSequenceIndex" < 1 OR "ConditionSequenceIndex" > 4;
    IF v_bad > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 14f FAILED: found % ExperimentResults row(s) with ConditionSequenceIndex outside 1..4.', v_bad;
    END IF;

    -- 14g. ExperimentSurveyResponses.EvaluatedCondition
    SELECT COUNT(*) INTO v_bad
      FROM "ExperimentSurveyResponses"
     WHERE "EvaluatedCondition" IS NULL
        OR "EvaluatedCondition" NOT IN ('D0', 'D1', 'D2', 'D2_OFF', 'D2_ON');
    IF v_bad > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 14g FAILED: found % ExperimentSurveyResponses row(s) with out-of-domain EvaluatedCondition.', v_bad;
    END IF;

    -- 14h. ExperimentTasks.AnswerValidationType
    SELECT COUNT(*) INTO v_bad
      FROM "ExperimentTasks"
     WHERE "AnswerValidationType" IS NULL
        OR "AnswerValidationType" NOT IN ('NONE', 'MULTIPLE_CHOICE', 'NUMERIC_EXACT', 'NUMERIC_TOLERANCE', 'TEXT_NORMALIZED');
    IF v_bad > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 14h FAILED: found % ExperimentTasks row(s) with out-of-domain AnswerValidationType.', v_bad;
    END IF;
END $$;

-- 15. EF Core migration history must contain exactly one row: the initial migration.
--     (The Phase 4.3B.1 no-op marker migration is intentionally never applied —
--     see DATABASE-PROVISIONING.md.)
DO $$
DECLARE
    v_count integer;
    v_ids text;
BEGIN
    IF to_regclass('public."__EFMigrationsHistory"') IS NULL THEN
        RAISE EXCEPTION 'PREFLIGHT 15 FAILED: table "__EFMigrationsHistory" does not exist — EF Core InitialMigration has not been applied to this database.';
    END IF;

    SELECT COUNT(*) INTO v_count FROM public."__EFMigrationsHistory";

    IF v_count <> 1 THEN
        SELECT string_agg("MigrationId", ', ' ORDER BY "MigrationId") INTO v_ids
          FROM public."__EFMigrationsHistory";
        RAISE EXCEPTION 'PREFLIGHT 15 FAILED: "__EFMigrationsHistory" must contain exactly 1 row (20261123144734_InitialAdaptiveDashboardSchema) but contains % row(s): %.',
            v_count, v_ids;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM public."__EFMigrationsHistory"
                    WHERE "MigrationId" = '20261123144734_InitialAdaptiveDashboardSchema') THEN
        SELECT "MigrationId" INTO v_ids FROM public."__EFMigrationsHistory" LIMIT 1;
        RAISE EXCEPTION 'PREFLIGHT 15 FAILED: "__EFMigrationsHistory" contains unexpected MigrationId "%" (expected 20261123144734_InitialAdaptiveDashboardSchema).',
            v_ids;
    END IF;
END $$;

-- 16. 005_Phase43_D2Learning: ExperimentSessions."D2LearningStartedAt" (nullable timestamptz).
DO $$
DECLARE
    v_data_type text;
    v_is_nullable text;
BEGIN
    SELECT data_type, is_nullable INTO v_data_type, v_is_nullable
      FROM information_schema.columns
     WHERE table_schema = 'public' AND table_name = 'ExperimentSessions'
       AND column_name = 'D2LearningStartedAt';

    IF v_data_type IS NULL THEN
        RAISE EXCEPTION 'PREFLIGHT 16 FAILED: "ExperimentSessions" missing column "D2LearningStartedAt". Run 005_Phase43_D2Learning_Up.sql first.';
    END IF;
    IF v_data_type <> 'timestamp with time zone' THEN
        RAISE EXCEPTION 'PREFLIGHT 16 FAILED: "ExperimentSessions"."D2LearningStartedAt" expected timestamptz, found %.', v_data_type;
    END IF;
    IF v_is_nullable <> 'YES' THEN
        RAISE EXCEPTION 'PREFLIGHT 16 FAILED: "ExperimentSessions"."D2LearningStartedAt" expected nullable (YES), found %.', v_is_nullable;
    END IF;
END $$;

-- 17. 006_Phase43_TelemetryCondition: 4 nullable DashboardCondition varchar(20) columns,
--     4 domain CHECK constraints (D0/D1/D2/D2_OFF/D2_ON), 2 partial indexes, 0 bad rows.
DO $$
DECLARE
    v_tbl text;
    v_data_type text;
    v_is_nullable text;
    v_len integer;
    v_def text;
    v_con text;
    v_bad bigint;
BEGIN
    FOREACH v_tbl IN ARRAY ARRAY['Recommendations', 'RecommendationFeedbacks', 'UserInteractions', 'WidgetFeedbacks']
    LOOP
        SELECT data_type, is_nullable, character_maximum_length
          INTO v_data_type, v_is_nullable, v_len
          FROM information_schema.columns
         WHERE table_schema = 'public' AND table_name = v_tbl
           AND column_name = 'DashboardCondition';

        IF v_data_type IS NULL THEN
            RAISE EXCEPTION 'PREFLIGHT 17 FAILED: "%" missing column "DashboardCondition". Run 006_Phase43_TelemetryCondition_Up.sql first.', v_tbl;
        END IF;
        IF v_data_type <> 'character varying' OR v_len IS NULL OR v_len < 20 THEN
            RAISE EXCEPTION 'PREFLIGHT 17 FAILED: "%"."DashboardCondition" expected varchar(>=20), found %(%).', v_tbl, v_data_type, v_len;
        END IF;
        IF v_is_nullable <> 'YES' THEN
            RAISE EXCEPTION 'PREFLIGHT 17 FAILED: "%"."DashboardCondition" expected nullable (YES), found %.', v_tbl, v_is_nullable;
        END IF;

        v_con := 'CK_' || v_tbl || '_DashboardCondition';
        SELECT pg_get_constraintdef(oid) INTO v_def
          FROM pg_constraint
         WHERE conname = v_con
           AND conrelid = format('public.%I', v_tbl)::regclass;
        IF v_def IS NULL OR position('D2_OFF' in v_def) = 0 OR position('D2_ON' in v_def) = 0 THEN
            RAISE EXCEPTION 'PREFLIGHT 17 FAILED: "%" missing or not enforcing D2_OFF/D2_ON. Current: %', v_con, v_def;
        END IF;

        EXECUTE format(
            'SELECT COUNT(*) FROM public.%I WHERE "DashboardCondition" IS NOT NULL AND "DashboardCondition" NOT IN (''D0'', ''D1'', ''D2'', ''D2_OFF'', ''D2_ON'')',
            v_tbl
        ) INTO v_bad;
        IF v_bad > 0 THEN
            RAISE EXCEPTION 'PREFLIGHT 17 FAILED: found % out-of-domain DashboardCondition row(s) in "%".', v_bad, v_tbl;
        END IF;
    END LOOP;

    IF NOT EXISTS (SELECT 1 FROM pg_indexes
                    WHERE schemaname = 'public' AND tablename = 'Recommendations'
                      AND indexname = 'IX_Recommendations_Session_Condition') THEN
        RAISE EXCEPTION 'PREFLIGHT 17 FAILED: index "IX_Recommendations_Session_Condition" missing.';
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_indexes
                    WHERE schemaname = 'public' AND tablename = 'WidgetFeedbacks'
                      AND indexname = 'IX_WidgetFeedbacks_SessionId') THEN
        RAISE EXCEPTION 'PREFLIGHT 17 FAILED: index "IX_WidgetFeedbacks_SessionId" missing.';
    END IF;
END $$;

-- 18. 007_Phase44_PreMainIntegrity: DecisionEventHistory, RecommendationImpressionEvents,
--     ExperimentSessions.(WeightsVersion, FrozenProfileSnapshotJson),
--     DashboardLayouts.(ExperimentSessionId, DashboardCondition).
DO $$
DECLARE
    v_missing text[];
BEGIN
    IF to_regclass('public."DecisionEventHistory"') IS NULL THEN
        RAISE EXCEPTION 'PREFLIGHT 18 FAILED: table "DecisionEventHistory" missing. Run 007_Phase44_PreMainIntegrity_Up.sql first.';
    END IF;

    IF to_regclass('public."RecommendationImpressionEvents"') IS NULL THEN
        RAISE EXCEPTION 'PREFLIGHT 18 FAILED: table "RecommendationImpressionEvents" missing. Run 007_Phase44_PreMainIntegrity_Up.sql first.';
    END IF;

    SELECT array_agg(c.expected ORDER BY c.expected)
      INTO v_missing
      FROM (VALUES ('WeightsVersion'), ('FrozenProfileSnapshotJson')) AS c(expected)
     WHERE c.expected NOT IN (
             SELECT column_name
               FROM information_schema.columns
              WHERE table_schema = 'public' AND table_name = 'ExperimentSessions');
    IF v_missing IS NOT NULL AND array_length(v_missing, 1) > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 18 FAILED: "ExperimentSessions" missing column(s): %.', array_to_string(v_missing, ', ');
    END IF;

    SELECT array_agg(c.expected ORDER BY c.expected)
      INTO v_missing
      FROM (VALUES ('ExperimentSessionId'), ('DashboardCondition')) AS c(expected)
     WHERE c.expected NOT IN (
             SELECT column_name
               FROM information_schema.columns
              WHERE table_schema = 'public' AND table_name = 'DashboardLayouts');
    IF v_missing IS NOT NULL AND array_length(v_missing, 1) > 0 THEN
        RAISE EXCEPTION 'PREFLIGHT 18 FAILED: "DashboardLayouts" missing column(s): %.', array_to_string(v_missing, ', ');
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint
                    WHERE conname = 'UQ_DecisionEventHistory_EventId'
                      AND conrelid = 'public."DecisionEventHistory"'::regclass) THEN
        RAISE EXCEPTION 'PREFLIGHT 18 FAILED: constraint "UQ_DecisionEventHistory_EventId" missing.';
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint
                    WHERE conname = 'UQ_RecommendationImpressionEvents_EventId'
                      AND conrelid = 'public."RecommendationImpressionEvents"'::regclass) THEN
        RAISE EXCEPTION 'PREFLIGHT 18 FAILED: constraint "UQ_RecommendationImpressionEvents_EventId" missing.';
    END IF;
END $$;

-- =============================================================================
-- PREFLIGHT COMPLETE — all fail-closed invariants passed.
-- =============================================================================
