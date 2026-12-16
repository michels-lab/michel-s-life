import re,unittest,subprocess,tempfile,sys,json,zipfile
from verify_startup_only_bundle import validate_focus_repair, validate_alarm_repair, validate_native_only, validate_chapter_recovery_candidate, validate_language_repair
from pathlib import Path
from verify_refined_ascent_bundle import chapter_inventory, validate_candidate, BRAND, PHASES
ROOT=Path(__file__).resolve().parents[1]
def read(p):return (ROOT/p).read_text(encoding="utf-8")
VERSION="3.0.247"
class WindowsVersion(unittest.TestCase):
    def test_exact_desktop_identity_and_predecessor(self):
        cs=read("src/MichelsLife/MichelsLife.csproj")
        for field,value in (("Version",VERSION),("AssemblyVersion",VERSION+".0"),("FileVersion",VERSION+".0")):
            self.assertIn(f"<{field}>{value}</{field}>",cs)
        for name in ("bump_frontend_version.py","materialize_host_source.py","validate_generated_index.py","validate_brand_identity.py","release_smoke_test.py"):
            self.assertIn(VERSION,read("tools/"+name),name)
        self.assertIn('PREVIOUS_VERSIONS = ("3.0.246"',read("tools/bump_frontend_version.py"))
        self.assertIn("LEGACY_APP_VERSIONS=('3.0.246'",read("tools/materialize_host_source.py"))
        upgrade=read("tools/windows_upgrade_smoke.ps1")
        pins=json.loads(read("tools/windows_upgrade_predecessors.json"))
        self.assertEqual(pins[VERSION],{"version":"3.0.246","tag":"v3.0.246","setup":"bb38f0ebc35a07d4b49ad02118f4f33fba813e30e1cc948c9be553b364dfc7ab","sidecar":"96ac1b7f4251c9efe17d45e44bf4d5e6c1ef958dccc17d6566035b7375860bc0"})
        self.assertIn("windows_upgrade_predecessors.json",upgrade)
        self.assertIn("if(-not $priorPins.ContainsKey($Version)){throw",upgrade)
    def test_previous_frontend_transforms_and_is_idempotent(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/"index.html"
            p.write_text("const VERSION='3.0.246'\nwindow.__MICHELS_LIFE_BUILD__='3.0.246'\nshell.dataset.v30171Canonical='3.0.246';")
            cmd=[sys.executable,str(ROOT/"tools/bump_frontend_version.py"),"--index",str(p)]
            subprocess.run(cmd,check=True,capture_output=True)
            result=p.read_text()
            self.assertEqual(result.count(VERSION),3)
            self.assertNotIn("3.0.246",result)
            subprocess.run(cmd,check=True,capture_output=True)
            self.assertEqual(p.read_text(),result)
    def test_incomplete_frontend_identity_fails_closed(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/"index.html";p.write_text("const VERSION='3.0.246'")
            res=subprocess.run([sys.executable,str(ROOT/"tools/bump_frontend_version.py"),"--index",str(p)],capture_output=True)
            self.assertNotEqual(res.returncode,0)
            self.assertEqual(p.read_text(),"const VERSION='3.0.246'")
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
    def test_automatic_close_is_targeted_and_nonforced(self):
        setup=read("installer/MichelsLife.iss")
        self.assertIn("CompareText(Image, Target) = 0",setup)
        self.assertIn("RegisterRmProcess(Session, 0, 0, 1, App, 0, 0)",setup)
        self.assertIn("ShutdownRm(Session, 0, 0)",setup)
        self.assertNotIn("TerminateProcess",setup)
        self.assertIn("MLV_PREPARE_CLOSE_REQUESTED_VERIFIED",setup)
        self.assertIn("MLV_PREPARE_CLOSE_REQUESTED_LEGACY",setup)
        self.assertIn("if ((Code = SharingViolation) or (Code = LockViolation)) and TryCloseInstalledApp(Target)",setup)
        shell=read("src/MichelsLife/DesktopShell.cs")
        self.assertIn("WithVerifiedUpdateCheckpointAsync(()=>Task.CompletedTask,exit:true,authorizeExit:()=>Task.CompletedTask)",shell)
        upgrade=read("tools/windows_upgrade_smoke.ps1")
        self.assertIn("running-predecessor-closed-automatically-without-force",upgrade)
        self.assertIn("running-candidate-verified-checkpoint-close",upgrade)
        self.assertIn("MLV_PREPARE_CLOSE_COMPLETED",upgrade)
        self.assertIn("OpenReleasedTarget(Target, Code)",setup)
        self.assertIn("ReleaseProbeAttempts = 80",setup)
        self.assertIn("ReleaseProbeIntervalMs = 100",setup)
        self.assertIn("delayed-image-release-waited-without-force",upgrade)
        self.assertIn("MLV_PREPARE_CLOSE_RELEASE_WAIT",upgrade)
    def test_focus_repair_exact_bundle_scope(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            old=root/"old.zip";new=root/"new.zip";source=root/"focus-immersive.js"
            source.write_bytes(b"new transport")
            def make(path,version,focus,art=b"original artwork",extra=False,duplicate=False):
                with zipfile.ZipFile(path,"w") as z:
                    z.writestr("index.html",("build "+version).encode())
                    z.writestr("focus-immersive.js",focus)
                    z.writestr("art.jpg",art)
                    if extra:z.writestr("extra.js",b"x")
                    if duplicate:z.writestr("index.html",b"duplicate")
            make(old,"3.0.241",b"old transport")
            make(new,"3.0.242",source.read_bytes())
            validate_focus_repair(old,new,"3.0.242",source)
            for kwargs in ({"art":b"changed artwork"},{"extra":True},{"duplicate":True}):
                make(new,"3.0.242",source.read_bytes(),**kwargs)
                with self.assertRaises(ValueError):validate_focus_repair(old,new,"3.0.242",source)
            make(new,"3.0.242",b"unapproved transport")
            with self.assertRaises(ValueError):validate_focus_repair(old,new,"3.0.242",source)
            make(new,"3.0.243",source.read_bytes())
            with self.assertRaises(ValueError):validate_focus_repair(old,new,"3.0.242",source)
            make(new,"3.0.242",source.read_bytes())
            with self.assertRaises(ValueError):validate_focus_repair(old,new,"3.0.241",source)
    def test_alarm_layout_preserves_exact_focus_and_artwork(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);old=root/"old.zip";new=root/"new.zip";source=root/"personal-alarms.js"
            source.write_bytes(b"new alarm UI")
            def make(path,version,alarms,focus=b"approved focus",art=b"approved art",extra=False):
                with zipfile.ZipFile(path,"w") as z:
                    z.writestr("index.html",("build "+version).encode())
                    z.writestr("personal-alarms.js",alarms)
                    z.writestr("focus-immersive.js",focus);z.writestr("art.jpg",art)
                    if extra:z.writestr("extra.js",b"x")
            make(old,"3.0.242",b"old alarms")
            make(new,"3.0.243",source.read_bytes())
            validate_alarm_repair(old,new,"3.0.243",source)
            for kwargs in ({"focus":b"wrong focus"},{"art":b"wrong art"},{"extra":True}):
                make(new,"3.0.243",source.read_bytes(),**kwargs)
                with self.assertRaises(ValueError):validate_alarm_repair(old,new,"3.0.243",source)
            make(new,"3.0.243",b"unapproved alarms")
            with self.assertRaises(ValueError):validate_alarm_repair(old,new,"3.0.243",source)
            make(new,"3.0.244",source.read_bytes())
            with self.assertRaises(ValueError):validate_alarm_repair(old,new,"3.0.243",source)
    def test_247_language_only_preserves_exact_246_artwork_and_modules(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);old=root/"old.zip";new=root/"new.zip";source=root/"i18n.js"
            source.write_bytes(b"new language authority")
            def make(path,version,language,art=b"repaired original scene",focus=b"approved focus",duplicate=False):
                with zipfile.ZipFile(path,"w") as z:
                    z.writestr("index.html","build "+version)
                    z.writestr("i18n.js",language)
                    z.writestr("sky/chapter_scene_packs/example/night.jpg",art)
                    z.writestr("focus-immersive.js",focus)
                    if duplicate:z.writestr("I18N.JS",b"duplicate")
            make(old,"3.0.246",b"old language")
            make(new,"3.0.247",source.read_bytes())
            validate_language_repair(old,new,"3.0.247",source)
            for kwargs in ({"art":b"changed"},{"focus":b"changed"},{"duplicate":True}):
                make(new,"3.0.247",source.read_bytes(),**kwargs)
                with self.assertRaises(ValueError):validate_language_repair(old,new,"3.0.247",source)
            make(new,"3.0.247",b"wrong module")
            with self.assertRaises(ValueError):validate_language_repair(old,new,"3.0.247",source)
            make(new,"3.0.246",source.read_bytes())
            with self.assertRaises(ValueError):validate_language_repair(old,new,"3.0.247",source)
    def test_243_requires_cooperative_running_predecessor(self):
        upgrade=read("tools/windows_upgrade_smoke.ps1")
        self.assertIn("running-predecessor-verified-checkpoint-close",upgrade)
        self.assertIn("$prior.version -ge [version]'3.0.242'",upgrade)
        self.assertIn("Assert-AutoCloseUpgrade $priorMarker 'running-predecessor' $false",upgrade)
        self.assertIn("Assert-AutoCloseUpgrade 'MLV_PREPARE_CLOSE_REQUESTED_VERIFIED' 'running-candidate' $true",upgrade)
    def test_native_only_candidate_preserves_every_frontend_resource(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);old=root/"old.zip";new=root/"new.zip"
            def make(path,version,script=b"approved script",art=b"approved art",extra=False,duplicate=False):
                with zipfile.ZipFile(path,"w") as z:
                    z.writestr("index.html","build "+version)
                    z.writestr("personal-alarms.js",script)
                    z.writestr("art.jpg",art)
                    if extra:z.writestr("extra.js",b"x")
                    if duplicate:z.writestr("ART.JPG",b"x")
            make(old,"3.0.243");make(new,"3.0.244")
            validate_native_only(old,new,"3.0.244")
            for kwargs in ({"script":b"changed"},{"art":b"changed"},{"extra":True},{"duplicate":True}):
                make(new,"3.0.244",**kwargs)
                with self.assertRaises(ValueError):validate_native_only(old,new,"3.0.244")
            make(new,"3.0.243")
            with self.assertRaises(ValueError):validate_native_only(old,new,"3.0.244")
            make(new,"3.0.244")
            with self.assertRaises(ValueError):validate_native_only(old,new,"3.0.245")
            make(old,"3.0.244");make(new,"3.0.245")
            validate_native_only(old,new,"3.0.245")
            make(new,"3.0.245",script=b"changed")
            with self.assertRaises(ValueError):validate_native_only(old,new,"3.0.245")
    def test_chapter_recovery_scope_requires_exact_index_and_original_artwork(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);old=root/"old.zip";new=root/"new.zip";source=root/"index.html"
            prefix="build 3.0.244; function setChapter(id){"
            suffix="function clearSurface(el){return 1}"
            old_index=prefix+"old renderer}"+suffix
            approved=prefix.replace("3.0.244","3.0.245")+"new renderer}"+suffix
            def make(path,index,art=b"original art",duplicate=False):
                with zipfile.ZipFile(path,"w") as z:
                    z.writestr("index.html",index);z.writestr("art.jpg",art)
                    if duplicate:z.writestr("ART.JPG",b"x")
            make(old,old_index);source.write_text(approved,encoding="utf-8");make(new,approved)
            validate_chapter_recovery_candidate(old,new,"3.0.245",source)
            for changed,art,duplicate in ((approved,b"wrong art",False),(approved,b"original art",True),(approved+"unexpected",b"original art",False)):
                make(new,changed,art,duplicate)
                with self.assertRaises(ValueError):validate_chapter_recovery_candidate(old,new,"3.0.245",source)
            modified=approved.replace("return 1","return 2");source.write_text(modified,encoding="utf-8");make(new,modified)
            with self.assertRaises(ValueError):validate_chapter_recovery_candidate(old,new,"3.0.245",source)
            unchanged=old_index.replace("3.0.244","3.0.245");source.write_text(unchanged,encoding="utf-8");make(new,unchanged)
            with self.assertRaises(ValueError):validate_chapter_recovery_candidate(old,new,"3.0.245",source)
    def test_ascent_inventory_and_exact_resource_bytes(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp); old=root/"old.zip"; new=root/"new.zip"; index=root/"index.html"
            html="const CHAPTERS={\n a:{name:'A'},b:{name:'B'}\n};"
            index.write_text(html,encoding="utf-8")
            for n in BRAND: (root/n).write_bytes(n.encode())
            artwork={f"sky/chapter_scene_packs/{p}/{s}.jpg":b"\xff\xd8art\xff\xd9" for p in ("a","b") for s in (*PHASES,"preview")}
            baseline={"index.html":b"old", **{f"assets/{n}":b"old" for n in BRAND}, **artwork, "other.js":b"unchanged"}
            approved={**baseline,"index.html":index.read_bytes(),**{f"assets/{n}":(root/n).read_bytes() for n in BRAND}}
            def write(path,members):
                with zipfile.ZipFile(path,"w") as z:
                    for name,data in members.items(): z.writestr(name,data)
            write(old,baseline);write(new,approved)
            self.assertEqual(validate_candidate(old,new,index,root),(2,14))
            night="sky/chapter_scene_packs/a/night.jpg"
            for changed in ({night:b"bad"}, {"other.js":b"changed"}, {"index.html":b"wrong"}, {"assets/"+BRAND[0]:b"wrong"}, {"OTHER.JS":b"duplicate"}):
                write(new,{**approved,**changed})
                with self.assertRaises(ValueError): validate_candidate(old,new,index,root)
            for key in (night,"sky/chapter_scene_packs/b/preview.jpg"):
                write(new,{k:v for k,v in approved.items() if k!=key})
                with zipfile.ZipFile(new) as z:
                    with self.assertRaises(ValueError): chapter_inventory(z,html)
            write(new,{**approved,night:b"bad"})
            with zipfile.ZipFile(new) as z:
                with self.assertRaises(ValueError): chapter_inventory(z,html)
    def test_android_version_remains_published(self):
        self.assertIn('versionName = "0.2.24"',read("android/app/build.gradle.kts"))
        self.assertIn("versionCode = 26",read("android/app/build.gradle.kts"))
if __name__=="__main__":unittest.main()
