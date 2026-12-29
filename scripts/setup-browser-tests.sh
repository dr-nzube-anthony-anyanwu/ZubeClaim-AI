#!/usr/bin/env bash
# Gets the pinned test browser. Needs no administrator rights: missing system libraries go into a private folder.
# The browser is used only for tests; it is not part of the website.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../frontend"
[ -d node_modules/@playwright/test ] || { echo "First run: (cd frontend && npm ci)"; exit 1; }
npx playwright install --only-shell chromium
program=$(find "${PLAYWRIGHT_BROWSERS_PATH:-$HOME/.cache/ms-playwright}" -type f -name '*headless*shell*' -perm -u+x | sort | tail -1)
folder="$HOME/.cache/zubeclaim-browser-libs"
if LD_LIBRARY_PATH="$folder/root/usr/lib/x86_64-linux-gnu" ldd "$program" | grep -q 'not found'; then
  mkdir -p "$folder/deb"
  (cd "$folder/deb" && apt-get download libnss3 libnspr4 libasound2) # apt checks the signatures
  for package in "$folder"/deb/*.deb; do dpkg -x "$package" "$folder/root"; done
fi
if LD_LIBRARY_PATH="$folder/root/usr/lib/x86_64-linux-gnu" ldd "$program" | grep 'not found'; then
  echo "The test browser still misses these libraries."
  exit 1
fi
echo "The test browser is ready. Run scripts/test-browser.sh after a build."
