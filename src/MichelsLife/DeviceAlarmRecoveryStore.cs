using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MichelsLife;

// Independent device-local alarm schedule, never part of a cloud/portable board.
// No audio blobs, provider credentials, OS notification handles or arbitrary keys.
internal sealed class DeviceAlarmRecoveryStore
{
    private readonly string _root;
    private const int Limit=256*1024;
    internal static string DefaultRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MichelsLab","MichelsLife","DeviceAlarms");
    internal DeviceAlarmRecoveryStore(string root)=>_root=Path.GetFullPath(root);
    private string PathFor(string name)
    {
        string path=Path.Combine(_root,name);
        VerifiedBackupFile.RejectRedirect(path);
        return path;
    }
    // Only genuine absence may authorize creation of a new generation.
    // File.Exists also returns false for malformed directories/access errors.
    private static bool PresentFile(string path)
    {
        VerifiedBackupFile.RejectRedirect(path);
        try
        {
            if(File.GetAttributes(path).HasFlag(FileAttributes.Directory))
                throw new InvalidDataException("Alarm generation is not a file");
            return true;
        }
        catch(FileNotFoundException){return false;}
        catch(DirectoryNotFoundException){return false;}
    }
    private static IReadOnlyList<string> GenerationNames(string folder,bool archive=false)
    {
        VerifiedBackupFile.RejectRedirect(folder);
        var names=new HashSet<string>(StringComparer.Ordinal);
        foreach(string name in archive?new[]{"latest.json","previous.json","before-merge.json"}:new[]{"latest.json","previous.json"})
            if(PresentFile(Path.Combine(folder,name)))names.Add(name);
        try
        {
            foreach(string path in Directory.EnumerateFileSystemEntries(folder,".mlv-*.part"))
            {
                string name=Path.GetFileName(path);
                if(VerifiedBackupFile.IsStageName(name)&&PresentFile(path))names.Add(name);
            }
        }
        catch(DirectoryNotFoundException){}
        return names.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    }
    private static async Task VerifyRevisionAsync(string folder,IReadOnlyDictionary<string,string> expected,bool archive=false,string? ownStage=null)
    {
        string? ignored=ownStage is null?null:Path.GetFileName(ownStage);
        var names=GenerationNames(folder,archive).Where(n=>n!=ignored).ToHashSet(StringComparer.Ordinal);
        if(!names.SetEquals(expected.Keys))throw new IOException("Alarm generation inventory changed");
        foreach(var pair in expected)
        {
            string digest=Convert.ToHexString(await VerifiedBackupFile.DigestFileAsync(Path.Combine(folder,pair.Key))).ToLowerInvariant();
            if(digest!=pair.Value)throw new IOException("Alarm generation bytes changed");
        }
    }
    internal bool Exists(bool previous=false)=>PresentFile(PathFor(previous?"previous.json":"latest.json"));
    internal bool ReviewPending=>PresentFile(PathFor("review.pending"));
    private void Hold()
    {
        Directory.CreateDirectory(_root);
        string marker=PathFor("review.pending");
        if(PresentFile(marker))return;
        using var file=new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        file.Flush(true);
    }
    internal static void Validate(string raw)
    {
        if(Encoding.UTF8.GetByteCount(raw)>Limit)throw new InvalidDataException("Alarm recovery size");
        using var doc=JsonDocument.Parse(raw);
        var list=doc.RootElement;
        if(list.ValueKind!=JsonValueKind.Array||list.GetArrayLength()>80)throw new InvalidDataException("Alarm recovery array");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        var fields=new HashSet<string>(new[]{"id","label","time","repeat","date","days","sound","dueAt","enabled"},StringComparer.Ordinal);
        foreach(var a in list.EnumerateArray())
        {
            if(a.ValueKind!=JsonValueKind.Object||a.EnumerateObject().Count()!=fields.Count||
                !fields.SetEquals(a.EnumerateObject().Select(x=>x.Name)))throw new InvalidDataException("Alarm recovery fields");
            string id=a.GetProperty("id").GetString()??"",label=a.GetProperty("label").GetString()??"";
            string time=a.GetProperty("time").GetString()??"",date=a.GetProperty("date").GetString()??"";
            string repeat=a.GetProperty("repeat").GetString()??"",sound=a.GetProperty("sound").GetString()??"";
            if(!Regex.IsMatch(id,@"\A[a-zA-Z0-9_-]{1,64}\z")||!ids.Add(id)||label.Length>60||
                !Regex.IsMatch(time,@"\A(?:[01]\d|2[0-3]):[0-5]\d\z")||
                repeat is not ("once" or "daily" or "weekly")||
                (date!=""&&!DateOnly.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))||
                (repeat=="once"&&date=="")||!Regex.IsMatch(sound,@"\A[a-z0-9_]{1,64}\z"))
                throw new InvalidDataException("Alarm recovery value");
            var days=a.GetProperty("days");
            if(days.ValueKind!=JsonValueKind.Array||days.GetArrayLength()>7)throw new InvalidDataException("Alarm recovery weekdays");
            var used=new HashSet<int>();
            foreach(var day in days.EnumerateArray())if(!day.TryGetInt32(out int n)||n<0||n>6||!used.Add(n))
                throw new InvalidDataException("Alarm recovery weekday");
            if(repeat=="weekly"&&used.Count==0)throw new InvalidDataException("Alarm recovery weekly");
            if(!a.GetProperty("dueAt").TryGetInt64(out long due)||due<0||due>9007199254740991L||
                (repeat!="once"&&due!=0)||a.GetProperty("enabled").ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new InvalidDataException("Alarm recovery deadline");
        }
    }
    private static string Hash(string raw)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
    internal static string Pack(string raw)=>JsonSerializer.Serialize(new {state=new {kind="device-alarms-v1"},payload=raw,sha256=Hash(raw)});
    private static string Unpack(string packed)
    {
        if(Encoding.UTF8.GetByteCount(packed)>Limit*8)throw new InvalidDataException("Alarm recovery envelope size");
        using var doc=JsonDocument.Parse(packed);var r=doc.RootElement;
        if(r.ValueKind!=JsonValueKind.Object||r.EnumerateObject().Count()!=3||
            r.EnumerateObject().Select(x=>x.Name).Distinct(StringComparer.Ordinal).Count()!=3||
            !new HashSet<string>(new[]{"state","payload","sha256"},StringComparer.Ordinal).SetEquals(r.EnumerateObject().Select(x=>x.Name))||
            r.GetProperty("state").ValueKind!=JsonValueKind.Object||
            r.GetProperty("state").EnumerateObject().Count()!=1||
            r.GetProperty("state").GetProperty("kind").GetString()!="device-alarms-v1")
            throw new InvalidDataException("Alarm recovery envelope");
        string raw=r.GetProperty("payload").GetString()??"";
        if(r.GetProperty("sha256").GetString()!=Hash(raw))throw new InvalidDataException("Alarm recovery digest");
        Validate(raw);return raw;
    }
    private static async Task<string> ReadPacked(string path)
    {
        if(!PresentFile(path))throw new InvalidDataException("Alarm recovery unavailable");
        return await VerifiedBackupFile.ReadBoundedTextAsync(path,Limit*8);
    }
    internal async Task<string> ReadAsync(bool previous=false)=>Unpack(await ReadPacked(PathFor(previous?"previous.json":"latest.json")));
    internal sealed record Copy(string? Archive,string Generation,DateTime Saved,string Sha256);
    private string CopyPath(string? archive,string generation)
    {
        if((generation is not ("latest.json" or "previous.json" or "before-merge.json")&&!VerifiedBackupFile.IsStageName(generation))||
            (archive is null&&generation=="before-merge.json"))throw new InvalidDataException("Alarm copy generation");
        if(archive is null)return PathFor(generation);
        if(!Regex.IsMatch(archive,@"\Apreserved-[0-9]{14}-[a-f0-9]{32}\z"))
            throw new InvalidDataException("Alarm archive identity");
        string directory=PathFor(archive);
        string path=Path.Combine(directory,generation);
        VerifiedBackupFile.RejectRedirect(path);
        return path;
    }
    internal sealed record CopyCatalog(IReadOnlyList<Copy> Copies,int Unavailable);
    internal IReadOnlyList<Copy> ListCopies()=>InspectCopies().Copies;
    // This is a read-only catalog, not permission to rotate or restore.
    // Fail closed for a redirected store root, but isolate damaged individual
    // generations so a valid previous/archived copy remains exportable.
    internal CopyCatalog InspectCopies()
    {
        VerifiedBackupFile.RejectRedirect(_root);
        var copies=new List<Copy>();
        int unavailable=0;
        static bool CatalogFailure(Exception ex)=>ex is InvalidDataException or JsonException or IOException or
            UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException or FormatException;
        void Add(string? archive,string name)
        {
            try
            {
                string path=CopyPath(archive,name);
                // Inspect the actual entry rather than File.Exists alone:
                // a directory masquerading as a file is also unavailable.
                FileAttributes attributes;
                try{attributes=File.GetAttributes(path);}
                catch(FileNotFoundException){return;}
                catch(DirectoryNotFoundException){return;}
                if(attributes.HasFlag(FileAttributes.Directory)||new FileInfo(path).Length>Limit*8)
                {unavailable++;return;}
                DateTime saved=File.GetLastWriteTimeUtc(path);
                string packed=VerifiedBackupFile.ReadBoundedText(path,Limit*8);
                _=Unpack(packed);
                VerifiedBackupFile.RejectRedirect(path);
                if(File.GetLastWriteTimeUtc(path)!=saved){unavailable++;return;}
                copies.Add(new Copy(archive,name,saved,VerifiedBackupFile.ContentDigest(packed)));
            }
            catch(Exception ex) when(CatalogFailure(ex)){unavailable++;}
        }
        void AddStages(string folder,string? archive)
        {
            // Enumerate stage names without letting an inaccessible neighbor
            // suppress a valid active generation. Add independently validates
            // the actual path, including broken/reparse entries.
            try
            {
                if(!Directory.Exists(folder))return;
                foreach(string path in Directory.EnumerateFileSystemEntries(folder,".mlv-*.part"))
                {
                    string name=Path.GetFileName(path);
                    if(VerifiedBackupFile.IsStageName(name))Add(archive,name);
                }
            }
            catch(Exception ex) when(CatalogFailure(ex)){unavailable++;}
        }
        Add(null,"latest.json");Add(null,"previous.json");AddStages(_root,null);
        if(Directory.Exists(_root))
        {
            foreach(string directory in Directory.EnumerateDirectories(_root,"preserved-*").OrderByDescending(x=>x,StringComparer.Ordinal))
            {
                string archive=Path.GetFileName(directory);
                if(!Regex.IsMatch(archive,@"\Apreserved-[0-9]{14}-[a-f0-9]{32}\z"))continue;
                try{VerifiedBackupFile.RejectRedirect(directory);}
                catch(Exception ex) when(CatalogFailure(ex)){unavailable++;continue;}
                foreach(string name in new[]{"latest.json","previous.json","before-merge.json"})Add(archive,name);
                AddStages(directory,archive);
            }
        }
        return new CopyCatalog(copies,unavailable);
    }
    internal async Task<string> ReadCopyAsync(Copy copy)
    {
        string path=CopyPath(copy.Archive,copy.Generation);
        if(!File.Exists(path)||File.GetLastWriteTimeUtc(path)!=copy.Saved)throw new IOException("Alarm copy changed");
        string packed=await ReadPacked(path);
        string payload=Unpack(packed);
        if(File.GetLastWriteTimeUtc(path)!=copy.Saved||VerifiedBackupFile.ContentDigest(packed)!=copy.Sha256)
            throw new IOException("Alarm copy changed during read");
        return payload;
    }
    internal async Task ExportCopyAsync(Copy copy,string destination)
    {
        string raw=await ReadCopyAsync(copy);
        string target=ExternalPath(destination);
        await VerifiedBackupFile.WriteAsync(target,Pack(raw),overwrite:false);
        if(Unpack(await ReadPacked(target))!=raw)throw new IOException("Alarm export readback failed");
    }
    private string ExternalPath(string destination)
    {
        string target=Path.GetFullPath(destination);
        string prefix=Path.TrimEndingDirectorySeparator(_root)+Path.DirectorySeparatorChar;
        if(target.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)||string.Equals(target,_root,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Alarm export/import must use a file outside native recovery storage");
        VerifiedBackupFile.RejectRedirect(target);
        return target;
    }
    internal async Task<string> ReadExternalAsync(string source)
        =>Unpack(await ReadPacked(ExternalPath(source)));
    // A published alarm archive is independent recovery evidence even when
    // both active generations disappeared. Its exact namespace (including
    // malformed entries) must not be mistaken for a first-ever schedule.
    private bool HasArchiveEvidence()
    {
        VerifiedBackupFile.RejectRedirect(_root);
        try
        {
            return Directory.EnumerateFileSystemEntries(_root,"preserved-*").Any(path=>
                Regex.IsMatch(Path.GetFileName(path),@"\Apreserved-[0-9]{14}-[a-f0-9]{32}\z"));
        }
        catch(DirectoryNotFoundException){return false;}
    }
    internal async Task CaptureAsync(string? raw,bool missingAtBoot)
    {
        var inventory=GenerationNames(_root);
        bool active=inventory.Contains("latest.json")||inventory.Contains("previous.json"),
            staged=inventory.Any(VerifiedBackupFile.IsStageName);
        bool archiveOnly=!active&&!staged&&HasArchiveEvidence();
        bool existing=active||staged||archiveOnly;
        // Never bootstrap a fresh schedule over an archived-only history,
        // even when WebView2 still contains apparently valid live records.
        // Explicit merge is the only authority to reestablish generations.
        if(archiveOnly||((missingAtBoot||raw is null)&&existing))Hold();
        if(raw is null||ReviewPending)return;
        if(await VerifiedBackupFile.HasUnreviewedStagesAsync(_root)){Hold();return;}
        Validate(raw);
        if(!existing&&raw=="[]")return;
        string latest=PathFor("latest.json"),previous=PathFor("previous.json");string? old=null;
        try
        {
            if(PresentFile(previous))
            {
                string survivor=Unpack(await ReadPacked(previous));
                if(!PresentFile(latest)&&survivor!=raw){Hold();return;}
            }
            if(PresentFile(latest))
            {
                old=await ReadPacked(latest);
                if(Unpack(old)==raw)
                {
                    if(!PresentFile(previous))
                    {
                        await VerifiedBackupFile.WriteAsync(previous,old,overwrite:false,retainVerifiedStageOnFailure:true);
                        if(await ReadAsync(true)!=raw)throw new IOException("Seeded alarm copy readback failed");
                    }
                    return;
                }
            }
        }
        catch(Exception ex) when(ex is InvalidDataException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {Hold();throw;}
        if(old is not null)await VerifiedBackupFile.RotateAsync(latest,previous,Pack(raw),old);
        else
        {
            string packed=Pack(raw);
            await VerifiedBackupFile.WriteAsync(latest,packed,overwrite:false,retainVerifiedStageOnFailure:true);
            if(!PresentFile(previous))
            {
                await VerifiedBackupFile.WriteAsync(previous,packed,overwrite:false,retainVerifiedStageOnFailure:true);
                if(await ReadAsync(true)!=raw)throw new IOException("Initial alarm copy readback failed");
            }
        }
    }
    // Save the pre-merge schedule and both original generations before changing
    // the browser schedule. A failed/aborted merge leaves the hold and originals.
    internal async Task<string> PreserveAsync(string current)
    {
        Validate(current);Hold();
        string suffix=DateTime.UtcNow.ToString("yyyyMMddHHmmss")+"-"+Guid.NewGuid().ToString("N");
        string archive=PathFor("preserved-"+suffix);
        string dir=PathFor(".preserving-"+suffix);
        Directory.CreateDirectory(dir);
        string before=Pack(current);
        await VerifiedBackupFile.WriteAsync(Path.Combine(dir,"before-merge.json"),before,overwrite:false);
        var original=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(string name in GenerationNames(_root))
        {
            string source=PathFor(name);
            string destination=Path.Combine(dir,name);
            DateTime originalSaved=File.GetLastWriteTimeUtc(source);
            await using var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read);
            await using(var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {await input.CopyToAsync(output);await output.FlushAsync();output.Flush(true);}
            input.Position=0;byte[] expected=await SHA256.HashDataAsync(input);
            byte[] actual;await using(var output=File.OpenRead(destination))actual=await SHA256.HashDataAsync(output);
            if(!CryptographicOperations.FixedTimeEquals(expected,actual))throw new IOException("Alarm archive verification failed");
            File.SetLastWriteTimeUtc(destination,originalSaved);
            original.Add(name,Convert.ToHexString(expected).ToLowerInvariant());
        }
        await VerifyRevisionAsync(_root,original);
        var staged=new Dictionary<string,string>(original,StringComparer.Ordinal)
            {["before-merge.json"]=VerifiedBackupFile.ContentDigest(before)};
        await VerifyRevisionAsync(dir,staged,archive:true);
        // Publish only complete, verified archives. An interrupted staging
        // directory is retained but cannot be selected as a completed backup.
        Directory.Move(dir,archive);
        return archive;
    }
    // Reject an oversized union before creating a review marker, archiving
    // data or asking the WebView to mutate its live schedule.
    private static bool LegacyQuick(JsonElement item)=>
        item.GetProperty("repeat").GetString()=="once"&&item.GetProperty("dueAt").GetInt64()>0&&
        item.GetProperty("days").GetArrayLength()==0&&
        Regex.IsMatch(item.GetProperty("id").GetString()??"",@"\Aq[a-z0-9]{8,13}\z")&&
        Regex.IsMatch(item.GetProperty("label").GetString()??"",@"\A(?:Quick alarm|Alarma rápida) · (?:5min|10min|15min|30min|1h|2h)\z");
    internal static int CountMissing(string current,string selected)
    {
        Validate(current);Validate(selected);
        using var before=JsonDocument.Parse(current);
        using var incoming=JsonDocument.Parse(selected);
        var known=before.RootElement.EnumerateArray().Select(x=>x.GetProperty("id").GetString()).ToHashSet(StringComparer.Ordinal);
        int missing=incoming.RootElement.EnumerateArray().Count(x=>!known.Contains(x.GetProperty("id").GetString())&&!LegacyQuick(x));
        if(known.Count+missing>80)throw new InvalidDataException("Alarm merge capacity");
        return missing;
    }
    // Repeated import must not rotate a healthy device's recovery history.
    // Held, missing, damaged or unreviewed copies must take the existing
    // preserve/verify/activate path.
    internal async Task<bool> CanSkipUnchangedMergeAsync(string current,string selected)
    {
        if(CountMissing(current,selected)!=0||ReviewPending||!Exists()||!Exists(true))return false;
        try
        {
            if(await VerifiedBackupFile.HasUnreviewedStagesAsync(_root))return false;
            if(await ReadAsync()!=current)return false;
            _=await ReadAsync(true);
            return !ReviewPending&&!await VerifiedBackupFile.HasUnreviewedStagesAsync(_root);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or InvalidOperationException or KeyNotFoundException or FormatException)
        {return false;}
    }
    // The WebView result is not the authority for what a restore may change.
    // Verify the exact ordered union: existing records unchanged, only missing
    // selected records appended, and those records always disabled.
    internal static void ValidateMerge(string current,string selected,string merged)
    {
        Validate(current);Validate(selected);Validate(merged);
        using var before=JsonDocument.Parse(current);
        using var incoming=JsonDocument.Parse(selected);
        using var after=JsonDocument.Parse(merged);
        var existing=before.RootElement.EnumerateArray().ToArray();
        var ids=existing.Select(x=>x.GetProperty("id").GetString()).ToHashSet(StringComparer.Ordinal);
        var additions=incoming.RootElement.EnumerateArray().Where(x=>!ids.Contains(x.GetProperty("id").GetString())&&!LegacyQuick(x)).ToArray();
        var actual=after.RootElement.EnumerateArray().ToArray();
        if(actual.Length!=existing.Length+additions.Length)throw new InvalidDataException("Alarm merge record count");
        for(int i=0;i<actual.Length;i++)
        {
            bool recovered=i>=existing.Length;
            var expected=recovered?additions[i-existing.Length]:existing[i];
            var record=actual[i];
            foreach(string field in new[]{"id","label","time","repeat","date","sound"})
            {
                string? value=expected.GetProperty(field).GetString();
                // Legacy envelopes accepted nullable optional strings; the
                // canonical web model represents them as empty.
                if(recovered&&(field is "label" or "date"))value??="";
                if(record.GetProperty(field).GetString()!=value)
                    throw new InvalidDataException("Alarm merge changed record");
            }
            IEnumerable<int> expectedDays=expected.GetProperty("days").EnumerateArray().Select(x=>x.GetInt32());
            if(recovered)expectedDays=expectedDays.OrderBy(x=>x);
            if(record.GetProperty("dueAt").GetInt64()!=expected.GetProperty("dueAt").GetInt64()||
                !record.GetProperty("days").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(expectedDays)||
                record.GetProperty("enabled").GetBoolean()!=(!recovered&&expected.GetProperty("enabled").GetBoolean()))
                throw new InvalidDataException("Alarm merge changed schedule");
        }
    }
    // Bind activation to the actual complete archive for this operation.
    // A review marker alone, an unrelated old archive or a copied filename
    // must never authorize replacing active generations.
    // Native-only receipt of the exact archive verified before the WebView
    // applies the approved disabled-alarm union. Do not reconstruct consent
    // from a new matching disk state after that asynchronous browser call.
    internal sealed record MergeRevision(string Archive,string CurrentSha256,
        IReadOnlyDictionary<string,string> Original,IReadOnlyDictionary<string,string> Archived);
    private async Task<MergeRevision> ReadMergeRevisionAsync(string archive,string current)
    {
        string id=Path.GetFileName(Path.GetFullPath(archive));
        if(!Regex.IsMatch(id,@"\Apreserved-[0-9]{14}-[a-f0-9]{32}\z")||
           !string.Equals(Path.GetFullPath(archive),PathFor(id),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Alarm merge archive identity");
        string before=await ReadPacked(CopyPath(id,"before-merge.json"));
        if(Unpack(before)!=current)throw new InvalidDataException("Alarm pre-merge archive revision changed");
        var original=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(string name in GenerationNames(archive,archive:true).Where(n=>n!="before-merge.json"))
            original.Add(name,Convert.ToHexString(await VerifiedBackupFile.DigestFileAsync(CopyPath(id,name))).ToLowerInvariant());
        var archived=new Dictionary<string,string>(original,StringComparer.Ordinal)
            {["before-merge.json"]=VerifiedBackupFile.ContentDigest(before)};
        await VerifyRevisionAsync(_root,original);
        await VerifyRevisionAsync(archive,archived,archive:true);
        return new(Path.GetFullPath(archive),VerifiedBackupFile.ContentDigest(current),
            new System.Collections.ObjectModel.ReadOnlyDictionary<string,string>(original),
            new System.Collections.ObjectModel.ReadOnlyDictionary<string,string>(archived));
    }
    internal Task<MergeRevision> VerifyMergeArchiveAsync(string archive,string current)
        =>ReadMergeRevisionAsync(archive,current);
    internal async Task CompleteMergeAsync(string current,string selected,string merged,string archive,Func<Task<bool>>? stillConfirmed=null,MergeRevision? reviewed=null)
    {
        ValidateMerge(current,selected,merged);
        if(!ReviewPending)throw new InvalidOperationException("Alarm review not active");
        var revision=reviewed??await ReadMergeRevisionAsync(archive,current);
        if(!string.Equals(Path.GetFullPath(archive),revision.Archive,StringComparison.OrdinalIgnoreCase)||
           !string.Equals(Path.GetDirectoryName(revision.Archive),Path.GetFullPath(_root),StringComparison.OrdinalIgnoreCase)||
           revision.CurrentSha256!=VerifiedBackupFile.ContentDigest(current))
            throw new InvalidDataException("Alarm merge receipt identity changed");
        var expected=revision.Original.ToDictionary(pair=>pair.Key,pair=>pair.Value,StringComparer.Ordinal);
        async Task RequireConfirmation()
        {
            if(!ReviewPending||(stillConfirmed is not null&&!await stillConfirmed()))
                throw new InvalidOperationException("Alarm merge confirmation changed");
        }
        // A verified archive is not a blanket authorization to overwrite
        // bytes that arrived after the review. Fence both writes and final
        // review release against exact active/staged/archive inventories.
        async Task VerifyDiskRevisionAsync(string? ownStage)
        {
            if(!ReviewPending)throw new IOException("Alarm review changed during activation");
            await VerifyRevisionAsync(_root,expected,ownStage:ownStage);
            await VerifyRevisionAsync(revision.Archive,revision.Archived,archive:true);
        }
        await VerifyDiskRevisionAsync(null);
        string previous=Pack(selected),latest=Pack(merged);
        await RequireConfirmation();
        await VerifiedBackupFile.WriteAsync(PathFor("previous.json"),previous,overwrite:expected.ContainsKey("previous.json"),
            retainVerifiedStageOnFailure:true,beforePublish:stage=>VerifyDiskRevisionAsync(stage));
        expected["previous.json"]=VerifiedBackupFile.ContentDigest(previous);
        await RequireConfirmation();
        await VerifiedBackupFile.WriteAsync(PathFor("latest.json"),latest,overwrite:expected.ContainsKey("latest.json"),
            retainVerifiedStageOnFailure:true,beforePublish:stage=>VerifyDiskRevisionAsync(stage));
        expected["latest.json"]=VerifiedBackupFile.ContentDigest(latest);
        if(await ReadAsync()!=merged||await ReadAsync(true)!=selected)throw new IOException("Alarm merge verification failed");
        if(await VerifiedBackupFile.HasUnreviewedStagesAsync(_root))
            throw new IOException("A new interrupted alarm write requires review.");
        // Do not release review if the page, active bytes or archive changed
        // during disk IO. Original copies remain independently recoverable.
        await RequireConfirmation();
        await VerifyDiskRevisionAsync(null);
        File.Delete(PathFor("review.pending"));
    }
}
