using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MichelsLife;

// One native transaction for every Windows update. No batch file, shell
// expansion, predictable replacement file, or destructive fallback copy.
// This protects against interrupted/concurrent application operations; it is
// not a security boundary against arbitrary code already running as this user.
internal static class WindowsUpdateTransaction
{
    internal const string HelperArg="--apply-verified-portable";
    private static int _busy;
    internal const string StartupTicketVariable="MICHELS_LIFE_VERIFIED_UPDATE_JOB";
    private static string? _startupTicket;
    internal sealed record StartupProof(string TransactionId,int Pid,long StartUtcTicks,string Sha256);
    // The ticket is process-local and removed before WebView2 or any child
    // process is started. A regular launch is not an update acknowledgment.
    internal static void CaptureStartupTicket()
    {
        try
        {
            string? ticket=Environment.GetEnvironmentVariable(StartupTicketVariable);
            Environment.SetEnvironmentVariable(StartupTicketVariable,null,EnvironmentVariableTarget.Process);
            _startupTicket=Id(ticket??"")?ticket:null;
        }
        catch{_startupTicket=null;}
    }
    internal static string ReadSmall(string path,int maximum)
    {
        VerifiedBackupFile.RejectRedirect(path);
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length<1||stream.Length>maximum)throw new InvalidDataException("Update receipt size rejected.");
        using var reader=new StreamReader(stream,new System.Text.UTF8Encoding(false,true),detectEncodingFromByteOrderMarks:false);
        string value=reader.ReadToEnd();
        if(value.Length>maximum)throw new InvalidDataException("Update receipt size rejected.");
        return value;
    }
    internal static bool MatchesStartupProof(StartupProof? proof,string id,int pid,long start,string hash)=>
        proof is not null&&Id(id)&&Digest(hash)&&pid>0&&start>0&&
        proof.TransactionId==id&&proof.Pid==pid&&proof.StartUtcTicks==start&&proof.Sha256==hash;
    // Only called after the canonical local startup surface has been revealed.
    // Failure to write evidence cannot interrupt a user's otherwise usable app.
    internal static Task<bool> ConfirmStartupAsync()
    {
        string? id=Interlocked.Exchange(ref _startupTicket,null);
        if(id is null)return Task.FromResult(false);
        return Task.Run(()=>{
            try
            {
                string job=Job(Root,id);
                var plan=JsonSerializer.Deserialize<Plan>(ReadSmall(Path.Combine(job,"plan.json"),8192));
                string? exe=Environment.ProcessPath;
                if(plan is null||exe is null||!Same(exe,plan.Target)||!Digest(plan.NewHash)||
                   !Digest(plan.OldHash)||plan.NewHash==plan.OldHash||plan.ParentPid==Environment.ProcessId)return false;
                if(CancellationRequested(job))return false;
                string ready=ReadSmall(Path.Combine(job,"ready"),32);
                if(!int.TryParse(ready,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out int helperPid)||
                   helperPid<=0||helperPid==Environment.ProcessId||ReadSmall(Path.Combine(job,"commit"),32)!=ready)return false;
                using var helper=Process.GetProcessById(helperPid);
                if(helper.HasExited||!Same(helper.MainModule?.FileName??"",Path.Combine(job,"helper.exe"))||HashFile(exe)!=plan.NewHash)return false;
                using var current=Process.GetCurrentProcess();
                var proof=new StartupProof(id,current.Id,current.StartTime.ToUniversalTime().Ticks,plan.NewHash);
                Receipt(Path.Combine(job,"startup-ready.json"),JsonSerializer.Serialize(proof));
                return true;
            }
            catch{return false;}
        });
    }
    // A successful CreateProcess is not proof that the application reached
    // its usable UI. Bind proof to this exact live process, never a stale PID.
    private static bool WaitForStartupProof(Process process,string job,string id,string expectedHash)
    {
        try
        {
            long start=process.StartTime.ToUniversalTime().Ticks;
            var deadline=Stopwatch.StartNew();
            string path=Path.Combine(job,"startup-ready.json");
            while(deadline.Elapsed<TimeSpan.FromSeconds(180))
            {
                if(process.HasExited)return false;
                if(File.Exists(path))
                {
                    var proof=JsonSerializer.Deserialize<StartupProof>(ReadSmall(path,2048));
                    if(!MatchesStartupProof(proof,id,process.Id,start,expectedHash))return false;
                    return !process.HasExited;
                }
                if(process.WaitForExit(200))return false;
            }
        }
        catch{}
        return false;
    }
    private static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"MichelsLife","Updates");
    internal sealed record Plan(int ParentPid,long ParentStartUtcTicks,string Target,string OldHash,string NewHash);
    private sealed class Lease:IDisposable
    {
        private int _released;
        public void Dispose(){if(Interlocked.Exchange(ref _released,1)==0)Interlocked.Exchange(ref _busy,0);}
    }
    internal static IDisposable Acquire()
    {
        if(Interlocked.CompareExchange(ref _busy,1,0)!=0)
            throw new InvalidOperationException("An update is already being prepared.");
        return new Lease();
    }
    private static bool Digest(string value)=>Regex.IsMatch(value??"",@"\A[a-f0-9]{64}\z");
    private static bool Id(string value)=>Regex.IsMatch(value??"",@"\A[a-f0-9]{32}\z");
    private static bool Same(string a,string b)=>string.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);
    private static string Job(string root,string id)
    {
        if(!Id(id))throw new InvalidDataException("Invalid update transaction identity.");
        string dir=Path.Combine(Path.GetFullPath(root),"transaction-"+id);
        VerifiedBackupFile.RejectRedirect(dir);
        return dir;
    }
    internal static string CreateJob(string root)
    {
        if(!Same(root,Root))throw new InvalidDataException("Unexpected update directory.");
        VerifiedBackupFile.RejectRedirect(root);Directory.CreateDirectory(root);
        string dir=Job(root,Guid.NewGuid().ToString("N"));
        if(Directory.Exists(dir)||File.Exists(dir))throw new IOException("Update transaction already exists.");
        Directory.CreateDirectory(dir);VerifiedBackupFile.RejectRedirect(dir);
        return dir;
    }
    internal static string HashFile(string path)
    {
        VerifiedBackupFile.RejectRedirect(path);
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length<1||stream.Length>WindowsReleaseCatalog.MaxPackageBytes)throw new InvalidDataException("Update file size rejected.");
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
    internal static async Task StageAsync(Stream input,string destination,string expectedHash,long maxBytes,CancellationToken token=default,long? expectedLength=null)
    {
        if(!Digest(expectedHash)||maxBytes<1||maxBytes>WindowsReleaseCatalog.MaxPackageBytes||
           (expectedLength.HasValue&&(expectedLength.Value<1||expectedLength.Value>maxBytes)))
            throw new InvalidDataException("Invalid update payload limits.");
        VerifiedBackupFile.RejectRedirect(destination);
        bool created=false;
        try
        {
            using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long total=0;byte[] buffer=new byte[128*1024];
            await using(var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None,buffer.Length,FileOptions.Asynchronous))
            {
                created=true;int count;
                while((count=await input.ReadAsync(buffer.AsMemory(),token))!=0)
                {
                    if(total>maxBytes-count)throw new InvalidDataException("Update package exceeds limit.");
                    total+=count;sha.AppendData(buffer,0,count);
                    await output.WriteAsync(buffer.AsMemory(0,count),token);
                }
                if(total<1||(expectedLength.HasValue&&total!=expectedLength.Value)||
                    Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant()!=expectedHash)
                    throw new InvalidDataException("Update package failed length or SHA-256 verification.");
                await output.FlushAsync(token);output.Flush(flushToDisk:true);
            }
            token.ThrowIfCancellationRequested();
            if(HashFile(destination)!=expectedHash)throw new InvalidDataException("Staged update readback failed.");
            token.ThrowIfCancellationRequested();
        }
        catch
        {
            // Only a file successfully created by this transaction may be removed.
            if(created)try{VerifiedBackupFile.RejectRedirect(destination);File.Delete(destination);}catch{}
            throw;
        }
    }
    internal static async Task CopyVerifiedAsync(string source,string destination,string expectedHash)
    {
        VerifiedBackupFile.RejectRedirect(source);
        await using var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read,128*1024,FileOptions.Asynchronous);
        await StageAsync(input,destination,expectedHash,WindowsReleaseCatalog.MaxPackageBytes,expectedLength:input.Length);
    }

    internal static async Task<Plan> PreparePortableAsync(string job,string target,string newHash)
    {
        VerifiedBackupFile.RejectRedirect(job);VerifiedBackupFile.RejectRedirect(target);
        if(!Same(job,Job(Root,Path.GetFileName(job).Replace("transaction-","",StringComparison.Ordinal)))||
            !Same(target,Environment.ProcessPath??"")||WindowsReleaseCatalog.IsInstalledCopy(target))
            throw new InvalidDataException("Portable update target rejected.");
        if(await Task.Run(()=>HashFile(Path.Combine(job,"payload.exe")))!=newHash)
            throw new InvalidDataException("Prepared update payload changed.");
        string oldHash=await Task.Run(()=>HashFile(target));
        await CopyVerifiedAsync(target,Path.Combine(job,"helper.exe"),oldHash);
        // Prepare the verified replacement on the target volume while the
        // application is still running. Disk/permission failure here cannot
        // strand the user after the durable exit has been authorized.
        string id=Path.GetFileName(job).Replace("transaction-","",StringComparison.Ordinal);
        await PreparePortableReplacementAsync(Path.Combine(job,"payload.exe"),target,id,oldHash,newHash);
        using var parent=Process.GetCurrentProcess();
        var plan=new Plan(parent.Id,parent.StartTime.ToUniversalTime().Ticks,Path.GetFullPath(target),oldHash,newHash);
        await using var file=new FileStream(Path.Combine(job,"plan.json"),FileMode.CreateNew,FileAccess.Write,FileShare.None);
        await JsonSerializer.SerializeAsync(file,plan);await file.FlushAsync();file.Flush(true);
        return plan;
    }
    internal static async Task<int> StartHelperAsync(string job,Plan plan)
    {
        string id=Path.GetFileName(job).Replace("transaction-","",StringComparison.Ordinal);
        if(!Same(job,Job(Root,id))||plan.ParentPid!=Environment.ProcessId||
           await Task.Run(()=>HashFile(Path.Combine(job,"helper.exe")))!=plan.OldHash)
            throw new InvalidDataException("Portable helper changed.");
        var info=new ProcessStartInfo{FileName=Path.Combine(job,"helper.exe"),UseShellExecute=false,WorkingDirectory=job};
        info.ArgumentList.Add(HelperArg);info.ArgumentList.Add(id);
        using var process=Process.Start(info)??throw new InvalidOperationException("Could not start verified updater.");
        var deadline=Stopwatch.StartNew();
        while(deadline.Elapsed<TimeSpan.FromSeconds(25)&&!process.HasExited)
        {
            string ready=Path.Combine(job,"ready");
            if(File.Exists(ready))
            {
                if(ReadSmall(ready,32)==process.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)&&!process.HasExited)return process.Id;
                throw new InvalidDataException("Portable helper readiness identity mismatch.");
            }
            await Task.Delay(100);
        }
        throw new InvalidOperationException("Portable updater did not confirm readiness; the current app remains open.");
    }
    // Only this exact, still-running original can revoke its transaction.
    // A cancellation is terminal, including after commit but before parent
    // exit. No process is killed and no existing file is deleted.
    private static bool CancellationRequested(string job)
    {
        string path=Path.Combine(job,"cancel");
        VerifiedBackupFile.RejectRedirect(path);
        try{_=File.GetAttributes(path);}
        catch(FileNotFoundException){return false;}
        catch(DirectoryNotFoundException){return false;}
        if(ReadSmall(path,32)!="cancelled")
            throw new InvalidDataException("Invalid update cancellation receipt.");
        return true;
    }
    internal static void CancelPreparedJob(string job,Plan plan)
    {
        string id=Path.GetFileName(job).Replace("transaction-","",StringComparison.Ordinal);
        using var current=Process.GetCurrentProcess();
        if(!Same(job,Job(Root,id))||plan.ParentPid!=current.Id||
           plan.ParentStartUtcTicks!=current.StartTime.ToUniversalTime().Ticks||
           !Same(plan.Target,Environment.ProcessPath??""))
            throw new InvalidDataException("Update cancellation identity rejected.");
        var stored=JsonSerializer.Deserialize<Plan>(ReadSmall(Path.Combine(job,"plan.json"),8192));
        if(stored!=plan)throw new InvalidDataException("Update cancellation plan changed.");
        if(!CancellationRequested(job))Receipt(Path.Combine(job,"cancel"),"cancelled");
    }
    private static bool WaitForParentExitOrCancellation(Process parent,string job)
    {
        var deadline=Stopwatch.StartNew();
        while(deadline.Elapsed<TimeSpan.FromSeconds(90))
        {
            if(CancellationRequested(job))return false;
            if(parent.WaitForExit(100))
                // The parent may publish its final decision immediately before exit.
                return !CancellationRequested(job);
        }
        throw new TimeoutException("Application did not exit; no replacement performed.");
    }
    internal static void AuthorizeHelper(string job,int pid)
    {
        string id=Path.GetFileName(job).Replace("transaction-","",StringComparison.Ordinal);
        if(!Same(job,Job(Root,id))||pid<=0||CancellationRequested(job))throw new InvalidDataException("Invalid or cancelled update authorization.");
        using var process=Process.GetProcessById(pid);
        string identity=pid.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string ready=Path.Combine(job,"ready");VerifiedBackupFile.RejectRedirect(ready);
        if(process.HasExited||!Same(process.MainModule?.FileName??"",Path.Combine(job,"helper.exe"))||
            ReadSmall(ready,32)!=identity)throw new InvalidDataException("Updater readiness expired.");
        Receipt(Path.Combine(job,"commit"),identity);
    }
    private static void Receipt(string path,string value)
    {
        string staged=path+".pending";
        using(var file=new FileStream(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {byte[] data=System.Text.Encoding.UTF8.GetBytes(value);file.Write(data);file.Flush(true);}
        File.Move(staged,path,overwrite:false);
    }
    // Exact parent exit and image release are separate Windows boundaries.
    // Called after verified termination and mutex acquisition; never write,
    // truncate, forcibly close, or retry an ambiguous atomic replacement.
    internal static bool IsTransientTargetLock(Exception error) =>
        OperatingSystem.IsWindows() &&
        ((error is IOException && (error.HResult & 0xffff) is 32 or 33) ||
         (error is UnauthorizedAccessException && (error.HResult & 0xffff)==5));

    internal static async Task WaitForPortableTargetReleaseAsync(string target,Action? onWait=null)
    {
        var deadline=Stopwatch.StartNew();
        bool notified=false;
        while(true)
        {
            VerifiedBackupFile.RejectRedirect(target);
            try
            {
                using var probe=new FileStream(target,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
                return;
            }
            catch(Exception error) when(IsTransientTargetLock(error))
            {
                if(!notified){onWait?.Invoke();notified=true;}
                if(deadline.Elapsed>=TimeSpan.FromSeconds(8))
                    throw new IOException("Portable executable remains locked; no replacement attempted.",error);
                await Task.Delay(100);
            }
        }
    }

    private static (string Next,string Previous) PortablePaths(string target,string id,string oldHash,string newHash)
    {
        if(!Id(id)||!Digest(oldHash)||!Digest(newHash)||oldHash==newHash)
            throw new InvalidDataException("Invalid portable replacement identity.");
        string folder=Path.GetDirectoryName(Path.GetFullPath(target))??throw new InvalidDataException("Invalid target.");
        return (Path.Combine(folder,".mlv-update-"+id+".new"),
            Path.Combine(folder,".mlv-update-"+id+".previous.exe"));
    }
    private static void VerifyOriginalTarget(string target,string previous,string oldHash)
    {
        VerifiedBackupFile.RejectRedirect(target);
        VerifiedBackupFile.RejectRedirect(previous);
        if(File.Exists(previous)||Directory.Exists(previous)||HashFile(target)!=oldHash)
            throw new InvalidDataException("Current executable changed or rollback name occupied.");
    }
    // This stage is create-only and verified by the shared streaming
    // implementation. Retain transaction-owned verified files on ambiguity.
    internal static async Task PreparePortableReplacementAsync(string source,string target,string id,string oldHash,string newHash)
    {
        if(Same(source,target))throw new InvalidDataException("Portable source equals target.");
        var (next,previous)=PortablePaths(target,id,oldHash,newHash);
        VerifyOriginalTarget(target,previous,oldHash);
        await CopyVerifiedAsync(source,next,newHash);
    }
    private static void VerifyPreparedPortable(string source,string target,string id,string oldHash,string newHash)
    {
        if(Same(source,target))throw new InvalidDataException("Portable source equals target.");
        var (next,previous)=PortablePaths(target,id,oldHash,newHash);
        VerifyOriginalTarget(target,previous,oldHash);
        if(HashFile(source)!=newHash||HashFile(next)!=newHash)
            throw new InvalidDataException("Prepared portable bytes changed.");
    }
    // No payload copy or flush after exit. Both independently verified
    // inputs are fenced again, then the same-volume replacement is atomic.
    internal static string CommitPreparedPortable(string source,string target,string id,string oldHash,string newHash)
    {
        var (next,previous)=PortablePaths(target,id,oldHash,newHash);
        VerifyPreparedPortable(source,target,id,oldHash,newHash);
        VerifiedBackupFile.RejectRedirect(next);
        VerifyOriginalTarget(target,previous,oldHash);
        File.Replace(next,target,previous,ignoreMetadataErrors:false);
        if(HashFile(previous)!=oldHash||HashFile(target)!=newHash)
            throw new IOException("Atomic replacement readback failed; all remaining copies retained.");
        return previous;
    }
    // Shared convenience for direct transaction tests; the real helper uses
    // the two phases separately across the durable exit boundary.
    internal static async Task<string> ReplacePortableAsync(string source,string target,string id,string oldHash,string newHash)
    {
        await PreparePortableReplacementAsync(source,target,id,oldHash,newHash);
        return CommitPreparedPortable(source,target,id,oldHash,newHash);
    }
    internal static async Task RollbackPortableAsync(string previous,string target,string id,string oldHash,string newHash)
    {
        if(!Id(id)||HashFile(previous)!=oldHash||HashFile(target)!=newHash)
            throw new InvalidDataException("Rollback identities changed.");
        string folder=Path.GetDirectoryName(target)!;
        string rollback=Path.Combine(folder,".mlv-update-"+id+".rollback");
        string failed=Path.Combine(folder,".mlv-update-"+id+".failed.exe");
        VerifiedBackupFile.RejectRedirect(failed);
        if(File.Exists(failed)||Directory.Exists(failed))throw new IOException("Rollback destination occupied.");
        await CopyVerifiedAsync(previous,rollback,oldHash);
        VerifiedBackupFile.RejectRedirect(rollback);VerifiedBackupFile.RejectRedirect(target);VerifiedBackupFile.RejectRedirect(failed);
        if(HashFile(target)!=newHash||File.Exists(failed)||Directory.Exists(failed))throw new InvalidDataException("Rollback target changed.");
        File.Replace(rollback,target,failed,ignoreMetadataErrors:false);
        if(HashFile(target)!=oldHash||HashFile(failed)!=newHash)throw new IOException("Rollback readback failed.");
    }
    internal static bool RunHelper(string[] args,out bool reportFailure)
    {
        reportFailure=false;
        string? job=null;Plan? plan=null;bool authorizedExit=false,replacementStarted=false;
        try
        {
            if(args.Length!=2||args[0]!=HelperArg||!Id(args[1]))return false;
            string id=args[1];job=Job(Root,id);
            string helper=Path.Combine(job,"helper.exe"),payload=Path.Combine(job,"payload.exe"),planPath=Path.Combine(job,"plan.json");
            if(!Same(Environment.ProcessPath??"",helper))return false;
            plan=JsonSerializer.Deserialize<Plan>(ReadSmall(planPath,8192))??throw new InvalidDataException("Missing update plan.");
            if(plan.ParentPid<=0||plan.ParentPid==Environment.ProcessId||!Digest(plan.OldHash)||!Digest(plan.NewHash)||
               WindowsReleaseCatalog.IsInstalledCopy(plan.Target)||HashFile(helper)!=plan.OldHash||HashFile(payload)!=plan.NewHash)
                throw new InvalidDataException("Invalid portable update plan.");
            using var parent=Process.GetProcessById(plan.ParentPid);
            // Bind to a live process handle and exact birth time before allowing
            // it to exit. A recycled PID or unrelated executable is rejected.
            _=parent.Handle;
            if(parent.StartTime.ToUniversalTime().Ticks!=plan.ParentStartUtcTicks||
               !Same(parent.MainModule?.FileName??"",plan.Target)||HashFile(plan.Target)!=plan.OldHash)
                throw new InvalidDataException("Portable parent identity changed.");
            // Refuse readiness while the original process is still alive if
            // the target-volume stage is missing, changed or ambiguous.
            VerifyPreparedPortable(payload,plan.Target,id,plan.OldHash,plan.NewHash);
            Receipt(Path.Combine(job,"ready"),Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if(!WaitForParentExitOrCancellation(parent,job))
            {
                Receipt(Path.Combine(job,"result"),"cancelled-before-exit");
                return false;
            }
            string authorization=Path.Combine(job,"commit");
            VerifiedBackupFile.RejectRedirect(authorization);
            if(!File.Exists(authorization)||ReadSmall(authorization,32)!=Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture))
                throw new InvalidOperationException("Update was not committed by the original application.");
            authorizedExit=true;reportFailure=true;
            // Never replace while a second application instance is active.
            string mutexName=@"Local\MichelsLab.MichelsLife."+System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value+".Instance";
            string previous;
            using(var guard=new Mutex(false,mutexName))
            {
                bool held=false;
                try
                {
                    try{held=guard.WaitOne(TimeSpan.FromSeconds(10));}catch(AbandonedMutexException){held=true;}
                    if(!held)throw new InvalidOperationException("Another application instance is active.");
                    WaitForPortableTargetReleaseAsync(plan.Target,()=>{
                        // Evidence of actual lock observation, not authorization.
                        try{Receipt(Path.Combine(job,"target-release-wait"),"observed");}catch{}
                    }).GetAwaiter().GetResult();
                    previous=CommitPreparedPortable(payload,plan.Target,id,plan.OldHash,plan.NewHash);
                }
                finally{if(held)guard.ReleaseMutex();}
            }
            // Dispose the mutex handle, not just its ownership: DesktopShell
            // treats an existing named mutex as another application instance.
            Process launched;
            try
            {
                var start=new ProcessStartInfo{FileName=plan.Target,WorkingDirectory=Path.GetDirectoryName(plan.Target)!,UseShellExecute=false};
                start.Environment[StartupTicketVariable]=id;
                launched=Process.Start(start)??throw new InvalidOperationException("Could not relaunch updated application.");
                replacementStarted=true;
            }
            catch
            {
                using var guard=new Mutex(false,mutexName);
                bool held=false;
                try
                {
                    try{held=guard.WaitOne(TimeSpan.FromSeconds(10));}catch(AbandonedMutexException){held=true;}
                    if(!held)throw;
                    RollbackPortableAsync(previous,plan.Target,id,plan.OldHash,plan.NewHash).GetAwaiter().GetResult();
                }
                finally{if(held)guard.ReleaseMutex();}
                throw;
            }
            using(launched)
            {
                bool confirmed=WaitForStartupProof(launched,job,id,plan.NewHash);
                Receipt(Path.Combine(job,"result"),confirmed?"replacement-ready":"replacement-startup-unconfirmed");
                // Do not downgrade after the replacement actually started:
                // it may already have migrated the user's profile. Preserve
                // both verified executables and report the uncertainty.
                return confirmed;
            }
        }
        catch
        {
            if(job is not null)try{Receipt(Path.Combine(job,"result"),replacementStarted?"replacement-startup-unconfirmed":"update-not-completed");}catch{}
            // Only relaunch the proven original after this exact parent exited.
            if(authorizedExit&&!replacementStarted&&plan is not null)try
            {
                if(HashFile(plan.Target)==plan.OldHash)
                    Process.Start(new ProcessStartInfo{FileName=plan.Target,WorkingDirectory=Path.GetDirectoryName(plan.Target)!,UseShellExecute=false})?.Dispose();
            }catch{}
            return false;
        }
    }
}
