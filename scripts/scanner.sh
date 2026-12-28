#!/usr/bin/env bash
# Starts or stops the virus scanner. While it is stopped, new uploads stay locked until they are scanned.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
set -a
source config/local-ports.env
set +a
export ZUBECLAIM_SECRETS_DIR="${ZUBECLAIM_SECRETS_DIR:-$HOME/.config/zubeclaim-ai}"
case "${1:-}" in
  start)
    echo "Starting the virus scanner. The first start downloads its virus list and can take several minutes."
    docker compose -f infrastructure/compose.yaml --profile scanner up --detach --wait --wait-timeout 900 scanner
    echo "The scanner is ready on 127.0.0.1:$ZUBECLAIM_SCANNER_PORT."
    ;;
  stop)
    docker stop zubeclaim-scanner >/dev/null
    echo "The scanner is stopped and its memory is free again."
    ;;
  *)
    echo "Usage: scripts/scanner.sh start | stop" >&2
    exit 2
    ;;
esac
