#!/usr/bin/env bash
# Installs the pinned security scanners for the current user only. No administrator rights needed.
# Each download is compared with a SHA-256 recorded here after review. When changing a version,
# also check the publisher's signature (see docs/12-DEVSECOPS.md).
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
umask 027

tools="${ZUBECLAIM_TOOLS_DIR:-$HOME/.local/share/zubeclaim-tools}"
trivy_version=0.77.0
trivy_sha256=c9504e6ff8184b91e8e7266c84ad8538f76347f1e5488e07cb083855883cd9a6
gitleaks_version=8.30.1
gitleaks_sha256=551f6fc83ea457d62a0d98237cbad105af8d557003051f41f3e7ca7b3f2470eb
semgrep_version=1.190.0
rules_commit=bcee624f7732fd29d7fea9a3256a4aa9d3a9bbe3
mkdir -p "$tools/bin"

fetch() { # address, sha256, program name
  local work
  work=$(mktemp -d)
  curl --fail --silent --show-error --location --proto '=https' --output "$work/archive.tar.gz" "$1"
  echo "$2  $work/archive.tar.gz" | sha256sum --check --quiet
  tar -xzf "$work/archive.tar.gz" -C "$tools/bin" "$3"
  rm -r "$work"
}

[ -x "$tools/bin/trivy" ] && "$tools/bin/trivy" --version | grep -qx "Version: $trivy_version" ||
  fetch "https://github.com/aquasecurity/trivy/releases/download/v$trivy_version/trivy_${trivy_version}_Linux-64bit.tar.gz" "$trivy_sha256" trivy

[ -x "$tools/bin/gitleaks" ] && [ "$("$tools/bin/gitleaks" version)" = "$gitleaks_version" ] ||
  fetch "https://github.com/gitleaks/gitleaks/releases/download/v$gitleaks_version/gitleaks_${gitleaks_version}_linux_x64.tar.gz" "$gitleaks_sha256" gitleaks

if [ ! -x "$tools/semgrep-$semgrep_version/bin/semgrep" ]; then
  python3 -m venv "$tools/semgrep-$semgrep_version"
  "$tools/semgrep-$semgrep_version/bin/pip" install --quiet --disable-pip-version-check \
    --only-binary :all: --require-hashes --requirement scripts/semgrep-requirements.txt
fi

# Rules have their own licence (Semgrep Rules License v1.0): used here, never copied into this repository.
rules="$tools/semgrep-rules-${rules_commit:0:8}"
if [ "$(git -C "$rules" rev-parse HEAD 2>/dev/null || true)" != "$rules_commit" ]; then
  mkdir -p "$rules"
  git -C "$rules" init --quiet
  git -C "$rules" fetch --quiet --depth 1 https://github.com/semgrep/semgrep-rules "$rules_commit"
  git -C "$rules" checkout --quiet --detach "$rules_commit"
fi
echo "Scanners are ready in $tools"
