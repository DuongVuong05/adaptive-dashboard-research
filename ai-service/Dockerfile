# Lightweight Python Container for Evaluation & Data Pipeline (P8)
FROM python:3.10-slim

WORKDIR /app

ENV PYTHONDONTWRITEBYTECODE=1
ENV PYTHONUNBUFFERED=1

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY ai-service/ ./ai-service/
COPY scripts/ ./scripts/

CMD ["python", "scripts/prepare_experiment_dataset.py"]
