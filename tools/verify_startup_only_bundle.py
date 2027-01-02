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

def validate_language_repair(baseline,candidate,version,language_source):
    validate_exact_module_repair(baseline,candidate,version,language_source,"3.0.246","3.0.247","i18n.js")

def validate_native_only(baseline,candidate,version):
    """The native-only candidate must preserve every frontend byte except version metadata."""
    previous={"3.0.244":"3.0.243","3.0.245":"3.0.244","3.0.248":"3.0.247"}.get(version)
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

def validate_chapter_recovery_candidate(baseline,candidate,version,source):
    """Combined stable candidate: exact generated source and unchanged non-Chapter bytes."""
    if version!="3.0.245":
        raise ValueError("Chapter recovery candidate comparison is version-specific")
    def members(z):
        names=[i.filename for i in z.infolist() if not i.is_dir()]
        if len(names)!=len(set(names)) or len({x.casefold() for x in names})!=len(names):
            raise ValueError("duplicate ZIP members")
        return set(names)
    def outside_chapter(text):
        start="function setChapter(id){"
        end="function clearSurface(el){"
        if text.count(start)!=1 or text.count(end)!=1:
            raise ValueError("Canonical Chapter renderer boundary missing or ambiguous")
        a=text.index(start);b=text.index(end,a)
        return text[:a]+text[b:]
    with zipfile.ZipFile(baseline) as old, zipfile.ZipFile(candidate) as new:
        a,b=members(old),members(new)
        if a!=b or "index.html" not in a:
            raise ValueError("Changed or incomplete asset inventory")
        for name in sorted(a-{"index.html"}):
            if old.read(name)!=new.read(name):
                raise ValueError("Unapproved interior change: "+name)
        candidate_bytes=new.read("index.html")
        if candidate_bytes!=Path(source).read_bytes():
            raise ValueError("Candidate index differs from generated canonical source")
        x=old.read("index.html").decode("utf-8").replace("\r\n","\n").replace("3.0.244",version)
        y=candidate_bytes.decode("utf-8").replace("\r\n","\n")
        if x==y or outside_chapter(x)!=outside_chapter(y):
            raise ValueError("Chapter recovery delta missing or exceeds canonical renderer")
        print(f"PASS: {len(a)-1} non-index members unchanged, exact generated Chapter-only index")

if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--baseline",required=True)
    p.add_argument("--candidate",required=True)
    p.add_argument("--version",required=True)
    modes=p.add_mutually_exclusive_group()
    modes.add_argument("--chapter-fix",action="store_true")
    modes.add_argument("--focus-source")
    modes.add_argument("--alarm-source")
    modes.add_argument("--language-source")
    modes.add_argument("--native-only",action="store_true")
    modes.add_argument("--chapter-recovery-source")
    a=p.parse_args()
    if a.chapter_recovery_source:validate_chapter_recovery_candidate(a.baseline,a.candidate,a.version,a.chapter_recovery_source)
    elif a.focus_source:validate_focus_repair(a.baseline,a.candidate,a.version,a.focus_source)
    elif a.alarm_source:validate_alarm_repair(a.baseline,a.candidate,a.version,a.alarm_source)
    elif a.language_source:validate_language_repair(a.baseline,a.candidate,a.version,a.language_source)
    elif a.native_only:validate_native_only(a.baseline,a.candidate,a.version)
    else:validate(a.baseline,a.candidate,a.version,a.chapter_fix)
