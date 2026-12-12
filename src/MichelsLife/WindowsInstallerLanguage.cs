using Microsoft.Win32;

namespace MichelsLife;

// Installer language is a process-start snapshot, not a live UI preference.
// The same value initializes the native splash and the WebView bridge.
internal static class WindowsInstallerLanguage
{
    private static readonly Lazy<string?> InstalledValue=new(ReadRaw);
    internal static bool HasInstallerChoice=>!string.IsNullOrWhiteSpace(InstalledValue.Value);
    internal static string Current=>Normalize(InstalledValue.Value);
    internal static string Normalize(string? value)
    {
        string raw=(value??"").Trim().ToLowerInvariant();
        return raw=="spanish" || raw=="es" || raw.StartsWith("es-",StringComparison.Ordinal)
            || raw.StartsWith("es_",StringComparison.Ordinal) ? "es" : "en";
    }
    private static string? ReadRaw()
    {
        if(!OperatingSystem.IsWindows())return null;
        try
        {
            using var key=Registry.CurrentUser.OpenSubKey(@"Software\Michel's Life",writable:false);
            return key?.GetValue("Language") as string;
        }
        catch(System.Security.SecurityException){return null;}
        catch(UnauthorizedAccessException){return null;}
        catch(System.IO.IOException){return null;}
    }
}
