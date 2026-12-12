using Microsoft.Win32;

namespace MichelsLife;

// Installer language is a process-start snapshot, not a live UI preference.
// The same value initializes the native splash and the WebView bridge.
internal static class WindowsInstallerLanguage
{
    internal static string Normalize(string? value)
    {
        string raw=(value??"").Trim().ToLowerInvariant();
        return raw=="spanish" || raw=="es" || raw.StartsWith("es-",StringComparison.Ordinal)
            || raw.StartsWith("es_",StringComparison.Ordinal) ? "es" : "en";
    }
    internal static string Read()
    {
        try
        {
            using var key=Registry.CurrentUser.OpenSubKey(@"Software\Michel's Life",writable:false);
            return Normalize(key?.GetValue("Language") as string);
        }
        catch(System.Security.SecurityException){return "en";}
        catch(UnauthorizedAccessException){return "en";}
        catch(System.IO.IOException){return "en";}
    }
}
