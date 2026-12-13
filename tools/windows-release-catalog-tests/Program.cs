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


// Actual implementation, temporary files and synthetic HTTP responses only.
static string UpdateDigest(byte[] bytes)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
async Task RejectUpdate(Func<Task> action,string name)
{
    bool rejected=false;
    try{await action();}catch(Exception ex)when(ex is IOException or InvalidDataException or InvalidOperationException or HttpRequestException or OperationCanceledException){rejected=true;}
    Require(rejected,name);
}
var unknownDraft=JsonSerializer.SerializeToElement(new {tag_name="v3.0.236",prerelease=false,assets=win.GetProperty("assets")});
Require(WindowsReleaseCatalog.Select(new[]{unknownDraft},repo,false) is null,"valid asset pair with missing draft flag rejected");
var unknownPreview=JsonSerializer.SerializeToElement(new {tag_name="v3.0.236",draft=false,assets=win.GetProperty("assets")});
Require(WindowsReleaseCatalog.Select(new[]{unknownPreview},repo,false) is null,"valid asset pair with missing prerelease flag rejected");
var startupId=Guid.NewGuid().ToString("N");
var startupHash=new string('a',64);
var startupProof=new WindowsUpdateTransaction.StartupProof(startupId,123,987654321,startupHash);
Require(WindowsUpdateTransaction.MatchesStartupProof(startupProof,startupId,123,987654321,startupHash),"exact process startup receipt");
Require(!WindowsUpdateTransaction.MatchesStartupProof(null,startupId,123,987654321,startupHash),"missing startup receipt cannot certify readiness");
Require(!WindowsUpdateTransaction.MatchesStartupProof(startupProof with {Pid=124},startupId,123,987654321,startupHash),"different PID rejected");
Require(!WindowsUpdateTransaction.MatchesStartupProof(startupProof with {StartUtcTicks=987654322},startupId,123,987654321,startupHash),"recycled PID rejected");
Require(!WindowsUpdateTransaction.MatchesStartupProof(startupProof with {TransactionId=Guid.NewGuid().ToString("N")},startupId,123,987654321,startupHash),"foreign transaction rejected");
Require(!WindowsUpdateTransaction.MatchesStartupProof(startupProof with {Sha256=new string('b',64)},startupId,123,987654321,startupHash),"wrong executable digest rejected");
using(var lease=WindowsUpdateTransaction.Acquire())
    await RejectUpdate(()=>Task.Run(()=>{using var other=WindowsUpdateTransaction.Acquire();}),"concurrent update rejected");
using(var nextLease=WindowsUpdateTransaction.Acquire())Require(true,"update lease released");
string atomicRoot=Path.Combine(Path.GetTempPath(),"mlv-atomic-test-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(atomicRoot);
try
{
    byte[] original=System.Text.Encoding.UTF8.GetBytes("original synthetic executable");
    byte[] replacement=System.Text.Encoding.UTF8.GetBytes("new synthetic executable");
    string oldHash=UpdateDigest(original),newHash=UpdateDigest(replacement);
    string target=Path.Combine(atomicRoot,"app.exe"),source=Path.Combine(atomicRoot,"payload.exe");
    File.WriteAllBytes(target,original);
    string smallReceipt=Path.Combine(atomicRoot,"receipt");
    File.WriteAllText(smallReceipt,"123");
    Require(WindowsUpdateTransaction.ReadSmall(smallReceipt,32)=="123","bounded receipt exact bytes");
    File.WriteAllText(smallReceipt,new string('1',33));
    await RejectUpdate(()=>Task.Run(()=>WindowsUpdateTransaction.ReadSmall(smallReceipt,32)),"oversized receipt rejected at actual open");
    await WindowsUpdateTransaction.WaitForPortableTargetReleaseAsync(target);
    Require(File.ReadAllBytes(target).SequenceEqual(original),"exclusive release probe never changes bytes");
    if(OperatingSystem.IsWindows())
    {
        using var held=new FileStream(target,FileMode.Open,FileAccess.Read,FileShare.Read);
        var observed=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var probe=WindowsUpdateTransaction.WaitForPortableTargetReleaseAsync(target,()=>observed.TrySetResult(true));
        await observed.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Require(!probe.IsCompleted,"real sharing restriction delays portable replacement");
        held.Dispose();
        await probe;
        Require(File.ReadAllBytes(target).SequenceEqual(original),"released target remains byte-identical");
    }
    await WindowsUpdateTransaction.StageAsync(new MemoryStream(replacement),source,newHash,128,expectedLength:replacement.Length);
    Require(File.ReadAllBytes(source).SequenceEqual(replacement),"verified stage readback");
    await RejectUpdate(()=>WindowsUpdateTransaction.StageAsync(new MemoryStream(original),source,oldHash,128),"existing stage never overwritten");
    Require(File.ReadAllBytes(source).SequenceEqual(replacement),"existing stage unchanged");
    string bad=Path.Combine(atomicRoot,"bad.exe");
    await RejectUpdate(()=>WindowsUpdateTransaction.StageAsync(new MemoryStream(replacement),bad,oldHash,128),"wrong digest rejected");
    Require(!File.Exists(bad),"wrong digest leaves no stage");
    await RejectUpdate(()=>WindowsUpdateTransaction.StageAsync(new MemoryStream(replacement),bad,newHash,2),"size bound enforced");
    Require(!File.Exists(bad),"oversized stage removed");
    await RejectUpdate(()=>WindowsUpdateTransaction.StageAsync(new MemoryStream(replacement),bad,newHash,128,expectedLength:replacement.Length+1),"truncated transfer rejected");
    Require(!File.Exists(bad),"truncated stage removed");
    await RejectUpdate(()=>WindowsUpdateTransaction.ReplacePortableAsync(source,target,Guid.NewGuid().ToString("N"),newHash,oldHash),"changed old executable rejected");
    Require(File.ReadAllBytes(target).SequenceEqual(original),"stale target retained");
    string id=Guid.NewGuid().ToString("N");
    string occupied=Path.Combine(atomicRoot,".mlv-update-"+id+".previous.exe");
    File.WriteAllText(occupied,"existing copy");
    await RejectUpdate(()=>WindowsUpdateTransaction.ReplacePortableAsync(source,target,id,oldHash,newHash),"occupied rollback name rejected");
    Require(File.ReadAllText(occupied)=="existing copy"&&File.ReadAllBytes(target).SequenceEqual(original),"previous and target untouched");
    id=Guid.NewGuid().ToString("N");
    await WindowsUpdateTransaction.PreparePortableReplacementAsync(source,target,id,oldHash,newHash);
    string prepared=Path.Combine(atomicRoot,".mlv-update-"+id+".new");
    Require(File.ReadAllBytes(prepared).SequenceEqual(replacement)&&File.ReadAllBytes(target).SequenceEqual(original),"same-volume stage prepared while original remains untouched");
    await RejectUpdate(()=>WindowsUpdateTransaction.PreparePortableReplacementAsync(source,target,id,oldHash,newHash),"existing stage cannot be overwritten");
    File.WriteAllBytes(prepared,original);
    await RejectUpdate(()=>Task.Run(()=>WindowsUpdateTransaction.CommitPreparedPortable(source,target,id,oldHash,newHash)),"tampered target-volume stage rejected");
    Require(File.ReadAllBytes(target).SequenceEqual(original)&&File.ReadAllBytes(prepared).SequenceEqual(original),"tampered stage and original retained");
    id=Guid.NewGuid().ToString("N");
    await WindowsUpdateTransaction.PreparePortableReplacementAsync(source,target,id,oldHash,newHash);
    File.WriteAllBytes(source,original);
    await RejectUpdate(()=>Task.Run(()=>WindowsUpdateTransaction.CommitPreparedPortable(source,target,id,oldHash,newHash)),"tampered payload rejected even with valid stage");
    Require(File.ReadAllBytes(target).SequenceEqual(original),"changed payload cannot replace original");
    File.WriteAllBytes(source,replacement);
    string previous=WindowsUpdateTransaction.CommitPreparedPortable(source,target,id,oldHash,newHash);
    Require(File.ReadAllBytes(previous).SequenceEqual(original)&&File.ReadAllBytes(target).SequenceEqual(replacement),"atomic replace retains exact previous bytes");
    await WindowsUpdateTransaction.RollbackPortableAsync(previous,target,id,oldHash,newHash);
    Require(File.ReadAllBytes(target).SequenceEqual(original)&&File.ReadAllBytes(previous).SequenceEqual(original),"rollback restores prior bytes without consuming backup");
    Require(File.ReadAllBytes(Path.Combine(atomicRoot,".mlv-update-"+id+".failed.exe")).SequenceEqual(replacement),"rollback preserves failed candidate");
    await RejectUpdate(()=>WindowsUpdateTransaction.RollbackPortableAsync(previous,target,Guid.NewGuid().ToString("N"),oldHash,newHash),"stale rollback rejected");
    var httpCandidate=new WindowsReleaseCatalog.Candidate(new Version(99,0,0),
        "https://github.com/michels-lab/michel-s-life-releases/releases/download/v99.0.0/MichelsLife-Portable-v99.0.0.exe",
        "https://github.com/michels-lab/michel-s-life-releases/releases/download/v99.0.0/MichelsLife-Portable-v99.0.0.exe.sha256","","");
    int calls=0;
    using(var http=new HttpClient(new UpdateFixtureHandler(req=>{
        calls++;
        if(calls==1)return UpdateFixtureHandler.Redirect(req,"https://release-assets.githubusercontent.com/signed-checksum");
        return UpdateFixtureHandler.Ok(req,System.Text.Encoding.UTF8.GetBytes(newHash));
    })))
        Require(await WindowsReleaseCatalog.ReadChecksumAsync(httpCandidate,http)==newHash&&calls==2,"approved GitHub asset redirect followed");
    calls=0;
    using(var http=new HttpClient(new UpdateFixtureHandler(req=>{
        calls++;return UpdateFixtureHandler.Redirect(req,"https://example.invalid/asset");
    })))
        await RejectUpdate(()=>WindowsReleaseCatalog.ReadChecksumAsync(httpCandidate,http),"foreign checksum redirect rejected");
    Require(calls==1,"foreign redirect never requested");
    using(var http=new HttpClient(new UpdateFixtureHandler(req=>UpdateFixtureHandler.Ok(req,replacement))))
    {
        string downloaded=Path.Combine(atomicRoot,"downloaded.exe");
        await WindowsReleaseCatalog.DownloadVerifiedAsync(httpCandidate,downloaded,newHash,http);
        Require(File.ReadAllBytes(downloaded).SequenceEqual(replacement),"HTTP payload digest and readback verified");
    }
    using(var http=new HttpClient(new UpdateFixtureHandler(req=>UpdateFixtureHandler.Ok(req,new byte[2048]))))
        await RejectUpdate(()=>WindowsReleaseCatalog.ReadChecksumAsync(httpCandidate,http),"oversized checksum rejected");
    using(var http=new HttpClient(new UpdateFixtureHandler(req=>UpdateFixtureHandler.Ok(req,original))))
    {
        await RejectUpdate(()=>WindowsReleaseCatalog.DownloadVerifiedAsync(httpCandidate,bad,newHash,http),"HTTP payload mismatch rejected");
        Require(!File.Exists(bad),"mismatched download leaves no executable");
    }
}
finally{Directory.Delete(atomicRoot,true);}
Console.WriteLine("PASS: verified Windows update transaction fixtures");

sealed class UpdateFixtureHandler(Func<HttpRequestMessage,HttpResponseMessage> reply):HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)=>Task.FromResult(reply(request));
    internal static HttpResponseMessage Redirect(HttpRequestMessage request,string target)
    {
        var response=new HttpResponseMessage(System.Net.HttpStatusCode.Redirect){RequestMessage=request};
        response.Headers.Location=new Uri(target);return response;
    }
    internal static HttpResponseMessage Ok(HttpRequestMessage request,byte[] content)=>
        new(System.Net.HttpStatusCode.OK){RequestMessage=request,Content=new ByteArrayContent(content)};
}
