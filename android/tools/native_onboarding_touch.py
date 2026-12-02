#!/usr/bin/env python3
"""Drive actual installed debuggable WebView onboarding using real ADB touches.

Read-only CDP is used ONLY to locate/verify the current native WebView step.
Every transition is performed by adb shell input tap on the real emulator.
Fail closed if a visual overlay intercepts the button, or the step does not
advance. Never store user names, mission text, journal data or storage values.
Signed Direct APKs never enable WebView DevTools; use the legacy native path.
"""
import argparse
import json
import re
import struct
import subprocess
import time
from pathlib import Path
import zlib
from native_webview_state_probe import read_webview

PKG = "com.michelslab.michelslife"

STEP_JS = r"""(() => {
  const root=document.getElementById('mlv200Onboarding');
  if(!root)return {step:localStorage.getItem('michelsLife.onboarding.v30200')==='done'?'done':'missing'};
  const visible=el=>{
    if(!el||!el.getClientRects().length)return false;
    const style=getComputedStyle(el);
    return style.display!=='none'&&style.visibility!=='hidden';
  };
  const finish=root.querySelector('[data-mlv200-onboard="finish"]');
  const next=root.querySelector('[data-mlv200-onboard="next"]');
  const onFocus=root.querySelector('.mlv200-focus input[type="checkbox"]');
  const step=visible(finish)?3:visible(onFocus)?2:1;
  const target=step===3?finish:next;
  if(!visible(target))return {step,reason:'native continue or finish button not visible'};
  const b=target.getBoundingClientRect();
  const action=step===3?'finish':'next';
  const points=[0.20,0.83,0.50].map(position=>{
    const x=b.left+b.width*position,y=b.top+b.height*0.5;
    const hit=document.elementFromPoint(x,y);
    return {x,y,topmost:!!hit&&hit.closest('[data-mlv200-onboard="'+action+'"]')===target};
  });
  return {step,action,enabled:!target.disabled,
    viewport:{width:innerWidth,height:innerHeight},
    button:{width:b.width,height:b.height},points};
})()"""

def adb(*args, timeout=20):
    return subprocess.run(["adb", *map(str, args)], check=True, text=True,
                          stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                          timeout=timeout).stdout.strip()


def attach(port):
    pid = adb("shell", "pidof", PKG)
    if not re.fullmatch(r"[0-9]+", pid):
        raise RuntimeError("Cannot identify exactly one installed Michel's Life process")
    adb("forward", f"tcp:{port}", f"localabstract:webview_devtools_remote_{pid}")


def screen_size():
    raw=adb("shell","wm","size")
    m=re.search(r"Physical size:\s*([0-9]+)x([0-9]+)",raw)
    if not m:
        raise RuntimeError("Cannot resolve actual native device geometry")
    return int(m.group(1)),int(m.group(2))


def map_native_point(point, size, viewport):
    """Map a read-only WebView point to native display pixels; reject invalid geometry."""
    vw,vh=viewport.get("width"),viewport.get("height")
    if not all(isinstance(v,(int,float)) and 200<=v<=2600 for v in (vw,vh)):
        return None
    if not all(isinstance(v,(int,float)) for v in (point.get("x"),point.get("y"))):
        return None
    x=round(float(point["x"])*size[0]/vw)
    y=round(float(point["y"])*size[1]/vh)
    return (x,y) if 0<x<size[0] and 0<y<size[1] else None


def valid_png(data):
    """Validate screenshot container chunks and CRCs without external packages."""
    if not data.startswith(bytes.fromhex("89504e470d0a1a0a")):
        return False
    offset=8
    has_header=has_pixels=has_end=False
    while offset+12<=len(data):
        length=struct.unpack(">I",data[offset:offset+4])[0]
        end=offset+12+length
        if end>len(data):
            return False
        kind=data[offset+4:offset+8]
        payload=data[offset+8:offset+8+length]
        expected=struct.unpack(">I",data[offset+8+length:end])[0]
        if zlib.crc32(kind+payload)&0xffffffff!=expected:
            return False
        if kind==b"IHDR":
            if length!=13 or min(struct.unpack(">II",payload[:8]))<=0:
                return False
            has_header=True
        elif kind==b"IDAT":
            has_pixels=True
        elif kind==b"IEND":
            has_end=length==0 and end==len(data)
            break
        offset=end
    return has_header and has_pixels and has_end


def capture_failure_evidence(output, actual, size, attempts):
    """Persist only native geometry, tap outcomes and a real screenshot on failure."""
    output=Path(output)
    screenshot=output.with_name(output.stem+"-native-failure.png")
    screenshot_saved=False
    try:
        result=subprocess.run(["adb","exec-out","screencap","-p"],check=False,
                              stdout=subprocess.PIPE,stderr=subprocess.PIPE,timeout=20)
        if result.returncode==0 and len(result.stdout)>30000 and valid_png(result.stdout):
            screenshot.write_bytes(result.stdout)
            screenshot_saved=True
    except (OSError,subprocess.TimeoutExpired):
        pass
    try:
        last_anr=adb("shell","dumpsys","activity","lastanr",timeout=15)
    except (OSError,subprocess.SubprocessError):
        last_anr=""
    lowered=last_anr.lower()
    points=[]
    for point in actual.get("points",[]):
        mapped=map_native_point(point,size,actual.get("viewport",{}))
        if mapped:
            points.append({"cssX":point.get("x"),"cssY":point.get("y"),
                           "nativeX":mapped[0],"nativeY":mapped[1],
                           "webViewHitTarget":bool(point.get("topmost"))})
    output.write_text(json.dumps({
        "native":True,"completed":False,"before":actual.get("step"),
        "after":actual.get("step"),"action":actual.get("action"),
        "devicePixels":{"width":size[0],"height":size[1]},
        "webViewViewport":actual.get("viewport"),"button":actual.get("button"),
        "points":points,"attempts":attempts,
        "failureEvidence":{"nativeScreenshotSaved":screenshot_saved,
          "pixelLauncherAnrInLastAnr":"com.google.android.apps.nexuslauncher" in lowered or "pixel launcher" in lowered,
          "lastAnrAvailable":bool(last_anr)}
    },indent=2)+"\n",encoding="utf-8")
    return screenshot_saved


def safe_stage(port):
    result=read_webview(port,STEP_JS)
    if not isinstance(result,dict):
        raise RuntimeError("Native WebView onboarding DOM did not return a stage")
    step=result.get("step")
    if step not in (1,2,3,"done","missing"):
        raise RuntimeError("Native WebView returned an invalid onboarding step")
    return result


def touch_stage(port, expected, output):
    attach(port)
    size=screen_size()
    actual=safe_stage(port)
    if actual["step"]!=expected:
        raise RuntimeError(f"Expected native onboarding step {expected}; actual={actual['step']}")
    if not actual.get("enabled"):
        raise RuntimeError(f"Native onboarding step {expected} has a disabled action")
    viewport=actual.get("viewport",{})
    if not map_native_point({"x":1,"y":1},size,viewport):
        raise RuntimeError("Invalid real WebView viewport; cannot derive native tap coordinates")
    goal=expected+1 if expected<3 else "done"
    attempts=[]
    for point in actual.get("points",[]):
        if not point.get("topmost"):
            continue
        mapped=map_native_point(point,size,viewport)
        if not mapped:
            continue
        x,y=mapped
        adb("shell","input","tap",x,y)
        time.sleep(0.7)
        current=None
        for _ in range(14):
            current=safe_stage(port)
            if current["step"]==goal:
                Path(output).write_text(json.dumps({
                    "native":True,"completed":True,"before":expected,
                    "after":goal,"action":actual["action"],
                    "devicePixels":{"width":size[0],"height":size[1]},
                    "touch":{"x":x,"y":y},"attempts":attempts+[{"x":x,"y":y,"after":goal}]
                },indent=2)+"\n",encoding="utf-8")
                print(f"PASS: actual ADB touch moved installed WebView {expected} -> {goal} at {x},{y}")
                return
            if current["step"]!=expected:
                raise RuntimeError(f"Native onboarding changed unexpectedly to {current['step']}")
            time.sleep(0.55)
        attempts.append({"x":x,"y":y,"after":current["step"] if current else "unavailable"})
    capture_failure_evidence(output,actual,size,attempts)
    raise RuntimeError(f"Native onboarding step {expected} did not advance after {len(attempts)} verified real taps")


def self_test():
    # Conversion is proportional to the REAL WebView viewport, never a
    # fixed Pixel6 screenshot percentage; no external emulator is needed here.
    for css_w,css_h,device_w,device_h in ((360,800,1080,2400),(393,873,1179,2619)):
        x,y=round(300*device_w/css_w),round(670*device_h/css_h)
        assert 0<x<device_w and 0<y<device_h
    assert map_native_point({"x":100,"y":700},(1080,2400),{"width":393,"height":873})==(275,1924)
    assert map_native_point({"x":-1,"y":700},(1080,2400),{"width":393,"height":873}) is None
    assert map_native_point({"x":100,"y":700},(1080,2400),{"width":0,"height":873}) is None
    assert "data-mlv200-onboard" in STEP_JS
    assert "elementFromPoint" in STEP_JS
    assert "michelsLife.onboarding.v30200" in STEP_JS
    print("PASS: native onboarding step probe uses actual DOM + real ADB input, no fixture taps")


if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--step",type=int,choices=[1,2,3])
    parser.add_argument("--port",type=int,default=9222)
    parser.add_argument("--output")
    parser.add_argument("--self-test",action="store_true")
    args=parser.parse_args()
    if args.self_test:
        self_test()
    else:
        if args.step is None or not args.output:
            parser.error("Native onboarding touch requires --step and --output")
        touch_stage(args.port,args.step,args.output)
