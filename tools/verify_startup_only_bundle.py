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


def validate_exact_module_repair(baseline,candidate,version,source,previous,target,module):
    """Permit one exact canonical module plus version-only index metadata."""
    if version!=target:raise ValueError("Module repair exception is version-specific")
    expected=Path(source).read_bytes()
    if not expected:raise ValueError("Empty canonical module")
    with zipfile.ZipFile(baseline) as old, zipfile.ZipFile(candidate) as new:
        def members(z):
            names=[i.filename for i in z.infolist() if not i.is_dir()]
            if len(names)!=len(set(names)) or len({x.casefold() for x in names})!=len(names):
                raise ValueError("duplicate ZIP members")
            return set(names)
        a,b=members(old),members(new)
        if a!=b or not {"index.html",module}.issubset(a):
            raise ValueError("Changed or incomplete asset inventory")
        if new.read(module)!=expected or old.read(module)==expected:
            raise ValueError("Module does not match the exact changed canonical source")
        for name in sorted(a-{module}):
            x,y=old.read(name),new.read(name)
            if name=="index.html":
                x=x.decode("utf-8").replace("\r\n","\n").replace(previous,version).encode("utf-8")
                y=y.decode("utf-8").replace("\r\n","\n").encode("utf-8")
            if x!=y:raise ValueError("Unapproved interior change: "+name)
        print(f"PASS: {len(a)-1} non-{module} members match published {previous} (version-only index bump)")

def validate_focus_repair(baseline,candidate,version,focus_source):
    validate_exact_module_repair(baseline,candidate,version,focus_source,"3.0.241","3.0.242","focus-immersive.js")

def validate_alarm_repair(baseline,candidate,version,alarm_source):
    validate_exact_module_repair(baseline,candidate,version,alarm_source,"3.0.242","3.0.243","personal-alarms.js")

def validate_native_only(baseline,candidate,version):
    """The native-only candidate must preserve every frontend byte except version metadata."""
    previous={"3.0.244":"3.0.243","3.0.245":"3.0.244"}.get(version)
    if previous is None:
        raise ValueError("Native-only comparison is version-specific")
    with zipfile.ZipFile(baseline) as old, zipfile.ZipFile(candidate) as new:
        def members(z):
            names=[i.filename for i in z.infolist() if not i.is_dir()]
            if len(names)!=len(set(names)) or len({x.casefold() for x in names})!=len(names):
                raise ValueError("duplicate ZIP members")
            return set(names)
        a,b=members(old),members(new)
        if a!=b or "index.html" not in a:
            raise ValueError("Changed or incomplete asset inventory")
        for name in sorted(a):
            x,y=old.read(name),new.read(name)
            if name=="index.html":
                old_text=x.decode("utf-8").replace("\r\n","\n")
                new_text=y.decode("utf-8").replace("\r\n","\n")
                if previous not in old_text or previous in new_text or version not in new_text:
                    raise ValueError("Invalid native-only frontend version transition")
                x=old_text.replace(previous,version).encode("utf-8")
                y=new_text.encode("utf-8")
            if x!=y:raise ValueError("Unapproved native-only interior change: "+name)
        print(f"PASS: {len(a)} packaged members match published {previous} (version-only index bump)")

if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--baseline",required=True)
    p.add_argument("--candidate",required=True)
    p.add_argument("--version",required=True)
    modes=p.add_mutually_exclusive_group()
    modes.add_argument("--chapter-fix",action="store_true")
    modes.add_argument("--focus-source")
    modes.add_argument("--alarm-source")
    modes.add_argument("--native-only",action="store_true")
    a=p.parse_args()
    if a.focus_source:validate_focus_repair(a.baseline,a.candidate,a.version,a.focus_source)
    elif a.alarm_source:validate_alarm_repair(a.baseline,a.candidate,a.version,a.alarm_source)
    elif a.native_only:validate_native_only(a.baseline,a.candidate,a.version)
    else:validate(a.baseline,a.candidate,a.version,a.chapter_fix)
