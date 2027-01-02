using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MichelsLife;

// Device-private immutable audio generations, independent of WebView2 and
// deliberately outside cloud/portable board serialization. The only mutable
// name is the selected alarm pointer; it is promoted after verified bytes.
internal sealed class DeviceAudioRecoveryStore
{
    internal const int ChunkBytes=256*1024;
    private const long MaxSafeInteger=9007199254740991L;
    private readonly string _root;
    internal static string DefaultRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MichelsLab","MichelsLife","DeviceAudio");
    internal record Item(string Id,string Name,long Size,string Type,string Sha256);
    internal record AlarmCopy(string Generation,Item Meta,DateTime SavedUtc,bool Selected);
    internal record FocusInventory(IReadOnlyList<Item> Items,IReadOnlyList<string> DamagedIds,int UnknownCount);
    private static bool Generation(string value)=>Regex.IsMatch(value,@"\A[a-f0-9]{32}\z");
    private static readonly JsonSerializerOptions Wire=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
    internal DeviceAudioRecoveryStore(string root)=>_root=Path.GetFullPath(root);
    private static void RejectLink(string path)=>VerifiedBackupFile.RejectRedirect(path);
    private string Child(string name){RejectLink(_root);string path=Path.Combine(_root,name);RejectLink(path);return path;}
    private static bool Focus(string id)=>Regex.IsMatch(id,@"\Amy_[a-f0-9]{32}\z");
    internal static void Validate(string id,string name,long size,string type)
    {
        if((id!="selected"&&!Focus(id))||string.IsNullOrWhiteSpace(name)||name.Length>160||
            name.Any(c=>char.IsControl(c)||c=='/'||c=='\\')||name is "." or ".."||
            size<128||size>MaxSafeInteger||type.Length>128||type.Any(char.IsControl))
            throw new InvalidDataException("Invalid audio identity or metadata");
    }
    private static string Digest(byte[] bytes)=>Convert.ToHexString(bytes).ToLowerInvariant();
    private static async Task WriteNew(string path,string content)
    {
        await using var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        await f.WriteAsync(System.Text.Encoding.UTF8.GetBytes(content));await f.FlushAsync();f.Flush(true);
    }
    private string? DirectoryFor(string id)
    {
        if(Focus(id)){string dir=Child("focus-"+id);return VerifiedBackupFile.PresentDirectory(dir)?dir:null;}
        if(id!="selected")throw new InvalidDataException("Unknown audio identity");
        string pointer=Child("alarm-current.txt");
        if(!VerifiedBackupFile.PresentFile(pointer))return null;
        // Read and bound the actual opened handle, not a separate length probe.
        using var input=new FileStream(pointer,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length!=32)throw new InvalidDataException("Invalid alarm audio pointer");
        byte[] raw=new byte[32];input.ReadExactly(raw);
        if(input.ReadByte()!=-1)throw new InvalidDataException("Invalid alarm audio pointer");
        string generation=System.Text.Encoding.ASCII.GetString(raw);
        if(!Regex.IsMatch(generation,@"\A[a-f0-9]{32}\z"))throw new InvalidDataException("Invalid alarm audio pointer");
        string result=Child("alarm-"+generation);
        if(!VerifiedBackupFile.PresentDirectory(result))throw new InvalidDataException("Missing selected alarm audio");
        return result;
    }
    // An absent pointer is not a new library when immutable generations or
    // evidence of an interrupted selection remain. Only explicit recovery may
    // re-establish that lineage; passive migration and ordinary imports must stop.
    private bool HasAlarmHistory()
    {
        if(!VerifiedBackupFile.PresentDirectory(_root))return false;
        return Directory.EnumerateFileSystemEntries(_root).Any(path=>
            Regex.IsMatch(Path.GetFileName(path),@"\A(?:alarm-[a-f0-9]{32}|\.previous-alarm-pointer-[a-f0-9]{32}\.bin|\.pointer-[a-f0-9]{32})\z"));
    }
    private static Item ReadInfo(string dir,string id)
    {
        RejectLink(dir);
        string meta=Path.Combine(dir,"metadata.json"),data=Path.Combine(dir,"audio.bin");
        RejectLink(meta);RejectLink(data);
        if(!VerifiedBackupFile.PresentFile(meta)||!VerifiedBackupFile.PresentFile(data))throw new InvalidDataException("Incomplete audio generation");
        using var metadata=new FileStream(meta,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(metadata.Length>8192)throw new InvalidDataException("Invalid audio metadata length");
        byte[] raw=new byte[(int)metadata.Length];metadata.ReadExactly(raw);
        if(metadata.ReadByte()!=-1)throw new InvalidDataException("Invalid audio metadata length");
        // Keep compatibility with BOM-bearing historical metadata.
        using var doc=JsonDocument.Parse(raw.AsMemory(raw.AsSpan().StartsWith(new byte[]{0xEF,0xBB,0xBF})?3:0));
        var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||root.EnumerateObject().Count()!=5||
           !new HashSet<string>(new[]{"id","name","size","type","sha256"},StringComparer.Ordinal).SetEquals(root.EnumerateObject().Select(x=>x.Name)))
            throw new InvalidDataException("Invalid audio metadata");
        var item=JsonSerializer.Deserialize<Item>(root.GetRawText(),Wire)??throw new InvalidDataException("Invalid audio metadata");
        if(item.Id!=id||item.Name is null||item.Type is null||item.Sha256 is null||!Regex.IsMatch(item.Sha256,@"\A[a-f0-9]{64}\z"))throw new InvalidDataException("Invalid audio generation");
        Validate(item.Id,item.Name,item.Size,item.Type);
        if(new FileInfo(data).Length!=item.Size)throw new InvalidDataException("Audio size mismatch");
        return item;
    }
    internal IReadOnlyList<Item> List(string kind="all")
    {
        if(kind is not ("all" or "alarm" or "focus"))throw new InvalidDataException("Unknown audio library");
        var items=new List<Item>();
        if(kind!="focus")
        {
            string? alarm=DirectoryFor("selected");if(alarm is not null)items.Add(ReadInfo(alarm,"selected"));
        }
        if(kind=="alarm"||!Directory.Exists(_root))return items;
        foreach(string dir in Directory.EnumerateDirectories(_root,"focus-*").OrderBy(x=>x,StringComparer.Ordinal))
        {
            string id=Path.GetFileName(dir)[6..];
            if(!Focus(id))throw new InvalidDataException("Unknown audio generation");
            items.Add(ReadInfo(dir,id));
        }
        return items;
    }
    // A single malformed generation must not make other independent tracks
    // inaccessible. Do not disclose local paths or repair damaged records here.
    internal FocusInventory InspectFocus()
    {
        RejectLink(_root);
        var items=new List<Item>();var damaged=new List<string>();int unknown=0;
        if(!Directory.Exists(_root))return new FocusInventory(items,damaged,unknown);
        foreach(string dir in Directory.EnumerateDirectories(_root,"focus-*").OrderBy(x=>x,StringComparer.Ordinal))
        {
            string id=Path.GetFileName(dir)[6..];
            if(!Focus(id)){unknown++;continue;}
            try{items.Add(ReadInfo(dir,id));}
            catch(InvalidDataException){damaged.Add(id);}
            catch(JsonException){damaged.Add(id);}
            catch(IOException){damaged.Add(id);}
            catch(UnauthorizedAccessException){damaged.Add(id);}
            catch(InvalidOperationException){damaged.Add(id);}
            catch(KeyNotFoundException){damaged.Add(id);}
        }
        return new FocusInventory(items,damaged,unknown);
    }
    internal IReadOnlyList<AlarmCopy> ListAlarmCopies()
    {
        RejectLink(_root);
        if(!Directory.Exists(_root))return Array.Empty<AlarmCopy>();
        string? selected=null;
        // A damaged selection pointer must not hide recoverable independent
        // generations. Selection is still fail-closed; exporting/reading a
        // named verified copy is independent of that pointer.
        try{selected=DirectoryFor("selected");}
        catch(InvalidDataException){}catch(IOException){}catch(UnauthorizedAccessException){}
        var copies=new List<AlarmCopy>();
        foreach(string dir in Directory.EnumerateDirectories(_root,"alarm-*"))
        {
            string generation=Path.GetFileName(dir)[6..];
            if(!Generation(generation))continue;
            try
            {
                var item=ReadInfo(dir,"selected");
                copies.Add(new AlarmCopy(generation,item,File.GetLastWriteTimeUtc(Path.Combine(dir,"metadata.json")),string.Equals(dir,selected,StringComparison.OrdinalIgnoreCase)));
            }
            catch(InvalidDataException){}
            catch(JsonException){}
            catch(IOException){}
            catch(UnauthorizedAccessException){}
            catch(InvalidOperationException){}
            catch(KeyNotFoundException){}
        }
        return copies.OrderByDescending(x=>x.Selected).ThenByDescending(x=>x.SavedUtc).ThenBy(x=>x.Generation,StringComparer.Ordinal).ToArray();
    }
    internal async Task<Reader> OpenAlarmCopyAsync(string generation,string expectedHash)
    {
        if(!Generation(generation)||!Regex.IsMatch(expectedHash,@"\A[a-f0-9]{64}\z"))
            throw new InvalidDataException("Invalid archived audio identity");
        var reader=await OpenDirectoryAsync(Child("alarm-"+generation),"selected");
        if(reader.Info.Sha256!=expectedHash){reader.Dispose();throw new InvalidDataException("Archived audio changed");}
        return reader;
    }
    // Select the exact immutable identity requested by the archive picker.
    // Matching metadata/bytes may exist in more than one old generation;
    // a content search must not silently promote a different generation.
    internal async Task<Item> SelectAlarmCopyAsync(string generation,string expectedHash)
    {
        string selected=DirectoryFor("selected")??throw new InvalidDataException("Missing alarm selection; explicit recovery required");
        using var old=await OpenDirectoryAsync(selected,"selected");
        using var target=await OpenAlarmCopyAsync(generation,expectedHash);
        await PromoteAlarmAsync(generation,expectedSelection:selected);
        return target.Info;
    }
    // Explicit archive recovery is deliberately different from ordinary import
    // or selection. The user has chosen an exact generation and confirmed
    // recovery. A malformed pointer or damaged formerly selected recording
    // cannot prevent that recovery; no generation is replaced or removed.
    internal async Task<Item> RecoverAlarmCopyAsync(string generation,string expectedHash)
    {
        using var target=await OpenAlarmCopyAsync(generation,expectedHash);
        await PromoteAlarmAsync(generation,preservePrevious:true);
        return target.Info;
    }
    // Export is independent of the selected pointer and uses a path chosen
    // by the native SaveFileDialog, never a browser-supplied destination.
    internal async Task ExportAlarmCopyAsync(string generation,string expectedHash,string destination)
    {
        using var reader=await OpenAlarmCopyAsync(generation,expectedHash);
        await ExportVerifiedAsync(reader,destination);
    }
    internal async Task ExportFocusCopyAsync(string id,string expectedHash,string destination)
    {
        if(!Focus(id)||!Regex.IsMatch(expectedHash,@"\A[a-f0-9]{64}\z"))throw new InvalidDataException("Invalid Focus export identity");
        using var reader=await OpenAsync(id)??throw new InvalidDataException("Focus audio copy missing");
        if(reader.Info.Sha256!=expectedHash)throw new InvalidDataException("Focus audio copy changed");
        await ExportVerifiedAsync(reader,destination);
    }
    private async Task ExportVerifiedAsync(Reader reader,string destination)
    {
        string path=Path.GetFullPath(destination);
        string rootPrefix=_root.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
        if(path.StartsWith(rootPrefix,StringComparison.OrdinalIgnoreCase)||File.Exists(path)||Directory.Exists(path))
            throw new InvalidDataException("Audio export must create a new file outside the recovery store");
        string parent=Path.GetDirectoryName(path)??throw new InvalidDataException("Invalid export path");
        if(!Directory.Exists(parent))throw new InvalidDataException("Export folder unavailable");
        RejectLink(path);
        string partial=Path.Combine(parent,".mlv-audio-export-"+Guid.NewGuid().ToString("N")+".part");
        bool created=false;
        try
        {
            await using(var output=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None,ChunkBytes,FileOptions.Asynchronous))
            {
                created=true;
                for(long offset=0;offset<reader.Info.Size;offset+=ChunkBytes)
                    await output.WriteAsync(await reader.ReadAsync(offset));
                await output.FlushAsync();output.Flush(true);
            }
            await using(var verify=File.OpenRead(partial))
                if(verify.Length!=reader.Info.Size||Digest(await SHA256.HashDataAsync(verify))!=reader.Info.Sha256)
                    throw new IOException("Audio export verification failed");
            RejectLink(partial);
            RejectLink(path);
            File.Move(partial,path,overwrite:false);
            // A successful export is defined by the final destination's
            // bytes, not by a staged file or a successful rename alone.
            // On a readback failure retain the published file for review;
            // never delete or overwrite a user-selected destination.
            RejectLink(path);
            await using(var published=File.OpenRead(path))
                if(published.Length!=reader.Info.Size||Digest(await SHA256.HashDataAsync(published))!=reader.Info.Sha256)
                    throw new IOException("Published audio export verification failed; file retained");
        }
        finally{if(created)try{RejectLink(partial);File.Delete(partial);}catch{}}
    }
    private async Task<string?> FindVerifiedAlarmAsync(Item item)
    {
        foreach(var copy in ListAlarmCopies().Where(x=>x.Meta==item))
        {
            try
            {
                using var reader=await OpenAlarmCopyAsync(copy.Generation,item.Sha256);
                if(reader.Info==item)return copy.Generation;
            }
            catch(InvalidDataException){}
            catch(IOException){}
            catch(JsonException){}
            // Damaged copies stay intact, but cannot prevent preserving an
            // independently verified local copy of the same recording.
        }
        return null;
    }
    // Read the closed staging file through an independent descriptor,
    // including its digest, before any generation/pointer can be published.
    internal static async Task VerifyStagedAsync(string directory,Item expected)
    {
        using var read=await OpenDirectoryAsync(directory,expected.Id);
        if(read.Info!=expected)throw new InvalidDataException("Audio staging readback mismatch");
    }
    // Both ordinary selection and explicit recovery use one pointer publisher.
    // Only explicit recovery may replace a damaged pointer, and then the exact
    // previous bytes must be atomically preserved. Ordinary callers validate
    // the existing selected recording before reaching this method.
    private async Task PromoteAlarmAsync(string generation,bool preservePrevious=false,string? expectedSelection=null)
    {
        if(!Generation(generation))throw new InvalidDataException("Invalid alarm generation");
        string pointer=Child("alarm-current.txt");
        bool present=VerifiedBackupFile.PresentFile(pointer);
        if(!preservePrevious)
        {
            if(!string.Equals(DirectoryFor("selected"),expectedSelection,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Alarm selection changed before publication");
        }
        if(present&&new FileInfo(pointer).Length==32&&File.ReadAllText(pointer)==generation)return;
        string partial=Child(".pointer-"+Guid.NewGuid().ToString("N"));
        bool created=false;
        try
        {
            await using(var output=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                created=true;
                await output.WriteAsync(System.Text.Encoding.ASCII.GetBytes(generation));
                await output.FlushAsync();output.Flush(true);
            }
            RejectLink(partial);RejectLink(pointer);
            if(preservePrevious)
            {
                string archive=Child(".previous-alarm-pointer-"+Guid.NewGuid().ToString("N")+".bin");
                if(File.Exists(pointer))
                {
                    if(File.Exists(archive)||Directory.Exists(archive))throw new IOException("Alarm pointer archive already exists");
                    RejectLink(archive);
                    File.Replace(partial,pointer,archive,ignoreMetadataErrors:false);
                }
                else File.Move(partial,pointer,overwrite:false);
            }
            else
            {
                if(!string.Equals(DirectoryFor("selected"),expectedSelection,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Alarm selection changed before publication");
                File.Move(partial,Child("alarm-current.txt"),overwrite:expectedSelection is not null);
            }
            if(!string.Equals(DirectoryFor("selected"),Child("alarm-"+generation),StringComparison.OrdinalIgnoreCase))
                throw new IOException("Alarm selection readback failed");
        }
        finally{if(created)try{RejectLink(partial);File.Delete(partial);}catch{}}
    }
    internal Writer Begin(string id,string name,long size,string type,bool replace,bool preserve=false)
    {
        Validate(id,name,size,type);
        if(replace&&id!="selected")throw new InvalidDataException("Cannot replace a Focus recording");
        if(preserve&&(id!="selected"||replace))throw new InvalidDataException("Invalid archive-only transfer");
        RejectLink(_root);Directory.CreateDirectory(_root);
        return new Writer(this,id,name,size,type,replace,preserve);
    }
    internal async Task<Reader?> OpenAsync(string id)
    {
        string? dir=DirectoryFor(id);if(dir is null)return null;
        return await OpenDirectoryAsync(dir,id);
    }
    private static async Task<Reader> OpenDirectoryAsync(string dir,string id)
    {
        var item=ReadInfo(dir,id);
        var input=new FileStream(Path.Combine(dir,"audio.bin"),FileMode.Open,FileAccess.Read,FileShare.Read,ChunkBytes,FileOptions.Asynchronous|FileOptions.SequentialScan);
        try
        {
            if(input.Length!=item.Size||Digest(await SHA256.HashDataAsync(input))!=item.Sha256)
                throw new InvalidDataException("Audio digest mismatch");
            input.Position=0;return new Reader(item,input);
        }
        catch{input.Dispose();throw;}
    }
    // Read-only, bounded comparison with a verified immutable native copy.
    // No staging file, no whole-file buffer and no promotion of the pointer.
    internal async Task<Verifier> BeginVerifyAsync(string id,string name,long size,string type,string expectedHash)
    {
        Validate(id,name,size,type);
        if(!Regex.IsMatch(expectedHash,@"\A[a-f0-9]{64}\z"))throw new InvalidDataException("Invalid audio verification identity");
        var reader=await OpenAsync(id)??throw new InvalidDataException("Audio copy missing");
        if(reader.Info!=new Item(id,name,size,type,expectedHash)){reader.Dispose();throw new InvalidDataException("Audio copy changed");}
        return new Verifier(reader);
    }
    internal sealed class Verifier:IDisposable
    {
        private readonly Reader _reader;
        private long _offset;
        private bool _failed;
        internal Verifier(Reader reader)=>_reader=reader;
        internal async Task CompareAsync(long offset,byte[] bytes)
        {
            if(_failed||offset!=_offset||offset<0||offset>=_reader.Info.Size||
               bytes.Length!=(int)Math.Min(ChunkBytes,_reader.Info.Size-offset))
            { _failed=true;throw new InvalidDataException("Invalid audio comparison block"); }
            try
            {
                byte[] expected=await _reader.ReadAsync(offset);
                if(!expected.AsSpan().SequenceEqual(bytes))throw new InvalidDataException("Conflicting audio bytes");
                _offset+=bytes.Length;
            }
            catch{_failed=true;throw;}
        }
        internal Item Finish()
        {
            if(_failed||_offset!=_reader.Info.Size)throw new InvalidDataException("Incomplete audio verification");
            return _reader.Info;
        }
        public void Dispose()=>_reader.Dispose();
    }
    internal sealed class Reader:IDisposable
    {
        private readonly FileStream _input;
        internal Item Info{get;}
        internal Reader(Item info,FileStream input){Info=info;_input=input;}
        internal async Task<byte[]> ReadAsync(long offset)
        {
            if(offset!=_input.Position||offset<0||offset>=Info.Size)throw new InvalidDataException("Invalid audio read offset");
            int count=(int)Math.Min(ChunkBytes,Info.Size-offset);byte[] bytes=new byte[count];
            await _input.ReadExactlyAsync(bytes);return bytes;
        }
        public void Dispose()=>_input.Dispose();
    }
    internal sealed class Writer:IDisposable
    {
        private readonly DeviceAudioRecoveryStore _store;
        private readonly string _stage,_id,_name,_type;
        private readonly long _size;
        private readonly bool _replace,_preserve;
        private FileStream? _output;
        private bool _completed;
        internal Writer(DeviceAudioRecoveryStore store,string id,string name,long size,string type,bool replace,bool preserve)
        {
            _store=store;_id=id;_name=name;_size=size;_type=type;_replace=replace;_preserve=preserve;
            _stage=store.Child(".pending-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_stage);
            try{_output=new FileStream(Path.Combine(_stage,"audio.bin"),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,ChunkBytes,FileOptions.Asynchronous);}
            catch{Directory.Delete(_stage);throw;}
        }
        internal async Task AppendAsync(long offset,byte[] bytes)
        {
            var output=_output??throw new InvalidOperationException("Audio transfer closed");
            if(offset!=output.Position||bytes.Length<1||bytes.Length>ChunkBytes||offset<0||offset>_size-bytes.Length)
                throw new InvalidDataException("Invalid audio write offset or chunk");
            await output.WriteAsync(bytes);
        }
        internal async Task<Item> FinishAsync()
        {
            var output=_output??throw new InvalidOperationException("Audio transfer closed");
            if(output.Length!=_size)throw new InvalidDataException("Incomplete audio transfer");
            await output.FlushAsync();output.Flush(true);output.Position=0;
            string hash=Digest(await SHA256.HashDataAsync(output));output.Dispose();_output=null;
            var item=new Item(_id,_name,_size,_type,hash);
            await WriteNew(Path.Combine(_stage,"metadata.json"),JsonSerializer.Serialize(item,Wire));
            await VerifyStagedAsync(_stage,item);
            // Always validate the old generation before any replacement. A
            // corrupted selected pointer/file must remain available for review.
            string? priorSelection=null;
            if(!_preserve)
            {
                priorSelection=_store.DirectoryFor(_id);
                if(_id=="selected"&&priorSelection is null&&_store.HasAlarmHistory())
                    throw new InvalidDataException("Missing alarm selection with recovery evidence; explicit recovery required");
                using var old=priorSelection is null?null:await OpenDirectoryAsync(priorSelection,_id);
                if(old is not null)
                {
                    if(old.Info==item)return item;
                    if(!_replace)throw new InvalidDataException("Existing audio identity differs");
                }
            }
            // An already verified generation can be selected again without
            // copying the whole audio file. An archive-only import deliberately
            // does not change the current pointer, even after a mismatch.
            string? existing=_id=="selected"?await _store.FindVerifiedAlarmAsync(item):null;
            if(existing is not null)
            {
                if(!_preserve)await _store.PromoteAlarmAsync(existing,expectedSelection:priorSelection);
                return item;
            }
            string generation=Guid.NewGuid().ToString("N");
            string final=_store.Child(_id=="selected"?"alarm-"+generation:"focus-"+_id);
            Directory.Move(_stage,final);_completed=true;
            if(_id=="selected"&&!_preserve)await _store.PromoteAlarmAsync(generation,expectedSelection:priorSelection);
            return item;
        }
        public void Dispose()
        {
            _output?.Dispose();_output=null;
            if(!_completed&&Directory.Exists(_stage)){RejectLink(_stage);Directory.Delete(_stage,true);}
        }
    }
}
