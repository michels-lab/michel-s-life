"""Regression for owner #251; inspect actual materialized Windows host."""
from pathlib import Path
import unittest
from brand_png_integrity import validate_png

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
    def test_runtime_verified_before_navigation_and_no_profile_clear(self):
        self.assertIn("RuntimeBundleIntegrity.Prepare(_appDataDir",self.host)
        self.assertNotIn("Directory.Delete(runtimeRoot, recursive: true)",self.host)
        self.assertNotIn("ClearBrowsingData",self.surface)
        self.assertLess(self.surface.index("Network.setCacheDisabled"),self.surface.index("core.Navigate(url)"))
        runtime=read("src/MichelsLife/RuntimeBundleIntegrity.cs")
        self.assertIn("CryptographicOperations.FixedTimeEquals",runtime)
        self.assertLess(runtime.index("if(!Matches(staging,members))"),runtime.index("Directory.Move(staging,final)"))
    def test_first_presentation_and_compositor_are_independent_gates(self):
        source=self.surface
        constructor=source[source.index("internal StartupSurface("):source.index("internal Task<bool> Ready")]
        self.assertLess(constructor.index("_form.Opacity=0"),constructor.index("form.Controls.Add(_cover)"))
        begin=source[source.index("internal void Begin()"):source.index("internal async Task NavigateAndRevealAsync")]
        for first,second in (("_cover.Update()","if(!_brandPainted)"),("if(!_brandPainted)","_form.Opacity=1"),("_form.Opacity=1","DwmFlush()")):
            self.assertLess(begin.index(first),begin.index(second))
        reveal=source[source.index("internal async Task NavigateAndRevealAsync"):source.index("private static async Task<bool> HasComposedWebFrameAsync")]
        self.assertLess(reveal.index("await HasComposedWebFrameAsync(core)"),reveal.index("RemoveCover()"))
        self.assertIn("CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png",source)
        self.assertIn("for(int i=0;i<2;i++)",source)
        self.assertIn("distinct.Count>=6",source)
        self.assertIn("white<cols*rows*.95&&black<cols*rows*.95",source)
        self.assertIn("compositorFrameVerified = _compositorFrameVerified",source)
    def test_partial_legacy_dashboard_cannot_release_cover(self):
        for marker in ("!visible(legacy)","visible(focus)","visible(chapter)","window.MichelsLifeFocusImmersive","document.readyState==='complete'"):
            self.assertIn(marker,self.surface)
        self.assertIn("_web.Visible=false",self.surface)
    def test_installed_runtime_damage_fixture(self):
        upgrade=read("tools/windows_upgrade_smoke.ps1")
        for marker in ("repair-damaged-generated-runtime","$bytes[0]=$bytes[0] -bxor 1",
                       "Remove-Item -LiteralPath $focus","Invoke-LaunchBounded $repairArgs",
                       "exact_index_restored=(","exact_focus_restored=(",
                       "damaged_generation_retained=(","synthetic_backup_preserved=(",
                       "New-MlvRuntimeRepairReceipt $repairProof","Assert-MlvRuntimeRepairReceipt $report.runtime_repair"):
            self.assertIn(marker,upgrade)
    def test_runtime_repair_receipt_type_contract(self):
        helper=read("tools/windows_runtime_repair_receipt.ps1")
        self.assertIn("$value -isnot [bool]",helper)
        self.assertIn("Assert-MlvRuntimeRepairReceipt $roundtrip $FramesPath",helper)
        self.assertIn("foreach($bad in @($null,$false,1,'true'))",read("tools/test_windows_runtime_repair_receipt.ps1"))
        self.assertIn("tools/test_windows_runtime_repair_receipt.ps1",read(".github/workflows/release-windows.yml"))
    def test_update_receipt_after_real_reveal(self):
        capture=self.host.index("WindowsUpdateTransaction.CaptureStartupTicket();")
        configure=self.host.index("if (!NativeVisualProbe.Configure(args)) return;")
        reveal=self.host.index("await _startupSurface.NavigateAndRevealAsync(")
        confirm=self.host.index("if (!NativeVisualProbe.Active) _ = WindowsUpdateTransaction.ConfirmStartupAsync();")
        self.assertLess(capture,configure)
        self.assertLess(reveal,confirm)
        self.assertEqual(self.host.count("WindowsUpdateTransaction.ConfirmStartupAsync()"),1)
        self.assertEqual(self.host.count("WindowsUpdateTransaction.CaptureStartupTicket()"),1)
    def test_official_branded_cover(self):
        for marker in ("MichelsLife.StartupProduct.png","MichelsLife.StartupLab.png","Michel’s Life","Michel’s Lab","Desarrollado por","Developed by","officialBrandPainted"):
            self.assertIn(marker,self.surface)
        self.assertNotIn("if (_form.Icon is Icon icon)",self.surface)
        self.assertNotIn("DrawIcon(",self.surface)
        self.assertIn("decoded.Width<1024",self.surface)
        self.assertIn("Pixelated enlarged product thumbnail",read("tools/test_windows_startup_brand.ps1"))
        self.assertIn("../../branding/michels_lab_mark.png",read("src/MichelsLife/MichelsLife.csproj"))
    def test_horizontal_startup_identity_contract(self):
        for marker in ("width/400f,height/240f", "productX=cx-96*unit,studioX=cx+96*unit",
                       "160*unit", "labSize=side", "logoY-lh/2"):
            self.assertIn(marker,self.surface)
        self.assertNotIn("labSize=144*unit",self.surface)
        self.assertIn('g.DrawString("Michel’s Lab",title,foreground',self.surface)
        self.assertIn('g.DrawString("Michel’s Life",title,foreground',self.surface)
        gate=read("tools/windows_startup_brand_gate.ps1")
        self.assertIn("-Rect $rect.Product -Name 'Product'",gate)
        self.assertIn("-Rect $rect.Studio -Name 'Studio'",gate)
        fixture=read("tools/test_windows_startup_brand.ps1")
        for negative in ("Missing product","Missing studio","Old small vertical layout","Actual released purple-block fixture"):
            self.assertIn(negative,fixture)
    def test_installer_language_single_snapshot_and_bilingual_native_proof(self):
        self.assertIn("InstallLanguage=WindowsInstallerLanguage.Current;",self.surface)
        self.assertIn("var installerLanguage = _startupSurface.InstallLanguage;",self.host)
        self.assertNotIn("var installerLanguageRaw",self.host)
        self.assertIn('InstallLanguage=="es" ? "Desarrollado por" : "Developed by"',self.surface)
        authority=read("src/MichelsLife/WindowsInstallerLanguage.cs")
        self.assertIn("Registry.CurrentUser.OpenSubKey",authority)
        self.assertIn('GetValue("Language")',authority)
        self.assertIn("writable:false",authority)
        self.assertIn("Lazy<string?> InstalledValue",authority)
        bootstrap=read("src/MichelsLife/InstallerLanguageBootstrap.cs")
        self.assertIn("WindowsInstallerLanguage.Current",bootstrap)
        self.assertNotIn("Registry.CurrentUser",bootstrap)
        self.assertIn("--native-startup-brand-probe",self.probe)
        self.assertIn("Installer language bridge disagrees with native startup",self.probe)
        self.assertIn("/LANG=english",read(".github/workflows/release-windows.yml"))
        for marker in ("/LANG=spanish","Spanish installer payload changed","Duplicate bilingual startup captures","-Language es","Desarrollado por"):
            self.assertIn(marker,self.wrapper)
        fixture=read("tools/test_windows_startup_brand.ps1")
        self.assertIn("Wrong installer language",fixture)
        self.assertIn("Old unequal 160/144 layout",fixture)
    def test_compact_startup_capture_uses_actual_window(self):
        self.assertIn("Capture(\"windows-startup-brand-compact.png\")",self.probe)
        self.assertIn("graphics.CopyFromScreen(point",self.probe)
        self.assertIn("NativeAboutEvidence.DistinctViewports(initialSize.Width",self.probe)
        self.assertIn("if(!Active||RestartRecovery)return;",self.probe)
        self.assertIn("form.Bounds=bounds;form.WindowState=state",self.probe)
        self.assertIn("startupCompactBrandDpi",self.surface)
        self.assertIn("Assert-MlvStartupStudioMark -Capture $compactBrand",self.wrapper)
        self.assertIn("Duplicate startup render",self.wrapper)
    def test_studio_png_full_decode_and_truncation(self):
        data=(ROOT/"branding/michels_lab_mark.png").read_bytes()
        self.assertEqual(validate_png(data),(1254,1254))
        # Owner's 3.0.238 damaged embedded mark had only 7539 bytes.
        for damaged in (data[:7539], data[:-12], data[:100]+bytes([data[100]^1])+data[101:]):
            with self.assertRaises(ValueError):validate_png(damaged)
        self.assertIn("Assert-MlvStartupStudioMark",self.wrapper)
    def test_sampler_uses_one_screen_transfer_not_per_pixel_screen_reads(self):
        source=read("tools/WindowsStartupFrameSampler.cs")
        self.assertIn("BitBlt(memory,0,0,width,height,dc,origin.X,origin.Y",source)
        self.assertIn("GetPixel(memory,p.X-origin.X,p.Y-origin.Y)",source)
        self.assertNotIn("GetPixel(dc,p.X,p.Y)",source)
        self.assertIn("GetAncestor(at,2)!=chosen",source)
        self.assertIn("DeleteObject(bitmap)",source)
        launch=read("tools/windows_launch_smoke.ps1")
        verdict=read("tools/StartupFrameEvidence.ps1")
        self.assertIn("$maxGap -le 1500",verdict)
        self.assertIn("$Frames.Count -ge 12",verdict)
        self.assertIn("$StartupContentTimeoutSeconds*1000",launch)
        self.assertIn("Test-StartupContentTail -Frames $frames",launch)
        self.assertIn("Get-StartupFrameVerdict -Frames $frames",launch)
    def test_minimize_is_nonblocking_and_verified(self):
        launch=read("tools/windows_launch_smoke.ps1")
        self.assertIn("ShowWindowAsync($originalHandle, 6)",launch)
        self.assertNotIn("::ShowWindow(",launch)
        self.assertIn("$minimizeDeadline",launch)
        self.assertIn("[MlvWindowSmoke]::IsIconic($originalHandle)",launch)
    def test_launch_failures_are_not_overwritten_by_later_success(self):
        wf=read(".github/workflows/release-windows.yml")
        for marker in ("-EvidencePath artifacts/MichelsLife-Portable-launch.txt",
                       "-EvidencePath artifacts/MichelsLife-Installed-launch.txt",
                       "-RequireCleanStartup",
                       '-OutputDir artifacts/windows-upgrade -PriorInputDir prior-package'):
            end=wf.index(marker)+len(marker)
            self.assertTrue(wf[end:].lstrip().startswith("if ($LASTEXITCODE -ne 0)"), marker)
        old=wf.replace("if ($LASTEXITCODE -ne 0) { throw 'Cold installed startup sampling failed; native visual probe cannot override it.' }","")
        end=old.index("-RequireCleanStartup")+len("-RequireCleanStartup")
        self.assertFalse(old[end:].lstrip().startswith("if ($LASTEXITCODE -ne 0)"))
        ci=read(".github/workflows/ci.yml")
        self.assertIn("tools/test_windows_startup_evidence.ps1",ci)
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
