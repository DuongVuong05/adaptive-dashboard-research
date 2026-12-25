"""
PHASE 4.3 - EVALUATION STEP 2: Independent Ranking Quality Metrics.

Implements pure, reproducible Information Retrieval metrics for offline
ablation evaluation (A0 / A1 / A2 / A3 / POPULARITY / RECENCY_AWARE):
  - Precision@K
  - DCG@K / IDCG@K / NDCG@K
  - MRR@K (Reciprocal Rank@K and Mean Reciprocal Rank@K)

Scientific Safeguards:
  - Anti-leakage guard rejects ground truth tables labeled from circular
    ranking-coupled sources (e.g., UserPreferences, Recommendations.Score,
    A3 ranking, PreferenceScore, or acceptance heuristics).
  - Policy defaults awaiting advisor (GVHD) sign-off (G-03: relevance scale,
    binary threshold, zero-IDCG handling, denominator convention) are
    explicitly parameterized and marked PROVISIONAL_PENDING_GVHD.
"""

from __future__ import annotations

from dataclasses import asdict, dataclass
import math
from typing import Any, Dict, Iterable, List, Mapping, Optional, Sequence, Tuple

import numpy as np
import pandas as pd


FORBIDDEN_GROUND_TRUTH_SOURCES = frozenset(
    {
        "USER_PREFERENCES",
        "PREFERENCE_SCORE",
        "RANKING_SCORE",
        "RECOMMENDATION_SCORE",
        "A3_RANKING",
        "ACCEPTANCE_HEURISTIC",
        "IMPLICIT_SCORE",
        "EXPLICIT_SCORE",
        "PINNED_ACTIVE_LAYOUT",
    }
)

VALID_DENOMINATOR_MODES = frozenset({"k", "min_k_n"})
VALID_ZERO_IDCG_POLICIES = frozenset({"zero", "nan"})
VALID_DUPLICATE_POLICIES = frozenset({"error", "dedup_first"})
VALID_GAIN_MODES = frozenset({"exponential", "linear"})


@dataclass(frozen=True)
class RankingMetricsConfig:
    """Configuration for ranking evaluation.

    All scientific choices tied to G-03 are parameterized and explicitly
    tagged PROVISIONAL_PENDING_GVHD until formally approved by GVHD.
    """

    k_values: Tuple[int, ...] = (1, 3, 5)
    relevance_threshold: float = 2.0
    precision_denominator_mode: str = "k"
    gain_mode: str = "exponential"
    zero_idcg_policy: str = "zero"
    duplicate_widget_policy: str = "error"
    policy_status: str = "PROVISIONAL_PENDING_GVHD"
    gvhd_references: Tuple[str, ...] = ("G-03",)

    def __post_init__(self) -> None:
        if not self.k_values:
            raise ValueError("k_values must contain at least one positive integer.")
        for k in self.k_values:
            if not isinstance(k, int) or isinstance(k, bool) or k <= 0:
                raise ValueError(f"All K values must be positive integers; got {k!r}.")
        if self.precision_denominator_mode not in VALID_DENOMINATOR_MODES:
            raise ValueError(
                f"precision_denominator_mode must be one of {sorted(VALID_DENOMINATOR_MODES)}."
            )
        if self.gain_mode not in VALID_GAIN_MODES:
            raise ValueError(f"gain_mode must be one of {sorted(VALID_GAIN_MODES)}.")
        if self.zero_idcg_policy not in VALID_ZERO_IDCG_POLICIES:
            raise ValueError(
                f"zero_idcg_policy must be one of {sorted(VALID_ZERO_IDCG_POLICIES)}."
            )
        if self.duplicate_widget_policy not in VALID_DUPLICATE_POLICIES:
            raise ValueError(
                f"duplicate_widget_policy must be one of {sorted(VALID_DUPLICATE_POLICIES)}."
            )

    def policy_metadata(self) -> Dict[str, Any]:
        return {
            **asdict(self),
            "notes": (
                "relevance_threshold, gain_mode, precision_denominator_mode, and "
                "zero_idcg_policy are PROVISIONAL pending formal GVHD sign-off on G-03."
            ),
        }


def _validate_k(k: int) -> int:
    if not isinstance(k, int) or isinstance(k, bool) or k <= 0:
        raise ValueError(f"K must be a positive integer; got {k!r}.")
    return k


def _validate_relevance_map(relevance_map: Mapping[str, float]) -> Dict[str, float]:
    cleaned: Dict[str, float] = {}
    for widget, label in relevance_map.items():
        if widget is None or str(widget).strip() == "":
            raise ValueError("relevance_map contains an empty or null widget identifier.")
        if label is None or isinstance(label, bool):
            raise ValueError(f"Invalid relevance label {label!r} for widget {widget!r}.")
        val = float(label)
        if math.isnan(val) or math.isinf(val) or val < 0.0:
            raise ValueError(
                f"Relevance label must be finite and >= 0.0; got {label!r} for widget {widget!r}."
            )
        cleaned[str(widget).strip()] = val
    return cleaned


def prepare_ranked_widgets(
    ranked_widgets: Sequence[str],
    duplicate_policy: str = "error",
) -> Tuple[List[str], int]:
    """Validate ranked widget list and apply duplicate handling policy.

    Returns:
        (prepared_widgets, duplicate_count)
    """
    if duplicate_policy not in VALID_DUPLICATE_POLICIES:
        raise ValueError(
            f"duplicate_policy must be one of {sorted(VALID_DUPLICATE_POLICIES)}."
        )

    seen = set()
    prepared: List[str] = []
    duplicate_count = 0

    for item in ranked_widgets:
        if item is None or str(item).strip() == "":
            raise ValueError("ranked_widgets contains an empty or null widget identifier.")
        code = str(item).strip()
        if code in seen:
            duplicate_count += 1
            if duplicate_policy == "error":
                raise ValueError(
                    f"Duplicate widget {code!r} detected in ranked list (policy='error')."
                )
            continue
        seen.add(code)
        prepared.append(code)

    return prepared, duplicate_count


def _gain(rel: float, gain_mode: str) -> float:
    if rel < 0.0 or math.isnan(rel) or math.isinf(rel):
        raise ValueError(f"Relevance value must be finite and >= 0.0; got {rel!r}.")
    if gain_mode == "exponential":
        return float((2.0 ** rel) - 1.0)
    if gain_mode == "linear":
        return float(rel)
    raise ValueError(f"Unsupported gain_mode: {gain_mode!r}.")


def precision_at_k(
    ranked_widgets: Sequence[str],
    relevance_map: Mapping[str, float],
    k: int,
    *,
    relevance_threshold: float = 2.0,
    denominator_mode: str = "k",
    duplicate_policy: str = "error",
) -> Dict[str, Any]:
    """Compute Precision@K with explicit edge-case diagnostics.

    Formula:
        Precision@K = |{w in Top-K : rel(w) >= threshold}| / denom
        where denom = K (denominator_mode='k') or min(K, len(ranked)) ('min_k_n').
    """
    _validate_k(k)
    if denominator_mode not in VALID_DENOMINATOR_MODES:
        raise ValueError(
            f"denominator_mode must be one of {sorted(VALID_DENOMINATOR_MODES)}."
        )

    rel_map = _validate_relevance_map(relevance_map)
    prepared, dup_count = prepare_ranked_widgets(ranked_widgets, duplicate_policy)
    total_relevant_in_gt = sum(1 for v in rel_map.values() if v >= relevance_threshold)

    if len(prepared) == 0:
        return {
            "k": k,
            "value": 0.0,
            "hits": 0,
            "denominator": k if denominator_mode == "k" else 0,
            "ranking_length": 0,
            "total_relevant_in_gt": total_relevant_in_gt,
            "empty_ranking": True,
            "shorter_than_k": True,
            "no_relevant_items": total_relevant_in_gt == 0,
            "duplicate_count": dup_count,
            "missing_relevance_count": 0,
        }

    top_k = prepared[:k]
    missing_rel = sum(1 for w in top_k if w not in rel_map)
    hits = sum(1 for w in top_k if rel_map.get(w, 0.0) >= relevance_threshold)
    denom = k if denominator_mode == "k" else len(top_k)
    value = float(hits / denom) if denom > 0 else 0.0

    return {
        "k": k,
        "value": value,
        "hits": hits,
        "denominator": denom,
        "ranking_length": len(prepared),
        "total_relevant_in_gt": total_relevant_in_gt,
        "empty_ranking": False,
        "shorter_than_k": len(prepared) < k,
        "no_relevant_items": total_relevant_in_gt == 0,
        "duplicate_count": dup_count,
        "missing_relevance_count": missing_rel,
    }


def dcg_at_k(
    relevances: Sequence[float],
    k: int,
    *,
    gain_mode: str = "exponential",
) -> float:
    """Compute Discounted Cumulative Gain at K.

    Exponential formula (default):
        DCG@K = sum_{i=1}^{min(K, N)} (2^{rel_i} - 1) / log2(i + 1)
    """
    _validate_k(k)
    if gain_mode not in VALID_GAIN_MODES:
        raise ValueError(f"gain_mode must be one of {sorted(VALID_GAIN_MODES)}.")

    total = 0.0
    for idx, rel in enumerate(relevances[:k], start=1):
        g = _gain(float(rel), gain_mode)
        total += g / math.log2(idx + 1)
    return float(total)


def idcg_at_k(
    relevance_map: Mapping[str, float],
    k: int,
    *,
    gain_mode: str = "exponential",
) -> float:
    """Compute Ideal DCG@K from all ground-truth relevance labels sorted descending."""
    _validate_k(k)
    rel_map = _validate_relevance_map(relevance_map)
    if not rel_map:
        return 0.0
    ideal_relevances = sorted(rel_map.values(), reverse=True)
    return dcg_at_k(ideal_relevances, k, gain_mode=gain_mode)


def ndcg_at_k(
    ranked_widgets: Sequence[str],
    relevance_map: Mapping[str, float],
    k: int,
    *,
    gain_mode: str = "exponential",
    zero_idcg_policy: str = "zero",
    duplicate_policy: str = "error",
) -> Dict[str, Any]:
    """Compute Normalized Discounted Cumulative Gain at K.

    Formula:
        NDCG@K = DCG@K / IDCG@K  (when IDCG@K > 0)
        When IDCG@K == 0: returns 0.0 (zero_idcg_policy='zero') or math.nan ('nan').
    """
    _validate_k(k)
    if zero_idcg_policy not in VALID_ZERO_IDCG_POLICIES:
        raise ValueError(
            f"zero_idcg_policy must be one of {sorted(VALID_ZERO_IDCG_POLICIES)}."
        )

    rel_map = _validate_relevance_map(relevance_map)
    prepared, dup_count = prepare_ranked_widgets(ranked_widgets, duplicate_policy)
    idcg = idcg_at_k(rel_map, k, gain_mode=gain_mode)

    if len(prepared) == 0:
        value = math.nan if (idcg == 0.0 and zero_idcg_policy == "nan") else 0.0
        return {
            "k": k,
            "value": value,
            "dcg": 0.0,
            "idcg": idcg,
            "idcg_zero": idcg == 0.0,
            "empty_ranking": True,
            "shorter_than_k": True,
            "no_relevant_items": all(v == 0.0 for v in rel_map.values()),
            "duplicate_count": dup_count,
            "missing_relevance_count": 0,
        }

    top_k = prepared[:k]
    missing_rel = sum(1 for w in top_k if w not in rel_map)
    ranked_rels = [rel_map.get(w, 0.0) for w in top_k]
    dcg = dcg_at_k(ranked_rels, k, gain_mode=gain_mode)

    if idcg <= 0.0:
        value = 0.0 if zero_idcg_policy == "zero" else math.nan
        idcg_zero = True
    else:
        raw_ndcg = dcg / idcg
        # Guard against floating-point overshoot (e.g., 1.0000000000000002)
        value = float(min(1.0, max(0.0, raw_ndcg)))
        idcg_zero = False

    return {
        "k": k,
        "value": value,
        "dcg": dcg,
        "idcg": idcg,
        "idcg_zero": idcg_zero,
        "empty_ranking": False,
        "shorter_than_k": len(prepared) < k,
        "no_relevant_items": all(v == 0.0 for v in rel_map.values()),
        "duplicate_count": dup_count,
        "missing_relevance_count": missing_rel,
    }


def mrr_at_k(
    ranked_widgets: Sequence[str],
    relevance_map: Mapping[str, float],
    k: Optional[int] = None,
    *,
    relevance_threshold: float = 2.0,
    duplicate_policy: str = "error",
) -> Dict[str, Any]:
    """Compute Reciprocal Rank@K for a single ranked list.

    Formula:
        RR@K = 1 / rank_first_relevant  if first relevant item has rank <= K, else 0.0.
    """
    if k is not None:
        _validate_k(k)

    rel_map = _validate_relevance_map(relevance_map)
    prepared, dup_count = prepare_ranked_widgets(ranked_widgets, duplicate_policy)
    total_relevant_in_gt = sum(1 for v in rel_map.values() if v >= relevance_threshold)

    if len(prepared) == 0:
        return {
            "k": k,
            "value": 0.0,
            "first_relevant_rank": None,
            "empty_ranking": True,
            "no_relevant_items": total_relevant_in_gt == 0,
            "duplicate_count": dup_count,
            "missing_relevance_count": 0,
        }

    cutoff = prepared if k is None else prepared[:k]
    missing_rel = sum(1 for w in cutoff if w not in rel_map)
    first_rank: Optional[int] = None
    for idx, widget in enumerate(cutoff, start=1):
        if rel_map.get(widget, 0.0) >= relevance_threshold:
            first_rank = idx
            break

    return {
        "k": k,
        "value": float(1.0 / first_rank) if first_rank is not None else 0.0,
        "first_relevant_rank": first_rank,
        "empty_ranking": False,
        "no_relevant_items": total_relevant_in_gt == 0,
        "duplicate_count": dup_count,
        "missing_relevance_count": missing_rel,
    }


def evaluate_ranking_batch(
    ranked_widgets: Sequence[str],
    relevance_map: Mapping[str, float],
    config: Optional[RankingMetricsConfig] = None,
) -> Dict[str, Any]:
    """Evaluate a single ranked list across all configured K values."""
    cfg = config or RankingMetricsConfig()
    precision_res: Dict[int, Dict[str, Any]] = {}
    ndcg_res: Dict[int, Dict[str, Any]] = {}
    mrr_res: Dict[int, Dict[str, Any]] = {}

    for k in cfg.k_values:
        precision_res[k] = precision_at_k(
            ranked_widgets,
            relevance_map,
            k,
            relevance_threshold=cfg.relevance_threshold,
            denominator_mode=cfg.precision_denominator_mode,
            duplicate_policy=cfg.duplicate_widget_policy,
        )
        ndcg_res[k] = ndcg_at_k(
            ranked_widgets,
            relevance_map,
            k,
            gain_mode=cfg.gain_mode,
            zero_idcg_policy=cfg.zero_idcg_policy,
            duplicate_policy=cfg.duplicate_widget_policy,
        )
        mrr_res[k] = mrr_at_k(
            ranked_widgets,
            relevance_map,
            k,
            relevance_threshold=cfg.relevance_threshold,
            duplicate_policy=cfg.duplicate_widget_policy,
        )

    return {
        "precision": precision_res,
        "ndcg": ndcg_res,
        "mrr": mrr_res,
        "policy_metadata": cfg.policy_metadata(),
    }


def assert_independent_ground_truth(
    ground_truth_df: pd.DataFrame,
    source_col: str = "AnnotationSource",
) -> None:
    """Fail-closed anti-leakage guard rejecting circular ground truth sources (G-03)."""
    if source_col not in ground_truth_df.columns:
        raise ValueError(
            f"Ground truth DataFrame must include '{source_col}' column for G-03 provenance verification."
        )
    sources = {
        str(val).strip().upper()
        for val in ground_truth_df[source_col].dropna().tolist()
    }
    if not sources:
        raise ValueError("Ground truth DataFrame has no populated AnnotationSource values.")
    forbidden_found = sources.intersection(FORBIDDEN_GROUND_TRUTH_SOURCES)
    if forbidden_found:
        raise ValueError(
            f"Anti-leakage violation (G-03): forbidden circular ground truth sources detected: "
            f"{sorted(forbidden_found)}"
        )


def evaluate_ranking_dataframe(
    rankings_df: pd.DataFrame,
    ground_truth_df: pd.DataFrame,
    *,
    config: Optional[RankingMetricsConfig] = None,
    batch_col: str = "BatchId",
    algorithm_col: str = "AlgorithmCode",
    task_col: str = "TaskCode",
    widget_col: str = "WidgetCode",
    rank_col: str = "Rank",
    relevance_col: str = "RelevanceLabel",
    source_col: str = "AnnotationSource",
    participant_col: Optional[str] = "ParticipantCode",
) -> Dict[str, Any]:
    """Evaluate all ranking batches in a DataFrame against an independent ground truth table.

    Returns:
        dict with keys:
          - per_batch: pd.DataFrame (one row per BatchId with metrics for each K)
          - by_algorithm: Dict[str, Dict[str, Any]] (macro-averaged metrics per algorithm)
          - diagnostics: counts of batches, idcg_zero, missing_gt_batches, duplicates
          - policy_metadata: config & PROVISIONAL_PENDING_GVHD metadata
    """
    cfg = config or RankingMetricsConfig()
    assert_independent_ground_truth(ground_truth_df, source_col=source_col)

    required_rank_cols = {batch_col, algorithm_col, task_col, widget_col, rank_col}
    missing_rank_cols = required_rank_cols - set(rankings_df.columns)
    if missing_rank_cols:
        raise ValueError(f"rankings_df missing required columns: {sorted(missing_rank_cols)}")

    required_gt_cols = {task_col, widget_col, relevance_col, source_col}
    missing_gt_cols = required_gt_cols - set(ground_truth_df.columns)
    if missing_gt_cols:
        raise ValueError(f"ground_truth_df missing required columns: {sorted(missing_gt_cols)}")

    # Build lookup map: TaskCode -> {WidgetCode: RelevanceLabel}
    gt_by_task: Dict[str, Dict[str, float]] = {}
    for _, gt_row in ground_truth_df.iterrows():
        t_code = str(gt_row[task_col]).strip()
        w_code = str(gt_row[widget_col]).strip()
        rel_val = float(gt_row[relevance_col])
        gt_by_task.setdefault(t_code, {})[w_code] = rel_val

    batch_records: List[Dict[str, Any]] = []
    missing_gt_batches = 0
    idcg_zero_batches = 0
    total_duplicates = 0

    if not rankings_df.empty:
        # Sort deterministically by BatchId, Rank ASC (stable sort)
        sorted_df = rankings_df.sort_values(
            by=[batch_col, rank_col], ascending=[True, True], kind="mergesort"
        )
        for batch_id, grp in sorted_df.groupby(batch_col, sort=True):
            alg = str(grp[algorithm_col].iloc[0]).strip()
            t_code = str(grp[task_col].iloc[0]).strip()
            p_code = (
                str(grp[participant_col].iloc[0]).strip()
                if participant_col and participant_col in grp.columns
                else None
            )
            ranked = [str(w).strip() for w in grp[widget_col].tolist()]
            rel_map = gt_by_task.get(t_code, {})
            if not rel_map:
                missing_gt_batches += 1

            batch_eval = evaluate_ranking_batch(ranked, rel_map, config=cfg)

            record: Dict[str, Any] = {
                batch_col: batch_id,
                algorithm_col: alg,
                task_col: t_code,
            }
            if p_code is not None:
                record[participant_col] = p_code

            batch_has_zero_idcg = False
            batch_dups = 0
            for k in cfg.k_values:
                p_info = batch_eval["precision"][k]
                n_info = batch_eval["ndcg"][k]
                m_info = batch_eval["mrr"][k]
                record[f"precision@{k}"] = p_info["value"]
                record[f"ndcg@{k}"] = n_info["value"]
                record[f"mrr@{k}"] = m_info["value"]
                record[f"dcg@{k}"] = n_info["dcg"]
                record[f"idcg@{k}"] = n_info["idcg"]
                if n_info["idcg_zero"]:
                    batch_has_zero_idcg = True
                batch_dups = max(batch_dups, p_info["duplicate_count"])

            if batch_has_zero_idcg:
                idcg_zero_batches += 1
            total_duplicates += batch_dups
            record["idcg_zero_any_k"] = batch_has_zero_idcg
            record["duplicate_count"] = batch_dups
            batch_records.append(record)

    per_batch_df = pd.DataFrame(batch_records)

    by_algorithm: Dict[str, Dict[str, Any]] = {}
    if not per_batch_df.empty:
        for alg, alg_grp in per_batch_df.groupby(algorithm_col, sort=True):
            summary: Dict[str, Any] = {"n_batches": int(len(alg_grp))}
            for k in cfg.k_values:
                for prefix in ("precision", "ndcg", "mrr"):
                    col = f"{prefix}@{k}"
                    valid_vals = alg_grp[col].dropna().to_numpy(dtype=float)
                    summary[col] = {
                        "mean": float(np.mean(valid_vals)) if len(valid_vals) > 0 else None,
                        "sd": (
                            float(np.std(valid_vals, ddof=1))
                            if len(valid_vals) >= 2
                            else None
                        ),
                        "n_valid": int(len(valid_vals)),
                    }
            by_algorithm[str(alg)] = summary

    return {
        "per_batch": per_batch_df,
        "by_algorithm": by_algorithm,
        "diagnostics": {
            "total_batches": int(len(per_batch_df)),
            "missing_gt_batches": int(missing_gt_batches),
            "idcg_zero_batches": int(idcg_zero_batches),
            "total_duplicate_widgets_collapsed": int(total_duplicates),
        },
        "policy_metadata": cfg.policy_metadata(),
    }


def evaluate_dual_axis_ranking(
    rankings_df: pd.DataFrame,
    *,
    primary_gt_df: Optional[pd.DataFrame] = None,
    secondary_gt_df: Optional[pd.DataFrame] = None,
    k_values: Tuple[int, ...] = (1, 3, 5),
    cohort_col: Optional[str] = "Cohort",
) -> Dict[str, Any]:
    """
    Phase 4.4 (B1 / QD-1 PA-3 v1.1): Evaluate Primary GT (Axis 3A: Role×Task×Widget) and
    Secondary GT (Axis 2A: Participant×Widget) STRICTLY SEPARATELY (never merged).
    Reports both strict (rel >= 2) and sensitivity (rel >= 1) thresholds plus optional
    3-cohort stratification (cold_start, overall_warm, explicit_active).
    """
    strict_cfg = RankingMetricsConfig(
        k_values=k_values,
        relevance_threshold=2.0,
        policy_status="APPROVED_BY_GVHD_QD1_PA3_V1_1",
        gvhd_references=("QD-1", "G-03"),
    )
    sens_cfg = RankingMetricsConfig(
        k_values=k_values,
        relevance_threshold=1.0,
        policy_status="APPROVED_BY_GVHD_QD1_PA3_V1_1",
        gvhd_references=("QD-1", "G-03"),
    )

    result: Dict[str, Any] = {
        "policy": "QD-1 PA-3 v1.1 (Dual Unmerged Axes: Primary 3A + Secondary 2A)",
        "primary_axis_3a": None,
        "secondary_axis_2a": None,
        "by_cohort": {},
    }

    if primary_gt_df is not None and not primary_gt_df.empty:
        rel_col = "RelevanceLabel" if "RelevanceLabel" in primary_gt_df.columns else "FinalRelevance"
        result["primary_axis_3a"] = {
            "strict_rel_ge_2": evaluate_ranking_dataframe(
                rankings_df, primary_gt_df, config=strict_cfg, relevance_col=rel_col
            ),
            "sensitivity_rel_ge_1": evaluate_ranking_dataframe(
                rankings_df, primary_gt_df, config=sens_cfg, relevance_col=rel_col
            ),
        }

        if cohort_col and cohort_col in rankings_df.columns:
            for cohort_name, c_grp in rankings_df.groupby(cohort_col, sort=True):
                result["by_cohort"][str(cohort_name)] = evaluate_ranking_dataframe(
                    c_grp, primary_gt_df, config=strict_cfg, relevance_col=rel_col
                )["by_algorithm"]

    if secondary_gt_df is not None and not secondary_gt_df.empty:
        # Secondary Axis 2A keys by ParticipantCode (treated as query unit, never merged with 3A)
        rel_col = "RelevanceLabel" if "RelevanceLabel" in secondary_gt_df.columns else "FinalRelevance"
        sec_rank = rankings_df.copy()
        sec_gt = secondary_gt_df.copy()
        if "ParticipantCode" in sec_rank.columns and "ParticipantCode" in sec_gt.columns:
            sec_rank["_SecondaryQueryKey"] = sec_rank["ParticipantCode"].astype(str).str.strip()
            sec_gt["_SecondaryQueryKey"] = sec_gt["ParticipantCode"].astype(str).str.strip()
            result["secondary_axis_2a"] = {
                "strict_rel_ge_2": evaluate_ranking_dataframe(
                    sec_rank,
                    sec_gt,
                    config=strict_cfg,
                    task_col="_SecondaryQueryKey",
                    relevance_col=rel_col,
                ),
                "sensitivity_rel_ge_1": evaluate_ranking_dataframe(
                    sec_rank,
                    sec_gt,
                    config=sens_cfg,
                    task_col="_SecondaryQueryKey",
                    relevance_col=rel_col,
                ),
            }

    return result
