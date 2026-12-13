using System.Reflection;
using System.Text.RegularExpressions;
using MichelsLife;

// Only an isolated GitHub-hosted Windows test process. No real app profile,
// executable, account, cloud, installer, or owner data is used here.
if(!OperatingSystem.IsWindows()||Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true"||
   Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")return 97;
if(args.Length>0&&args[0]==WindowsUpdateTransaction.HelperArg)
    return WindowsUpdateTransaction.RunHelper(args,out _)?0:1;

WindowsUpdateTransaction.CaptureStartupTicket();
string exe=Path.GetFullPath(Environment.ProcessPath??throw new InvalidOperationException());
string folder=Path.GetDirectoryName(exe)!;
string temp=Path.GetFullPath(Environment.GetEnvironmentVariable("RUNNER_TEMP")??throw new InvalidOperationException());
if(!string.Equals(Path.GetDirectoryName(folder),temp,StringComparison.OrdinalIgnoreCase)||
   !Regex.IsMatch(Path.GetFileName(folder),@"\Amlv-update-runtime-[a-f0-9]{32}\z"))return 98;
VerifiedBackupFile.RejectRedirect(folder);
string mutexName=@"Local\MichelsLab.MichelsLife."+System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value+".Instance";
using var mutex=new Mutex(true,mutexName,out bool primary);
if(!primary)return 99;
if(args.Length==0)
{
    string scenario=File.ReadAllText(Path.Combine(folder,"scenario.txt"));
    using(var live=System.Diagnostics.Process.GetCurrentProcess())
        Publish(Path.Combine(folder,"launched-process.txt"),live.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
    Publish(Path.Combine(folder,"launched.txt"),Assembly.GetExecutingAssembly().GetName().Version!.ToString());
    if(scenario=="early-exit")return 7;
    if(scenario=="wrong-receipt")
    {
        string transaction=File.ReadAllText(Path.Combine(folder,"job.txt"));
        Publish(Path.Combine(transaction,"startup-ready.json"),"{\"TransactionId\":\"wrong\",\"Pid\":1,\"StartUtcTicks\":1,\"Sha256\":\"wrong\"}");
    }
    else if(scenario is "success" or "delayed-release")
    {
        if(Environment.GetEnvironmentVariable(WindowsUpdateTransaction.StartupTicketVariable) is not null)return 94;
        if(!await WindowsUpdateTransaction.ConfirmStartupAsync())return 93;
        if(await WindowsUpdateTransaction.ConfirmStartupAsync())return 92; // one-shot
    }
    else return 0; // old generation relaunched after pre-start rollback
    // Keep exact process alive until helper records the terminal result.
    var deadline=System.Diagnostics.Stopwatch.StartNew();
    string result=Path.Combine(File.ReadAllText(Path.Combine(folder,"job.txt")),"result");
    while(!File.Exists(result)&&deadline.Elapsed<TimeSpan.FromSeconds(30))await Task.Delay(100);
    return File.Exists(result)?0:91;
}
if(args.Length!=3||args[0]!="--fixture-parent"||args[2] is not ("success" or "cancel" or "tamper" or "rollback" or "early-exit" or "wrong-receipt" or "delayed-release" or "permanent-lock" or "oversized-commit" or "prestage-tamper" or "cancel-live" or "revoke-commit-live"))return 96;
string source=Path.GetFullPath(args[1]);
if(!source.StartsWith(temp+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return 95;
string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"MichelsLife","Updates");
string job=WindowsUpdateTransaction.CreateJob(root);
Publish(Path.Combine(folder,"job.txt"),job);
Publish(Path.Combine(folder,"scenario.txt"),args[2]);
string hash=WindowsUpdateTransaction.HashFile(source);
string payload=Path.Combine(job,"payload.exe");
await WindowsUpdateTransaction.CopyVerifiedAsync(source,payload,hash);
var plan=await WindowsUpdateTransaction.PreparePortableAsync(job,exe,hash);
string transactionId=Path.GetFileName(job).Substring("transaction-".Length);
string staged=Path.Combine(folder,".mlv-update-"+transactionId+".new");
// Real production preparation must already have created a verified stage
// before the helper starts and before the original process authorizes exit.
if(!File.Exists(staged)||WindowsUpdateTransaction.HashFile(staged)!=hash)return 89;
Publish(Path.Combine(folder,"pre-exit-staged.txt"),hash);
int helper=await WindowsUpdateTransaction.StartHelperAsync(job,plan);
if(args[2]=="tamper")File.WriteAllText(payload,"synthetic changed payload");
if(args[2]=="prestage-tamper")File.WriteAllText(staged,"synthetic changed target-volume stage");
if(args[2] is "cancel-live" or "revoke-commit-live")
{
    if(args[2]=="revoke-commit-live")WindowsUpdateTransaction.AuthorizeHelper(job,helper);
    using var liveHelper=System.Diagnostics.Process.GetProcessById(helper);
    // Retain the actual process handle before it exits. GetProcessById alone
    // is not an owned handle and cannot supply ExitCode after termination.
    _=liveHelper.Handle;
    if(!string.Equals(liveHelper.MainModule?.FileName,Path.Combine(job,"helper.exe"),StringComparison.OrdinalIgnoreCase))return 85;
    WindowsUpdateTransaction.CancelPreparedJob(job,plan);
    WindowsUpdateTransaction.CancelPreparedJob(job,plan); // idempotent
    // Regression: old helper waited 90 seconds or until this parent exited.
    // The real child must terminate while the original is still alive.
    if(!liveHelper.WaitForExit(5000)||liveHelper.ExitCode==0)return 88;
    if(File.ReadAllText(Path.Combine(job,"result"))!="cancelled-before-exit")return 87;
    if(WindowsUpdateTransaction.HashFile(exe)!=plan.OldHash)return 86;
    Publish(Path.Combine(folder,"cancel-while-parent-live.txt"),"verified");
}
else if(args[2]=="oversized-commit")
    Publish(Path.Combine(job,"commit"),new string('7',4096));
else if(args[2]!="cancel")WindowsUpdateTransaction.AuthorizeHelper(job,helper);
return 0;

static void Publish(string path,string value)
{
    string pending=path+".pending";
    using(var stream=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))
    {stream.Write(System.Text.Encoding.UTF8.GetBytes(value));stream.Flush(true);}
    File.Move(pending,path,overwrite:false);
}
