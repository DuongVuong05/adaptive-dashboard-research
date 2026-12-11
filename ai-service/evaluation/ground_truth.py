"""
Phase 2.1 Independent Ground Truth Loader & Chronological Split (`ai-service/evaluation/ground_truth.py`).

Enforces scientific separation between ranking inputs (UserPreferences, Recommendations, Pinned Layouts)
and relevance ground truth (G-03 blinded expert rubric or strictly held-out future interactions).
"""

from __future__ import annotations

import hashlib
from pathlib import Path
from typing import Optional, Tuple

import pandas as pd

from .ranking_metrics import assert_independent_ground_truth

REQUIRED_GROUND_TRUTH_COLUMNS = {
    "RoleCode",
    "TaskCode",
    "WidgetCode",
    "GradedRelevance",
    "AnnotationSource",
}


def compute_file_sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def load_independent_ground_truth(
    csv_path: str | Path,
    expected_sha256: Optional[str] = None,
) -> Tuple[pd.DataFrame, str]:
    """
    Loads an independent ground-truth CSV, verifies required columns, enforces anti-leakage
    rules on AnnotationSource, and optionally verifies a pre-evaluation SHA-256 freeze hash.
    """
    path = Path(csv_path)
    if not path.exists():
        raise FileNotFoundError(f"Independent ground truth file not found: {path}")

    actual_hash = compute_file_sha256(path)
    if expected_sha256 and actual_hash.lower() != expected_sha256.strip().lower():
        raise ValueError(
            f"Ground truth SHA-256 mismatch! Expected {expected_sha256}, got {actual_hash}."
        )

    df = pd.read_csv(path)
    missing = REQUIRED_GROUND_TRUTH_COLUMNS - set(df.columns)
    if missing:
        raise ValueError(f"Ground truth CSV missing required columns: {sorted(missing)}")

    if not df.empty:
        assert_independent_ground_truth(df, source_col="AnnotationSource")

        rel_vals = pd.to_numeric(df["GradedRelevance"], errors="coerce")
        if rel_vals.isna().any() or ((rel_vals < 0) | (rel_vals > 3)).any():
            raise ValueError("GradedRelevance must be numeric values in [0, 3].")

        df["GradedRelevance"] = rel_vals.astype(int)
        df["IsRelevantBinary"] = (df["GradedRelevance"] >= 2).astype(int)

    return df, actual_hash


def split_interactions_by_user_chronological(
    interactions_df: pd.DataFrame,
    user_col: str = "UserId",
    time_col: str = "OccurredAt",
    train_ratio: float = 0.7,
) -> Tuple[pd.DataFrame, pd.DataFrame]:
    """
    Splits interaction logs chronologically within each user (no future-to-past leakage).
    Users with < 2 interactions stay strictly in the training split.
    """
    if not (0.0 < train_ratio < 1.0):
        raise ValueError("train_ratio must be strictly between 0 and 1.")

    if interactions_df.empty:
        return interactions_df.copy(), interactions_df.copy()

    df = interactions_df.copy()
    df["_sort_ts"] = pd.to_datetime(df[time_col], utc=True, errors="coerce")
    df = df.sort_values([user_col, "_sort_ts"], kind="mergesort")

    train_parts = []
    test_parts = []
    for _, grp in df.groupby(user_col, sort=False):
        n = len(grp)
        if n < 2:
            train_parts.append(grp)
            continue
        split_idx = max(1, min(n - 1, int(n * train_ratio)))
        train_parts.append(grp.iloc[:split_idx])
        test_parts.append(grp.iloc[split_idx:])

    train_df = pd.concat(train_parts, ignore_index=True).drop(columns=["_sort_ts"]) if train_parts else df.iloc[0:0].drop(columns=["_sort_ts"])
    test_df = pd.concat(test_parts, ignore_index=True).drop(columns=["_sort_ts"]) if test_parts else df.iloc[0:0].drop(columns=["_sort_ts"])
    return train_df, test_df
