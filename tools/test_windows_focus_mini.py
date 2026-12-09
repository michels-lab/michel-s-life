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
if __name__=="__main__":unittest.main()
