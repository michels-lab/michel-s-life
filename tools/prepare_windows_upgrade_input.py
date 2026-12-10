#!/usr/bin/env python3
"""Acquire the immutable immediate predecessor outside the interactive Windows runner.

The Windows smoke independently verifies the same pinned bytes. No alternate
version, latest tag, unsigned URL input, or cache-only success is accepted.
"""
from __future__ import annotations
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
PIN_FILE = ROOT / "tools/windows_upgrade_predecessors.json"
BASE = "https://github.com/michels-lab/michel-s-life-releases/releases/download/"

def pin_for(version: str, pins: dict) -> dict:
    if not re.fullmatch(r"3\.0\.\d+", version) or version not in pins:
        raise ValueError("No pinned immediate predecessor for candidate")
    pin = pins[version]
    prior = f"3.0.{int(version.split('.')[-1])-1}"
    if set(pin) != {"version", "tag", "setup", "sidecar"} or pin["version"] != prior:
        raise ValueError("Invalid immediate predecessor pin")
    if not re.fullmatch(r"v" + re.escape(prior) + r"(?:-android-v\d+\.\d+\.\d+)?", pin["tag"]):
        raise ValueError("Invalid predecessor release tag")
    if any(not re.fullmatch(r"[a-f0-9]{64}", pin[k]) for k in ("setup", "sidecar")):
        raise ValueError("Invalid pinned digest")
    return pin

def digest(path: Path) -> str:
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()

def verify_sidecar(path: Path, name: str, pin: dict) -> None:
    if path.stat().st_size > 1024 or digest(path) != pin["sidecar"]:
        raise ValueError("Pinned sidecar bytes mismatch")
    fields = path.read_text(encoding="utf-8-sig").split()
    if len(fields) != 2 or fields[0].lower() != pin["setup"] or fields[1].lstrip("*") != name:
        raise ValueError("Pinned sidecar identity mismatch")

def verify(directory: Path, pin: dict) -> dict:
    name = f"MichelsLife-Setup-v{pin['version']}.exe"
    setup, sidecar = directory / name, directory / (name + ".sha256")
    if setup.is_symlink() or sidecar.is_symlink():
        raise ValueError("Redirected input")
    verify_sidecar(sidecar, name, pin)
    if digest(setup) != pin["setup"]:
        raise ValueError("Pinned setup bytes mismatch")
    return {"prior_release_tag": pin["tag"], "prior_setup_sha256": pin["setup"],
            "prior_sidecar_sha256": pin["sidecar"], "setup_bytes": setup.stat().st_size}

def download(url: str, target: Path, seconds: int) -> None:
    # Per-process timeout is independent of curl's retry accounting.
    subprocess.run(["curl", "--fail", "--silent", "--show-error", "--location",
                    "--proto", "=https", "--proto-redir", "=https",
                    "--connect-timeout", "20", "--max-time", str(seconds-5),
                    "--retry", "1", "--retry-max-time", str(seconds-5),
                    "--output", str(target), url], check=True, timeout=seconds)

def prepare(directory: Path, pin: dict, fetch=download) -> dict:
    directory.mkdir(parents=True, exist_ok=False)
    name = f"MichelsLife-Setup-v{pin['version']}.exe"
    # Establish the small signed-by-pin identity before fetching the large binary.
    sidecar = directory / (name + ".sha256")
    fetch(BASE + pin["tag"] + "/" + sidecar.name, sidecar, 45)
    verify_sidecar(sidecar, name, pin)
    fetch(BASE + pin["tag"] + "/" + name, directory / name, 240)
    return verify(directory, pin)

def main() -> None:
    p = argparse.ArgumentParser()
    p.add_argument("--source-sha", required=True)
    p.add_argument("--output", required=True, type=Path)
    args = p.parse_args()
    if not re.fullmatch(r"[a-f0-9]{40}", args.source_sha):
        raise ValueError("Invalid exact source SHA")
    actual = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    if actual != args.source_sha:
        raise ValueError("Source checkout mismatch")
    version = ET.parse(ROOT / "src/MichelsLife/MichelsLife.csproj").findtext("./PropertyGroup/Version")
    pin = pin_for(version, json.loads(PIN_FILE.read_text(encoding="utf-8")))
    proof = prepare(args.output, pin)
    proof.update(schema="michelslab-windows-upgrade-input-v1", source_commit=actual, candidate_version=version)
    (args.output / "prior-input.json").write_text(json.dumps(proof, indent=2) + "\n", encoding="utf-8")
    print("PREDECESSOR_INPUT_PASS", version, pin["tag"], proof["setup_bytes"])

if __name__ == "__main__":
    main()
