"""
Experimental Evaluation Data & Statistical Analysis Pipeline Package (Phase 4.3 / Stage 2).
Provides read-only PostgreSQL extraction, Phase 4.3 schema-aligned cleaning/validation,
anti-leakage independent ground-truth loading, IR ranking metrics, user acceptance metrics,
repeated-measures statistical analysis (including McNemar's test), and matplotlib plotting.
"""

from .database import DatabaseConfig, PostgresReadOnlyClient
from .data_extractor import ExperimentDataExtractor
from .data_cleaner import ExperimentDataCleaner
from .data_validator import ExperimentDataValidator
from .data_exporter import ExperimentDataExporter
from .ground_truth import (
    compute_file_sha256,
    load_independent_ground_truth,
    split_interactions_by_user_chronological,
)
from . import ranking_metrics
from . import user_acceptance_metrics
from . import statistical_analysis
from . import visualization
from . import weight_sensitivity

__all__ = [
    "DatabaseConfig",
    "PostgresReadOnlyClient",
    "ExperimentDataExtractor",
    "ExperimentDataCleaner",
    "ExperimentDataValidator",
    "ExperimentDataExporter",
    "compute_file_sha256",
    "load_independent_ground_truth",
    "split_interactions_by_user_chronological",
    "ranking_metrics",
    "user_acceptance_metrics",
    "statistical_analysis",
    "visualization",
    "weight_sensitivity",
]
