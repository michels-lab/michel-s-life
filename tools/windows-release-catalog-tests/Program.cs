using System.Text.Json;
using MichelsLife;

const string repo = "michels-lab/michel-s-life-releases";
JsonElement Release(string tag, string version, bool checksum = true, bool draft = false,
    bool pre = false, bool legacy = false, bool foreign = false, bool setupChecksum = true)
{
    string name = legacy ? $"MichelsLife-v{version}.exe" : $"MichelsLife-Portable-v{version}.exe";
    string prefix = $"https://github.com/{repo}/releases/download/{tag}/";
    var assets = new List<object> { new { name, browser_download_url = foreign ? "https://example.invalid/" + name : prefix + name } };
    if (checksum) assets.Add(new { name = name + ".sha256", browser_download_url = prefix + name + ".sha256" });
    assets.Add(new { name = $"MichelsLife-Setup-v{version}.exe", browser_download_url = prefix + $"MichelsLife-Setup-v{version}.exe" });
    if(setupChecksum) assets.Add(new { name = $"MichelsLife-Setup-v{version}.exe.sha256", browser_download_url = prefix + $"MichelsLife-Setup-v{version}.exe.sha256" });
    return JsonSerializer.SerializeToElement(new { tag_name = tag, draft, prerelease = pre, assets });
}
void Require(bool value, string label)
{
    if (!value) throw new Exception(label);
    Console.WriteLine("PASS " + label);
}
var paired = Release("v3.0.235-android-v0.2.24","3.0.235");
var win = Release("v3.0.236","3.0.236");
Require(WindowsReleaseCatalog.Select(new[]{paired},repo)?.Version == new Version(3,0,235),"paired stable tag");
Require(WindowsReleaseCatalog.Select(new[]{win,paired},repo)?.Version == new Version(3,0,236),"desktop independent version");
var rejected = new[]{Release("v3.0.999","3.0.999",draft:true), Release("v3.0.998","3.0.998",pre:true),
    Release("android-v9.0.0","9.0.0"), Release("v3.0.997","3.0.997",checksum:false),
    Release("v3.0.996","3.0.996",foreign:true), Release("v3.0.995-rc1","3.0.995")};
Require(WindowsReleaseCatalog.Select(rejected.Append(paired),repo)?.Version == new Version(3,0,235),"reject wrong platform, preview, bad host and missing digest");
Require(WindowsReleaseCatalog.Select(rejected,repo) is null,"no unverified fallback");
var old = Release("v3.0.234","3.0.234",legacy:true);
var alias = WindowsReleaseCatalog.Select(new[]{old},repo)!;
Require(alias.DownloadUrl.EndsWith("MichelsLife-v3.0.234.exe") && alias.ChecksumUrl==alias.DownloadUrl+".sha256","legacy alias checksum pairing");
bool ambiguous=false;
try { WindowsReleaseCatalog.Select(new[]{paired,Release("v3.0.235","3.0.235")},repo); }
catch(InvalidDataException) { ambiguous=true; }
Require(ambiguous,"ambiguous equal-version releases rejected");

string hash = new string('a',64);
var candidate = WindowsReleaseCatalog.Select(new[]{win},repo)!;
Require(WindowsReleaseCatalog.ParseChecksum(hash+"  MichelsLife-Portable-v3.0.236.exe\n",candidate.DownloadUrl)==hash,"canonical checksum file");
Require(WindowsReleaseCatalog.ParseChecksum(hash,candidate.DownloadUrl)==hash,"legacy hash-only checksum");
foreach(var bad in new[]{"x", hash+"  wrong.exe", hash+"\n"+hash, new string('z',64)})
{
    bool rejectedHash=false;
    try { WindowsReleaseCatalog.ParseChecksum(bad,candidate.DownloadUrl); }
    catch(InvalidDataException) { rejectedHash=true; }
    Require(rejectedHash,"invalid or unrelated checksum rejected");
}

var installed = WindowsReleaseCatalog.Select(new[]{paired,win},repo,installed:true)!;
Require(installed.DownloadUrl.EndsWith("MichelsLife-Setup-v3.0.236.exe") && installed.ChecksumUrl==installed.DownloadUrl+".sha256","installed route uses exact Setup pair");
Require(WindowsReleaseCatalog.Select(new[]{Release("v3.0.236","3.0.236",setupChecksum:false)},repo,installed:true) is null,"no unsafe portable fallback for installed copy");
Require(!WindowsReleaseCatalog.IsPortableName("MichelsLife-Setup-v3.0.236.exe") && WindowsReleaseCatalog.IsPortableName("MichelsLife-Portable-v3.0.236.exe"),"local scanner excludes Setup");
var scratch=Path.Combine(Path.GetTempPath(),"mlv-install-kind-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(scratch);
try {
    var path=Path.Combine(scratch,"MichelsLife.exe");
    Require(!WindowsReleaseCatalog.IsInstalledCopy(path),"portable directory");
    File.WriteAllText(Path.Combine(scratch,"unins000.exe"),"synthetic");
    Require(WindowsReleaseCatalog.IsInstalledCopy(path),"installed directory");
} finally { Directory.Delete(scratch,true); }

var backupRoot=Path.Combine(Path.GetTempPath(),"mlv-backup-test-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(backupRoot);
try {
    var path=Path.Combine(backupRoot,"existing.json");
    var first="{\"state\":{\"xp\":41}}";
    var second="{\"state\":{\"xp\":42}}";
    await VerifiedBackupFile.WriteAsync(path,first);
    Require(await File.ReadAllTextAsync(path)==first,"backup verified readback");
    foreach(var invalid in new[]{"{}", "[]", "{\"error\":\"capture failed\",\"state\":{}}","not-json"}){
        bool refused=false;
        try{await VerifiedBackupFile.WriteAsync(path,invalid);}catch(Exception){refused=true;}
        Require(refused && await File.ReadAllTextAsync(path)==first,"invalid capture preserves existing backup");
    }
    await VerifiedBackupFile.WriteAsync(path,second);
    Require(await File.ReadAllTextAsync(path)==second,"verified replacement");
    var badTarget=Path.Combine(backupRoot,"blocked");
    Directory.CreateDirectory(badTarget);
    bool blocked=false;
    try{await VerifiedBackupFile.WriteAsync(badTarget,first);}catch(IOException){blocked=true;}catch(UnauthorizedAccessException){blocked=true;}
    Require(blocked && Directory.Exists(badTarget) && !Directory.EnumerateFiles(backupRoot,"*.part").Any(),"failed promotion removes partial only");
} finally {Directory.Delete(backupRoot,true);}

foreach (var prompt in new[]{"Start with an empty board? You can create missions and contracts later.",
    "¿Empezar con un tablero vacío? Puedes crear misiones y contratos después."})
{
    var confirmation = new NativeOnboardingConfirmation();
    confirmation.Arm();
    Require(confirmation.Observe(true,prompt) && confirmation.Confirmed && !confirmation.Unexpected,"exact bilingual onboarding confirmation");
    Require(!confirmation.Observe(true,prompt) && confirmation.Unexpected,"repeated confirmation rejected");
    confirmation.Disarm();
}
foreach (var rejectedPrompt in new[]{"", "Start with an empty board?", "Delete all personal data?"})
{
    var confirmation = new NativeOnboardingConfirmation();
    confirmation.Arm();
    Require(!confirmation.Observe(true,rejectedPrompt) && confirmation.Unexpected && !confirmation.Confirmed,"unrelated confirmation rejected");
}
var notArmed=new NativeOnboardingConfirmation();
Require(!notArmed.Observe(true,"Start with an empty board? You can create missions and contracts later.") && notArmed.Unexpected,"unarmed confirmation rejected");
var nonConfirm=new NativeOnboardingConfirmation(); nonConfirm.Arm();
Require(!nonConfirm.Observe(false,"Start with an empty board? You can create missions and contracts later.") && nonConfirm.Unexpected,"non-confirm dialog rejected");
var expired=new NativeOnboardingConfirmation(); expired.Arm(); expired.Disarm();
Require(!expired.Observe(true,"Start with an empty board? You can create missions and contracts later.") && expired.Unexpected,"late dialog rejected");

var about = """{"pane":true,"avatar":true,"productInViewport":true,"portraitInViewport":true,"portrait":{"width":1440,"height":1920,"renderWidth":210,"renderHeight":280},"lab":true,"labSize":{"width":500,"renderWidth":130},"product":true,"productSize":{"width":500,"renderWidth":200},"author":true,"socialCount":5,"socialIcons":5,"viewportWidth":1200,"viewportHeight":800}""";
bool AboutAccept(string raw) { using var doc=JsonDocument.Parse(raw);return NativeAboutEvidence.Accept(doc.RootElement); }
Require(AboutAccept(about),"native About measured identity accepted");
foreach(var broken in new[]{
    about.Replace("\"pane\":true","\"pane\":false"),
    about.Replace("\"productInViewport\":true","\"productInViewport\":false"),
    about.Replace("\"portraitInViewport\":true","\"portraitInViewport\":false"),
    about.Replace("\"width\":1440","\"width\":0"),
    about.Replace("\"renderWidth\":210","\"renderWidth\":169"),
    about.Replace("\"product\":true","\"product\":false"),
    about.Replace("\"socialIcons\":5","\"socialIcons\":4"),
    about.Replace("\"author\":true","\"author\":false"),
    about.Replace("\"viewportWidth\":1200","\"viewportWidth\":400"),
    "{}"})
    Require(!AboutAccept(broken),"native About missing identity rejected");

var hitScript=NativeAboutEvidence.HitTestScript("#tab-settings [data-v30171-setting=about]");
Require(hitScript.Contains("document.querySelector("+JsonSerializer.Serialize("#tab-settings [data-v30171-setting=about]")+")"),"selector is JSON encoded");
Require(hitScript.Contains("{block:'center',inline:'center',behavior:'instant'}") && hitScript.Contains("? {x,y} : null"),"JavaScript braces preserved");
Require(!hitScript.Contains("__SELECTOR__"),"selector sentinel fully replaced");

var smallWide=NativeAboutEvidence.ChooseWindow(1044,788,960,640,0,0,false);
var smallCompact=NativeAboutEvidence.ChooseWindow(1044,788,960,640,0,0,true);
Require(smallWide.Width==1044&&smallWide.Height==788,"wide window fits hosted display");
Require(smallCompact.Width>=960&&smallCompact.Height>=640&&smallWide.Width-smallCompact.Width>=24&&smallWide.Height-smallCompact.Height>=24,"compact window fits actual display and production minimum");
Require(!NativeAboutEvidence.DistinctViewports(1028,749,1028,749),"reproduced native same-size captures rejected");
Require(NativeAboutEvidence.DistinctViewports(1028,749,964,680),"distinct native captures accepted");
bool viewportRejected=false;
try{NativeAboutEvidence.ChooseWindow(1024,768,1020,760,0,0,true);}catch(InvalidOperationException){viewportRejected=true;}
Require(viewportRejected,"display cannot fit two legal windows fails closed");
