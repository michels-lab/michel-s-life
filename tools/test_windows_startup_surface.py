"""Regression for owner #251; inspect actual materialized Windows host."""
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
def read(p):return (ROOT/p).read_text(encoding="utf-8")
def validate(host, surface, probe, wrapper):
    def ordered(source,*parts):
        pos=-1
        for part in parts:
            pos=source.index(part,pos+1)
    ordered(host,"StartupSurface.ConfigureProcessBackground();","ApplicationConfiguration.Initialize();","new MainForm()")
    ordered(host,"_webView.DefaultBackgroundColor = BackColor;","Controls.Add(_webView);","_startupSurface = new StartupSurface(this, _webView);","Shown += async")
    ordered(host,"_startupSurface.Begin();","CoreWebView2Environment.CreateAsync(","EnsureCoreWebView2Async(env)","PrepareBundledAppFolder();","await _startupSurface.NavigateAndRevealAsync(")
    ordered(host,"_startupSurface.Fail();",'Program.WriteCrashReport(ex, "startup");')
    ordered(surface,"core.NavigationCompleted += completed;","core.Navigate(url);","await navigation.Task.WaitAsync","if (result == \"true\")","_released = true;","RemoveCover();","_ready.TrySetResult(true);")
    assert '"WEBVIEW2_DEFAULT_BACKGROUND_COLOR", "FF050816", EnvironmentVariableTarget.Process' in surface
    assert "!root.classList.contains('v3084-start-cover')" in surface
    assert "uri.AbsolutePath != \"/index.html\"" in surface
    assert "await startup.Ready.WaitAsync" in probe and "startup_metrics=startup.Evidence" in probe
    assert "$startup.coverPainted -ne $true" in wrapper and "$startup.releasedAfterReady -ne $true" in wrapper

class StartupTests(unittest.TestCase):
    def setUp(self):
        self.host=read("src/MichelsLife/Program.cs")
        self.surface=read("src/MichelsLife/StartupSurface.cs")
        self.probe=read("src/MichelsLife/NativeVisualProbe.cs")
        self.wrapper=read("tools/windows_native_visual_smoke.ps1")
    def check(self,host=None,surface=None,probe=None,wrapper=None):
        validate(host or self.host,surface or self.surface,probe or self.probe,wrapper or self.wrapper)
    def test_actual(self):self.check()
    def test_old_default_white_rejected(self):
        with self.assertRaises((ValueError,AssertionError)):
            self.check(host=self.host.replace("_webView.DefaultBackgroundColor = BackColor;",""))
    def test_late_background_rejected(self):
        with self.assertRaises((ValueError,AssertionError)):
            self.check(host=self.host.replace("StartupSurface.ConfigureProcessBackground();","").replace("ApplicationConfiguration.Initialize();","ApplicationConfiguration.Initialize(); StartupSurface.ConfigureProcessBackground();"))
    def test_old_fire_and_forget_navigation_rejected(self):
        with self.assertRaises((ValueError,AssertionError)):
            self.check(host=self.host.replace("await _startupSurface.NavigateAndRevealAsync(","_webView.CoreWebView2.Navigate("))
    def test_reveal_before_html_cover_rejected(self):
        with self.assertRaises((ValueError,AssertionError)):
            self.check(surface=self.surface.replace("!root.classList.contains('v3084-start-cover')","true"))
    def test_probe_bypassing_cover_rejected(self):
        with self.assertRaises((ValueError,AssertionError)):
            self.check(probe=self.probe.replace("await startup.Ready.WaitAsync","await Task.FromResult"))
if __name__=="__main__":unittest.main()
