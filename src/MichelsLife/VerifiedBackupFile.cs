using System.Text;
using System.Text.Json;
using System.Security.Cryptography;

namespace MichelsLife;

// A restore point must be complete and readable before any destructive operation.
// Stage beside the destination so a failed write leaves the previous file intact.
internal static class VerifiedBackupFile
{
    internal static void Validate(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException("Backup is empty.");
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || root.TryGetProperty("error",out _))
            throw new InvalidDataException("Backup is not a successful state capture.");
        bool ObjectField(string key) => root.TryGetProperty(key,out var v) && v.ValueKind == JsonValueKind.Object;
        if (!ObjectField("state") && !ObjectField("runtimeState") && !ObjectField("localStorage"))
            throw new InvalidDataException("Backup has no restorable state.");
    }

    // A process can disappear after staging but before publication. The
    // fixed, opaque filename is never a live generation. Readers may offer
    // it only after revalidating the product envelope and digest.
    internal static bool IsStageName(string name)=>System.Text.RegularExpressions.Regex.IsMatch(name,@"\A\.mlv-(?:rotate|backup)-[a-f0-9]{32}\.part\z");
    // Write-side inventory: only not-found errors mean absence. File.Exists
    // and Directory.Exists can return false on denied or malformed entries.
    // Read-only pickers still isolate invalid individual copies separately.
    internal static bool PresentFile(string path)=>PresentEntry(path,directory:false);
    internal static bool PresentDirectory(string path)=>PresentEntry(path,directory:true);
    private static bool PresentEntry(string path,bool directory)
    {
        RejectRedirect(path);
        try
        {
            if(File.GetAttributes(path).HasFlag(FileAttributes.Directory)!=directory)
                throw new InvalidDataException("Recovery entry has unexpected type");
            return true;
        }
        catch(FileNotFoundException){return false;}
        catch(DirectoryNotFoundException){return false;}
    }
    internal static IEnumerable<string> StageNames(string folder)
    {
        if(!PresentDirectory(folder))yield break;
        foreach(string path in Directory.EnumerateFileSystemEntries(folder,".mlv-*.part"))
        {
            string name=Path.GetFileName(path);
            if(IsStageName(name)&&PresentFile(path))yield return name;
        }
    }
    // A stage is unresolved until its exact bytes are in an explicitly
    // published recovery archive. The original stage is never deleted here.
    // A matching name/timestamp alone is not proof of preservation.
    internal static async Task<bool> HasUnreviewedStagesAsync(string folder)
    {
        var names=StageNames(folder).ToArray();
        if(names.Length==0)return false;
        var archives=Directory.EnumerateDirectories(folder,"preserved-*")
            .Where(d=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(d),@"\Apreserved-[0-9]{14}-[a-f0-9]{32}\z")&&
                !File.GetAttributes(d).HasFlag(FileAttributes.ReparsePoint)).ToArray();
        foreach(string name in names)
        {
            string stage=Path.Combine(folder,name);
            long length=new FileInfo(stage).Length;
            byte[]? digest=null;
            bool preserved=false;
            foreach(string archive in archives)
            {
                string copy=Path.Combine(archive,name);
                if(!PresentFile(copy)||new FileInfo(copy).Length!=length)continue;
                digest??=await DigestFileAsync(stage);
                // Materialize both digests before converting to spans; .NET 8
                // cannot carry the first ReadOnlySpan across an await.
                byte[] copyDigest=await DigestFileAsync(copy);
                if(CryptographicOperations.FixedTimeEquals(digest,copyDigest))
                {preserved=true;break;}
            }
            if(!preserved)return true;
        }
        return false;
    }
    internal static async Task<string> StageRotationAsync(string destination,string json,Guid? stageId=null)
    {
        Validate(json);
        string path=Path.GetFullPath(destination);
        RejectRedirect(path);
        string parent=Path.GetDirectoryName(path)??throw new InvalidDataException("Backup path invalid.");
        string staged=Path.Combine(parent,".mlv-rotate-"+(stageId??Guid.NewGuid()).ToString("N")+".part");
        // A failed create-only promotion to the rotation stage is itself an
        // interrupted internal checkpoint. Keep the flushed .mlv-backup
        // stage so recovery can offer its exact bytes, just as for a failed
        // final generation promotion. External exports keep their cleanup.
        await WriteAsync(staged,json,overwrite:false,retainVerifiedStageOnFailure:true);
        return staged;
    }
    internal static async Task RotateAsync(string destination,string previous,string json,string expectedCurrent,string? expectedPreviousDigest,string? expectedCurrentDigest=null)
    {
        Validate(json);Validate(expectedCurrent);
        string path=Path.GetFullPath(destination),prior=Path.GetFullPath(previous);
        string parent=Path.GetDirectoryName(path)??throw new InvalidDataException("Backup path invalid.");
        if(!string.Equals(parent,Path.GetDirectoryName(prior),StringComparison.OrdinalIgnoreCase)||
           string.Equals(path,prior,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Recovery rotation requires distinct files in one directory.");
        RejectRedirect(path);RejectRedirect(prior);
        // Some legacy device records contain a valid UTF-8 BOM. Their parsed
        // JSON is normalized but the rotation must bind the original bytes.
        byte[] expected=expectedCurrentDigest is null
            ?SHA256.HashData(new UTF8Encoding(false,true).GetBytes(expectedCurrent))
            :Convert.FromHexString(expectedCurrentDigest);
        if(expected.Length!=32)throw new InvalidDataException("Invalid current recovery digest");
        byte[] next=SHA256.HashData(new UTF8Encoding(false,true).GetBytes(json));
        // WriteAsync flushes and verifies staging before touching either active
        // generation. If the replace fails, retain the independently recoverable
        // stage rather than deleting the only verified copy of the new board.
        string staged=await StageRotationAsync(path,json);
        RejectRedirect(path);RejectRedirect(prior);
        if(!CryptographicOperations.FixedTimeEquals(await DigestFileAsync(path),expected))
            throw new IOException("Recovery changed before rotation.");
        // File.Replace also overwrites the backup destination. The caller's
        // reviewed previous generation (including its absence) is a second
        // precondition, not a disposable slot. Never adopt a newly arrived
        // generation as the baseline while staging this rotation.
        bool previousPresent=PresentFile(prior);
        if(previousPresent!=(expectedPreviousDigest is not null))
            throw new IOException("Previous recovery generation inventory changed before rotation.");
        if(previousPresent&&Convert.ToHexString(await DigestFileAsync(prior)).ToLowerInvariant()!=expectedPreviousDigest)
            throw new IOException("Previous recovery generation changed before rotation.");
        if(!CryptographicOperations.FixedTimeEquals(await DigestFileAsync(staged),next))
            throw new IOException("Recovery rotation stage changed before publication.");
        // Success consumes the stage. Failure does not authorize its deletion.
        RejectRedirect(staged);
        RejectRedirect(path);
        RejectRedirect(prior);
        File.Replace(staged,path,prior,ignoreMetadataErrors:false);
        if(!CryptographicOperations.FixedTimeEquals(await DigestFileAsync(path),next)||
           !CryptographicOperations.FixedTimeEquals(await DigestFileAsync(prior),expected))
            throw new IOException("Recovery rotation readback failed.");
    }
    internal static async Task<byte[]> DigestFileAsync(string path)
    {
        RejectRedirect(path);
        await using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        return await SHA256.HashDataAsync(stream);
    }
    internal static void RejectRedirect(string path)
    {
        // Follow the textual ancestors, not just the final file. This also
        // blocks export aliases through a parent directory junction.
        for(string? current=Path.GetFullPath(path);current is not null;current=Path.GetDirectoryName(current))
        {
            // Exists follows targets and can hide broken links. Inspect the
            // entry itself, allowing absence but not inaccessible ancestors.
            FileAttributes attributes;
            try{attributes=File.GetAttributes(current);}
            catch(FileNotFoundException){continue;}
            catch(DirectoryNotFoundException){continue;}
            if(attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("Backup path redirected.");
        }
    }
    // Read the actual opened generation with a byte ceiling and strict UTF-8.
    // A length probe followed by ReadAllText can race a replacement/growing
    // file and silently decode malformed bytes. No fallback to another file.
    private static byte[] BoundedBuffer(FileStream input,int maxBytes)
    {
        long length=input.Length;
        if(maxBytes<=0||length<1||length>maxBytes)
            throw new InvalidDataException("Recovery generation size limit");
        return new byte[(int)length];
    }
    private static string DecodeBounded(byte[] bytes)
    {
        try{return new UTF8Encoding(false,true).GetString(bytes);}
        catch(DecoderFallbackException ex){throw new InvalidDataException("Recovery generation encoding invalid",ex);}
    }
    internal static async Task<string> ReadBoundedTextAsync(string path,int maxBytes)
    {
        RejectRedirect(path);
        await using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,81920,FileOptions.Asynchronous|FileOptions.SequentialScan);
        byte[] bytes=BoundedBuffer(input,maxBytes);
        await input.ReadExactlyAsync(bytes);
        if(input.ReadByte()!=-1)throw new IOException("Recovery generation length changed");
        RejectRedirect(path);
        return DecodeBounded(bytes);
    }
    internal static string ReadBoundedText(string path,int maxBytes)
    {
        RejectRedirect(path);
        using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        byte[] bytes=BoundedBuffer(input,maxBytes);
        input.ReadExactly(bytes);
        if(input.ReadByte()!=-1)throw new IOException("Recovery generation length changed");
        RejectRedirect(path);
        return DecodeBounded(bytes);
    }
    internal static string ContentDigest(string text)=>Convert.ToHexString(SHA256.HashData(new UTF8Encoding(false,true).GetBytes(text))).ToLowerInvariant();
    internal static async Task WriteAsync(string destination, string json,bool overwrite=true,bool retainVerifiedStageOnFailure=false,Func<string,Task>? beforePublish=null)
    {
        Validate(json);
        var path = Path.GetFullPath(destination);
        var parent = Path.GetDirectoryName(path) ?? throw new InvalidDataException("Backup path invalid.");
        RejectRedirect(path);
        Directory.CreateDirectory(parent);
        RejectRedirect(path);
        var partial = Path.Combine(parent,".mlv-backup-"+Guid.NewGuid().ToString("N")+".part");
        var bytes = new UTF8Encoding(false,true).GetBytes(json);
        bool created=false,verified=false;
        try
        {
            await using (var output = new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                created=true;
                await output.WriteAsync(bytes);
                await output.FlushAsync();
                output.Flush(flushToDisk:true);
            }
            RejectRedirect(partial);
            byte[] actual;
            await using (var input=File.OpenRead(partial)) actual=await SHA256.HashDataAsync(input);
            if (!CryptographicOperations.FixedTimeEquals(actual,SHA256.HashData(bytes)))
                throw new IOException("Backup readback verification failed.");
            verified=true;
            // Explicit recovery may have spent time staging a new generation.
            // Recheck the archived originals and exact inventory immediately
            // before promotion; failed preconditions retain verified staging.
            if(beforePublish is not null)
            {
                await beforePublish(partial);
                // The callback may perform lengthy disk verification. Do not
                // promote a stage changed during that additional interval.
                byte[] rechecked=await DigestFileAsync(partial);
                if(!CryptographicOperations.FixedTimeEquals(rechecked,SHA256.HashData(bytes)))
                    throw new IOException("Recovery staging changed before publication.");
            }
            RejectRedirect(partial);
            RejectRedirect(path);
            File.Move(partial,path,overwrite:overwrite);
        }
        // Internal recoverable generations retain the flushed, verified bytes
        // if promotion fails (sharing denial, collision, interruption). Ordinary
        // external exports still clean up their temporary files on failure.
        finally { if(created&&!(retainVerifiedStageOnFailure&&verified))try { RejectRedirect(partial);File.Delete(partial); } catch { } }
    }
}
