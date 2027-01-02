#!/usr/bin/env python3
"""Owner platform scope: explicit Windows releases and restricted Android debug PRs."""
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

def validate_android_admission(source):
    head=source.split("\npermissions:",1)[0]
    for trigger in ("push","schedule"):
        if re.search(r"(?m)^  "+trigger+r":(?:\s|$)",head):
            raise ValueError("Android automatic packaging outside mobile PR: "+trigger)
    for trigger in ("workflow_call","workflow_dispatch"):
        if "  "+trigger+":" not in head:
            raise ValueError("Preserve explicit Android release path: "+trigger)
    match=re.search(r"(?ms)^  pull_request:\s*\n(.*?)(?=^  [a-z_]+:|\Z)",head)
    if not match:
        raise ValueError("Owner 2026-12-16 requires mobile PR debug QA")
    expected=["branches: [main]","paths:","- 'android/**'","- '.github/workflows/android-build.yml'"]
    if [line.strip() for line in match.group(1).splitlines() if line.strip() and not line.lstrip().startswith("#")]!=expected:
        raise ValueError("Android PR scope must be native paths only")
    if "if: ${{ github.event_name != 'pull_request' || github.event.pull_request.head.repo.full_name == github.repository }}" not in source:
        raise ValueError("Android PR QA must be same-repository")
    for name in ("ANDROID_UPLOAD_KEYSTORE_BASE64","ANDROID_UPLOAD_STORE_PASSWORD","ANDROID_UPLOAD_KEY_ALIAS","ANDROID_UPLOAD_KEY_PASSWORD",
                 "ANDROID_DIRECT_KEYSTORE_BASE64","ANDROID_DIRECT_STORE_PASSWORD","ANDROID_DIRECT_KEY_ALIAS","ANDROID_DIRECT_KEY_PASSWORD"):
        if f"  {name}: ${{{{ github.event_name != 'pull_request' && secrets.{name} || '' }}}}" not in source:
            raise ValueError("Signing credentials must not be provided to Android PR jobs: "+name)
    for name in ("Prepare optional Play upload keystore","Build Play Store app bundle","Name Play Store app bundle","Validate Play Store app bundle"):
        if f"- name: {name}\n        if: ${{{{ github.event_name != 'pull_request' }}}}" not in source:
            raise ValueError("PR must not create a Play upload bundle: "+name)
    if "if: ${{ inputs.build_direct == true }}" in source or source.count("if: ${{ github.event_name != 'pull_request' && inputs.build_direct == true }}")!=4:
        raise ValueError("Direct signing and upload remain explicit-only")

android=(ROOT / ".github/workflows/android-build.yml").read_text(encoding="utf-8")
# The old pause guard rejected the owner's explicit mobile resumption. Keep
# stronger admission checks instead: no Windows-only trigger, no PR key/AAB.
validate_android_admission(android)
for before,after in (("- 'android/**'","- '**'"),
                      ("  pull_request:","  push:"),
                      ("github.event.pull_request.head.repo.full_name == github.repository","true"),
                      ("github.event_name != 'pull_request' && secrets.ANDROID_DIRECT_KEYSTORE_BASE64 || ''","secrets.ANDROID_DIRECT_KEYSTORE_BASE64"),
                      ("- name: Build Play Store app bundle\n        if: ${{ github.event_name != 'pull_request' }}","- name: Build Play Store app bundle"),
                      ("github.event_name != 'pull_request' && inputs.build_direct == true","inputs.build_direct == true")):
    if before not in android:raise AssertionError("Android admission negative fixture missing")
    try:validate_android_admission(android.replace(before,after,1))
    except ValueError:pass
    else:raise AssertionError("Unsafe Android admission passed: "+before)
# These are existing shared and desktop gates, not Android-native acceptance.
# The exact main release-intent SHA must execute every one before destination.
for filename in ["granada-focus-audio-quickmission.yml","granada-focus-immersive.yml","granada-personal-alarms.yml","granada-chapter-focus-alarms-e2e.yml","granada-account-boundary.yml","granada-transactional-cloud-restore.yml","windows-local-integrity.yml","ui-smoke.yml","granada-settings-live-color.yml","granada-classical-focus.yml","granada-story-focus-provenance.yml","granada-data-health.yml"]:
    workflow=(ROOT/".github/workflows"/filename).read_text(encoding="utf-8")
    match=re.search(r"(?ms)^  push:\s*\n(.*?)(?=^  [a-z_]+:|^permissions:|\Z)",workflow)
    if not match or "branches: [main]" not in match.group(1) or ".michelslab/release-intents/windows-only-v*.txt" not in match.group(1):
        raise SystemExit("Missing exact Windows release-intent shared gate: "+filename)
print("PASS: restricted Android debug admission (six negative cases) and all exact Windows/shared intent triggers preserved")
