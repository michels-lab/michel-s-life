#!/usr/bin/env python3
from pathlib import Path
import argparse

TARGET_VERSION = "3.0.248"
PREVIOUS_VERSIONS = ("3.0.247", "3.0.246", "3.0.245", "3.0.244", "3.0.243", "3.0.242", "3.0.241", "3.0.240", "3.0.239", "3.0.238", "3.0.237", "3.0.236", "3.0.235", "3.0.234", "3.0.233", "3.0.232", "3.0.231", "3.0.230", "3.0.229", "3.0.228", "3.0.227", "3.0.226", "3.0.225", "3.0.224", "3.0.223", "3.0.222", "3.0.221", "3.0.220", "3.0.219", "3.0.218", "3.0.217", "3.0.216", "3.0.215", "3.0.214", "3.0.213", "3.0.212", "3.0.211", "3.0.210", "3.0.209")

REQUIRED = (
    f"const VERSION='{TARGET_VERSION}'",
    f"window.__MICHELS_LIFE_BUILD__='{TARGET_VERSION}'",
    f"shell.dataset.v30171Canonical='{TARGET_VERSION}';",
)

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--index", required=True)
    args = ap.parse_args()

    path = Path(args.index)
    text = path.read_text(encoding="utf-8")

    if all(marker in text for marker in REQUIRED):
        stale = [v for v in PREVIOUS_VERSIONS if v in text]
        if stale:
            raise SystemExit(f"frontend already has {TARGET_VERSION} markers but still contains stale versions: {stale}")
        print(f"frontend already at v{TARGET_VERSION}")
        return

    present = [v for v in PREVIOUS_VERSIONS if v in text]
    if not present:
        raise SystemExit(f"frontend contains neither complete v{TARGET_VERSION} markers nor a supported source version: {PREVIOUS_VERSIONS}")

    for previous in PREVIOUS_VERSIONS:
        text = text.replace(previous, TARGET_VERSION)

    missing = [marker for marker in REQUIRED if marker not in text]
    if missing:
        raise SystemExit(f"frontend version bump incomplete; missing: {missing}")
    stale = [v for v in PREVIOUS_VERSIONS if v in text]
    if stale:
        raise SystemExit(f"stale frontend versions remain: {stale}")

    path.write_text(text, encoding="utf-8", newline="\n")
    print(f"bumped canonical frontend {present} -> {TARGET_VERSION}")

if __name__ == "__main__":
    main()
