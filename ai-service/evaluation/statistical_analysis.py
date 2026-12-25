"""
PHASE 4.3 - EVALUATION STEP 4: Repeated-Measures Statistical Analysis Engine.

Implements reproducible statistical analysis tailored to within-subjects
repeated-measures dashboard experiments (D0 / D1 / D2_OFF / D2_ON) and
paired offline ranking ablations (A0 / A1 / A2 / A3):
  - Descriptive statistics: Mean, SD (ddof=1), Median, IQR, Student-t 95% CI,
    and deterministic Bootstrap 95% CI (fixed random seed).
  - Strict paired alignment on ParticipantCode (never treats repeated
    conditions of the same participant as independent samples).
  - Assumption checks: Shapiro-Wilk on paired differences (d_i = x_A - x_B),
    valid pair count, missing pairs, zero differences, and non-destructive
    IQR outlier detection.
  - Effect sizes matched to paired tests:
      * Cohen's d_z and Hedges' g_z for Paired t-test (NEVER independent Cohen's d)
      * Matched-Pairs Rank-Biserial Correlation r_rb for Wilcoxon Signed-Rank
      * Kendall's W for Friedman Omnibus Test
  - Inferential tests: Paired t-test, Wilcoxon Signed-Rank Test, Friedman Test.
  - Multiple comparison adjustments: Holm-Bonferroni (step-down) & Bonferroni
    implemented in pure NumPy/Python (zero external statsmodels dependency).
  - Provisional GVHD policy support (STAT-POL-01): dual sensitivity analysis
    for failed tasks (all completed vs successful-only) and outliers (with vs
    without flagged outliers), plus strict min_paired_n >= 5 guard.
"""

from __future__ import annotations

from dataclasses import asdict, dataclass
import math
from typing import Any, Dict, List, Optional, Sequence, Tuple

import numpy as np
import pandas as pd
from scipy import stats


VALID_ALTERNATIVES = frozenset({"two-sided", "greater", "less"})
VALID_CORRECTIONS = frozenset({"holm", "bonferroni"})
VALID_FAILED_TASK_POLICIES = frozenset({"all_completed", "successful_only", "dual_sensitivity"})
VALID_OUTLIER_METHODS = frozenset({"iqr_3x", "iqr_1.5x"})


@dataclass(frozen=True)
class StatisticalPolicyConfig:
    """Provisional statistical analysis configuration awaiting GVHD sign-off (STAT-POL-01)."""

    alpha: float = 0.05
    alternative: str = "two-sided"
    ci_level: float = 0.95
    bootstrap_resamples: int = 2000
    random_seed: int = 20261210
    min_paired_n: int = 5
    normality_alpha: float = 0.05
    multiple_comparison_method: str = "holm"
    failed_task_policy: str = "dual_sensitivity"
    outlier_method: str = "iqr_3x"
    policy_status: str = "PROVISIONAL_PENDING_GVHD"
    gvhd_references: Tuple[str, ...] = ("STAT-POL-01",)

    def __post_init__(self) -> None:
        if not (0.0 < self.alpha < 1.0):
            raise ValueError(f"alpha must be in (0, 1); got {self.alpha!r}.")
        if not (0.0 < self.ci_level < 1.0):
            raise ValueError(f"ci_level must be in (0, 1); got {self.ci_level!r}.")
        if self.alternative not in VALID_ALTERNATIVES:
            raise ValueError(
                f"alternative must be one of {sorted(VALID_ALTERNATIVES)}."
            )
        if self.multiple_comparison_method not in VALID_CORRECTIONS:
            raise ValueError(
                f"multiple_comparison_method must be one of {sorted(VALID_CORRECTIONS)}."
            )
        if self.failed_task_policy not in VALID_FAILED_TASK_POLICIES:
            raise ValueError(
                f"failed_task_policy must be one of {sorted(VALID_FAILED_TASK_POLICIES)}."
            )
        if self.outlier_method not in VALID_OUTLIER_METHODS:
            raise ValueError(
                f"outlier_method must be one of {sorted(VALID_OUTLIER_METHODS)}."
            )
        if self.min_paired_n < 2:
            raise ValueError("min_paired_n must be >= 2.")
        if self.bootstrap_resamples < 100:
            raise ValueError("bootstrap_resamples must be >= 100.")

    def policy_metadata(self) -> Dict[str, Any]:
        return {
            **asdict(self),
            "notes": (
                "alpha, alternative, min_paired_n, Holm-Bonferroni adjustment, "
                "failed_task_policy, and outlier_method are PROVISIONAL pending "
                "formal GVHD approval of STAT-POL-01."
            ),
        }


def _clean_numeric_array(values: Sequence[Any]) -> Tuple[np.ndarray, int]:
    cleaned: List[float] = []
    missing = 0
    for v in values:
        if v is None or isinstance(v, bool):
            missing += 1
            continue
        try:
            f = float(v)
        except (TypeError, ValueError):
            missing += 1
            continue
        if math.isnan(f) or math.isinf(f):
            missing += 1
            continue
        cleaned.append(f)
    return np.array(cleaned, dtype=float), missing


def descriptive_statistics(
    values: Sequence[Any],
    *,
    ci_level: float = 0.95,
    bootstrap_resamples: int = 2000,
    random_seed: int = 20261210,
) -> Dict[str, Any]:
    """Compute Mean, SD (ddof=1), Median, IQR, Student-t CI, and deterministic Bootstrap CI."""
    arr, n_missing = _clean_numeric_array(values)
    n = int(len(arr))

    if n == 0:
        return {
            "n": 0,
            "n_missing": n_missing,
            "mean": None,
            "sd": None,
            "se": None,
            "median": None,
            "q1": None,
            "q3": None,
            "iqr": None,
            "min": None,
            "max": None,
            "ci_level": ci_level,
            "ci_t": None,
            "ci_bootstrap": None,
        }

    mean_val = float(np.mean(arr))
    median_val = float(np.median(arr))
    q1 = float(np.percentile(arr, 25))
    q3 = float(np.percentile(arr, 75))
    iqr = float(q3 - q1)
    min_val = float(np.min(arr))
    max_val = float(np.max(arr))

    if n >= 2:
        sd_val: Optional[float] = float(np.std(arr, ddof=1))
        se_val: Optional[float] = float(sd_val / math.sqrt(n))
        if sd_val == 0.0:
            ci_t: Optional[Tuple[float, float]] = (mean_val, mean_val)
            ci_boot: Optional[Tuple[float, float]] = (mean_val, mean_val)
        else:
            t_crit = float(stats.t.ppf(0.5 + ci_level / 2.0, df=n - 1))
            margin = t_crit * se_val
            ci_t = (float(mean_val - margin), float(mean_val + margin))

            rng = np.random.default_rng(random_seed)
            idx = rng.integers(0, n, size=(bootstrap_resamples, n))
            boot_means = np.mean(arr[idx], axis=1)
            alpha_half = (1.0 - ci_level) / 2.0
            ci_boot = (
                float(np.quantile(boot_means, alpha_half)),
                float(np.quantile(boot_means, 1.0 - alpha_half)),
            )
    else:
        sd_val = None
        se_val = None
        ci_t = None
        ci_boot = None

    return {
        "n": n,
        "n_missing": n_missing,
        "mean": mean_val,
        "sd": sd_val,
        "se": se_val,
        "median": median_val,
        "q1": q1,
        "q3": q3,
        "iqr": iqr,
        "min": min_val,
        "max": max_val,
        "ci_level": ci_level,
        "ci_t": ci_t,
        "ci_bootstrap": ci_boot,
    }


def detect_outliers_iqr(
    values: Sequence[Any],
    *,
    method: str = "iqr_3x",
) -> Dict[str, Any]:
    """Non-destructive IQR outlier flagging (STAT-POL-01)."""
    if method not in VALID_OUTLIER_METHODS:
        raise ValueError(f"method must be one of {sorted(VALID_OUTLIER_METHODS)}.")
    multiplier = 3.0 if method == "iqr_3x" else 1.5
    arr, _ = _clean_numeric_array(values)
    if len(arr) < 4:
        return {
            "method": method,
            "multiplier": multiplier,
            "lower_fence": None,
            "upper_fence": None,
            "outlier_indices": [],
            "outlier_values": [],
            "outlier_count": 0,
        }

    q1 = float(np.percentile(arr, 25))
    q3 = float(np.percentile(arr, 75))
    iqr = q3 - q1
    lower = float(q1 - multiplier * iqr)
    upper = float(q3 + multiplier * iqr)

    outlier_indices: List[int] = []
    outlier_values: List[float] = []
    for i, raw in enumerate(values):
        try:
            f = float(raw)
        except (TypeError, ValueError):
            continue
        if math.isnan(f) or math.isinf(f):
            continue
        if f < lower or f > upper:
            outlier_indices.append(i)
            outlier_values.append(f)

    return {
        "method": method,
        "multiplier": multiplier,
        "lower_fence": lower,
        "upper_fence": upper,
        "outlier_indices": outlier_indices,
        "outlier_values": outlier_values,
        "outlier_count": int(len(outlier_indices)),
    }


def shapiro_wilk_on_differences(
    differences: Sequence[float],
    *,
    alpha: float = 0.05,
) -> Dict[str, Any]:
    """Check normality of paired differences d_i = x_A - x_B via Shapiro-Wilk."""
    arr, _ = _clean_numeric_array(differences)
    n = int(len(arr))
    if n < 3:
        return {
            "status": "INSUFFICIENT_SAMPLE",
            "n": n,
            "statistic": None,
            "p_value": None,
            "is_normal": False,
        }
    if float(np.ptp(arr)) == 0.0:
        return {
            "status": "ZERO_VARIANCE",
            "n": n,
            "statistic": None,
            "p_value": None,
            "is_normal": False,
        }

    stat, p_val = stats.shapiro(arr)
    p_float = float(p_val)
    return {
        "status": "OK",
        "n": n,
        "statistic": float(stat),
        "p_value": p_float,
        "is_normal": bool(p_float >= alpha),
    }


def cohens_dz_paired(differences: Sequence[float]) -> Dict[str, Any]:
    """Compute paired Cohen's d_z = mean(d) / sd(d) and small-sample Hedges' g_z.

    Never uses independent-samples pooled SD.
    """
    arr, _ = _clean_numeric_array(differences)
    n = int(len(arr))
    if n < 2:
        return {
            "effect_size_type": "cohens_dz_paired",
            "cohens_dz": None,
            "hedges_gz": None,
            "n": n,
            "status": "INSUFFICIENT_SAMPLE",
        }

    sd_d = float(np.std(arr, ddof=1))
    mean_d = float(np.mean(arr))
    if sd_d == 0.0:
        return {
            "effect_size_type": "cohens_dz_paired",
            "cohens_dz": 0.0 if mean_d == 0.0 else None,
            "hedges_gz": 0.0 if mean_d == 0.0 else None,
            "n": n,
            "status": "ZERO_VARIANCE",
        }

    dz = float(mean_d / sd_d)
    df = n - 1
    if df >= 2:
        # Exact small-sample bias correction J(df) ~= 1 - 3 / (4*df - 1)
        j_factor = 1.0 - (3.0 / (4.0 * df - 1.0))
        gz: Optional[float] = float(dz * j_factor)
    else:
        gz = None

    return {
        "effect_size_type": "cohens_dz_paired",
        "cohens_dz": dz,
        "hedges_gz": gz,
        "n": n,
        "status": "OK",
    }


def rank_biserial_paired(differences: Sequence[float]) -> Dict[str, Any]:
    """Compute matched-pairs Rank-Biserial Correlation r_rb = (W+ - W-) / (W+ + W-).

    Follows Kerby (2014) simple difference formula; bounded strictly in [-1, +1].
    """
    arr, _ = _clean_numeric_array(differences)
    nonzero = arr[arr != 0.0]
    n_nonzero = int(len(nonzero))
    if n_nonzero == 0:
        return {
            "effect_size_type": "rank_biserial_paired",
            "rank_biserial_r": None,
            "w_plus": 0.0,
            "w_minus": 0.0,
            "n_effective_nonzero": 0,
            "status": "ALL_ZERO_DIFFERENCES",
        }

    ranks = stats.rankdata(np.abs(nonzero), method="average")
    w_plus = float(np.sum(ranks[nonzero > 0.0]))
    w_minus = float(np.sum(ranks[nonzero < 0.0]))
    total_w = w_plus + w_minus
    r_rb = float((w_plus - w_minus) / total_w) if total_w > 0.0 else 0.0
    r_rb = float(min(1.0, max(-1.0, r_rb)))

    return {
        "effect_size_type": "rank_biserial_paired",
        "rank_biserial_r": r_rb,
        "w_plus": w_plus,
        "w_minus": w_minus,
        "n_effective_nonzero": n_nonzero,
        "status": "OK",
    }


def paired_t_test(
    x_a: Sequence[float],
    x_b: Sequence[float],
    *,
    config: Optional[StatisticalPolicyConfig] = None,
) -> Dict[str, Any]:
    """Run paired t-test with Shapiro-Wilk assumption check and paired Cohen's d_z."""
    cfg = config or StatisticalPolicyConfig()
    if len(x_a) != len(x_b):
        raise ValueError(f"Paired arrays must have equal length; got {len(x_a)} and {len(x_b)}.")

    # Drop any pair with missing/non-finite value on either side
    paired_a: List[float] = []
    paired_b: List[float] = []
    for a, b in zip(x_a, x_b):
        if a is None or b is None or isinstance(a, bool) or isinstance(b, bool):
            continue
        fa, fb = float(a), float(b)
        if math.isnan(fa) or math.isnan(fb) or math.isinf(fa) or math.isinf(fb):
            continue
        paired_a.append(fa)
        paired_b.append(fb)

    arr_a = np.array(paired_a, dtype=float)
    arr_b = np.array(paired_b, dtype=float)
    n = int(len(arr_a))
    diffs = arr_a - arr_b
    n_zero_diffs = int(np.sum(diffs == 0.0))

    diff_desc = descriptive_statistics(
        diffs,
        ci_level=cfg.ci_level,
        bootstrap_resamples=cfg.bootstrap_resamples,
        random_seed=cfg.random_seed,
    )
    normality = shapiro_wilk_on_differences(diffs, alpha=cfg.normality_alpha)
    effect = cohens_dz_paired(diffs)

    if n < cfg.min_paired_n:
        return {
            "test": "paired_t_test",
            "status": "INSUFFICIENT_SAMPLE",
            "n_pairs": n,
            "df": n - 1 if n >= 1 else None,
            "n_zero_differences": n_zero_diffs,
            "t_statistic": None,
            "p_value": None,
            "significant_unadjusted": None,
            "mean_diff": diff_desc["mean"],
            "sd_diff": diff_desc["sd"],
            "ci_diff_t": diff_desc["ci_t"],
            "normality_check": normality,
            "effect_size": effect,
            "policy_metadata": cfg.policy_metadata(),
        }

    if float(np.std(diffs, ddof=1)) == 0.0:
        return {
            "test": "paired_t_test",
            "status": "ZERO_VARIANCE",
            "n_pairs": n,
            "df": n - 1,
            "n_zero_differences": n_zero_diffs,
            "t_statistic": 0.0 if float(np.mean(diffs)) == 0.0 else None,
            "p_value": 1.0 if float(np.mean(diffs)) == 0.0 else None,
            "significant_unadjusted": False if float(np.mean(diffs)) == 0.0 else None,
            "mean_diff": diff_desc["mean"],
            "sd_diff": 0.0,
            "ci_diff_t": diff_desc["ci_t"],
            "normality_check": normality,
            "effect_size": effect,
            "policy_metadata": cfg.policy_metadata(),
        }

    res = stats.ttest_rel(arr_a, arr_b, alternative=cfg.alternative)
    p_val = float(res.pvalue)
    return {
        "test": "paired_t_test",
        "status": "OK",
        "n_pairs": n,
        "df": n - 1,
        "n_zero_differences": n_zero_diffs,
        "t_statistic": float(res.statistic),
        "p_value": p_val,
        "significant_unadjusted": bool(p_val < cfg.alpha),
        "mean_diff": diff_desc["mean"],
        "sd_diff": diff_desc["sd"],
        "ci_diff_t": diff_desc["ci_t"],
        "normality_check": normality,
        "effect_size": effect,
        "policy_metadata": cfg.policy_metadata(),
    }


def wilcoxon_signed_rank_test(
    x_a: Sequence[float],
    x_b: Sequence[float],
    *,
    config: Optional[StatisticalPolicyConfig] = None,
) -> Dict[str, Any]:
    """Run Wilcoxon Signed-Rank Test with Rank-Biserial r_rb and strict small-N guard."""
    cfg = config or StatisticalPolicyConfig()
    if len(x_a) != len(x_b):
        raise ValueError(f"Paired arrays must have equal length; got {len(x_a)} and {len(x_b)}.")

    paired_a: List[float] = []
    paired_b: List[float] = []
    for a, b in zip(x_a, x_b):
        if a is None or b is None or isinstance(a, bool) or isinstance(b, bool):
            continue
        fa, fb = float(a), float(b)
        if math.isnan(fa) or math.isnan(fb) or math.isinf(fa) or math.isinf(fb):
            continue
        paired_a.append(fa)
        paired_b.append(fb)

    arr_a = np.array(paired_a, dtype=float)
    arr_b = np.array(paired_b, dtype=float)
    n = int(len(arr_a))
    diffs = arr_a - arr_b
    n_zero_diffs = int(np.sum(diffs == 0.0))
    n_effective = int(n - n_zero_diffs)

    diff_desc = descriptive_statistics(
        diffs,
        ci_level=cfg.ci_level,
        bootstrap_resamples=cfg.bootstrap_resamples,
        random_seed=cfg.random_seed,
    )
    effect = rank_biserial_paired(diffs)

    if n_effective == 0:
        return {
            "test": "wilcoxon_signed_rank",
            "status": "ALL_ZERO_DIFFERENCES",
            "n_pairs": n,
            "n_zero_differences": n_zero_diffs,
            "n_effective_nonzero": 0,
            "w_statistic": None,
            "p_value": None,
            "significant_unadjusted": None,
            "median_diff": diff_desc["median"],
            "iqr_diff": diff_desc["iqr"],
            "effect_size": effect,
            "policy_metadata": cfg.policy_metadata(),
        }

    if n_effective < cfg.min_paired_n:
        return {
            "test": "wilcoxon_signed_rank",
            "status": "INSUFFICIENT_SAMPLE",
            "n_pairs": n,
            "n_zero_differences": n_zero_diffs,
            "n_effective_nonzero": n_effective,
            "w_statistic": None,
            "p_value": None,
            "significant_unadjusted": None,
            "median_diff": diff_desc["median"],
            "iqr_diff": diff_desc["iqr"],
            "effect_size": effect,
            "policy_metadata": cfg.policy_metadata(),
        }

    res = stats.wilcoxon(
        arr_a,
        arr_b,
        zero_method="wilcox",
        alternative=cfg.alternative,
    )
    p_val = float(res.pvalue)
    return {
        "test": "wilcoxon_signed_rank",
        "status": "OK",
        "n_pairs": n,
        "n_zero_differences": n_zero_diffs,
        "n_effective_nonzero": n_effective,
        "w_statistic": float(res.statistic),
        "p_value": p_val,
        "significant_unadjusted": bool(p_val < cfg.alpha),
        "median_diff": diff_desc["median"],
        "iqr_diff": diff_desc["iqr"],
        "effect_size": effect,
        "policy_metadata": cfg.policy_metadata(),
    }


def holm_bonferroni_adjust(
    p_values: Sequence[Optional[float]],
    *,
    alpha: float = 0.05,
) -> List[Dict[str, Any]]:
    """Exact step-down Holm-Bonferroni adjustment preserving original indices.

    None / NaN entries are excluded from the family size m and stay None.
    """
    valid_items: List[Tuple[int, float]] = []
    for i, p in enumerate(p_values):
        if p is None:
            continue
        fp = float(p)
        if math.isnan(fp) or math.isinf(fp):
            continue
        if not (0.0 <= fp <= 1.0):
            raise ValueError(f"p-value must be in [0, 1]; got {fp!r} at index {i}.")
        valid_items.append((i, fp))

    m = len(valid_items)
    adjusted: List[Optional[float]] = [None] * len(p_values)

    if m > 0:
        valid_items.sort(key=lambda item: item[1])
        running_max = 0.0
        for rank_idx, (orig_idx, p_val) in enumerate(valid_items):
            candidate = (m - rank_idx) * p_val
            running_max = max(running_max, candidate)
            adjusted[orig_idx] = float(min(1.0, running_max))

    output: List[Dict[str, Any]] = []
    for i, raw_p in enumerate(p_values):
        adj_p = adjusted[i]
        output.append(
            {
                "index": i,
                "p_raw": None if raw_p is None or math.isnan(float(raw_p)) else float(raw_p),
                "p_adjusted": adj_p,
                "significant_adjusted": (adj_p < alpha) if adj_p is not None else None,
                "method": "holm",
                "m_tests": m,
            }
        )
    return output


def bonferroni_adjust(
    p_values: Sequence[Optional[float]],
    *,
    alpha: float = 0.05,
) -> List[Dict[str, Any]]:
    """Standard Bonferroni adjustment preserving original indices."""
    valid_indices = [
        i
        for i, p in enumerate(p_values)
        if p is not None and not math.isnan(float(p)) and not math.isinf(float(p))
    ]
    m = len(valid_indices)
    output: List[Dict[str, Any]] = []
    for i, raw_p in enumerate(p_values):
        if i in valid_indices:
            fp = float(raw_p)  # type: ignore[arg-type]
            if not (0.0 <= fp <= 1.0):
                raise ValueError(f"p-value must be in [0, 1]; got {fp!r} at index {i}.")
            adj_p: Optional[float] = float(min(1.0, fp * m))
        else:
            fp = None  # type: ignore[assignment]
            adj_p = None
        output.append(
            {
                "index": i,
                "p_raw": fp,
                "p_adjusted": adj_p,
                "significant_adjusted": (adj_p < alpha) if adj_p is not None else None,
                "method": "bonferroni",
                "m_tests": m,
            }
        )
    return output


def align_paired_conditions(
    df: pd.DataFrame,
    *,
    participant_col: str,
    condition_col: str,
    value_col: str,
    cond_a: str,
    cond_b: str,
    agg: str = "mean",
) -> Dict[str, Any]:
    """Aggregate per (Participant, Condition) and strictly inner-join on Participant."""
    if agg not in {"mean", "median"}:
        raise ValueError("agg must be 'mean' or 'median'.")

    work = df[[participant_col, condition_col, value_col]].copy()
    work[participant_col] = work[participant_col].astype(str).str.strip()
    work[condition_col] = work[condition_col].astype(str).str.strip().str.upper()
    work[value_col] = pd.to_numeric(work[value_col], errors="coerce")
    work = work.dropna(subset=[participant_col, condition_col, value_col])

    target_a = cond_a.strip().upper()
    target_b = cond_b.strip().upper()
    sub = work.loc[work[condition_col].isin({target_a, target_b})]

    all_participants = sorted(sub[participant_col].unique().tolist())
    grouped = (
        sub.groupby([participant_col, condition_col], as_index=False)[value_col]
        .agg(agg)
    )
    pivoted = grouped.pivot(index=participant_col, columns=condition_col, values=value_col)

    for col in (target_a, target_b):
        if col not in pivoted.columns:
            pivoted[col] = np.nan

    complete = pivoted.dropna(subset=[target_a, target_b]).sort_index()
    complete_participants = complete.index.tolist()
    missing_participants = sorted(set(all_participants) - set(complete_participants))

    x_a = complete[target_a].to_numpy(dtype=float)
    x_b = complete[target_b].to_numpy(dtype=float)
    diffs = x_a - x_b

    return {
        "cond_a": target_a,
        "cond_b": target_b,
        "paired_participants": complete_participants,
        "missing_participants": missing_participants,
        "n_total_participants": int(len(all_participants)),
        "n_complete_pairs": int(len(complete_participants)),
        "n_missing_pairs": int(len(missing_participants)),
        "n_zero_differences": int(np.sum(diffs == 0.0)),
        "n_effective_nonzero": int(np.sum(diffs != 0.0)),
        "x_a": x_a,
        "x_b": x_b,
        "differences": diffs,
    }


def friedman_omnibus_test(
    df: pd.DataFrame,
    *,
    participant_col: str,
    condition_col: str,
    value_col: str,
    conditions: Sequence[str],
    agg: str = "mean",
    config: Optional[StatisticalPolicyConfig] = None,
) -> Dict[str, Any]:
    """Run non-parametric Friedman omnibus test and Kendall's W on complete cases."""
    cfg = config or StatisticalPolicyConfig()
    norm_conds = [c.strip().upper() for c in conditions]
    k = len(norm_conds)
    if k < 3:
        raise ValueError("Friedman omnibus test requires at least 3 conditions.")

    work = df[[participant_col, condition_col, value_col]].copy()
    work[participant_col] = work[participant_col].astype(str).str.strip()
    work[condition_col] = work[condition_col].astype(str).str.strip().str.upper()
    work[value_col] = pd.to_numeric(work[value_col], errors="coerce")
    work = work.dropna(subset=[participant_col, condition_col, value_col])
    sub = work.loc[work[condition_col].isin(set(norm_conds))]

    all_participants = sorted(sub[participant_col].unique().tolist())
    grouped = (
        sub.groupby([participant_col, condition_col], as_index=False)[value_col]
        .agg(agg)
    )
    pivoted = grouped.pivot(index=participant_col, columns=condition_col, values=value_col)
    for col in norm_conds:
        if col not in pivoted.columns:
            pivoted[col] = np.nan

    complete = pivoted.dropna(subset=norm_conds).sort_index()
    n_complete = int(len(complete))
    missing_participants = sorted(set(all_participants) - set(complete.index.tolist()))

    if n_complete < cfg.min_paired_n:
        return {
            "test": "friedman_omnibus",
            "status": "INSUFFICIENT_SAMPLE",
            "conditions": norm_conds,
            "n_total_participants": int(len(all_participants)),
            "n_complete_cases": n_complete,
            "missing_participants": missing_participants,
            "chi2_statistic": None,
            "df": k - 1,
            "p_value": None,
            "kendalls_w": None,
            "significant": None,
            "policy_metadata": cfg.policy_metadata(),
        }

    arrays = [complete[c].to_numpy(dtype=float) for c in norm_conds]
    # Check if every participant has identical values across all conditions (all ties)
    if all(np.allclose(arrays[0], a) for a in arrays[1:]):
        return {
            "test": "friedman_omnibus",
            "status": "ALL_IDENTICAL_CONDITIONS",
            "conditions": norm_conds,
            "n_total_participants": int(len(all_participants)),
            "n_complete_cases": n_complete,
            "missing_participants": missing_participants,
            "chi2_statistic": 0.0,
            "df": k - 1,
            "p_value": 1.0,
            "kendalls_w": 0.0,
            "significant": False,
            "policy_metadata": cfg.policy_metadata(),
        }

    stat, p_val = stats.friedmanchisquare(*arrays)
    chi2 = float(stat)
    kendalls_w = float(min(1.0, max(0.0, chi2 / (n_complete * (k - 1)))))
    p_float = float(p_val)

    return {
        "test": "friedman_omnibus",
        "status": "OK",
        "conditions": norm_conds,
        "n_total_participants": int(len(all_participants)),
        "n_complete_cases": n_complete,
        "missing_participants": missing_participants,
        "chi2_statistic": chi2,
        "df": k - 1,
        "p_value": p_float,
        "kendalls_w": kendalls_w,
        "significant": bool(p_float < cfg.alpha),
        "policy_metadata": cfg.policy_metadata(),
    }


def _run_repeated_measures_core(
    df: pd.DataFrame,
    *,
    participant_col: str,
    condition_col: str,
    value_col: str,
    conditions: Sequence[str],
    pairs: Sequence[Tuple[str, str]],
    agg: str,
    cfg: StatisticalPolicyConfig,
) -> Dict[str, Any]:
    norm_conds = [c.strip().upper() for c in conditions]
    work = df[[participant_col, condition_col, value_col]].copy()
    work[participant_col] = work[participant_col].astype(str).str.strip()
    work[condition_col] = work[condition_col].astype(str).str.strip().str.upper()
    work[value_col] = pd.to_numeric(work[value_col], errors="coerce")

    invalid_rows = int(work[value_col].isna().sum())
    work = work.dropna(subset=[participant_col, condition_col, value_col])

    # Participant-level aggregation per condition avoids pseudo-replication
    participant_cond = (
        work.groupby([participant_col, condition_col], as_index=False)[value_col]
        .agg(agg)
    )

    descriptives: Dict[str, Dict[str, Any]] = {}
    outlier_reports: Dict[str, Dict[str, Any]] = {}
    for cond in norm_conds:
        vals = participant_cond.loc[
            participant_cond[condition_col] == cond, value_col
        ].tolist()
        descriptives[cond] = descriptive_statistics(
            vals,
            ci_level=cfg.ci_level,
            bootstrap_resamples=cfg.bootstrap_resamples,
            random_seed=cfg.random_seed,
        )
        outlier_reports[cond] = detect_outliers_iqr(vals, method=cfg.outlier_method)

    omnibus = (
        friedman_omnibus_test(
            work,
            participant_col=participant_col,
            condition_col=condition_col,
            value_col=value_col,
            conditions=norm_conds,
            agg=agg,
            config=cfg,
        )
        if len(norm_conds) >= 3
        else None
    )

    pairwise_results: List[Dict[str, Any]] = []
    t_pvals: List[Optional[float]] = []
    w_pvals: List[Optional[float]] = []

    for cond_a, cond_b in pairs:
        aligned = align_paired_conditions(
            work,
            participant_col=participant_col,
            condition_col=condition_col,
            value_col=value_col,
            cond_a=cond_a,
            cond_b=cond_b,
            agg=agg,
        )
        t_res = paired_t_test(aligned["x_a"], aligned["x_b"], config=cfg)
        w_res = wilcoxon_signed_rank_test(aligned["x_a"], aligned["x_b"], config=cfg)
        recommended = (
            "paired_t_test"
            if t_res["normality_check"].get("is_normal") is True
            else "wilcoxon_signed_rank"
        )
        t_pvals.append(t_res["p_value"])
        w_pvals.append(w_res["p_value"])
        pairwise_results.append(
            {
                "pair": f"{aligned['cond_a']}_vs_{aligned['cond_b']}",
                "cond_a": aligned["cond_a"],
                "cond_b": aligned["cond_b"],
                "n_total_participants": aligned["n_total_participants"],
                "n_complete_pairs": aligned["n_complete_pairs"],
                "n_missing_pairs": aligned["n_missing_pairs"],
                "missing_participants": aligned["missing_participants"],
                "n_zero_differences": aligned["n_zero_differences"],
                "n_effective_nonzero": aligned["n_effective_nonzero"],
                "recommended_test": recommended,
                "paired_t_test": t_res,
                "wilcoxon_signed_rank": w_res,
            }
        )

    adjust_fn = (
        holm_bonferroni_adjust
        if cfg.multiple_comparison_method == "holm"
        else bonferroni_adjust
    )
    t_adj = adjust_fn(t_pvals, alpha=cfg.alpha)
    w_adj = adjust_fn(w_pvals, alpha=cfg.alpha)

    for idx, entry in enumerate(pairwise_results):
        entry["paired_t_test"]["p_adjusted"] = t_adj[idx]["p_adjusted"]
        entry["paired_t_test"]["significant_adjusted"] = t_adj[idx]["significant_adjusted"]
        entry["paired_t_test"]["adjustment_method"] = t_adj[idx]["method"]

        entry["wilcoxon_signed_rank"]["p_adjusted"] = w_adj[idx]["p_adjusted"]
        entry["wilcoxon_signed_rank"]["significant_adjusted"] = w_adj[idx]["significant_adjusted"]
        entry["wilcoxon_signed_rank"]["adjustment_method"] = w_adj[idx]["method"]

    return {
        "invalid_numeric_rows_excluded": invalid_rows,
        "descriptives": descriptives,
        "outliers": outlier_reports,
        "omnibus_friedman": omnibus,
        "pairwise": pairwise_results,
    }


def compare_repeated_measures(
    df: pd.DataFrame,
    *,
    participant_col: str = "ParticipantCode",
    condition_col: str = "DashboardCondition",
    value_col: str = "DurationMs",
    conditions: Sequence[str] = ("D0", "D1", "D2_OFF", "D2_ON"),
    pairs: Optional[Sequence[Tuple[str, str]]] = None,
    agg: str = "mean",
    success_col: Optional[str] = None,
    config: Optional[StatisticalPolicyConfig] = None,
) -> Dict[str, Any]:
    """Full repeated-measures analysis with failed-task & outlier sensitivity checks."""
    cfg = config or StatisticalPolicyConfig()
    norm_conds = [c.strip().upper() for c in conditions]

    if pairs is None:
        resolved_pairs: List[Tuple[str, str]] = [
            (norm_conds[i], norm_conds[j])
            for i in range(len(norm_conds))
            for j in range(i + 1, len(norm_conds))
        ]
    else:
        resolved_pairs = [(a.strip().upper(), b.strip().upper()) for a, b in pairs]

    # Optionally restrict primary analysis if policy is 'successful_only'
    primary_df = df.copy()
    failed_task_count = 0
    if success_col and success_col in df.columns:
        succ_mask = df[success_col].map(
            lambda v: v is True or str(v).strip().lower() in {"true", "1", "yes"}
        )
        failed_task_count = int((~succ_mask).sum())
        if cfg.failed_task_policy == "successful_only":
            primary_df = df.loc[succ_mask].copy()

    primary = _run_repeated_measures_core(
        primary_df,
        participant_col=participant_col,
        condition_col=condition_col,
        value_col=value_col,
        conditions=norm_conds,
        pairs=resolved_pairs,
        agg=agg,
        cfg=cfg,
    )

    sensitivity: Dict[str, Any] = {}

    # Failed-task sensitivity analysis (STAT-POL-01 dual reporting)
    if (
        cfg.failed_task_policy == "dual_sensitivity"
        and success_col
        and success_col in df.columns
        and failed_task_count > 0
    ):
        succ_mask = df[success_col].map(
            lambda v: v is True or str(v).strip().lower() in {"true", "1", "yes"}
        )
        sensitivity["successful_tasks_only"] = _run_repeated_measures_core(
            df.loc[succ_mask].copy(),
            participant_col=participant_col,
            condition_col=condition_col,
            value_col=value_col,
            conditions=norm_conds,
            pairs=resolved_pairs,
            agg=agg,
            cfg=cfg,
        )

    # Outlier sensitivity analysis (non-destructive re-run excluding flagged participant-condition values)
    flagged_participants = set()
    work_pc = primary_df[[participant_col, condition_col, value_col]].copy()
    work_pc[participant_col] = work_pc[participant_col].astype(str).str.strip()
    work_pc[condition_col] = work_pc[condition_col].astype(str).str.strip().str.upper()
    work_pc[value_col] = pd.to_numeric(work_pc[value_col], errors="coerce")
    work_pc = work_pc.dropna(subset=[participant_col, condition_col, value_col])
    pc_agg = work_pc.groupby([participant_col, condition_col], as_index=False)[value_col].agg(agg)

    for cond in norm_conds:
        sub = pc_agg.loc[pc_agg[condition_col] == cond].reset_index(drop=True)
        out = detect_outliers_iqr(sub[value_col].tolist(), method=cfg.outlier_method)
        for idx in out["outlier_indices"]:
            flagged_participants.add(str(sub.loc[idx, participant_col]))

    if flagged_participants:
        no_out_df = primary_df.loc[
            ~primary_df[participant_col].astype(str).str.strip().isin(flagged_participants)
        ].copy()
        sensitivity["without_flagged_outliers"] = {
            "flagged_participants": sorted(flagged_participants),
            "analysis": _run_repeated_measures_core(
                no_out_df,
                participant_col=participant_col,
                condition_col=condition_col,
                value_col=value_col,
                conditions=norm_conds,
                pairs=resolved_pairs,
                agg=agg,
                cfg=cfg,
            ),
        }

    return {
        "metric": value_col,
        "conditions": norm_conds,
        "failed_task_count_observed": failed_task_count,
        "primary": primary,
        "sensitivity": sensitivity,
        "policy_metadata": cfg.policy_metadata(),
    }


def mcnemar_paired_binary_test(
    cond_a_success: Sequence[Any],
    cond_b_success: Sequence[Any],
    exact_threshold: int = 25,
) -> Dict[str, Any]:
    """
    Phase 2.5 Paired Binary Comparison (McNemar's test) for repeated-measures Task Success Rate.
    Uses exact two-sided binomial test on discordant pairs (b, c) when b + c < exact_threshold,
    and continuity-corrected chi-square otherwise.
    """
    a_arr = [1 if bool(x) else 0 for x in cond_a_success]
    b_arr = [1 if bool(x) else 0 for x in cond_b_success]
    if len(a_arr) != len(b_arr):
        raise ValueError("Paired binary sequences must have equal length.")

    n = len(a_arr)
    n11 = sum(1 for a, b in zip(a_arr, b_arr) if a == 1 and b == 1)
    n10 = sum(1 for a, b in zip(a_arr, b_arr) if a == 1 and b == 0)  # A pass, B fail
    n01 = sum(1 for a, b in zip(a_arr, b_arr) if a == 0 and b == 1)  # A fail, B pass
    n00 = sum(1 for a, b in zip(a_arr, b_arr) if a == 0 and b == 0)

    discordant = n10 + n01
    if discordant == 0:
        return {
            "n_pairs": n,
            "n11_both_pass": n11,
            "n10_a_only": n10,
            "n01_b_only": n01,
            "n00_both_fail": n00,
            "discordant_pairs": 0,
            "method": "exact_binomial",
            "statistic": 0.0,
            "p_value": 1.0,
            "rate_a": round(sum(a_arr) / n, 4) if n > 0 else None,
            "rate_b": round(sum(b_arr) / n, 4) if n > 0 else None,
        }

    if discordant < exact_threshold:
        res = stats.binomtest(min(n10, n01), n=discordant, p=0.5, alternative="two-sided")
        method = "exact_binomial"
        stat_val = float(min(n10, n01))
        p_val = float(res.pvalue)
    else:
        chi2 = ((abs(n10 - n01) - 1.0) ** 2) / float(discordant)
        method = "chi2_continuity_corrected"
        stat_val = float(chi2)
        p_val = float(stats.chi2.sf(chi2, df=1))

    return {
        "n_pairs": n,
        "n11_both_pass": n11,
        "n10_a_only": n10,
        "n01_b_only": n01,
        "n00_both_fail": n00,
        "discordant_pairs": discordant,
        "method": method,
        "statistic": round(stat_val, 6),
        "p_value": round(p_val, 6),
        "rate_a": round(sum(a_arr) / n, 4) if n > 0 else None,
        "rate_b": round(sum(b_arr) / n, 4) if n > 0 else None,
    }


def apply_holm_to_recommended_tests(
    pairwise_entries: Sequence[Mapping[str, Any]],
    *,
    alpha: float = 0.05,
) -> List[Dict[str, Any]]:
    """
    Phase 4.4 (B2 / QD-5): Run Holm-Bonferroni strictly on the recommended_test p-value
    selected by Shapiro-Wilk for each planned comparison in a family.
    """
    raw_pvals: List[Optional[float]] = []
    chosen_tests: List[str] = []
    for entry in pairwise_entries:
        rec = str(entry.get("recommended_test", "wilcoxon_signed_rank"))
        chosen_tests.append(rec)
        test_block = entry.get(rec, {})
        raw_pvals.append(test_block.get("p_value") if isinstance(test_block, Mapping) else None)

    adjusted = holm_bonferroni_adjust(raw_pvals, alpha=alpha)
    out: List[Dict[str, Any]] = []
    for entry, rec_name, adj in zip(pairwise_entries, chosen_tests, adjusted):
        out.append(
            {
                "pair": entry.get("pair"),
                "recommended_test": rec_name,
                "p_raw": adj["p_raw"],
                "p_adjusted_holm": adj["p_adjusted"],
                "significant_holm": adj["significant_adjusted"],
            }
        )
    return out


def analyze_d2_carryover(
    df: pd.DataFrame,
    *,
    participant_col: str = "ParticipantCode",
    condition_col: str = "EvaluatedCondition",
    order_col: str = "D2ExplanationOrder",
    value_col: str = "TrustScore",
    alpha: float = 0.05,
) -> Dict[str, Any]:
    """
    Phase 4.4 (B2 / QD-3 FIX-02 / QD-5): Stratified D2_OFF vs D2_ON carryover analysis.
      1. Stratifies paired (D2_OFF vs D2_ON) by OFF_FIRST and ON_FIRST.
      2. Hills-Armitage sequence/carryover test on within-subject sums (OFF + ON) across
         OFF_FIRST vs ON_FIRST (Welch's t + Mann-Whitney U).
      3. Supplementary first-period between-subjects check: D2_OFF in OFF_FIRST vs D2_ON in ON_FIRST.
    """
    required = {participant_col, condition_col, order_col, value_col}
    if df.empty or not required.issubset(df.columns):
        return {"status": "INSUFFICIENT_DATA", "missing_columns": sorted(required - set(df.columns))}

    work = df[[participant_col, condition_col, order_col, value_col]].copy()
    work[participant_col] = work[participant_col].astype(str).str.strip()
    work[condition_col] = work[condition_col].astype(str).str.strip().str.upper()
    work[order_col] = work[order_col].astype(str).str.strip().str.upper()
    work[value_col] = pd.to_numeric(work[value_col], errors="coerce")
    work = work[work[condition_col].isin(["D2_OFF", "D2_ON"]) & work[order_col].isin(["OFF_FIRST", "ON_FIRST"])]
    work = work.dropna(subset=[value_col])

    piv = work.pivot_table(
        index=[participant_col, order_col],
        columns=condition_col,
        values=value_col,
        aggfunc="mean",
    ).reset_index()

    if "D2_OFF" not in piv.columns or "D2_ON" not in piv.columns:
        return {"status": "INSUFFICIENT_DATA", "reason": "Missing D2_OFF or D2_ON values."}

    complete = piv.dropna(subset=["D2_OFF", "D2_ON"]).copy()
    off_first = complete[complete[order_col] == "OFF_FIRST"]
    on_first = complete[complete[order_col] == "ON_FIRST"]

    def _two_sample(x: np.ndarray, y: np.ndarray) -> Dict[str, Any]:
        if len(x) < 2 or len(y) < 2:
            return {"status": "INSUFFICIENT_N", "n_a": int(len(x)), "n_b": int(len(y))}
        t_stat, t_p = stats.ttest_ind(x, y, equal_var=False)
        u_stat, u_p = stats.mannwhitneyu(x, y, alternative="two-sided")
        return {
            "status": "OK",
            "n_a": int(len(x)),
            "n_b": int(len(y)),
            "mean_a": float(np.mean(x)),
            "mean_b": float(np.mean(y)),
            "welch_t": float(t_stat) if not math.isnan(t_stat) else None,
            "welch_p": float(t_p) if not math.isnan(t_p) else None,
            "mann_whitney_u": float(u_stat),
            "mann_whitney_p": float(u_p),
        }

    # Hills-Armitage carryover (sequence) test on within-subject sums (OFF + ON)
    sums_off_first = (off_first["D2_OFF"] + off_first["D2_ON"]).to_numpy(dtype=float)
    sums_on_first = (on_first["D2_OFF"] + on_first["D2_ON"]).to_numpy(dtype=float)
    carryover_test = _two_sample(sums_off_first, sums_on_first)

    # Supplementary first-period pure comparison: D2_OFF (in OFF_FIRST) vs D2_ON (in ON_FIRST)
    first_period_test = _two_sample(
        off_first["D2_OFF"].to_numpy(dtype=float),
        on_first["D2_ON"].to_numpy(dtype=float),
    )

    carryover_detected = bool(
        carryover_test.get("status") == "OK"
        and (
            (carryover_test.get("welch_p") is not None and carryover_test["welch_p"] < alpha)
            or (carryover_test.get("mann_whitney_p") is not None and carryover_test["mann_whitney_p"] < alpha)
        )
    )

    return {
        "status": "OK",
        "metric": value_col,
        "alpha": alpha,
        "n_off_first": int(len(off_first)),
        "n_on_first": int(len(on_first)),
        "stratified_means": {
            "OFF_FIRST": {
                "D2_OFF": float(off_first["D2_OFF"].mean()) if len(off_first) else None,
                "D2_ON": float(off_first["D2_ON"].mean()) if len(off_first) else None,
            },
            "ON_FIRST": {
                "D2_OFF": float(on_first["D2_OFF"].mean()) if len(on_first) else None,
                "D2_ON": float(on_first["D2_ON"].mean()) if len(on_first) else None,
            },
        },
        "hills_armitage_sequence_test": carryover_test,
        "carryover_signal_detected": carryover_detected,
        "first_period_supplementary_off_vs_on": first_period_test,
    }


def compute_paired_power_and_mde(
    sd_diff: float,
    *,
    sample_sizes: Sequence[int] = (24, 36),
    alpha: float = 0.05,
    target_power: float = 0.80,
    observed_mean_diff: Optional[float] = None,
) -> Dict[str, Any]:
    """
    Phase 4.4 (B2 / QD-5): Analytical paired t-test Minimum Detectable Effect (MDE)
    and achieved power for N = 24, 36 using non-central t approximation.
    """
    if sd_diff <= 0 or math.isnan(sd_diff) or math.isinf(sd_diff):
        raise ValueError(f"sd_diff must be finite and > 0; got {sd_diff!r}.")

    z_beta = float(stats.norm.ppf(target_power))
    by_n: Dict[int, Dict[str, Any]] = {}
    for n in sample_sizes:
        if n < 2:
            continue
        t_crit = float(stats.t.ppf(1.0 - alpha / 2.0, df=n - 1))
        mde_dz = (t_crit + z_beta) / math.sqrt(n)
        mde_raw = mde_dz * sd_diff
        achieved_power: Optional[float] = None
        if observed_mean_diff is not None:
            ncp = abs(observed_mean_diff) / (sd_diff / math.sqrt(n))
            achieved_power = float(
                1.0
                - stats.nct.cdf(t_crit, df=n - 1, nc=ncp)
                + stats.nct.cdf(-t_crit, df=n - 1, nc=ncp)
            )
        by_n[int(n)] = {
            "n": int(n),
            "mde_cohens_dz": round(mde_dz, 4),
            "mde_raw_units": round(mde_raw, 4),
            "achieved_power": round(achieved_power, 4) if achieved_power is not None else None,
        }

    return {
        "alpha": alpha,
        "target_power": target_power,
        "sd_diff": sd_diff,
        "observed_mean_diff": observed_mean_diff,
        "by_sample_size": by_n,
    }


def evaluate_nasa_tlx_safety_margin(
    d2_on_values: Sequence[float],
    comparator_values: Sequence[float],
    *,
    margin: float = 5.0,
    alpha: float = 0.05,
) -> Dict[str, Any]:
    """
    Phase 4.4 (B2 / QD-5): Raw NASA-TLX cognitive load safety check against pre-registered
    margin Delta_TLX = +5.0 / 100 (upper 95% CI of (D2_ON - Comparator) < +5.0).
    """
    a = np.asarray(d2_on_values, dtype=float)
    b = np.asarray(comparator_values, dtype=float)
    if len(a) != len(b) or len(a) < 2:
        return {"status": "INSUFFICIENT_N", "n_pairs": int(min(len(a), len(b)))}

    diffs = a - b
    n = int(len(diffs))
    mean_diff = float(np.mean(diffs))
    sd_diff = float(np.std(diffs, ddof=1))
    se = sd_diff / math.sqrt(n)
    t_crit_two = float(stats.t.ppf(1.0 - alpha / 2.0, df=n - 1))
    ci_low = mean_diff - t_crit_two * se
    ci_high = mean_diff + t_crit_two * se

    # One-sided non-inferiority test H0: mean_diff >= +margin vs H1: mean_diff < +margin
    if se == 0.0:
        ni_p = 0.0 if mean_diff < margin else 1.0
    else:
        t_ni = (mean_diff - margin) / se
        ni_p = float(stats.t.cdf(t_ni, df=n - 1))

    return {
        "status": "OK",
        "n_pairs": n,
        "margin": margin,
        "mean_diff_d2on_minus_comp": round(mean_diff, 4),
        "sd_diff": round(sd_diff, 4),
        "ci_95": [round(ci_low, 4), round(ci_high, 4)],
        "non_inferiority_p_value": round(ni_p, 6),
        "safety_pass": bool(ci_high < margin),
    }
