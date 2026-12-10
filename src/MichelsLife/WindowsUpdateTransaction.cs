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
        var deadline=DateTime.UtcNow.AddSeconds(25);
        while(DateTime.UtcNow<deadline&&!process.HasExited)
        {
            string ready=Path.Combine(job,"ready");
            if(File.Exists(ready))
            {
                VerifiedBackupFile.RejectRedirect(ready);
                if(File.ReadAllText(ready)==process.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)&&!process.HasExited)return process.Id;
                throw new InvalidDataException("Portable helper readiness identity mismatch.");
            }
            await Task.Delay(100);
        }
        throw new InvalidOperationException("Portable updater did not confirm readiness; the current app remains open.");
    }
    internal static void AuthorizeHelper(string job,int pid)
    {
        string id=Path.GetFileName(job).Replace("transaction-","",StringComparison.Ordinal);
        if(!Same(job,Job(Root,id))||pid<=0)throw new InvalidDataException("Invalid update authorization.");
        using var process=Process.GetProcessById(pid);
        string identity=pid.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string ready=Path.Combine(job,"ready");VerifiedBackupFile.RejectRedirect(ready);
        if(process.HasExited||!Same(process.MainModule?.FileName??"",Path.Combine(job,"helper.exe"))||
            File.ReadAllText(ready)!=identity)throw new InvalidDataException("Updater readiness expired.");
        Receipt(Path.Combine(job,"commit"),identity);
    }
    private static void Receipt(string path,string value)
    {
        string staged=path+".pending";
        using(var file=new FileStream(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {byte[] data=System.Text.Encoding.UTF8.GetBytes(value);file.Write(data);file.Flush(true);}
        File.Move(staged,path,overwrite:false);
    }
    // Stage on the target volume and replace atomically. Original bytes are
    // retained beside the target; no fallback that truncates the running app.
    internal static async Task<string> ReplacePortableAsync(string source,string target,string id,string oldHash,string newHash)
    {
        if(!Id(id)||!Digest(oldHash)||!Digest(newHash)||oldHash==newHash||Same(source,target))
            throw new InvalidDataException("Invalid portable replacement identity.");
        string folder=Path.GetDirectoryName(Path.GetFullPath(target))??throw new InvalidDataException("Invalid target.");
        string next=Path.Combine(folder,".mlv-update-"+id+".new");
        string previous=Path.Combine(folder,".mlv-update-"+id+".previous.exe");
        VerifiedBackupFile.RejectRedirect(target);VerifiedBackupFile.RejectRedirect(previous);
        if(File.Exists(previous)||Directory.Exists(previous)||HashFile(target)!=oldHash)
            throw new InvalidDataException("Current executable changed or rollback name occupied.");
        await CopyVerifiedAsync(source,next,newHash);
        VerifiedBackupFile.RejectRedirect(next);VerifiedBackupFile.RejectRedirect(target);VerifiedBackupFile.RejectRedirect(previous);
        if(HashFile(target)!=oldHash||File.Exists(previous)||Directory.Exists(previous))
            throw new InvalidDataException("Current executable changed before replacement.");
        File.Replace(next,target,previous,ignoreMetadataErrors:false);
        if(HashFile(previous)!=oldHash||HashFile(target)!=newHash)
            throw new IOException("Atomic replacement readback failed; all remaining copies retained.");
        return previous;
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
        string? job=null;Plan? plan=null;bool authorizedExit=false;
        try
        {
            if(args.Length!=2||args[0]!=HelperArg||!Id(args[1]))return false;
            string id=args[1];job=Job(Root,id);
            string helper=Path.Combine(job,"helper.exe"),payload=Path.Combine(job,"payload.exe"),planPath=Path.Combine(job,"plan.json");
            if(!Same(Environment.ProcessPath??"",helper))return false;
            VerifiedBackupFile.RejectRedirect(planPath);
            if(new FileInfo(planPath).Length>8192)return false;
            plan=JsonSerializer.Deserialize<Plan>(File.ReadAllText(planPath))??throw new InvalidDataException("Missing update plan.");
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
            Receipt(Path.Combine(job,"ready"),Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if(!parent.WaitForExit(90000))throw new TimeoutException("Application did not exit; no replacement performed.");
            string authorization=Path.Combine(job,"commit");
            VerifiedBackupFile.RejectRedirect(authorization);
            if(!File.Exists(authorization)||File.ReadAllText(authorization)!=Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture))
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
                    previous=ReplacePortableAsync(payload,plan.Target,id,plan.OldHash,plan.NewHash).GetAwaiter().GetResult();
                }
                finally{if(held)guard.ReleaseMutex();}
            }
            // Dispose the mutex handle, not just its ownership: DesktopShell
            // treats an existing named mutex as another application instance.
            try
            {
                using var launched=Process.Start(new ProcessStartInfo{FileName=plan.Target,WorkingDirectory=Path.GetDirectoryName(plan.Target)!,UseShellExecute=false})
                    ??throw new InvalidOperationException("Could not relaunch updated application.");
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
            Receipt(Path.Combine(job,"result"),"replacement-launched");
            return true;
        }
        catch
        {
            if(job is not null)try{Receipt(Path.Combine(job,"result"),"update-not-completed");}catch{}
            // Only relaunch the proven original after this exact parent exited.
            if(authorizedExit&&plan is not null)try
            {
                if(HashFile(plan.Target)==plan.OldHash)
                    Process.Start(new ProcessStartInfo{FileName=plan.Target,WorkingDirectory=Path.GetDirectoryName(plan.Target)!,UseShellExecute=false})?.Dispose();
            }catch{}
            return false;
        }
    }
}
