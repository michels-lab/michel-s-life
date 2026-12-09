#!/usr/bin/env python3
from pathlib import Path
import base64,gzip

ROOT=Path(__file__).resolve().parents[1]/'src'/'MichelsLife'
APP_VERSION='3.0.238'
LEGACY_APP_VERSIONS=('3.0.237','3.0.236','3.0.235','3.0.234','3.0.233','3.0.232','3.0.231','3.0.230','3.0.229','3.0.228','3.0.227','3.0.226','3.0.225','3.0.224','3.0.223','3.0.222','3.0.221','3.0.220','3.0.219','3.0.218','3.0.217','3.0.216','3.0.202','3.0.203','3.0.204','3.0.205','3.0.206','3.0.207','3.0.208','3.0.209','3.0.210','3.0.211','3.0.212','3.0.213','3.0.214','3.0.215')
GOOGLE_CLIENT_ID='256320502181-fvfuhkbijecscl1p3g41f8n28cr2541i.apps.googleusercontent.com'
LEGACY_GOOGLE_CLIENT_IDS=(
    '794181282949-v3ufh901g9rlec673qd0kho1karaqacj.apps.googleusercontent.com',
)

for name in ('Program.cs','GoogleCalendarService.cs'):
    packed=ROOT/(name+'.gz.b64')
    if not packed.exists():
        raise SystemExit(f'missing {packed}')
    data=gzip.decompress(base64.b64decode(packed.read_text().strip()))
    text=data.decode('utf-8')
    for old_version in LEGACY_APP_VERSIONS:
        text=text.replace(old_version,APP_VERSION)
    if name=='GoogleCalendarService.cs':
        for old_client_id in LEGACY_GOOGLE_CLIENT_IDS:
            text=text.replace(old_client_id,GOOGLE_CLIENT_ID)
        if GOOGLE_CLIENT_ID not in text:
            raise SystemExit('GoogleCalendarService.cs does not contain the approved Google Desktop OAuth client id')
    stale=[v for v in LEGACY_APP_VERSIONS if v in text]
    if stale:
        raise SystemExit(f'{name} still contains stale app version markers: {stale}')
    if name=='Program.cs' and f'CurrentAppVersion = new("{APP_VERSION}")' not in text:
        raise SystemExit(f'Program.cs missing CurrentAppVersion {APP_VERSION}')
    # v3.0.216 canonicalizes any fixed portable release asset references.
    # Older releases still receive a byte-identical legacy alias from CI so
    # pre-v3.0.216 updaters are not stranded.
    text=text.replace('MichelsLife-v','MichelsLife-Portable-v')

    if name=='Program.cs':
        single_instance_anchor='Application.Run(new MainForm());'
        if text.count(single_instance_anchor)!=1:
            raise SystemExit('Expected exactly one Windows application entry point')
        text=text.replace(single_instance_anchor,'MichelsLife.DesktopShell.RunSingleInstance(() => new MainForm());')
        webview_anchor='            await _webView.EnsureCoreWebView2Async(env);'
        if text.count(webview_anchor)!=1:
            raise SystemExit(f'Program.cs expected exactly one WebView2 initialization anchor, found {text.count(webview_anchor)}')
        language_bridge=r'''
            var installerLanguageRaw = ((Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\\Software\\Michel's Life",
                "Language",
                string.Empty
            ) as string) ?? string.Empty).Trim().ToLowerInvariant();
            var installerLanguage = installerLanguageRaw.StartsWith("spanish") || installerLanguageRaw.StartsWith("es")
                ? "es"
                : "en";
            var installerLanguageJson = System.Text.Json.JsonSerializer.Serialize(installerLanguage);
            var installerLanguageScript =
                $"window.__MICHELSLIFE_INSTALL_LANGUAGE__={installerLanguageJson};" +
                $"window.MichelsLifeI18n&&window.MichelsLifeI18n.applyInstalledLanguage&&window.MichelsLifeI18n.applyInstalledLanguage({installerLanguageJson});";
            await _webView.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(installerLanguageScript);
            await NativeDeviceLanguagePreference.AttachAsync(this, _webView, installerLanguage, NativeVisualProbe.Active ? Path.Combine(Path.GetDirectoryName(NativeVisualProbe.DataDirectory!)!, "synthetic-device-preferences") : DeviceLanguagePreferenceStore.DefaultRoot);
            try
            {
                await _webView.CoreWebView2.ExecuteScriptAsync(installerLanguageScript);
            }
            catch
            {
                // The first document may not exist yet. The document-created script
                // above will apply the installer language on the next navigation.
            }
'''
        desktop_shell='            MichelsLife.DesktopShell.Attach(this, _webView);\n            if (!NativeVisualProbe.Active || NativeVisualProbe.RestartRecovery) await _webView.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(NativeDurableCheckpoint.BootScript);\n            await _webView.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(NativeDeviceAudioBridge.BootScript);\n            NativeDeviceAudioBridge.Attach(this, _webView, NativeVisualProbe.Active ? Path.Combine(Path.GetDirectoryName(NativeVisualProbe.DataDirectory!)!, "synthetic-device-audio") : DeviceAudioRecoveryStore.DefaultRoot);\n'
        text=text.replace(webview_anchor,webview_anchor+desktop_shell+language_bridge)
        if '__MICHELSLIFE_INSTALL_LANGUAGE__' not in text:
            raise SystemExit('Program.cs installer-language bridge injection failed')
        if 'applyInstalledLanguage' not in text or 'ExecuteScriptAsync(installerLanguageScript)' not in text:
            raise SystemExit('Program.cs installer-language bridge is missing the late-document reconciliation path')
        if 'MichelsLife.DesktopShell.Attach(this, _webView);' not in text:
            raise SystemExit('Program.cs desktop shell injection failed')
    if name=='Program.cs':
        text=text.replace('realmichelduarte/michel-s-life-releases','michels-lab/michel-s-life-releases')
    if name=='Program.cs':
        # Keep the original generated host's restore-point/download flow.
        # Only replace release discovery; compile the selector as ordinary C#.
        start='    private async Task<OnlineReleaseInfo> TryGetLatestOnlineReleaseAsync()'
        end='    private async Task<object> DownloadAndPrepareOnlineUpdateAsync('
        if text.count(start)!=1 or text.count(end)!=1:
            raise SystemExit('Windows release discovery anchors changed')
        lo,hi=text.index(start),text.index(end)
        if lo>=hi:
            raise SystemExit('Windows release discovery anchors reversed')
        text=text[:lo]+r'''    private async Task<OnlineReleaseInfo> TryGetLatestOnlineReleaseAsync()
    {
        var info = new OnlineReleaseInfo();
        try
        {
            var candidate = await WindowsReleaseCatalog.DiscoverAsync(UpdateHttp, PublicReleaseRepository, WindowsReleaseCatalog.IsInstalledCopy(Application.ExecutablePath));
            if (candidate is null) { info.Status = "release-has-no-exe"; return info; }
            info.Version = candidate.Version;
            info.DownloadUrl = candidate.DownloadUrl;
            info.ChecksumUrl = candidate.ChecksumUrl;
            info.Notes = candidate.Notes;
            info.ReleasePage = candidate.ReleasePage;
            info.Status = "ready";
        }
        catch (Exception ex)
        {
            info.Status = "offline: " + ex.GetType().Name;
        }
        return info;
    }

'''+text[hi:]
    if name=='Program.cs':
        start='    private async Task<object> DownloadAndPrepareOnlineUpdateAsync('
        end='    private static void ValidateRestorableBackup('
        if text.count(start)!=1 or text.count(end)!=1:
            raise SystemExit('Windows online update download anchors changed')
        lo,hi=text.index(start),text.index(end)
        if lo>=hi:
            raise SystemExit('Windows online update download anchors reversed')
        text=text[:lo]+r'''    private async Task<object> DownloadAndPrepareOnlineUpdateAsync(string backupJson, string downloadUrl, string checksumUrl, string versionText)
    {
        ValidateRestorableBackup(backupJson);
        if (!Version.TryParse((versionText ?? string.Empty).Trim().TrimStart('v', 'V'), out var expectedVersion) ||
            expectedVersion <= CurrentAppVersion)
            throw new InvalidOperationException("The online release version is invalid or is not newer than this build.");
        var candidate = await WindowsReleaseCatalog.DiscoverAsync(UpdateHttp, PublicReleaseRepository, WindowsReleaseCatalog.IsInstalledCopy(Application.ExecutablePath));
        if (candidate is null || candidate.Version != expectedVersion ||
            candidate.DownloadUrl != downloadUrl || candidate.ChecksumUrl != checksumUrl)
            throw new InvalidOperationException("The selected update is no longer the verified stable Windows release. Refresh and retry.");
        string expectedHash;
        using (var req = new HttpRequestMessage(HttpMethod.Get, candidate.ChecksumUrl))
        {
            req.Headers.UserAgent.ParseAdd("MichelsLife/Windows");
            using var res = await UpdateHttp.SendAsync(req);
            res.EnsureSuccessStatusCode();
            var checksumText = await res.Content.ReadAsStringAsync();
            expectedHash = WindowsReleaseCatalog.ParseChecksum(checksumText, candidate.DownloadUrl);
        }
        Directory.CreateDirectory(_updateDir);
        var installed = WindowsReleaseCatalog.IsInstalledCopy(Application.ExecutablePath);
        var target = Path.Combine(_updateDir, installed ? $"MichelsLife-Setup-v{expectedVersion.ToString(3)}.exe" : $"MichelsLife_v{expectedVersion.ToString(3)}_downloaded.exe");
        var partial = Path.Combine(_updateDir, $".ml-update-{Guid.NewGuid():N}.exe");
        try
        {
            using (var req = new HttpRequestMessage(HttpMethod.Get, candidate.DownloadUrl))
            {
                req.Headers.UserAgent.ParseAdd("MichelsLife/Windows");
                using var res = await UpdateHttp.SendAsync(req);
                res.EnsureSuccessStatusCode();
                await using var input = await res.Content.ReadAsStreamAsync();
                await using var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await input.CopyToAsync(output);
            }
            await using (var file = File.OpenRead(partial))
            {
                var actual = Convert.ToHexString(await SHA256.HashDataAsync(file));
                if (!string.Equals(actual, expectedHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The downloaded update failed SHA-256 verification. Update cancelled.");
            }
            var actualVersion = TryGetExecutableVersion(partial);
            if (actualVersion is null || actualVersion.ToString(3) != expectedVersion.ToString(3))
                throw new InvalidDataException("The downloaded executable version does not match the GitHub release tag.");
            File.Move(partial, target, overwrite: true);
            if (!installed) return await PrepareUpdateAsync(backupJson, target);
            await WriteRestorePointAsync(backupJson, "before_update_" + expectedVersion.ToString(3).Replace('.', '_'));
            // Inno Setup owns Program Files/UAC and the existing installation location.
            // No silent flags or automatic elevation of arbitrary local executables.
            using var installer = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = target,
                UseShellExecute = true
            }) ?? throw new InvalidOperationException("Could not open the verified Windows installer.");
            return new { toVersion = expectedVersion.ToString(3), installerLaunched = true };
        }
        finally { try { File.Delete(partial); } catch { } }
    }

'''+text[hi:]
    if name=='Program.cs':
        def replace_once(old,new):
            global text
            if text.count(old)!=1:
                raise SystemExit('Native visual host anchor changed: '+old[:100])
            text=text.replace(old,new)
        replace_once('private static void Main()', 'private static void Main(string[] args)')
        replace_once('        InstallCrashHandlers();', '        if (!NativeVisualProbe.Configure(args)) return;\n        StartupSurface.ConfigureProcessBackground();\n        InstallCrashHandlers();')
        # Keep the approved HTML loading cover; protect only the earlier native
        # window and WebView2 initialization interval (owner issue #251).
        replace_once('    private readonly WebView2 _webView = new();',
                     '    private readonly WebView2 _webView = new();\n    private readonly StartupSurface _startupSurface;')
        replace_once('        _webView.Dock = DockStyle.Fill;\n        Controls.Add(_webView);',
                     '        _webView.Dock = DockStyle.Fill;\n        _webView.DefaultBackgroundColor = BackColor;\n        Controls.Add(_webView);\n        _startupSurface = new StartupSurface(this, _webView);')
        replace_once('    private async Task InitializeWebViewAsync()\n    {\n        try\n        {',
                     '    private async Task InitializeWebViewAsync()\n    {\n        try\n        {\n            _startupSurface.Begin();')
        replace_once(f'            _webView.CoreWebView2.Navigate("https://michelslife.local/index.html?build={APP_VERSION}");',
                     f'            await _startupSurface.NavigateAndRevealAsync("https://michelslife.local/index.html?build={APP_VERSION}");')
        replace_once('            Program.WriteCrashReport(ex, "startup");',
                     '            _startupSurface.Fail();\n            Program.WriteCrashReport(ex, "startup");')
        replace_once('MichelsLife.DesktopShell.RunSingleInstance(() => new MainForm());',
                     'if (NativeVisualProbe.Active) Application.Run(new MainForm());\n        else MichelsLife.DesktopShell.RunSingleInstance(() => new MainForm());')
        replace_once('_appDataDir = Path.Combine(', '_appDataDir = NativeVisualProbe.DataDirectory ?? Path.Combine(')
        replace_once('var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MichelsLife", "Diagnostics");',
                     'var root = NativeVisualProbe.Active ? Path.Combine(NativeVisualProbe.DataDirectory!, "Diagnostics") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MichelsLife", "Diagnostics");')
        replace_once('            MichelsLife.DesktopShell.Attach(this, _webView);',
                     '            if (!NativeVisualProbe.Active) MichelsLife.DesktopShell.Attach(this, _webView);')
        replace_once('            _webView.CoreWebView2.WebMessageReceived += async (_, args) => await HandleWebMessageAsync(args);',
                     '            if (!NativeVisualProbe.Active) _webView.CoreWebView2.WebMessageReceived += async (_, args) => { if (!NativeDurableCheckpoint.IsHint(args) && !NativeDeviceAudioBridge.IsMessage(args) && !NativeDeviceLanguagePreference.IsMessage(args)) await HandleWebMessageAsync(args); };\n            else { NativeVisualProbe.Attach(this, _webView, _startupSurface); _webView.CoreWebView2.WebMessageReceived += async (_, args) => { if (NativeVisualProbe.AllowSyntheticRestorePoint(args, _webView.CoreWebView2, _backupDir)) await HandleWebMessageAsync(args); }; }')
        replace_once('                args.Handled = true;\n                try', '                args.Handled = true;\n                if (NativeVisualProbe.Active) return;\n                try')
        replace_once('        FormClosing += async (_, _) => await AutoBackupOnCloseAsync();',
                     '        FormClosing += async (_, _) => { if (!NativeVisualProbe.Active) await AutoBackupOnCloseAsync(); };')
    if name=='Program.cs':
        replace_once('        foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))',
                     '        foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase).Where(_ => !WindowsReleaseCatalog.IsInstalledCopy(currentExe)))')
        replace_once('                    if (!name.Contains("Michel", StringComparison.OrdinalIgnoreCase) &&\n                        !name.Contains("MichelsLife", StringComparison.OrdinalIgnoreCase))',
                     '                    if (!WindowsReleaseCatalog.IsPortableName(full))')
        replace_once('        string? source = candidatePath;',
                     '        if (WindowsReleaseCatalog.IsInstalledCopy(Application.ExecutablePath))\n            throw new InvalidOperationException("This installed copy must be upgraded with the official Windows Setup. Use the online update or download the official installer.");\n        ValidateRestorableBackup(backupJson);\n        string? source = candidatePath;')
        replace_once('        source = Path.GetFullPath(source);',
                     '        source = Path.GetFullPath(source);\n        if (!WindowsReleaseCatalog.IsPortableName(source) || System.Diagnostics.FileVersionInfo.GetVersionInfo(source).ProductName != "Michel\'s Life")\n            throw new InvalidOperationException("Choose an official Michel\'s Life Portable executable, not Setup.");')
    if name=='Program.cs':
        # The legacy native Ctrl+I path cleared ALL WebView storage, including
        # device credentials. Route it through the same reviewed import as Settings.
        lo=text.index('    private async Task ImportBackupAsync()')
        hi=text.index('    private static void OpenFolder(',lo)
        text=text[:lo]+r'''    private async Task ImportBackupAsync()
    {
        if (_webView.CoreWebView2 == null) return;
        var ready = await _webView.ExecuteScriptAsync("typeof window.MLV202ReleaseReadiness?.importPortable==='function'");
        if (ready != "true")
        {
            MessageBox.Show("Backup safety controls are not ready. Try again after Michel's Life finishes loading.", "Import backup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        await _webView.ExecuteScriptAsync("void window.MLV202ReleaseReadiness.importPortable()");
    }

'''+text[hi:]
        replace_once("const localStorageData = Object.fromEntries(Object.entries(localStorage).filter(([k]) => !String(k).startsWith('michelsLife.internal.')));",
                     "const policy = window.MLVCloudSharedStorageV30216; if (!policy || typeof policy.capture !== 'function') throw new Error('Backup safety policy unavailable'); const localStorageData = policy.capture();")
        replace_once('const localStorageData = Object.fromEntries(Object.entries(localStorage));',
                     "const policy = window.MLVCloudSharedStorageV30216; if (!policy || typeof policy.capture !== 'function') throw new Error('Backup safety policy unavailable'); const localStorageData = policy.capture();")
        replace_once('        await File.WriteAllTextAsync(dialog.FileName, backupJson, Encoding.UTF8);',
                     '        await VerifiedBackupFile.WriteAsync(dialog.FileName, backupJson);')
        replace_once('        await File.WriteAllTextAsync(path, backupJson);',
                     '        await VerifiedBackupFile.WriteAsync(path, backupJson, overwrite:false);\n        if (await File.ReadAllTextAsync(path) != backupJson) throw new IOException("Restore point readback failed.");')
        replace_once('            await File.WriteAllTextAsync(file, backupJson);',
                     '            await VerifiedBackupFile.WriteAsync(file, backupJson);')
    data=text.encode('utf-8')
    (ROOT/name).write_bytes(data)
    print('materialized',name)
