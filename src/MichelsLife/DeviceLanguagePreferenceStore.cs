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
    private static void RejectLink(string path)
    {
        if((File.Exists(path)||Directory.Exists(path))&&File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("Language preference path redirected");
    }
    private string PathFor(string name){RejectLink(_root);string path=Path.Combine(_root,name);RejectLink(path);return path;}
    private static string Pack(Preference value)
    {
        if(!Valid(value.InstallBase)||(value.Choice is not null&&!Valid(value.Choice)))
            throw new InvalidDataException("Invalid device language preference");
        return JsonSerializer.Serialize(new {state=new{kind="device-language-v1",installBase=value.InstallBase,choice=value.Choice}});
    }
    internal Preference? Read()
    {
        string path=PathFor("language.json");
        if(!File.Exists(path))return null;
        if(new FileInfo(path).Length>1024)throw new InvalidDataException("Invalid device language preference length");
        using var doc=JsonDocument.Parse(File.ReadAllText(path));var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||root.EnumerateObject().Count()!=1)throw new InvalidDataException("Invalid device language preference envelope");
        var state=root.GetProperty("state");
        if(state.ValueKind!=JsonValueKind.Object||state.EnumerateObject().Count()!=3||
           !new HashSet<string>(new[]{"kind","installBase","choice"},StringComparer.Ordinal).SetEquals(state.EnumerateObject().Select(x=>x.Name))||
           state.GetProperty("kind").GetString()!="device-language-v1")throw new InvalidDataException("Invalid device language preference schema");
        var result=new Preference(state.GetProperty("installBase").GetString()??"",state.GetProperty("choice").GetString());
        _=Pack(result);return result;
    }
    private async Task<Preference> WriteAsync(Preference next,Preference? prior)
    {
        string raw=Pack(next);
        if(next==prior)return next;
        if(prior is not null)
        {
            string old=await File.ReadAllTextAsync(PathFor("language.json"));
            if(Read()!=prior)throw new IOException("Device language changed before rotation");
            await VerifiedBackupFile.RotateAsync(PathFor("language.json"),PathFor("language.previous.json"),raw,old);
        }
        else await VerifiedBackupFile.WriteAsync(PathFor("language.json"),raw,overwrite:false);
        if(Read()!=next)throw new IOException("Device language readback failed");
        return next;
    }
    internal async Task<Preference?> ObserveInstallerAsync(string installBase)
    {
        if(!Valid(installBase))throw new InvalidDataException("Invalid installer language");
        var prior=Read();
        if(prior is null||prior.InstallBase==installBase)return prior;
        // New installer choice supersedes an override made against another
        // base. Do not resurrect the old override if the base changes back.
        return await WriteAsync(new Preference(installBase,null),prior);
    }
    internal async Task<Preference> SaveAsync(string installBase,string choice,bool legacy)
    {
        if(!Valid(installBase)||!Valid(choice))throw new InvalidDataException("Invalid language choice");
        var prior=Read();
        if(prior is not null&&prior.InstallBase!=installBase)throw new InvalidDataException("Installer language changed");
        if(legacy&&prior?.Choice is not null)return prior;
        return await WriteAsync(new Preference(installBase,choice),prior);
    }
}
