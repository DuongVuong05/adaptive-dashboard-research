#!/usr/bin/env python3
"""
P8.1 CLI Script 2: `scripts/validate_experiment_data.py`
Connects to PostgreSQL in read-only mode, runs all 10 mandatory P8.1 data quality
and relational integrity checks, writes `data/processed/data_quality_report.json`
and `results/P8-DATA-QUALITY-REPORT.md`, and exits with code 0 if all integrity checks pass.
"""

from __future__ import annotations

import argparse
import json
import logging
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[1]
AI_SERVICE_DIR = REPO_ROOT / "ai-service"
if str(AI_SERVICE_DIR) not in sys.path:
    sys.path.insert(0, str(AI_SERVICE_DIR))

from evaluation.database import DatabaseConfig, PostgresReadOnlyClient  # noqa: E402
from evaluation.data_extractor import ExperimentDataExtractor  # noqa: E402
from evaluation.data_cleaner import ExperimentDataCleaner  # noqa: E402
from evaluation.data_validator import ExperimentDataValidator  # noqa: E402
from evaluation.data_exporter import ExperimentDataExporter  # noqa: E402


def configure_logging(verbose: bool = False) -> None:
    level = logging.DEBUG if verbose else logging.INFO
    logging.basicConfig(
        level=level,
        format="%(asctime)s | %(levelname)-7s | %(name)s | %(message)s",
        datefmt="%Y-%m-%d %H:%M:%S",
    )


def main() -> int:
    parser = argparse.ArgumentParser(
        description="P8.1: Validate PostgreSQL experimental data quality and relational integrity."
    )
    parser.add_argument("--verbose", action="store_true", help="Enable verbose debug logging.")
    args = parser.parse_args()

    configure_logging(args.verbose)
    logger = logging.getLogger("validate_experiment_data")

    try:
        config = DatabaseConfig.from_environment()
        client = PostgresReadOnlyClient(config)
        extractor = ExperimentDataExtractor(client)
        cleaner = ExperimentDataCleaner()
        validator = ExperimentDataValidator()
        exporter = ExperimentDataExporter(REPO_ROOT)

        schema_info = extractor.verify_schema_readiness()
        raw_tables = extractor.extract_all_tables()
        cleaned_tables = cleaner.clean_all_raw_tables(raw_tables)
        processed_datasets = cleaner.build_processed_datasets(cleaned_tables)

        quality_report = validator.validate_all(cleaned_tables, processed_datasets, schema_info)
        exporter.export_all(processed_datasets, quality_report)

        print(json.dumps(quality_report["summaryMetrics"], indent=2, ensure_ascii=False))
        if not quality_report.get("overallIntegrityPass", False):
            logger.error("Data validation detected integrity violations.")
            return 2

        logger.info("All 10 mandatory P8.1 data quality & relational integrity checks PASSED.")
        return 0
    except Exception as exc:
        logger.exception("Failed during experimental data validation: %s", exc)
        return 1


if __name__ == "__main__":
    sys.exit(main())
