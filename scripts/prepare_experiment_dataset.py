#!/usr/bin/env python3
"""
P8.1 CLI Script 3: `scripts/prepare_experiment_dataset.py`
End-to-end P8.1 pipeline orchestrator:
  1. Connects to PostgreSQL in strict read-only mode.
  2. Extracts all 10 core tables + 6 reference tables.
  3. Cleans & normalizes timestamps, D0/D1/D2 conditions, A0-A3 algorithm labels, and Ground Truth relevance.
  4. Runs all 10 mandatory data quality & relational integrity validations.
  5. Exports:
       - data/processed/experiment_dataset.csv
       - data/processed/ranking_dataset.csv
       - data/processed/feedback_dataset.csv
       - data/processed/survey_dataset.csv
       - data/processed/data_quality_report.json
       - results/P8-DATA-QUALITY-REPORT.md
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
        description="P8.1: Prepare standardized experimental datasets and Data Quality Report from PostgreSQL."
    )
    parser.add_argument("--verbose", action="store_true", help="Enable verbose debug logging.")
    args = parser.parse_args()

    configure_logging(args.verbose)
    logger = logging.getLogger("prepare_experiment_dataset")

    try:
        config = DatabaseConfig.from_environment()
        client = PostgresReadOnlyClient(config)
        extractor = ExperimentDataExtractor(client)
        cleaner = ExperimentDataCleaner()
        validator = ExperimentDataValidator()
        exporter = ExperimentDataExporter(REPO_ROOT)

        logger.info("Step 1/4: Verifying PostgreSQL read-only connection and schema...")
        schema_info = extractor.verify_schema_readiness()
        if not schema_info.get("allRequiredTablesPresent", False):
            logger.error("Missing required PostgreSQL tables: %s", schema_info.get("missingTables"))
            return 1

        logger.info("Step 2/4: Extracting real records from 10 core tables and 6 reference tables...")
        raw_tables = extractor.extract_all_tables()

        logger.info("Step 3/4: Cleaning timestamps, normalizing D0/D1/D2 & A0-A3, and building 4 datasets...")
        cleaned_tables = cleaner.clean_all_raw_tables(raw_tables)
        processed_datasets = cleaner.build_processed_datasets(cleaned_tables)

        logger.info("Step 4/4: Running 10 mandatory quality checks and exporting CSV/JSON/Markdown reports...")
        quality_report = validator.validate_all(cleaned_tables, processed_datasets, schema_info)
        exported_paths = exporter.export_all(processed_datasets, quality_report)

        output_summary = {
            "overallIntegrityPass": quality_report.get("overallIntegrityPass"),
            "summaryMetrics": quality_report.get("summaryMetrics"),
            "processedDatasetSummaries": {
                k: v.get("rowCount") for k, v in quality_report.get("processedDatasetSummaries", {}).items()
            },
            "exportedFiles": exported_paths,
        }
        print(json.dumps(output_summary, indent=2, ensure_ascii=False))
        return 0 if quality_report.get("overallIntegrityPass") else 2
    except Exception as exc:
        logger.exception("P8.1 Data Pipeline failed: %s", exc)
        return 1


if __name__ == "__main__":
    sys.exit(main())
