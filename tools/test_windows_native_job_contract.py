import re,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
def validate(wf,display):
    jobs=dict(re.findall(r"(?ms)^  ([a-z][a-z-]+):\n(.*?)(?=^  [a-z][a-z-]+:\n|\Z)",wf.split("\njobs:\n",1)[1]))
    assert {"build","prepare-upgrade-predecessor","upgrade-existing-install","native-visual"} <= jobs.keys()
    build,upgrade,visual=(jobs[x] for x in ("build","upgrade-existing-install","native-visual"))
    assert "windows_native_display_prepare.ps1" not in build and "windows_native_visual_smoke.ps1" not in build
    for job in (upgrade,visual):
        assert "actions/download-artifact@v4" in job
    assert "needs: build" in visual
    assert "needs: [build, prepare-upgrade-predecessor]" in upgrade
    prior=jobs["prepare-upgrade-predecessor"]
    assert "runs-on: ubuntu-latest" in prior and "prepare_windows_upgrade_input.py" in prior
    assert "name: windows-upgrade-predecessor" in prior and "name: windows-upgrade-predecessor" in upgrade
    for job in (upgrade,visual):
        assert "continue-on-error:" not in job
        assert "inputs.native_visual == true" in job
    phases=("prior-install","prior-launch","candidate-install","candidate-launch","uninstall")
    offsets=[upgrade.index("-Phase "+phase) for phase in phases]
    assert offsets == sorted(offsets)
    assert upgrade.count("windows_upgrade_smoke.ps1")==5
    # Each installed phase must be immediately guarded; the separate typed
    # receipt regression also has a fail-closed exit-code check.
    for phase in phases:
        assert re.search(r"windows_upgrade_smoke\.ps1 -Phase "+phase+r"[^\n]*\n\s+if \(\$LASTEXITCODE -ne 0\)",upgrade)
    fixture=upgrade.index("tools/test_windows_runtime_repair_receipt.ps1")
    assert fixture < offsets[0]
    assert re.search(r"tools/test_windows_runtime_repair_receipt\.ps1\s*\n\s+if \(\$LASTEXITCODE -ne 0\)",upgrade)
    assert offsets[1] < upgrade.index("name: windows-upgrade-prior-checkpoint") < offsets[2]
    assert offsets[2] < upgrade.index("name: windows-upgrade-install-checkpoint") < offsets[3]
    assert offsets[4] < upgrade.index("name: windows-installed-upgrade-proof")
    for marker in ("windows_native_display_prepare.ps1","windows_native_visual_smoke.ps1","windows-source-sha.txt","Candidate checksum mismatch","Installed executable is not the exact canonical Portable payload","windows-installed-native-visual"):
        assert marker in visual
    assert "EnumDisplaySettings(IntPtr device" in display
    assert "EnumDisplaySettings(IntPtr.Zero,index,ref mode)" in display
    assert "EnumDisplaySettings($null" not in display
class Contract(unittest.TestCase):
    def setUp(self):
        self.wf=(ROOT/".github/workflows/release-windows.yml").read_text()
        self.ps=(ROOT/"tools/windows_native_display_prepare.ps1").read_text()
    def test_no_installer_taskbar_help(self):
        installer=ROOT/"installer/MichelsLife.iss"
        source=installer.read_text(encoding="utf-8")
        self.assertNotRegex(source, r"(?i)TaskbarPinning[.]txt|(?:Pin)?TaskbarHelp|notepad[.]exe|Show how to pin|Ver cómo anclar|RequestPinCurrentAppAsync|taskbarpin|User Pinned")
        self.assertFalse((installer.parent/"TaskbarPinning.txt").exists())
        self.assertIn("Tasks: desktopicon",source)
        self.assertRegex(source,r'Name: "desktopicon".*Flags: unchecked')
    def test_actual_contract(self):validate(self.wf,self.ps)
    def test_reject_previous_null_string_path(self):
        with self.assertRaises(AssertionError):validate(self.wf,self.ps.replace("IntPtr.Zero,index","device,index"))
    def test_reject_visual_dependency_in_build(self):
        with self.assertRaises(AssertionError):validate(self.wf.replace("  build:\n","  build:\n    # windows_native_display_prepare.ps1\n"),self.ps)
    def test_reject_unpinned_upgrade_dependency(self):
        with self.assertRaises(AssertionError):validate(self.wf.replace("needs: [build, prepare-upgrade-predecessor]","needs: build"),self.ps)
    def test_reject_missing_upgrade_phase(self):
        with self.assertRaises((AssertionError,ValueError)):validate(self.wf.replace("-Phase candidate-install","-Phase prior-install"),self.ps)
    def test_reject_unguarded_receipt_regression(self):
        with self.assertRaises(AssertionError):validate(self.wf.replace("if ($LASTEXITCODE -ne 0) { throw 'Runtime repair receipt regression failed.' }","Write-Host 'ignored'"),self.ps)
    def test_reject_missing_intermediate_evidence(self):
        with self.assertRaises((AssertionError,ValueError)):validate(self.wf.replace("name: windows-upgrade-prior-checkpoint","name: discarded-checkpoint"),self.ps)
    def test_reject_tolerated_visual_failure(self):
        with self.assertRaises(AssertionError):validate(self.wf.replace("    name: native-visual","    name: native-visual\n    continue-on-error: true"),self.ps)
if __name__=="__main__":unittest.main()
