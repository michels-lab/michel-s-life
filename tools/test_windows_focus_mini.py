"""Native floating focus source contract, including dismissal and single owner."""
from pathlib import Path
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
