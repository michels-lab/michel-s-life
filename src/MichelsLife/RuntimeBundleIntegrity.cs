using System.IO.Compression;
using System.Security.Cryptography;

namespace MichelsLife;

// The embedded archive, not a ready marker or a JPEG count, owns runtime
// integrity. Only generated application files live here; profile, backups,
// preferences and account data are never moved, cleared or rewritten.
internal static class RuntimeBundleIntegrity
{
    private sealed record Member(ZipArchiveEntry Entry,string Relative);
    private static void RejectRedirect(string path)
    {
        if((File.Exists(path)||Directory.Exists(path))&&
           (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException("Redirect in generated runtime");
    }
    private static string Destination(string root,string relative)
    {
        string current=root;
        RejectRedirect(current);
        foreach(string component in relative.Split('/'))
        {
            current=Path.Combine(current,component);
            RejectRedirect(current);
        }
        return current;
    }
    private static List<Member> Inventory(ZipArchive archive,int expectedJpegCount)
    {
        var result=new List<Member>();
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in archive.Entries)
        {
            string name=entry.FullName.Replace('\\','/');
            bool directory=name.EndsWith("/",StringComparison.Ordinal);
            if(directory)name=name[..^1];
            string[] parts=name.Split('/');
            if(parts.Any(p=>string.IsNullOrWhiteSpace(p)||p=="."||p==".."||
                p.IndexOfAny(Path.GetInvalidFileNameChars())>=0||p.Contains(':')||
                p.EndsWith(".",StringComparison.Ordinal)||p.EndsWith(" ",StringComparison.Ordinal)))
                throw new InvalidDataException("Invalid bundled runtime path");
            if(!names.Add(name))throw new InvalidDataException("Duplicate bundled runtime path");
            if(!directory)result.Add(new(entry,name));
        }
        if(!result.Any(m=>m.Relative=="index.html")||
           result.Count(m=>m.Relative.StartsWith("sky/",StringComparison.OrdinalIgnoreCase)&&m.Relative.EndsWith(".jpg",StringComparison.OrdinalIgnoreCase))<expectedJpegCount)
            throw new InvalidDataException("Embedded application bundle incomplete");
        return result;
    }
    private static bool Matches(string root,List<Member> members)
    {
        try
        {
            RejectRedirect(root);
            foreach(var member in members)
            {
                string path=Destination(root,member.Relative);
                if(!File.Exists(path)||new FileInfo(path).Length!=member.Entry.Length)return false;
                using var expected=member.Entry.Open();
                using var actual=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
                if(!CryptographicOperations.FixedTimeEquals(SHA256.HashData(expected),SHA256.HashData(actual)))return false;
            }
            return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException){return false;}
    }
    internal static string Prepare(string appDataDir,string build,Func<Stream> openBundle,int expectedJpegCount=204)
    {
        if(!Version.TryParse(build,out _))throw new ArgumentException("Invalid build",nameof(build));
        string fingerprint;
        using(var source=openBundle())fingerprint=Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant();
        using var bundle=openBundle();
        using var archive=new ZipArchive(bundle,ZipArchiveMode.Read);
        var members=Inventory(archive,expectedJpegCount);
        string runtime=Path.Combine(appDataDir,"Runtime");
        RejectRedirect(runtime);
        string version=Path.Combine(runtime,build);
        RejectRedirect(version);
        Directory.CreateDirectory(version);
        string prefix="VerifiedApp-"+fingerprint;
        // Reuse a verified generation, not the legacy App folder. A damaged
        // generation is left intact for diagnosis, and cannot be served.
        foreach(string candidate in Directory.EnumerateDirectories(version,prefix+"*")
            .OrderByDescending(Directory.GetLastWriteTimeUtc).Take(8))
            if(Matches(candidate,members))return candidate;
        string token=Guid.NewGuid().ToString("N");
        string staging=Path.Combine(version,".runtime-stage-"+token);
        string final=Path.Combine(version,prefix+"-"+token);
        Directory.CreateDirectory(staging);
        foreach(var member in members)
        {
            string target=Destination(staging,member.Relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            member.Entry.ExtractToFile(target,overwrite:false);
        }
        if(!Matches(staging,members))throw new InvalidDataException("Extracted runtime differs from embedded bundle");
        // Same-volume atomic rename: incomplete extraction is never published.
        Directory.Move(staging,final);
        return final;
    }
}
