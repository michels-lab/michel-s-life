#!/usr/bin/env python3
from pathlib import Path
import base64,gzip

ROOT=Path(__file__).resolve().parents[1]/'src'/'MichelsLife'
APP_VERSION='3.0.248'
LEGACY_APP_VERSIONS=('3.0.247','3.0.246','3.0.245','3.0.244','3.0.243','3.0.242','3.0.241','3.0.240','3.0.239','3.0.238','3.0.237','3.0.236','3.0.235','3.0.234','3.0.233','3.0.232','3.0.231','3.0.230','3.0.229','3.0.228','3.0.227','3.0.226','3.0.225','3.0.224','3.0.223','3.0.222','3.0.221','3.0.220','3.0.219','3.0.218','3.0.217','3.0.216','3.0.202','3.0.203','3.0.204','3.0.205','3.0.206','3.0.207','3.0.208','3.0.209','3.0.210','3.0.211','3.0.212','3.0.213','3.0.214','3.0.215')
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
            var installerLanguage = _startupSurface.InstallLanguage;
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
        if (!Version.TryParse((versionText ?? string.Empty).Trim().TrimStart('v','V'),out var expectedVersion) ||
            expectedVersion<=CurrentAppVersion)
            throw new InvalidOperationException("The online release version is invalid or not newer.");
        var candidate=await WindowsReleaseCatalog.DiscoverAsync(UpdateHttp,PublicReleaseRepository,WindowsReleaseCatalog.IsInstalledCopy(Application.ExecutablePath));
        if(candidate is null||candidate.Version!=expectedVersion||candidate.DownloadUrl!=downloadUrl||candidate.ChecksumUrl!=checksumUrl)
            throw new InvalidOperationException("The selected update is no longer the verified stable Windows release. Refresh and retry.");
        return await RunVerifiedUpdateAsync(backupJson,candidate,null);
    }

    private async Task<object> RunVerifiedUpdateAsync(string backupJson,WindowsReleaseCatalog.Candidate candidate,string? localSource)
    {
        var lease=WindowsUpdateTransaction.Acquire();
        bool deferred=false;
        try
        {
            ValidateRestorableBackup(backupJson);
            bool installed=WindowsReleaseCatalog.IsInstalledCopy(Application.ExecutablePath);
            if(candidate.Version<=CurrentAppVersion||(installed&&localSource is not null))
                throw new InvalidOperationException("Invalid update route.");
            string hash=await WindowsReleaseCatalog.ReadChecksumAsync(candidate);
            string job=WindowsUpdateTransaction.CreateJob(_updateDir);
            string package=Path.Combine(job,"payload.exe");
            if(localSource is null)
                await WindowsReleaseCatalog.DownloadVerifiedAsync(candidate,package,hash);
            else
                await WindowsUpdateTransaction.CopyVerifiedAsync(localSource,package,hash);
            var actual=TryGetExecutableVersion(package);
            if(actual is null||actual.ToString(3)!=candidate.Version.ToString(3))
                throw new InvalidDataException("Verified executable version does not match the release.");
            // The confirmation payload may be minutes old after a download.
            // Capture the live account-bound board from the native recovery
            // authority rather than accepting that stale copy as current.
            var initial=await ReadUpdateSnapshotAsync();
            string reason="before_update_"+candidate.Version.ToString(3).Replace('.','_');
            await WriteRestorePointAsync(initial.Json,reason);
            if(installed)
            {
                // Interactive Setup must not depend on Restart Manager closing
                // our tray-resident app. Deliver the bridge response first, then
                // verify both checkpoints; launch only at the final safe-exit
                // boundary. A refused checkpoint leaves this app open.
                BeginInvoke(new Action(async()=>{
                    try
                    {
                        await Task.Delay(900);
                        await DesktopShell.WithVerifiedUpdateCheckpointAsync(
                            async()=>await VerifyFinalUpdateSnapshotAsync(initial,reason),
                            exit:true,authorizeExit:async()=>{
                                await VerifyFinalUpdateSnapshotAsync(initial,reason);
                                if(await Task.Run(()=>WindowsUpdateTransaction.HashFile(package))!=hash)
                                    throw new InvalidDataException("Verified Setup changed before launch.");
                                using var installer=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo{
                                    FileName=package,UseShellExecute=true
                                })??throw new InvalidOperationException("Could not open verified Windows Setup.");
                            });
                    }
                    catch(Exception ex)
                    {
                        MessageBox.Show(this,"No se pudo abrir el instalador de forma segura. / Could not safely launch Setup.\n\n"+ex.Message,
                            "Michel’s Life",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                    }
                    finally{lease.Dispose();}
                }));
                deferred=true;
                return new {ready=true,toVersion=candidate.Version.ToString(3),restorePointCreated=true};
            }
            var plan=await WindowsUpdateTransaction.PreparePortableAsync(job,Application.ExecutablePath,hash);
            BeginInvoke(new Action(async()=>{
                try
                {
                    // Deliver the bridge result before the actual application
                    // exit. A failed checkpoint never starts the helper.
                    await Task.Delay(900);
                    int helperPid=0;
                    await DesktopShell.WithVerifiedUpdateCheckpointAsync(async()=>{helperPid=await WindowsUpdateTransaction.StartHelperAsync(job,plan);},
                        exit:true,authorizeExit:async()=>{
                            await VerifyFinalUpdateSnapshotAsync(initial,reason);
                            WindowsUpdateTransaction.AuthorizeHelper(job,helperPid);
                        });
                }
                catch(Exception ex)
                {
                    // A failed final checkpoint or launch must revoke this
                    // exact helper while the original application is alive.
                    // Even if commit was written, cancellation wins before exit.
                    string cancellationWarning="";
                    try{WindowsUpdateTransaction.CancelPreparedJob(job,plan);}
                    catch{cancellationWarning="\n\nNo se pudo confirmar la revocación del actualizador. / Updater cancellation could not be confirmed.";}
                    MessageBox.Show(this,"No se pudo completar la actualización. Se conservaron los archivos. / Update could not complete; files were preserved.\n\n"+ex.Message+cancellationWarning,
                        "Michel’s Life",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                }
                finally{lease.Dispose();}
            }));
            deferred=true;
            return new {ready=true,fromVersion=CurrentAppVersion.ToString(3),toVersion=candidate.Version.ToString(3),
                fileName=Path.GetFileName(new Uri(candidate.DownloadUrl).AbsolutePath),restorePointCreated=true};
        }
        finally{if(!deferred)lease.Dispose();}
    }

    private async Task<(string Scope,string Json)> ReadUpdateSnapshotAsync()
    {
        var core=_webView.CoreWebView2??throw new InvalidOperationException("Recovery is not ready.");
        string flush=await core.ExecuteScriptAsync("(()=>{const j=window.JournalV30189;if(typeof j?.flush!=='function'||typeof j?.hasPending!=='function')return false;j.flush();return !j.hasPending()})()");
        if(flush!="true")throw new InvalidOperationException("Journal must be saved before an update.");
        string raw=await core.ExecuteScriptAsync(NativeDurableCheckpoint.ReadScript);
        using var doc=JsonDocument.Parse(raw);
        if(doc.RootElement.ValueKind!=JsonValueKind.Object)throw new InvalidOperationException("Current account checkpoint unavailable.");
        string scope=doc.RootElement.GetProperty("scope").GetString()??"";
        string json=doc.RootElement.GetProperty("backupJson").GetString()??"";
        _=WindowsRecoveryStore.Scope(scope);WindowsRecoveryStore.Validate(json);
        return (scope,json);
    }
    private async Task VerifyFinalUpdateSnapshotAsync((string Scope,string Json) initial,string reason)
    {
        var latest=await ReadUpdateSnapshotAsync();
        if(latest.Scope!=initial.Scope)throw new InvalidOperationException("La cuenta cambió durante la actualización. / Account changed during the update.");
        if(latest.Json!=initial.Json)await WriteRestorePointAsync(latest.Json,reason+"_final");
        var recheck=await ReadUpdateSnapshotAsync();
        if(recheck!=latest)throw new InvalidOperationException("El tablero cambió durante el respaldo. / Board changed during backup.");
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
        # The old bundle.ready check trusted file existence and artwork count.
        # Keep the storage origin/profile unchanged; rebuild only generated
        # runtime bytes if any extracted member differs from the embedded ZIP.
        start='    private string PrepareBundledAppFolder()'
        end='    private async Task HandleWebMessageAsync('
        if text.count(start)!=1 or text.count(end)!=1 or text.index(start)>=text.index(end):
            raise SystemExit('Runtime bundle integrity host anchors changed')
        text=text[:text.index(start)]+f'''    private string PrepareBundledAppFolder() =>
        RuntimeBundleIntegrity.Prepare(_appDataDir,"{APP_VERSION}",()=>typeof(MainForm).Assembly.GetManifestResourceStream("MichelsLife.AppBundle.zip")
            ?? throw new InvalidOperationException("Embedded Michel's Life visual bundle missing"));


'''+text[text.index(end):]
        # Keep the approved HTML loading cover; protect only the earlier native
        # window and WebView2 initialization interval (owner issue #251).
        replace_once('    private readonly WebView2 _webView = new();',
                     '    private readonly WebView2 _webView = new();\n    private readonly StartupSurface _startupSurface;')
        replace_once('        _webView.Dock = DockStyle.Fill;\n        Controls.Add(_webView);',
                     '        _webView.Dock = DockStyle.Fill;\n        _webView.DefaultBackgroundColor = BackColor;\n        Controls.Add(_webView);\n        _startupSurface = new StartupSurface(this, _webView);')
        replace_once('    private async Task InitializeWebViewAsync()\n    {\n        try\n        {',
                     '    private async Task InitializeWebViewAsync()\n    {\n        try\n        {\n            _startupSurface.Begin();')
        replace_once(f'            _webView.CoreWebView2.Navigate("https://michelslife.local/index.html?build={APP_VERSION}");',
                     f'            await _startupSurface.NavigateAndRevealAsync("https://michelslife.local/index.html?build={APP_VERSION}");\n            if (!NativeVisualProbe.Active) _ = WindowsUpdateTransaction.ConfirmStartupAsync();')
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
        # Replace the complete legacy discovery/install path rather than
        # injecting more checks into the shared .cmd/copy implementation.
        start='    private async Task<object> GetUpdateStatusAsync()'
        end='    private sealed class OnlineReleaseInfo'
        if text.count(start)!=1 or text.count(end)!=1 or text.index(start)>=text.index(end):
            raise SystemExit('Windows local updater anchors changed')
        lo,hi=text.index(start),text.index(end)
        text=text[:lo]+r'''    private async Task<object> GetUpdateStatusAsync()
    {
        var online=await TryGetLatestOnlineReleaseAsync();
        bool newer=online.Version is not null&&online.Version>CurrentAppVersion&&!string.IsNullOrEmpty(online.DownloadUrl);
        string? local=null;
        // A filename and editable PE version resource are not proof of an
        // official download. Only surface a local portable that matches the
        // currently published release digest.
        if(newer&&!WindowsReleaseCatalog.IsInstalledCopy(Application.ExecutablePath))
        {
            try
            {
                string current=Path.GetFullPath(Application.ExecutablePath);
                var candidate=new WindowsReleaseCatalog.Candidate(online.Version!,online.DownloadUrl,online.ChecksumUrl,online.Notes,online.ReleasePage);
                string? digest=null;
                var folders=new[]{Path.GetDirectoryName(current)!,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),_updateDir};
                foreach(string folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if(!Directory.Exists(folder))continue;
                    foreach(string source in Directory.EnumerateFiles(folder,"*.exe").Take(512))
                    {
                        if(string.Equals(Path.GetFullPath(source),current,StringComparison.OrdinalIgnoreCase)||
                            !WindowsReleaseCatalog.IsPortableName(source)||
                            TryGetExecutableVersion(source)?.ToString(3)!=candidate.Version.ToString(3))continue;
                        digest??=await WindowsReleaseCatalog.ReadChecksumAsync(candidate);
                        try{if(await Task.Run(()=>WindowsUpdateTransaction.HashFile(source))==digest){local=source;break;}}catch{}
                    }
                    if(local is not null)break;
                }
            }
            catch{/* The online route remains available; unverified local files do not. */}
        }
        return new {
            currentVersion=CurrentAppVersion.ToString(3),updateAvailable=newer,
            candidateVersion=newer?online.Version!.ToString(3):string.Empty,
            candidatePath=local??string.Empty,candidateFileName=local is null?string.Empty:Path.GetFileName(local),
            scanLocations=new[]{"App folder","Downloads","Michel's Life Updates folder"},
            onlineChannelConfigured=true,onlineAvailable=newer,onlineVersion=online.Version?.ToString(3)??string.Empty,
            onlineDownloadUrl=online.DownloadUrl,onlineChecksumUrl=online.ChecksumUrl,onlineReleaseNotes=online.Notes,
            onlineReleasePage=online.ReleasePage,onlineStatus=online.Status
        };
    }

    private async Task<object> PrepareUpdateAsync(string backupJson,string? candidatePath)
    {
        if(WindowsReleaseCatalog.IsInstalledCopy(Application.ExecutablePath))
            throw new InvalidOperationException("Installed copies must use official Windows Setup.");
        ValidateRestorableBackup(backupJson);
        string? source=candidatePath;
        if(string.IsNullOrWhiteSpace(source))
        {
            using var dialog=new OpenFileDialog{
                Title="Choose official Michel's Life Portable EXE",
                Filter="Michel's Life executable (*.exe)|*.exe",CheckFileExists=true,RestoreDirectory=true,
                InitialDirectory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads")
            };
            if(dialog.ShowDialog(this)!=DialogResult.OK)return new {cancelled=true};
            source=dialog.FileName;
        }
        source=Path.GetFullPath(source);
        if(!File.Exists(source)||!WindowsReleaseCatalog.IsPortableName(source)||
            string.Equals(source,Path.GetFullPath(Application.ExecutablePath),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a different official Michel's Life Portable EXE.");
        var candidate=await WindowsReleaseCatalog.DiscoverAsync(UpdateHttp,PublicReleaseRepository,installed:false);
        if(candidate is null||candidate.Version<=CurrentAppVersion||
            TryGetExecutableVersion(source)?.ToString(3)!=candidate.Version.ToString(3))
            throw new InvalidOperationException("The local file cannot be matched to the current official release. Connect to GitHub or run the separately verified portable manually.");
        return await RunVerifiedUpdateAsync(backupJson,candidate,source);
    }


'''+text[hi:]
        replace_once('        if (!NativeVisualProbe.Configure(args)) return;',
                     '        if (args.Length>0 && args[0]==WindowsUpdateTransaction.HelperArg) {\n            bool completed=WindowsUpdateTransaction.RunHelper(args,out bool reportFailure);\n            Environment.ExitCode=completed?0:1;\n            if(!completed && reportFailure) MessageBox.Show("No se pudo confirmar la actualización. Se conservaron las copias disponibles. No se revierte automáticamente una versión que ya inició porque podría haber actualizado tus datos. / Update could not be confirmed; available copies were retained. A version that already started is not automatically downgraded because it may have migrated your data.","Michel’s Life",MessageBoxButtons.OK,MessageBoxIcon.Warning);\n            return;\n        }\n        WindowsUpdateTransaction.CaptureStartupTicket();\n        if (!NativeVisualProbe.Configure(args)) return;')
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
