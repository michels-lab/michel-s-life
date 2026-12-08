#!/usr/bin/env python3
"""Fail-closed local Windows build bootstrap, bundle proof, and atomic export."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import struct
import tempfile
import urllib.request
import zipfile

from download_latest_michels_life_bundle import download

REPO = "michels-lab/michel-s-life-releases"
BASE = f"https://github.com/{REPO}/releases/download/"
TAG = r"v\d+\.\d+\.\d+(?:-android-v\d+\.\d+\.\d+)?"
BRAND = ("michel_duarte_avatar.jpg", "michels_life_logo.webp", "michels_life_app_icon.svg",
         "michels_life_mark.svg", "michels_life_lockup.svg", "michels_lab_mark.png", "michels_lab_lockup.png")
MODULES = ("index.html", "i18n.js", "focus-immersive.js", "personal-alarms.js",
           "motivation-immersive.js", "settings-color-floating-preview.js")


def digest(path):
    with Path(path).open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def select_asset(release, requested=""):
    tag = release.get("tag_name", "")
    if not isinstance(tag, str) or not re.fullmatch(TAG, tag) or release.get("draft") is not False or release.get("prerelease") is not False:
        raise ValueError("Not a final Michel's Life release")
    url = BASE + tag + "/AppBundle.zip"
    assets = [a for a in release.get("assets", []) if a.get("name") == "AppBundle.zip"]
    if len(assets) != 1 or assets[0].get("browser_download_url") != url or (requested and requested != url):
        raise ValueError("Missing, ambiguous or noncanonical bootstrap asset")
    size = assets[0].get("size")
    checksum = assets[0].get("digest")
    if type(size) is not int or size < 1024:
        raise ValueError("Invalid bootstrap size")
    if checksum is not None and not re.fullmatch(r"sha256:[0-9a-f]{64}", checksum):
        raise ValueError("Invalid bootstrap digest metadata")
    return {"tag": tag, "url": url, "size": size, "published_digest": checksum}


def select_newest(releases):
    candidates = []
    for release in releases:
        if not isinstance(release, dict):
            continue
        tag = release.get("tag_name", "")
        if not isinstance(tag, str) or not re.fullmatch(TAG, tag) or release.get("draft") is not False or release.get("prerelease") is not False:
            continue
        # Releases without a desktop AppBundle (e.g. Android-only releases) are not candidates.
        if not any(isinstance(a, dict) and a.get("name") == "AppBundle.zip" for a in release.get("assets", [])):
            continue
        proof = select_asset(release)
        version = tuple(map(int, tag.split("-")[0][1:].split(".")))
        candidates.append((version, proof))
    if not candidates:
        raise ValueError("No official stable Windows bootstrap")
    newest = max(v for v, _ in candidates)
    matches = [p for v, p in candidates if v == newest]
    if len(matches) != 1:
        raise ValueError("Ambiguous newest Windows bootstrap; pin an official asset")
    return matches[0]


def metadata(suffix):
    req = urllib.request.Request(f"https://api.github.com/repos/{REPO}/releases" + (suffix if suffix.startswith("?") else "/" + suffix),
                                 headers={"User-Agent": "michels-life-local-build", "Accept": "application/vnd.github+json"})
    with urllib.request.urlopen(req, timeout=30) as response:
        return json.load(response)


def bootstrap(output, receipt, url=""):
    if url:
        match = re.fullmatch(re.escape(BASE) + "(" + TAG + r")/AppBundle\.zip", url)
        if not match:
            raise ValueError("Explicit bootstrap must be a pinned official Michel's Life asset")
        proof = select_asset(metadata("tags/" + match.group(1)), url)
    else:
        releases = []
        for page in range(1, 11):
            batch = metadata(f"?per_page=100&page={page}")
            if not isinstance(batch, list):
                raise ValueError("Invalid release catalog")
            releases.extend(batch)
            if len(batch) < 100:
                break
        else:
            raise ValueError("Release history exceeds bounded scan; pin an official asset")
        proof = select_newest(releases)
    # The public asset requires no token. Prevent the legacy downloader from
    # sending a caller's GitHub credential to a redirected download endpoint.
    os.environ.pop("GITHUB_TOKEN", None)
    output = Path(output)
    receipt = Path(receipt)
    output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=output.parent) as tmp:
        candidate = Path(tmp) / "AppBundle.zip"
        download(proof["url"], candidate)
        proof["downloaded_sha256"] = digest(candidate)
        if candidate.stat().st_size != proof["size"]:
            raise ValueError("Bootstrap byte count mismatch")
        if proof["published_digest"] and proof["published_digest"] != "sha256:" + proof["downloaded_sha256"]:
            raise ValueError("Bootstrap published digest mismatch")
        candidate.replace(output)
    receipt.write_text(json.dumps(proof, indent=2) + "\n", encoding="utf-8")


def verify_bundle(bundle, root, version):
    root = Path(root)
    files = {name: root / "src/MichelsLife/frontend" / name for name in MODULES}
    files.update({"assets/" + name: root / "branding" / name for name in BRAND})
    with zipfile.ZipFile(bundle) as z:
        names = z.namelist()
        for name, source in files.items():
            if names.count(name) != 1 or hashlib.sha256(z.read(name)).hexdigest() != digest(source):
                raise ValueError("Missing, duplicated or stale bundled source: " + name)
        index = z.read("index.html").decode("utf-8")
        markers = (f"const VERSION='{version}'",
                   f"window.__MICHELS_LIFE_BUILD__='{version}'",
                   f"shell.dataset.v30171Canonical='{version}';")
        if not all(marker in index for marker in markers):
            raise ValueError("Frontend version does not match Windows build version")
        if z.testzip() is not None:
            raise ValueError("Corrupt packaged bundle")
    return {name: digest(source) for name, source in files.items()}


def verify_pe(path, name):
    # An MZ prefix alone is not a valid Windows executable. Require a bounded
    # DOS header pointer, PE signature and a real supported COFF machine type.
    with Path(path).open("rb") as f:
        dos = f.read(64)
        if len(dos) != 64 or dos[:2] != b"MZ":
            raise ValueError("Invalid Windows executable: " + name)
        offset = struct.unpack_from("<I", dos, 60)[0]
        if offset < 64 or offset > Path(path).stat().st_size - 24:
            raise ValueError("Invalid PE header offset: " + name)
        f.seek(offset)
        header = f.read(24)
        machine, sections = struct.unpack_from("<HH", header, 4)
        optional_size = struct.unpack_from("<H", header, 20)[0]
        if (header[:4] != bytes.fromhex("50 45 00 00") or machine not in (0x14c, 0x8664) or
                not sections or optional_size < 2 or
                offset + 24 + optional_size + sections * 40 > Path(path).stat().st_size):
            raise ValueError("Invalid PE header: " + name)
        magic = struct.unpack("<H", f.read(2))[0]
        if magic != (0x20b if machine == 0x8664 else 0x10b):
            raise ValueError("Invalid PE optional header: " + name)
        if "-Portable-" in name and machine != 0x8664:
            raise ValueError("Portable executable must be x64: " + name)


def publish(destination, version, revision, source_state, root, portable, setup, bundle, icon, receipt):
    if not re.fullmatch(r"\d+\.\d+\.\d+", version):
        raise ValueError("Invalid Windows version")
    if revision != "source-copy" and not re.fullmatch(r"[0-9a-f]{40}", revision):
        raise ValueError("Invalid source revision")
    if source_state not in {"unknown", "dirty", "clean-before-copy"}:
        raise ValueError("Invalid source state")
    destination = Path(destination)
    if destination.exists():
        raise FileExistsError(destination)
    bundle_proof = verify_bundle(bundle, root, version)
    files = {f"MichelsLife-Portable-v{version}.exe": Path(portable),
             f"MichelsLife-Setup-v{version}.exe": Path(setup),
             "AppBundle.zip": Path(bundle), "michels_life_icon.ico": Path(icon)}
    for name, path in files.items():
        if not path.is_file() or path.stat().st_size == 0:
            raise ValueError("Missing artifact: " + name)
        if name.endswith(".exe"):
            verify_pe(path, name)
    bootstrap_proof = json.loads(Path(receipt).read_text(encoding="utf-8"))
    destination.parent.mkdir(parents=True, exist_ok=True)
    stage = Path(tempfile.mkdtemp(prefix=".ml-build-", dir=destination.parent))
    try:
        artifacts = {}
        for name, src in files.items():
            target = stage / name
            shutil.copyfile(src, target)
            value = digest(target)
            if value != digest(src):
                raise ValueError("Artifact copy mismatch: " + name)
            artifacts[name] = {"sha256": value, "size": target.stat().st_size}
            (stage / (name + ".sha256")).write_text(f"{value}  {name}\n", encoding="ascii")
        manifest = {"schema": 1, "kind": "local-build-not-official-release", "version": version,
                    "source_revision_before_copy": revision, "source_state_before_copy": source_state,
                    "installed_runtime_verified": False, "official_signing_verified": False,
                    "bootstrap": bootstrap_proof, "bundle_source_hashes": bundle_proof, "artifacts": artifacts}
        (stage / "BUILD_INFO.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
        if destination.exists():
            raise FileExistsError(destination)
        stage.rename(destination)
    finally:
        if stage.exists():
            shutil.rmtree(stage)
    return manifest


def main():
    parser = argparse.ArgumentParser()
    sub = parser.add_subparsers(dest="command", required=True)
    p = sub.add_parser("bootstrap")
    p.add_argument("--output", required=True)
    p.add_argument("--receipt", required=True)
    p.add_argument("--url", default="")
    p = sub.add_parser("verify-bundle")
    p.add_argument("--bundle", required=True)
    p.add_argument("--root", required=True)
    p.add_argument("--version", required=True)
    p = sub.add_parser("publish")
    for arg in ("destination", "version", "revision", "source-state", "root", "portable", "setup", "bundle", "icon", "receipt"):
        p.add_argument("--" + arg, required=True)
    args = vars(parser.parse_args())
    command = args.pop("command")
    {"bootstrap": bootstrap, "verify-bundle": verify_bundle, "publish": publish}[command](**args)


if __name__ == "__main__":
    main()
