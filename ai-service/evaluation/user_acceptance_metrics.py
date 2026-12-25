"""
PHASE 4.3 - EVALUATION STEP 3: User Acceptance & Adaptation Telemetry Metrics.

Computes all 8 research user acceptance & widget-adaptation metrics:
  1. Recommendation Acceptance Rate (Decision AR, Impression AR, Batch AR)
  2. Recommendation Rejection Rate (Decision RR, Impression RR)
  3. Preview Rate (deduplicated unique recommendations & batches previewed)
  4. Undo Rate (AI_ADAPTATION undo vs initial accepts; flags unlinked undos)
  5. Pin Statistics (excluding UNPIN masquerading as CLICK & meta actions)
  6. Hide Statistics (excluding meta actions)
  7. Like Statistics (deduplicated WidgetFeedbacks, session-linked)
  8. Dislike Statistics (deduplicated WidgetFeedbacks, session-linked)

Scientific Safeguards:
  - Supports strict filtering by ExperimentPhase (DEVELOPMENT/PILOT/MAIN),
    DashboardCondition (D0/D1/D2/D2_OFF/D2_ON), ParticipantCode, SessionId,
    TaskCode, and AlgorithmVersion.
  - Deduplicates API retries on (UserId, SessionId, ClientSequence),
    RecommendationId, and rapid WidgetFeedbacks retries.
  - Excludes system auto-VIEW (DASHBOARD_CONTAINER), meta-UI events,
    ABORTED/IN_PROGRESS sessions, ADMIN, and demo accounts (configurable).
  - Policy definitions awaiting GVHD sign-off (STAT-POL-01, M-4) are
    explicitly marked PROVISIONAL_PENDING_GVHD.
"""

from __future__ import annotations

from dataclasses import asdict, dataclass
import json
from typing import Any, Dict, Iterable, List, Optional, Sequence, Tuple

import numpy as np
import pandas as pd


VALID_CONDITIONS = frozenset({"D0", "D1", "D2", "D2_OFF", "D2_ON"})
VALID_SESSION_STATUSES = frozenset({"IN_PROGRESS", "COMPLETED", "ABORTED"})

META_WIDGET_CODES = frozenset(
    {
        "DASHBOARD_CONTAINER",
        "EXPERIMENT_SURVEY_SUBMIT_P72",
    }
)
META_ACTION_NAMES = frozenset(
    {
        "EXPERIMENT_TASK_START",
        "EXPERIMENT_TASK_COMPLETE",
        "EXPERIMENT_SURVEY_SUBMIT_P72",
        "PREVIEW_RECOMMENDATION_LAYOUT",
        "CANCEL_RECOMMENDATION_PREVIEW",
        "ACCEPT_RECOMMENDATION_D2",
        "REJECT_RECOMMENDATION",
        "REJECT_RECOMMENDATION_PREVIEW",
        "UNDO_LAYOUT",
        "UNPIN_WIDGET",
    }
)


@dataclass(frozen=True)
class UserAcceptancePolicyConfig:
    """Provisional configuration for User Acceptance metric computation."""

    exclude_aborted: bool = True
    exclude_incomplete: bool = True
    exclude_admin: bool = True
    exclude_demo: bool = True
    require_research_eligible: bool = True
    deduplicate_retries: bool = True
    widget_feedback_retry_window_seconds: float = 2.0
    policy_status: str = "PROVISIONAL_PENDING_GVHD"
    gvhd_references: Tuple[str, ...] = ("STAT-POL-01", "M-4")

    def policy_metadata(self) -> Dict[str, Any]:
        return {
            **asdict(self),
            "notes": (
                "Numerator/denominator definitions, retry dedup window, and cohort "
                "exclusion defaults are PROVISIONAL pending formal GVHD sign-off "
                "on STAT-POL-01 and M-4."
            ),
        }


def _parse_metadata_dict(raw: Any) -> Dict[str, Any]:
    if isinstance(raw, dict):
        return raw
    if raw is None or (isinstance(raw, float) and np.isnan(raw)):
        return {}
    text = str(raw).strip()
    if not text or text == "{}":
        return {}
    try:
        parsed = json.loads(text)
        return parsed if isinstance(parsed, dict) else {}
    except (ValueError, TypeError):
        return {}


def _is_true_bool(val: Any) -> bool:
    if isinstance(val, bool):
        return val
    if val is None or (isinstance(val, float) and np.isnan(val)):
        return False
    return str(val).strip().lower() in {"true", "1", "yes"}


def _safe_rate(num: int, den: int) -> Optional[float]:
    if den <= 0:
        return None
    return float(num / den)


def _mean_sd_per_session(
    counts_by_session: Dict[str, int],
    session_ids: Sequence[str],
) -> Dict[str, Optional[float]]:
    if not session_ids:
        return {"mean_per_session": None, "sd_per_session": None}
    arr = np.array([counts_by_session.get(sid, 0) for sid in session_ids], dtype=float)
    return {
        "mean_per_session": float(np.mean(arr)),
        "sd_per_session": float(np.std(arr, ddof=1)) if len(arr) >= 2 else None,
    }


def filter_valid_sessions(
    sessions_df: pd.DataFrame,
    *,
    phase: Optional[str] = None,
    participant_codes: Optional[Sequence[str]] = None,
    session_ids: Optional[Sequence[str]] = None,
    algorithm_versions: Optional[Sequence[str]] = None,
    config: Optional[UserAcceptancePolicyConfig] = None,
) -> Tuple[pd.DataFrame, Dict[str, int]]:
    """Filter sessions by research cohort rules and return transparent attrition counts."""
    cfg = config or UserAcceptancePolicyConfig()
    report: Dict[str, int] = {
        "total_input_sessions": int(len(sessions_df)),
        "excluded_invalid_id": 0,
        "excluded_phase_mismatch": 0,
        "excluded_aborted": 0,
        "excluded_incomplete": 0,
        "excluded_invalid_status": 0,
        "excluded_admin": 0,
        "excluded_demo": 0,
        "excluded_filter_scope": 0,
        "valid_sessions": 0,
    }
    if sessions_df.empty:
        return sessions_df.copy(), report

    df = sessions_df.copy()
    sid_col = "ExperimentSessionId" if "ExperimentSessionId" in df.columns else "Id"
    if sid_col not in df.columns:
        raise ValueError("sessions_df must contain 'ExperimentSessionId' or 'Id'.")

    # Deduplicate on session ID first
    valid_id_mask = df[sid_col].notna() & (df[sid_col].astype(str).str.strip() != "")
    report["excluded_invalid_id"] = int((~valid_id_mask).sum())
    df = df.loc[valid_id_mask].drop_duplicates(subset=[sid_col], keep="last").copy()

    # Phase filter
    if phase is not None and "ExperimentPhase" in df.columns:
        target_phase = phase.strip().upper()
        mask = df["ExperimentPhase"].astype(str).str.strip().str.upper() == target_phase
        report["excluded_phase_mismatch"] = int((~mask).sum())
        df = df.loc[mask].copy()

    # Status filter
    if "Status" in df.columns:
        statuses = df["Status"].astype(str).str.strip().str.upper()
        invalid_status_mask = ~statuses.isin(VALID_SESSION_STATUSES)
        report["excluded_invalid_status"] = int(invalid_status_mask.sum())
        df = df.loc[~invalid_status_mask].copy()
        statuses = df["Status"].astype(str).str.strip().str.upper()

        if cfg.exclude_aborted:
            aborted_mask = statuses == "ABORTED"
            report["excluded_aborted"] = int(aborted_mask.sum())
            df = df.loc[~aborted_mask].copy()
            statuses = df["Status"].astype(str).str.strip().str.upper()

        if cfg.exclude_incomplete:
            inc_mask = statuses != "COMPLETED"
            report["excluded_incomplete"] = int(inc_mask.sum())
            df = df.loc[~inc_mask].copy()

    # ADMIN filter
    if cfg.exclude_admin and "RoleCode" in df.columns:
        admin_mask = df["RoleCode"].astype(str).str.strip().str.upper() == "ADMIN"
        if "IsAdminAccount" in df.columns:
            admin_mask = admin_mask | df["IsAdminAccount"].map(_is_true_bool)
        report["excluded_admin"] = int(admin_mask.sum())
        df = df.loc[~admin_mask].copy()
    elif cfg.exclude_admin and "IsAdminAccount" in df.columns:
        admin_mask = df["IsAdminAccount"].map(_is_true_bool)
        report["excluded_admin"] = int(admin_mask.sum())
        df = df.loc[~admin_mask].copy()

    # Demo account filter
    if cfg.exclude_demo and "IsDemoAccount" in df.columns:
        demo_mask = df["IsDemoAccount"].map(_is_true_bool)
        report["excluded_demo"] = int(demo_mask.sum())
        df = df.loc[~demo_mask].copy()

    # Explicit scope filters (participant, session, algorithm)
    before_scope = len(df)
    if participant_codes is not None and "ParticipantCode" in df.columns:
        allowed_p = {str(p).strip() for p in participant_codes}
        df = df.loc[df["ParticipantCode"].astype(str).str.strip().isin(allowed_p)].copy()
    if session_ids is not None:
        allowed_s = {str(s).strip() for s in session_ids}
        df = df.loc[df[sid_col].astype(str).str.strip().isin(allowed_s)].copy()
    if algorithm_versions is not None and "AlgorithmVersion" in df.columns:
        allowed_a = {str(a).strip().upper() for a in algorithm_versions}
        df = df.loc[
            df["AlgorithmVersion"].astype(str).str.strip().str.upper().isin(allowed_a)
        ].copy()
    report["excluded_filter_scope"] = int(before_scope - len(df))
    report["valid_sessions"] = int(len(df))

    return df, report


def deduplicate_interactions(
    interactions_df: pd.DataFrame,
    *,
    deduplicate_retries: bool = True,
    require_research_eligible: bool = True,
) -> Tuple[pd.DataFrame, Dict[str, int]]:
    """Deduplicate UserInteractions retries and classify system/meta-UI noise."""
    diag = {
        "input_rows": int(len(interactions_df)),
        "id_duplicates_removed": 0,
        "client_seq_retries_removed": 0,
        "ineligible_rows_removed": 0,
        "meta_or_system_rows_flagged": 0,
        "unpin_as_click_flagged": 0,
    }
    if interactions_df.empty:
        df = interactions_df.copy()
        df["_parsed_meta"] = pd.Series(dtype=object)
        df["_is_meta_or_system"] = pd.Series(dtype=bool)
        df["_is_unpin_as_click"] = pd.Series(dtype=bool)
        df["_meta_action"] = pd.Series(dtype=str)
        return df, diag

    df = interactions_df.copy()

    if require_research_eligible and "IsResearchEligible" in df.columns:
        elig_mask = df["IsResearchEligible"].map(_is_true_bool)
        diag["ineligible_rows_removed"] = int((~elig_mask).sum())
        df = df.loc[elig_mask].copy()

    if deduplicate_retries and "Id" in df.columns:
        before = len(df)
        df = df.drop_duplicates(subset=["Id"], keep="first").copy()
        diag["id_duplicates_removed"] = int(before - len(df))

    if deduplicate_retries and {"UserId", "SessionId", "ClientSequence"}.issubset(df.columns):
        has_seq = df["ClientSequence"].notna()
        with_seq = df.loc[has_seq].copy()
        without_seq = df.loc[~has_seq].copy()
        before_seq = len(with_seq)
        with_seq = with_seq.drop_duplicates(
            subset=["UserId", "SessionId", "ClientSequence"], keep="first"
        )
        diag["client_seq_retries_removed"] = int(before_seq - len(with_seq))
        df = pd.concat([with_seq, without_seq], ignore_index=True)

    meta_dicts: List[Dict[str, Any]] = []
    is_meta_flags: List[bool] = []
    is_unpin_flags: List[bool] = []
    meta_actions: List[str] = []

    for _, row in df.iterrows():
        m = _parse_metadata_dict(row.get("Metadata"))
        meta_dicts.append(m)
        w_code = str(row.get("WidgetCode") or "").strip().upper()
        act_type = str(row.get("ActionType") or "").strip().upper()
        m_action = str(m.get("action") or "").strip().upper()
        meta_actions.append(m_action)

        # Unpin masquerading as CLICK (Metadata: {"isPinned": false})
        is_unpin = (
            act_type == "CLICK"
            and "isPinned" in m
            and (m.get("isPinned") is False or str(m.get("isPinned")).lower() == "false")
        ) or (m_action == "UNPIN_WIDGET")
        is_unpin_flags.append(is_unpin)

        # System auto-VIEW or meta-UI action
        is_meta = (
            _is_true_bool(m.get("isMetaAction"))
            or w_code in META_WIDGET_CODES
            or m_action in META_ACTION_NAMES
            or (
                act_type == "VIEW"
                and (row.get("WidgetId") is None or pd.isna(row.get("WidgetId")))
                and w_code in {"", "DASHBOARD_CONTAINER"}
            )
        )
        is_meta_flags.append(is_meta)

    df["_parsed_meta"] = meta_dicts
    df["_is_meta_or_system"] = is_meta_flags
    df["_is_unpin_as_click"] = is_unpin_flags
    df["_meta_action"] = meta_actions

    diag["meta_or_system_rows_flagged"] = int(sum(is_meta_flags))
    diag["unpin_as_click_flagged"] = int(sum(is_unpin_flags))
    return df, diag


def deduplicate_widget_feedbacks(
    widget_feedbacks_df: pd.DataFrame,
    *,
    retry_window_seconds: float = 2.0,
    deduplicate_retries: bool = True,
) -> Tuple[pd.DataFrame, Dict[str, int]]:
    """Deduplicate WidgetFeedbacks rapid retries while preserving distinct updates."""
    diag = {
        "input_rows": int(len(widget_feedbacks_df)),
        "id_duplicates_removed": 0,
        "rapid_retries_removed": 0,
    }
    if widget_feedbacks_df.empty:
        return widget_feedbacks_df.copy(), diag

    df = widget_feedbacks_df.copy()
    if deduplicate_retries and "Id" in df.columns:
        before = len(df)
        df = df.drop_duplicates(subset=["Id"], keep="first").copy()
        diag["id_duplicates_removed"] = int(before - len(df))

    if not deduplicate_retries or "CreatedAt" not in df.columns:
        return df, diag

    df["_ts"] = pd.to_datetime(df["CreatedAt"], format="ISO8601", utc=True, errors="coerce")
    key_cols = [c for c in ("UserId", "SessionId", "WidgetCode", "FeedbackType") if c in df.columns]
    if not key_cols:
        return df.drop(columns=["_ts"]), diag

    df = df.sort_values(by=key_cols + ["_ts"], kind="mergesort").reset_index(drop=True)
    keep_mask: List[bool] = []
    last_ts_by_key: Dict[Tuple[Any, ...], Optional[pd.Timestamp]] = {}

    for _, row in df.iterrows():
        key = tuple("" if pd.isna(row[c]) else str(row[c]).strip() for c in key_cols)
        ts = row["_ts"]
        prev_ts = last_ts_by_key.get(key)
        if (
            prev_ts is not None
            and pd.notna(ts)
            and pd.notna(prev_ts)
            and abs((ts - prev_ts).total_seconds()) <= retry_window_seconds
        ):
            keep_mask.append(False)
            diag["rapid_retries_removed"] += 1
        else:
            keep_mask.append(True)
            last_ts_by_key[key] = ts

    return df.loc[keep_mask].drop(columns=["_ts"]).reset_index(drop=True), diag


def _resolve_condition_series(df: pd.DataFrame) -> pd.Series:
    if df.empty:
        return pd.Series(dtype=str)
    if "DashboardCondition" in df.columns:
        cond = df["DashboardCondition"].fillna("").astype(str).str.strip().str.upper()
    elif "DashboardMode" in df.columns:
        cond = df["DashboardMode"].fillna("").astype(str).str.strip().str.upper()
    else:
        cond = pd.Series([""] * len(df), index=df.index, dtype=str)
    return cond.replace("", "UNSPECIFIED")


def _compute_metrics_slice(
    session_ids: Sequence[str],
    recs_df: pd.DataFrame,
    rec_fb_df: pd.DataFrame,
    inter_df: pd.DataFrame,
    widget_fb_df: pd.DataFrame,
) -> Dict[str, Any]:
    """Compute all 8 User Acceptance metrics on an already-filtered slice."""
    # 1 & 2. Recommendation Acceptance & Rejection Rates
    total_shown = int(len(recs_df))
    statuses = (
        recs_df["Status"].astype(str).str.strip().str.upper()
        if not recs_df.empty and "Status" in recs_df.columns
        else pd.Series(dtype=str)
    )
    accepted_count = int((statuses == "ACCEPTED").sum())
    rejected_count = int((statuses == "REJECTED").sum())
    ignored_count = int((statuses == "IGNORED").sum())
    pending_count = int((statuses == "PENDING").sum())
    decided_count = accepted_count + rejected_count

    total_batches = (
        int(recs_df["BatchId"].dropna().nunique())
        if not recs_df.empty and "BatchId" in recs_df.columns
        else 0
    )
    batches_with_accept = (
        int(
            recs_df.loc[statuses == "ACCEPTED", "BatchId"].dropna().nunique()
        )
        if not recs_df.empty and "BatchId" in recs_df.columns
        else 0
    )

    # 3. Preview Rate (deduplicating multi-preview clicks per recommendation/batch)
    raw_preview_clicks = 0
    previewed_rec_ids = set()
    previewed_batch_ids = set()
    rec_to_batch: Dict[str, str] = {}
    if not recs_df.empty and {"Id", "BatchId"}.issubset(recs_df.columns):
        for _, r in recs_df.iterrows():
            rec_to_batch[str(r["Id"]).strip()] = str(r["BatchId"]).strip()
    elif not recs_df.empty and {"RecommendationId", "BatchId"}.issubset(recs_df.columns):
        for _, r in recs_df.iterrows():
            rec_to_batch[str(r["RecommendationId"]).strip()] = str(r["BatchId"]).strip()

    if not inter_df.empty:
        for _, row in inter_df.iterrows():
            act = str(row.get("ActionType") or "").strip().upper()
            m_act = str(row.get("_meta_action") or "").strip().upper()
            if act == "PREVIEW" or m_act == "PREVIEW_RECOMMENDATION_LAYOUT":
                raw_preview_clicks += 1
                m = row.get("_parsed_meta") or {}
                rid = str(m.get("recommendationId") or "").strip()
                bid = str(m.get("batchId") or "").strip()
                if rid:
                    previewed_rec_ids.add(rid)
                    if not bid and rid in rec_to_batch:
                        bid = rec_to_batch[rid]
                if bid:
                    previewed_batch_ids.add(bid)

    multi_preview_collapsed = max(0, raw_preview_clicks - len(previewed_rec_ids))

    # 4. Undo Rate (AI_ADAPTATION undo linked to prior ACCEPT vs manual/unlinked)
    ai_undo_from_accept = 0
    ai_undo_from_reject = 0
    unlinked_undo_count = 0
    manual_layout_undo_count = 0
    seen_undo_rec_ids = set()

    if not rec_fb_df.empty and "FeedbackAction" in rec_fb_df.columns:
        fb_actions = rec_fb_df["FeedbackAction"].astype(str).str.strip().str.upper()
        for _, frow in rec_fb_df.loc[fb_actions == "UNDO"].iterrows():
            rid = str(frow.get("RecommendationId") or "").strip()
            if rid:
                seen_undo_rec_ids.add(rid)
            prev = str(frow.get("PreviousAction") or "").strip().upper()
            if not prev:
                comment_meta = _parse_metadata_dict(frow.get("Comment"))
                prev = str(comment_meta.get("previousAction") or "").strip().upper()
            if prev == "ACCEPTED":
                ai_undo_from_accept += 1
            elif prev == "REJECTED":
                ai_undo_from_reject += 1
            else:
                unlinked_undo_count += 1

    if not inter_df.empty:
        for _, row in inter_df.iterrows():
            if str(row.get("_meta_action") or "").strip().upper() == "UNDO_LAYOUT":
                m = row.get("_parsed_meta") or {}
                trig = str(m.get("undoneTriggerSource") or "").strip().upper()
                rid = str(m.get("undoneRecommendationId") or "").strip()
                if trig == "AI_ADAPTATION":
                    if not rid or rid not in seen_undo_rec_ids:
                        ai_undo_from_accept += 1
                        if rid:
                            seen_undo_rec_ids.add(rid)
                elif trig == "USER_MANUAL":
                    manual_layout_undo_count += 1
                else:
                    unlinked_undo_count += 1

    initial_accept_denom = accepted_count + ai_undo_from_accept

    # 5 & 6. Pin & Hide Statistics (exclude meta/system & unpin-as-click)
    pin_by_session: Dict[str, int] = {}
    hide_by_session: Dict[str, int] = {}
    pinned_widgets = set()
    hidden_widgets = set()
    pin_count = 0
    hide_count = 0
    unpin_count = 0

    if not inter_df.empty:
        for _, row in inter_df.iterrows():
            if row.get("_is_unpin_as_click"):
                unpin_count += 1
                continue
            if row.get("_is_meta_or_system"):
                continue
            act = str(row.get("ActionType") or "").strip().upper()
            sid = str(row.get("ExperimentSessionId") or "").strip()
            w_code = str(row.get("WidgetCode") or "").strip()
            if act == "PIN":
                pin_count += 1
                if sid:
                    pin_by_session[sid] = pin_by_session.get(sid, 0) + 1
                if w_code:
                    pinned_widgets.add(w_code)
            elif act == "HIDE":
                hide_count += 1
                if sid:
                    hide_by_session[sid] = hide_by_session.get(sid, 0) + 1
                if w_code:
                    hidden_widgets.add(w_code)

    # 7 & 8. Like & Dislike Statistics (from deduplicated session-linked WidgetFeedbacks)
    like_count = 0
    dislike_count = 0
    like_by_session: Dict[str, int] = {}
    dislike_by_session: Dict[str, int] = {}
    final_state_by_session_widget: Dict[Tuple[str, str], str] = {}

    if not widget_fb_df.empty and "FeedbackType" in widget_fb_df.columns:
        wfb_sorted = widget_fb_df.copy()
        if "CreatedAt" in wfb_sorted.columns:
            wfb_sorted["_ts"] = pd.to_datetime(
                wfb_sorted["CreatedAt"], format="ISO8601", utc=True, errors="coerce"
            )
            wfb_sorted = wfb_sorted.sort_values(by="_ts", kind="mergesort")
        for _, row in wfb_sorted.iterrows():
            ftype = str(row.get("FeedbackType") or "").strip().upper()
            sid = str(row.get("SessionId") or "").strip()
            w_code = str(row.get("WidgetCode") or "").strip()
            if ftype == "LIKE":
                like_count += 1
                if sid:
                    like_by_session[sid] = like_by_session.get(sid, 0) + 1
            elif ftype == "DISLIKE":
                dislike_count += 1
                if sid:
                    dislike_by_session[sid] = dislike_by_session.get(sid, 0) + 1
            if sid and w_code:
                if ftype in {"LIKE", "DISLIKE"}:
                    final_state_by_session_widget[(sid, w_code)] = ftype
                elif ftype == "RESET":
                    final_state_by_session_widget.pop((sid, w_code), None)

    final_unique_likes = sum(1 for v in final_state_by_session_widget.values() if v == "LIKE")
    final_unique_dislikes = sum(1 for v in final_state_by_session_widget.values() if v == "DISLIKE")
    total_explicit = like_count + dislike_count
    total_final_explicit = final_unique_likes + final_unique_dislikes

    return {
        "n_sessions": int(len(session_ids)),
        "recommendation_acceptance_rate": {
            "decision_rate": _safe_rate(accepted_count, decided_count),
            "impression_rate": _safe_rate(accepted_count, total_shown),
            "batch_rate": _safe_rate(batches_with_accept, total_batches),
            "accepted_count": accepted_count,
            "decided_count": decided_count,
            "total_shown": total_shown,
            "batches_with_accept": batches_with_accept,
            "total_batches": total_batches,
            "ignored_count": ignored_count,
            "pending_count": pending_count,
        },
        "recommendation_rejection_rate": {
            "decision_rate": _safe_rate(rejected_count, decided_count),
            "impression_rate": _safe_rate(rejected_count, total_shown),
            "rejected_count": rejected_count,
            "decided_count": decided_count,
            "total_shown": total_shown,
        },
        "preview_rate": {
            "recommendation_preview_rate": _safe_rate(len(previewed_rec_ids), total_shown),
            "batch_preview_rate": _safe_rate(len(previewed_batch_ids), total_batches),
            "unique_recommendations_previewed": int(len(previewed_rec_ids)),
            "unique_batches_previewed": int(len(previewed_batch_ids)),
            "raw_preview_clicks": int(raw_preview_clicks),
            "multi_preview_duplicates_collapsed": int(multi_preview_collapsed),
        },
        "undo_rate": {
            "ai_adaptation_undo_rate": _safe_rate(ai_undo_from_accept, initial_accept_denom),
            "ai_undo_from_accept_count": int(ai_undo_from_accept),
            "ai_undo_from_reject_count": int(ai_undo_from_reject),
            "initial_accept_denominator": int(initial_accept_denom),
            "manual_layout_undo_count": int(manual_layout_undo_count),
            "unlinked_undo_count": int(unlinked_undo_count),
        },
        "pin_statistics": {
            "total_pin_events": int(pin_count),
            "unique_widgets_pinned": int(len(pinned_widgets)),
            "unpin_events_separated": int(unpin_count),
            **_mean_sd_per_session(pin_by_session, session_ids),
        },
        "hide_statistics": {
            "total_hide_events": int(hide_count),
            "unique_widgets_hidden": int(len(hidden_widgets)),
            **_mean_sd_per_session(hide_by_session, session_ids),
        },
        "like_statistics": {
            "total_like_events": int(like_count),
            "final_unique_widget_likes": int(final_unique_likes),
            "share_of_explicit_events": _safe_rate(like_count, total_explicit),
            "share_of_final_explicit_widgets": _safe_rate(final_unique_likes, total_final_explicit),
            **_mean_sd_per_session(like_by_session, session_ids),
        },
        "dislike_statistics": {
            "total_dislike_events": int(dislike_count),
            "final_unique_widget_dislikes": int(final_unique_dislikes),
            "share_of_explicit_events": _safe_rate(dislike_count, total_explicit),
            "share_of_final_explicit_widgets": _safe_rate(
                final_unique_dislikes, total_final_explicit
            ),
            **_mean_sd_per_session(dislike_by_session, session_ids),
        },
    }


def compute_user_acceptance_metrics(
    *,
    sessions_df: pd.DataFrame,
    recommendations_df: pd.DataFrame,
    recommendation_feedbacks_df: pd.DataFrame,
    interactions_df: pd.DataFrame,
    widget_feedbacks_df: pd.DataFrame,
    phase: Optional[str] = None,
    conditions: Optional[Sequence[str]] = None,
    participant_codes: Optional[Sequence[str]] = None,
    session_ids: Optional[Sequence[str]] = None,
    task_codes: Optional[Sequence[str]] = None,
    algorithm_versions: Optional[Sequence[str]] = None,
    config: Optional[UserAcceptancePolicyConfig] = None,
) -> Dict[str, Any]:
    """Compute all 8 User Acceptance metrics overall and stratified by condition."""
    cfg = config or UserAcceptancePolicyConfig()

    valid_sessions, exclusion_report = filter_valid_sessions(
        sessions_df,
        phase=phase,
        participant_codes=participant_codes,
        session_ids=session_ids,
        algorithm_versions=algorithm_versions,
        config=cfg,
    )
    sid_col = "ExperimentSessionId" if "ExperimentSessionId" in valid_sessions.columns else "Id"
    valid_sids = (
        valid_sessions[sid_col].astype(str).str.strip().tolist()
        if not valid_sessions.empty
        else []
    )
    valid_sid_set = set(valid_sids)

    # Filter & deduplicate recommendations
    recs = recommendations_df.copy()
    rec_id_dups = 0
    unlinked_recs = 0
    if not recs.empty:
        rec_pk = "RecommendationId" if "RecommendationId" in recs.columns else "Id"
        if cfg.deduplicate_retries and rec_pk in recs.columns:
            before = len(recs)
            recs = recs.drop_duplicates(subset=[rec_pk], keep="last").copy()
            rec_id_dups = int(before - len(recs))
        if "ExperimentSessionId" in recs.columns:
            sid_vals = recs["ExperimentSessionId"].fillna("").astype(str).str.strip()
            unlinked_recs = int((sid_vals == "").sum())
            recs = recs.loc[sid_vals.isin(valid_sid_set)].copy()
        else:
            unlinked_recs = int(len(recs))
            recs = recs.iloc[0:0].copy()

    # Filter & deduplicate recommendation feedbacks
    rec_fb = recommendation_feedbacks_df.copy()
    unlinked_rec_fb = 0
    if not rec_fb.empty:
        if cfg.deduplicate_retries and "RecommendationId" in rec_fb.columns:
            rec_fb = rec_fb.drop_duplicates(subset=["RecommendationId"], keep="last").copy()
        if "SessionId" in rec_fb.columns:
            sid_vals = rec_fb["SessionId"].fillna("").astype(str).str.strip()
            unlinked_rec_fb = int((sid_vals == "").sum())
            rec_fb = rec_fb.loc[sid_vals.isin(valid_sid_set)].copy()
        else:
            unlinked_rec_fb = int(len(rec_fb))
            rec_fb = rec_fb.iloc[0:0].copy()

    # Filter & deduplicate interactions
    inter, inter_diag = deduplicate_interactions(
        interactions_df,
        deduplicate_retries=cfg.deduplicate_retries,
        require_research_eligible=cfg.require_research_eligible,
    )
    unlinked_inter = 0
    if not inter.empty:
        if "ExperimentSessionId" in inter.columns:
            sid_vals = inter["ExperimentSessionId"].fillna("").astype(str).str.strip()
            unlinked_inter = int((sid_vals == "").sum())
            inter = inter.loc[sid_vals.isin(valid_sid_set)].copy()
        else:
            unlinked_inter = int(len(inter))
            inter = inter.iloc[0:0].copy()

        if task_codes is not None and "TaskCode" in inter.columns:
            allowed_t = {str(t).strip() for t in task_codes}
            inter = inter.loc[inter["TaskCode"].astype(str).str.strip().isin(allowed_t)].copy()

    # Filter & deduplicate widget feedbacks
    wfb, wfb_diag = deduplicate_widget_feedbacks(
        widget_feedbacks_df,
        retry_window_seconds=cfg.widget_feedback_retry_window_seconds,
        deduplicate_retries=cfg.deduplicate_retries,
    )
    unlinked_wfb = 0
    if not wfb.empty:
        if "SessionId" in wfb.columns:
            sid_vals = wfb["SessionId"].fillna("").astype(str).str.strip()
            unlinked_wfb = int((sid_vals == "").sum())
            wfb = wfb.loc[sid_vals.isin(valid_sid_set)].copy()
        else:
            unlinked_wfb = int(len(wfb))
            wfb = wfb.iloc[0:0].copy()

    # Optional condition filter
    allowed_conds = (
        {c.strip().upper() for c in conditions} if conditions is not None else None
    )
    if allowed_conds is not None:
        if not recs.empty:
            recs = recs.loc[_resolve_condition_series(recs).isin(allowed_conds)].copy()
        if not rec_fb.empty:
            rec_fb = rec_fb.loc[_resolve_condition_series(rec_fb).isin(allowed_conds)].copy()
        if not inter.empty:
            inter = inter.loc[_resolve_condition_series(inter).isin(allowed_conds)].copy()
        if not wfb.empty:
            wfb = wfb.loc[_resolve_condition_series(wfb).isin(allowed_conds)].copy()

    overall = _compute_metrics_slice(valid_sids, recs, rec_fb, inter, wfb)

    # Stratify by DashboardCondition (D0, D1, D2_OFF, D2_ON, etc.)
    observed_conds = sorted(
        set(_resolve_condition_series(recs).tolist())
        | set(_resolve_condition_series(rec_fb).tolist())
        | set(_resolve_condition_series(inter).tolist())
        | set(_resolve_condition_series(wfb).tolist())
    )
    by_condition: Dict[str, Dict[str, Any]] = {}
    for cond in observed_conds:
        c_recs = recs.loc[_resolve_condition_series(recs) == cond] if not recs.empty else recs
        c_rec_fb = (
            rec_fb.loc[_resolve_condition_series(rec_fb) == cond] if not rec_fb.empty else rec_fb
        )
        c_inter = (
            inter.loc[_resolve_condition_series(inter) == cond] if not inter.empty else inter
        )
        c_wfb = wfb.loc[_resolve_condition_series(wfb) == cond] if not wfb.empty else wfb
        by_condition[cond] = _compute_metrics_slice(
            valid_sids, c_recs, c_rec_fb, c_inter, c_wfb
        )

    return {
        "overall": overall,
        "by_condition": by_condition,
        "exclusion_report": exclusion_report,
        "diagnostics": {
            "recommendation_id_duplicates_removed": rec_id_dups,
            "unlinked_recommendations_excluded": unlinked_recs,
            "unlinked_recommendation_feedbacks_excluded": unlinked_rec_fb,
            "unlinked_interactions_excluded": unlinked_inter,
            "unlinked_widget_feedbacks_excluded": unlinked_wfb,
            "interactions_cleaning": inter_diag,
            "widget_feedbacks_cleaning": wfb_diag,
        },
        "policy_metadata": cfg.policy_metadata(),
    }


def replay_decision_event_history(
    decision_events_df: pd.DataFrame,
) -> Dict[str, str]:
    """
    Phase 4.4 (QD-3 FIX-03/08/09/14): Replay append-only DecisionEventHistory ordered by
    EventSequence ASC per RecommendationId.
      - ACCEPT -> ACCEPTED
      - REJECT -> REJECTED
      - UNDO   -> PENDING (reverts prior decision)
    Returns mapping: RecommendationId -> FinalDecisionState ('ACCEPTED'|'REJECTED'|'PENDING').
    """
    if decision_events_df.empty:
        return {}

    required = {"RecommendationId", "EventType", "EventSequence"}
    missing = required - set(decision_events_df.columns)
    if missing:
        raise ValueError(f"decision_events_df missing columns: {sorted(missing)}")

    work = decision_events_df.sort_values(
        by=["RecommendationId", "EventSequence"], ascending=[True, True], kind="mergesort"
    )
    final_states: Dict[str, str] = {}
    for rec_id, grp in work.groupby("RecommendationId", sort=True):
        state = "PENDING"
        for ev_type in grp["EventType"].astype(str).str.strip().str.upper().tolist():
            if ev_type == "ACCEPT":
                state = "ACCEPTED"
            elif ev_type == "REJECT":
                state = "REJECTED"
            elif ev_type == "UNDO":
                state = "PENDING"
        final_states[str(rec_id).strip()] = state
    return final_states


def compute_impression_based_acceptance_and_preview(
    impressions_df: pd.DataFrame,
    decision_events_df: pd.DataFrame,
    *,
    canonical_batch_ids: Sequence[str],
    previewed_recommendation_ids: Optional[Sequence[str]] = None,
    min_visibility_ratio: float = 0.50,
    min_visible_duration_ms: int = 1000,
) -> Dict[str, Any]:
    """
    Phase 4.4 (QD-3 Patch 6 FIX-01/03/04/05/06/15):
      Stage 1 — EventId Integrity Validation BEFORE CanonicalBatch filtering:
        Checks missing EventId and cross-payload EventId conflicts across ALL raw impressions
        (including non-canonical batches) so integrity errors are never masked.
      Stage 2 — Canonical Selection, EventId Deduplication, and K_impression_agg Aggregation:
        Key = (ExperimentSessionId, DashboardCondition, CanonicalBatchId, RecommendationId).
        AcceptanceRate = N_accepted / N_actually_displayed (None when denominator == 0).
        PreviewRate    = N_previewed / N_actually_displayed (None when denominator == 0).
    """
    dqi_records: List[Dict[str, Any]] = []
    if impressions_df.empty:
        return {
            "n_actually_displayed": 0,
            "n_accepted": 0,
            "n_previewed": 0,
            "acceptance_rate": None,
            "preview_rate": None,
            "raw_impression_events_collapsed": 0,
            "dqi_records": dqi_records,
            "by_session_condition": [],
        }

    df = impressions_df.copy()
    # Stage 1: EventId Integrity Validation BEFORE CanonicalBatch filtering (FIX-15)
    missing_eid = df["EventId"].isna() | (df["EventId"].astype(str).str.strip() == "")
    if missing_eid.any():
        dqi_records.append(
            {"code": "DQI_MISSING_EVENT_ID", "count": int(missing_eid.sum())}
        )

    valid_eid_df = df.loc[~missing_eid].copy()
    valid_eid_df["_eid"] = valid_eid_df["EventId"].astype(str).str.strip()
    payload_cols = [
        c
        for c in (
            "ExperimentSessionId",
            "DashboardCondition",
            "CanonicalBatchId",
            "RecommendationId",
            "WidgetCode",
        )
        if c in valid_eid_df.columns
    ]
    conflicting_eids = set()
    for eid, grp in valid_eid_df.groupby("_eid", sort=False):
        if len(grp) > 1:
            unique_payloads = grp[payload_cols].astype(str).drop_duplicates()
            if len(unique_payloads) > 1:
                conflicting_eids.add(eid)
                dqi_records.append(
                    {
                        "code": "DQI_EVENT_ID_PAYLOAD_CONFLICT",
                        "event_id": eid,
                        "distinct_payloads": int(len(unique_payloads)),
                    }
                )

    # Exclude conflicting EventIds from Primary Metrics
    clean_df = valid_eid_df.loc[~valid_eid_df["_eid"].isin(conflicting_eids)].copy()

    # Stage 2: Filter to CanonicalBatch + Eligibility + Thresholds, deduplicate EventId
    canon_set = {str(b).strip() for b in canonical_batch_ids}
    clean_df = clean_df[
        clean_df["CanonicalBatchId"].astype(str).str.strip().isin(canon_set)
    ].copy()
    if "IsResearchEligible" in clean_df.columns:
        clean_df = clean_df[clean_df["IsResearchEligible"].map(_is_true_bool)].copy()
    clean_df = clean_df[
        (pd.to_numeric(clean_df["VisibilityRatio"], errors="coerce") >= min_visibility_ratio)
        & (pd.to_numeric(clean_df["VisibleDurationMs"], errors="coerce") >= min_visible_duration_ms)
    ].copy()

    # Event-level deduplication by EventId
    dedup_df = clean_df.drop_duplicates(subset=["_eid"], keep="first").copy()

    # Recommendation-level aggregation by K_impression_agg = (Session, Condition, Batch, RecommendationId)
    key_cols = ["ExperimentSessionId", "DashboardCondition", "CanonicalBatchId", "RecommendationId"]
    unique_recs = dedup_df.drop_duplicates(subset=key_cols, keep="first").copy()
    raw_collapsed = int(len(dedup_df) - len(unique_recs))

    final_states = replay_decision_event_history(decision_events_df)
    previewed_set = {str(r).strip() for r in (previewed_recommendation_ids or [])}

    n_disp = int(len(unique_recs))
    displayed_rec_ids = unique_recs["RecommendationId"].astype(str).str.strip().tolist()
    n_acc = sum(1 for rid in displayed_rec_ids if final_states.get(rid) == "ACCEPTED")
    n_prev = sum(1 for rid in displayed_rec_ids if rid in previewed_set)

    # Per (Session, Condition) breakdown for RQ4 paired testing
    by_sc: List[Dict[str, Any]] = []
    if not unique_recs.empty:
        for (sid, cond), grp in unique_recs.groupby(
            ["ExperimentSessionId", "DashboardCondition"], sort=True
        ):
            rids = grp["RecommendationId"].astype(str).str.strip().tolist()
            d_cnt = len(rids)
            a_cnt = sum(1 for rid in rids if final_states.get(rid) == "ACCEPTED")
            p_cnt = sum(1 for rid in rids if rid in previewed_set)
            by_sc.append(
                {
                    "ExperimentSessionId": str(sid),
                    "DashboardCondition": str(cond),
                    "n_actually_displayed": d_cnt,
                    "n_accepted": a_cnt,
                    "n_previewed": p_cnt,
                    "acceptance_rate": _safe_rate(a_cnt, d_cnt),
                    "preview_rate": _safe_rate(p_cnt, d_cnt),
                }
            )

    return {
        "n_actually_displayed": n_disp,
        "n_accepted": n_acc,
        "n_previewed": n_prev,
        "acceptance_rate": _safe_rate(n_acc, n_disp),
        "preview_rate": _safe_rate(n_prev, n_disp),
        "raw_impression_events_collapsed": raw_collapsed,
        "dqi_records": dqi_records,
        "by_session_condition": by_sc,
    }
