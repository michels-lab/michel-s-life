#!/usr/bin/env python3
"""Compare the packaged Windows interior with the owner-approved 3.0.238 bundle."""
import argparse
import hashlib
import zipfile
from pathlib import Path

def validate(baseline, candidate, version, chapter_fix=False):
    if chapter_fix and version != '3.0.241':
        raise ValueError('Chapter repair exception is version-specific')
    with zipfile.ZipFile(baseline) as old, zipfile.ZipFile(candidate) as new:
        def files(z):
            names=[i.filename for i in z.infolist() if not i.is_dir()]
            if len(names)!=len(set(names)):
                raise ValueError("duplicate ZIP members")
            return set(names)
        a,b=files(old),files(new)
        if a!=b:
            raise ValueError("Changed asset inventory: "+str(sorted(a^b)))
        changed=[]
        for name in sorted(a):
            # Only the already-authorized official studio mark restoration may differ.
            if not chapter_fix and name=="assets/michels_lab_mark.png":
                continue
            if chapter_fix and name=="index.html":
                continue  # Authorized chapter renderer repair; all other members are immutable.
            x,y=old.read(name),new.read(name)
            if name=="index.html":
                x=x.decode("utf-8").replace("\r\n","\n").replace("3.0.238",version).encode("utf-8")
                y=y.decode("utf-8").replace("\r\n","\n").encode("utf-8")
            if hashlib.sha256(x).digest()!=hashlib.sha256(y).digest():
                changed.append(name)
        if changed:
            raise ValueError("Unapproved interior change: "+", ".join(changed))
        if chapter_fix:
            print(f"PASS: {len(a)-1} non-index members match published 3.0.240 exactly")
        else:
            print(f"PASS: {len(a)} packaged interior files match approved 3.0.238 (version metadata and authorized studio mark excepted)")


def validate_focus_repair(baseline,candidate,version,focus_source):
    """Allow only the exact reviewed Focus module and a version-only index bump."""
    if version!="3.0.242":
        raise ValueError("Focus repair exception is version-specific")
    expected=Path(focus_source).read_bytes()
    if not expected:raise ValueError("Empty canonical Focus source")
    with zipfile.ZipFile(baseline) as old, zipfile.ZipFile(candidate) as new:
        def members(z):
            names=[i.filename for i in z.infolist() if not i.is_dir()]
            if len(names)!=len(set(names)):raise ValueError("duplicate ZIP members")
            return set(names)
        a,b=members(old),members(new)
        if a!=b or not {"index.html","focus-immersive.js"}.issubset(a):
            raise ValueError("Changed or incomplete asset inventory")
        if new.read("focus-immersive.js")!=expected or old.read("focus-immersive.js")==expected:
            raise ValueError("Focus module does not match the exact changed canonical source")
        for name in sorted(a-{"focus-immersive.js"}):
            x,y=old.read(name),new.read(name)
            if name=="index.html":
                x=x.decode("utf-8").replace("\r\n","\n").replace("3.0.241",version).encode("utf-8")
                y=y.decode("utf-8").replace("\r\n","\n").encode("utf-8")
            if x!=y:raise ValueError("Unapproved interior change: "+name)
        print(f"PASS: {len(a)-1} non-Focus members match published 3.0.241 (version-only index bump)")

if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--baseline",required=True)
    p.add_argument("--candidate",required=True)
    p.add_argument("--version",required=True)
    modes=p.add_mutually_exclusive_group()
    modes.add_argument("--chapter-fix",action="store_true")
    modes.add_argument("--focus-source")
    a=p.parse_args()
    if a.focus_source:validate_focus_repair(a.baseline,a.candidate,a.version,a.focus_source)
    else:validate(a.baseline,a.candidate,a.version,a.chapter_fix)
