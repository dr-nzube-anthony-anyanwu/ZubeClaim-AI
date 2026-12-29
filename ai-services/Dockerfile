# Two images from one file: "service" runs, "tools" adds training and tests and never runs as a service.
FROM python:3.13-slim-trixie@sha256:8ecf205d1da0963036b80808e1d91b2a92c6eb305ecf9e663b5b4934e33d0f1f AS base
RUN apt-get update && apt-get upgrade -y && apt-get install -y --no-install-recommends tesseract-ocr tesseract-ocr-eng \
  && rm -rf /var/lib/apt/lists/*
WORKDIR /service
COPY requirements.txt .
RUN pip install --no-cache-dir --disable-pip-version-check --only-binary :all: --require-hashes -r requirements.txt \
  && pip uninstall -y pip
ENV PYTHONDONTWRITEBYTECODE=1 PYTHONUNBUFFERED=1

FROM base AS service
COPY zubeclaim_ai zubeclaim_ai
COPY models/claims-model.json models/claims-model.sha256 models/
USER 65534:65534
CMD ["python", "-m", "uvicorn", "zubeclaim_ai.app:app", "--host", "0.0.0.0", "--port", "8072", "--no-access-log", "--no-server-header"]

FROM base AS tools
COPY requirements-dev.txt .
RUN python -m ensurepip && python -m pip install --no-cache-dir --disable-pip-version-check --only-binary :all: --require-hashes -r requirements-dev.txt
COPY pyproject.toml .
COPY zubeclaim_ai zubeclaim_ai
COPY models models
COPY training training
COPY tests tests
COPY contract contract
USER 65534:65534
CMD ["python", "-m", "pytest"]
