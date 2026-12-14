using System.Security.Cryptography;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace MichelsLife;

// Native, user-local recovery copies outside browser profile/cache. Does not
// own the live board or import it. Callers must bind the current account first.
internal sealed class WindowsRecoveryStore
{
    private readonly string _root;
    internal const int MaxBytes=25*1024*1024;
    internal WindowsRecoveryStore(string root)=>_root=Path.GetFullPath(root);
    internal static string DefaultRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MichelsLab","MichelsLife","Recovery");
    internal static string Scope(string owner)
    {
        if(owner=="guest")return "guest";
        if(!Guid.TryParseExact(owner,"D",out var id))throw new InvalidDataException("Invalid recovery scope");
        return "account-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id.ToString("D")))).ToLowerInvariant();
    }
    private static void RejectReparsePoint(string path)=>VerifiedBackupFile.RejectRedirect(path);
    internal string Folder(string owner)
    {
        RejectReparsePoint(_root);
        string dir=Path.Combine(_root,Scope(owner));
        RejectReparsePoint(dir);
        return dir;
    }
    internal sealed record RecoveryCopy(string? Archive,bool Previous,DateTime Saved,string? Sha256=null,string? Interrupted=null);
    private static bool ArchiveIdWithPrefix(string id,string prefix)=>id.Length==prefix.Length+47&&
        id.StartsWith(prefix,StringComparison.Ordinal)&&id.Substring(prefix.Length,14).All(c=>c>='0'&&c<='9')&&
        id[prefix.Length+14]=='-'&&Guid.TryParseExact(id[(prefix.Length+15)..],"N",out _);
    internal static bool IsOutgoingArchive(string? id)=>id is not null&&(ArchiveIdWithPrefix(id,"outgoing-")||ArchiveIdWithPrefix(id,".outgoing-"));
    private static bool IsArchiveId(string id)=>ArchiveIdWithPrefix(id,"preserved-")||IsOutgoingArchive(id);
    // An outgoing snapshot is a safety copy, not consent to replace the
    // established board. It can establish lineage only if no earlier
    // active, interrupted or reviewed archive generation exists.
    private IEnumerable<RecoveryCopy> ResumeEvidence(string owner)
    {
        var copies=ListCopies(owner);
        return copies.Any(x=>!IsOutgoingArchive(x.Archive))?
            copies.Where(x=>!IsOutgoingArchive(x.Archive)):copies;
    }
    internal sealed record CopyCatalog(IReadOnlyList<RecoveryCopy> Copies,int Unavailable);
    private static bool CatalogFailure(Exception ex)=>ex is InvalidDataException or JsonException or IOException or
        UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException or FormatException;
    // A strict inventory is used for lineage and write decisions; it must
    // never turn an inaccessible generation into proof that no lineage exists.
    // Only the read-only picker and create-only outgoing preservation isolate
    // failures, and the picker reports every unavailable known entry.
    internal IReadOnlyList<RecoveryCopy> ListCopies(string owner)=>EnumerateCopies(owner,null);
    private IReadOnlyList<RecoveryCopy> EnumerateCopies(string owner,Action? unavailable)
    {
        string dir=Folder(owner);
        var result=new List<RecoveryCopy>();
        void AddEntry(string folder,string? archive,bool previous,string? interrupted=null)
        {
            try
            {
                string file=Path.Combine(folder,interrupted??(previous?"previous.checkpoint":"latest.checkpoint"));
                RejectReparsePoint(file);
                FileAttributes attr;
                try{attr=File.GetAttributes(file);}
                catch(FileNotFoundException){return;}
                catch(DirectoryNotFoundException){return;}
                if(attr.HasFlag(FileAttributes.Directory))throw new IOException("Recovery generation is not a file");
                result.Add(new RecoveryCopy(archive,previous,File.GetLastWriteTimeUtc(file),Interrupted:interrupted));
            }
            catch(Exception ex) when(unavailable is not null&&CatalogFailure(ex)){unavailable();}
        }
        void Add(string folder,string? archive)
        {
            AddEntry(folder,archive,false);AddEntry(folder,archive,true);
            try
            {
                RejectReparsePoint(folder);
                foreach(string file in Directory.EnumerateFileSystemEntries(folder,".mlv-*.part"))
                {
                    string name=Path.GetFileName(file);
                    if(VerifiedBackupFile.IsStageName(name))AddEntry(folder,archive,false,name);
                }
            }
            catch(DirectoryNotFoundException){}
            catch(Exception ex) when(unavailable is not null&&CatalogFailure(ex)){unavailable();}
        }
        Add(dir,null);
        try
        {
            foreach(string folder in Directory.EnumerateFileSystemEntries(dir).Where(d=>IsArchiveId(Path.GetFileName(d)))
                .OrderByDescending(d=>Path.GetFileName(d),StringComparer.Ordinal))
            {
                try
                {
                    RejectReparsePoint(folder);
                    if(!File.GetAttributes(folder).HasFlag(FileAttributes.Directory))
                        throw new IOException("Recovery archive is not a directory");
                    Add(folder,Path.GetFileName(folder));
                }
                catch(Exception ex) when(unavailable is not null&&CatalogFailure(ex)){unavailable();}
            }
        }
        catch(DirectoryNotFoundException){}
        catch(Exception ex) when(unavailable is not null&&CatalogFailure(ex)){unavailable();}
        return result;
    }
    internal async Task<CopyCatalog> InspectCopiesAsync(string owner)
    {
        var valid=new List<RecoveryCopy>();int unavailable=0;
        foreach(var copy in EnumerateCopies(owner,()=>unavailable++))
        {
            try
            {
                var read=await ReadAsync(owner,copy.Previous,copy.Archive,copy.Interrupted);
                if(read.Saved==copy.Saved)valid.Add(copy with {Sha256=read.Sha256});
                else unavailable++;
            }
            catch(Exception ex) when(CatalogFailure(ex)){unavailable++;}
        }
        return new CopyCatalog(valid,unavailable);
    }
    internal async Task<IReadOnlyList<RecoveryCopy>> ListVerifiedCopiesAsync(string owner)=>(await InspectCopiesAsync(owner)).Copies;
    internal async Task<(string Json,DateTime Saved,string Sha256)> ReadCopyAsync(string owner,RecoveryCopy copy)
    {
        var candidate=await ReadAsync(owner,copy.Previous,copy.Archive,copy.Interrupted);
        if(candidate.Saved!=copy.Saved||candidate.Sha256!=copy.Sha256)
            throw new IOException("Recovery copy changed; select again.");
        return candidate;
    }
    internal bool Exists(string owner)
    {
        string latest=GenerationPath(owner,false),previous=GenerationPath(owner,true);
        return VerifiedBackupFile.PresentFile(latest)||VerifiedBackupFile.PresentFile(previous);
    }
    private static bool HasGenerationFiles(string folder)=>VerifiedBackupFile.PresentFile(Path.Combine(folder,"latest.checkpoint"))||
        VerifiedBackupFile.PresentFile(Path.Combine(folder,"previous.checkpoint"))||VerifiedBackupFile.StageNames(folder).Any();
    private static IEnumerable<string> ArchiveEntries(string folder)
    {
        if(!VerifiedBackupFile.PresentDirectory(folder))yield break;
        foreach(string archive in Directory.EnumerateFileSystemEntries(folder).OrderByDescending(x=>x,StringComparer.Ordinal))
            if(IsArchiveId(Path.GetFileName(archive)))yield return archive;
    }
    // Even a malformed entry in the exact archive namespace is evidence of
    // prior lineage. It cannot be selected as a valid copy or used as proof
    // of absence; ordinary capture must stop until explicit review.
    private static bool HasArchiveEvidence(string folder)=>ArchiveEntries(folder).Any();
    private static IEnumerable<string> ArchiveFolders(string folder)
    {
        foreach(string archive in ArchiveEntries(folder))
            if(VerifiedBackupFile.PresentDirectory(archive))yield return archive;
    }
    private static bool HasRecoverableFiles(string folder)=>HasGenerationFiles(folder)||HasArchiveEvidence(folder);

    // A synchronous browser account swap can happen between periodic native
    // captures. Preserve the outgoing, identity-verified live board without
    // rotating existing active generations, even during a recovery hold.
    // No account vaults, auth tokens or provider metadata enter this store.
    internal async Task PreserveOutgoingAsync(string owner,string json)
    {
        Validate(json);string scope=Scope(owner),dir=Folder(owner);
        string packed=Pack(scope,json);
        if(Encoding.UTF8.GetByteCount(packed)>MaxBytes*4)throw new InvalidDataException("Recovery envelope size limit");
        // Reuse an independently verified identical generation. Corrupt bytes
        // are retained; a read failure is not proof the outgoing state exists.
        foreach(var copy in EnumerateCopies(owner,()=>{}))
        {
            try
            {
                if((await ReadAsync(owner,copy.Previous,copy.Archive,copy.Interrupted)).Json==json)return;
            }
            catch(Exception ex) when(CatalogFailure(ex)){}
        }
        string suffix=DateTime.UtcNow.ToString("yyyyMMddHHmmss")+"-"+Guid.NewGuid().ToString("N");
        // One unique archive, one atomic file writer. Interrupted .part
        // files can be discovered in this folder without guessing consent.
        string archive=Path.Combine(dir,"outgoing-"+suffix);
        string candidate=Path.Combine(archive,"latest.checkpoint");
        await VerifiedBackupFile.WriteAsync(candidate,packed,overwrite:false,retainVerifiedStageOnFailure:true);
        if((await ReadAsync(owner,false,Path.GetFileName(archive))).Json!=json)
            throw new IOException("Outgoing recovery archive verification failed.");
    }
    // Revalidate the narrow WebView projection in native code. A malformed
    // vault must not prevent independent valid copies from being preserved.
    internal async Task<bool> ArchiveInactiveVaultsAsync(string wire)
    {
        if(wire.Length>MaxBytes*2)return false;
        using var doc=JsonDocument.Parse(wire);var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||root.EnumerateObject().Count()!=2||
           !root.TryGetProperty("entries",out var entries)||entries.ValueKind!=JsonValueKind.Array||entries.GetArrayLength()>64||
           !root.TryGetProperty("rejected",out var rejected)||!rejected.TryGetInt32(out int invalid)||invalid<0)return false;
        bool complete=invalid==0;
        var seen=new HashSet<string>(StringComparer.Ordinal);
        const string prefix="michelsLife.supabase.localAccount.v30218.",guest="michelsLife.supabase.localGuest.v30218";
        foreach(var entry in entries.EnumerateArray())
        {
            try
            {
                if(entry.ValueKind!=JsonValueKind.Object||entry.EnumerateObject().Count()!=3||
                   !entry.TryGetProperty("vaultKey",out var key)||!entry.TryGetProperty("ownerId",out var identity)||!entry.TryGetProperty("backupJson",out var backup))
                    throw new InvalidDataException("Invalid vault projection");
                string owner=identity.GetString()??throw new InvalidDataException("Missing vault identity");
                if(owner.Length>0&&(!Guid.TryParseExact(owner,"D",out var id)||id.ToString("D")!=owner))throw new InvalidDataException("Invalid vault identity");
                if(key.GetString()!=(owner.Length==0?guest:prefix+owner))throw new InvalidDataException("Vault scope mismatch");
                string scope=owner.Length==0?"guest":owner;
                if(!seen.Add(scope))throw new InvalidDataException("Duplicate vault identity");
                string json=backup.GetString()??throw new InvalidDataException("Missing vault payload");
                Validate(json);
                await PreserveOutgoingAsync(scope,json);
            }
            catch(Exception ex) when(ex is InvalidDataException or JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException or FormatException)
            {complete=false;}
        }
        return complete;
    }
    internal bool Any()
    {
        RejectReparsePoint(_root);
        return VerifiedBackupFile.PresentDirectory(_root)&&Directory.EnumerateDirectories(_root)
            .Where(d=>!File.GetAttributes(d).HasFlag(FileAttributes.ReparsePoint))
            .Any(HasRecoverableFiles);
    }
    // Recovery review is independent of WebView2 and survives app restarts.
    // Do not rotate a recovered account's only old copies into a new board.
    private static string ReviewPath(string folder)=>Path.Combine(folder,"review.pending");
    internal bool ReviewPending(string owner)
    {
        string marker=ReviewPath(Folder(owner));
        RejectReparsePoint(marker);
        return VerifiedBackupFile.PresentFile(marker);
    }
    private static void MarkReview(string dir)
    {
        var marker=ReviewPath(dir);
        RejectReparsePoint(marker);
        if(VerifiedBackupFile.PresentFile(marker))return;
        using var stream=new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        stream.Flush(flushToDisk:true);
    }
    internal void RequireReview(string owner)
    {
        string dir=Folder(owner);
        if(HasRecoverableFiles(dir))MarkReview(dir);
    }
    internal async Task ExportCopyAsync(string owner,RecoveryCopy copy,string destination)
    {
        var candidate=await ReadCopyAsync(owner,copy);
        string target=Path.GetFullPath(destination);
        string prefix=Path.TrimEndingDirectorySeparator(_root)+Path.DirectorySeparatorChar;
        if(target.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)||string.Equals(target,_root,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Export must be outside native recovery storage.");
        await VerifiedBackupFile.WriteAsync(target,candidate.Json,overwrite:false);
    }
    internal void FreezeExisting()
    {
        RejectReparsePoint(_root);
        if(!VerifiedBackupFile.PresentDirectory(_root))return;
        foreach(var dir in Directory.EnumerateDirectories(_root))
        {
            if(File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint))continue;
            string scope=Path.GetFileName(dir);
            if(scope!="guest"&&(!scope.StartsWith("account-",StringComparison.Ordinal)||
                scope.Length!=72||scope.Skip(8).Any(c=>!Uri.IsHexDigit(c))))continue;
            if(!HasRecoverableFiles(dir))continue;
            MarkReview(dir);
        }
    }
    // Called only after the owner explicitly confirms the current board.
    // Preserve exact bytes before releasing the hold, even for a damaged
    // old generation; a failed copy or check leaves the hold active.
    internal async Task<string?> PreserveAndResumeAsync(string owner,string replacement,Func<Task<bool>>? stillConfirmed=null)
    {
        Validate(replacement);
        string scope=Scope(owner);
        string packed=Pack(scope,replacement);
        if(Encoding.UTF8.GetByteCount(packed)>MaxBytes*4)throw new InvalidDataException("Recovery envelope size limit");
        string dir=Folder(owner),marker=ReviewPath(dir);
        RejectReparsePoint(marker);
        if(!VerifiedBackupFile.PresentFile(marker))return null;
        string suffix=DateTime.UtcNow.ToString("yyyyMMddHHmmss")+"-"+Guid.NewGuid().ToString("N");
        string archive=Path.Combine(dir,"preserved-"+suffix);
        string staging=Path.Combine(dir,".preserving-"+suffix);
        Directory.CreateDirectory(staging);
        string? validPrior=null;
        int preserved=0;
        // The reviewed disk revision is separate from the confirmed live
        // browser snapshot. An external change during confirmation must
        // never be treated as already covered by our earlier archive.
        var originalHashes=new Dictionary<string,string>(StringComparer.Ordinal);
        IEnumerable<string> CurrentNames()
        {
            foreach(string name in new[]{"latest.checkpoint","previous.checkpoint"}.Concat(
                Directory.EnumerateFileSystemEntries(dir,".mlv-*.part").Select(Path.GetFileName).OfType<string>()
                    .Where(VerifiedBackupFile.IsStageName).OrderBy(x=>x,StringComparer.Ordinal)))
            {
                string file=Path.Combine(dir,name);RejectReparsePoint(file);
                FileAttributes attr;
                try{attr=File.GetAttributes(file);}
                catch(FileNotFoundException){continue;}
                catch(DirectoryNotFoundException){continue;}
                if(attr.HasFlag(FileAttributes.Directory))throw new IOException("Reviewed recovery generation is not a file");
                yield return name;
            }
        }
        foreach(string name in CurrentNames())
        {
            string source=Path.Combine(dir,name);
            RejectReparsePoint(source);
            string destination=Path.Combine(staging,name);
            DateTime originalSaved=File.GetLastWriteTimeUtc(source);
            await using var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read);
            await using(var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                await input.CopyToAsync(output);
                await output.FlushAsync();
                output.Flush(flushToDisk:true);
            }
            input.Position=0;
            byte[] expected=await SHA256.HashDataAsync(input);
            byte[] actual;
            await using(var check=File.OpenRead(destination))actual=await SHA256.HashDataAsync(check);
            if(!CryptographicOperations.FixedTimeEquals(expected,actual))
                throw new IOException("Preserved recovery copy failed verification.");
            File.SetLastWriteTimeUtc(destination,originalSaved);
            originalHashes.Add(name,Convert.ToHexString(expected).ToLowerInvariant());
            preserved++;
            // A corrupt generation is archived verbatim, not reintroduced as
            // an active generation. IO failures still abort the operation.
            if(validPrior is null&&new FileInfo(destination).Length<=MaxBytes*4)
            {
                try
                {
                    string candidate=await VerifiedBackupFile.ReadBoundedTextAsync(destination,MaxBytes*4);
                    Unpack(scope,candidate);validPrior=candidate;
                }
                catch(Exception ex) when(ex is InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException){}
            }
        }
        if(preserved==0)
        {
            // An outgoing account may have an immutable archive but no active
            // generation yet. Do not invent an empty archive or discard it.
            archive=ArchiveFolders(dir).FirstOrDefault(HasGenerationFiles)??
                throw new InvalidDataException("No existing recovery generations to preserve.");
            var copies=await ListVerifiedCopiesAsync(owner);
            var priorCopy=copies.FirstOrDefault(x=>x.Archive is not null);
            if(priorCopy is not null)validPrior=Pack(scope,(await ReadCopyAsync(owner,priorCopy)).Json);
            Directory.Delete(staging); // newly created, empty staging only
        }
        else
        {
            // Publish only after checking all existing bytes.
            Directory.Move(staging,archive);
        }
        var expectedHashes=new Dictionary<string,string>(originalHashes,StringComparer.Ordinal);
        async Task VerifyDiskRevisionAsync(string? ownStage)
        {
            if(!ReviewPending(owner))throw new IOException("Recovery review changed during activation");
            string? stageName=ownStage is null?null:Path.GetFileName(ownStage);
            var names=CurrentNames().Where(n=>n!=stageName).ToHashSet(StringComparer.Ordinal);
            if(!names.SetEquals(expectedHashes.Keys))throw new IOException("Reviewed recovery inventory changed");
            foreach(var item in expectedHashes)
            {
                string digest=Convert.ToHexString(await VerifiedBackupFile.DigestFileAsync(Path.Combine(dir,item.Key))).ToLowerInvariant();
                if(digest!=item.Value)throw new IOException("Reviewed recovery bytes changed");
            }
            foreach(var item in originalHashes)
            {
                string digest=Convert.ToHexString(await VerifiedBackupFile.DigestFileAsync(Path.Combine(archive,item.Key))).ToLowerInvariant();
                if(digest!=item.Value)throw new IOException("Preserved recovery archive changed");
            }
        }
        // Preservation can yield for a long time. Only activate the exact
        // confirmed live snapshot if its identity still holds after archival.
        // A refused attempt retains the published archive and old active bytes.
        if(stillConfirmed is not null&&!await stillConfirmed())return null;
        // Keep review through both verified writes. Existing archives remain
        // immutable and available even if activation is interrupted.
        string latest=GenerationPath(owner,false),previous=GenerationPath(owner,true);
        string previousValue=validPrior??packed;
        await VerifiedBackupFile.WriteAsync(previous,previousValue,overwrite:expectedHashes.ContainsKey("previous.checkpoint"),
            retainVerifiedStageOnFailure:true,beforePublish:stage=>VerifyDiskRevisionAsync(stage));
        expectedHashes["previous.checkpoint"]=VerifiedBackupFile.ContentDigest(previousValue);
        // Do not activate a stale latest generation when the live snapshot
        // changed during the previous generation's verified write.
        if(stillConfirmed is not null&&!await stillConfirmed())return null;
        await VerifiedBackupFile.WriteAsync(latest,packed,overwrite:expectedHashes.ContainsKey("latest.checkpoint"),
            retainVerifiedStageOnFailure:true,beforePublish:stage=>VerifyDiskRevisionAsync(stage));
        expectedHashes["latest.checkpoint"]=VerifiedBackupFile.ContentDigest(packed);
        if(Unpack(scope,await VerifiedBackupFile.ReadBoundedTextAsync(previous,MaxBytes*4))!=Unpack(scope,validPrior??packed)||
           Unpack(scope,await VerifiedBackupFile.ReadBoundedTextAsync(latest,MaxBytes*4))!=replacement)
            throw new IOException("Confirmed recovery generation readback failed.");
        if(await VerifiedBackupFile.HasUnreviewedStagesAsync(dir))
            throw new IOException("A new interrupted write requires review.");
        // If the account, document or any approved bytes changed during disk
        // activation, retain review. The prior generations are already in the
        // immutable archive; never grant a stale confirmation permission to
        // resume ordinary automatic writes.
        if(stillConfirmed is not null&&!await stillConfirmed())return null;
        await VerifyDiskRevisionAsync(null);
        RejectReparsePoint(marker);
        File.Delete(marker);
        return archive;
    }
    // Fixed categories only, never personal values, dynamic field names or
    // account identifiers. Preserve the original byte comparison as authority.
    internal static string DescribeSnapshotChange(string before,string after)
    {
        try
        {
            using var a=JsonDocument.Parse(before);using var b=JsonDocument.Parse(after);
            var old=a.RootElement;var next=b.RootElement;
            string Raw(JsonElement e,string key)=>e.TryGetProperty(key,out var value)?value.GetRawText():"";
            var x=old.GetProperty("state");var y=next.GetProperty("state");
            if(Raw(x,"createdAt")!=Raw(y,"createdAt"))return "lineage";
            foreach(string key in new[]{"missions","goals","history","xp","coins","owned","equipped","achievements","projects","chapters","contracts","premiumContracts","v30162StoryChapters","v30162FocusSessions"})
                if(Raw(x,key)!=Raw(y,key))return "progress";
            if(Raw(x,"settings")!=Raw(y,"settings"))
            {
                var xs=x.GetProperty("settings");var ys=y.GetProperty("settings");
                if(Raw(xs,"v30190Google")!=Raw(ys,"v30190Google"))return "google-settings";
                return "board-settings";
            }
            if(x.GetRawText()!=y.GetRawText())return "other-board";
            if(Raw(old,"localStorage")!=Raw(next,"localStorage"))return "shared-storage";
            return "serialization";
        }catch{return "invalid-snapshot";}
    }
    // Exact frontend share-policy keys, enforced by source contract test.
    internal static readonly HashSet<string> Shared=new(StringComparer.Ordinal)
    {
        "vida_rpg_personal_progress_v2","michelsLife.backgroundSet.v3049","michelsLifeTheme.v3000","michelsLifeTheme.v341","michelsLife.theme.v342","michelsLife.theme.v343","michelsLifeThemePreset.v341","michelsLife.themePreset.v342","michelsLife.themePreset.v343","michelsLife.colorTheme.v30184","michelsLife.typography.v303","michelsLife.glassAtmosphere.v3042","michelsLife.panelTransparency.v3060","michelsLife.premiumColor.v3044","michelsLife.textColor.v3042","michelsLife.mutedTextColor.v3042","michelsLife.dayText.v3072","michelsLife.dayText.v3073","michelsLife.dayChipText.v3062","michelsLife.dayChipText.v3064","michelsLifePalette.v264","michelsLife.journal.v30184","michelsLifeBackgroundSetsV3088","michelsLife.language.v1"
    };
    private static bool Sensitive(string name)
    {
        var n=new string(name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        return n is "auth" or "oauth" or "authorization" or "bearer" or "credentials" or "credential" or "secret" or "sessiontoken" or "password" or "passwd" or "apikey" or "privatekey" or "accesstoken" or "refreshtoken" or "idtoken" or "clientsecret" or "authtoken"
            || new[]{"accesstoken","refreshtoken","idtoken","clientsecret","privatekey","authtoken","password","apikey","sessiontoken","authorization"}.Any(x=>n.EndsWith(x,StringComparison.Ordinal));
    }
    private static void Scan(JsonElement node,int depth=0)
    {
        if(depth>40)throw new InvalidDataException("Recovery nesting limit");
        if(node.ValueKind==JsonValueKind.Object)
        {
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var p in node.EnumerateObject())
            {
                if(!seen.Add(p.Name)||Sensitive(p.Name))throw new InvalidDataException("Unsafe recovery field");
                Scan(p.Value,depth+1);
            }
        }
        else if(node.ValueKind==JsonValueKind.Array)foreach(var v in node.EnumerateArray())Scan(v,depth+1);
        else if(node.ValueKind==JsonValueKind.Number&&(!node.TryGetDouble(out var n)||!double.IsFinite(n)))
            throw new InvalidDataException("Invalid recovery number");
    }
    // JSON objects are unordered. WebView2 may re-encode object members and
    // numbers independently of a string value in the same JS result.
    // Compare exactly without floating-point rounding or accepting duplicate keys.
    private static (bool Negative,string Digits,BigInteger Power) NumberIdentity(JsonElement number)
    {
        string raw=number.GetRawText();
        if(raw.Length>128)throw new InvalidDataException("Recovery number representation too long");
        bool negative=raw.StartsWith('-');
        if(negative)raw=raw[1..];
        int e=raw.IndexOfAny(new[]{'e','E'});
        BigInteger power=e<0?BigInteger.Zero:BigInteger.Parse(raw[(e+1)..],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture);
        if(e>=0)raw=raw[..e];
        int dot=raw.IndexOf('.');
        if(dot>=0){power-=raw.Length-dot-1;raw=raw.Remove(dot,1);}
        raw=raw.TrimStart('0');
        if(raw.Length==0)return (false,"0",BigInteger.Zero);
        int length=raw.Length;
        raw=raw.TrimEnd('0');
        return (negative,raw,power+length-raw.Length);
    }
    private static bool Equivalent(JsonElement a,JsonElement b)
    {
        if(a.ValueKind!=b.ValueKind)return false;
        switch(a.ValueKind)
        {
            case JsonValueKind.Object:
                var fields=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
                foreach(var p in b.EnumerateObject())if(!fields.TryAdd(p.Name,p.Value))return false;
                foreach(var p in a.EnumerateObject())
                {
                    if(!fields.Remove(p.Name,out var other)||!Equivalent(p.Value,other))return false;
                }
                return fields.Count==0;
            case JsonValueKind.Array:
                if(a.GetArrayLength()!=b.GetArrayLength())return false;
                for(int i=0;i<a.GetArrayLength();i++)if(!Equivalent(a[i],b[i]))return false;
                return true;
            case JsonValueKind.Number:return NumberIdentity(a)==NumberIdentity(b);
            case JsonValueKind.String:return string.Equals(a.GetString(),b.GetString(),StringComparison.Ordinal);
            case JsonValueKind.True:case JsonValueKind.False:case JsonValueKind.Null:return true;
            default:return false;
        }
    }
    internal static void Validate(string json)
    {
        if(Encoding.UTF8.GetByteCount(json)>MaxBytes)throw new InvalidDataException("Recovery size limit");
        using var doc=JsonDocument.Parse(json);var root=doc.RootElement;
        Scan(root);
        if(root.ValueKind!=JsonValueKind.Object||root.EnumerateObject().Any(p=>p.Name is not ("app" or "type" or "cloudPayloadVersion" or "state" or "localStorage"))||
            root.GetProperty("app").GetString()!="Michel's Life"||root.GetProperty("type").GetString()!="portable"||root.GetProperty("cloudPayloadVersion").GetInt32()!=2)
            throw new InvalidDataException("Invalid recovery envelope");
        var board=root.GetProperty("state");
        if(board.ValueKind!=JsonValueKind.Object||!board.TryGetProperty("missions",out var missions)||missions.ValueKind!=JsonValueKind.Array)
            throw new InvalidDataException("Missing recovery board");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var mission in missions.EnumerateArray())
        {
            if(mission.ValueKind!=JsonValueKind.Object||!mission.TryGetProperty("id",out var id)||
                id.ValueKind is not (JsonValueKind.String or JsonValueKind.Number)||
                string.IsNullOrWhiteSpace(id.ToString())||!ids.Add(id.ToString()))
                throw new InvalidDataException("Invalid recovery mission identity");
        }
        if(board.TryGetProperty("xp",out var xp)&&(!xp.TryGetDouble(out var n)||!double.IsFinite(n)||n<0||n>9007199254740991))
            throw new InvalidDataException("Invalid recovery XP");
        var local=root.GetProperty("localStorage");
        if(local.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Invalid recovery storage");
        foreach(var p in local.EnumerateObject())
        {
            if(!Shared.Contains(p.Name)||p.Value.ValueKind!=JsonValueKind.String)throw new InvalidDataException("Nonshareable recovery storage");
            var raw=p.Value.GetString()!;
            if(p.Name=="vida_rpg_personal_progress_v2")
            {
                using var embedded=JsonDocument.Parse(raw);
                Scan(embedded.RootElement);
                if(!Equivalent(board,embedded.RootElement))
                    throw new InvalidDataException("Conflicting recovery boards");
            }
            else if(raw.TrimStart().StartsWith('{')||raw.TrimStart().StartsWith('['))
            {
                using var embedded=JsonDocument.Parse(raw);Scan(embedded.RootElement);
            }
        }
        if(!local.TryGetProperty("vida_rpg_personal_progress_v2",out _))throw new InvalidDataException("Missing stored board");
    }
    private static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    internal static string Pack(string scope,string json)
    {
        using var doc=JsonDocument.Parse(json);
        return JsonSerializer.Serialize(new {recoveryScope=scope,payloadSha256=Hash(json),payload=json,
            state=doc.RootElement.GetProperty("state")});
    }
    private static string Unpack(string scope,string packed)
    {
        if(Encoding.UTF8.GetByteCount(packed)>MaxBytes*4)throw new InvalidDataException("Recovery envelope size limit");
        using var doc=JsonDocument.Parse(packed);var r=doc.RootElement;
        if(r.ValueKind!=JsonValueKind.Object||r.EnumerateObject().Count()!=4||
            r.EnumerateObject().Select(x=>x.Name).Distinct(StringComparer.Ordinal).Count()!=4||
            r.GetProperty("recoveryScope").GetString()!=scope)
            throw new InvalidDataException("Recovery scope mismatch");
        string payload=r.GetProperty("payload").GetString()??"";
        if(r.GetProperty("payloadSha256").GetString()!=Hash(payload))throw new InvalidDataException("Recovery digest mismatch");
        Validate(payload);
        using var original=JsonDocument.Parse(payload);
        Scan(r.GetProperty("state"));
        if(!Equivalent(r.GetProperty("state"),original.RootElement.GetProperty("state")))
            throw new InvalidDataException("Recovery envelope board mismatch");
        return payload;
    }
    private string GenerationPath(string owner,bool previous,string? archive=null,string? interrupted=null)
    {
        string folder=Folder(owner);
        if(archive is not null)
        {
            if(!IsArchiveId(archive))throw new InvalidDataException("Invalid recovery archive.");
            folder=Path.Combine(folder,archive);
            RejectReparsePoint(folder);
        }
        if(interrupted is not null&&(previous||!VerifiedBackupFile.IsStageName(interrupted)))
            throw new InvalidDataException("Invalid interrupted recovery identity");
        string file=Path.Combine(folder,interrupted??(previous?"previous.checkpoint":"latest.checkpoint"));
        RejectReparsePoint(file);
        return file;
    }
    internal async Task<(string Json,DateTime Saved,string Sha256)> ReadAsync(string owner,bool previous,string? archive=null,string? interrupted=null,bool strictInventory=false)
    {
        string file=GenerationPath(owner,previous,archive,interrupted);
        try
        {
            DateTime saved=File.GetLastWriteTimeUtc(file);
            var raw=await VerifiedBackupFile.ReadBoundedTextAsync(file,MaxBytes*4);
            if(saved!=File.GetLastWriteTimeUtc(file))throw new IOException("Recovery copy changed during read.");
            return (Unpack(Scope(owner),raw),saved,VerifiedBackupFile.ContentDigest(raw));
        }
        // Explicit reads of unavailable or other-account copies preserve the
        // existing invalid-selection contract. A lineage scan is different:
        // disappearance after enumeration is an I/O failure, not no lineage.
        catch(Exception ex) when(!strictInventory&&(ex is FileNotFoundException or DirectoryNotFoundException))
        {throw new InvalidDataException("Recovery copy unavailable",ex);}
    }
    // Empty boards still contain preferences. Seed only an account with no
    // prior recovery files; on subsequent updates prove that the same board
    // lineage retains every protected field in BOTH active generations.
    // Unknown/nested domain settings are protected rather than guessed.
    private static readonly HashSet<string> PreferenceSettings=new(StringComparer.Ordinal)
    {
        "characterName","hideCompleted","archiveOneOff","askCarryover","dynamicTime","manualStage","messageIntensity",
        "backgroundSet","themePreset","textColor","mutedTextColor","glassAtmosphere","premiumColor",
        "v133Theme","v264Palette","v2910Theme","v3000Theme","v3042TextColor","v3042MutedTextColor","v3042GlassAtmosphere",
        "v3044PremiumColor","v30176DashboardPanels","v254DashboardMode","v254MissionsMode","v133Mode",
        "onboardingRequired","onboardingCompletedAt","v30200FreshSanitized","v30200GenericProfile"
    };
    private static bool RetainsProtectedFields(JsonElement oldBoard,JsonElement nextBoard)
    {
        if(!oldBoard.TryGetProperty("createdAt",out var oldId)||oldId.ValueKind!=JsonValueKind.String||
           string.IsNullOrWhiteSpace(oldId.GetString())||!nextBoard.TryGetProperty("createdAt",out var nextId)||!Equivalent(oldId,nextId))return false;
        foreach(var property in oldBoard.EnumerateObject())
        {
            if(property.Name=="activeTab")continue;
            if(!nextBoard.TryGetProperty(property.Name,out var next))return false;
            if(property.Name=="settings")
            {
                if(property.Value.ValueKind!=JsonValueKind.Object||next.ValueKind!=JsonValueKind.Object)return false;
                foreach(var field in property.Value.EnumerateObject())
                    if(!PreferenceSettings.Contains(field.Name)&&(!next.TryGetProperty(field.Name,out var value)||!Equivalent(field.Value,value)))return false;
            }
            else if(!Equivalent(property.Value,next))return false;
        }
        return true;
    }
    private static bool RetainsPreferenceSnapshot(string prior,string json)
    {
        if(prior==json)return true;
        using var old=JsonDocument.Parse(prior);
        using var incoming=JsonDocument.Parse(json);
        if(!RetainsProtectedFields(old.RootElement.GetProperty("state"),incoming.RootElement.GetProperty("state")))return false;
        var storage=incoming.RootElement.GetProperty("localStorage");
        foreach(var field in old.RootElement.GetProperty("localStorage").EnumerateObject())
        {
            if(field.Name=="vida_rpg_personal_progress_v2")continue;
            if(!storage.TryGetProperty(field.Name,out var current))return false;
            if((field.Name is "michelsLife.journal.v30184" or "michelsLifeBackgroundSetsV3088")&&
               !Equivalent(field.Value,current))return false;
        }
        return true;
    }
    // Only explicit review may resume a restored preference-only board.
    // A verified same-scope lineage must retain protected fields and keys.
    internal async Task<bool> CanResumePreferencesAsync(string owner,string json)
    {
        Validate(json);
        if(!ReviewPending(owner))return false;
        foreach(var copy in ResumeEvidence(owner))
        {
            string prior;
            try{prior=(await ReadAsync(owner,copy.Previous,copy.Archive,copy.Interrupted,strictInventory:true)).Json;}
            catch(Exception ex) when(ex is InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {continue;}
            if(RetainsPreferenceSnapshot(prior,json))return true;
        }
        return false;
    }
    // A board with incidental history/economy records must not bypass a
    // known recovery lineage. Legacy/corrupt copies with no verifiable
    // lineage retain the explicit archive-and-resume repair path. Do not
    // treat an I/O or access error as evidence that no lineage exists.
    internal async Task<bool> CanResumeMeaningfulAsync(string owner,string json)
    {
        Validate(json);
        if(!ReviewPending(owner))return false;
        static string? Lineage(string payload)
        {
            using var doc=JsonDocument.Parse(payload);
            var board=doc.RootElement.GetProperty("state");
            return board.TryGetProperty("createdAt",out var id)&&id.ValueKind==JsonValueKind.String&&
                !string.IsNullOrWhiteSpace(id.GetString())?id.GetString():null;
        }
        string? next=Lineage(json);
        bool known=false;
        foreach(var copy in ResumeEvidence(owner))
        {
            string prior;
            try {prior=(await ReadAsync(owner,copy.Previous,copy.Archive,copy.Interrupted,strictInventory:true)).Json;}
            catch(Exception ex) when(ex is InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {continue;}
            string? lineage=Lineage(prior);
            if(lineage is null)continue;
            known=true;
            if(string.Equals(lineage,next,StringComparison.Ordinal))return true;
        }
        return !known;
    }
    internal async Task<bool> CanCapturePreferencesAsync(string owner,string json)
    {
        Validate(json);
        string folder=Folder(owner);
        if(ReviewPending(owner))return false;
        if(!HasRecoverableFiles(folder))return true;
        // An unpublished generation may be newer. Never infer its consent.
        if(await VerifiedBackupFile.HasUnreviewedStagesAsync(folder)||!VerifiedBackupFile.PresentFile(GenerationPath(owner,false)))return false;
        foreach(bool previous in new[]{false,true})
        {
            if(!VerifiedBackupFile.PresentFile(GenerationPath(owner,previous)))continue;
            string prior=(await ReadAsync(owner,previous)).Json;
            if(!previous&&prior==json)return true; // unchanged, no rotation
            if(!RetainsPreferenceSnapshot(prior,json))return false;
        }
        return true;
    }
    internal async Task<bool> SaveAsync(string owner,string json)
    {
        Validate(json);string scope=Scope(owner);if(ReviewPending(owner))return false;
        // A live browser profile is not evidence that an interrupted native
        // generation was reviewed. Do not silently rotate around that data.
        string folder=Folder(owner);
        if(await VerifiedBackupFile.HasUnreviewedStagesAsync(folder)||
            (!HasGenerationFiles(folder)&&HasArchiveEvidence(folder)))
        {RequireReview(owner);return false;}
        string packed=Pack(scope,json);
        if(Encoding.UTF8.GetByteCount(packed)>MaxBytes*4)throw new InvalidDataException("Recovery envelope size limit");
        string latest=GenerationPath(owner,false),previous=GenerationPath(owner,true);
        // A damaged sole survivor must remain untouched for explicit recovery.
        string? old=null,previousDigest=null;
        try
        {
            if(VerifiedBackupFile.PresentFile(previous))
            {
                if(new FileInfo(previous).Length>MaxBytes*4)throw new InvalidDataException("Previous recovery copy too large; retained");
                string previousPacked=await VerifiedBackupFile.ReadBoundedTextAsync(previous,MaxBytes*4);
                string survivor=Unpack(scope,previousPacked);
                previousDigest=VerifiedBackupFile.ContentDigest(previousPacked);
                // A missing latest cannot authorize a divergent board that
                // would rotate away the sole old copy on its next save.
                if(!VerifiedBackupFile.PresentFile(latest)&&survivor!=json){RequireReview(owner);return false;}
            }
            if(VerifiedBackupFile.PresentFile(latest))
            {
                if(new FileInfo(latest).Length>MaxBytes*4)throw new InvalidDataException("Existing recovery copy too large; retained");
                old=await VerifiedBackupFile.ReadBoundedTextAsync(latest,MaxBytes*4);
                var payload=Unpack(scope,old);
                if(string.Equals(payload,json,StringComparison.Ordinal))
                {
                    if(VerifiedBackupFile.PresentFile(previous))return false;
                    await VerifiedBackupFile.WriteAsync(previous,old,overwrite:false,retainVerifiedStageOnFailure:true);
                    if(Unpack(scope,await VerifiedBackupFile.ReadBoundedTextAsync(previous,MaxBytes*4))!=json)throw new IOException("Seeded recovery copy readback failed");
                    return true;
                }
            }
        }
        catch(Exception ex) when(ex is InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            // Existing corrupt/foreign bytes remain untouched. Make explicit
            // repair available even when corruption happens without profile loss.
            RequireReview(owner);
            throw;
        }
        if(old is not null)
        {
            try{await VerifiedBackupFile.RotateAsync(latest,previous,packed,old,previousDigest);}
            catch(Exception ex) when(ex is IOException or InvalidDataException){RequireReview(owner);throw;}
        }
        else
        {
            await VerifiedBackupFile.WriteAsync(latest,packed,overwrite:false,retainVerifiedStageOnFailure:true);
            // Seed both generations on first write, retaining a valid sole previous.
            if(!VerifiedBackupFile.PresentFile(previous))
            {
                await VerifiedBackupFile.WriteAsync(previous,packed,overwrite:false,retainVerifiedStageOnFailure:true);
                if(Unpack(scope,await VerifiedBackupFile.ReadBoundedTextAsync(previous,MaxBytes*4))!=json)throw new IOException("Initial recovery copy readback failed");
            }
        }
        return true;
    }
}

internal static class RecoveryExitPolicy
{
    internal static bool Verified(string board,string alarm)=>
        (board is "saved" or "unchanged" or "empty-board")&&(alarm is "verified" or "not-configured");

    // Verify the exact revision observed after all three durable stores have
    // finished. A green capture of older bytes is not authorization to exit.
    internal sealed record Revision(string Scope,string? Lineage,string Board,string Alarms,string Vaults)
    {
        internal bool SameIdentity(Revision other)=>Scope==other.Scope&&Lineage==other.Lineage;
        internal static Revision From(string scope,string board,string alarms,string vaults)
        {
            using var doc=JsonDocument.Parse(board);
            var state=doc.RootElement.GetProperty("state");
            string? lineage=state.TryGetProperty("createdAt",out var id)&&id.ValueKind==JsonValueKind.String?id.GetString():null;
            return new(scope,lineage,VerifiedBackupFile.ContentDigest(board),
                VerifiedBackupFile.ContentDigest(alarms),VerifiedBackupFile.ContentDigest(vaults));
        }
    }
    internal static async Task<bool> VerifyLatestAsync(Func<Task<Revision?>> read,Func<Task<Revision?>> capture)
    {
        var original=await read();
        if(original is null)return false;
        for(int attempt=0;attempt<3;attempt++)
        {
            var persisted=await capture();
            if(persisted is null||!original.SameIdentity(persisted))return false;
            var current=await read();
            if(current is null||!original.SameIdentity(current))return false;
            if(current==persisted)return true;
            // A changed but unknown lineage is not safe to retry.
            if(string.IsNullOrWhiteSpace(original.Lineage))return false;
        }
        return false;
    }

    // Both native Exit and update must drain the actual Journal editor
    // before capturing durable data, and verify it did not become dirty
    // during the asynchronous disk work. Never treat a stale status as proof.
    internal static async Task<bool> VerifyCloseAsync(Func<Task<bool>> flushJournal,
        Func<Task<bool>> capture,Func<Task<bool>> journalStillClean)
    {
        try{return await flushJournal()&&await capture()&&await journalStillClean();}
        catch{return false;}
    }
}

// An outgoing account transition needs the latest live revision, not a
// successful write of an earlier revision. Archive each eligible revision
// and revalidate within the original scope and known board lineage only.
internal static class RecoveryOutgoingCheckpoint
{
    internal sealed record Snapshot(string Scope,string Json,bool Eligible);
    internal sealed record Result(bool Verified,string Outcome,string ChangeKind,string? Digest=null);
    private static string? Lineage(string json)
    {
        using var doc=JsonDocument.Parse(json);
        var board=doc.RootElement.GetProperty("state");
        return board.TryGetProperty("createdAt",out var id)&&id.ValueKind==JsonValueKind.String&&
            !string.IsNullOrWhiteSpace(id.GetString())?id.GetString():null;
    }
    internal static async Task<Result> PreserveLatestAsync(Func<Task<Snapshot?>> read,Func<Snapshot,Task> preserve)
    {
        var candidate=await read();
        if(candidate is null)return new(false,"snapshot-not-ready","none");
        string originalScope=candidate.Scope;
        string? originalLineage=Lineage(candidate.Json);
        for(int attempt=0;attempt<4;attempt++)
        {
            if(candidate.Eligible)await preserve(candidate);
            var live=await read();
            if(live is null)return new(false,"snapshot-not-ready","none");
            if(live.Scope!=originalScope)return new(false,"scope-changed","scope-or-document");
            // A configured/meaningful board cannot silently become an
            // unfinished guest during this operation, even with its old ID.
            if(candidate.Eligible&&!live.Eligible)return new(false,"eligibility-lost","eligibility");
            if(live==candidate)return new(true,"verified","none",VerifiedBackupFile.ContentDigest(live.Json));
            string change=WindowsRecoveryStore.DescribeSnapshotChange(candidate.Json,live.Json);
            if(originalLineage is null||Lineage(live.Json)!=originalLineage)
                return new(false,"lineage-changed","lineage");
            if(attempt==3)return new(false,"live-snapshot-changed",change);
            candidate=live; // fresh exact revision must obtain its own durable proof
        }
        return new(false,"live-snapshot-changed","none");
    }
}
