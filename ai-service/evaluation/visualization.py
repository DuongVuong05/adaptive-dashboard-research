"""
Phase 2.6 Publication-Ready Visualization Module (`ai-service/evaluation/visualization.py`).
Generates non-interactive matplotlib PNG figures for D0/D1/D2_OFF/D2_ON comparisons
and A0/A1/A2/A3/RECENCY_AWARE/POPULARITY ablation studies.
"""

from __future__ import annotations

from pathlib import Path
from typing import Any, Dict, List, Optional

import pandas as pd


def plot_condition_metric_bars(
    condition_descriptives: Dict[str, Dict[str, Any]],
    title: str,
    ylabel: str,
    output_path: str | Path,
    condition_order: Optional[List[str]] = None,
) -> Path:
    """
    Plots mean metric values across conditions with 95% CI error bars (if available).
    """
    import matplotlib

    matplotlib.use("Agg")
    import matplotlib.pyplot as plt

    out = Path(output_path)
    out.parent.mkdir(parents=True, exist_ok=True)

    conds = condition_order or list(condition_descriptives.keys())
    labels: List[str] = []
    means: List[float] = []
    err_low: List[float] = []
    err_high: List[float] = []

    for c in conds:
        info = condition_descriptives.get(c)
        if not info or info.get("mean") is None:
            continue
        m = float(info["mean"])
        ci = info.get("ci_95_t") or info.get("ci_95_bootstrap")
        labels.append(c)
        means.append(m)
        if isinstance(ci, (list, tuple)) and len(ci) == 2 and ci[0] is not None and ci[1] is not None:
            err_low.append(max(0.0, m - float(ci[0])))
            err_high.append(max(0.0, float(ci[1]) - m))
        else:
            err_low.append(0.0)
            err_high.append(0.0)

    fig, ax = plt.subplots(figsize=(7.5, 4.5), dpi=150)
    if labels:
        x = range(len(labels))
        colors = ["#64748b", "#3b82f6", "#f59e0b", "#10b981"][: len(labels)]
        ax.bar(x, means, yerr=[err_low, err_high], capsize=5, color=colors, edgecolor="#0f172a", linewidth=0.7)
        ax.set_xticks(list(x))
        ax.set_xticklabels(labels, fontweight="bold")
        for idx, val in enumerate(means):
            ax.text(idx, val + (err_high[idx] * 1.05 if err_high[idx] > 0 else max(means) * 0.02), f"{val:.2f}", ha="center", va="bottom", fontsize=9)
    else:
        ax.text(0.5, 0.5, "No valid paired data available", ha="center", va="center", transform=ax.transAxes)

    ax.set_title(title, fontsize=11.5, fontweight="bold", pad=12)
    ax.set_ylabel(ylabel, fontsize=10)
    ax.grid(axis="y", linestyle="--", alpha=0.35)
    fig.tight_layout()
    fig.savefig(out)
    plt.close(fig)
    return out


def plot_ablation_ranking_bars(
    ablation_df: pd.DataFrame,
    metric_col: str,
    title: str,
    output_path: str | Path,
) -> Path:
    """
    Plots ranking quality (e.g., NDCG@5 or Precision@5) across ablation algorithms.
    """
    import matplotlib

    matplotlib.use("Agg")
    import matplotlib.pyplot as plt

    out = Path(output_path)
    out.parent.mkdir(parents=True, exist_ok=True)

    fig, ax = plt.subplots(figsize=(8.0, 4.5), dpi=150)
    if not ablation_df.empty and "AlgorithmCode" in ablation_df.columns and metric_col in ablation_df.columns:
        plot_df = ablation_df.dropna(subset=[metric_col]).copy()
        labels = plot_df["AlgorithmCode"].astype(str).tolist()
        vals = plot_df[metric_col].astype(float).tolist()
        x = range(len(labels))
        ax.bar(x, vals, color="#2563eb", edgecolor="#0f172a", linewidth=0.7)
        ax.set_xticks(list(x))
        ax.set_xticklabels(labels, fontweight="bold")
        ax.set_ylim(0.0, 1.05)
        for idx, val in enumerate(vals):
            ax.text(idx, val + 0.02, f"{val:.3f}", ha="center", va="bottom", fontsize=9)
    else:
        ax.text(0.5, 0.5, "No independent ground-truth ranking data", ha="center", va="center", transform=ax.transAxes)

    ax.set_title(title, fontsize=11.5, fontweight="bold", pad=12)
    ax.set_ylabel(metric_col, fontsize=10)
    ax.grid(axis="y", linestyle="--", alpha=0.35)
    fig.tight_layout()
    fig.savefig(out)
    plt.close(fig)
    return out
