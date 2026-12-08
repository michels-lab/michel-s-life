#!/usr/bin/env python3
"""Owner platform pause: no unsolicited Store/MSIX or Android native builds."""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
for name in ("build-store-msix.yml", "release-windows.yml"):
    path = ROOT / ".github" / "workflows" / name
    source = path.read_text(encoding="utf-8")
    head = source.split("\npermissions:", 1)[0]
    for trigger in ("push", "pull_request", "schedule"):
        if re.search(r"(?m)^  " + trigger + r":(?:\s|$)", head):
            raise SystemExit(f"Windows paused by owner, but {name} still has automatic trigger: {trigger}")
    if "  workflow_dispatch:" not in head:
        raise SystemExit(f"Windows workflow {name} must remain manually reactivatable")
if "  workflow_call:" not in (ROOT / ".github/workflows/release-windows.yml").read_text(encoding="utf-8"):
    raise SystemExit("Existing opt-in unified release workflow integration missing")
ci = (ROOT / ".github/workflows/ci.yml").read_text(encoding="utf-8")
header = ci.split("  windows-icon-smoke:", 1)[1].split("    runs-on:", 1)[0]
if "if: ${{ github.event_name == 'workflow_dispatch' }}" not in header:
    raise SystemExit("Windows native installer smoke must only run by explicit manual dispatch")

android = (ROOT / ".github/workflows/android-build.yml").read_text(encoding="utf-8").split("\npermissions:",1)[0]
for trigger in ("push","pull_request","schedule"):
    if re.search(r"(?m)^  " + trigger + r":(?:\s|$)",android):
        raise SystemExit("Android packaging is suspended by owner 2026-12-08: " + trigger)
for trigger in ("workflow_call","workflow_dispatch"):
    if "  "+trigger+":" not in android:
        raise SystemExit("Preserve explicit Android resumption path: "+trigger)
# These are existing shared and desktop gates, not Android-native acceptance.
# The exact main release-intent SHA must execute every one before destination.
for filename in ["granada-focus-audio-quickmission.yml","granada-focus-immersive.yml","granada-personal-alarms.yml","granada-chapter-focus-alarms-e2e.yml","granada-account-boundary.yml","granada-transactional-cloud-restore.yml","windows-local-integrity.yml","ui-smoke.yml","granada-settings-live-color.yml","granada-classical-focus.yml","granada-story-focus-provenance.yml","granada-data-health.yml"]:
    workflow=(ROOT/".github/workflows"/filename).read_text(encoding="utf-8")
    match=re.search(r"(?ms)^  push:\s*\n(.*?)(?=^  [a-z_]+:|^permissions:|\Z)",workflow)
    if not match or "branches: [main]" not in match.group(1) or ".michelslab/release-intents/windows-only-v*.txt" not in match.group(1):
        raise SystemExit("Missing exact Windows release-intent shared gate: "+filename)
print("PASS: platform pause and all exact Windows/shared intent triggers preserved")
