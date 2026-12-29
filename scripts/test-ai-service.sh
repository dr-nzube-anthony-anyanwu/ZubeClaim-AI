#!/usr/bin/env bash
# Starts the sealed reading service and tries to break out of it. Every line must say PASS.
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
source config/local-ports.env
secrets="${ZUBECLAIM_SECRETS_DIR:-$HOME/.config/zubeclaim-ai}"
was_running=$(docker ps -q --filter name='^zubeclaim-ai-service$')
scripts/ai-service.sh start >/dev/null 2>&1 || { echo "FAIL: the service did not start"; exit 1; }
[ -n "$was_running" ] || trap 'scripts/ai-service.sh stop >/dev/null' EXIT
failed=0
address="http://127.0.0.1:$ZUBECLAIM_AI_PORT"
check() { # name, expected, actual
  if [ "$2" = "$3" ]; then echo "PASS: $1"; else echo "FAIL: $1 (expected $2, got $3)"; failed=1; fi
}
inside() { docker exec "$1" python -c "$2" >/dev/null 2>&1 && echo yes || echo no; }
reach() { # container, host, port
  inside "$1" "import socket; socket.create_connection(('$2', $3), timeout=4)"
}
bill=$(mktemp)
python3 - "$bill" <<'PY'
import sys
words = b"BT /F 14 Tf 60 700 Td (Member number: SYN-MEM-0001) Tj ET"
parts = [b"<</Type/Catalog/Pages 2 0 R>>", b"<</Type/Pages/Kids[3 0 R]/Count 1>>",
         b"<</Type/Page/Parent 2 0 R/MediaBox[0 0 600 800]/Contents 4 0 R/Resources<</Font<</F 5 0 R>>>>>>",
         b"<</Length %d>>stream\n%s\nendstream" % (len(words), words), b"<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>"]
file, places = b"%PDF-1.4\n", []
for number, part in enumerate(parts, 1):
    places.append(len(file))
    file += b"%d 0 obj%s endobj\n" % (number, part)
index = len(file)
file += b"xref\n0 6\n0000000000 65535 f \n" + b"".join(b"%010d 00000 n \n" % place for place in places)
open(sys.argv[1], "wb").write(file + b"trailer<</Size 6/Root 1 0 R>>\nstartxref\n%d\n%%%%EOF" % index)
PY
ask() { # key; the key goes through a file, never the command line
  printf 'header = "X-Zubeclaim-Key: %s"\n' "$1" | curl -s -K - --data-binary "@$bill" -H 'Content-Type: application/octet-stream' "${@:2}" "$address/v1/read"
}

check "reads a document with the key" yes "$(ask "$(<"$secrets/ai-service.key")" | grep -q '"value":"SYN-MEM-0001"' && echo yes || echo no)"
check "refuses a wrong key" 401 "$(ask wrong -o /dev/null -w '%{http_code}')"
check "refuses no key" 401 "$(curl -s -o /dev/null -w '%{http_code}' -X POST --data-binary "@$bill" "$address/v1/read")"
rm "$bill"
check "listens only on this computer" "127.0.0.1:$ZUBECLAIM_AI_PORT" "$(docker port zubeclaim-ai-door 8072)"
check "the reader itself has no open port" "" "$(docker port zubeclaim-ai-service)"
check "control: commands inside the container do work" yes "$(inside zubeclaim-ai-service "import socket; socket.create_connection(('127.0.0.1', 8072), timeout=4)")"
database=$(docker inspect -f '{{range .NetworkSettings.Networks}}{{.IPAddress}}{{end}}' zubeclaim-postgres 2>/dev/null)
for target in "1.1.1.1 443" "example.com 443" "host.docker.internal $ZUBECLAIM_DB_PORT" "host.docker.internal $ZUBECLAIM_API_PORT" "${database:-172.17.0.1} 5432"; do
  read -r host port <<<"$target"
  check "the reader cannot reach $host:$port" no "$(reach zubeclaim-ai-service "$host" "$port")"
done
check "the reader cannot look up names" no "$(inside zubeclaim-ai-service "import socket; socket.gethostbyname('example.com')")"
check "the reader cannot write files" no "$(inside zubeclaim-ai-service "open('/service/x', 'w')")"
check "the reader cannot run a file from /tmp" no "$(inside zubeclaim-ai-service "import os,subprocess; open('/tmp/x','w').write('#!/bin/sh\n'); os.chmod('/tmp/x',0o755); subprocess.run(['/tmp/x'],check=True)")"
check "the reader is not administrator" no "$(inside zubeclaim-ai-service "import os; assert os.getuid() == 0")"
check "no words from documents in the log" 0 "$(docker logs zubeclaim-ai-service 2>&1 | grep -c 'SYN-MEM')"
[ "$failed" = 0 ] && echo "The reading service is sealed."
exit "$failed"
