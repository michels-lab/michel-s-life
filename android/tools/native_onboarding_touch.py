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
import subprocess
import time
import xml.etree.ElementTree as ET
from pathlib import Path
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
    m=(re.search(r"Override size:\s*([0-9]+)x([0-9]+)",raw)
       or re.search(r"Physical size:\s*([0-9]+)x([0-9]+)",raw))
    if not m:
        raise RuntimeError("Cannot resolve actual native device geometry")
    return int(m.group(1)),int(m.group(2))


def parse_webview_bounds(xml, size):
    """Use the installed app's unique native WebView rectangle, not screen edges."""
    root = ET.fromstring(xml)
    candidates = set()
    for node in root.iter("node"):
        if node.get("package") != PKG or node.get("class") != "android.webkit.WebView":
            continue
        match = re.fullmatch(r"\[(\d+),(\d+)\]\[(\d+),(\d+)\]", node.get("bounds", ""))
        if match:
            left, top, right, bottom = map(int, match.groups())
            if 0 <= left < right <= size[0] and 0 <= top < bottom <= size[1]:
                candidates.add((left, top, right, bottom))
    if len(candidates) != 1:
        raise RuntimeError("Cannot verify a unique actual native WebView rectangle")
    return candidates.pop()


def parse_native_layout_log(raw, size):
    # Only accept the exact native geometry marker emitted by the installed
    # debuggable app. Never accept unrelated accessibility nodes or guess offsets.
    matches = re.findall(r"webview_bounds=(-?\d+),(-?\d+),(-?\d+),(-?\d+)", raw)
    if not matches:
        raise RuntimeError("Missing native WebView layout evidence")
    left, top, right, bottom = map(int, matches[-1])
    if not (0 <= left < right <= size[0] and 0 <= top < bottom <= size[1]):
        raise RuntimeError("Invalid native WebView layout evidence")
    return left, top, right, bottom


def native_webview_bounds(size):
    pid = adb("shell", "pidof", PKG)
    if not re.fullmatch(r"[0-9]+", pid):
        raise RuntimeError("Cannot identify installed app for native layout evidence")
    raw = adb("logcat", "-d", "--pid="+pid, "-s", "MLNativeGeometry:I", "*:S")
    return parse_native_layout_log(raw, size)


def native_touch_point(point, viewport, bounds):
    left, top, right, bottom = bounds
    vw, vh = viewport
    sx, sy = (right-left)/vw, (bottom-top)/vh
    if abs(sx-sy)/max(sx,sy) > 0.05:
        raise RuntimeError("Native WebView and CSS viewport geometry disagree")
    px, py = float(point["x"]), float(point["y"])
    if not (0 < px < vw and 0 < py < vh):
        return None
    x, y = round(left + px*sx), round(top + py*sy)
    return (x, y) if left < x < right and top < y < bottom else None


def safe_stage(port):
    result=read_webview(port,STEP_JS)
    if not isinstance(result,dict):
        raise RuntimeError("Native WebView onboarding DOM did not return a stage")
    step=result.get("step")
    if step not in (1,2,3,"done","missing"):
        raise RuntimeError("Native WebView returned an invalid onboarding step")
    return result


# This listener runs only in the isolated debug CI WebView. It observes
# genuine browser input, does not inject touches or read any private state.
TRACE_JS = r"""(() => {
  if (!window.__mlNativeTouchTrace) {
    const counts = {pointerdown:0,pointerup:0,touchstart:0,touchend:0,click:0,buttonClick:0};
    Object.defineProperty(window,'__mlNativeTouchTrace',{value:counts});
    for (const type of ['pointerdown','pointerup','touchstart','touchend','click']) {
      window.addEventListener(type,e=>{
        if (!e.isTrusted) return;
        counts[type]++;
        if(type==='click'&&e.target?.closest?.('#mlv200Onboarding [data-mlv200-onboard]'))
          counts.buttonClick++;
      },{capture:true,passive:true});
    }
  }
  const v=window.visualViewport;
  return {counts:{...window.__mlNativeTouchTrace},
          viewport:{width:v?.width||innerWidth,height:v?.height||innerHeight,
            offsetLeft:v?.offsetLeft||0,offsetTop:v?.offsetTop||0,scale:v?.scale||1},
          editing:document.activeElement?.id==='mlv200Name'};
})()"""


def trace_delta(before, after):
    keys = ("pointerdown","pointerup","touchstart","touchend","click","buttonClick")
    return {k: max(0, int(after["counts"][k])-int(before["counts"][k])) for k in keys}


def touch_stage(port, expected, output):
    attach(port)
    size=screen_size()
    actual=safe_stage(port)
    if actual["step"]!=expected:
        raise RuntimeError(f"Expected native onboarding step {expected}; actual={actual['step']}")
    if not actual.get("enabled"):
        raise RuntimeError(f"Native onboarding step {expected} has a disabled action")
    viewport=actual.get("viewport",{})
    vw,vh=viewport.get("width"),viewport.get("height")
    if not all(isinstance(x,(int,float)) and 200<=x<=2600 for x in (vw,vh)):
        raise RuntimeError("Invalid real WebView viewport; cannot derive native tap coordinates")
    bounds=native_webview_bounds(size)
    goal=expected+1 if expected<3 else "done"
    attempts=[]
    for point in actual.get("points",[]):
        if not point.get("topmost"):
            continue
        xy=native_touch_point(point,(vw,vh),bounds)
        if xy is None:
            continue
        x,y=xy
        before=read_webview(port,TRACE_JS)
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
                    "webViewBounds":list(bounds),"cssViewport":[vw,vh],
                    "touch":{"x":x,"y":y},"attempts":attempts+[{"x":x,"y":y,"after":goal,"events":trace_delta(before,read_webview(port,TRACE_JS))}]
                },indent=2)+"\n",encoding="utf-8")
                print(f"PASS: actual ADB touch moved installed WebView {expected} -> {goal} at {x},{y}")
                return
            if current["step"]!=expected:
                raise RuntimeError(f"Native onboarding changed unexpectedly to {current['step']}")
            time.sleep(0.55)
        after=read_webview(port,TRACE_JS)
        attempts.append({"x":x,"y":y,"after":current["step"] if current else "unavailable",
                         "events":trace_delta(before,after),"visualViewport":after["viewport"],"editing":after["editing"]})
    Path(output).write_text(json.dumps({
        "native":True,"completed":False,"before":expected,
        "after":actual["step"],"attempts":attempts,
        "webViewBounds":list(bounds),"cssViewport":[vw,vh]
    },indent=2)+"\n",encoding="utf-8")
    raise RuntimeError(f"Native onboarding step {expected} did not advance after {len(attempts)} verified real taps")


def self_test():
    # Regression: the real WebView can be inset by system bars. The old
    # full-screen transform taps below the intended button on this fixture.
    xml = f'<hierarchy><node package="{PKG}" class="android.webkit.WebView" bounds="[0,90][1080,2250]"/></hierarchy>'
    bounds = parse_webview_bounds(xml, (1080,2400))
    assert bounds == (0,90,1080,2250)
    assert parse_native_layout_log("I MLNativeGeometry: webview_bounds=0,90,1080,2250", (1080,2400)) == bounds
    for invalid in ("unrelated log", "webview_bounds=0,0,1080,2500"):
        try:
            parse_native_layout_log(invalid, (1080,2400))
        except RuntimeError:
            pass
        else:
            raise AssertionError("invalid native layout evidence accepted")
    assert native_touch_point({"x":300,"y":670},(360,720),bounds) == (900,2100)
    assert round(670*2400/720) != 2100
    assert native_touch_point({"x":-1,"y":670},(360,720),bounds) is None
    for invalid in ("<hierarchy/>", xml.replace("</hierarchy>", f'<node package="{PKG}" class="android.webkit.WebView" bounds="[0,0][1080,2400]"/></hierarchy>')):
        try:
            parse_webview_bounds(invalid, (1080,2400))
        except RuntimeError:
            pass
        else:
            raise AssertionError("unverified native WebView rectangle accepted")
    try:
        native_touch_point({"x":300,"y":670},(360,800),bounds)
    except RuntimeError:
        pass
    else:
        raise AssertionError("inconsistent CSS/native scales accepted")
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
