using System.Text;
using System.Text.Json;

namespace MichelsLife;

// Only the explicit device-local language override. No account/session,
// arbitrary LocalStorage keys, board or provider data are captured.
internal sealed class DeviceLanguagePreferenceStore
{
    private readonly string _root;
    internal static string DefaultRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MichelsLab","MichelsLife","DevicePreferences");
    internal record Preference(string InstallBase,string? Choice);
    internal DeviceLanguagePreferenceStore(string root)=>_root=Path.GetFullPath(root);
    internal static bool Valid(string? value)=>value is "en" or "es";
    private static void RejectLink(string path)=>VerifiedBackupFile.RejectRedirect(path);
    private string PathFor(string name){RejectLink(_root);string path=Path.Combine(_root,name);RejectLink(path);return path;}
    private static string Pack(Preference value)
    {
        if(!Valid(value.InstallBase)||(value.Choice is not null&&!Valid(value.Choice)))
            throw new InvalidDataException("Invalid device language preference");
        return JsonSerializer.Serialize(new {state=new{kind="device-language-v1",installBase=value.InstallBase,choice=value.Choice}});
    }
    // Bound the bytes from the actual open handle, not a separate FileInfo
    // probe. Denial, directories and redirects are not missing preferences.
    private static byte[]? ReadBounded(string path,int maximum)
    {
        RejectLink(path);
        try
        {
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(stream.Length>maximum)throw new InvalidDataException("Invalid device language preference length");
            byte[] bytes=new byte[(int)stream.Length];
            stream.ReadExactly(bytes);
            if(stream.ReadByte()!=-1)throw new InvalidDataException("Device language length changed");
            return bytes;
        }
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
    }
    private static string Decode(byte[] bytes)
    {
        try{return new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF');}
        catch(DecoderFallbackException ex){throw new InvalidDataException("Invalid device language encoding",ex);}
    }
    private static Preference Parse(byte[] bytes)
    {
        if(bytes.Length>1024)throw new InvalidDataException("Invalid device language preference length");
        using var doc=JsonDocument.Parse(Decode(bytes));var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||root.EnumerateObject().Count()!=1)throw new InvalidDataException("Invalid device language preference envelope");
        var state=root.GetProperty("state");
        if(state.ValueKind!=JsonValueKind.Object||state.EnumerateObject().Count()!=3||
           !new HashSet<string>(new[]{"kind","installBase","choice"},StringComparer.Ordinal).SetEquals(state.EnumerateObject().Select(x=>x.Name))||
           state.GetProperty("kind").GetString()!="device-language-v1")throw new InvalidDataException("Invalid device language preference schema");
        var result=new Preference(state.GetProperty("installBase").GetString()??"",state.GetProperty("choice").GetString());
        _=Pack(result);return result;
    }
    internal Preference? Read()
    {
        byte[]? bytes=ReadBounded(PathFor("language.json"),1024);
        return bytes is null?null:Parse(bytes);
    }
    // A missing active file is not a first run if any independent language
    // generation, interrupted write or archived corruption remains. Never
    // let passive browser migration establish a new lineage over it.
    private bool HasRecoveryEvidence()
    {
        if(!VerifiedBackupFile.PresentDirectory(_root))return false;
        bool found=false;
        foreach(string path in Directory.EnumerateFileSystemEntries(_root))
        {
            string name=Path.GetFileName(path);
            if(name=="language.previous.json"||VerifiedBackupFile.IsStageName(name)||
                System.Text.RegularExpressions.Regex.IsMatch(name,
                    @"\A(?:\.language-repair-[a-f0-9]{32}\.part|language\.corrupt-(?:previous-)?[a-f0-9]{32}\.json)\z"))
            {
                // Malformed or redirected canonical evidence fails closed.
                if(VerifiedBackupFile.PresentFile(path))found=true;
            }
        }
        return found;
    }
    private static string RawDigest(byte[] bytes)=>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
    // Preserve malformed previous bytes before normal rotation can replace
    // them. The archive is create-only, flushed and checked byte-for-byte.
    // An oversized or inaccessible survivor blocks rotation, never deletion.
    private async Task<string?> PreserveMalformedPreviousAsync(string previous)
    {
        byte[]? bytes=ReadBounded(previous,64*1024);
        if(bytes is null)return null;
        string digest=RawDigest(bytes);
        try{_=Parse(bytes);return digest;}
        catch(Exception ex) when(ex is InvalidDataException or JsonException or InvalidOperationException or KeyNotFoundException){}
        string archive=PathFor("language.corrupt-previous-"+Guid.NewGuid().ToString("N")+".json");
        await using(var output=new FileStream(archive,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            await output.WriteAsync(bytes);await output.FlushAsync();output.Flush(true);
        }
        byte[]? preserved=ReadBounded(archive,64*1024),current=ReadBounded(previous,64*1024);
        if(preserved is null||current is null||!bytes.AsSpan().SequenceEqual(preserved)||!bytes.AsSpan().SequenceEqual(current))
            throw new IOException("Previous language evidence changed before rotation");
        return digest;
    }
    private async Task<Preference> WriteAsync(Preference next,Preference? prior,byte[]? observed)
    {
        string raw=Pack(next);
        if(next==prior)
        {
            await SeedPreviousAsync(next);
            return next;
        }
        if(prior is not null)
        {
            string active=PathFor("language.json"),previous=PathFor("language.previous.json");
            byte[] oldBytes=ReadBounded(active,1024)??throw new IOException("Device language disappeared before rotation");
            if(observed is null||!oldBytes.AsSpan().SequenceEqual(observed)||Parse(oldBytes)!=prior)
                throw new IOException("Device language changed before rotation");
            string? previousDigest=await PreserveMalformedPreviousAsync(previous);
            await VerifiedBackupFile.RotateAsync(active,previous,raw,Decode(oldBytes),previousDigest,RawDigest(oldBytes));
        }
        else await VerifiedBackupFile.WriteAsync(PathFor("language.json"),raw,overwrite:false,retainVerifiedStageOnFailure:true);
        if(Read()!=next)throw new IOException("Device language readback failed");
        await SeedPreviousAsync(next);
        return next;
    }
    private async Task SeedPreviousAsync(Preference expected)
    {
        string previous=PathFor("language.previous.json");
        // Attribute access errors fail closed; an existing independent
        // survivor (even malformed) is not replaced by background seeding.
        try{_=File.GetAttributes(previous);return;}
        catch(FileNotFoundException){}
        catch(DirectoryNotFoundException){}
        string active=PathFor("language.json");
        byte[] bytes=ReadBounded(active,1024)??throw new IOException("Device language disappeared before seed");
        if(Parse(bytes)!=expected)throw new IOException("Device language changed before seed");
        string raw=Decode(bytes);
        await VerifiedBackupFile.WriteAsync(previous,raw,overwrite:false,retainVerifiedStageOnFailure:true,
            beforePublish: _=>{
                byte[]? current=ReadBounded(active,1024);
                if(current is null||!bytes.AsSpan().SequenceEqual(current))
                    throw new IOException("Device language changed before redundancy publication");
                return Task.CompletedTask;
            });
        byte[]? verified=ReadBounded(previous,1024);
        if(verified is null||Parse(verified)!=expected||Decode(verified)!=raw)
            throw new IOException("Device language previous readback failed");
    }
    // Startup may heal missing redundancy only from the current verified
    // active record in the observed installer epoch. Never promote previous.
    internal async Task EnsureCurrentRedundancyAsync(string installBase)
    {
        if(!Valid(installBase))throw new InvalidDataException("Invalid installer language");
        var current=Read();
        if(current is not null&&current.InstallBase==installBase)await SeedPreviousAsync(current);
    }
    internal async Task<Preference?> ObserveInstallerAsync(string installBase)
    {
        if(!Valid(installBase))throw new InvalidDataException("Invalid installer language");
        byte[]? observed=ReadBounded(PathFor("language.json"),1024);
        var prior=observed is null?null:Parse(observed);
        if(prior is null||prior.InstallBase==installBase)return prior;
        // New installer choice supersedes an override made against another
        // base. Do not resurrect the old override if the base changes back.
        return await WriteAsync(new Preference(installBase,null),prior,observed);
    }
    internal async Task<Preference> RepairExplicitAsync(Preference next,byte[] before)
    {
        // Bind repair to the bytes that actually failed parsing. A later
        // valid file must not become an implicit new repair target.
        string active=PathFor("language.json");
        if(before.Length>64*1024)throw new InvalidDataException("Language preference repair size limit");
        bool malformed=false;
        try{_=Parse(before);}
        catch(Exception ex) when(ex is InvalidDataException or JsonException or InvalidOperationException or KeyNotFoundException){malformed=true;}
        if(!malformed)throw new InvalidDataException("Language preference repair requires malformed evidence");
        string archive=PathFor("language.corrupt-"+Guid.NewGuid().ToString("N")+".json");
        string stage=PathFor(".language-repair-"+Guid.NewGuid().ToString("N")+".part");
        string candidate=Pack(next);
        await VerifiedBackupFile.WriteAsync(stage,candidate,overwrite:false,retainVerifiedStageOnFailure:true);
        byte[]? current=ReadBounded(active,64*1024);
        if(current is null||!before.AsSpan().SequenceEqual(current))
            throw new IOException("Language preference changed before repair");
        if(RawDigest(ReadBounded(stage,1024)??throw new IOException("Language repair stage disappeared"))!=VerifiedBackupFile.ContentDigest(candidate))
            throw new IOException("Language repair stage changed before publication");
        VerifiedBackupFile.RejectRedirect(stage);
        VerifiedBackupFile.RejectRedirect(active);
        VerifiedBackupFile.RejectRedirect(archive);
        // Atomic publication archives the original malformed bytes, not a
        // reserialization. The independent previous generation stays intact.
        File.Replace(stage,active,archive,ignoreMetadataErrors:false);
        byte[]? preserved=ReadBounded(archive,64*1024);
        if(preserved is null||!before.AsSpan().SequenceEqual(preserved)||Read()!=next)
            throw new IOException("Language preference repair readback failed");
        await SeedPreviousAsync(next);
        return next;
    }
    internal async Task<Preference> SaveAsync(string installBase,string choice,bool legacy)
    {
        if(!Valid(installBase)||!Valid(choice))throw new InvalidDataException("Invalid language choice");
        byte[]? observed=ReadBounded(PathFor("language.json"),64*1024);
        Preference? prior;
        try{prior=observed is null?null:Parse(observed);}
        catch(Exception ex) when(!legacy&&(ex is InvalidDataException or JsonException or InvalidOperationException or KeyNotFoundException))
        {
            // Only an explicit new choice may repair these malformed bytes.
            // Never guess from an older installer epoch or discard its bytes.
            return await RepairExplicitAsync(new Preference(installBase,choice),observed!);
        }
        if(prior is not null&&prior.InstallBase!=installBase)throw new InvalidDataException("Installer language changed");
        // A null choice in an existing native record is an authoritative
        // installer reset, not permission to import an older browser choice.
        // Legacy migration is admissible only before the first native record.
        if(legacy&&prior is not null)return prior;
        if(legacy&&prior is null&&HasRecoveryEvidence())
            throw new InvalidDataException("Missing active language with recovery evidence; explicit choice required");
        return await WriteAsync(new Preference(installBase,choice),prior,observed);
    }
}
