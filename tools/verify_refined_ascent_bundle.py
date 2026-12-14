#!/usr/bin/env python3
"""Pin the exact approved Chapter catalogue and preserve unrelated artwork."""
import argparse
import collections
import re
import zipfile
from pathlib import Path

PHASES = ("dawn", "morning", "noon", "afternoon", "night", "late")
BRAND = ("michels_life_app_icon.svg", "michels_life_mark.svg", "michels_life_lockup.svg")

def inventory(z):
    names = [i.filename for i in z.infolist() if not i.is_dir()]
    counts = collections.Counter(n.casefold() for n in names)
    duplicates = sorted(n for n, count in counts.items() if count != 1)
    if duplicates:
        raise ValueError("Duplicate archive members: " + ", ".join(duplicates))
    return set(names)

def chapter_inventory(z, index):
    matches = re.findall(r"const CHAPTERS\s*=\s*\{(.*?)\n\};", index, re.S)
    if len(matches) != 1:
        raise ValueError("Expected one authoritative Chapter catalogue")
    packs = re.findall(r"\b([a-z][a-z0-9_]*)\s*:\s*\{name:", matches[0])
    if not packs or len(packs) != len(set(packs)):
        raise ValueError("Invalid Chapter catalogue")
    names = inventory(z)
    required = {f"sky/chapter_scene_packs/{p}/{s}.jpg" for p in packs for s in (*PHASES, "preview")}
    missing = sorted(required - names)
    if missing:
        raise ValueError("Missing original Chapter artwork: " + ", ".join(missing))
    for name in sorted(required):
        data = z.read(name)
        if len(data) < 4 or not data.startswith(b"\xff\xd8") or not data.endswith(b"\xff\xd9"):
            raise ValueError("Invalid/truncated Chapter JPEG: " + name)
    return len(packs), len(required)

def validate_candidate(baseline, candidate, index, branding, repair_art=False):
    source = Path(index).read_bytes()
    allowed = {"index.html": source}
    allowed.update({f"assets/{name}": (Path(branding)/name).read_bytes() for name in BRAND})
    with zipfile.ZipFile(baseline) as old, zipfile.ZipFile(candidate) as new:
        left, right = inventory(old), inventory(new)
        if left != right:
            raise ValueError(f"Asset inventory changed: removed={sorted(left-right)}, added={sorted(right-left)}")
        if repair_art:
            from repair_chapter_night_assets import plan
            repaired, rows = plan(old)
            if len(repaired) != 12 or len(rows) != 12:
                raise ValueError("Expected exactly twelve documented damaged assets in pinned 3.0.245 baseline")
            allowed.update(repaired)
        if not set(allowed).issubset(right):
            raise ValueError("Missing canonical brand or index")
        for name in sorted(right):
            want = allowed[name] if name in allowed else old.read(name)
            if new.read(name) != want:
                raise ValueError("Unexpected packaged resource bytes: " + name)
        count = chapter_inventory(new, source.decode("utf-8"))
        if repair_art:
            from repair_chapter_night_assets import verify_catalog
            verify_catalog(new,source.decode("utf-8"))
        return count

if __name__ == "__main__":
    p = argparse.ArgumentParser()
    for name in ("baseline", "candidate", "index", "branding"):
        p.add_argument("--"+name, required=True)
    p.add_argument('--repair-art',action='store_true')
    args = p.parse_args()
    packs, assets = validate_candidate(args.baseline,args.candidate,args.index,args.branding,args.repair_art)
    print(f"Verified {packs} Chapter packs, {assets} original artwork files, canonical brand and unchanged remaining resources.")
