#!/usr/bin/env bash
# Follows one fictional claim through the real website in a real browser. Uses the test database, its own free ports
# and a temporary folder, so a running copy of ZubeClaim is not touched. Needs a build of both parts first.
set -euo pipefail
umask 077
cd "$(dirname "${BASH_SOURCE[0]}")/.."
scanner_port=1 reader_key='' documents='' # nothing listens on port 1: documents must stay locked
if [ "${1:-}" = live ]; then # the real scanner and the real reading service, with pretend bills
  shift
  source config/local-ports.env
  scripts/ai-service.sh demo-documents >/dev/null
  scanner_port=$ZUBECLAIM_SCANNER_PORT
  reader_key=$(<"$HOME/.config/zubeclaim-ai/ai-service.key")
  documents="$HOME/.config/zubeclaim-ai/demo-documents"
fi
work=$(mktemp -d)
api_process='' web_process=''
finish() {
  [ -z "$api_process" ] || kill "$api_process" 2>/dev/null || true
  [ -z "$web_process" ] || kill "$web_process" 2>/dev/null || true
  wait 2>/dev/null || true
  rm -r "$work"
}
trap finish EXIT

# Without administrator rights, the browser's missing system libraries can come from a private folder.
libraries="$HOME/.cache/zubeclaim-browser-libs/root/usr/lib/x86_64-linux-gnu"
[ ! -d "$libraries" ] || export LD_LIBRARY_PATH="$libraries"

read -r api_port web_port < <(python3 -c 'import socket
s = [socket.socket() for _ in range(2)]
for x in s: x.bind(("127.0.0.1", 0))
print(*[x.getsockname()[1] for x in s])')
eval "$(python3 - "$HOME/.microsoft/usersecrets/ZubeClaim-AI-Local-Tests/secrets.json" <<'PY'
import json, shlex, sys
values = {name.lower(): value for name, value in json.load(open(sys.argv[1], encoding="utf-8-sig")).items()}
for variable, name in [("app_database", "connectionstrings:zubeclaim"), ("migrations", "connectionstrings:migrations"),
                       ("certificate", "keyprotection:certificatepath"), ("certificate_password", "keyprotection:certificatepassword"), ("worker_database", "connectionstrings:worker")]:
    print(f"{variable}={shlex.quote(values[name])}")
PY
)"
configuration=${CONFIGURATION:-Release}
mkdir "$work/outbox"
ZUBECLAIM_MIGRATIONS_CONNECTION="$migrations" dotnet \
  "backend/tools/ZubeClaim.DevTools/bin/$configuration/net10.0/ZubeClaim.DevTools.dll" seed-operator "$work/outbox"
ZUBECLAIM_SECRETS_DIR="$work" scripts/setup-local-https.sh >/dev/null

# The limits against many sign-ins in one minute are raised for this run only.
ASPNETCORE_ENVIRONMENT=Production ConnectionStrings__ZubeClaim="$app_database" ConnectionStrings__Worker="$worker_database" \
  KeyProtection__CertificatePath="$certificate" KeyProtection__CertificatePassword="$certificate_password" \
  Invitations__OutboxDirectory="$work/outbox" Documents__Directory="$work/documents" Scanner__Port="$scanner_port" Intelligence__Key="$reader_key" \
  RateLimits__CredentialsPerMinute=1000 RateLimits__RequestsPerMinute=100000 RateLimits__AccessRequestsPerHour=1000 Kestrel__Endpoints__LocalHttp__Url="http://127.0.0.1:$api_port" \
  dotnet "backend/src/ZubeClaim.Api/bin/$configuration/net10.0/ZubeClaim.Api.dll" >"$work/api.log" 2>&1 &
api_process=$!
(cd frontend && ZUBECLAIM_SECRETS_DIR="$work" ZUBECLAIM_API_URL="http://127.0.0.1:$api_port" \
  exec node server.mjs --hostname 127.0.0.1 --port "$web_port") >"$work/web.log" 2>&1 &
web_process=$!
for _ in $(seq 120); do
  curl -skf -o /dev/null "https://localhost:$web_port/" && curl -sf -o /dev/null "http://127.0.0.1:$api_port/health/ready" && ready=yes && break
  sleep 0.5
done
[ "${ready:-}" = yes ] || { echo "The test website did not start."; exit 1; }

operator=$(sed -n 's/^To: //p' "$work"/outbox/*.txt)
(cd frontend && NEXT_TELEMETRY_DISABLED=1 ZUBECLAIM_WEB_URL="https://localhost:$web_port" ZUBECLAIM_TEST_OUTBOX="$work/outbox" \
  ZUBECLAIM_TEST_OPERATOR="$operator" ZUBECLAIM_TEST_DOCUMENTS="$documents" \
  ZUBECLAIM_MIGRATIONS_CONNECTION="$migrations" ZUBECLAIM_TEST_TOOL="$PWD/../backend/tools/ZubeClaim.DevTools/bin/$configuration/net10.0/ZubeClaim.DevTools.dll" npx playwright test "$@")

# Private details must not reach the log of the API.
if grep -qE '@people\.example|SYN-[0-9]|fictional phrase|medically needed|1985-05-17' "$work/api.log"; then
  echo "FAIL: the API log contains private details."
  exit 1
fi
echo "Browser tests passed, and the API log holds no private details."
