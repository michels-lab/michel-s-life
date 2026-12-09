using System.Security.Cryptography;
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
    internal string Folder(string owner)=>Path.Combine(_root,Scope(owner));
    internal bool Exists(string owner)=>File.Exists(Path.Combine(Folder(owner),"latest.checkpoint"))||
        File.Exists(Path.Combine(Folder(owner),"previous.checkpoint"));
    internal bool Any()=>Directory.Exists(_root)&&Directory.EnumerateDirectories(_root)
        .Where(d=>!File.GetAttributes(d).HasFlag(FileAttributes.ReparsePoint))
        .Any(d=>File.Exists(Path.Combine(d,"latest.checkpoint"))||File.Exists(Path.Combine(d,"previous.checkpoint")));
    // Recovery review is independent of WebView2 and survives app restarts.
    // Do not rotate a recovered account's only old copies into a new board.
    private static string ReviewPath(string folder)=>Path.Combine(folder,"review.pending");
    internal bool ReviewPending(string owner)=>File.Exists(ReviewPath(Folder(owner)));
    internal void FreezeExisting()
    {
        if(!Directory.Exists(_root))return;
        foreach(var dir in Directory.EnumerateDirectories(_root))
        {
            if(File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint))continue;
            string scope=Path.GetFileName(dir);
            if(scope!="guest"&&(!scope.StartsWith("account-",StringComparison.Ordinal)||
                scope.Length!=72||scope.Skip(8).Any(c=>!Uri.IsHexDigit(c))))continue;
            if(!File.Exists(Path.Combine(dir,"latest.checkpoint"))&&!File.Exists(Path.Combine(dir,"previous.checkpoint")))continue;
            var marker=ReviewPath(dir);
            if(File.Exists(marker))continue;
            using var stream=new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            stream.Flush(flushToDisk:true);
        }
    }
    // Called only after the owner explicitly confirms the current board.
    // Preserve exact bytes before releasing the hold, even for a damaged
    // old generation; a failed copy or check leaves the hold active.
    internal async Task<string?> PreserveAndResumeAsync(string owner)
    {
        string dir=Folder(owner),marker=ReviewPath(dir);
        if(!File.Exists(marker))return null;
        string archive=Path.Combine(dir,"preserved-"+DateTime.UtcNow.ToString("yyyyMMddHHmmss")+"-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(archive);
        int preserved=0;
        foreach(string name in new[]{"latest.checkpoint","previous.checkpoint"})
        {
            string source=Path.Combine(dir,name);
            if(!File.Exists(source))continue;
            string destination=Path.Combine(archive,name);
            await using var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read);
            await using(var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                await input.CopyToAsync(output);
                await output.FlushAsync();
                output.Flush(flushToDisk:true);
            }
            input.Position=0;
            byte[] expected=await SHA256.HashDataAsync(input);
            await using var check=File.OpenRead(destination);
            byte[] actual=await SHA256.HashDataAsync(check);
            if(!CryptographicOperations.FixedTimeEquals(expected,actual))
                throw new IOException("Preserved recovery copy failed verification.");
            preserved++;
        }
        if(preserved==0)throw new InvalidDataException("No existing recovery generations to preserve.");
        // Removing only a review marker, never the customer's checkpoint.
        File.Delete(marker);
        return archive;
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
                // The JS capture constructs both copies from the same stored
                // text; compare semantic JSON including property order.
                if(JsonSerializer.Serialize(board)!=JsonSerializer.Serialize(embedded.RootElement))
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
    private static string Pack(string scope,string json)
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
        if(JsonSerializer.Serialize(r.GetProperty("state"))!=JsonSerializer.Serialize(original.RootElement.GetProperty("state")))
            throw new InvalidDataException("Recovery envelope board mismatch");
        return payload;
    }
    private string GenerationPath(string owner,bool previous)=>Path.Combine(Folder(owner),previous?"previous.checkpoint":"latest.checkpoint");
    internal async Task<(string Json,DateTime Saved)> ReadAsync(string owner,bool previous)
    {
        string file=GenerationPath(owner,previous);
        if(!File.Exists(file)||new FileInfo(file).Length>MaxBytes*4)throw new InvalidDataException("Recovery copy unavailable");
        var raw=await File.ReadAllTextAsync(file);
        return (Unpack(Scope(owner),raw),File.GetLastWriteTime(file));
    }
    internal async Task<bool> SaveAsync(string owner,string json)
    {
        Validate(json);string scope=Scope(owner);if(ReviewPending(owner))return false;
        string packed=Pack(scope,json);
        if(Encoding.UTF8.GetByteCount(packed)>MaxBytes*4)throw new InvalidDataException("Recovery envelope size limit");
        string dir=Folder(owner),latest=Path.Combine(dir,"latest.checkpoint"),previous=Path.Combine(dir,"previous.checkpoint");
        if(File.Exists(latest))
        {
            if(new FileInfo(latest).Length>MaxBytes*4)throw new InvalidDataException("Existing recovery copy too large; retained");
            var old=await File.ReadAllTextAsync(latest);
            var payload=Unpack(scope,old); // Never overwrite a corrupt or foreign generation.
            if(string.Equals(payload,json,StringComparison.Ordinal))return false;
            if(File.Exists(previous))
            {
                if(new FileInfo(previous).Length>MaxBytes*4)throw new InvalidDataException("Previous recovery copy too large; retained");
                Unpack(scope,await File.ReadAllTextAsync(previous));
            }
            await VerifiedBackupFile.WriteAsync(previous,old);
        }
        await VerifiedBackupFile.WriteAsync(latest,packed);
        return true;
    }
}
