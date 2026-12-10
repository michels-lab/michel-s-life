"""Native floating focus source contract, including dismissal and single owner."""
from pathlib import Path
import json
import re
import subprocess
import unittest
ROOT=Path(__file__).resolve().parents[1]
def read(p):return (ROOT/p).read_text(encoding="utf-8")
def validate(code,shell,probe):
    for marker in ("window.FocusStoryV30162","api.remaining(s)","a.pauseFocus()","a.startFocus()",
                   "ShowWithoutActivation=>true","ShowInTaskbar=false;TopMost=true",
                   "_window.Dismiss.Click+=(_,_)=>Dismiss()","e.Cancel=true;Dismiss()",
                   "_dismissed=true;_window.Hide()","if(!Backgrounded){_dismissed=false;_window.Hide();return;}",
                   "private bool Backgrounded=>!_main.Visible||_main.WindowState==FormWindowState.Minimized",
                   "_main.Resize-=MainChanged","_poll.Stop();_poll.Dispose();_window.Dispose()"):
        assert marker in code, marker
    assert "deadlineAt=" not in code and "DateTime.Now" not in code
    assert "Application.Exit" not in code and "_main.Close(" not in code
    assert "FloatingFocusEnabled" in shell and "_focusMini?.Dispose();" in shell
    assert "native-floating-focus-close-keeps-app-and-session" in probe
    assert "graphics.CopyFromScreen" in probe
    assert "await ClickVisible(core,\"#mlv-desktop-focus-immersive [data-focus-action=minimize]\"" in probe
    assert "Focus did not return to navigable ready state" in probe
class Mini(unittest.TestCase):
    def setUp(self):
        self.code=read("src/MichelsLife/NativeFocusMini.cs")
        self.shell=read("src/MichelsLife/DesktopShell.cs")
        self.probe=read("src/MichelsLife/NativeVisualProbe.cs")
    def test_actual(self):validate(self.code,self.shell,self.probe)
    def test_music_uses_existing_owner_and_measured_text(self):
        for marker in ("MichelsLifeFocusAudio","toggleAmbientPlayback","moveAmbient?.(-1)","moveAmbient?.(1)","TextRenderer.MeasureText","ProbeTextFits"):
            self.assertIn(marker,self.code)
        self.assertIn("Native mini clock or button text clipped",self.probe)
        self.assertIn("Music changed timer state",self.probe)
        self.assertNotIn("new Audio(",self.code)
        js=read("src/MichelsLife/frontend/focus-immersive.js")
        quick=js.split('<div class="mlv-focus-quick-completion" role="group"',1)[1].split('<details class="mlv-focus-sound-details">',1)[0]
        for marker in ("previous-ambient","next-ambient","toggle-ambient","stop-ambient","data-mlv-ambient-volume","data-mlv-ambient-mode"):
            self.assertIn(marker,quick)
        self.assertEqual(js.count('<button type="button" class="mlv-focus-btn" data-mlv-audio="next-ambient"'),1)
    def test_stale_phase_and_music_commands_use_production_guard(self):
        def raw(name):
            return re.search(r'internal const string '+name+r'\s*=\s*"""([\s\S]*?)"""',self.code).group(1)
        scripts={name:raw(name) for name in ("ReadScript","PauseScript","ResumeScript","CommandGuardScript")}
        for name in ("MusicToggleScript","MusicPreviousScript","MusicNextScript"):
            scripts[name]=re.search(r'internal const string '+name+r'\s*=\s*"([^"]+)"',self.code).group(1)
        program=r"""
const assert=require('node:assert/strict'),vm=require('node:vm');
const scripts=JSON.parse(process.argv[1]);
let state={status:'running',mode:'work',phaseTotalMs:1500000,deadlineAt:1700000000000,remainingMs:1500000},scene='moonlight',playing=false,paused=0,resumed=0,moved=0,toggled=0;
const api={focusState:()=>state,remaining:()=>1000,pauseFocus:()=>{paused++;state={...state,status:'paused',deadlineAt:null,remainingMs:1000}},startFocus:()=>{resumed++;state={...state,status:'running',deadlineAt:1700000001000}}};
const audio={sceneId:()=>scene,sceneOptions:()=>[],ambientPlayback:()=>({paused:!playing}),canNavigateAmbient:()=>true,toggleAmbientPlayback:()=>{toggled++;playing=!playing;return true},moveAmbient:()=>{moved++;return true}};
let owner='synthetic-owner-A',nonce=0;
const freshDocument=()=>({FocusStoryV30162:api,MichelsLifeFocusAudio:audio,localStorage:{getItem:()=>owner},crypto:{randomUUID:()=>('00000000-0000-4000-8000-'+String(++nonce).padStart(12,'0'))}});
const ctx=vm.createContext({window:freshDocument()});
const read=()=>vm.runInContext(scripts.ReadScript,ctx);
const command=(shown,action,music=false)=>vm.runInContext(scripts.CommandGuardScript.replace(/__READ__|__ACTION__|__MUSIC__|__PHASE__/g,token=>({'__READ__':scripts.ReadScript,'__ACTION__':scripts[action],'__MUSIC__':JSON.stringify(music?shown.musicStamp:null),'__PHASE__':JSON.stringify(shown.phaseStamp)})[token]),ctx);
const first=read();
state={...state,mode:'break',phaseTotalMs:300000,deadlineAt:1700000002000};
assert.equal(command(first,'PauseScript'),false);assert.equal(paused,0);
const current=read();assert.equal(command(current,'PauseScript'),true);assert.equal(paused,1);
assert.equal(command(current,'PauseScript'),false);
const oldPaused=read();state={...state,remainingMs:2000};
assert.equal(command(oldPaused,'ResumeScript'),false);assert.equal(resumed,0);
assert.equal(command(read(),'ResumeScript'),true);assert.equal(resumed,1);
const oldMusic=read();scene='celestial';assert.equal(command(oldMusic,'MusicNextScript',true),false);assert.equal(moved,0);
assert.equal(command(read(),'MusicNextScript',true),true);assert.equal(moved,1);
const oldToggle=read();playing=true;assert.equal(command(oldToggle,'MusicToggleScript',true),false);assert.equal(toggled,0);
assert.equal(command(read(),'MusicToggleScript',true),true);assert.equal(toggled,1);
const preNavigation=read();ctx.window=freshDocument();
assert.equal(command(preNavigation,'PauseScript'),false,'same phase after reload must reject old command');
assert.equal(paused,1);
const preAccount=read();owner='synthetic-owner-B';
assert.equal(command(preAccount,'PauseScript'),false,'same phase after account switch must reject old command');
assert.equal(paused,1);
assert.equal(JSON.stringify(read()).includes(owner),false,'raw account marker must not cross the native bridge');
assert.equal(command(read(),'PauseScript'),true);assert.equal(paused,2);
assert.equal(command(read(),'ResumeScript'),true);assert.equal(resumed,2);
const ready=read();state={...state,status:'ready'};
assert.equal(command(ready,'MusicPreviousScript',true),false);assert.equal(moved,1);
console.log('PASS: actual native mini guard rejects stale phase, document, account and audio commands without exporting account marker');
"""
        subprocess.run(["node","-e",program,json.dumps(scripts)],check=True)
    def test_navigation_epoch_and_monitor_placement_contract(self):
        for marker in ("NavigationStarting+=OnNavigationStarting","NavigationCompleted+=OnNavigationCompleted",
                       "_documentEpoch++;_last=null;_window.Hide()", "epoch!=_documentEpoch",
                       "NavigationStarting-=OnNavigationStarting","NavigationCompleted-=OnNavigationCompleted",
                       "ClampToWorkArea(desired,Size,actual)","DpiChanged+=","18*DeviceDpi/96.0",
                       'Previous=ButtonAt("‹"','Next=ButtonAt("›"',"TextRenderer.MeasureText(dc,c.Text",
                       "4*_layoutDpi/96.0"):
            self.assertIn(marker,self.code)
        self.assertNotIn('ButtonAt("⏮"',self.code)
        self.assertNotIn('ButtonAt("⏭"',self.code)
    def test_installed_probe_checks_both_transport_directions_and_stale_click(self):
        self.assertIn("native-mini-distinct-transport-and-stale-command-rejected",self.probe)
        self.assertIn("Stale native next mutated new music selection",self.probe)
        self.assertIn("mini.ProbePrevious.PerformClick()",self.probe)
        self.assertIn("WorkingArea.Contains(mini.ProbeWindow.Bounds)",self.probe)
        self.assertIn("native-mini-distinct-transport-and-stale-command-rejected",read("tools/windows_native_visual_smoke.ps1"))
        self.assertIn("michelsLife.supabase.boardOwner.v30218",read("src/MichelsLife/frontend/index.html"))
    def test_transport_awaits_authoritative_reconciliation(self):
        self.assertEqual(self.code.count("_command=true;_last=null;_window.SuspendCommands();"),2)
        self.assertIn("Toggle.Enabled=MusicToggle.Enabled=Previous.Enabled=Next.Enabled=false",self.code)
        self.assertIn("mini.ProbeIdle&&mini.ProbeMusicToggle.Enabled",self.probe)
        self.assertIn("Native music control not reconciled to stopped owner",self.probe)
    def test_close_app_rejected(self):
        with self.assertRaises(AssertionError):validate(self.code.replace("_dismissed=true;_window.Hide()","_main.Close()"),self.shell,self.probe)
    def test_second_deadline_rejected(self):
        with self.assertRaises(AssertionError):validate(self.code+"\n// deadlineAt= new timer",self.shell,self.probe)
    def test_not_topmost_rejected(self):
        with self.assertRaises(AssertionError):validate(self.code.replace("TopMost=true","TopMost=false"),self.shell,self.probe)
    def test_lost_disposal_rejected(self):
        with self.assertRaises(AssertionError):validate(self.code,self.shell.replace("_focusMini?.Dispose();",""),self.probe)
    def test_no_capture_rejected(self):
        with self.assertRaises(AssertionError):validate(self.code,self.shell,self.probe.replace("graphics.CopyFromScreen","fakeCapture"))
class CompletionNotice(unittest.TestCase):
    def test_single_owner_visible_without_tray(self):
        code=read("src/MichelsLife/NativeFocusCompletionNotice.cs")
        shell=read("src/MichelsLife/DesktopShell.cs")
        probe=read("src/MichelsLife/NativeVisualProbe.cs")
        for marker in ('takeWindowsNotification?.()', 'type.GetString() != "completed"',
                       'TopMost = true', 'ShowInTaskbar = false',
                       'ShowWithoutActivation => true', '¡Pomodoro terminado!',
                       'Descanso terminado', '_dismissTimer.Stop();', '_window.Dispose();'):
            self.assertIn(marker,code)
        for forbidden in ('SystemSounds', 'deadlineAt=', 'startFocus()', 'Application.Exit'):
            self.assertNotIn(forbidden,code)
        self.assertIn('_focusCompletionNotice?.TryShow(root, spanish) == true',shell)
        self.assertIn('_focusCompletionNotice?.Dispose();',shell)
        self.assertIn('NativeFocusCompletionNotice.ReadEventScript',shell)
        self.assertIn('native-focus-completion-visible-while-hidden',probe)
        self.assertIn('native-focus-completion-single-event-and-break-distinction',probe)
        self.assertIn('windows-focus-completion.png',probe)
        self.assertIn('deadlineAt=Date.now()-1',probe)
        wrapper=read("tools/windows_native_visual_smoke.ps1")
        self.assertIn('native-focus-completion-visible-while-hidden',wrapper)
        self.assertIn('windows-focus-completion.png',wrapper)

if __name__=="__main__":unittest.main()
