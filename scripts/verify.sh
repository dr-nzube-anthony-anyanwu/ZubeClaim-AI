#!/usr/bin/env bash
# Repeatable build and test, exactly as locked. Needs the local database (scripts/setup-local-db.sh).
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 NEXT_TELEMETRY_DISABLED=1

echo "== Backend"
cd backend
dotnet restore ZubeClaim.slnx --locked-mode
dotnet build ZubeClaim.slnx --configuration Release --no-restore
dotnet test --solution ZubeClaim.slnx --configuration Release --no-build

echo "== Frontend"
cd ../frontend
npm ci --no-audit --prefer-offline # cached files are still checked against the lock file
npm run lint
npm run typecheck
npm test
npm run build
npm run test:built
echo "Build and tests passed."
