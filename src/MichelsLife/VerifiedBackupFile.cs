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
    internal static IEnumerable<string> StageNames(string folder)
    {
        RejectRedirect(folder);
        if(!Directory.Exists(folder))yield break;
        foreach(string path in Directory.EnumerateFiles(folder,".mlv-*.part"))
        {
            string name=Path.GetFileName(path);
            if(IsStageName(name)&&!File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))yield return name;
        }
    }
    internal static async Task<string> StageRotationAsync(string destination,string json)
    {
        Validate(json);
        string path=Path.GetFullPath(destination);
        RejectRedirect(path);
        string parent=Path.GetDirectoryName(path)??throw new InvalidDataException("Backup path invalid.");
        string staged=Path.Combine(parent,".mlv-rotate-"+Guid.NewGuid().ToString("N")+".part");
        await WriteAsync(staged,json,overwrite:false);
        return staged;
    }
    internal static async Task RotateAsync(string destination,string previous,string json,string expectedCurrent)
    {
        Validate(json);Validate(expectedCurrent);
        string path=Path.GetFullPath(destination),prior=Path.GetFullPath(previous);
        string parent=Path.GetDirectoryName(path)??throw new InvalidDataException("Backup path invalid.");
        if(!string.Equals(parent,Path.GetDirectoryName(prior),StringComparison.OrdinalIgnoreCase)||
           string.Equals(path,prior,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Recovery rotation requires distinct files in one directory.");
        RejectRedirect(path);RejectRedirect(prior);
        string? staged=null;
        byte[] expected=SHA256.HashData(new UTF8Encoding(false,true).GetBytes(expectedCurrent));
        byte[] next=SHA256.HashData(new UTF8Encoding(false,true).GetBytes(json));
        try
        {
            // WriteAsync flushes to disk and verifies staging before touching
            // either active generation. A changed current file is not rotated.
            staged=await StageRotationAsync(path,json);
            RejectRedirect(path);RejectRedirect(prior);
            if(!CryptographicOperations.FixedTimeEquals(await DigestFileAsync(path),expected))
                throw new IOException("Recovery changed before rotation.");
            // Single filesystem replace: current is backed up to previous
            // as the already verified staged file becomes current.
            File.Replace(staged,path,prior,ignoreMetadataErrors:false);
            if(!CryptographicOperations.FixedTimeEquals(await DigestFileAsync(path),next)||
               !CryptographicOperations.FixedTimeEquals(await DigestFileAsync(prior),expected))
                throw new IOException("Recovery rotation readback failed.");
        }
        finally{try{if(staged is not null)File.Delete(staged);}catch{}}
    }
    private static async Task<byte[]> DigestFileAsync(string path)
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
            if((File.Exists(current)||Directory.Exists(current))&&File.GetAttributes(current).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("Backup path redirected.");
        }
    }
    internal static string ContentDigest(string text)=>Convert.ToHexString(SHA256.HashData(new UTF8Encoding(false,true).GetBytes(text))).ToLowerInvariant();
    internal static async Task WriteAsync(string destination, string json,bool overwrite=true)
    {
        Validate(json);
        var path = Path.GetFullPath(destination);
        var parent = Path.GetDirectoryName(path) ?? throw new InvalidDataException("Backup path invalid.");
        RejectRedirect(path);
        Directory.CreateDirectory(parent);
        RejectRedirect(path);
        var partial = Path.Combine(parent,".mlv-backup-"+Guid.NewGuid().ToString("N")+".part");
        var bytes = new UTF8Encoding(false,true).GetBytes(json);
        try
        {
            await using (var output = new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                await output.WriteAsync(bytes);
                await output.FlushAsync();
                output.Flush(flushToDisk:true);
            }
            byte[] actual;
            await using (var input=File.OpenRead(partial)) actual=await SHA256.HashDataAsync(input);
            if (!CryptographicOperations.FixedTimeEquals(actual,SHA256.HashData(bytes)))
                throw new IOException("Backup readback verification failed.");
            RejectRedirect(path);
            File.Move(partial,path,overwrite:overwrite);
        }
        finally { try { File.Delete(partial); } catch { } }
    }
}
