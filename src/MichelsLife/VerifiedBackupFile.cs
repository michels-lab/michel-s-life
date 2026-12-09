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

    internal static async Task WriteAsync(string destination, string json,bool overwrite=true)
    {
        Validate(json);
        var path = Path.GetFullPath(destination);
        var parent = Path.GetDirectoryName(path) ?? throw new InvalidDataException("Backup path invalid.");
        Directory.CreateDirectory(parent);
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
            File.Move(partial,path,overwrite:overwrite);
        }
        finally { try { File.Delete(partial); } catch { } }
    }
}
