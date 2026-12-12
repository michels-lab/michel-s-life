using System;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace MichelsLife;

internal static class InstallerLanguageBootstrap
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        try
        {
            if (!WindowsInstallerLanguage.HasInstallerChoice)
                return;

            var cultureName = WindowsInstallerLanguage.Current=="es" ? "es-MX" : "en-US";
            var culture = CultureInfo.GetCultureInfo(cultureName);

            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;

            var existing = Environment.GetEnvironmentVariable("WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS") ?? string.Empty;
            if (!existing.Contains("--lang=", StringComparison.OrdinalIgnoreCase))
            {
                var combined = string.IsNullOrWhiteSpace(existing)
                    ? $"--lang={cultureName}"
                    : $"{existing.Trim()} --lang={cultureName}";
                Environment.SetEnvironmentVariable("WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS", combined);
            }
        }
        catch
        {
            // Language bootstrap must never prevent Michel's Life from starting.
        }
    }
}
