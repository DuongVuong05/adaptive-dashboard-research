"""
Read-only PostgreSQL connection management for P8.1 Experimental Data Pipeline.
Strictly reads configuration from environment variables (or .env) without hardcoding secrets in Git,
and enforces read-only database sessions (SET SESSION CHARACTERISTICS AS TRANSACTION READ ONLY).
"""

from __future__ import annotations

import logging
import os
import re
from contextlib import contextmanager
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Dict, Generator, List, Optional, Sequence

import psycopg2
import psycopg2.extras

try:
    from dotenv import load_dotenv
except ImportError:
    load_dotenv = None  # type: ignore

logger = logging.getLogger("p8_evaluation.database")


@dataclass(frozen=True)
class DatabaseConfig:
    host: str
    port: int
    dbname: str
    user: str
    password: str

    @classmethod
    def from_environment(cls, env_file: Optional[Path] = None) -> "DatabaseConfig":
        """
        Loads PostgreSQL connection settings from environment variables:
        1. ADAPTIVE_DASHBOARD_DB_CONNECTION or ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION (.NET Npgsql key=value format)
        2. DATABASE_URL (postgresql://user:pass@host:port/dbname)
        3. PGHOST / PGPORT / PGDATABASE / PGUSER / PGPASSWORD
        """
        if load_dotenv is not None:
            if env_file and env_file.exists():
                load_dotenv(dotenv_path=env_file, override=False)
            else:
                repo_root = Path(__file__).resolve().parents[2]
                default_env = repo_root / ".env"
                if default_env.exists():
                    load_dotenv(dotenv_path=default_env, override=False)

        npgsql_conn = (
            os.getenv("ADAPTIVE_DASHBOARD_DB_CONNECTION")
            or os.getenv("ADAPTIVE_DASHBOARD_TEST_DB_CONNECTION")
            or ""
        ).strip()

        if npgsql_conn:
            return cls._parse_npgsql_connection_string(npgsql_conn)

        db_url = (os.getenv("DATABASE_URL") or "").strip()
        if db_url.startswith(("postgres://", "postgresql://")):
            return cls._parse_database_url(db_url)

        host = (os.getenv("PGHOST") or os.getenv("POSTGRES_HOST") or "localhost").strip()
        port = int((os.getenv("PGPORT") or os.getenv("POSTGRES_PORT") or "5432").strip())
        dbname = (os.getenv("PGDATABASE") or os.getenv("POSTGRES_DB") or "adaptive_dashboard_db").strip()
        user = (os.getenv("PGUSER") or os.getenv("POSTGRES_USER") or "adaptive_user").strip()
        password = (os.getenv("PGPASSWORD") or os.getenv("POSTGRES_PASSWORD") or "").strip()

        return cls(
            host=host,
            port=port,
            dbname=dbname,
            user=user,
            password=password,
        )

    @classmethod
    def _parse_npgsql_connection_string(cls, conn_str: str) -> "DatabaseConfig":
        kv: Dict[str, str] = {}
        for part in conn_str.split(";"):
            part = part.strip()
            if not part or "=" not in part:
                continue
            k, v = part.split("=", 1)
            kv[k.strip().lower()] = v.strip()

        host = kv.get("host") or kv.get("server") or "localhost"
        port = int(kv.get("port", "5432"))
        dbname = kv.get("database") or kv.get("initial catalog") or "adaptive_dashboard_db"
        user = kv.get("username") or kv.get("user id") or kv.get("uid") or "adaptive_user"
        password = kv.get("password") or kv.get("pwd") or ""

        return cls(host=host, port=port, dbname=dbname, user=user, password=password)

    @classmethod
    def _parse_database_url(cls, url: str) -> "DatabaseConfig":
        pattern = r"^postgres(?:ql)?://(?P<user>[^:]+):(?P<password>[^@]+)@(?P<host>[^:/]+)(?::(?P<port>\d+))?/(?P<dbname>[^?]+)"
        match = re.match(pattern, url)
        if not match:
            raise ValueError("Invalid DATABASE_URL format.")
        groups = match.groupdict()
        return cls(
            host=groups["host"],
            port=int(groups["port"] or 5432),
            dbname=groups["dbname"],
            user=groups["user"],
            password=groups["password"],
        )

    def masked_summary(self) -> str:
        return f"postgresql://{self.user}:***@{self.host}:{self.port}/{self.dbname}"


class PostgresReadOnlyClient:
    """
    Read-only PostgreSQL client ensuring that no pipeline operation can ever mutate,
    delete, or write back to the source PostgreSQL database.
    """

    def __init__(self, config: Optional[DatabaseConfig] = None) -> None:
        self.config = config or DatabaseConfig.from_environment()

    @contextmanager
    def connect(self) -> Generator[Any, None, None]:
        conn = None
        try:
            conn = psycopg2.connect(
                host=self.config.host,
                port=self.config.port,
                dbname=self.config.dbname,
                user=self.config.user,
                password=self.config.password,
                connect_timeout=10,
            )
            # Enforce strict READ-ONLY session at PostgreSQL protocol level + UTC timezone
            conn.set_session(readonly=True, autocommit=True)
            with conn.cursor() as cur:
                cur.execute("SET TIME ZONE 'UTC';")
            yield conn
        except psycopg2.Error as exc:
            logger.error("PostgreSQL connection error (%s): %s", self.config.masked_summary(), exc)
            raise
        finally:
            if conn is not None:
                conn.close()

    def verify_connection_and_tables(self, required_tables: Sequence[str]) -> Dict[str, Any]:
        """
        Verifies PostgreSQL connectivity, server version, UTC clock, and existence of all required tables.
        """
        with self.connect() as conn:
            with conn.cursor(cursor_factory=psycopg2.extras.RealDictCursor) as cur:
                cur.execute("SELECT version() AS pg_version, current_database() AS db_name, now() AS server_time_utc;")
                meta = dict(cur.fetchone() or {})

                cur.execute(
                    """
                    SELECT table_name
                    FROM information_schema.tables
                    WHERE table_schema = 'public'
                      AND table_type = 'BASE TABLE'
                    ORDER BY table_name;
                    """
                )
                existing_tables = {row["table_name"] for row in cur.fetchall()}

                missing_tables = [t for t in required_tables if t not in existing_tables]
                return {
                    "connected": True,
                    "connectionSummary": self.config.masked_summary(),
                    "databaseName": meta.get("db_name"),
                    "postgresVersion": meta.get("pg_version"),
                    "serverTimeUtc": meta.get("server_time_utc").isoformat() if meta.get("server_time_utc") else None,
                    "existingPublicTables": sorted(existing_tables),
                    "requiredTables": list(required_tables),
                    "missingTables": missing_tables,
                    "allRequiredTablesPresent": len(missing_tables) == 0,
                }

    def fetch_all(self, query: str, params: Optional[Sequence[Any]] = None) -> List[Dict[str, Any]]:
        """
        Executes a SELECT query in read-only mode and returns a list of dictionaries.
        """
        normalized_sql = query.lstrip().upper()
        if not (normalized_sql.startswith("SELECT") or normalized_sql.startswith("WITH")):
            raise PermissionError("PostgresReadOnlyClient only permits SELECT / WITH read-only queries.")

        with self.connect() as conn:
            with conn.cursor(cursor_factory=psycopg2.extras.RealDictCursor) as cur:
                cur.execute(query, params)
                rows = cur.fetchall()
                return [dict(r) for r in rows]
