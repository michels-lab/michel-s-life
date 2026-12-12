import re,unittest,subprocess,tempfile,sys,json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
def read(p):return (ROOT/p).read_text(encoding="utf-8")
VERSION="3.0.239"
class WindowsVersion(unittest.TestCase):
    def test_exact_desktop_identity_and_predecessor(self):
        cs=read("src/MichelsLife/MichelsLife.csproj")
        for field,value in (("Version",VERSION),("AssemblyVersion",VERSION+".0"),("FileVersion",VERSION+".0")):
            self.assertIn(f"<{field}>{value}</{field}>",cs)
        for name in ("bump_frontend_version.py","materialize_host_source.py","validate_generated_index.py","validate_brand_identity.py","release_smoke_test.py"):
            self.assertIn(VERSION,read("tools/"+name),name)
        self.assertIn('PREVIOUS_VERSIONS = ("3.0.238"',read("tools/bump_frontend_version.py"))
        self.assertIn("LEGACY_APP_VERSIONS=('3.0.238'",read("tools/materialize_host_source.py"))
        upgrade=read("tools/windows_upgrade_smoke.ps1")
        pins=json.loads(read("tools/windows_upgrade_predecessors.json"))
        self.assertEqual(pins[VERSION],{"version":"3.0.238","tag":"v3.0.238","setup":"7ff4b8e8acbde05d3dc1db0055604860f22ca4b351364d4073423eb1cef2a448","sidecar":"963135f642e584becfd8492879e7daf565d1ab89313eaa36e99b074305554f65"})
        self.assertIn("windows_upgrade_predecessors.json",upgrade)
        self.assertIn("if(-not $priorPins.ContainsKey($Version)){throw",upgrade)
    def test_previous_frontend_transforms_and_is_idempotent(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/"index.html"
            p.write_text("const VERSION='3.0.238'\nwindow.__MICHELS_LIFE_BUILD__='3.0.238'\nshell.dataset.v30171Canonical='3.0.238';")
            cmd=[sys.executable,str(ROOT/"tools/bump_frontend_version.py"),"--index",str(p)]
            subprocess.run(cmd,check=True,capture_output=True)
            result=p.read_text()
            self.assertEqual(result.count(VERSION),3)
            self.assertNotIn("3.0.238",result)
            subprocess.run(cmd,check=True,capture_output=True)
            self.assertEqual(p.read_text(),result)
    def test_incomplete_frontend_identity_fails_closed(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/"index.html";p.write_text("const VERSION='3.0.238'")
            res=subprocess.run([sys.executable,str(ROOT/"tools/bump_frontend_version.py"),"--index",str(p)],capture_output=True)
            self.assertNotEqual(res.returncode,0)
            self.assertEqual(p.read_text(),"const VERSION='3.0.238'")
    def test_android_version_remains_published(self):
        self.assertIn('versionName = "0.2.24"',read("android/app/build.gradle.kts"))
        self.assertIn("versionCode = 26",read("android/app/build.gradle.kts"))
if __name__=="__main__":unittest.main()
