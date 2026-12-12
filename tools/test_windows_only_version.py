import re,unittest,subprocess,tempfile,sys,json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
def read(p):return (ROOT/p).read_text(encoding="utf-8")
VERSION="3.0.241"
class WindowsVersion(unittest.TestCase):
    def test_exact_desktop_identity_and_predecessor(self):
        cs=read("src/MichelsLife/MichelsLife.csproj")
        for field,value in (("Version",VERSION),("AssemblyVersion",VERSION+".0"),("FileVersion",VERSION+".0")):
            self.assertIn(f"<{field}>{value}</{field}>",cs)
        for name in ("bump_frontend_version.py","materialize_host_source.py","validate_generated_index.py","validate_brand_identity.py","release_smoke_test.py"):
            self.assertIn(VERSION,read("tools/"+name),name)
        self.assertIn('PREVIOUS_VERSIONS = ("3.0.240"',read("tools/bump_frontend_version.py"))
        self.assertIn("LEGACY_APP_VERSIONS=('3.0.240'",read("tools/materialize_host_source.py"))
        upgrade=read("tools/windows_upgrade_smoke.ps1")
        pins=json.loads(read("tools/windows_upgrade_predecessors.json"))
        self.assertEqual(pins[VERSION],{"version":"3.0.240","tag":"v3.0.240","setup":"3dc4e2a7bb107c558eca0e4c007e3d22a57a6c2348745d5130c882e005c75e8e","sidecar":"f5cf1007de83e8bfb41661974b145346494c7b9f2cf26dcafb8bd25fc56407b2"})
        self.assertIn("windows_upgrade_predecessors.json",upgrade)
        self.assertIn("if(-not $priorPins.ContainsKey($Version)){throw",upgrade)
    def test_previous_frontend_transforms_and_is_idempotent(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/"index.html"
            p.write_text("const VERSION='3.0.240'\nwindow.__MICHELS_LIFE_BUILD__='3.0.240'\nshell.dataset.v30171Canonical='3.0.240';")
            cmd=[sys.executable,str(ROOT/"tools/bump_frontend_version.py"),"--index",str(p)]
            subprocess.run(cmd,check=True,capture_output=True)
            result=p.read_text()
            self.assertEqual(result.count(VERSION),3)
            self.assertNotIn("3.0.240",result)
            subprocess.run(cmd,check=True,capture_output=True)
            self.assertEqual(p.read_text(),result)
    def test_incomplete_frontend_identity_fails_closed(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/"index.html";p.write_text("const VERSION='3.0.240'")
            res=subprocess.run([sys.executable,str(ROOT/"tools/bump_frontend_version.py"),"--index",str(p)],capture_output=True)
            self.assertNotEqual(res.returncode,0)
            self.assertEqual(p.read_text(),"const VERSION='3.0.240'")
    def test_owner_approved_bundle_required_on_final_version(self):
        workflow=read(".github/workflows/release-windows.yml")
        self.assertIn("Windows 3.0.240 must use the owner-approved 3.0.238 baseline",workflow)
        self.assertEqual(workflow.count("steps.ver.outputs.version == '3.0.240' || inputs.bundle_url"),2)
        self.assertIn("d1d03a3fd0e571130764c3c80219a80791b1dabdb8372ab9857547cc33113c28",workflow)
        self.assertIn("verify_startup_only_bundle.py",workflow)
    def test_installer_uses_targeted_non_destructive_preparation(self):
        setup=read("installer/MichelsLife.iss")
        self.assertIn("CloseApplications=no",setup)
        self.assertIn("RestartApplications=no",setup)
        self.assertIn("function PrepareToInstall(var NeedsRestart: Boolean): String;",setup)
        self.assertIn("OpenTarget(Target, GenericWrite, 0, 0, OpenExisting, FileAttributeNormal, 0)",setup)
        self.assertIn("MLV_PREPARE_BLOCKED_LOCK",setup)
        self.assertIn("MLV_PREPARE_CLEAR_EXISTING",setup)
        self.assertNotIn("CloseApplications=force",setup)
        self.assertNotRegex(setup,r"(?im)^Source:.*\brestartreplace\b")
        upgrade=read("tools/windows_upgrade_smoke.ps1")
        self.assertIn("locked-target-rejected-before-copy",upgrade)
        self.assertIn("Invoke-SetupMeasured $newSetup 'locked-target' 7",upgrade)
    def test_android_version_remains_published(self):
        self.assertIn('versionName = "0.2.24"',read("android/app/build.gradle.kts"))
        self.assertIn("versionCode = 26",read("android/app/build.gradle.kts"))
if __name__=="__main__":unittest.main()
