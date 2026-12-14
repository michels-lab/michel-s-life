#!/usr/bin/env python3
"""Repair only the 12 proven near-black Chapter JPEGs in the build archive.

Historical original search 49274901377 returned no healthy copy for these
exact paths. Use each world's own existing afternoon composition as source,
with deterministic separate night/late color grades. This is regenerated
artwork, not a recovered original, and not a CSS/runtime fallback. Preserve
every other member and all historical release bytes.
"""
import argparse
import hashlib
import io
import json
import tempfile
import zipfile
from pathlib import Path

WORLDS = ("mesoamerican_empire", "brutalist_megastructures", "celestial_citadel",
          "frostveil_bastion", "sunken_sanctuary", "verdant_monoliths")
PHASES = ("night", "late")
ROOT = "sky/chapter_scene_packs"
METHOD = "same-world-afternoon-night-grade-v1"

def sha(data):
    return hashlib.sha256(data).hexdigest()

def metrics(data):
    from PIL import Image, ImageStat
    with Image.open(io.BytesIO(data)) as image:
        if image.format != "JPEG":
            raise ValueError("Expected original JPEG")
        image.load()
        small = image.convert("RGB").resize((64, 36), Image.Resampling.BILINEAR).convert("L")
        lo, hi = small.getextrema()
        stats = ImageStat.Stat(small)
        return {"width":image.width,"height":image.height,"min":lo,"max":hi,
                "range":hi-lo,"mean":round(stats.mean[0],3),"stddev":round(stats.stddev[0],3)}

def healthy(stat):
    return stat["width"] >= 64 and stat["height"] >= 36 and stat["max"] > 18 and stat["range"] > 8

def grade(data, phase):
    from PIL import Image, ImageEnhance
    if phase not in PHASES:
        raise ValueError("Unsupported night phase")
    with Image.open(io.BytesIO(data)) as source:
        source.load()
        image=ImageEnhance.Color(source.convert("RGB")).enhance(.68 if phase=="night" else .53)
        # Nonlinear channel curves preserve architecture and spatial details,
        # with a cooler night sky and deeper late-night exposure. No new scene,
        # overlays, external material, labels or generic substitute.
        curves = ((6,111,.91),(10,143,.89),(17,190,.86)) if phase=="night" else (
                  (4,79,.95),(7,108,.93),(15,158,.90))
        bands=[]
        for band,(floor,peak,gamma) in zip(image.split(),curves):
            lut=[round(floor+(peak-floor)*(v/255)**gamma) for v in range(256)]
            bands.append(band.point(lut))
        result=Image.merge("RGB",bands)
        out=io.BytesIO()
        result.save(out,format="JPEG",quality=94,subsampling=0,optimize=False,progressive=False)
        return out.getvalue()

def plan(z):
    names=z.namelist()
    if len(names)!=len(set(n.casefold() for n in names)):
        raise ValueError("Duplicate archive members")
    changes={}; rows=[]
    for world in WORLDS:
        donor=f"{ROOT}/{world}/afternoon.jpg"
        original=z.read(donor)
        donor_metrics=metrics(original)
        if not healthy(donor_metrics) or donor_metrics["range"]<30:
            raise ValueError("Unusable same-world source: "+donor)
        generated=set()
        for phase in PHASES:
            target=f"{ROOT}/{world}/{phase}.jpg"
            old=z.read(target); before=metrics(old)
            if healthy(before):
                # Future genuinely healthy approved variants are not replaced.
                continue
            new=grade(original,phase); after=metrics(new)
            if not healthy(after) or after["range"]<25 or after["max"]<50 or after["stddev"]<4:
                raise ValueError("Grade failed visual detail gate: "+target)
            if (after["width"],after["height"])!=(before["width"],before["height"]):
                raise ValueError("Scene dimensions changed: "+target)
            digest=sha(new)
            if digest in generated:
                raise ValueError("Night and late must not share identical art")
            generated.add(digest)
            changes[target]=new
            rows.append({"path":target,"source":donor,"method":METHOD,
                         "old_sha256":sha(old),"source_sha256":sha(original),"new_sha256":digest,
                         "before":before,"after":after})
    return changes,rows

def repair(bundle,receipt):
    bundle=Path(bundle);receipt=Path(receipt)
    temp=None
    try:
        with zipfile.ZipFile(bundle) as z:
            changes,rows=plan(z)
            if changes:
                with tempfile.NamedTemporaryFile(dir=bundle.parent,suffix=".zip",delete=False) as f:
                    temp=Path(f.name)
                with zipfile.ZipFile(temp,"w",zipfile.ZIP_DEFLATED,compresslevel=6) as out:
                    for info in z.infolist():
                        name=info.filename
                        out.writestr(info,changes[name] if name in changes else z.read(info))
        if temp is not None:
            with zipfile.ZipFile(temp) as z:
                if z.testzip() is not None or plan(z)[0]:
                    raise ValueError("Repaired archive failed readback")
            temp.replace(bundle)
        receipt.parent.mkdir(parents=True,exist_ok=True)
        receipt.write_text(json.dumps({"method":METHOD,"regenerated":rows,
            "count":len(rows),"historical_originals_recovered":False},indent=2)+"\n",encoding="utf-8")
        print(f"Chapter source art: {len(rows)} regenerated variants; original archive history unchanged.")
    finally:
        if temp is not None and temp.exists(): temp.unlink()

if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--bundle",required=True)
    p.add_argument("--receipt",required=True)
    a=p.parse_args()
    repair(a.bundle,a.receipt)
