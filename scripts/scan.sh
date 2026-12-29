#!/usr/bin/env bash
# Security scans. Any failed or unavailable scan makes this script fail.
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
tools="${ZUBECLAIM_TOOLS_DIR:-$HOME/.local/share/zubeclaim-tools}"
rules="$tools/semgrep-rules-bcee624f"
semgrep="$tools/semgrep-1.190.0/bin/semgrep"
mapfile -t images < <(sed -n 's/^ *image: *//p' infrastructure/compose.yaml | sort -u)
export PATH="$tools/bin:$PATH" SEMGREP_SEND_METRICS=off SEMGREP_ENABLE_VERSION_CHECK=0
export TRIVY_DISABLE_VEX_NOTICE=true TRIVY_SKIP_VERSION_CHECK=true
mkdir -p artifacts
# Only public data is downloaded, so the scanners get an empty Docker configuration without credentials.
DOCKER_CONFIG=$(mktemp -d)
export DOCKER_CONFIG
trap 'rm -r "$DOCKER_CONFIG"' EXIT
failed=()

check() { # name, command...
  local name=$1
  shift
  echo "== $name"
  if "$@"; then echo "PASS: $name"; else echo "FAIL: $name"; failed+=("$name"); fi
}

has_history() { git rev-parse --verify --quiet HEAD >/dev/null; }

docker image inspect zubeclaim-ai-service:local >/dev/null 2>&1 || docker build --quiet --target service --tag zubeclaim-ai-service:local ai-services >/dev/null

check "Secrets in files" gitleaks dir --config scripts/gitleaks-files.toml --redact=100 --no-banner --no-color .
if has_history; then
  check "Secrets in Git history" gitleaks git --redact=100 --no-banner --no-color .
else
  echo "NOT RUN: Secrets in Git history (no commits yet)"
  failed+=("Secrets in Git history: NOT RUN")
fi
check ".NET packages" scripts/check-dotnet-vulnerabilities.sh
check "npm packages" npm --prefix frontend audit --audit-level=high
check "Code (Semgrep)" "$semgrep" scan --metrics=off --error --quiet --severity ERROR --severity WARNING \
  --config "$rules/csharp" --config "$rules/typescript" --config "$rules/javascript" \
  --config "$rules/yaml/github-actions" --config "$rules/bash" --config "$rules/python" \
  backend/src frontend scripts .github ai-services
check "Packages, secrets and settings (Trivy)" trivy fs --quiet --scanners vuln,secret,misconfig \
  --severity HIGH,CRITICAL --exit-code 1 --skip-dirs starter-kit --skip-dirs evidence/phase-00 \
  --skip-dirs '**/node_modules' --skip-dirs '**/bin' --skip-dirs '**/obj' --skip-dirs frontend/.next .
for image in "${images[@]}"; do
  check "Image ${image%%@*} (Trivy)" trivy image --quiet --scanners vuln --severity HIGH,CRITICAL \
    --ignore-unfixed --ignorefile .trivyignore.yaml --exit-code 1 "$image"
done
check "Software bill of materials" trivy fs --quiet --format cyclonedx --output artifacts/sbom.cdx.json \
  --skip-dirs starter-kit --skip-dirs evidence .

echo
if [ ${#failed[@]} -gt 0 ]; then
  printf 'NOT PASSED: %s\n' "${failed[@]}"
  exit 1
fi
echo "All security scans passed."
