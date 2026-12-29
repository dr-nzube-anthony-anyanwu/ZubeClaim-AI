#!/usr/bin/env bash
# Everything about the language model in one place. Only "on" and "measure-live" can spend money. Both ask first, and both
# stay within the limits in the database.
set -euo pipefail
umask 077
cd "$(dirname "${BASH_SOURCE[0]}")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
source config/local-ports.env
secrets="${ZUBECLAIM_SECRETS_DIR:-$HOME/.config/zubeclaim-ai}"
key="$secrets/openrouter.key"
settings=backend/src/ZubeClaim.Api/appsettings.json

tool() {
  dotnet build backend/tools/ZubeClaim.DevTools --verbosity quiet >/dev/null
  ZUBECLAIM_MIGRATIONS_CONNECTION="Host=127.0.0.1;Port=$ZUBECLAIM_DB_PORT;Database=zubeclaim;Username=zubeclaim_migrator;Password=$(<"$secrets/postgres-migrator.password")" \
    dotnet run --no-build --project backend/tools/ZubeClaim.DevTools -- "$@"
}

need_key() {
  [ -s "$key" ] || { echo "There is no key yet. See docs/22-LOCAL-SETUP.md, 'Language model'." >&2; exit 1; }
  [ "$(stat -c %a "$key")" = 600 ] || { echo "Only you may read the key. Run: chmod 600 $key" >&2; exit 1; }
}

ask_first() { # what will happen
  local answer
  echo "$1"
  tool ai-limits
  read -r -p "Type yes to continue: " answer
  [ "$answer" = yes ] || { echo "Stopped. Nothing was sent."; exit 1; }
}

case "${1:-}" in
  status)
    if [ -s "$key" ]; then echo "Key: there"; else echo "Key: missing"; fi
    if dotnet user-secrets list --id ZubeClaim-AI-Local-Development | grep -q '^Assistants:Mode = Live'; then
      echo "Use: on"
    else
      echo "Use: off (built-in summaries, nothing is sent)"
    fi
    tool ai-limits
    ;;
  limits) tool ai-limits "${@:2}" ;;
  show) tool ai-show "$settings" ;; # exactly what would be sent; sends nothing
  measure) # without a language model
    mkdir -p artifacts
    tool ai-measure "$settings" "${2:-60}" "$PWD/artifacts/summaries.json"
    ;;
  measure-live)
    need_key
    ask_first "This sends up to ${2:-10} made-up claims to OpenRouter and spends money."
    mkdir -p artifacts
    tool ai-measure "$settings" "${2:-10}" "$PWD/artifacts/summaries-live.json" "$key"
    ;;
  on)
    need_key
    ask_first "From the next start of the API, summaries and some questions are sent to OpenRouter and spend money."
    dotnet user-secrets set --id ZubeClaim-AI-Local-Development Assistants:Mode Live >/dev/null
    echo "On. Restart the API."
    ;;
  off)
    dotnet user-secrets remove --id ZubeClaim-AI-Local-Development Assistants:Mode >/dev/null
    echo "Off. Restart the API. Nothing will be sent."
    ;;
  *)
    echo "Usage: scripts/assistants.sh status | limits [CALLS USD_PER_DAY USD_IN_TOTAL] | show | measure [COUNT] | measure-live [COUNT] | on | off" >&2
    exit 2
    ;;
esac
