"""Unit tests for PHASE 4.3 Evaluation STEP 3: user_acceptance_metrics.py."""

from __future__ import annotations

from pathlib import Path
import sys

import pytest

AI_SERVICE_ROOT = Path(__file__).resolve().parents[1]
if str(AI_SERVICE_ROOT) not in sys.path:
    sys.path.insert(0, str(AI_SERVICE_ROOT))

from evaluation.user_acceptance_metrics import (
    UserAcceptancePolicyConfig,
    compute_user_acceptance_metrics,
)
from tests.golden_datasets import build_golden_user_acceptance_fixtures


class TestUserAcceptanceMetrics:
    def test_all_8_metrics_with_dedup_exclusions_and_condition_stratification(self) -> None:
        fx = build_golden_user_acceptance_fixtures()
        cfg = UserAcceptancePolicyConfig()

        res = compute_user_acceptance_metrics(
            sessions_df=fx["sessions_df"],
            recommendations_df=fx["recommendations_df"],
            recommendation_feedbacks_df=fx["recommendation_feedbacks_df"],
            interactions_df=fx["interactions_df"],
            widget_feedbacks_df=fx["widget_feedbacks_df"],
            phase="DEVELOPMENT",
            config=cfg,
        )

        # Policy metadata explicitly marked PROVISIONAL_PENDING_GVHD
        assert res["policy_metadata"]["policy_status"] == "PROVISIONAL_PENDING_GVHD"
        assert "STAT-POL-01" in res["policy_metadata"]["gvhd_references"]

        # Cohort filtering: only SYN_S01 & SYN_S02 pass
        excl = res["exclusion_report"]
        assert excl["valid_sessions"] == 2
        assert excl["excluded_invalid_id"] == 1
        assert excl["excluded_phase_mismatch"] == 1  # SYN_S07_MAIN
        assert excl["excluded_invalid_status"] == 1  # SYN_S08_BADST
        assert excl["excluded_aborted"] == 1
        assert excl["excluded_incomplete"] == 1
        assert excl["excluded_admin"] == 1
        assert excl["excluded_demo"] == 1

        overall = res["overall"]
        # 1 & 2. Acceptance & Rejection Rate
        # Valid recs after deduping R01 & excluding orphan/aborted: 8 total (4 ACCEPTED, 2 REJECTED, 1 IGNORED, 1 PENDING)
        acc = overall["recommendation_acceptance_rate"]
        rej = overall["recommendation_rejection_rate"]
        assert acc["total_shown"] == 8
        assert acc["accepted_count"] == 4
        assert rej["rejected_count"] == 2
        assert acc["decision_rate"] == pytest.approx(4.0 / 6.0)
        assert rej["decision_rate"] == pytest.approx(2.0 / 6.0)
        assert acc["decision_rate"] + rej["decision_rate"] == pytest.approx(1.0)
        assert acc["impression_rate"] == pytest.approx(4.0 / 8.0)
        assert rej["impression_rate"] == pytest.approx(2.0 / 8.0)
        assert acc["batch_rate"] == pytest.approx(3.0 / 3.0)  # B1, B2, B3 all have >= 1 accept

        # 3. Preview Rate: R01 clicked 3 times + R04 clicked 1 time (retry deduped!) -> 2 unique recs / 8 shown
        prev = overall["preview_rate"]
        assert prev["raw_preview_clicks"] == 4
        assert prev["unique_recommendations_previewed"] == 2
        assert prev["multi_preview_duplicates_collapsed"] == 2
        assert prev["recommendation_preview_rate"] == pytest.approx(2.0 / 8.0)
        assert prev["batch_preview_rate"] == pytest.approx(2.0 / 3.0)

        # 4. Undo Rate: RF06 (AI_ADAPTATION undo from ACCEPTED), I11 (manual undo), I12 (unlinked undo)
        undo = overall["undo_rate"]
        assert undo["ai_undo_from_accept_count"] == 1
        assert undo["initial_accept_denominator"] == 5  # 4 remaining accepted + 1 undone from accepted
        assert undo["ai_adaptation_undo_rate"] == pytest.approx(1.0 / 5.0)
        assert undo["manual_layout_undo_count"] == 1
        assert undo["unlinked_undo_count"] == 1

        # 5. Pin statistics: I05 (deduped retry), I06, I07 = 3 PINs (W10, W12); I13 ineligible excluded; I08 UNPIN separated
        pin = overall["pin_statistics"]
        assert pin["total_pin_events"] == 3
        assert pin["unique_widgets_pinned"] == 2
        assert pin["unpin_events_separated"] == 1
        assert pin["mean_per_session"] == pytest.approx(1.5)  # SYN_S01=2, SYN_S02=1

        # 6. Hide statistics: I09 = 1 HIDE (W13)
        hide = overall["hide_statistics"]
        assert hide["total_hide_events"] == 1
        assert hide["unique_widgets_hidden"] == 1
        assert hide["mean_per_session"] == pytest.approx(0.5)

        # 7 & 8. Like & Dislike statistics:
        # After deduping WF01_RETRY (0.5s) and excluding WF99_ORPHAN:
        # LIKEs: WF01, WF02, WF04 = 3; DISLIKEs: WF03, WF05 = 2; WF06_RESET removes (SYN_S02, W11) final dislike
        like = overall["like_statistics"]
        dislike = overall["dislike_statistics"]
        assert like["total_like_events"] == 3
        assert dislike["total_dislike_events"] == 2
        assert like["share_of_explicit_events"] == pytest.approx(3.0 / 5.0)
        assert dislike["share_of_explicit_events"] == pytest.approx(2.0 / 5.0)
        assert like["final_unique_widget_likes"] == 3
        assert dislike["final_unique_widget_dislikes"] == 1  # WF06_RESET cleared SYN_S02/W11
        assert like["share_of_final_explicit_widgets"] == pytest.approx(3.0 / 4.0)

        # Diagnostics confirm retries, orphans, meta/system auto-VIEW, and ineligible rows caught
        diag = res["diagnostics"]
        assert diag["recommendation_id_duplicates_removed"] == 1
        assert diag["unlinked_recommendations_excluded"] == 1
        assert diag["unlinked_recommendation_feedbacks_excluded"] == 1
        assert diag["unlinked_widget_feedbacks_excluded"] == 1
        assert diag["interactions_cleaning"]["client_seq_retries_removed"] == 2
        assert diag["interactions_cleaning"]["ineligible_rows_removed"] == 1
        assert diag["interactions_cleaning"]["unpin_as_click_flagged"] == 1
        assert diag["widget_feedbacks_cleaning"]["rapid_retries_removed"] == 1

        # Condition stratification cleanly separates D0, D1, D2_OFF, D2_ON!
        assert set(res["by_condition"].keys()) == {"D0", "D1", "D2_OFF", "D2_ON"}
        # D2_OFF: 1 accepted / 2 decided = 0.50; D2_ON: 3 accepted / 4 decided = 0.75
        assert res["by_condition"]["D2_OFF"]["recommendation_acceptance_rate"]["decision_rate"] == pytest.approx(0.50)
        assert res["by_condition"]["D2_ON"]["recommendation_acceptance_rate"]["decision_rate"] == pytest.approx(0.75)
        # D0 & D1 have 0 recommendations, 0 pins, 0 hides
        assert res["by_condition"]["D0"]["recommendation_acceptance_rate"]["total_shown"] == 0
        assert res["by_condition"]["D0"]["pin_statistics"]["total_pin_events"] == 0
        assert res["by_condition"]["D1"]["recommendation_acceptance_rate"]["total_shown"] == 0

    def test_phase_and_participant_filtering_and_empty_result(self) -> None:
        fx = build_golden_user_acceptance_fixtures()
        res_p1 = compute_user_acceptance_metrics(
            sessions_df=fx["sessions_df"],
            recommendations_df=fx["recommendations_df"],
            recommendation_feedbacks_df=fx["recommendation_feedbacks_df"],
            interactions_df=fx["interactions_df"],
            widget_feedbacks_df=fx["widget_feedbacks_df"],
            phase="DEVELOPMENT",
            participant_codes=["SYN_P01"],
        )
        assert res_p1["overall"]["n_sessions"] == 1
        assert res_p1["overall"]["recommendation_acceptance_rate"]["accepted_count"] == 3

        # Non-existent phase yields clean None rates without division-by-zero
        res_empty = compute_user_acceptance_metrics(
            sessions_df=fx["sessions_df"],
            recommendations_df=fx["recommendations_df"],
            recommendation_feedbacks_df=fx["recommendation_feedbacks_df"],
            interactions_df=fx["interactions_df"],
            widget_feedbacks_df=fx["widget_feedbacks_df"],
            phase="PILOT",
        )
        assert res_empty["overall"]["n_sessions"] == 0
        assert res_empty["overall"]["recommendation_acceptance_rate"]["decision_rate"] is None
        assert res_empty["overall"]["undo_rate"]["ai_adaptation_undo_rate"] is None
        assert res_empty["overall"]["like_statistics"]["mean_per_session"] is None

    def test_deterministic_reproducibility(self) -> None:
        fx = build_golden_user_acceptance_fixtures()
        r1 = compute_user_acceptance_metrics(**fx, phase="DEVELOPMENT")
        r2 = compute_user_acceptance_metrics(**fx, phase="DEVELOPMENT")
        assert r1 == r2
