#!/usr/bin/env python3
"""Audit every phase of the exact current public Windows archive and look for
byte-exact healthy originals at the same path in pinned historical archives.
No runtime fallback, regrading, publishing, or mutation of a release.
"""
import argparse
import hashlib
import io
import json
import re
import shutil
import tempfile
import urllib.request
import zipfile
from pathlib import Path
from PIL import Image
from verify_refined_ascent_bundle import PHASES, inventory

REPO = "https://github.com/michels-lab/michel-s-life-releases/releases/download/"
ARCHIVES = [
    ("v3.0.245", "c6ec99092a8aafdf5155586f0c39daeddf31faee6ead361fd7509be85ed90925"),
    ("v3.0.235-android-v0.2.24", "78029edc136f199e42464d48f9403b0551d3d4d23247679dc6043024a75db246"),
    ("v3.0.221", "ec60a70909c663b03ea817c1d07f51df0fe9d3d37d39647cfa7304059aae4f5d"),
    ("v3.0.207", "001f8895919b22d01a3385888b1e2283317e56f01f59da17a40e8f01f00fd13f"),
    ("v3.0.201-bootstrap", "d94d7371e979cc8274bd6e571a0240113ad434c1980be7d197b5a18962a8ac7e"),
]

def sha(data):
    return hashlib.sha256(data).hexdigest()

def quality(data):
    try:
        with Image.open(io.BytesIO(data)) as im:
            im.load()
            w,h=im.size
            if im.format!="JPEG": raise ValueError("not JPEG")
            sample=im.convert("RGB").resize((64,36),Image.Resampling.BILINEAR)
            values=[.2126*r+.7152*g+.0722*b for r,g,b in sample.getdata()]
            peak=max(values); spread=peak-min(values)
            return dict(width=w,height=h,max=round(peak,3),range=round(spread,3),
                        healthy=w>=64 and h>=36 and peak>18 and spread>8,sha256=sha(data))
    except Exception as ex:
        return dict(healthy=False,error=str(ex),sha256=sha(data))

def fetch(tag,digest,path):
    req=urllib.request.Request(REPO+tag+"/AppBundle.zip",headers={"User-Agent":"Michel-Life-verified-artwork-audit"})
    with urllib.request.urlopen(req,timeout=120) as src,path.open("wb") as dst:
        shutil.copyfileobj(src,dst)
    with path.open("rb") as f:
        if hashlib.file_digest(f,"sha256").hexdigest()!=digest:
            raise ValueError("Published bundle hash mismatch: "+tag)

def audit(index, output):
    output.mkdir(parents=True,exist_ok=True)
    match=re.findall(r"const CHAPTERS\s*=\s*\{(.*?)\n\};",index,re.S)
    if len(match)!=1:raise ValueError("Ambiguous canonical Chapter catalogue")
    packs=re.findall(r"\b([a-z][a-z0-9_]*)\s*:\s*\{name:",match[0])
    if not packs or len(set(packs))!=len(packs):raise ValueError("Invalid catalogue")
    required=[f"sky/chapter_scene_packs/{p}/{s}.jpg" for p in packs for s in (*PHASES,"preview")]
    records={}; recovered={}; failures=[]
    with tempfile.TemporaryDirectory() as temp:
        path=Path(temp)/"AppBundle.zip"
        for i,(tag,digest) in enumerate(ARCHIVES):
            if i and not failures: break
            fetch(tag,digest,path)
            with zipfile.ZipFile(path) as z:
                names=inventory(z)
                target=required if i==0 else list(failures)
                for name in target:
                    if name not in names:
                        result={"healthy":False,"error":"missing exact path"}
                    else:
                        data=z.read(name);result=quality(data)
                    records.setdefault(name,[]).append({"tag":tag,"bundle_sha256":digest,**result})
                    if i==0 and not result["healthy"]:failures.append(name)
                    elif i and result["healthy"]:
                        dest=output/"recovered"/name
                        dest.parent.mkdir(parents=True,exist_ok=True);dest.write_bytes(data)
                        recovered[name]={"tag":tag,"bundle_sha256":digest,"sha256":result["sha256"]}
                        failures.remove(name)
            path.unlink()
    report={"baseline":ARCHIVES[0][0],"packs":packs,"required":len(required),"recovered":recovered,
            "unresolved":failures,"files":records}
    (output/"chapter-artwork-audit.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(json.dumps({k:v for k,v in report.items() if k!="files"},indent=2))
    return not failures

if __name__=="__main__":
    p=argparse.ArgumentParser();p.add_argument("--index",required=True);p.add_argument("--output",required=True)
    args=p.parse_args()
    raise SystemExit(0 if audit(Path(args.index).read_text(encoding="utf-8"),Path(args.output)) else 2)
