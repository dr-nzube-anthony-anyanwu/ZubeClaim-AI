#!/usr/bin/env bash
# The document reading service, in a sealed container. Without it ZubeClaim works as before; documents just wait.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
set -a
source config/local-ports.env
set +a
export ZUBECLAIM_SECRETS_DIR="${ZUBECLAIM_SECRETS_DIR:-$HOME/.config/zubeclaim-ai}"
ZUBECLAIM_UID=$(id -u)
export ZUBECLAIM_UID
tools() { # runs one command in the image with training and tests, without network
  docker build --quiet --target tools --tag zubeclaim-ai-tools:local ai-services >/dev/null
  docker run --rm --network none --cap-drop ALL --security-opt no-new-privileges --memory 3g --tmpfs /tmp:size=256m "$@"
}
as_me=(--user "$(id -u):$(id -g)" --volume "$PWD/ai-services/models:/service/models" --volume "$PWD/ai-services/contract:/service/contract")
case "${1:-}" in
  start)
    [ -s "$ZUBECLAIM_SECRETS_DIR/ai-service.key" ] || { echo "First run scripts/setup-local-db.sh" >&2; exit 1; }
    docker compose -f infrastructure/compose.yaml --profile ai up --detach --build --wait --wait-timeout 120 ai ai-door
    echo "The reading service is ready on 127.0.0.1:$ZUBECLAIM_AI_PORT."
    ;;
  stop)
    docker stop zubeclaim-ai-door zubeclaim-ai-service >/dev/null
    echo "The reading service is stopped. New documents wait until it runs again."
    ;;
  test)
    tools zubeclaim-ai-tools:local sh -c 'python -m ruff check --no-cache . && python -m pytest'
    ;;
  evaluate) # trains again and writes ai-services/models and the shared cases
    tools "${as_me[@]}" zubeclaim-ai-tools:local sh -c \
      'python -m training.evaluate && python -m training.contract_cases && python -m training.measure_reader'
    ;;
  demo-documents) # pretend bills to upload by hand
    folder="$ZUBECLAIM_SECRETS_DIR/demo-documents"
    mkdir -p "$folder"
    tools --user "$(id -u):$(id -g)" --volume "$folder:/out" zubeclaim-ai-tools:local python -m training.demo /out
    echo "Pretend bills are in $folder"
    ;;
  *)
    echo "Usage: scripts/ai-service.sh start | stop | test | evaluate | demo-documents" >&2
    exit 2
    ;;
esac
