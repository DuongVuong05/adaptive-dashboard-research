#!/usr/bin/env python3
"""
P8.1 CLI Script 1: `scripts/extract_experiment_data.py`
Connects to PostgreSQL in read-only mode, verifies all 10 audited P8 tables,
and extracts raw snapshots to `data/raw/` (optional JSON/CSV cache) or prints extraction summary.
Never modifies the database and never hardcodes credentials.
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


def configure_logging(verbose: bool = False) -> None:
    level = logging.DEBUG if verbose else logging.INFO
    logging.basicConfig(
        level=level,
        format="%(asctime)s | %(levelname)-7s | %(name)s | %(message)s",
        datefmt="%Y-%m-%d %H:%M:%S",
    )


def main() -> int:
    parser = argparse.ArgumentParser(
        description="P8.1: Extract real experimental evaluation data from PostgreSQL (Read-Only)."
    )
    parser.add_argument(
        "--save-raw-snapshots",
        action="store_true",
        help="Save raw extracted CSV snapshots of the 10 core tables into data/raw/.",
    )
    parser.add_argument("--verbose", action="store_true", help="Enable verbose debug logging.")
    args = parser.parse_args()

    configure_logging(args.verbose)
    logger = logging.getLogger("extract_experiment_data")

    try:
        config = DatabaseConfig.from_environment()
        client = PostgresReadOnlyClient(config)
        extractor = ExperimentDataExtractor(client)

        schema_info = extractor.verify_schema_readiness()
        logger.info("Connected to PostgreSQL: %s", schema_info.get("connectionSummary"))
        if not schema_info.get("allRequiredTablesPresent", False):
            logger.error("Missing required tables: %s", schema_info.get("missingTables"))
            return 1

        tables = extractor.extract_all_tables()

        summary = {
            "connection": schema_info.get("connectionSummary"),
            "databaseName": schema_info.get("databaseName"),
            "serverTimeUtc": schema_info.get("serverTimeUtc"),
            "coreTableCounts": {
                t: int(len(tables[t])) for t in ExperimentDataExtractor.REQUIRED_CORE_TABLES
            },
            "referenceTableCounts": {
                t: int(len(tables[t])) for t in ExperimentDataExtractor.SUPPORTING_REFERENCE_TABLES
            },
        }

        if args.save_raw_snapshots:
            raw_dir = REPO_ROOT / "data" / "raw"
            raw_dir.mkdir(parents=True, exist_ok=True)
            for tname in ExperimentDataExtractor.REQUIRED_CORE_TABLES:
                out_path = raw_dir / f"{tname}.csv"
                tables[tname].to_csv(out_path, index=False, encoding="utf-8")
                logger.info("Saved raw snapshot: %s (%d rows)", out_path, len(tables[tname]))

        print(json.dumps(summary, indent=2, ensure_ascii=False))
        return 0
    except Exception as exc:
        logger.exception("Failed to extract experimental data from PostgreSQL: %s", exc)
        return 1


if __name__ == "__main__":
    sys.exit(main())
