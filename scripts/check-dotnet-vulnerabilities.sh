#!/usr/bin/env bash
# Fails if any .NET package, direct or indirect, has a high or critical advisory,
# or if the check could not be completed. The built-in command only prints a report.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../backend"
report=$(mktemp)
trap 'rm -f "$report"' EXIT
dotnet package list --project "${1:-ZubeClaim.slnx}" --vulnerable --include-transitive --format json > "$report"
python3 - "$report" <<'PY'
import json, sys
report = json.load(open(sys.argv[1], encoding="utf-8"))
problems = [p.get("text", "unknown problem") for p in report.get("problems", [])]
if problems or not report.get("projects"):
    sys.exit("Vulnerability check INCOMPLETE: " + ("; ".join(problems) or "no projects were checked"))
found = {(package["id"], package["resolvedVersion"], item["severity"].lower(), item["advisoryurl"])
         for project in report["projects"] for framework in project.get("frameworks", [])
         for kind in ("topLevelPackages", "transitivePackages") for package in framework.get(kind, [])
         for item in package.get("vulnerabilities", [])}
for package in sorted(found):
    print("  ".join(package))
if any(severity in ("high", "critical") for _, _, severity, _ in found):
    sys.exit("FAILED: a high or critical advisory must be fixed or reviewed.")
print(f"PASS: {len(report['projects'])} projects checked, {len(found)} low or moderate advisories.")
PY
