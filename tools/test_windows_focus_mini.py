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
let transportKey='',transportRevision=0;
const audio={sceneId:()=>scene,sceneOptions:()=>[],ambientPlayback:()=>({paused:!playing}),canNavigateAmbient:()=>true,
 transportState:()=>{const key=JSON.stringify([scene,playing]);if(key!==transportKey){transportKey=key;transportRevision++;}return {stamp:String(transportRevision),playing,available:true,canNavigate:true,loading:false}},
 toggleAmbientPlayback:()=>{toggled++;playing=!playing;return true},moveAmbient:()=>{moved++;return true}};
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
    def test_real_audio_owner_invalidates_stale_transport(self):
        def raw(name):
            return re.search(r'internal const string '+name+r'\s*=\s*"""([\s\S]*?)"""',self.code).group(1)
        scripts={name:raw(name) for name in ("ReadScript","CommandGuardScript")}
        for name in ("MusicToggleScript","MusicNextScript"):
            scripts[name]=re.search(r'internal const string '+name+r'\s*=\s*"([^"]+)"',self.code).group(1)
        program=r"""
const assert=require('node:assert/strict'),vm=require('node:vm');
const {scripts,audioSource}=JSON.parse(process.argv[1]);
function harness(){
 const state={status:'running',mode:'work',phaseTotalMs:1500000,deadlineAt:1700000000000,remainingMs:1500000,v30165Soundscape:'mozart_k545',v30165AmbientMode:'playlist',v30165AmbientCollection:'all'};
 const names={scene:'v30165Soundscape',ambientMode:'v30165AmbientMode',ambientCollection:'v30165AmbientCollection',archivedAmbient:'v30165ArchivedAmbient'};
 class Audio{constructor(src){this.src=src;this.paused=true;this.currentTime=0;this.duration=120;}play(){this.paused=false;return Promise.resolve()}pause(){this.paused=true}removeAttribute(){}load(){}}
 const sandbox={Audio,FocusStoryV30162:{focusState:()=>state,remaining:()=>1000,setAudioPreference:(kind,value)=>{if(!names[kind])return false;state[names[kind]]=value;return true;}},
  localStorage:{getItem:()=>''},crypto:{randomUUID:()=> '00000000-0000-4000-8000-000000000001'},
  document:{readyState:'loading',documentElement:{dataset:{}},querySelector(){return null},addEventListener(){}},addEventListener(){},setInterval(){return 1},clearInterval(){},setTimeout(){return 1},clearTimeout(){},console};
 sandbox.window=sandbox;const ctx=vm.createContext(sandbox);
 vm.runInContext(audioSource,ctx);
 const api=sandbox.MichelsLifeFocusAudio;
 const read=()=>vm.runInContext(scripts.ReadScript,ctx);
 const command=(shown,action)=>vm.runInContext(scripts.CommandGuardScript.replace(/__READ__|__ACTION__|__MUSIC__|__PHASE__/g,k=>({'__READ__':scripts.ReadScript,'__ACTION__':scripts[action],'__MUSIC__':JSON.stringify(shown.musicStamp),'__PHASE__':JSON.stringify(shown.phaseStamp)})[k]),ctx);
 assert.equal(api.startAmbient(),true);
 return {api,read,command,sandbox};
}
const failures=[];
function scenario(name,fn){try{fn();console.log('PASS '+name)}catch(e){failures.push(name+': '+e.message)}}
scenario('same track, different collection',()=>{
 const {api,read,command}=harness(),shown=read();
 assert.equal(api.setAmbientCollection('Classical'),true);
 assert.equal(api.sceneId(),'mozart_k545');assert.equal(api.canNavigateAmbient(),true);
 assert.equal(command(shown,'MusicNextScript'),false);assert.equal(api.sceneId(),'mozart_k545');
 assert.equal(command(read(),'MusicNextScript'),true);assert.notEqual(api.sceneId(),'mozart_k545');
});
scenario('same track, different mode',()=>{
 const {api,read,command}=harness(),shown=read();
 assert.equal(api.setAmbientMode('repeat'),true);
 assert.equal(command(shown,'MusicNextScript'),false);assert.equal(api.sceneId(),'mozart_k545');
 assert.equal(command(read(),'MusicNextScript'),true);
});
scenario('different collection inventory',()=>{
 const {api,read,command}=harness(),shown=read();
 assert.equal(api.archiveScene('tchaikovsky_op39',true),true);
 assert.equal(api.sceneId(),'mozart_k545');assert.equal(api.canNavigateAmbient(),true);
 assert.equal(command(shown,'MusicNextScript'),false);assert.equal(api.sceneId(),'mozart_k545');
});
scenario('new playback generation, same track and playing flag',()=>{
 const {api,read,command}=harness(),shown=read();
 assert.equal(api.stopAmbient(),true);assert.equal(api.startAmbient(),true);
 assert.equal(api.ambientPlayback().paused,false);
 assert.equal(command(shown,'MusicToggleScript'),false);assert.equal(api.ambientPlayback().paused,false);
 assert.equal(command(read(),'MusicToggleScript'),true);assert.equal(api.ambientPlayback().paused,true);
});
scenario('clock advancement and language change do not invalidate transport',()=>{
 const {api,read,command,sandbox}=harness(),shown=read();
 const before=api.ambientPlayback();assert.equal(api.seekAmbient(15,before.generation),true);
 sandbox.MichelsLifeI18n={language:'es'};
 assert.equal(read().musicStamp,shown.musicStamp);
 assert.equal(command(shown,'MusicToggleScript'),true);
});
scenario('transport stamp does not export track IDs or private inventory',()=>{
 const {api,read}=harness();const state=api.transportState();
 assert.deepEqual(Object.keys(state).sort(),['available','canNavigate','loading','playing','stamp']);
 assert.match(read().musicStamp,/^[1-9][0-9]{0,15}$/);
 assert.equal(JSON.stringify(state).includes('mozart_k545'),false);
});
scenario('mismatched old bundle cannot issue an unguarded music command',()=>{
 const {api,read,command}=harness();delete api.transportState;
 const shown=read();assert.equal(shown.musicAvailable,false);assert.equal(shown.canNavigate,false);
 assert.equal(command(shown,'MusicToggleScript'),false);assert.equal(api.ambientPlayback().paused,false);
});
if(failures.length)throw new Error(failures.join('\n'));
"""
        subprocess.run(["node","-e",program,json.dumps({"scripts":scripts,"audioSource":read("src/MichelsLife/frontend/focus-immersive.js")})],check=True)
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
    def test_close_checkpoint_suspends_native_controls_without_stopping_session(self):
        self.assertIn("!_interactionSuspended&&Backgrounded",self.code)
        self.assertIn("_interactionSuspended=true;_window.Hide();",self.code)
        self.assertIn("while(_command&&!_disposed",self.code)
        self.assertIn("_interactionSuspended=false;_=RefreshAsync();",self.code)
        self.assertEqual(self.shell.count("await _focusMini.SuspendInteractionAsync()"),2)
        self.assertEqual(self.shell.count("_focusMini?.ResumeInteraction();"),2)
        self.assertIn("native-mini-close-checkpoint-suspension-preserves-session",self.probe)
        self.assertIn("native-mini-close-checkpoint-suspension-preserves-session",read("tools/windows_native_visual_smoke.ps1"))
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
