#!/usr/bin/env bash
# Shows the newest invitation or reset link for one fictional person. Links are secrets: they stay on this computer.
set -euo pipefail
folder="${ZUBECLAIM_SECRETS_DIR:-$HOME/.config/zubeclaim-ai}/outbox"
[ -n "$(ls "$folder" 2>/dev/null)" ] || { echo "There are no letters yet. Run scripts/setup-local-db.sh first." >&2; exit 1; }
if [ $# -ne 1 ]; then
  echo "Usage: scripts/invitation.sh EMAIL"
  echo "There are letters for:"
  sed -n 's/^To: /  /p' "$folder"/*.txt | sort -u
  exit 2
fi
newest=$(grep -lxF "To: $1" "$folder"/*.txt | xargs -r ls -t | head -n 1 || true)
[ -n "$newest" ] || { echo "There is no letter for $1. Run scripts/invitation.sh to see all addresses." >&2; exit 1; }
cat "$newest"
