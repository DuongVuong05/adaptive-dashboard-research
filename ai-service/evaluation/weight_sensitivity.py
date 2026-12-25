"""
PHASE 4.4 — QD-2 PA-D Offline Weight Sensitivity & Canonical Determinism Engine.

Implements GVHD-approved QD-2 PA-D offline sensitivity analysis strictly on
frozen D2_LEARNING interactions + immutable R_E_snapshot:
  - W_BASE:    8 production signals + dwell bonus (>=3000ms, cap +0.9), C=10.0
  - W_CORE6:   6 core signals (SEARCH=0, RESIZE=0) + dwell bonus, C=10.0
  - W_UNIFORM: 8 signals uniform magnitude (VIEW=0.1, pos=1.0, HIDE=-1.0), dwell OFF, C=10.0
  - W_CAP20:   W_BASE weights + dwell bonus, normalization cap C=20.0 (scale sensitivity)

Verification Guarantees (V1a–V4):
  - qd2-canon-v1.0 canonical JSON + SHA-256 hash determinism (V1a)
  - Strict R_E_snapshot isolation (never mutates rawExplicitScore null -> 0.5 in snapshot)
  - Offline A3 replay S = 0.4R + 0.4I + 0.2E with E = 0.5 when rawExplicitScore is None
  - Saturation diagnostic: % of (Session, Widget) pairs with RawImplicitScore > 10.0
  - Rank agreement across variants: Kendall's tau-b & Top-4 Jaccard overlap
"""

from __future__ import annotations

from dataclasses import dataclass
import hashlib
import json
import math
from typing import Any, Dict, List, Mapping, Optional, Sequence, Tuple

import numpy as np
import pandas as pd
from scipy import stats


CANONICAL_VERSION = "qd2-canon-v1.0"
MAX_DWELL_MS = 300_000


@dataclass(frozen=True)
class WeightVariant:
    name: str
    weights: Mapping[str, float]
    dwell_bonus_enabled: bool
    norm_cap: float


W_BASE = WeightVariant(
    name="W_BASE",
    weights={
        "VIEW": 0.1,
        "CLICK": 1.0,
        "FILTER": 2.0,
        "SEARCH": 1.5,
        "PIN": 3.0,
        "MOVE": 1.0,
        "RESIZE": 1.0,
        "HIDE": -2.0,
    },
    dwell_bonus_enabled=True,
    norm_cap=10.0,
)

W_CORE6 = WeightVariant(
    name="W_CORE6",
    weights={
        "VIEW": 0.1,
        "CLICK": 1.0,
        "FILTER": 2.0,
        "SEARCH": 0.0,
        "PIN": 3.0,
        "MOVE": 1.0,
        "RESIZE": 0.0,
        "HIDE": -2.0,
    },
    dwell_bonus_enabled=True,
    norm_cap=10.0,
)

W_UNIFORM = WeightVariant(
    name="W_UNIFORM",
    weights={
        "VIEW": 0.1,
        "CLICK": 1.0,
        "FILTER": 1.0,
        "SEARCH": 1.0,
        "PIN": 1.0,
        "MOVE": 1.0,
        "RESIZE": 1.0,
        "HIDE": -1.0,
    },
    dwell_bonus_enabled=False,
    norm_cap=10.0,
)

W_CAP20 = WeightVariant(
    name="W_CAP20",
    weights=W_BASE.weights,
    dwell_bonus_enabled=True,
    norm_cap=20.0,
)

ALL_QD2_VARIANTS: Tuple[WeightVariant, ...] = (W_BASE, W_CORE6, W_UNIFORM, W_CAP20)


def _canonicalize_value(val: Any) -> Any:
    """Recursively normalize values for qd2-canon-v1.0 deterministic hashing."""
    if val is None or isinstance(val, (bool, str, int)):
        return val
    if isinstance(val, float):
        if math.isnan(val) or math.isinf(val):
            raise ValueError(f"Non-finite float not allowed in {CANONICAL_VERSION}: {val!r}")
        if val == 0.0:
            return 0.0  # Normalize -0.0 -> 0.0
        return round(val, 6)
    if isinstance(val, Mapping):
        return {str(k): _canonicalize_value(v) for k, v in sorted(val.items(), key=lambda kv: str(kv[0]))}
    if isinstance(val, (list, tuple)):
        return [_canonicalize_value(x) for x in val]
    return str(val)


def canonical_json_bytes(payload: Any) -> bytes:
    """Serialize payload according to qd2-canon-v1.0 (UTF-8, sorted keys, compact)."""
    normalized = _canonicalize_value(payload)
    text = json.dumps(normalized, sort_keys=True, separators=(",", ":"), ensure_ascii=False)
    return text.encode("utf-8")


def compute_qd2_canonical_sha256(payload: Any) -> str:
    """Compute SHA-256 hex digest over qd2-canon-v1.0 canonical bytes."""
    return hashlib.sha256(canonical_json_bytes(payload)).hexdigest()


def normalize_explicit_score(raw_explicit: Optional[float]) -> float:
    """Map rawExplicitScore in [-3, +3] to [0, 1]; None -> 0.5 (A3 rule, does not mutate snapshot)."""
    if raw_explicit is None or (isinstance(raw_explicit, float) and math.isnan(raw_explicit)):
        return 0.5
    clamped = max(-3.0, min(3.0, float(raw_explicit)))
    return (clamped + 3.0) / 6.0


def normalize_implicit_score(raw_implicit: float, norm_cap: float = 10.0) -> float:
    """Log-ratio normalization: min(1.0, log(1 + max(0, I)) / log(1 + C))."""
    pos = max(0.0, float(raw_implicit))
    return min(1.0, math.log1p(pos) / math.log1p(norm_cap))


def replay_implicit_scores(
    interactions: Sequence[Mapping[str, Any]],
    variant: WeightVariant,
    *,
    profile_frozen_at: Optional[pd.Timestamp] = None,
) -> Dict[str, float]:
    """Replay implicit scores per WidgetCode from chronological non-meta D2_LEARNING interactions."""
    scores: Dict[str, float] = {}
    for ev in interactions:
        if profile_frozen_at is not None and ev.get("OccurredAt") is not None:
            ts = pd.Timestamp(ev["OccurredAt"])
            if ts > profile_frozen_at:
                continue

        action = str(ev.get("ActionType", "")).strip().upper()
        if action in {"LIKE", "DISLIKE"} or action not in variant.weights:
            continue
        if bool(ev.get("IsMetaAction", False)):
            continue

        widget_code = str(ev.get("WidgetCode", "")).strip().upper()
        if not widget_code:
            continue

        delta = float(variant.weights[action])
        if variant.dwell_bonus_enabled and action == "VIEW":
            raw_dwell = ev.get("DwellTimeMs")
            if raw_dwell is not None and not (isinstance(raw_dwell, float) and math.isnan(raw_dwell)):
                dwell = max(0, min(MAX_DWELL_MS, int(raw_dwell)))
                if dwell >= 3000:
                    delta += min(0.9, dwell / 30000.0)

        prev = scores.get(widget_code, 0.0)
        scores[widget_code] = max(0.0, prev + delta)

    return scores


def replay_a3_ranking_for_variant(
    r_e_snapshot: Sequence[Mapping[str, Any]],
    interactions: Sequence[Mapping[str, Any]],
    variant: WeightVariant,
    *,
    profile_frozen_at: Optional[pd.Timestamp] = None,
) -> List[Dict[str, Any]]:
    """Replay A3 = 0.4R + 0.4I + 0.2E for one weight variant using immutable R_E_snapshot."""
    implicit_map = replay_implicit_scores(
        interactions, variant, profile_frozen_at=profile_frozen_at
    )
    rows: List[Dict[str, Any]] = []
    for item in r_e_snapshot:
        w_code = str(item["widgetCode"]).strip().upper()
        r_score = float(item["roleScore"])
        raw_exp = item.get("rawExplicitScore")
        e_norm = normalize_explicit_score(raw_exp)
        raw_imp = float(implicit_map.get(w_code, 0.0))
        i_norm = normalize_implicit_score(raw_imp, norm_cap=variant.norm_cap)
        s_raw = 0.4 * r_score + 0.4 * i_norm + 0.2 * e_norm
        rows.append(
            {
                "widgetCode": w_code,
                "rolePriorityOrder": int(item.get("rolePriorityOrder", 99)),
                "roleScore": round(r_score, 4),
                "rawImplicitScore": round(raw_imp, 6),
                "implicitScore": round(i_norm, 4),
                "rawExplicitScore": raw_exp,
                "explicitScore": round(e_norm, 4),
                "score": round(s_raw, 4),
                "_sortScore": round(s_raw, 6),
                "saturated_gt_10": raw_imp > 10.0,
            }
        )

    rows.sort(key=lambda r: (-r["_sortScore"], r["rolePriorityOrder"], r["widgetCode"]))
    for idx, r in enumerate(rows, start=1):
        r["rank"] = idx
        del r["_sortScore"]
    return rows


def run_qd2_weight_sensitivity(
    session_snapshots: Sequence[Mapping[str, Any]],
    interactions_by_session: Mapping[str, Sequence[Mapping[str, Any]]],
    *,
    variants: Sequence[WeightVariant] = ALL_QD2_VARIANTS,
) -> Dict[str, Any]:
    """Run full QD-2 PA-D offline weight sensitivity across all sessions and variants."""
    per_variant_rankings: Dict[str, Dict[str, List[Dict[str, Any]]]] = {v.name: {} for v in variants}
    saturation_counts: Dict[str, Tuple[int, int]] = {v.name: (0, 0) for v in variants}

    for snap in session_snapshots:
        sid = str(snap["sessionId"])
        frozen_at = pd.Timestamp(snap["profileFrozenAtUtc"]) if snap.get("profileFrozenAtUtc") else None
        widgets = snap.get("widgets", [])
        sess_interactions = interactions_by_session.get(sid, [])

        for variant in variants:
            ranked = replay_a3_ranking_for_variant(
                widgets, sess_interactions, variant, profile_frozen_at=frozen_at
            )
            per_variant_rankings[variant.name][sid] = ranked
            sat_hits, sat_total = saturation_counts[variant.name]
            sat_hits += sum(1 for r in ranked if r["saturated_gt_10"])
            sat_total += len(ranked)
            saturation_counts[variant.name] = (sat_hits, sat_total)

    # Compare each alternative variant against W_BASE (Kendall's tau-b & Top-4 Jaccard)
    base_name = variants[0].name
    comparisons: Dict[str, Dict[str, Any]] = {}
    for variant in variants[1:]:
        taus: List[float] = []
        jaccards: List[float] = []
        for sid, base_rows in per_variant_rankings[base_name].items():
            alt_rows = per_variant_rankings[variant.name].get(sid, [])
            if len(base_rows) < 2 or len(alt_rows) != len(base_rows):
                continue
            base_rank = {r["widgetCode"]: r["rank"] for r in base_rows}
            alt_rank = {r["widgetCode"]: r["rank"] for r in alt_rows}
            common = sorted(base_rank.keys())
            tau, _ = stats.kendalltau([base_rank[w] for w in common], [alt_rank[w] for w in common])
            if not math.isnan(tau):
                taus.append(float(tau))
            top4_base = {r["widgetCode"] for r in base_rows[:4]}
            top4_alt = {r["widgetCode"] for r in alt_rows[:4]}
            union = top4_base | top4_alt
            jaccards.append(len(top4_base & top4_alt) / len(union) if union else 1.0)

        comparisons[f"{base_name}_vs_{variant.name}"] = {
            "n_sessions": len(taus),
            "mean_kendall_tau": float(np.mean(taus)) if taus else None,
            "mean_top4_jaccard": float(np.mean(jaccards)) if jaccards else None,
        }

    saturation_summary = {
        name: {
            "saturated_pairs": hits,
            "total_pairs": total,
            "saturation_rate": (hits / total) if total > 0 else None,
        }
        for name, (hits, total) in saturation_counts.items()
    }

    report = {
        "canonical_version": CANONICAL_VERSION,
        "variants": [v.name for v in variants],
        "n_sessions": len(session_snapshots),
        "saturation_gt_10": saturation_summary,
        "pairwise_rank_agreement": comparisons,
        "rankings": per_variant_rankings,
    }
    report["canonical_sha256"] = compute_qd2_canonical_sha256(
        {k: v for k, v in report.items() if k != "canonical_sha256"}
    )
    return report
