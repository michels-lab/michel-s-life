using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Linq;

namespace MichelsLife;

// Fixed-purpose installed-render diagnostic. No remote debugging, arbitrary JS input,
// user profile, cloud credentials, host bridge, or external navigation in this mode.
internal static class NativeVisualProbe
{
    private static string? _root;
    private static bool _started;
    private static string _lastProbeStage="configured";
    internal static bool RestartRecovery {get;private set;}
    internal static bool StartupOnly {get;private set;}
    private static readonly NativeOnboardingConfirmation Onboarding = new();
    private static bool? _archiveAnswer;
    private static bool _archiveDialogObserved;
    private static bool? _boardDialogAnswer;
    private static string? _boardExpectedFileName;
    private static bool _boardDialogObserved,_boardRestoreAccepted,_boardRequestSeen;
    private static string? _boardSafetyPayload;
    // The ordinary host bridge remains disconnected in the synthetic probe,
    // except for one exact local createRestorePoint request after the expected
    // confirmation. No cloud, updater, account, external URL or arbitrary path.
    internal static bool AllowSyntheticRestorePoint(CoreWebView2WebMessageReceivedEventArgs e,CoreWebView2 core,string backupDir)
    {
        if(!Active||RestartRecovery||!_boardRestoreAccepted||_boardRequestSeen||
            !LocalIndex(e.Source)||!LocalIndex(core.Source))return false;
        try
        {
            string data=Path.GetFullPath(DataDirectory!);
            if(!string.Equals(Path.GetFullPath(core.Environment.UserDataFolder),Path.Combine(data,"WebView2Profile"),StringComparison.OrdinalIgnoreCase)||
               !string.Equals(Path.GetFullPath(backupDir),Path.Combine(data,"Backups"),StringComparison.OrdinalIgnoreCase))return false;
            VerifiedBackupFile.RejectRedirect(backupDir);
            string raw=e.WebMessageAsJson;if(raw.Length>WindowsRecoveryStore.MaxBytes*2)return false;
            using var doc=JsonDocument.Parse(raw);var request=doc.RootElement;
            if(request.ValueKind!=JsonValueKind.Object||request.EnumerateObject().Count()!=4||
               request.GetProperty("channel").GetString()!="michels-life-google-calendar"||
               request.GetProperty("action").GetString()!="createRestorePoint"||
               !System.Text.RegularExpressions.Regex.IsMatch(request.GetProperty("requestId").GetString()??"",@"\Amlv202-[0-9]+-[0-9]+\z"))return false;
            var payload=request.GetProperty("payload");
            if(payload.ValueKind!=JsonValueKind.Object||payload.EnumerateObject().Count()!=2||
               payload.GetProperty("reason").GetString()!="before_portable_import")return false;
            string json=payload.GetProperty("backupJson").GetString()??"";
            VerifiedBackupFile.Validate(json);
            using var backup=JsonDocument.Parse(json);
            if(backup.RootElement.GetProperty("app").GetString()!="Michel's Life"||
               backup.RootElement.GetProperty("state").GetProperty("missions").ValueKind!=JsonValueKind.Array)return false;
            _boardSafetyPayload=json;_boardRequestSeen=true;return true;
        }
        catch{return false;}
    }
    private static bool LocalIndex(string? url)=>Uri.TryCreate(url,UriKind.Absolute,out var u)&&Local(url!)&&u.AbsolutePath=="/index.html";
    internal static bool Active => _root is not null;
    internal static string? DataDirectory => _root is null ? null : Path.Combine(_root, "synthetic-profile");

    internal static bool Configure(string[] args)
    {
        bool initial=args.Contains("--native-visual-probe",StringComparer.Ordinal);
        bool restart=args.Contains("--native-recovery-restart-probe",StringComparer.Ordinal);
        bool startupOnly=args.Contains("--native-startup-brand-probe",StringComparer.Ordinal);
        if(!initial&&!restart&&!startupOnly)return true;
        Environment.ExitCode = 1;
        try
        {
            if (args.Length != 2 || (initial?1:0)+(restart?1:0)+(startupOnly?1:0)!=1 ||
                args[0]!=(restart?"--native-recovery-restart-probe":startupOnly?"--native-startup-brand-probe":"--native-visual-probe") ||
                Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true" ||
                Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted")
                return false;
            var temp = Environment.GetEnvironmentVariable("RUNNER_TEMP") ?? throw new InvalidOperationException();
            var parent = Path.GetFullPath(temp).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var root = Path.GetFullPath(args[1]);
            if (!root.StartsWith(parent, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(Path.GetDirectoryName(root)?.TrimEnd(Path.DirectorySeparatorChar),
                    parent.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase) ||
                !System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(root),@"\Amlv-native-probe-[a-f0-9]{32}\z"))return false;
            if(restart)
            {
                if(!Directory.Exists(root)||File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint))return false;
                string data=Path.Combine(root,"synthetic-profile");
                if(!Directory.Exists(data)||File.GetAttributes(data).HasFlag(FileAttributes.ReparsePoint)||
                    Directory.Exists(Path.Combine(data,"WebView2Profile"))||File.Exists(Path.Combine(data,"WebView2Profile")))return false;
                string resultPath=Path.Combine(root,"probe-result.json");
                if(!File.Exists(resultPath)||File.GetAttributes(resultPath).HasFlag(FileAttributes.ReparsePoint)||
                    new FileInfo(resultPath).Length>1024*1024||
                    File.Exists(Path.Combine(root,"restart-result.json")))return false;
                using var previous=JsonDocument.Parse(File.ReadAllText(resultPath));
                if(previous.RootElement.GetProperty("status").GetString()!="PASS"||
                    previous.RootElement.GetProperty("pid").GetInt32()==Environment.ProcessId||
                    previous.RootElement.GetProperty("recovery_profile").GetString()!="synthetic-profile/WebView2Profile"||
                    !previous.RootElement.GetProperty("checks").EnumerateArray().Any(x=>x.GetString()=="native-recovery-verified-staging-before-interruption"))return false;
                string receipt=Path.Combine(root,"interruption-proof.json");
                if(!File.Exists(receipt)||File.GetAttributes(receipt).HasFlag(FileAttributes.ReparsePoint)||new FileInfo(receipt).Length>1024)return false;
                using var interrupted=JsonDocument.Parse(File.ReadAllText(receipt));
                if(interrupted.RootElement.GetProperty("pid").GetInt32()!=previous.RootElement.GetProperty("pid").GetInt32()||
                    !interrupted.RootElement.GetProperty("forced_termination").GetBoolean())return false;
                RestartRecovery=true;
            }
            else
            {
                if(Directory.Exists(root)||File.Exists(root))return false;
                Directory.CreateDirectory(root);
            }
            StartupOnly=startupOnly;
            _root = root;
            WriteProbeStage(restart?"restart-configured":"configured");
            return true;
        }
        catch { return false; }
    }

    // Only fixed synthetic stage names, PID and clock; never DOM, dialogs or payloads.
    // Atomic replacement makes timeout evidence readable even if the process dies.
    private static void WriteProbeStage(string stage)
    {
        if(!Active||!System.Text.RegularExpressions.Regex.IsMatch(stage,@"\A[a-z0-9-]{1,64}\z"))
            throw new InvalidOperationException("Invalid synthetic probe stage");
        _lastProbeStage=stage;
        string pending=Path.Combine(_root!,"probe-stage.pending"),published=Path.Combine(_root!,"probe-stage.json");
        File.WriteAllText(pending,JsonSerializer.Serialize(new {schema="michelslife-native-probe-stage-v1",pid=Environment.ProcessId,stage,updated_utc=DateTime.UtcNow}));
        File.Move(pending,published,overwrite:true);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmFlush();
    internal static int StartupCompactDpi {get;private set;}

    internal static void CaptureStartupCover(Control cover)
    {
        if(!Active||RestartRecovery)return;
        if(!cover.Visible||cover.ClientSize.Width<300||cover.ClientSize.Height<200)
            throw new InvalidOperationException("Native startup cover is not visibly capturable");
        var form=cover.FindForm()??throw new InvalidOperationException("Startup cover has no owning form");
        var initialSize=cover.ClientSize;
        var state=form.WindowState;
        var bounds=state==FormWindowState.Normal?form.Bounds:form.RestoreBounds;
        var work=Screen.FromControl(form).WorkingArea;

        void Capture(string file)
        {
            cover.BringToFront();cover.Invalidate();cover.Update();
            if(DwmFlush()!=0)throw new InvalidOperationException("Native startup compositor did not synchronize");
            var point=cover.PointToScreen(System.Drawing.Point.Empty);
            var area=new System.Drawing.Rectangle(point,cover.ClientSize);
            if(!Screen.FromControl(form).Bounds.Contains(area))
                throw new InvalidOperationException("Native startup capture outside actual display");
            using var bitmap=new System.Drawing.Bitmap(cover.ClientSize.Width,cover.ClientSize.Height);
            using(var graphics=System.Drawing.Graphics.FromImage(bitmap))
                graphics.CopyFromScreen(point,System.Drawing.Point.Empty,bitmap.Size);
            bitmap.Save(Path.Combine(_root!,file),System.Drawing.Imaging.ImageFormat.Png);
        }
        Capture("windows-startup-brand.png");
        // Only the hosted isolated probe resizes. The actual production startup
        // never changes its window size or delays readiness for a screenshot.
        try
        {
            var min=form.MinimumSize;var max=form.MaximumSize;
            var compact=NativeAboutEvidence.ChooseWindow(work.Width,work.Height,min.Width,min.Height,max.Width,max.Height,true);
            form.WindowState=FormWindowState.Normal;
            int w=Math.Min(compact.Width,Math.Max(min.Width,form.Width-100));
            int h=Math.Min(compact.Height,Math.Max(min.Height,form.Height-100));
            form.SetBounds(work.Left,work.Top,w,h);
            form.PerformLayout();
            if(!NativeAboutEvidence.DistinctViewports(initialSize.Width,initialSize.Height,cover.ClientSize.Width,cover.ClientSize.Height))
                throw new InvalidOperationException("Startup probe did not reach a distinct compact native viewport");
            StartupCompactDpi=cover.DeviceDpi;
            Capture("windows-startup-brand-compact.png");
        }
        finally
        {
            form.WindowState=FormWindowState.Normal;
            form.Bounds=bounds;form.WindowState=state;form.PerformLayout();
            cover.Invalidate();cover.Update();
        }
    }

    private static bool Local(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) &&
        u.Scheme == "https" && u.Host == "michelslife.local" && u.IsDefaultPort && string.IsNullOrEmpty(u.UserInfo);

    internal static void Attach(Form form, WebView2 web, StartupSurface startup)
    {
        if (!Active) throw new InvalidOperationException();
        WriteProbeStage(RestartRecovery?"restart-attached":"attached");
        var core = web.CoreWebView2;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreDefaultScriptDialogsEnabled = false;
        core.ScriptDialogOpening += (_, e) =>
        {
            if(_archiveAnswer.HasValue&&!_archiveDialogObserved&&
                e.Kind==CoreWebView2ScriptDialogKind.Confirm&&
                (e.Message=="Restore the selected sound? Current audio copies will be retained."||
                 e.Message=="¿Recuperar el sonido seleccionado? Se conservarán las copias actuales."))
            {
                _archiveDialogObserved=true;
                bool accept=_archiveAnswer.Value;_archiveAnswer=null;
                if(accept)e.Accept();
                return;
            }
            if(_boardDialogAnswer.HasValue&&!_boardDialogObserved&&e.Kind==CoreWebView2ScriptDialogKind.Confirm&&
                _boardExpectedFileName is not null&&
                (e.Message==$"Import {_boardExpectedFileName}? The current state will be saved first."||
                 e.Message==$"¿Importar {_boardExpectedFileName}? Primero se guardará el estado actual."))
            {
                _boardDialogObserved=true;_boardRestoreAccepted=_boardDialogAnswer.Value;_boardDialogAnswer=null;
                if(_boardRestoreAccepted)e.Accept();
                return;
            }
            if (Onboarding.Observe(e.Kind == CoreWebView2ScriptDialogKind.Confirm, e.Message))
                e.Accept();
        };
        // about:blank is an isolated, inert document for the synthetic profile
        // cleaning test; no external origins are allowed.
        core.NavigationStarting += (_, e) => { if (!Local(e.Uri)&&e.Uri!="about:blank") e.Cancel = true; };
        core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (_, e) =>
        {
            if (!Local(e.Request.Uri) && Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var u)
                && (u.Scheme == "http" || u.Scheme == "https"))
                e.Response = core.Environment.CreateWebResourceResponse(new MemoryStream(), 403, "Probe isolation", "");
        };
        core.PermissionRequested += (_, e) => { e.State = CoreWebView2PermissionState.Deny; e.Handled = true; };
        core.NavigationCompleted += async (_, e) =>
        {
            if (_started) return;
            _started = true;
            if(RestartRecovery)await RunRestartRecoveryAsync(form,web,startup,e.IsSuccess);
            else if(StartupOnly)await RunStartupOnlyAsync(form,web,startup,e.IsSuccess);
            else await RunAsync(form, web, startup, e.IsSuccess);
        };
    }

    private static async Task RunStartupOnlyAsync(Form form,WebView2 web,StartupSurface startup,bool navigationSucceeded)
    {
        string status="FAIL",error="";
        try
        {
            var core=web.CoreWebView2;
            if(!navigationSucceeded||!LocalIndex(core.Source)||
                !string.Equals(Path.GetFullPath(core.Environment.UserDataFolder),Path.Combine(DataDirectory!,"WebView2Profile"),StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Startup-only profile isolation failed");
            if(!await startup.Ready.WaitAsync(TimeSpan.FromSeconds(85))||!startup.Passed)
                throw new InvalidOperationException("Startup-only native readiness failed");
            await Require(core,"window.__MICHELSLIFE_INSTALL_LANGUAGE__==="+JsonSerializer.Serialize(startup.InstallLanguage),"Installer language bridge disagrees with native startup");
            status="PASS";Environment.ExitCode=0;
        }
        catch(Exception ex){error=ex.GetType().Name+": "+ex.Message;}
        finally
        {
            File.WriteAllText(Path.Combine(_root!,"startup-only-result.json"),JsonSerializer.Serialize(new {status,error,pid=Environment.ProcessId,startup_metrics=startup.Evidence}));
            form.BeginInvoke(new Action(form.Close));
        }
    }

    private static async Task<bool> Eval(CoreWebView2 core, string script) =>
        (await core.ExecuteScriptAsync(script)) == "true";

    private static async Task Require(CoreWebView2 core, string script, string label, int seconds = 30)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        do
        {
            if (!Local(core.Source)) throw new InvalidOperationException("Probe origin changed");
            if (await Eval(core, script)) return;
            await Task.Delay(300);
        } while (DateTime.UtcNow < deadline);
        throw new InvalidOperationException(label);
    }

    private static async Task ClickVisible(CoreWebView2 core, string selector, string label)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (!Local(core.Source)) throw new InvalidOperationException("Probe origin changed");
            var json = await core.ExecuteScriptAsync(NativeAboutEvidence.HitTestScript(selector));
            using var point = JsonDocument.Parse(json);
            if (point.RootElement.ValueKind == JsonValueKind.Object)
            {
                var x=point.RootElement.GetProperty("x").GetDouble();
                var y=point.RootElement.GetProperty("y").GetDouble();
                await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                    JsonSerializer.Serialize(new {type="mousePressed", x, y, button="left", buttons=1, clickCount=1}));
                await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                    JsonSerializer.Serialize(new {type="mouseReleased", x, y, button="left", buttons=0, clickCount=1}));
                return;
            }
            await Task.Delay(300);
        }
        throw new InvalidOperationException(label);
    }

    // Unlike the general navigation helper, this never scrolls a control
    // into view. Its verdict is the actual current native viewport/hit test.
    private static async Task ClickAlarmWithoutScroll(CoreWebView2 core,string selector)
    {
        if(!Local(core.Source))throw new InvalidOperationException("Alarm layout probe origin changed");
        string script="""
            (()=>{const b=document.querySelector(__SELECTOR__),r=b?.getBoundingClientRect();
              if(!b||b.disabled||!r||r.width<1||r.height<1||r.left<0||r.top<0||
                 r.right>innerWidth+1||r.bottom>innerHeight+1)return null;
              const x=r.left+r.width/2,y=r.top+r.height/2;
              return b.contains(document.elementFromPoint(x,y))?{x,y}:null;})()
            """.Replace("__SELECTOR__",JsonSerializer.Serialize(selector),StringComparison.Ordinal);
        using var point=JsonDocument.Parse(await core.ExecuteScriptAsync(script));
        if(point.RootElement.ValueKind!=JsonValueKind.Object)
            throw new InvalidOperationException("Alarm control outside current viewport: "+selector);
        double x=point.RootElement.GetProperty("x").GetDouble(),y=point.RootElement.GetProperty("y").GetDouble();
        await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new {type="mousePressed",x,y,button="left",buttons=1,clickCount=1}));
        await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new {type="mouseReleased",x,y,button="left",buttons=0,clickCount=1}));
    }
    private static async Task ExerciseAlarmNoScrollAsync(CoreWebView2 core,string viewport,List<string> checks)
    {
        // Only the disposable synthetic native profile is used. Restore the
        // exact pre-probe schedule, and never change production user data.
        const string key="michelsLife.alarms.v1";
        string originalRaw=await core.ExecuteScriptAsync("localStorage.getItem('"+key+"')");
        using var original=JsonDocument.Parse(originalRaw);
        string? saved=original.RootElement.ValueKind==JsonValueKind.Null?null:original.RootElement.GetString();
        async Task Fits(string host,string[] selectors,string reason)
        {
            string script="""
                (()=>{const host=document.querySelector(__HOST__),panel=host?.querySelector('.mlv-alarm-panel,.scene');
                  if(!host||host.hidden||!panel||host.scrollHeight>host.clientHeight+1||host.scrollWidth>host.clientWidth+1||
                     panel.scrollHeight>panel.clientHeight+1)return false;
                  return __SELECTORS__.every(sel=>{const e=document.querySelector(sel),r=e?.getBoundingClientRect();
                    return !!r&&r.width>0&&r.height>0&&r.left>=0&&r.top>=0&&r.right<=innerWidth+1&&r.bottom<=innerHeight+1&&
                       getComputedStyle(e).visibility==='visible'&&e.contains(document.elementFromPoint(r.left+r.width/2,r.top+r.height/2));});
                })()
                """.Replace("__HOST__",JsonSerializer.Serialize(host),StringComparison.Ordinal)
                    .Replace("__SELECTORS__",JsonSerializer.Serialize(selectors),StringComparison.Ordinal);
            await Require(core,script,reason,8);
        }
        try
        {
            if(!await Eval(core,"""
                (()=>{const api=window.MichelsLifeAlarms;if(!api)return false;
                  localStorage.setItem('michelsLife.alarms.v1',JSON.stringify([{id:'synthetic_alarm_layout',label:'Synthetic alarm layout',time:'23:59',repeat:'daily',date:'',days:[],sound:'soft',enabled:false}]));
                  api.read();return api.open()===true;})()
                """))throw new InvalidOperationException("Native alarm layout fixture unavailable");
            // open() preserves the draft; the wide pass leaves Weekly selected.
            // Explicitly exercise each recurrence rather than expecting a hidden
            // Once-only field in the next viewport.
            async Task SelectRepeat(string mode)
            {
                string script="(()=>{const s=document.querySelector('#mlv-alarm-repeat');s.value="+
                    JsonSerializer.Serialize(mode)+";s.dispatchEvent(new Event('change',{bubbles:true}));return s.value==="+
                    JsonSerializer.Serialize(mode)+";})()";
                if(!await Eval(core,script))throw new InvalidOperationException("Native alarm recurrence fixture unavailable: "+mode);
            }
            string[] common={"#mlv-alarm-close","#mlv-alarm-name","#mlv-alarm-time","#mlv-alarm-repeat","#mlv-alarm-sound","#mlv-alarm-preview","#mlv-alarm-save","[data-quick-minutes='120']"};
            await SelectRepeat("once");
            await Require(core,"!document.getElementById('mlv-alarm-date-wrap').hidden&&document.getElementById('mlv-alarm-days-wrap').hidden","Native once recurrence visibility incorrect",8);
            await Fits("#mlv-alarm-screen",common.Concat(new[]{"#mlv-alarm-date"}).ToArray(),"Native once schedule needs scrolling: "+viewport);
            await ClickAlarmWithoutScroll(core,"[data-quick-minutes='120']");
            await Fits("#mlv-alarm-screen",common.Concat(new[]{"#mlv-alarm-date","#mlv-alarm-quick-pending","#mlv-alarm-quick-cancel"}).ToArray(),"Native active quick controls need scrolling: "+viewport);
            await ClickAlarmWithoutScroll(core,"#mlv-alarm-quick-cancel");
            await Require(core,"window.MichelsLifeAlarms.quickRecords().length===0","Native quick cancellation failed",8);
            await SelectRepeat("daily");
            await Require(core,"document.getElementById('mlv-alarm-date-wrap').hidden&&document.getElementById('mlv-alarm-days-wrap').hidden","Native daily recurrence visibility incorrect",8);
            await Fits("#mlv-alarm-screen",common,"Native daily schedule needs scrolling: "+viewport);
            foreach(string mode in new[]{"weekdays","weekends"})
            {
                await SelectRepeat(mode);
                await Require(core,"document.getElementById('mlv-alarm-date-wrap').hidden&&document.getElementById('mlv-alarm-days-wrap').hidden","Native preset recurrence visibility incorrect",8);
                await Fits("#mlv-alarm-screen",common,"Native "+mode+" schedule needs scrolling: "+viewport);
            }
            await SelectRepeat("weekly");
            await Require(core,"document.getElementById('mlv-alarm-date-wrap').hidden&&!document.getElementById('mlv-alarm-days-wrap').hidden","Native weekly recurrence visibility incorrect",8);
            string[] weekly=common.Concat(Enumerable.Range(1,7).Select(i=>"#mlv-alarm-days-wrap .mlv-alarm-days label:nth-child("+i+") input")).ToArray();
            await Fits("#mlv-alarm-screen",weekly,"Native weekly alarm needs scrolling: "+viewport);
            await ClickAlarmWithoutScroll(core,"#mlv-alarm-close");
            await Require(core,"window.MichelsLifeAlarms.open()===true&&document.getElementById('mlv-alarm-repeat').value==='weekly'&&document.getElementById('mlv-alarm-date-wrap').hidden","Native reopen lost weekly draft",8);
            await Fits("#mlv-alarm-screen",weekly,"Native reopened weekly alarm needs scrolling: "+viewport);
            await ClickAlarmWithoutScroll(core,"[data-alarm-page=audio]");
            await Fits("#mlv-alarm-screen",new[]{"#mlv-alarm-custom-file","#mlv-alarm-preview","#mlv-alarm-audio-return"},"Native personal audio needs scrolling");
            await ClickAlarmWithoutScroll(core,"#mlv-alarm-audio-return");
            await ClickAlarmWithoutScroll(core,"[data-alarm-page=list]");
            await Fits("#mlv-alarm-screen",new[]{"#mlv-alarm-list .edit","#mlv-alarm-list .remove","#mlv-alarm-close"},"Native saved alarm list needs scrolling");
            if(!await Eval(core,"window.MichelsLifeAlarms.ringAlarm('synthetic_alarm_layout',{notify:false})===true"))
                throw new InvalidOperationException("Native ringing fixture unavailable");
            await Fits("#mlv-alarm-ring",new[]{"#mlv-alarm-ring-clock","#mlv-alarm-ring-label","[data-ring-dismiss]","[data-ring-snooze]"},"Native active alarm needs scrolling");
            await ClickAlarmWithoutScroll(core,"[data-ring-dismiss]");
            await Require(core,"document.getElementById('mlv-alarm-ring').hidden===true","Native stop alarm did not dismiss",8);
            checks.Add("native-alarm-schedule-list-audio-stop-without-scroll-"+viewport);
        }
        finally
        {
            await core.ExecuteScriptAsync("(()=>{const a=window.MichelsLifeAlarms;a.dismissRing(false);a.close();"+
                (saved is null?"localStorage.removeItem('"+key+"');":"localStorage.setItem('"+key+"',"+JsonSerializer.Serialize(saved)+");")+
                "a.read();return true;})()");
        }
    }

    // Real installed WebView2 data removal, not a mock, performed only in the
    // explicitly generated disposable native-probe profile. The ordinary
    // production host bridge remains disabled here; the confirmed import UI is
    // covered independently by the existing transactional browser regression.
    // Synthetic WAVs deliberately exceed a transport chunk. Exercise the
    // same import/migration/restore APIs and real IndexedDB used in production.
    private static async Task ExerciseDeviceAudioAsync(CoreWebView2 core,bool seed)
    {
        await Require(core,"!!window.MLVNativeDeviceAudio&&!!window.MichelsLifeFocusAudio&&typeof window.MichelsLifeAlarms?.readCustomAudio==='function'","Native audio recovery API unavailable",45);
        string script="""
            (()=>{window.__mlvSyntheticAudioProof='pending';
            (async()=>{
              const make=(name,variant)=>{
                const bytes=new Uint8Array(300044),v=new DataView(bytes.buffer);
                for(const [offset,text] of [[0,'RIFF'],[8,'WAVE'],[12,'fmt '],[36,'data']])
                  for(let i=0;i<text.length;i++)bytes[offset+i]=text.charCodeAt(i);
                v.setUint32(4,bytes.length-8,true);v.setUint32(16,16,true);v.setUint16(20,1,true);
                v.setUint16(22,1,true);v.setUint32(24,22050,true);v.setUint32(28,44100,true);
                v.setUint16(32,2,true);v.setUint16(34,16,true);v.setUint32(40,bytes.length-44,true);
                for(let i=44;i<bytes.length;i++)bytes[i]=(i*variant)%251;
                return new File([bytes],name,{type:'audio/wav'});
              };
              const equal=async(a,b)=>a&&a.size===300044&&a.type==='audio/wav'&&
                new Uint8Array(await crypto.subtle.digest('SHA-256',await a.arrayBuffer())).every((x,i)=>x===b[i]);
              const digest=async(file)=>new Uint8Array(await crypto.subtle.digest('SHA-256',await file.arrayBuffer()));
              const open=name=>new Promise((resolve,reject)=>{const r=indexedDB.open(name,1);r.onsuccess=()=>resolve(r.result);r.onerror=()=>reject(r.error);});
              const write=(db,stores,fn)=>new Promise((resolve,reject)=>{
                const tx=db.transaction(stores,'readwrite');tx.oncomplete=resolve;tx.onerror=()=>reject(tx.error);tx.onabort=()=>reject(Error('fixture aborted'));fn(tx);
              });
              const read=(db,store,key)=>new Promise((resolve,reject)=>{const r=key===undefined?db.transaction(store).objectStore(store).getAll():db.transaction(store).objectStore(store).get(key);r.onsuccess=()=>resolve(r.result);r.onerror=()=>reject(r.error);});
              const focus=window.MichelsLifeFocusAudio,alarms=window.MichelsLifeAlarms;
              const legacy=make('Synthetic legacy Focus.wav',3),imported=make('Synthetic imported Focus.wav',5),
                oldAlarm=make('Synthetic legacy alarm.wav',7),newAlarm=make('Synthetic replacement alarm.wav',9);
              const legacyId='my_0123456789abcdef0123456789abcdef';
              if(seed){
                if(!await focus.loadPersonalTracks())throw Error('initial Focus load failed');
                await alarms.recoverCustomAudio();
                const f=await open('michelsLife.focus.personalAudio.v1'),a=await open('michelsLife.personalAlarmAudio.v1');
                try{
                  await write(f,['tracks','blobs'],tx=>{
                    tx.objectStore('tracks').add({id:legacyId,name:legacy.name,size:legacy.size,type:legacy.type});
                    tx.objectStore('blobs').add(legacy,legacyId);
                  });
                  await write(a,['audio'],tx=>tx.objectStore('audio').add({blob:oldAlarm,name:oldAlarm.name},'selected'));
                }finally{f.close();a.close();}
                if(!await focus.loadPersonalTracks()||!(await alarms.recoverCustomAudio()))throw Error('legacy audio migration failed');
                if(!await focus.importPersonalTracks([imported])||!await alarms.importCustomAudio(newAlarm))throw Error('audio import failed');
              }
              if(!await focus.loadPersonalTracks())throw Error('Focus recovery failed');
              const selected=await alarms.readCustomAudio();
              if(selected?.name!==newAlarm.name||!await equal(selected.blob,await digest(newAlarm)))throw Error('alarm audio mismatch');
              const db=await open('michelsLife.focus.personalAudio.v1');
              try{
                const rows=await read(db,'tracks'),expected=[legacy,imported];
                if(rows.length!==2)throw Error('Focus duplicate or missing track');
                for(const file of expected){
                  const item=rows.find(x=>x.name===file.name);
                  if(!item||item.size!==file.size||item.type!==file.type||
                    (file===legacy&&item.id!==legacyId)||!await equal(await read(db,'blobs',item.id),await digest(file)))throw Error('Focus audio bytes or identity mismatch');
                }
              }finally{db.close();}
              // Native originals and IDB copies deliberately share metadata;
              // mutate only the isolated fixture's bytes, then check both
              // recovery controllers detect divergence without replacing them.
              if(seed){
                const alteredTrack=make(legacy.name,11),alteredAlarm=make(newAlarm.name,13);
                const f=await open('michelsLife.focus.personalAudio.v1'),a=await open('michelsLife.personalAlarmAudio.v1');
                try{
                  await write(f,['blobs'],tx=>tx.objectStore('blobs').put(alteredTrack,legacyId));
                  await write(a,['audio'],tx=>tx.objectStore('audio').put({blob:alteredAlarm,name:newAlarm.name},'selected'));
                  if(await focus.loadPersonalTracks())throw Error('same-metadata Focus conflict silently accepted');
                  let rejected=false;try{await alarms.recoverCustomAudio();}catch(_){rejected=true;}
                  if(!rejected)throw Error('same-metadata alarm conflict silently accepted');
                  const localTrack=await read(f,'blobs',legacyId),localAlarm=await alarms.readCustomAudio();
                  if(!await equal(localTrack,await digest(alteredTrack))||!await equal(localAlarm.blob,await digest(alteredAlarm)))throw Error('local conflict overwritten');
                  const nativeTrack=await window.MLVNativeDeviceAudio.get(legacyId),nativeAlarm=await window.MLVNativeDeviceAudio.get('selected');
                  if(!await equal(nativeTrack.blob,await digest(legacy))||!await equal(nativeAlarm.blob,await digest(newAlarm)))throw Error('native conflict overwritten');
                }finally{
                  // Reset only synthetic test fixture bytes so later recovery
                  // and restart probes can exercise the original exact copies.
                  await write(f,['blobs'],tx=>tx.objectStore('blobs').put(legacy,legacyId));
                  await write(a,['audio'],tx=>tx.objectStore('audio').put({blob:newAlarm,name:newAlarm.name},'selected'));
                  f.close();a.close();
                }
                if(!await focus.loadPersonalTracks()||!await alarms.recoverCustomAudio())throw Error('verified fixture did not reconcile again');
              }
              const native=await window.MLVNativeDeviceAudio.list();
              if(native.length!==3||native.filter(x=>x.id==='selected').length!==1)throw Error('Native audio identity mismatch');
              window.__mlvSyntheticAudioProof='pass';
            })().catch(()=>{window.__mlvSyntheticAudioProof='fail';});return true;})()
            """;
        // Full digest comparison is against synthetic fixture bytes only.
        script=script.Replace("if(seed){","if("+(seed?"true":"false")+"){");
        if(!await Eval(core,script))throw new InvalidOperationException("Native audio fixture did not start");
        await Require(core,"window.__mlvSyntheticAudioProof!=='pending'","Native audio transfer timed out",90);
        await Require(core,"window.__mlvSyntheticAudioProof==='pass'","Native audio migration/import/recovery failed",1);
    }

    private static async Task VerifyDeviceLanguageAsync(CoreWebView2 core,string root,bool seed)
    {
        var store=new DeviceLanguagePreferenceStore(Path.Combine(root,"synthetic-device-preferences"));
        string baseValue=JsonSerializer.Deserialize<string>(await core.ExecuteScriptAsync("window.__MICHELSLIFE_INSTALL_LANGUAGE__"))??"";
        if(!DeviceLanguagePreferenceStore.Valid(baseValue))throw new InvalidOperationException("Synthetic installer language missing");
        string expected=baseValue=="en"?"es":"en";
        if(seed)
        {
            await Require(core,"typeof window.__MLVDeviceLanguageChanged==='function'&&!!window.MichelsLifeI18n","Native language preference bridge missing");
            await core.ExecuteScriptAsync("window.MichelsLifeI18n.setLanguage("+JsonSerializer.Serialize(expected)+",{userInitiated:true})");
            var deadline=DateTime.UtcNow.AddSeconds(15);
            while(DateTime.UtcNow<deadline&&store.Read()!=new DeviceLanguagePreferenceStore.Preference(baseValue,expected))await Task.Delay(100);
        }
        if(store.Read()!=new DeviceLanguagePreferenceStore.Preference(baseValue,expected))
            throw new InvalidOperationException("Native explicit language preference missing");
        await Require(core,"window.MichelsLifeI18n?.language==="+JsonSerializer.Serialize(expected)+
            "&&localStorage.getItem('michelsLife.language.userOverrideBase.v1')==="+JsonSerializer.Serialize(baseValue),
            "Device language override not applied after profile loss");
    }

    // The hosted probe must not depend on whichever app happens to have desktop
    // focus. Drive only a uniquely identified, visible, owned UI-thread modal.
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd,out uint processId);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd,StringBuilder value,int count);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd,StringBuilder value,int count);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window,uint command);
    [DllImport("user32.dll")] private static extern int GetDlgCtrlID(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window,uint flags);
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindowEnabled(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr SetActiveWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr SetFocus(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetFocus();
    // Send character input to the verified edit control, allowing the modern
    // common dialog to receive its normal change notifications.

    private static IntPtr OwnedProbeDialog(IntPtr owner,params string[] titles)
    {
        if(!Active||RestartRecovery||owner==IntPtr.Zero||titles.Length==0)return IntPtr.Zero;
        uint thread=GetCurrentThreadId();
        if(GetWindowThreadProcessId(owner,out uint ownerPid)!=thread||ownerPid!=(uint)Environment.ProcessId)return IntPtr.Zero;
        var matches=new List<IntPtr>();
        EnumThreadWindows(thread,(h,_)=>{
            if(!IsWindowVisible(h)||GetWindow(h,4)!=owner||
               GetWindowThreadProcessId(h,out uint pid)!=thread||pid!=(uint)Environment.ProcessId)return true;
            var title=new StringBuilder(128);var kind=new StringBuilder(64);
            GetWindowText(h,title,title.Capacity);GetClassName(h,kind,kind.Capacity);
            if(kind.ToString()=="#32770"&&titles.Contains(title.ToString(),StringComparer.Ordinal))matches.Add(h);
            return true;
        },IntPtr.Zero);
        return matches.Count==1?matches[0]:IntPtr.Zero;
    }
    private static bool InFilenameHost(IntPtr child,IntPtr dialog)
    {
        // Follow parent ancestry, not a global ID search. The filename combo
        // can contain an Edit with a different ID than the modern Save dialog.
        for(IntPtr parent=GetAncestor(child,1);parent!=IntPtr.Zero&&parent!=dialog;parent=GetAncestor(parent,1))
        {
            var kind=new StringBuilder(64);GetClassName(parent,kind,kind.Capacity);
            string name=kind.ToString();
            if(name=="FileNameControlHost"||
               ((name=="ComboBox"||name=="ComboBoxEx32")&&GetDlgCtrlID(parent)==NativeFilenameControl.FilenameCombo))
                return true;
        }
        return false;
    }
    private static IntPtr FindOwnedFilenameField(IntPtr dialog)
    {
        var edits=new List<NativeFilenameControl.Candidate>();
        EnumChildWindows(dialog,(child,_)=>{
            if(!IsWindowVisible(child)||!IsWindowEnabled(child)||
               GetWindowThreadProcessId(child,out uint pid)!=GetCurrentThreadId()||pid!=(uint)Environment.ProcessId)return true;
            var kind=new StringBuilder(64);GetClassName(child,kind,kind.Capacity);
            if(kind.ToString()=="Edit")edits.Add(new(child,GetDlgCtrlID(child),InFilenameHost(child,dialog),true));
            return true;
        },IntPtr.Zero);
        IntPtr field=NativeFilenameControl.Select(edits);
        if(field==IntPtr.Zero)
        {
            // Bounded diagnostics contain only control counts/IDs, no text,
            // filenames, paths or data. A mismatch remains a hard failure.
            string topology=string.Join(",",edits.Take(12).Select(x=>x.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)+(x.InFilenameHost?"h":"")));
            throw new InvalidOperationException("Unique native filename field unavailable: count="+edits.Count+"; topology="+topology);
        }
        return field;
    }
    private static void DriveOwnedFilePicker(IntPtr owner,IntPtr dialog,string? destination,params string[] titles)
    {
        if(OwnedProbeDialog(owner,titles)!=dialog||
           OwnedProbeDialog(IntPtr.Zero,titles)!=IntPtr.Zero||
           OwnedProbeDialog(owner,"synthetic-unrelated-title")!=IntPtr.Zero)
            throw new InvalidOperationException("File picker ownership or negative isolation check failed");
        if(destination is not null)
        {
            IntPtr field=FindOwnedFilenameField(dialog);
            SetActiveWindow(dialog);SetFocus(field);
            if(GetFocus()!=field)throw new InvalidOperationException("Native filename field focus unavailable");
            RecoverySendMessage(field,0x00B1,IntPtr.Zero,new IntPtr(-1)); // EM_SETSEL
            foreach(char ch in destination)
                RecoverySendMessage(field,0x0102,new IntPtr(ch),new IntPtr(1)); // WM_CHAR
            if(GetFocus()!=field||FindOwnedFilenameField(dialog)!=field)throw new InvalidOperationException("Native filename focus or identity changed");
            var observed=new StringBuilder(destination.Length+2);
            GetWindowText(field,observed,observed.Capacity);
            if(observed.ToString()!=destination)throw new InvalidOperationException("Native filename field readback mismatch");
        }
        if(OwnedProbeDialog(owner,titles)!=dialog)throw new InvalidOperationException("Native file picker changed before action");
        int id=destination is null?2:1;
        IntPtr button=RecoveryGetDlgItem(dialog,id);
        if(button==IntPtr.Zero||!IsWindowVisible(button)||!IsWindowEnabled(button)||
           GetWindowThreadProcessId(button,out uint buttonPid)!=GetCurrentThreadId()||buttonPid!=(uint)Environment.ProcessId)
            throw new InvalidOperationException("Native file picker action unavailable");
        // BM_CLICK requires an active dialog; activate only this UI thread's
        // already verified HWND, never broadcast keys to the desktop.
        SetActiveWindow(dialog);
        if(!PressRecoveryControl(dialog,id))throw new InvalidOperationException("Native file picker action rejected");
    }
    private static string? _expectedAlarmSchedulePath;
    private static bool _expectedAlarmScheduleExport;
    private static string _alarmScheduleReceipt="not-observed";
    internal static void ObserveAlarmScheduleDestination(string path,bool export)
    {
        if(!Active||RestartRecovery)return;
        if(_expectedAlarmSchedulePath is null||export!=_expectedAlarmScheduleExport||
           !string.Equals(Path.GetFullPath(path),_expectedAlarmSchedulePath,StringComparison.OrdinalIgnoreCase))
        {
            _alarmScheduleReceipt="different-path";
            throw new InvalidOperationException("Synthetic alarm schedule picker returned a different path or action");
        }
        _alarmScheduleReceipt="expected-path";
    }
    private static string? _expectedAudioExportPath;
    private static string _audioExportReceipt="not-observed";
    // Evidence only: validate the actual dialog-returned path; do not rewrite
    // it, force acceptance, or redirect the production export.
    internal static void ObserveAudioExportDestination(string path)
    {
        if(!Active||RestartRecovery||_expectedAudioExportPath is null)return;
        _audioExportReceipt=string.Equals(Path.GetFullPath(path),_expectedAudioExportPath,StringComparison.OrdinalIgnoreCase)?
            "expected-path":"different-path";
        if(_audioExportReceipt!="expected-path")
            throw new InvalidOperationException("Synthetic audio picker returned a different destination");
    }
    private static async Task DriveExportDialogAsync(CoreWebView2 core,Form owner,string selector,bool focus,string? destination)
    {
        if(!Active||RestartRecovery||!LocalIndex(core.Source))throw new InvalidOperationException("Unsafe export probe context");
        if(destination is not null)
        {
            string expected=Path.Combine(_root!,focus?"synthetic-focus-export.wav":"synthetic-alarm-export.wav");
            if(!string.Equals(Path.GetFullPath(destination),expected,StringComparison.OrdinalIgnoreCase)||File.Exists(expected)||
               !System.Text.RegularExpressions.Regex.IsMatch(expected,@"\A[A-Za-z0-9:\\._ -]+\z"))
                throw new InvalidOperationException("Invalid synthetic export target");
        }
        string[] titles=focus?new[]{"Save music copy","Guardar copia de música"}:new[]{"Save sound copy","Guardar copia de sonido"};
        string phase=(focus?"focus":"alarm")+"-audio-export-"+(destination is null?"cancel":"save");
        WriteProbeStage(phase);
        _expectedAudioExportPath=destination;_audioExportReceipt="not-observed";
        var driven=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var deadline=DateTime.UtcNow.AddSeconds(20);
        using var timer=new System.Windows.Forms.Timer{Interval=100};
        timer.Tick+=(_,_)=>{
            IntPtr h=OwnedProbeDialog(owner.Handle,titles);
            if(h==IntPtr.Zero)
            {
                if(DateTime.UtcNow>=deadline){timer.Stop();driven.TrySetException(new InvalidOperationException(phase+": expected owned native dialog absent"));}
                return;
            }
            timer.Stop();
            try{DriveOwnedFilePicker(owner.Handle,h,destination,titles);driven.TrySetResult(true);}
            catch(Exception ex)
            {
                // Escape only the already matched synthetic modal, then fail.
                PressRecoveryControl(h,2);
                driven.TrySetException(new InvalidOperationException(phase+": "+ex.Message));
            }
        };
        timer.Start();
        try
        {
            await ClickVisible(core,selector,"Native export action not clickable");
            await driven.Task;
        }
        finally{timer.Stop();}
    }
    private static async Task ExerciseFocusIsolationAndExportAsync(CoreWebView2 core,Form owner,string root,List<string> checks)
    {
        string audioRoot=Path.Combine(root,"synthetic-device-audio");
        var store=new DeviceAudioRecoveryStore(audioRoot);
        var inventory=store.InspectFocus();
        if(inventory.Items.Count!=2||inventory.DamagedIds.Count!=0||inventory.UnknownCount!=0)
            throw new InvalidOperationException("Unexpected Focus fixture inventory");
        var healthy=inventory.Items[0];
        string id=JsonSerializer.Serialize(healthy.Id),hash=JsonSerializer.Serialize(healthy.Sha256);
        string damagedId="my_"+new string('f',32),damaged=Path.Combine(audioRoot,"focus-"+damagedId);
        if(Directory.Exists(damaged)||File.Exists(damaged))throw new InvalidOperationException("Synthetic damaged fixture already exists");
        Directory.CreateDirectory(damaged);
        string marker=Path.Combine(damaged,"metadata.json");File.WriteAllText(marker,"{synthetic-corruption");
        try
        {
            string script="""
                (()=>{window.__mlvFocusIsolation='pending';(async()=>{
                  const id=__ID__,sha=__HASH__,audio=window.MichelsLifeFocusAudio;
                  const db=await new Promise((resolve,reject)=>{const r=indexedDB.open('michelsLife.focus.personalAudio.v1',1);r.onsuccess=()=>resolve(r.result);r.onerror=()=>reject(r.error);});
                  try{
                    await new Promise((resolve,reject)=>{const tx=db.transaction(['tracks','blobs'],'readwrite');tx.oncomplete=resolve;tx.onabort=()=>reject(Error('fixture transaction aborted'));tx.objectStore('tracks').delete(id);tx.objectStore('blobs').delete(id);});
                    if(await audio.loadPersonalTracks())throw Error('damaged neighbor reported healthy');
                    const blob=await new Promise((resolve,reject)=>{const r=db.transaction('blobs').objectStore('blobs').get(id);r.onsuccess=()=>resolve(r.result);r.onerror=()=>reject(r.error);});
                    if(!blob||Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',await blob.arrayBuffer())),b=>b.toString(16).padStart(2,'0')).join('')!==sha)throw Error('healthy missing track not recovered');
                    if(!audio.personalBackupOptions().some(x=>x.id===id)||audio.personalBackupOptions().some(x=>x.id===__BAD__))throw Error('invalid backup inventory');
                  }finally{db.close();}
                  window.__mlvFocusIsolation='pass';
                })().catch(()=>{window.__mlvFocusIsolation='fail';});return true;})()
                """.Replace("__ID__",id).Replace("__HASH__",hash).Replace("__BAD__",JsonSerializer.Serialize(damagedId));
            if(!await Eval(core,script))throw new InvalidOperationException("Focus isolation fixture did not start");
            await Require(core,"window.__mlvFocusIsolation!=='pending'","Focus isolation recovery timed out",60);
            await Require(core,"window.__mlvFocusIsolation==='pass'","Focus isolation recovery failed",1);
            if(File.ReadAllText(marker)!="{synthetic-corruption"||!store.InspectFocus().DamagedIds.Contains(damagedId))
                throw new InvalidOperationException("Damaged fixture overwritten");
        }
        finally
        {
            // Remove only the isolated probe's own temporary synthetic fault.
            if(Directory.Exists(damaged)&&!File.GetAttributes(damaged).HasFlag(FileAttributes.ReparsePoint))
                Directory.Delete(damaged,true);
        }
        checks.Add("native-device-focus-damaged-neighbor-isolated");
        await core.ExecuteScriptAsync("window.MichelsLifeFocusAudio.loadPersonalTracks()");
        await Require(core,"!window.MichelsLifeFocusAudio.personalLibraryLoading()&&!window.MichelsLifeFocusAudio.personalLibraryFailed()","Focus library did not recover after isolated fixture removal",45);
        if(!await Eval(core,"window.MichelsLifeFocusImmersive.open()===true"))throw new InvalidOperationException("Focus export surface could not open");
        if(!await Eval(core,"document.querySelector('.mlv-focus-sound-details')?.open===true"))
            await ClickVisible(core,".mlv-focus-sound-details>summary","Focus advanced options unavailable");
        await Require(core,"document.querySelector('[data-mlv-personal-backup]')?.options.length===3","Focus backup picker missing");
        if(!await Eval(core,"(()=>{const s=document.querySelector('[data-mlv-personal-backup]');s.value="+id+";s.dispatchEvent(new Event('change',{bubbles:true}));return s.value==="+id+";})()"))
            throw new InvalidOperationException("Focus backup selection failed");
        string target=Path.Combine(root,"synthetic-focus-export.wav");
        await DriveExportDialogAsync(core,owner,"[data-mlv-audio=export-personal]",true,null);
        await Require(core,"!window.MichelsLifeFocusAudio.personalExporting()&&/^(Export canceled|Exportación cancelada)/.test(window.MichelsLifeFocusAudio.personalExportStatus())","Focus export cancel not confirmed",30);
        if(File.Exists(target))throw new InvalidOperationException("Canceled Focus export created target");
        await DriveExportDialogAsync(core,owner,"[data-mlv-audio=export-personal]",true,target);
        try{await Require(core,"!window.MichelsLifeFocusAudio.personalExporting()&&/^(Verified music copy exported|Copia de música verificada exportada)/.test(window.MichelsLifeFocusAudio.personalExportStatus())","Focus export did not complete",30);}
        catch(InvalidOperationException){throw new InvalidOperationException("Focus export not confirmed: "+_audioExportReceipt+"; target="+(File.Exists(target)?"present":"missing"));}
        if(!File.Exists(target)||new FileInfo(target).Length!=healthy.Size||
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target))).ToLowerInvariant()!=healthy.Sha256)
            throw new InvalidOperationException("Exported Focus bytes mismatch: "+_audioExportReceipt+"; target="+(File.Exists(target)?"present":"missing"));
        if(_audioExportReceipt!="expected-path")throw new InvalidOperationException("Focus dialog destination not verified");
        _expectedAudioExportPath=null;
        checks.Add("native-device-focus-export-dialog-cancel-save-verified");
        await core.ExecuteScriptAsync("window.MichelsLifeFocusImmersive.minimize()");
    }

    private static async Task ExerciseAlarmAudioPickerAsync(CoreWebView2 core,Form owner,string root,List<string> checks)
    {
        var store=new DeviceAudioRecoveryStore(Path.Combine(root,"synthetic-device-audio"));
        var copies=store.ListAlarmCopies();
        if(copies.Count!=2||copies.Count(x=>x.Selected)!=1)throw new InvalidOperationException("Expected two synthetic archived sounds");
        var current=copies.Single(x=>x.Selected);
        var old=copies.Single(x=>!x.Selected);
        string before=await core.ExecuteScriptAsync("window.MichelsLifeAlarms.recoverySnapshot()");
        if(before=="null")throw new InvalidOperationException("Alarm picker fixture missing schedule");
        if(!await Eval(core,"window.MichelsLifeAlarms.open()===true"))throw new InvalidOperationException("Alarm picker open failed");
        await ClickVisible(core,"[data-alarm-page=audio]","Personal audio view not visible");
        await ClickVisible(core,"#mlv-alarm-audio-recovery-title","Archive picker not visible");
        await Require(core,"document.querySelector('#mlv-alarm-audio-recovery')?.open===true&&document.querySelector('#mlv-alarm-audio-copies')?.options.length===2","Archive picker list missing");
        async Task Choose(DeviceAudioRecoveryStore.AlarmCopy copy,bool accept)
        {
            string id=JsonSerializer.Serialize(copy.Generation);
            if(!await Eval(core,"(()=>{const s=document.querySelector('#mlv-alarm-audio-copies');s.value="+id+";s.dispatchEvent(new Event('change',{bubbles:true}));return s.value==="+id+";})()"))
                throw new InvalidOperationException("Archive picker cannot select original generation");
            await Require(core,"!document.querySelector('#mlv-alarm-audio-restore')?.disabled&&!document.querySelector('#mlv-alarm-audio-export')?.disabled","Archive controls unavailable");
            _archiveDialogObserved=false;_archiveAnswer=accept;
            try
            {
                await ClickVisible(core,"#mlv-alarm-audio-restore","Restore archived sound not clickable");
                var deadline=DateTime.UtcNow.AddSeconds(15);
                while(!_archiveDialogObserved&&!Onboarding.Unexpected&&DateTime.UtcNow<deadline)await Task.Delay(100);
                if(!_archiveDialogObserved||Onboarding.Unexpected)throw new InvalidOperationException("Archive confirmation not observed");
            }
            finally{_archiveAnswer=null;}
            if(accept)
                await Require(core,"(()=>{const s=document.querySelector('#mlv-alarm-audio-recovery-status'),list=document.querySelector('#mlv-alarm-audio-copies');return s?.dataset.operation==='success'&&!list?.disabled&&list.selectedIndex===-1&&Array.from(list.options).some(o=>o.value==="+id+"&&o.dataset.current==='true');})()","Archive restore did not complete for the requested generation",60);
            else await Task.Delay(300);
        }
        async Task VerifySelected(DeviceAudioRecoveryStore.AlarmCopy expected)
        {
            var all=store.ListAlarmCopies();
            if(all.Count!=2||all.Count(x=>x.Selected)!=1||all.Single(x=>x.Selected).Generation!=expected.Generation)
                throw new InvalidOperationException("Archive selection changed unexpectedly or duplicated generations");
            string name=JsonSerializer.Serialize(expected.Meta.Name),sha=JsonSerializer.Serialize(expected.Meta.Sha256);
            await core.ExecuteScriptAsync("(()=>{window.__mlvArchiveProof='pending';(async()=>{const row=await window.MichelsLifeAlarms.readCustomAudio();const digest=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',await row.blob.arrayBuffer())),b=>b.toString(16).padStart(2,'0')).join('');window.__mlvArchiveProof=row.name==="+name+"&&digest==="+sha+"?'pass':'fail';})().catch(()=>{window.__mlvArchiveProof='fail';});return true;})()");
            await Require(core,"window.__mlvArchiveProof!=='pending'","Archive local verification timed out");
            await Require(core,"window.__mlvArchiveProof==='pass'","Archive local bytes differ from selected generation",1);
            if(await core.ExecuteScriptAsync("window.MichelsLifeAlarms.recoverySnapshot()")!=before)
                throw new InvalidOperationException("Archive restore modified the alarm schedule");
        }
        await Choose(old,false);
        await VerifySelected(current);
        checks.Add("native-device-audio-archive-cancel-keeps-selected");
        await Choose(old,true);
        await VerifySelected(old);
        checks.Add("native-device-audio-archive-first-restore-verified");
        // Restore the fixture's second selected sound; the later complete
        // profile restart expects that same tone and exactly two generations.
        await Choose(current,true);
        await VerifySelected(current);
        checks.Add("native-device-audio-archive-confirm-cancel-restore");
        checks.Add("native-device-audio-archive-reuses-generations-and-keeps-schedules");
        // Synthetic profile only: a broken selection must not make the verified
        // generations inaccessible, and cancel must not modify its evidence.
        string audioRoot=Path.Combine(root,"synthetic-device-audio");
        string pointer=Path.Combine(audioRoot,"alarm-current.txt");
        byte[] malformed=Encoding.UTF8.GetBytes("synthetic-invalid-pointer");
        File.WriteAllBytes(pointer,malformed);
        await ClickVisible(core,"#mlv-alarm-audio-refresh","Refresh damaged alarm selection");
        await Require(core,"(()=>{const s=document.querySelector('#mlv-alarm-audio-copies');return s?.options.length===2&&!s.disabled&&Array.from(s.options).every(o=>o.dataset.current==='false');})()","Damaged selection did not expose both verified generations");
        await Choose(old,false);
        if(!File.ReadAllBytes(pointer).SequenceEqual(malformed)||store.ListAlarmCopies().Count!=2||
            await core.ExecuteScriptAsync("window.MichelsLifeAlarms.recoverySnapshot()")!=before)
            throw new InvalidOperationException("Cancel modified damaged selection or schedule");
        await Choose(old,true);
        await VerifySelected(old);
        if(!Directory.EnumerateFiles(audioRoot,".previous-alarm-pointer-*.bin").Any(p=>File.ReadAllBytes(p).SequenceEqual(malformed)))
            throw new InvalidOperationException("Original damaged pointer not preserved");
        await Choose(current,true);
        await VerifySelected(current);
        checks.Add("native-device-alarm-damaged-selection-explicit-recovery");
        string exportId=JsonSerializer.Serialize(old.Generation);
        if(!await Eval(core,"(()=>{const s=document.querySelector('#mlv-alarm-audio-copies');s.value="+exportId+";s.dispatchEvent(new Event('change',{bubbles:true}));return s.value==="+exportId+";})()"))
            throw new InvalidOperationException("Alarm export selection failed");
        string target=Path.Combine(root,"synthetic-alarm-export.wav");
        await DriveExportDialogAsync(core,owner,"#mlv-alarm-audio-export",false,null);
        await Require(core,"document.querySelector('#mlv-alarm-audio-recovery-status')?.dataset.operation==='export-canceled'&&!document.querySelector('#mlv-alarm-audio-export')?.disabled","Alarm export cancel not confirmed",30);
        if(File.Exists(target))throw new InvalidOperationException("Canceled alarm export created target");
        await DriveExportDialogAsync(core,owner,"#mlv-alarm-audio-export",false,target);
        try{await Require(core,"document.querySelector('#mlv-alarm-audio-recovery-status')?.dataset.operation==='export-success'&&!document.querySelector('#mlv-alarm-audio-export')?.disabled","Alarm export not confirmed",30);}
        catch(InvalidOperationException){throw new InvalidOperationException("Alarm export not confirmed: "+_audioExportReceipt+"; target="+(File.Exists(target)?"present":"missing"));}
        if(!File.Exists(target)||new FileInfo(target).Length!=old.Meta.Size||
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target))).ToLowerInvariant()!=old.Meta.Sha256)
            throw new InvalidOperationException("Exported alarm bytes mismatch: "+_audioExportReceipt+"; target="+(File.Exists(target)?"present":"missing"));
        if(_audioExportReceipt!="expected-path")throw new InvalidOperationException("Alarm dialog destination not verified");
        _expectedAudioExportPath=null;
        await VerifySelected(current);
        checks.Add("native-device-alarm-export-dialog-cancel-save-verified");
        await core.ExecuteScriptAsync("window.MichelsLifeAlarms.close()");
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private delegate bool ChildWindowCallback(IntPtr child,IntPtr parameter);
    [DllImport("user32.dll")]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumChildWindows(IntPtr parent,ChildWindowCallback callback,IntPtr parameter);
    private static bool DialogTextContains(IntPtr dialog,string expected)
    {
        bool found=false;
        EnumChildWindows(dialog,(child,_)=>{
            var text=new StringBuilder(2048);
            GetWindowText(child,text,text.Capacity);
            if(text.ToString().Contains(expected,StringComparison.Ordinal)){found=true;return false;}
            return true;
        },IntPtr.Zero);
        return found;
    }
    // Native message boxes need not expose their sole acknowledgment as a direct
    // IDOK child (the native implementation may use IDCANCEL for a one-button
    // message). Match the actual visible button and verify the modal's identity.
    // This must NEVER acknowledge a multi-choice confirmation.
    private static bool TryAcknowledgeAlarmNotice(IntPtr owner,IntPtr dialog,string expected,out string reason)
    {
        reason="wrong-dialog";
        if(OwnedProbeDialog(owner,"Michel’s Life")!=dialog||!DialogTextContains(dialog,expected))return false;
        var buttons=new List<IntPtr>();
        EnumChildWindows(dialog,(child,_)=>{
            if(!IsWindowVisible(child))return true;
            var kind=new StringBuilder(64);GetClassName(child,kind,kind.Capacity);
            if(kind.ToString().Equals("Button",StringComparison.OrdinalIgnoreCase))buttons.Add(child);
            return true;
        },IntPtr.Zero);
        reason="visible-button-count-"+buttons.Count;
        if(buttons.Count!=1)return false;
        IntPtr button=buttons[0];
        int id=GetDlgCtrlID(button);
        reason="sole-button-id-"+id;
        if((id!=1&&id!=2)||!IsWindowEnabled(button)||
           GetWindowThreadProcessId(button,out uint pid)!=GetCurrentThreadId()||pid!=(uint)Environment.ProcessId)return false;
        var caption=new StringBuilder(64);GetWindowText(button,caption,caption.Capacity);
        string label=caption.ToString().Replace("&","").Trim();
        reason="unexpected-acknowledgment-caption";
        if(!label.Equals("OK",StringComparison.OrdinalIgnoreCase)&&!label.Equals("Aceptar",StringComparison.OrdinalIgnoreCase))return false;
        // DM_GETDEFID describes keyboard routing, not the actual visible
        // acknowledgment control. Click only the sole verified control in
        // this known informational notice. Multi-choice dialogs still fail
        // above; their separate driver must verify default Cancel.
        SetActiveWindow(dialog);
        reason="dialog-changed";
        if(OwnedProbeDialog(owner,"Michel’s Life")!=dialog||!DialogTextContains(dialog,expected)||
           !IsWindowVisible(button)||!IsWindowEnabled(button)||GetDlgCtrlID(button)!=id||
           GetWindowThreadProcessId(button,out uint currentPid)!=GetCurrentThreadId()||
           currentPid!=(uint)Environment.ProcessId)return false;
        reason="button-post-failed";
        return RecoveryPostMessage(button,0x00F5,IntPtr.Zero,IntPtr.Zero);
    }
    // Drive only this process's own explicitly named WinForms recovery form
    // and native file dialogs. No generic input or owner profile is accepted.
    private static async Task DriveAlarmScheduleDialogAsync(NativeDurableCheckpoint checkpoint,Form owner,string target,bool export,bool cancel,bool cancelConfirmation=false,bool archive=false,bool unavailableLatest=false)
    {
        if(unavailableLatest&&(!export||cancel||archive||cancelConfirmation))throw new InvalidOperationException("Invalid unavailable alarm catalog probe");
        string expected=Path.Combine(_root!,"synthetic-alarm-schedule-export.json");
        if(!Active||RestartRecovery||!string.Equals(Path.GetFullPath(target),expected,StringComparison.OrdinalIgnoreCase)||
           !System.Text.RegularExpressions.Regex.IsMatch(expected,@"\A[A-Za-z0-9:\\._ -]+\z")||
           (export?File.Exists(target):!File.Exists(target))||(cancelConfirmation&&(export||cancel))||(archive&&(export||cancel)))throw new InvalidOperationException("Unsafe alarm archive probe target");
        string phase=archive?(cancelConfirmation?"alarm-schedule-copy-confirmation-cancel":"alarm-schedule-copy-confirmed"):
            export?(cancel?"alarm-schedule-export-cancel":"alarm-schedule-export-save"):
            cancel?"alarm-schedule-import-picker-cancel":cancelConfirmation?"alarm-schedule-import-confirmation-cancel":"alarm-schedule-import-confirmed";
        WriteProbeStage(phase);
        _expectedAlarmSchedulePath=(cancel||archive)?null:target;_expectedAlarmScheduleExport=export;_alarmScheduleReceipt="not-observed";
        int stage=0;string? failure=null;
        string picker=export?"Exportar alarmas locales / Export local alarms":"Importar alarmas locales / Import local alarms";
        var deadline=DateTime.UtcNow.AddSeconds(35);
        using var timer=new System.Windows.Forms.Timer{Interval=100};
        bool driving=false;
        timer.Tick+=(_,_)=>{
            if(driving)return;driving=true;
            try
            {
                if(DateTime.UtcNow>=deadline)
                {
                    failure="Native alarm archive dialog timed out";
                    timer.Stop();
                    IntPtr h=OwnedProbeDialog(owner.Handle,picker);
                    if(h!=IntPtr.Zero)PressRecoveryControl(h,2);
                    IntPtr timedOutMessage=OwnedProbeDialog(owner.Handle,"Michel’s Life");
                    if(timedOutMessage!=IntPtr.Zero)DismissFailedRecoveryMessage(timedOutMessage);
                    var opened=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Michel’s Life · Alarmas / Alarms"&&f!=owner);
                    opened?.Close();return;
                }
                if(stage==0)
                {
                    var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Visible&&f.Text=="Michel’s Life · Alarmas / Alarms"&&f!=owner);
                    if(dialog is null||GetWindowThreadProcessId(dialog.Handle,out uint pid)==0||pid!=(uint)Environment.ProcessId)return;
                    dialog.Size=dialog.MinimumSize;dialog.PerformLayout();
                    var panel=dialog.Controls.OfType<TableLayoutPanel>().Single();
                    var buttons=panel.Controls.OfType<Button>().ToArray();
                    if(buttons.Length!=4||buttons.Any(b=>!b.Visible||b.Bounds.Left<0||b.Bounds.Top<0||
                        b.Bounds.Right>panel.ClientSize.Width||b.Bounds.Bottom>panel.ClientSize.Height||b.Width<80||b.Height<24))
                        throw new InvalidOperationException("Compact native alarm archive controls clipped");
                    if(dialog.AcceptButton is not Button defaultButton||defaultButton.DialogResult!=DialogResult.Cancel)
                        throw new InvalidOperationException("Alarm recovery picker must default to Cancel");
                    if(export||archive)
                    {
                        var list=dialog.Controls.OfType<ListBox>().Single();
                        if(unavailableLatest)
                        {
                            var warning=dialog.Controls.OfType<Label>().Single();
                            if(!warning.Visible||!warning.Text.Contains("copias no verificables se conservaron",StringComparison.Ordinal)||
                               warning.Bottom>dialog.ClientSize.Height||list.Height<44||
                               list.Items.Cast<object>().Any(x=>x.ToString()?.StartsWith("Actual / Current · Última / Latest",StringComparison.Ordinal)==true))
                                throw new InvalidOperationException("Damaged alarm catalog warning or compact verified list missing");
                        }
                        string prefix=unavailableLatest?"Actual / Current · Anterior / Previous":"Actual / Current · Última / Latest";
                        int index=Enumerable.Range(0,list.Items.Count).FirstOrDefault(i=>list.Items[i]?.ToString()?.StartsWith(prefix,StringComparison.Ordinal)==true,-1);
                        if(index<0)throw new InvalidOperationException("Requested verified schedule missing from dialog");
                        list.SelectedIndex=index;
                    }
                    Button action=buttons.Single(b=>b.DialogResult==(archive?DialogResult.OK:export?DialogResult.Retry:DialogResult.Yes));
                    if(!action.Enabled)throw new InvalidOperationException("Native alarm archive action disabled");
                    stage=archive?2:1;action.PerformClick();return;
                }
                if(stage==1)
                {
                    IntPtr h=OwnedProbeDialog(owner.Handle,picker);if(h==IntPtr.Zero)return;
                    DriveOwnedFilePicker(owner.Handle,h,cancel?null:target,picker);
                    stage=cancel?4:2;
                    return;
                }
                IntPtr message=OwnedProbeDialog(owner.Handle,"Michel’s Life");if(message==IntPtr.Zero)return;
                if(stage==2&&!export&&DialogTextContains(message,"solo se agregarán las faltantes y estarán desactivadas"))
                {
                    long def=RecoverySendMessage(message,0x0400,IntPtr.Zero,IntPtr.Zero).ToInt64();
                    if(((def>>16)&0xffff)!=0x534b||(def&0xffff)!=2||RecoveryGetDlgItem(message,1)==IntPtr.Zero)
                        throw new InvalidOperationException("Alarm import confirmation must default to Cancel");
                    if(TryAcknowledgeAlarmNotice(owner.Handle,message,"solo se agregarán las faltantes y estarán desactivadas",out string rejected)||rejected!="visible-button-count-2")
                        throw new InvalidOperationException("Informational acknowledgment must reject a confirmation");
                    if(!PressRecoveryControl(message,cancelConfirmation?2:1))throw new InvalidOperationException("Alarm archive confirmation unavailable");
                    stage=cancelConfirmation?4:3;return;
                }
                if((stage==2&&export&&DialogTextContains(message,"Copia de alarmas verificada exportada"))||
                   (stage==3&&!export&&DialogTextContains(message,"Copias preservadas. Revisa las alarmas recuperadas")))
                {
                    string expectedNotice=export?"Copia de alarmas verificada exportada":"Copias preservadas. Revisa las alarmas recuperadas";
                    if(!TryAcknowledgeAlarmNotice(owner.Handle,message,expectedNotice,out string reason))
                        throw new InvalidOperationException("Alarm archive acknowledgment unavailable: "+reason);
                    stage=4;return;
                }
                if(DialogTextContains(message,"No se pudo completar la recuperación de alarmas"))
                {failure="Native alarm archive dialog reported failure";stage=-1;DismissFailedRecoveryMessage(message);}
            }
            catch(Exception ex){failure=ex.GetType().Name+": "+ex.Message;IntPtr h=OwnedProbeDialog(owner.Handle,picker);if(h!=IntPtr.Zero)PressRecoveryControl(h,2);IntPtr message=OwnedProbeDialog(owner.Handle,"Michel’s Life");if(message!=IntPtr.Zero)DismissFailedRecoveryMessage(message);var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Michel’s Life · Alarmas / Alarms"&&f!=owner);dialog?.Close();}
            finally{driving=false;}
        };
        try
        {
            timer.Start();
            await checkpoint.OpenAlarmCopiesAsync(owner);
            if(failure is not null||stage!=4)throw new InvalidOperationException(phase+": "+(failure??"Native alarm archive dialog did not complete"));
            if(_alarmScheduleReceipt!=((cancel||archive)?"not-observed":"expected-path"))
                throw new InvalidOperationException(phase+": alarm schedule path not verified");
        }
        finally{timer.Stop();_expectedAlarmSchedulePath=null;}
    }
    [DllImport("user32.dll",EntryPoint="GetDlgItem")]
    private static extern IntPtr RecoveryGetDlgItem(IntPtr dialog,int id);
    [DllImport("user32.dll",EntryPoint="PostMessageW")]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool RecoveryPostMessage(IntPtr window,uint message,IntPtr wParam,IntPtr lParam);
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumThreadWindows(uint threadId,ChildWindowCallback callback,IntPtr parameter);
    [DllImport("user32.dll")]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll",EntryPoint="SendMessageW")]
    private static extern IntPtr RecoverySendMessage(IntPtr window,uint message,IntPtr wParam,IntPtr lParam);
    // Enumerate only this synthetic process's UI thread, not the desktop.
    // A modal can exist without foreground focus on a hosted Windows runner.
    private static IntPtr OwnedRecoveryMessage()
    {
        if(!Active||RestartRecovery)return IntPtr.Zero;
        var matches=new List<IntPtr>();
        EnumThreadWindows(GetCurrentThreadId(),(h,_)=>{
            if(!IsWindowVisible(h)||GetWindowThreadProcessId(h,out uint pid)==0||pid!=(uint)Environment.ProcessId)return true;
            var kind=new StringBuilder(64);GetClassName(h,kind,kind.Capacity);
            if(kind.ToString()=="#32770")matches.Add(h);
            return true;
        },IntPtr.Zero);
        return matches.Count==1?matches[0]:IntPtr.Zero;
    }
    private static bool RecoveryTitleEquals(IntPtr h,string title)
    {
        var name=new StringBuilder(128);GetWindowText(h,name,name.Capacity);
        return name.ToString()==title;
    }
    private static bool PressRecoveryControl(IntPtr dialog,int id)
    {
        IntPtr control=RecoveryGetDlgItem(dialog,id);
        return control!=IntPtr.Zero&&RecoveryPostMessage(control,0x00F5,IntPtr.Zero,IntPtr.Zero);
    }
    private static void DismissFailedRecoveryMessage(IntPtr h)
    {
        // Never approve an unexpected Yes/No confirmation. OK is allowed only
        // for an informational message without a Yes control in this fixture.
        if(PressRecoveryControl(h,7)||PressRecoveryControl(h,2))return;
        if(RecoveryGetDlgItem(h,6)==IntPtr.Zero&&PressRecoveryControl(h,1))return;
        RecoveryPostMessage(h,0x0010,IntPtr.Zero,IntPtr.Zero);
    }
    private static async Task DriveRecoveryWarningAsync(string title,string expected,bool accept,Func<Task> action)
    {
        bool seen=false;string? failure=null;IntPtr answered=IntPtr.Zero;
        var deadline=DateTime.UtcNow.AddSeconds(20);
        using var timer=new System.Windows.Forms.Timer{Interval=100};
        timer.Tick+=(_,_)=>{
            IntPtr h=OwnedRecoveryMessage();
            if(h==IntPtr.Zero)
            {
                if(!seen&&DateTime.UtcNow>=deadline)failure??="Expected recovery warning absent";
                return;
            }
            if(seen)
            {
                if(h==answered&&DateTime.UtcNow<deadline)return;
                failure??="Unexpected recovery dialog after confirmation";
                DismissFailedRecoveryMessage(h);
                return;
            }
            if(!RecoveryTitleEquals(h,title)||!DialogTextContains(h,expected))
            {
                if(DateTime.UtcNow>=deadline)
                {
                    failure??="Unexpected recovery warning";
                    DismissFailedRecoveryMessage(h);
                }
                return;
            }
            // DM_GETDEFID returns DC_HASDEFID (0x534b) and the actual default
            // control ID. Assert No explicitly rather than trusting SendKeys.
            long def=RecoverySendMessage(h,0x0400,IntPtr.Zero,IntPtr.Zero).ToInt64();
            if(((def>>16)&0xffff)!=0x534b||(def&0xffff)!=7||RecoveryGetDlgItem(h,6)==IntPtr.Zero)
            {
                failure="Recovery confirmation did not default to No";
                DismissFailedRecoveryMessage(h);
                return;
            }
            seen=true;answered=h;deadline=DateTime.UtcNow.AddSeconds(20);
            if(!PressRecoveryControl(h,accept?6:7))
            {
                failure="Recovery confirmation control unavailable";
                DismissFailedRecoveryMessage(h);
            }
        };
        // Keep driving until the entire async action completes. A failure
        // message shown after Yes must not strand the hosted probe forever.
        timer.Start();
        try{await action();}finally{timer.Stop();}
        if(!seen||failure is not null)throw new InvalidOperationException(failure??"Recovery warning not observed");
    }
    // Drive the real selector and the existing frontend confirmation. Accept
    // only the latest synthetic copy, and require the ordinary host bridge to
    // write a byte-identical safety point before the board can reload.
    private static async Task DriveBoardRecoveryDialogAsync(NativeDurableCheckpoint checkpoint,Form owner,CoreWebView2 core,bool accept,bool unavailableLatest=false)
    {
        if(!Active||RestartRecovery||!LocalIndex(core.Source)||unavailableLatest&&accept)throw new InvalidOperationException("Unsafe board recovery probe");
        string folder=Path.Combine(DataDirectory!,"Backups");
        string[] before=Directory.GetFiles(folder,"michels_life_restore_point_before_portable_import_*.json");
        var prior=before.ToDictionary(p=>p,p=>VerifiedBackupFile.ContentDigest(File.ReadAllText(p)),StringComparer.OrdinalIgnoreCase);
        _boardExpectedFileName=unavailableLatest?"previous recovery":"latest recovery";
        _boardDialogAnswer=accept;_boardDialogObserved=false;_boardRestoreAccepted=false;_boardRequestSeen=false;_boardSafetyPayload=null;
        bool selected=false;string? failure=null;
        var deadline=DateTime.UtcNow.AddSeconds(25);
        using var timer=new System.Windows.Forms.Timer{Interval=100};
        timer.Tick+=(_,_)=>{
            var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Visible&&f!=owner&&f.Text=="Michel’s Life · Recuperación / Recovery");
            if(dialog is null){if(DateTime.UtcNow>=deadline)timer.Stop();return;}
            try
            {
                if(GetWindowThreadProcessId(dialog.Handle,out uint pid)==0||pid!=(uint)Environment.ProcessId)return;
                dialog.Size=dialog.MinimumSize;dialog.PerformLayout();
                var panel=dialog.Controls.OfType<TableLayoutPanel>().Single();
                var buttons=panel.Controls.OfType<Button>().ToArray();
                if(buttons.Length!=3||buttons.Any(b=>!b.Visible||b.Bounds.Left<0||b.Bounds.Top<0||
                    b.Bounds.Right>panel.ClientSize.Width||b.Bounds.Bottom>panel.ClientSize.Height||b.Width<80||b.Height<24))
                    throw new InvalidOperationException("Compact board recovery controls clipped");
                var list=dialog.Controls.OfType<ListBox>().Single();
                if(unavailableLatest)
                {
                    var warning=dialog.Controls.OfType<Label>().Single();
                    if(!warning.Visible||!warning.Text.Contains("copias no verificables se conservaron",StringComparison.Ordinal)||
                       warning.Bottom>dialog.ClientSize.Height||list.Height<44||
                       list.Items.Cast<object>().Any(x=>x.ToString()?.StartsWith("Actual / Current · Última / Latest",StringComparison.Ordinal)==true))
                        throw new InvalidOperationException("Damaged board catalog warning or compact verified list missing");
                }
                string expectedPrefix=unavailableLatest?"Actual / Current · Anterior / Previous":"Actual / Current · Última / Latest";
                int index=Enumerable.Range(0,list.Items.Count).FirstOrDefault(i=>list.Items[i]?.ToString()?.StartsWith(expectedPrefix,StringComparison.Ordinal)==true,-1);
                if(index<0)throw new InvalidOperationException("Requested verified board missing from selector");
                var review=buttons.Single(b=>b.DialogResult==DialogResult.OK);
                if(review.Enabled)throw new InvalidOperationException("Review enabled before explicit selection");
                list.SelectedIndex=index;
                if(!review.Enabled)throw new InvalidOperationException("Review disabled after selection");
                selected=true;timer.Stop();review.PerformClick();
            }
            catch(Exception ex){failure=ex.GetType().Name;timer.Stop();dialog.Close();}
        };
        var loaded=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<CoreWebView2NavigationCompletedEventArgs> onReload=(_,e)=>loaded.TrySetResult(e.IsSuccess);
        core.NavigationCompleted+=onReload;
        try
        {
            timer.Start();await checkpoint.OpenCopiesAsync(owner);timer.Stop();
            while(!_boardDialogObserved&&DateTime.UtcNow<deadline)await Task.Delay(100);
            if(failure is not null||!selected||!_boardDialogObserved||Onboarding.Unexpected)
                throw new InvalidOperationException(failure??"Board recovery confirmation not observed");
            if(accept)
            {
                if(!await loaded.Task.WaitAsync(TimeSpan.FromSeconds(35))||!_boardRequestSeen||_boardSafetyPayload is null)
                    throw new InvalidOperationException("Board recovery did not complete through the host safety point");
                string[] added=Directory.GetFiles(folder,"michels_life_restore_point_before_portable_import_*.json").Except(before,StringComparer.OrdinalIgnoreCase).ToArray();
                if(added.Length!=1||await File.ReadAllTextAsync(added[0])!=_boardSafetyPayload)
                    throw new InvalidOperationException("Actual pre-restore safety file missing or changed");
            }
            else
            {
                await Task.Delay(300);
                if(loaded.Task.IsCompleted||_boardRequestSeen||Directory.GetFiles(folder,"michels_life_restore_point_before_portable_import_*.json").Length!=before.Length)
                    throw new InvalidOperationException("Canceled board recovery wrote a safety point or reloaded");
            }
            if(prior.Any(pair=>!File.Exists(pair.Key)||VerifiedBackupFile.ContentDigest(File.ReadAllText(pair.Key))!=pair.Value))
                throw new InvalidOperationException("Prior synthetic safety points changed");
        }
        finally
        {
            timer.Stop();core.NavigationCompleted-=onReload;
            _boardDialogAnswer=null;_boardExpectedFileName=null;_boardRestoreAccepted=false;_boardSafetyPayload=null;
        }
    }
    // This fixture runs only inside the fixed hosted disposable profile.
    // Temporarily use the real live board/save path, not a fake native ACK.
    private static async Task ExercisePreferenceOnlyRecoveryAsync(CoreWebView2 core,WebView2 web,string root)
    {
        if(!Active||RestartRecovery||!LocalIndex(core.Source)||
           !string.Equals(Path.GetFullPath(core.Environment.UserDataFolder),Path.Combine(DataDirectory!,"WebView2Profile"),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Preference recovery probe outside synthetic profile");
        WriteProbeStage("preference-fixture-read");
        string originalRaw=await core.ExecuteScriptAsync(NativeDurableCheckpoint.ReadScript);
        using var originalDoc=JsonDocument.Parse(originalRaw);
        string original=originalDoc.RootElement.GetProperty("backupJson").GetString()??throw new InvalidOperationException("Synthetic original board missing");
        var preferenceStore=new WindowsRecoveryStore(Path.Combine(root,"synthetic-preference-only"));
        try
        {
            if(!await Eval(core,"""
                (()=>{state=defaultState();state.createdAt='2026-01-02T00:00:00Z';
                state.settings.onboardingRequired=false;state.settings.characterName='Player';
                state.settings.hideCompleted=true;localStorage.removeItem('michelsLife.journal.v30184');
                // Use the same canonical initializer a real focus/Settings event
                // calls, before freezing the synthetic preference fixture.
                if(typeof window.GoogleCalendarV30190?.settings!=='function')return false;
                window.GoogleCalendarV30190.settings();save();return true;})()
                """))throw new InvalidOperationException("Unable to prepare empty preference-only fixture");
            await Require(core,"(()=>{const r="+NativeDurableCheckpoint.ReadScript+";return r?.scope==='guest'&&!r.meaningful&&r.preferencesReady;})()",
                "Preference-only fixture misclassified");
            using var preferenceCheckpoint=new NativeDurableCheckpoint(web,preferenceStore,_=>{});
            WriteProbeStage("preference-first-copies");
            await preferenceCheckpoint.FlushAsync();
            string latest=(await preferenceStore.ReadAsync("guest",false)).Json,previous=(await preferenceStore.ReadAsync("guest",true)).Json;
            foreach(string saved in new[]{latest,previous})
            {
                using var doc=JsonDocument.Parse(saved);
                var board=doc.RootElement.GetProperty("state");
                if(board.GetProperty("createdAt").GetString()!="2026-01-02T00:00:00Z"||
                   !board.GetProperty("settings").GetProperty("hideCompleted").GetBoolean()||
                   board.GetProperty("missions").GetArrayLength()!=0)
                    throw new InvalidOperationException("First preference checkpoint did not preserve both copies");
            }
            WriteProbeStage("preference-outgoing-archive");
            // Simulate the final preference edit immediately before an identity
            // swap while the periodic checkpoint timer is stopped.
            if(!await Eval(core,"(()=>{state.settings.hideCompleted=false;save();return true;})()"))
                throw new InvalidOperationException("Outgoing preference fixture write failed");
            if(!await preferenceCheckpoint.PreserveCurrentAccountAsync())
                throw new InvalidOperationException("Outgoing live checkpoint not acknowledged: "+preferenceCheckpoint.LastOutgoingOutcome+" / "+preferenceCheckpoint.LastOutgoingChangeKind);
            // Match the exact acknowledged bytes, not a later, independently
            // changing live snapshot. All earlier generations remain intact.
            bool foundFinal=false;
            foreach(var outgoingCopy in (await preferenceStore.ListVerifiedCopiesAsync("guest")).Where(x=>WindowsRecoveryStore.IsOutgoingArchive(x.Archive)))
            {
                string payload=(await preferenceStore.ReadCopyAsync("guest",outgoingCopy)).Json;
                if(VerifiedBackupFile.ContentDigest(payload)!=preferenceCheckpoint.LastOutgoingVerifiedDigest)continue;
                using var outgoingDoc=JsonDocument.Parse(payload);
                if(outgoingDoc.RootElement.GetProperty("state").GetProperty("settings").GetProperty("hideCompleted").GetBoolean())
                    throw new InvalidOperationException("Outgoing fixture acknowledged wrong preference");
                foundFinal=true;
            }
            if(!foundFinal||(await preferenceStore.ReadAsync("guest",false)).Json!=latest||(await preferenceStore.ReadAsync("guest",true)).Json!=previous)
                throw new InvalidOperationException("Outgoing checkpoint failed to preserve final exact edit and originals");
            if(!await Eval(core,"(()=>{state.settings.hideCompleted=true;save();return true;})()"))
                throw new InvalidOperationException("Outgoing preference fixture restoration failed");
            WriteProbeStage("preference-lineage-review");
            preferenceStore.RequireReview("guest");
            await preferenceCheckpoint.FlushAsync();
            // Reproduce the in-flight capture race without relying on a runner's
            // timer schedule: eligibility owns the read across both awaits.
            var eligible=preferenceCheckpoint.ReadResumeSnapshotAsync("guest");
            await preferenceCheckpoint.CaptureAsync();
            if(await eligible is null)
                throw new InvalidOperationException("Verified preference-only resume unavailable: "+preferenceCheckpoint.LastResumeOutcome+" / "+preferenceCheckpoint.LastResumeChangeKind);
            if(!preferenceStore.ReviewPending("guest")||(await preferenceStore.ReadAsync("guest",false)).Json!=latest||
                (await preferenceStore.ReadAsync("guest",true)).Json!=previous)
                throw new InvalidOperationException("Concurrent eligibility changed held copies");
            // Separate mutation, live proof, eligibility and durable hold
            // assertions. A failed fixture write is not a failed data gate.
            if(!await Eval(core,"(()=>{state.createdAt='2026-02-02T00:00:00Z';save();return true;})()"))
                throw new InvalidOperationException("Fresh lineage fixture write failed");
            await Require(core,"(()=>{const r="+NativeDurableCheckpoint.ReadScript+";return r?.scope==='guest'&&JSON.parse(r.backupJson).state.createdAt==='2026-02-02T00:00:00Z';})()",
                "Fresh lineage fixture not persisted",5);
            if(await preferenceCheckpoint.ReadResumeSnapshotAsync("guest") is not null)
                throw new InvalidOperationException("Fresh lineage unexpectedly eligible for resume");
            if(!preferenceStore.ReviewPending("guest")||(await preferenceStore.ReadAsync("guest",false)).Json!=latest||
               (await preferenceStore.ReadAsync("guest",true)).Json!=previous)
                throw new InvalidOperationException("Fresh lineage altered held recovery copies");
            // Even real progress on a newly initialized, different lineage
            // must not turn a pending recovery hold into a resume path.
            if(!await Eval(core,"(()=>{state.xp=1;save();return true;})()"))
                throw new InvalidOperationException("Fresh meaningful lineage fixture write failed");
            await Require(core,"(()=>{const r="+NativeDurableCheckpoint.ReadScript+";return r?.meaningful&&JSON.parse(r.backupJson).state.createdAt==='2026-02-02T00:00:00Z';})()",
                "Fresh meaningful lineage fixture not persisted",5);
            if(await preferenceCheckpoint.ReadResumeSnapshotAsync("guest") is not null||
               !preferenceStore.ReviewPending("guest")||(await preferenceStore.ReadAsync("guest",false)).Json!=latest||
               (await preferenceStore.ReadAsync("guest",true)).Json!=previous)
                throw new InvalidOperationException("Meaningful foreign lineage bypassed hold");
            if(!await Eval(core,"(()=>{state.createdAt='2026-01-02T00:00:00Z';state.xp=0;save();return true;})()"))
                throw new InvalidOperationException("Unable to return to original preference lineage");
            var owner=web.FindForm()??throw new InvalidOperationException("Preference recovery owner missing");
            WriteProbeStage("preference-resume-cancel");
            await DriveRecoveryWarningAsync("Michel’s Life · Recuperación","Reanudar guardado automático",false,()=>preferenceCheckpoint.ResumeCopiesAsync(owner));
            if(!preferenceStore.ReviewPending("guest")||(await preferenceStore.ReadAsync("guest",false)).Json!=latest||
               (await preferenceStore.ReadAsync("guest",true)).Json!=previous)
                throw new InvalidOperationException("Canceled preference-only resume altered copies");
            WriteProbeStage("preference-resume-stale-confirmation");
            string held=await preferenceCheckpoint.ReadResumeSnapshotAsync("guest")??throw new InvalidOperationException("Preference resume snapshot unavailable");
            if(!await Eval(core,"(()=>{state.settings.hideCompleted=false;save();return true;})()"))
                throw new InvalidOperationException("Preference edit fixture failed");
            if(await preferenceCheckpoint.ResumeConfirmedCopiesAsync("guest",held)||
                preferenceCheckpoint.LastResumeOutcome!="confirmed-snapshot-changed"||
                !preferenceStore.ReviewPending("guest")||(await preferenceStore.ReadAsync("guest",false)).Json!=latest||
                (await preferenceStore.ReadAsync("guest",true)).Json!=previous)
                throw new InvalidOperationException("Stale preference consent was not rejected: "+preferenceCheckpoint.LastResumeOutcome+" / "+preferenceCheckpoint.LastResumeChangeKind);
            if(!await Eval(core,"(()=>{state.settings.hideCompleted=true;save();return true;})()"))
                throw new InvalidOperationException("Preference fixture restore failed");
            WriteProbeStage("preference-resume-confirm");
            try{await DriveRecoveryWarningAsync("Michel’s Life · Recuperación","Reanudar guardado automático",true,()=>preferenceCheckpoint.ResumeCopiesAsync(owner));}
            catch(InvalidOperationException ex){throw new InvalidOperationException(ex.Message+" / "+preferenceCheckpoint.LastResumeOutcome+" / "+preferenceCheckpoint.LastResumeChangeKind,ex);}
            if(preferenceStore.ReviewPending("guest")||!preferenceStore.ListCopies("guest").Any(c=>c.Archive is not null))
                throw new InvalidOperationException("Explicit preference-only resume did not preserve original copies");
        }
        finally
        {
            WriteProbeStage("preference-fixture-restore");
            // Restore the earlier synthetic fixture before the full profile-loss
            // flow. This is not the tested user-facing restore operation.
            string payload=JsonSerializer.Serialize(original);
            if(!await Eval(core,"(()=>{const b=JSON.parse("+payload+");window.MLVCloudSharedStorageV30216.restoreNative(b.localStorage,b.state);save();return true;})()"))
                throw new InvalidOperationException("Synthetic fixture restoration failed");
        }
    }

    private const string RecoveryDomainProof="""
        (()=>{const m=state.missions.find(m=>m.id==='synthetic-native-recovery');
          return !!m&&m.type==='daily'&&m.days.includes(3)&&m.v30106ProjectId==='synthetic-recovery-project'&&
            state.settings?.hideCompleted===true&&
            state.settings.v30106Projects?.some(p=>p.id==='synthetic-recovery-project'&&p.missionIds.includes(m.id)&&p.notes==='Synthetic project notes')&&
            state.v30162StoryChapters?.some(c=>c.id==='synthetic-recovery-chapter'&&c.moments.some(x=>x.id==='synthetic-recovery-moment'&&x.detail==='Synthetic moment detail'))&&
            state.v30162FocusSessions?.some(x=>x.id==='synthetic-recovery-focus'&&x.elapsedMs===60000&&x.missionId===m.id);
        })()
        """;

    private static async Task ExerciseRecoveryAsync(CoreWebView2 core,WebView2 web,string root,List<string> checks)
    {
        string allowed=Path.GetFullPath(DataDirectory!);
        string profile=Path.GetFullPath(core.Environment.UserDataFolder);
        if(!Active||!string.Equals(profile,Path.Combine(allowed,"WebView2Profile"),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Recovery probe is outside its disposable profile.");
        string original=core.Source;
        if(!Local(original))throw new InvalidOperationException("Recovery probe origin invalid.");
        var store=new WindowsRecoveryStore(Path.Combine(root,"synthetic-recovery"));
        var alarmStore=new DeviceAlarmRecoveryStore(Path.Combine(root,"synthetic-alarm-recovery"));
        await core.AddScriptToExecuteOnDocumentCreatedAsync(NativeDurableCheckpoint.BootScript);
        async Task Navigate(string url)
        {
            var completed=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            EventHandler<CoreWebView2NavigationCompletedEventArgs> handler=(_,e)=>completed.TrySetResult(e.IsSuccess);
            core.NavigationCompleted+=handler;
            try
            {
                core.Navigate(url);
                if(!await completed.Task.WaitAsync(TimeSpan.FromSeconds(45)))
                    throw new InvalidOperationException("Recovery probe navigation failed.");
            }
            finally {core.NavigationCompleted-=handler;}
        }
        async Task AwaitCaptureReady()
        {
            await Require(core,"("+NativeDurableCheckpoint.ReadScript+")!==null","Recovery capture not ready",45);
        }
        static void Verify(string payload,int xp)
        {
            using var doc=JsonDocument.Parse(payload);
            var board=doc.RootElement.GetProperty("state");
            if(board.GetProperty("xp").GetInt32()!=xp||
                !board.GetProperty("missions").EnumerateArray().Any(m=>m.TryGetProperty("id",out var id)&&id.ValueKind==JsonValueKind.String&&id.GetString()=="synthetic-native-recovery"))
                throw new InvalidOperationException("Recovery mission or XP not preserved.");
            using var journal=JsonDocument.Parse(doc.RootElement.GetProperty("localStorage").GetProperty("michelsLife.journal.v30184").GetString()!);
            if(journal.RootElement.GetProperty("2026-01-01").GetProperty("body").GetString()!="Synthetic recovery fixture")
                throw new InvalidOperationException("Recovery journal not preserved.");
        }
        await Navigate(original);
        await AwaitCaptureReady();
        await Require(core,"window.__MLVRecoveryMissingAtBoot===false","Original synthetic board missing before cleaning");
        await ExercisePreferenceOnlyRecoveryAsync(core,web,root);
        checks.Add("native-recovery-preference-only-resume");
        await Navigate(original);
        await AwaitCaptureReady();
        await VerifyDeviceLanguageAsync(core,root,true);
        checks.Add("native-device-language-explicit-choice-persisted");
        if(!await Eval(core,"""
            (()=>{const m=makeMission('Synthetic recovery fixture','order','daily','easy',[1,2,3,4,5]);m.id='synthetic-native-recovery';
            m.v30106ProjectId='synthetic-recovery-project';
            state.missions.push(m);state.xp=137;state.settings.hideCompleted=true;
            state.settings.v30106Projects=[...(state.settings.v30106Projects||[]),{id:'synthetic-recovery-project',name:'Synthetic project',description:'Synthetic recovery',notes:'Synthetic project notes',status:'active',targetDate:'',missionIds:[m.id],contractKeys:[],createdAt:'2026-01-01T00:00:00Z'}];
            state.v30162StoryChapters=[...(state.v30162StoryChapters||[]),{id:'synthetic-recovery-chapter',name:'Synthetic chapter',motto:'Synthetic',startDate:'2026-01-01',endDate:'2026-01-02',status:'closed',createdAt:'2026-01-01T00:00:00Z',moments:[{id:'synthetic-recovery-moment',title:'Synthetic moment',detail:'Synthetic moment detail',date:'2026-01-01',at:'2026-01-01T12:00:00Z'}]}];
            state.v30162FocusSessions=[...(state.v30162FocusSessions||[]),{id:'synthetic-recovery-focus',date:'2026-01-01',startedAt:'2026-01-01T12:00:00Z',endedAt:'2026-01-01T12:01:00Z',elapsedMs:60000,status:'completed',missionId:m.id,missionName:m.name,category:m.category,chapterId:'synthetic-recovery-chapter',preset:'custom'}];
            save();
            localStorage.setItem('michelsLife.journal.v30184',JSON.stringify({'2026-01-01':{title:'Synthetic recovery',body:'Synthetic recovery fixture'}}));
            return true;})()
            """))throw new InvalidOperationException("Could not create synthetic recovery fixture.");
        await Require(core,"window.MichelsLifeAlarms?.recoveryReady?.()===true","Alarm recovery API not ready");
        if(!await Eval(core,"(()=>{const a=window.MichelsLifeAlarms;if(!a.open())return false;const set=(id,v)=>{const e=document.getElementById(id);e.value=v;e.dispatchEvent(new Event('change',{bubbles:true}));};const count=a.records().length;set('mlv-alarm-name','Synthetic scheduled alarm');set('mlv-alarm-time','23:59');set('mlv-alarm-repeat','daily');document.getElementById('mlv-alarm-form').requestSubmit();a.close();return a.records().length===count+1;})()"))throw new InvalidOperationException("Could not create normal alarm recovery fixture");
        const string inactiveAId="11111111-1111-1111-1111-111111111111",inactiveBId="22222222-2222-2222-2222-222222222222";
        if(!await Eval(core,"""
            (()=>{for(const [id,mission] of [['11111111-1111-1111-1111-111111111111','synthetic-inactive-A'],['22222222-2222-2222-2222-222222222222','synthetic-inactive-B']]){
              const b={missions:[{id:mission}],xp:71};localStorage.setItem('michelsLife.supabase.localAccount.v30218.'+id,JSON.stringify({version:2,ownerId:id,snapshot:{cloudPayloadVersion:2,state:b,localStorage:{vida_rpg_personal_progress_v2:JSON.stringify(b)}},meta:{private:'synthetic-vault-meta-excluded'}}));}return true;})()
            """))throw new InvalidOperationException("Could not seed inactive account vault fixtures");
        using var checkpoint=new NativeDurableCheckpoint(web,store,_=>{},alarmStore);
        async Task CaptureFixture(int xp,bool previousExpected)
        {
            // Confirm the real canonical state has been persisted and eligible
            // before flushing. No direct store write or test-only bypass.
            await AwaitCaptureReady();
            var raw=await core.ExecuteScriptAsync(NativeDurableCheckpoint.ReadScript);
            using var snapshot=JsonDocument.Parse(raw);
            var r=snapshot.RootElement;
            if(r.ValueKind!=JsonValueKind.Object||r.GetProperty("scope").GetString()!="guest"||
                !r.GetProperty("meaningful").GetBoolean())
                throw new InvalidOperationException("Recovery fixture did not reach eligible guest capture.");
            Verify(r.GetProperty("backupJson").GetString()??throw new InvalidOperationException("Missing fixture payload"),xp);
            await checkpoint.FlushAsync();
            if(!store.Exists("guest")||checkpoint.LastCaptureOutcome is not ("saved" or "unchanged"))
                throw new InvalidOperationException("Native checkpoint flush: "+checkpoint.LastCaptureOutcome);
            Verify((await store.ReadAsync("guest",false)).Json,xp);
            if(previousExpected)
            {
                if(!store.ListCopies("guest").Any(c=>c.Archive is null&&c.Previous))
                    throw new InvalidOperationException("Native checkpoint previous generation missing: "+checkpoint.LastCaptureOutcome);
                Verify((await store.ReadAsync("guest",true)).Json,137);
            }
        }
        WriteProbeStage("recovery-domain-first-copies");
        await CaptureFixture(137,false);
        if(checkpoint.LastVaultCaptureOutcome!="verified")throw new InvalidOperationException("Inactive vault projection not verified");
        var inactiveACopy=(await store.ListVerifiedCopiesAsync(inactiveAId)).Single();var inactiveBCopy=(await store.ListVerifiedCopiesAsync(inactiveBId)).Single();
        string inactiveA=(await store.ReadCopyAsync(inactiveAId,inactiveACopy)).Json,inactiveB=(await store.ReadCopyAsync(inactiveBId,inactiveBCopy)).Json;
        if(!inactiveA.Contains("synthetic-inactive-A")||inactiveA.Contains("synthetic-inactive-B")||!inactiveB.Contains("synthetic-inactive-B")||inactiveB.Contains("synthetic-inactive-A")||
           inactiveA.Contains("synthetic-vault-meta-excluded")||inactiveB.Contains("synthetic-vault-meta-excluded")||store.Exists(inactiveAId)||store.Exists(inactiveBId))
            throw new InvalidOperationException("Inactive account vault scope or projection failed");
        checks.Add("native-inactive-account-vaults-archived");
        Verify((await store.ReadAsync("guest",true)).Json,137);
        if(await alarmStore.ReadAsync(true)!=await alarmStore.ReadAsync())
            throw new InvalidOperationException("First alarm checkpoint did not seed two matching generations");
        await Require(core,RecoveryDomainProof,"Synthetic domain records not persisted");
        checks.Add("native-recovery-first-write-two-generations");
        var oldSelection=(await store.ListVerifiedCopiesAsync("guest")).Single(c=>c.Archive is null&&!c.Previous);
        string oldContent=(await store.ReadCopyAsync("guest",oldSelection)).Json;
        Verify(oldContent,137);
        if(!await Eval(core,"(state.xp=138,save(),true)"))throw new InvalidOperationException("Could not update synthetic fixture.");
        WriteProbeStage("recovery-domain-second-copy");
        await CaptureFixture(138,true);
        if(!await checkpoint.FlushForExitAsync())throw new InvalidOperationException("Verified close checkpoint was not accepted");
        checks.Add("native-recovery-two-verified-generations");
        // The selected old generation is not authenticated by date alone.
        // Change only the synthetic file timestamp to reproduce equal dates.
        string latestFile=Path.Combine(store.Folder("guest"),"latest.checkpoint");
        DateTime latestTime=File.GetLastWriteTimeUtc(latestFile);
        string boardExport=Path.Combine(root,"synthetic-board-export.json");
        try
        {
            File.SetLastWriteTimeUtc(latestFile,oldSelection.Saved);
            var currentSelection=(await store.ListVerifiedCopiesAsync("guest")).Single(c=>c.Archive is null&&!c.Previous);
            if(currentSelection.Saved!=oldSelection.Saved||currentSelection.Sha256==oldSelection.Sha256)
                throw new InvalidOperationException("Same-date board fixture did not reproduce identity conflict");
            bool rejected=false;
            try{await store.ExportCopyAsync("guest",oldSelection,boardExport);}
            catch(IOException){rejected=true;}
            if(!rejected||File.Exists(boardExport))throw new InvalidOperationException("Stale board digest exported a replacement");
            await store.ExportCopyAsync("guest",currentSelection,boardExport);
            Verify(await File.ReadAllTextAsync(boardExport),138);
            Verify((await store.ReadAsync("guest",true)).Json,137);
        }
        finally{File.SetLastWriteTimeUtc(latestFile,latestTime);}
        checks.Add("native-recovery-exact-content-selection-and-export");
        await ExerciseDeviceAudioAsync(core,true);
        checks.Add("native-device-audio-import-and-legacy-migration");
        checks.Add("native-device-audio-same-metadata-conflicts-preserved");
        string audioRoot=Path.Combine(root,"synthetic-device-audio");
        if(Directory.EnumerateDirectories(audioRoot,"alarm-*").Count()!=2)throw new InvalidOperationException("Old alarm sound was not retained");
        var alarmOwner=web.FindForm()??throw new InvalidOperationException("Native recovery owner missing");
        await ExerciseAlarmAudioPickerAsync(core,alarmOwner,root,checks);
        await ExerciseFocusIsolationAndExportAsync(core,alarmOwner,root,checks);
        string alarmsBefore=await alarmStore.ReadAsync();
        using var originalAlarms=JsonDocument.Parse(alarmsBefore);
        if(originalAlarms.RootElement.GetArrayLength()==0)throw new InvalidOperationException("Device alarm fixture missing");
        string alarmExport=Path.Combine(root,"synthetic-alarm-schedule-export.json");
        await DriveAlarmScheduleDialogAsync(checkpoint,alarmOwner,alarmExport,true,true);
        if(File.Exists(alarmExport)||await alarmStore.ReadAsync()!=alarmsBefore)
            throw new InvalidOperationException("Canceled schedule export modified files");
        await DriveAlarmScheduleDialogAsync(checkpoint,alarmOwner,alarmExport,true,false);
        if(await alarmStore.ReadExternalAsync(alarmExport)!=alarmsBefore)
            throw new InvalidOperationException("Alarm schedule export was not an exact roundtrip");
        // A real compact native dialog must keep the verified previous copy
        // exportable even when a neighboring active generation is corrupt.
        string alarmLatestPath=Path.Combine(root,"synthetic-alarm-recovery","latest.json");
        byte[] alarmLatestBytes=File.ReadAllBytes(alarmLatestPath);
        string alarmPrevious=await alarmStore.ReadAsync(true);
        string savedScheduleExport=Path.Combine(root,"synthetic-alarm-schedule-export-original.json");
        string liveBeforeCatalog=await core.ExecuteScriptAsync("window.MichelsLifeAlarms.recoverySnapshot()");
        File.Move(alarmExport,savedScheduleExport,overwrite:false);
        try
        {
            File.WriteAllText(alarmLatestPath,"{synthetic-damaged-catalog");
            await DriveAlarmScheduleDialogAsync(checkpoint,alarmOwner,alarmExport,true,false,unavailableLatest:true);
            if(await alarmStore.ReadExternalAsync(alarmExport)!=alarmPrevious||
               File.ReadAllText(alarmLatestPath)!="{synthetic-damaged-catalog"||
               await core.ExecuteScriptAsync("window.MichelsLifeAlarms.recoverySnapshot()")!=liveBeforeCatalog)
                throw new InvalidOperationException("Damaged-neighbor export changed live schedule or damaged copy");
            checks.Add("native-alarm-catalog-damaged-neighbor-previous-export");
        }
        finally
        {
            File.WriteAllBytes(alarmLatestPath,alarmLatestBytes); // restore synthetic fixture only
            if(File.Exists(alarmExport))File.Delete(alarmExport);
            File.Move(savedScheduleExport,alarmExport,overwrite:false);
        }
        string latest=(await store.ReadAsync("guest",false)).Json,previous=(await store.ReadAsync("guest",true)).Json;
        // Unload the app first so no page timer can repopulate cleared storage.
        await Navigate("about:blank");
        await core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.LocalStorage|CoreWebView2BrowsingDataKinds.IndexedDb);
        await Navigate(original);
        await AwaitCaptureReady();
        await Require(core,"window.__MLVRecoveryMissingAtBoot===true","WebView2 storage loss was not observed before initialization");
        // Same live checkpoint object: a reload after cleaning must not rely
        // on the process being restarted to invalidate the previous boot check.
        await checkpoint.FlushAsync();
        if(!store.ReviewPending(inactiveAId)||!store.ReviewPending(inactiveBId)||(await store.ReadCopyAsync(inactiveAId,inactiveACopy)).Json!=inactiveA||(await store.ReadCopyAsync(inactiveBId,inactiveBCopy)).Json!=inactiveB)
            throw new InvalidOperationException("Inactive account vault copies lost after browser storage clean");
        checks.Add("native-inactive-account-vaults-survive-clean");
        if(!store.ReviewPending("guest")||(await store.ReadAsync("guest",false)).Json!=latest||
            (await store.ReadAsync("guest",true)).Json!=previous)
            throw new InvalidOperationException("Storage cleaning did not preserve both recovery generations.");
        checks.Add("native-webview-storage-clean-freezes-recovery");
        if(await checkpoint.FlushForExitAsync())throw new InvalidOperationException("Review-held close checkpoint falsely accepted");
        WriteProbeStage("recovery-exit-cancel");
        await DriveRecoveryWarningAsync("Michel’s Life","No se pudo confirmar una copia local",false,()=>{
            if(DesktopShell.ConfirmUnverifiedExit(alarmOwner,true))throw new InvalidOperationException("Default Exit warning accepted unsafe exit");
            return Task.CompletedTask;
        });
        WriteProbeStage("recovery-exit-confirm");
        await DriveRecoveryWarningAsync("Michel’s Life","A current local board, saved-account or alarm backup could not be confirmed. Previous copies are retained.",true,()=>{
            if(!DesktopShell.ConfirmUnverifiedExit(alarmOwner,false))throw new InvalidOperationException("Explicit Exit warning choice was not accepted");
            return Task.CompletedTask;
        });
        checkpoint.ResumeAfterExitCanceled();
        checks.Add("native-recovery-close-checkpoint-verifies-both-stores");
        checks.Add("native-recovery-exit-warning-default-no-explicit-yes");
        await VerifyDeviceLanguageAsync(core,root,false);
        checks.Add("native-device-language-localstorage-clean-recovery");
        await ExerciseDeviceAudioAsync(core,false);
        checks.Add("native-device-audio-idb-clean-recovery");
        await Require(core,"window.MichelsLifeAlarms?.recoveryReady?.()===true&&window.__MLVAlarmMissingAtBoot===true","Alarm profile loss not detected");
        await checkpoint.FlushAsync();
        if(!alarmStore.ReviewPending||await alarmStore.ReadAsync()!=alarmsBefore)
            throw new InvalidOperationException("Device alarm copies not protected after cleaning");
        // Exercise the actual native import file picker and confirmation in
        // this hosted synthetic profile, never in the owner's production data.
        string beforeExternal=await core.ExecuteScriptAsync("window.MichelsLifeAlarms.recoverySnapshot()");
        var copiesBeforeConsent=alarmStore.ListCopies().ToArray();
        await DriveAlarmScheduleDialogAsync(checkpoint,alarmOwner,alarmExport,false,false,cancelConfirmation:true,archive:true);
        if(await core.ExecuteScriptAsync("window.MichelsLifeAlarms.recoverySnapshot()")!=beforeExternal||await alarmStore.ReadAsync()!=alarmsBefore||
           !alarmStore.ReviewPending||!alarmStore.ListCopies().SequenceEqual(copiesBeforeConsent))
            throw new InvalidOperationException("Canceled local alarm copy consent changed state or archive");
        await DriveAlarmScheduleDialogAsync(checkpoint,alarmOwner,alarmExport,false,true);
        if(await core.ExecuteScriptAsync("window.MichelsLifeAlarms.recoverySnapshot()")!=beforeExternal||await alarmStore.ReadAsync()!=alarmsBefore)
            throw new InvalidOperationException("Canceled alarm import modified live or durable schedule");
        string importedAlarms=await alarmStore.ReadExternalAsync(alarmExport);
        if(importedAlarms!=alarmsBefore)throw new InvalidOperationException("External alarm copy changed");
        var staleAlarmPlan=await checkpoint.ReadAlarmMergePlanAsync(importedAlarms)??throw new InvalidOperationException("Alarm consent plan missing");
        await DriveAlarmScheduleDialogAsync(checkpoint,alarmOwner,alarmExport,false,false,cancelConfirmation:true);
        if(await core.ExecuteScriptAsync("window.MichelsLifeAlarms.recoverySnapshot()")!=beforeExternal||await alarmStore.ReadAsync()!=alarmsBefore||!alarmStore.ReviewPending)
            throw new InvalidOperationException("Canceled alarm confirmation modified live or durable schedule");
        await DriveAlarmScheduleDialogAsync(checkpoint,alarmOwner,alarmExport,false,false);
        string restoredAlarms=await alarmStore.ReadAsync();
        using var alarmResult=JsonDocument.Parse(restoredAlarms);
        if(alarmResult.RootElement.GetArrayLength()!=originalAlarms.RootElement.GetArrayLength()||
            alarmResult.RootElement.EnumerateArray().Any(x=>x.GetProperty("enabled").GetBoolean())||alarmStore.ReviewPending)
            throw new InvalidOperationException("Recovered alarms must remain disabled");
        string ids=JsonSerializer.Serialize(originalAlarms.RootElement.EnumerateArray().Select(x=>x.GetProperty("id").GetString()));
        string alarmProof="(()=>{const expected="+ids+";const rows=window.MichelsLifeAlarms?.records?.()||[];return rows.length===expected.length&&expected.every(id=>rows.some(x=>x.id===id&&!x.enabled));})()";
        await Require(core,alarmProof,"Recovered alarm schedule not applied");
        var alarmCopiesBeforeRepeat=alarmStore.ListCopies().ToArray();
        if(await checkpoint.MergeAlarmSnapshotAsync(importedAlarms,confirmedPlan:staleAlarmPlan)||
           !alarmStore.ListCopies().SequenceEqual(alarmCopiesBeforeRepeat)||await alarmStore.ReadAsync()!=restoredAlarms)
            throw new InvalidOperationException("Stale alarm consent accepted a different schedule revision");
        checks.Add("native-device-alarm-stale-consent-rejected");
        if(!await checkpoint.MergeAlarmSnapshotAsync(await alarmStore.ReadExternalAsync(alarmExport)))
            throw new InvalidOperationException("Repeated external alarm import not confirmed");
        if(!alarmStore.ListCopies().SequenceEqual(alarmCopiesBeforeRepeat))
            throw new InvalidOperationException("Repeated import rotated or archived unchanged alarm generations");
        await Require(core,alarmProof,"Repeated external file import duplicated or enabled a schedule");
        checks.Add("native-device-alarm-external-roundtrip-disabled-idempotent");
        checks.Add("native-device-alarm-schedule-dialog-compact-cancel-export-import");
        var copiesBeforeArchiveConsent=alarmStore.ListCopies().ToArray();
        await DriveAlarmScheduleDialogAsync(checkpoint,alarmOwner,alarmExport,false,false,archive:true);
        if(await alarmStore.ReadAsync()!=restoredAlarms||!alarmStore.ListCopies().SequenceEqual(copiesBeforeArchiveConsent))
            throw new InvalidOperationException("Confirmed unchanged local alarm copy unexpectedly rotated or modified data");
        checks.Add("native-device-alarm-local-copy-explicit-cancel-and-consent");
        DeviceAlarmRecoveryStore.Copy? preservedAlarm=null;
        foreach(var copy in alarmStore.ListCopies().Where(x=>x.Archive is not null&&x.Generation=="latest.json"))
        {
            if(await alarmStore.ReadCopyAsync(copy)==alarmsBefore){preservedAlarm=copy;break;}
        }
        if(preservedAlarm is null||!await checkpoint.RestoreAlarmCopyAsync(preservedAlarm))
            throw new InvalidOperationException("Preserved alarm generation not recoverable");
        await Require(core,alarmProof,"Repeated archived alarm recovery duplicated or enabled a schedule");
        checks.Add("native-device-alarm-archive-recovery-idempotent");
        // First cancel the real board confirmation, then accept through the
        // actual installed host restore-point writer. No direct JS restore.
        string beforeBoard=await core.ExecuteScriptAsync("localStorage.getItem('vida_rpg_personal_progress_v2')");
        // The same installed app opens its real compact WinForms recovery
        // selector with one damaged synthetic copy. Select previous, cancel
        // at the actual confirmation, verify neither live board nor disk changed.
        string damagedBoardFile=Path.Combine(store.Folder("guest"),"latest.checkpoint");
        byte[] originalBoardBytes=File.ReadAllBytes(damagedBoardFile);
        DateTime originalBoardStamp=File.GetLastWriteTimeUtc(damagedBoardFile);
        try
        {
            WriteProbeStage("board-catalog-damaged-neighbor");
            File.WriteAllText(damagedBoardFile,"{synthetic-damaged-board-catalog");
            await DriveBoardRecoveryDialogAsync(checkpoint,alarmOwner,core,false,unavailableLatest:true);
            if(File.ReadAllText(damagedBoardFile)!="{synthetic-damaged-board-catalog"||
               (await store.ReadAsync("guest",true)).Json!=previous||!store.ReviewPending("guest")||
               await core.ExecuteScriptAsync("localStorage.getItem('vida_rpg_personal_progress_v2')")!=beforeBoard)
                throw new InvalidOperationException("Damaged-board picker changed live board or verified previous copy");
            checks.Add("native-board-catalog-damaged-neighbor-cancel");
        }
        finally
        {
            File.WriteAllBytes(damagedBoardFile,originalBoardBytes); // only the isolated fixture
            File.SetLastWriteTimeUtc(damagedBoardFile,originalBoardStamp);
        }
        await DriveBoardRecoveryDialogAsync(checkpoint,alarmOwner,core,false);
        if(await core.ExecuteScriptAsync("localStorage.getItem('vida_rpg_personal_progress_v2')")!=beforeBoard||
            !store.ReviewPending("guest")||(await store.ReadAsync("guest",false)).Json!=latest||(await store.ReadAsync("guest",true)).Json!=previous)
            throw new InvalidOperationException("Canceled board recovery changed state or copies");
        await DriveBoardRecoveryDialogAsync(checkpoint,alarmOwner,core,true);
        checks.Add("native-recovery-board-dialog-cancel-restore-safety-point");
        const string storedBoard="JSON.parse(localStorage.getItem('vida_rpg_personal_progress_v2')||'{}')";
        await Require(core,storedBoard+".xp===138","Restored XP missing before reload");
        await Require(core,storedBoard+".missions.some(m=>m.id==='synthetic-native-recovery')","Restored mission missing before reload");
        const string journal="JSON.parse(localStorage.getItem('michelsLife.journal.v30184')||'{}')['2026-01-01']?.body==='Synthetic recovery fixture'";
        await Require(core,journal,"Restored Journal missing before reload");
        await Navigate(original);
        await Require(core,"window.__MLVRecoveryMissingAtBoot===false","Restored board missing at next document boot");
        await Require(core,"state.xp===138","Restored native XP missing after reload");
        await Require(core,"state.missions.some(m=>m.id==='synthetic-native-recovery')","Restored native mission missing after reload");
        await Require(core,journal,"Restored native Journal missing after reload");
        WriteProbeStage("recovery-domain-restored");
        await Require(core,RecoveryDomainProof,"Restored project, Story, Focus history, habit or preference missing after reload");
        checks.Add("native-recovery-domain-records-restored");
        await Require(core,alarmProof,"Recovered disabled alarms missing after reload");
        checks.Add("native-device-alarm-recovery-disabled-and-reloaded");
        if(!store.ReviewPending("guest"))throw new InvalidOperationException("Review marker did not survive native restore reload.");
        checks.Add("native-recovery-canonical-restore-and-reload");
        await checkpoint.FlushAsync();
        string confirmed=await checkpoint.ReadResumeSnapshotAsync("guest")??throw new InvalidOperationException("Resume snapshot unavailable");
        Verify(confirmed,138);
        if(!await Eval(core,"(state.xp=139,save(),true)"))throw new InvalidOperationException("Could not change synthetic board during review");
        if(await checkpoint.ResumeConfirmedCopiesAsync("guest",confirmed)||!store.ReviewPending("guest")||
            (await store.ReadAsync("guest",false)).Json!=latest||(await store.ReadAsync("guest",true)).Json!=previous)
            throw new InvalidOperationException("Stale resume confirmation altered recovery copies");
        checks.Add("native-recovery-stale-confirmation-rejected");
        string current=await checkpoint.ReadResumeSnapshotAsync("guest")??throw new InvalidOperationException("Current resume snapshot unavailable");
        Verify(current,139);
        WriteProbeStage("recovery-board-resume-cancel");
        await DriveRecoveryWarningAsync("Michel’s Life · Recuperación","Reanudar guardado automático",false,()=>checkpoint.ResumeCopiesAsync(alarmOwner));
        if(!store.ReviewPending("guest")||(await store.ReadAsync("guest",false)).Json!=latest||(await store.ReadAsync("guest",true)).Json!=previous)
            throw new InvalidOperationException("Default No changed held recovery generations");
        WriteProbeStage("recovery-board-resume-confirm");
        await DriveRecoveryWarningAsync("Michel’s Life · Recuperación","Reanudar guardado automático",true,()=>checkpoint.ResumeCopiesAsync(alarmOwner));
        if(store.ReviewPending("guest"))throw new InvalidOperationException("Confirmed board resume failed");
        // Stop periodic capture again so the following fixture still proves the hint.
        await checkpoint.FlushAsync();
        checks.Add("native-recovery-resume-warning-default-no-explicit-yes");
        Verify((await store.ReadAsync("guest",false)).Json,139);
        var archived=store.ListCopies("guest").Where(x=>x.Archive is not null).ToArray();
        bool preservedLatest=false,preservedPrevious=false;
        foreach(var copy in archived)
        {
            string archivedJson=(await store.ReadAsync("guest",copy.Previous,copy.Archive)).Json;
            preservedLatest|=archivedJson==latest;preservedPrevious|=archivedJson==previous;
        }
        if(!preservedLatest||!preservedPrevious)throw new InvalidOperationException("Resumed native board lost prior generations");
        if(!await Eval(core,"(state.xp=140,save(),true)"))throw new InvalidOperationException("Could not create post-resume checkpoint");
        // Flush stopped the periodic timer before the confirmed resume. This
        // save must reach durable storage through the real fixed message hint.
        bool hinted=false;
        var hintDeadline=DateTime.UtcNow.AddSeconds(10);
        while(DateTime.UtcNow<hintDeadline)
        {
            using var observed=JsonDocument.Parse((await store.ReadAsync("guest",false)).Json);
            if(observed.RootElement.GetProperty("state").GetProperty("xp").GetInt32()==140){hinted=true;break;}
            await Task.Delay(100);
        }
        if(!hinted)throw new InvalidOperationException("Save hint did not reach native durable checkpoint");
        checks.Add("native-save-hint-checkpoint-without-periodic-flush");
        Verify((await store.ReadAsync("guest",false)).Json,140);
        Verify((await store.ReadAsync("guest",true)).Json,139);
        await Navigate(original);
        await AwaitCaptureReady();
        await Require(core,"state.xp===140","Post-resume checkpoint state missing after reload");
        await Require(core,journal,"Post-resume Journal missing after reload");
        if(store.ReviewPending("guest"))throw new InvalidOperationException("Review unexpectedly returned after verified resume");
        checks.Add("native-recovery-confirmed-resume-rotates-and-reloads");
        // Prepare the next synthetic board and alarm write through the exact
        // production staging primitive; leave the verified bytes unpublished.
        // The runner terminates this actual installed process before restart.
        var nextBoard=System.Text.Json.Nodes.JsonNode.Parse((await store.ReadAsync("guest",false)).Json)!;
        nextBoard["state"]!["xp"]=141;
        var embedded=System.Text.Json.Nodes.JsonNode.Parse(nextBoard["localStorage"]!["vida_rpg_personal_progress_v2"]!.GetValue<string>())!;
        embedded["xp"]=141;nextBoard["localStorage"]!["vida_rpg_personal_progress_v2"]=embedded.ToJsonString();
        string next=nextBoard.ToJsonString();WindowsRecoveryStore.Validate(next);
        string boardFile=Path.Combine(store.Folder("guest"),"latest.checkpoint");
        await VerifiedBackupFile.StageRotationAsync(boardFile,WindowsRecoveryStore.Pack(WindowsRecoveryStore.Scope("guest"),next));
        string invalidStage=Path.Combine(store.Folder("guest"),".mlv-backup-"+Guid.NewGuid().ToString("N")+".part");
        File.WriteAllText(invalidStage,"{synthetic-incomplete");
        var nextAlarms=System.Text.Json.Nodes.JsonNode.Parse(await alarmStore.ReadAsync())!.AsArray();
        var newAlarm=nextAlarms[0]!.DeepClone();
        newAlarm["id"]="synthetic-interrupted-alarm";newAlarm["enabled"]=true;
        nextAlarms.Add(newAlarm);
        string nextAlarmPayload=nextAlarms.ToJsonString();DeviceAlarmRecoveryStore.Validate(nextAlarmPayload);
        await VerifiedBackupFile.StageRotationAsync(Path.Combine(root,"synthetic-alarm-recovery","latest.json"),DeviceAlarmRecoveryStore.Pack(nextAlarmPayload));
        // Prove that unresolved stages freeze the actual live-profile bridge,
        // not only a later startup after WebView storage has been removed.
        string heldLatest=(await store.ReadAsync("guest",false)).Json,heldPrevious=(await store.ReadAsync("guest",true)).Json;
        string heldAlarms=await alarmStore.ReadAsync(),heldPriorAlarms=await alarmStore.ReadAsync(true);
        await checkpoint.FlushAsync();
        if(!store.ReviewPending("guest")||!alarmStore.ReviewPending||
            checkpoint.LastCaptureOutcome!="review-pending"||checkpoint.LastAlarmCaptureOutcome!="review-pending"||
            (await store.ReadAsync("guest",false)).Json!=heldLatest||(await store.ReadAsync("guest",true)).Json!=heldPrevious||
            await alarmStore.ReadAsync()!=heldAlarms||await alarmStore.ReadAsync(true)!=heldPriorAlarms)
            throw new InvalidOperationException("Unreviewed stage did not hold live capture");
        var available=(await store.ListVerifiedCopiesAsync("guest")).Where(c=>c.Interrupted is not null).ToArray();
        if(available.Length!=1||(await store.ReadCopyAsync("guest",available[0])).Json!=next||
            (await store.ReadAsync("guest",false)).Json==next||alarmStore.ListCopies().Count(c=>VerifiedBackupFile.IsStageName(c.Generation))!=1)
            throw new InvalidOperationException("Verified staging fixture did not preserve active generations");
        checks.Add("native-recovery-verified-staging-before-interruption");
    }

    // Second process after the runner removed the entire disposable WebView2
    // directory. Use the same production stores and checkpoint bridge; the
    // canonical board restore is synthetic, not approval of a real user dialog.
    private static async Task RunRestartRecoveryAsync(Form form,WebView2 web,StartupSurface startup,bool navigationSucceeded)
    {
        string root=_root!,status="FAIL",error="";
        var checks=new List<string>();
        try
        {
            var core=web.CoreWebView2;
            string profile=Path.GetFullPath(core.Environment.UserDataFolder);
            if(!navigationSucceeded||!Local(core.Source)||!string.Equals(profile,Path.Combine(DataDirectory!,"WebView2Profile"),StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Restart profile isolation failed");
            if(!await startup.Ready.WaitAsync(TimeSpan.FromSeconds(85))||!startup.Passed)
                throw new InvalidOperationException("Restart startup surface failed");
            await Require(core,"window.__MLVRecoveryMissingAtBoot===true&&window.__MLVAlarmMissingAtBoot===true","Fresh process did not detect missing board and alarms");
            await Require(core,"!!document.querySelector('#mlv200Onboarding [data-mlv200-onboard=empty]')","Restart onboarding unavailable",60);
            Onboarding.Arm();
            try
            {
                await ClickVisible(core,"#mlv200Onboarding [data-mlv200-onboard=empty]","Restart onboarding obstructed");
                await Require(core,"localStorage.getItem('michelsLife.onboarding.v30200')==='done' && !document.querySelector('#mlv200Onboarding')","Restart onboarding not persisted");
                if(!Onboarding.Confirmed||Onboarding.Unexpected)throw new InvalidOperationException("Restart onboarding confirmation failed");
            }
            finally{Onboarding.Disarm();}
            var store=new WindowsRecoveryStore(Path.Combine(root,"synthetic-recovery"));
            var alarmStore=new DeviceAlarmRecoveryStore(Path.Combine(root,"synthetic-alarm-recovery"));
            string latest=(await store.ReadAsync("guest",false)).Json,previous=(await store.ReadAsync("guest",true)).Json;
            string alarmPayload=await alarmStore.ReadAsync();
            using(var a=JsonDocument.Parse(latest))
            using(var b=JsonDocument.Parse(previous))
                if(a.RootElement.GetProperty("state").GetProperty("xp").GetInt32()!=140||
                    b.RootElement.GetProperty("state").GetProperty("xp").GetInt32()!=139)
                    throw new InvalidOperationException("Restart checkpoint generations invalid");
            using var checkpoint=new NativeDurableCheckpoint(web,store,_=>{},alarmStore);
            await Require(core,"("+NativeDurableCheckpoint.ReadScript+")!==null","Restart checkpoint not ready",45);
            await Require(core,"window.MichelsLifeAlarms?.recoveryReady?.()===true","Restart alarm API not ready");
            await checkpoint.FlushAsync();
            if(!store.ReviewPending("guest")||!alarmStore.ReviewPending||
                (await store.ReadAsync("guest",false)).Json!=latest||(await store.ReadAsync("guest",true)).Json!=previous||
                await alarmStore.ReadAsync()!=alarmPayload)
                throw new InvalidOperationException("Restart replaced pre-cleanup recovery data");
            checks.Add("native-full-profile-restart-preserves-generations");
            foreach(var (id,mission,foreign) in new[]{("11111111-1111-1111-1111-111111111111","synthetic-inactive-A","synthetic-inactive-B"),("22222222-2222-2222-2222-222222222222","synthetic-inactive-B","synthetic-inactive-A")})
            {
                var copy=(await store.ListVerifiedCopiesAsync(id)).Single();string inactivePayload=(await store.ReadCopyAsync(id,copy)).Json;
                if(!store.ReviewPending(id)||store.Exists(id)||!inactivePayload.Contains(mission)||inactivePayload.Contains(foreign)||inactivePayload.Contains("synthetic-vault-meta-excluded"))
                    throw new InvalidOperationException("Inactive vault lost or activated during full profile restart");
            }
            checks.Add("native-inactive-account-vaults-survive-full-profile-restart");
            var staged=(await store.ListVerifiedCopiesAsync("guest")).Where(c=>c.Interrupted is not null&&c.Archive is null).ToArray();
            if(staged.Length!=1)throw new InvalidOperationException("Interrupted board not independently recoverable");
            string interruptedBoard=(await store.ReadCopyAsync("guest",staged[0])).Json;
            using(var recovered=JsonDocument.Parse(interruptedBoard))
                if(recovered.RootElement.GetProperty("state").GetProperty("xp").GetInt32()!=141)
                    throw new InvalidOperationException("Interrupted board generation changed");
            string exported=Path.Combine(root,"synthetic-interrupted-board-export.json");
            await store.ExportCopyAsync("guest",staged[0],exported);
            if(await File.ReadAllTextAsync(exported)!=interruptedBoard||
                !VerifiedBackupFile.StageNames(store.Folder("guest")).Any(x=>File.ReadAllText(Path.Combine(store.Folder("guest"),x))=="{synthetic-incomplete"))
                throw new InvalidOperationException("Interrupted export or incomplete stage preservation failed");
            var stagedAlarm=alarmStore.ListCopies().Single(c=>c.Archive is null&&VerifiedBackupFile.IsStageName(c.Generation));
            string interruptedAlarms=await alarmStore.ReadCopyAsync(stagedAlarm);
            if(!await checkpoint.RestoreAlarmCopyAsync(stagedAlarm))throw new InvalidOperationException("Restart interrupted alarm restore failed");
            checks.Add("native-interrupted-write-recovery-after-forced-process-stop");
            string payload=JsonSerializer.Serialize(interruptedBoard);
            if(!await Eval(core,"(()=>{const b=JSON.parse("+payload+");window.MLVCloudSharedStorageV30216.restoreNative(b.localStorage,b.state);save();return true;})()"))
                throw new InvalidOperationException("Restart board restore failed");
            var loaded=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            EventHandler<CoreWebView2NavigationCompletedEventArgs> onReload=(_,e)=>loaded.TrySetResult(e.IsSuccess);
            core.NavigationCompleted+=onReload;
            try{core.Reload();if(!await loaded.Task.WaitAsync(TimeSpan.FromSeconds(45)))throw new InvalidOperationException("Restart restore reload failed");}
            finally{core.NavigationCompleted-=onReload;}
            await Require(core,"state.xp===141&&state.missions.some(m=>m.id==='synthetic-native-recovery')","Restart interrupted board missing after reload");
            await Require(core,RecoveryDomainProof,"Restart project, Story, Focus history, habit or preference missing");
            await Require(core,"JSON.parse(localStorage.getItem('michelsLife.journal.v30184')||'{}')['2026-01-01']?.body==='Synthetic recovery fixture'","Restart journal missing");
            using var alarms=JsonDocument.Parse(interruptedAlarms);
            string ids=JsonSerializer.Serialize(alarms.RootElement.EnumerateArray().Select(x=>x.GetProperty("id").GetString()));
            await Require(core,"(()=>{const expected="+ids+";const rows=window.MichelsLifeAlarms?.records?.()||[];return expected.length>0&&rows.length===expected.length&&expected.every(id=>rows.some(x=>x.id===id&&!x.enabled));})()","Restart recovered alarm schedule missing");
            if(!store.ReviewPending("guest")||alarmStore.ReviewPending)throw new InvalidOperationException("Restart review state invalid");
            checks.Add("native-full-profile-restart-restores-and-reloads");
            await ExerciseDeviceAudioAsync(core,false);
            if(Directory.EnumerateDirectories(Path.Combine(root,"synthetic-device-audio"),"alarm-*").Count()!=2)
                throw new InvalidOperationException("Prior alarm audio generation missing after full profile restart");
            checks.Add("native-device-audio-full-profile-restart");
            await VerifyDeviceLanguageAsync(core,root,false);
            checks.Add("native-device-language-full-profile-restart");
            status="PASS";Environment.ExitCode=0;
        }
        catch(Exception ex){error=ex.GetType().Name+": "+ex.Message;}
        finally
        {
            File.WriteAllText(Path.Combine(root,"restart-result.json"),JsonSerializer.Serialize(new {status,error,checks,pid=Environment.ProcessId,onboarding_confirmed=Onboarding.Confirmed,unexpected_dialog=Onboarding.Unexpected}));
            form.BeginInvoke(new Action(form.Close));
        }
    }

    internal const string PaletteTemporalScript = """
        (() => {
         const owner=window.ColorThemeV30184, nav=window.LeftNavV30171, i18n=window.MichelsLifeI18n;
         if(!owner?.persist||!nav?.route||!i18n?.setLanguage||!window.MLColorFloatingPreview)throw Error('palette probe API missing');
         const key='michelsLife.granadaColorPreview.v1', prior={palette:owner.current(),preset:localStorage.getItem('michelsLife.themePreset.v343'),language:i18n.language,cache:localStorage.getItem(key)};
         const gold='#d6b86a', purple='#a779ff', text='#e1ecfb', expected='rgb(214, 184, 106)', expectedText='rgb(225, 236, 251)';
         owner.persist({gold,accent2:purple,text},'');
         nav.route('settings');nav.activateSetting('general');
         let running=false,restored=false,startAt=0,last=0;
         const report={status:'prepared',frames:0,brandFrames:0,headingFrames:0,badFrames:0,elapsedMs:0,maxGapMs:0,firstBad:null};
         const visible=el=>{if(!el)return false;const r=el.getBoundingClientRect(),s=getComputedStyle(el);return r.width>0&&r.height>0&&s.visibility!=='hidden'&&s.display!=='none'};
         function sample(now){
          if(!running)return;
          report.frames++;
          if(last)report.maxGapMs=Math.max(report.maxGapMs,Math.round(now-last));
          last=now;
          const mismatch=[];
          for(const [name,el] of [['html',document.documentElement],['body',document.body]]){
           const cs=getComputedStyle(el);
           for(const token of ['--gold','--ui-gold','--theme-gold','--ml-gold']){
            const v=cs.getPropertyValue(token).trim().toLowerCase();
            if(v!==gold)mismatch.push(name+':'+token+'='+v.slice(0,30));
           }
           for(const token of ['--text','--ui-text','--preset-text']){const v=cs.getPropertyValue(token).trim().toLowerCase();if(v!==text)mismatch.push(name+':'+token+'='+v.slice(0,30));}
          }
          for(const [label,el] of [['brand',document.querySelector('#v30171Sidebar .v30171-brand-title')],['heading',document.querySelector('#tab-settings.active [data-v30171-pane].active .v30171-pane-title')]]){
           if(!visible(el))continue;
           report[label+'Frames']++;
           const c=getComputedStyle(el).color;
           if(c!==(label==='brand'?expected:expectedText))mismatch.push(label+':'+c.slice(0,40));
          }
          if(mismatch.length){report.badFrames++;if(!report.firstBad)report.firstBad=mismatch.slice(0,10)}
          requestAnimationFrame(sample);
         }
         function restore(){
          if(restored)return;
          restored=true;running=false;
          if(prior.cache===null)localStorage.removeItem(key);else localStorage.setItem(key,prior.cache);
          owner.persist(prior.palette,prior.preset||'');
          i18n.setLanguage(prior.language);
          nav.route('dashboard');
         }
         window.__mlv265Probe={
          start(){
           if(running)throw Error('palette sample already running');
           // The historical cache intentionally differs from the newer canonical
           // palette; neither rendering nor navigation may promote this stale value.
           localStorage.setItem(key,JSON.stringify({gold:purple}));
           startAt=performance.now();running=true;report.status='running';
           requestAnimationFrame(sample);
          },
          finish(){
           report.elapsedMs=Math.round(performance.now()-startAt);
           report.status=report.badFrames===0&&report.frames>=50&&report.brandFrames>=30&&report.headingFrames>=30&&report.elapsedMs>=10000&&report.maxGapMs<=1500?'PASS':'FAIL';
           restore();return report;
          },
          abort:restore
         };
         return true;
        })()
        """;

    private static async Task ExercisePaletteTemporalAsync(CoreWebView2 core,string root,List<string> checks)
    {
        await Require(core,"!!window.ColorThemeV30184&&!!window.MLColorFloatingPreview&&!!window.MichelsLifeI18n","Palette probe API unavailable");
        if(!await Eval(core,PaletteTemporalScript))throw new InvalidOperationException("Palette fixture failed");
        try
        {
            await Task.Delay(650); // settle the explicitly selected synthetic color, not navigation
            await core.ExecuteScriptAsync("window.__mlv265Probe.start()");
            bool es=await Eval(core,"window.MichelsLifeI18n.language==='es'");
            foreach(string lang in new[]{es?"en":"es",es?"es":"en"})
            {
                await ClickVisible(core,"#tab-settings.active [data-v30171-pane=general] [data-mlv-language-choice='"+lang+"']","Language choice not clickable during temporal palette probe");
                await Require(core,"window.MichelsLifeI18n.language==="+JsonSerializer.Serialize(lang),"Language did not change during palette probe");
                await Task.Delay(300);
            }
            foreach(string route in new[]{"dashboard","calendar","journal","story","settings"})
            {
                await core.ExecuteScriptAsync("window.LeftNavV30171.route("+JsonSerializer.Serialize(route)+")");
                await Task.Delay(250);
            }
            await core.ExecuteScriptAsync("window.LeftNavV30171.activateSetting('general')");
            await Task.Delay(10000); // observe idle as well as transitions
            var raw=await core.ExecuteScriptAsync("window.__mlv265Probe.finish()");
            await File.WriteAllTextAsync(Path.Combine(root,"palette-temporal.json"),raw);
            using var doc=JsonDocument.Parse(raw);
            if(doc.RootElement.GetProperty("status").GetString()!="PASS")
                throw new InvalidOperationException("Native palette temporal regression: "+raw);
            checks.Add("native-language-navigation-palette-stable");
        }
        finally { await core.ExecuteScriptAsync("window.__mlv265Probe?.abort()"); }
    }

    private static async Task RunAsync(Form form, WebView2 web, StartupSurface startup, bool navigationSucceeded)
    {
        var root = _root!;
        var core = web.CoreWebView2;
        var captures = new List<object>();
        var checks = new List<string>();
        string status = "FAIL", error = "", stage = "initialization";
        void SetStage(string next){stage=next;WriteProbeStage(next);}
        var aboutMetrics = new List<JsonElement>();
        var resizeMetrics = new List<object>();
        object? displayMetrics = null;
        try
        {
            SetStage("initialization");
            if (!navigationSucceeded || !Local(core.Source)) throw new InvalidOperationException("Initial navigation failed");
            // Do not let synthetic onboarding clicks bypass the native startup
            // cover. The installed app must paint and release it itself.
            if (!await startup.Ready.WaitAsync(TimeSpan.FromSeconds(85)) || !startup.Passed)
                throw new InvalidOperationException("Native startup surface was not painted and released after local UI readiness");
            await Require(core,"window.__MICHELSLIFE_INSTALL_LANGUAGE__==="+JsonSerializer.Serialize(startup.InstallLanguage),"Installer language bridge disagrees with native startup");
            await Require(core, "!!(window.LeftNavV30171 && document.querySelector('#v30171Sidebar'))", "Desktop interface unavailable", 60);
            // Complete only the fresh synthetic profile's onboarding through its actual UI.
            await Require(core, "!!document.querySelector('#mlv200Onboarding [data-mlv200-onboard=empty]')", "Fresh onboarding action unavailable", 60);
            // A DOM .click() is not trusted browser input; WebView2 may suppress a confirm.
            // Resolve a visible, hit-tested target and send only fixed mouse commands to
            // this isolated local WebView (no debugging port and no external JS input).
            var pointJson = await core.ExecuteScriptAsync("""
                (() => {
                  const b = document.querySelector('#mlv200Onboarding [data-mlv200-onboard=empty]');
                  if (!b || b.disabled) return null;
                  b.scrollIntoView({block:'center',inline:'center'});
                  const r=b.getBoundingClientRect(), x=r.left+r.width/2, y=r.top+r.height/2;
                  return r.width>0 && r.height>0 && x>=0 && y>=0 && x<innerWidth && y<innerHeight &&
                    b.contains(document.elementFromPoint(x,y)) ? {x,y} : null;
                })()
                """);
            using var point = JsonDocument.Parse(pointJson);
            if (point.RootElement.ValueKind != JsonValueKind.Object)
                throw new InvalidOperationException("Fresh onboarding action is obstructed or not visible");
            var x = point.RootElement.GetProperty("x").GetDouble();
            var y = point.RootElement.GetProperty("y").GetDouble();
            Onboarding.Arm();
            try
            {
                await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                    JsonSerializer.Serialize(new {type="mousePressed", x, y, button="left", buttons=1, clickCount=1}));
                await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                    JsonSerializer.Serialize(new {type="mouseReleased", x, y, button="left", buttons=0, clickCount=1}));
                var deadline = DateTime.UtcNow.AddSeconds(15);
                while (!Onboarding.Confirmed && !Onboarding.Unexpected && DateTime.UtcNow < deadline)
                    await Task.Delay(100);
                if (!Onboarding.Confirmed || Onboarding.Unexpected)
                    throw new InvalidOperationException("Expected fresh onboarding confirmation was not accepted");
            }
            finally { Onboarding.Disarm(); }
            await Require(core, "localStorage.getItem('michelsLife.onboarding.v30200')==='done' && !document.querySelector('#mlv200Onboarding')", "Onboarding did not finish");
            checks.Add("fresh-onboarding-confirmed-and-persisted");
            await Require(core, "!!window.MichelsLifeAlarms && typeof window.MichelsLifeAlarms.quickAlarm==='function'", "Alarm API unavailable");
            if (!await Eval(core, "(()=>{const a=window.MichelsLifeAlarms;if(!a.open())return false;const set=(id,v)=>{const e=document.getElementById(id);e.value=v;e.dispatchEvent(new Event('change',{bubbles:true}));};const count=a.records().length;set('mlv-alarm-name','Synthetic scheduled alarm');set('mlv-alarm-time','23:59');set('mlv-alarm-repeat','daily');document.getElementById('mlv-alarm-form').requestSubmit();a.close();return a.records().length===count+1;})()")) throw new InvalidOperationException("Synthetic scheduled alarm not saved");
            if(!await Eval(core,"(()=>{const a=window.MichelsLifeAlarms,before=a.recoverySnapshot();return a.quickAlarm(60)&&a.quickRecords().length===1&&a.records().length===1&&a.recoverySnapshot()===before;})()"))
                throw new InvalidOperationException("Temporary quick alarm entered durable schedule");
            var idJson = await core.ExecuteScriptAsync("JSON.stringify(window.MichelsLifeAlarms.records().map(a=>a.id))");
            // The fixed one-hour fixture is synthetic; do not write its content to the manifest.
            var ids = JsonSerializer.Deserialize<string>(idJson) ?? "[]";
            var expected = JsonSerializer.Deserialize<string[]>(ids) ?? Array.Empty<string>();
            if (expected.Length != 1) throw new InvalidOperationException("Unexpected synthetic alarm count");
            checks.Add("synthetic-alarm-created");
            var loaded = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            EventHandler<CoreWebView2NavigationCompletedEventArgs> onReload = (_, e) => loaded.TrySetResult(e.IsSuccess);
            core.NavigationCompleted += onReload;
            try
            {
                core.Reload();
                if (!await loaded.Task.WaitAsync(TimeSpan.FromSeconds(45))) throw new InvalidOperationException("Reload failed");
            }
            finally { core.NavigationCompleted -= onReload; }
            await Require(core, "!!window.MichelsLifeAlarms && typeof window.MichelsLifeAlarms.records==='function'", "Alarm API missing after reload", 60);
            // Initialization may be delayed; the persisted record must be the same ID.
            await Require(core, $"window.MichelsLifeAlarms.records().some(a=>a.id==={JsonSerializer.Serialize(expected[0])})", "Synthetic alarm missing after reload");
            await Require(core,"window.MichelsLifeAlarms.quickRecords().length===0&&window.MichelsLifeAlarms.records().length===1","Temporary alarm survived reload");
            checks.Add("synthetic-alarm-persisted-after-reload");
            SetStage("language-navigation-palette-temporal");
            await ExercisePaletteTemporalAsync(core,root,checks);
            SetStage("floating-focus-mini");
            await Require(core,"!!window.FocusStoryV30162 && typeof window.FocusStoryV30162.startFocus==='function'","Focus API unavailable");
            // Use the real, isolated synthetic profile's existing timer engine.
            await core.ExecuteScriptAsync("window.FocusStoryV30162.resetFocus();window.FocusStoryV30162.startFocus()");
            await Require(core,"!!document.querySelector('#mlv-desktop-focus-immersive:not([hidden])')","Focus screen unavailable");
            await Require(core,"!document.querySelector('.mlv-focus-sound-details').open","Advanced audio must start closed");
            var musicBefore=await core.ExecuteScriptAsync("window.MichelsLifeFocusAudio.sceneId()");
            await ClickVisible(core,".mlv-focus-quick-completion [data-mlv-audio=next-ambient]","Visible next-track control not clickable");
            await Require(core,$"window.MichelsLifeFocusAudio.sceneId()!=={musicBefore}","Visible next-track control did not change selection");
            await ClickVisible(core,".mlv-focus-quick-completion [data-mlv-audio=toggle-ambient]","Visible music playback not clickable");
            await Require(core,"!!window.MichelsLifeFocusAudio.ambientPlayback() && !window.MichelsLifeFocusAudio.ambientPlayback().paused","Visible play did not start audio");
            await ClickVisible(core,".mlv-focus-quick-completion [data-mlv-audio=toggle-ambient]","Visible music pause not clickable");
            await Require(core,"!window.MichelsLifeFocusAudio.ambientPlayback() || window.MichelsLifeFocusAudio.ambientPlayback().paused","Visible pause did not pause music");
            await Require(core,"window.FocusStoryV30162.focusState().status==='running' && !document.querySelector('.mlv-focus-sound-details').open","Music controls changed timer or opened advanced");
            // Stop only music to ensure a deterministic start for the mini test.
            await core.ExecuteScriptAsync("window.MichelsLifeFocusAudio.stopAmbient()");
            checks.Add("visible-focus-music-transport-with-advanced-closed");
            using(var mini=new NativeFocusMini(form,web,()=>{form.Show();form.WindowState=FormWindowState.Normal;},false))
            {
                async Task WaitMini(Func<bool> predicate,string failure)
                {
                    var limit=DateTime.UtcNow.AddSeconds(12);
                    do {
                        await mini.RefreshAsync();
                        if(predicate())return;
                        await Task.Delay(120);
                    }while(DateTime.UtcNow<limit);
                    throw new InvalidOperationException(failure);
                }
                form.WindowState=FormWindowState.Minimized;
                await WaitMini(()=>mini.ProbeWindow.Visible,"Mini did not appear after minimize");
                if(!mini.ProbeWindow.Visible||!mini.ProbeWindow.TopMost||mini.ProbeWindow.ShowInTaskbar||
                    mini.ProbeClock.Length<5)throw new InvalidOperationException("Floating native focus did not appear");
                if(!mini.ProbeTextFits)throw new InvalidOperationException("Native mini clock or button text clipped");
                await Require(core,"!!window.MichelsLifeFocusAudio && window.MichelsLifeFocusAudio.canNavigateAmbient()","Ambient catalog missing");
                bool es=await Eval(core,"window.MichelsLifeI18n?.language==='es'");
                if(mini.ProbePrevious.Text!="‹"||mini.ProbeNext.Text!="›"||
                    mini.ProbePrevious.AccessibleName!=(es?"Pista anterior":"Previous track")||
                    mini.ProbeNext.AccessibleName!=(es?"Pista siguiente":"Next track")||
                    !Screen.FromRectangle(mini.ProbeWindow.Bounds).WorkingArea.Contains(mini.ProbeWindow.Bounds))
                    throw new InvalidOperationException("Mini transport labels or actual work area invalid");
                var beforeTrack=await core.ExecuteScriptAsync("window.MichelsLifeFocusAudio.sceneId()");
                // With polling disabled, retain a genuinely stale rendered
                // snapshot while the authoritative owner selects another track.
                if(!await Eval(core,"window.MichelsLifeFocusAudio.moveAmbient(1)===true"))
                    throw new InvalidOperationException("Synthetic owner could not change ambient selection");
                var changedTrack=await core.ExecuteScriptAsync("window.MichelsLifeFocusAudio.sceneId()");
                if(changedTrack==beforeTrack)throw new InvalidOperationException("Synthetic music owner did not change selection");
                mini.ProbeNext.PerformClick();
                await WaitMini(()=>mini.ProbeIdle,"Stale native click did not settle");
                await Require(core,$"window.MichelsLifeFocusAudio.sceneId()==={changedTrack}","Stale native next mutated new music selection");
                mini.ProbePrevious.PerformClick();
                await Require(core,$"window.MichelsLifeFocusAudio.sceneId()==={beforeTrack}","Native previous music did not restore prior canonical selection");
                await WaitMini(()=>mini.ProbeIdle,"Native previous command did not settle");
                checks.Add("native-mini-distinct-transport-and-stale-command-rejected");
                mini.ProbeNext.PerformClick();
                await Require(core,$"JSON.stringify(window.MichelsLifeFocusAudio.sceneId())!==JSON.stringify({beforeTrack})","Native next music did not change canonical selection");
                await WaitMini(()=>mini.ProbeIdle&&mini.ProbeMusicToggle.Enabled,"Native next music did not reconcile");
                // Track selection may start music by design. Reconcile a
                // deterministic stopped state through the canonical owner.
                await core.ExecuteScriptAsync("window.MichelsLifeFocusAudio.stopAmbient()");
                await WaitMini(()=>mini.ProbeIdle&&mini.ProbeMusicToggle.Enabled&&
                    (mini.ProbeMusicToggle.Text=="Play music"||mini.ProbeMusicToggle.Text=="Reproducir música"),
                    "Native music control not reconciled to stopped owner");
                mini.ProbeMusicToggle.PerformClick();
                await Require(core,"!!window.MichelsLifeFocusAudio.ambientPlayback() && !window.MichelsLifeFocusAudio.ambientPlayback().paused","Native music play did not reach canonical owner");
                await WaitMini(()=>mini.ProbeIdle&&mini.ProbeMusicToggle.Enabled&&
                    (mini.ProbeMusicToggle.Text.Contains("Pausar")||mini.ProbeMusicToggle.Text.Contains("Pause")),"Native music control not reconciled");
                mini.ProbeMusicToggle.PerformClick();
                // Synthesized sound stops on toggle; recorded track pauses.
                await Require(core,"!window.MichelsLifeFocusAudio.ambientPlayback() || window.MichelsLifeFocusAudio.ambientPlayback().paused","Native music pause failed");
                await Require(core,"window.FocusStoryV30162.focusState().status==='running'","Music changed timer state");
                await WaitMini(()=>mini.ProbeIdle&&mini.ProbeMusicToggle.Enabled,"Native music button unavailable after pause");
                await Task.Delay(350);
                // Screen capture of the actual standalone topmost native window,
                // not a mock-up or WebView screenshot. Synthetic hosted CI only.
                var b=mini.ProbeWindow.Bounds;
                using(var image=new System.Drawing.Bitmap(b.Width,b.Height))
                {
                    using(var graphics=System.Drawing.Graphics.FromImage(image))
                        graphics.CopyFromScreen(b.Location,System.Drawing.Point.Empty,b.Size);
                    image.Save(Path.Combine(root,"windows-mini-pomodoro.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                mini.ProbeToggle.PerformClick();
                await Require(core,"window.FocusStoryV30162.focusState().status==='paused'","Native mini pause not reflected in owner");
                await WaitMini(()=>mini.ProbeToggle.Enabled&&(mini.ProbeToggle.Text=="Resume"||mini.ProbeToggle.Text=="Reanudar"),"Mini did not show paused state");
                mini.ProbeToggle.PerformClick();
                await Require(core,"window.FocusStoryV30162.focusState().status==='running'","Native mini resume not reflected in owner");
                await WaitMini(()=>mini.ProbeToggle.Enabled&&(mini.ProbeToggle.Text=="Pause"||mini.ProbeToggle.Text=="Pausar"),"Mini did not show resumed state");
                mini.ProbeDismiss.PerformClick();
                await mini.RefreshAsync();
                if(mini.ProbeWindow.Visible||form.IsDisposed||
                    !await Eval(core,"window.FocusStoryV30162.focusState().status==='running'"))
                    throw new InvalidOperationException("Dismiss closed or paused the application");
                mini.ShowRequested();
                await WaitMini(()=>mini.ProbeWindow.Visible,"Dismissed mini did not reopen");
                mini.ProbeWindow.Close(); // OS close/Alt+F4 uses the same hide-only path.
                if(mini.ProbeWindow.IsDisposed||mini.ProbeWindow.Visible||form.IsDisposed||
                    !await Eval(core,"window.FocusStoryV30162.focusState().status==='running'"))
                    throw new InvalidOperationException("Native mini close changed session or app lifetime");
                mini.ShowRequested();
                await WaitMini(()=>mini.ProbeWindow.Visible,"Mini did not reopen after OS close");
                mini.ProbeOpen.PerformClick();
                if(form.WindowState==FormWindowState.Minimized||mini.ProbeWindow.Visible||form.IsDisposed)
                    throw new InvalidOperationException("Mini did not restore the main window");
                // Closing the main form into the tray is represented by Hide in
                // the isolated probe, without enabling production tray/registry.
                form.Hide();mini.ShowRequested();
                await WaitMini(()=>mini.ProbeWindow.Visible,"Hidden main form did not expose mini");
                string phaseBefore=await core.ExecuteScriptAsync("JSON.stringify([window.FocusStoryV30162.focusState().status,window.FocusStoryV30162.focusState().deadlineAt])");
                if(!await mini.SuspendInteractionAsync()||mini.ProbeWindow.Visible)
                    throw new InvalidOperationException("Mini did not suspend for close checkpoint");
                mini.ShowRequested();
                await mini.ChangeAsync(); // deliberately invoke stale native action
                await mini.RefreshAsync();
                if(mini.ProbeWindow.Visible||!mini.Enabled||
                   await core.ExecuteScriptAsync("JSON.stringify([window.FocusStoryV30162.focusState().status,window.FocusStoryV30162.focusState().deadlineAt])")!=phaseBefore)
                    throw new InvalidOperationException("Suspended mini changed the live session or preference");
                mini.ResumeInteraction();
                await WaitMini(()=>mini.ProbeWindow.Visible,"Canceled close did not restore eligible mini");
                mini.Enabled=false;
                if(mini.ProbeWindow.Visible)throw new InvalidOperationException("Mini preference did not hide it");
                form.Show();form.WindowState=FormWindowState.Normal;
                // Starting Focus opens the existing immersive surface. Leave
                // it by its real, hit-tested minimize action before the Home
                // check; resetting the clock alone intentionally does not
                // dismiss that UI.
                if(await Eval(core,"!!document.querySelector('#mlv-desktop-focus-immersive:not([hidden])')"))
                    await ClickVisible(core,"#mlv-desktop-focus-immersive [data-focus-action=minimize]","Existing Focus minimize action not clickable");
                await Require(core,"!document.querySelector('#mlv-desktop-focus-immersive:not([hidden])')","Focus overlay did not minimize");
                await core.ExecuteScriptAsync("window.FocusStoryV30162.resetFocus()");
                await Require(core,"!document.querySelector('#mlv-desktop-focus-immersive:not([hidden])') && window.FocusStoryV30162.focusState().status==='ready'","Focus did not return to navigable ready state");
            }
            checks.Add("native-floating-focus-pause-resume-dismiss-restore-hide");
            checks.Add("native-floating-focus-close-keeps-app-and-session");
            checks.Add("native-floating-focus-text-fit-and-music-control");
            checks.Add("native-mini-close-checkpoint-suspension-preserves-session");

            SetStage("focus-completion-notification");
            // Expire the actual canonical timer on an isolated synthetic
            // profile; no parallel native deadline and no fabricated event.
            var api = "window.FocusStoryV30162";
            await core.ExecuteScriptAsync($"{api}.applyPreset('QA',25,5);{api}.focusState().v30165AutoBreak=false;{api}.startFocus()");
            await Require(core,$"{api}.focusState().status==='running'","Completion fixture did not start");
            form.Hide();
            Rectangle? occupiedMini=null;
            using(var notice=new NativeFocusCompletionNotice(form,()=>{form.Show();form.WindowState=FormWindowState.Normal;},()=>occupiedMini))
            {
                await core.ExecuteScriptAsync($"{api}.focusState().deadlineAt=Date.now()-1");
                async Task<JsonElement> TakeCompletion()
                {
                    for(int i=0;i<32;i++)
                    {
                        using var eventDoc=JsonDocument.Parse(await core.ExecuteScriptAsync(NativeFocusCompletionNotice.ReadEventScript));
                        if(eventDoc.RootElement.ValueKind!=JsonValueKind.Object)break;
                        var e=eventDoc.RootElement;
                        if(e.GetProperty("type").GetString()=="completed")return e.Clone();
                    }
                    throw new InvalidOperationException("Canonical timer did not emit completion");
                }
                var completed=await TakeCompletion();
                bool es=completed.GetProperty("spanish").GetBoolean();
                if(!notice.TryShow(completed,es)||!notice.ProbeWindow.Visible||
                    !notice.ProbeWindow.TopMost||notice.ProbeWindow.ShowInTaskbar||form.Visible||
                    notice.ProbeTitle!=NativeFocusCompletionNotice.Copy("Sesión terminada: descanso listo",es).Title)
                    throw new InvalidOperationException("Completion notice not visible with hidden app");
                await Require(core,$"{api}.focusState().mode==='break' && {api}.focusState().status==='ready'","Completion changed phase incorrectly");
                // Validate both completion types and both languages at each
                // scale using exactly the real layout path, then restore the
                // canonical event's copy and actual monitor DPI for capture.
                foreach(int dpi in new[]{96,120,144,192})
                    foreach(bool spanish in new[]{false,true})
                        foreach(string detail in new[]{"Sesión terminada: descanso listo","Descanso terminado: nuevo bloque listo"})
                        {
                            notice.ProbeRender(detail,spanish,dpi);
                            if(!notice.ProbeTextFits||!notice.ProbeOpen.Enabled||!notice.ProbeDismiss.Enabled)
                                throw new InvalidOperationException("Completion notice text/buttons clipped at "+dpi+" DPI");
                        }
                notice.ProbeRender("Sesión terminada: descanso listo",es,notice.ProbeWindow.DeviceDpi);
                if(!notice.ProbeTextFits)throw new InvalidOperationException("Actual completion notice clipped");
                var noticeWork=Screen.FromControl(form).WorkingArea;
                if(!noticeWork.Contains(notice.ProbeWindow.Bounds))
                    throw new InvalidOperationException("Completion notice outside work area");
                // The real visible card and the running mini timer would
                // share the bottom-right anchor. Exercise that occupied area
                // and move it while visible; never cover timer controls.
                occupiedMini=new Rectangle(noticeWork.Right-380,noticeWork.Bottom-240,362,222);
                notice.RefreshPlacement();
                if(!noticeWork.Contains(notice.ProbeWindow.Bounds)||notice.ProbeWindow.Bounds.IntersectsWith(occupiedMini.Value))
                    throw new InvalidOperationException("Completion notice overlays running mini");
                occupiedMini=new Rectangle(noticeWork.Right-380,noticeWork.Top+10,362,222);
                notice.RefreshPlacement();
                if(!noticeWork.Contains(notice.ProbeWindow.Bounds)||notice.ProbeWindow.Bounds.IntersectsWith(occupiedMini.Value))
                    throw new InvalidOperationException("Completion notice failed to avoid moved mini");
                occupiedMini=null;notice.RefreshPlacement();
                await Task.Delay(300);
                var noticeBounds=notice.ProbeWindow.Bounds;
                using(var bitmap=new System.Drawing.Bitmap(noticeBounds.Width,noticeBounds.Height))
                {
                    using(var graphics=System.Drawing.Graphics.FromImage(bitmap))
                        graphics.CopyFromScreen(noticeBounds.Location,System.Drawing.Point.Empty,noticeBounds.Size);
                    bitmap.Save(Path.Combine(root,"windows-focus-completion.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                using(var drained=JsonDocument.Parse(await core.ExecuteScriptAsync(NativeFocusCompletionNotice.ReadEventScript)))
                    if(drained.RootElement.ValueKind!=JsonValueKind.Null)
                        throw new InvalidOperationException("Completion duplicated after event drain");
                notice.ProbeDismiss.PerformClick();
                if(notice.ProbeWindow.Visible||form.Visible||form.IsDisposed)
                    throw new InvalidOperationException("Dismiss changed app lifetime");
                await core.ExecuteScriptAsync($"{api}.startFocus();{api}.focusState().deadlineAt=Date.now()-1");
                var rest=await TakeCompletion();
                if(!notice.TryShow(rest,rest.GetProperty("spanish").GetBoolean())||
                    notice.ProbeTitle!=NativeFocusCompletionNotice.Copy("Descanso terminado: nuevo bloque listo",es).Title)
                    throw new InvalidOperationException("Break completion notice not distinct");
                if(!notice.ProbeTextFits)throw new InvalidOperationException("Break completion notice clipped");
                notice.ProbeOpen.PerformClick();
                if(!form.Visible||notice.ProbeWindow.Visible||form.IsDisposed)
                    throw new InvalidOperationException("Completion open action failed");
                await Require(core,$"{api}.focusState().mode==='work' && {api}.focusState().status==='ready'","Break did not return to ready work");
                if(await Eval(core,"!!document.querySelector('#mlv-desktop-focus-immersive:not([hidden])')"))
                    await ClickVisible(core,"#mlv-desktop-focus-immersive [data-focus-action=minimize]","Completion fixture could not minimize Focus");
            }
            checks.Add("native-focus-completion-visible-while-hidden");
            checks.Add("native-focus-completion-single-event-and-break-distinction");
            checks.Add("native-focus-completion-bilingual-dpi-text-and-control-fit");
            checks.Add("native-focus-completion-does-not-cover-active-mini");


            form.WindowState = FormWindowState.Normal;
            await Task.Delay(400);
            SetStage("display-capacity");
            var screen=Screen.FromControl(form);
            var work=screen.WorkingArea;
            var minimum=form.MinimumSize;
            var maximum=form.MaximumSize;
            displayMetrics=new {screenWidth=screen.Bounds.Width,screenHeight=screen.Bounds.Height,
                workWidth=work.Width,workHeight=work.Height,minWidth=minimum.Width,minHeight=minimum.Height,
                maxWidth=maximum.Width,maxHeight=maximum.Height,dpi=form.DeviceDpi,
                actualWindowWidth=form.Width,actualWindowHeight=form.Height,windowState=form.WindowState.ToString()};
            // Old fixed 1500x950 and 1200x800 requests both exceeded this
            // runner's 1028x749 CSS viewport; Windows clamped both to the same size.
            var wide=NativeAboutEvidence.ChooseWindow(work.Width,work.Height,minimum.Width,minimum.Height,maximum.Width,maximum.Height,false);
            var compact=NativeAboutEvidence.ChooseWindow(work.Width,work.Height,minimum.Width,minimum.Height,maximum.Width,maximum.Height,true);
            int wideWidth=0,wideHeight=0;
            foreach (var size in new[] { (Id:"wide", Width:wide.Width, Height:wide.Height), (Id:"compact", Width:compact.Width, Height:compact.Height) })
            {
                SetStage(size.Id+"-resize");
                form.WindowState=FormWindowState.Normal;
                form.SetBounds(work.Left,work.Top,size.Width,size.Height);
                form.PerformLayout();
                web.PerformLayout();
                // Measure the actual local native WebView's CSS viewport after
                // layout. Require a stable result, and for compact require a
                // meaningful decrease before any capture can be called valid.
                var resizeDeadline=DateTime.UtcNow.AddSeconds(15);
                int vw=0,vh=0,previousWidth=0,previousHeight=0,stable=0;
                while(DateTime.UtcNow<resizeDeadline)
                {
                    if(!Local(core.Source)) throw new InvalidOperationException("Probe origin changed");
                    using var doc=JsonDocument.Parse(await core.ExecuteScriptAsync("({width:innerWidth,height:innerHeight})"));
                    vw=doc.RootElement.GetProperty("width").GetInt32();
                    vh=doc.RootElement.GetProperty("height").GetInt32();
                    stable=(vw==previousWidth&&vh==previousHeight)?stable+1:0;
                    previousWidth=vw;previousHeight=vh;
                    if(stable>=2&&vw>=640&&vh>=480&&
                        (size.Id=="wide"||NativeAboutEvidence.DistinctViewports(wideWidth,wideHeight,vw,vh))) break;
                    await Task.Delay(250);
                }
                resizeMetrics.Add(new {viewport=size.Id,requestedWidth=size.Width,requestedHeight=size.Height,
                    actualWindowWidth=form.Width,actualWindowHeight=form.Height,webWidth=web.ClientSize.Width,webHeight=web.ClientSize.Height,
                    viewportWidth=vw,viewportHeight=vh,workWidth=work.Width,workHeight=work.Height,
                    minWidth=minimum.Width,minHeight=minimum.Height,maxWidth=maximum.Width,maxHeight=maximum.Height,
                    dpi=form.DeviceDpi,windowState=form.WindowState.ToString()});
                if(stable<2||vw<640||vh<480||form.WindowState!=FormWindowState.Normal||
                    (size.Id=="compact"&&!NativeAboutEvidence.DistinctViewports(wideWidth,wideHeight,vw,vh)))
                    throw new InvalidOperationException("Native resize did not produce the requested distinct desktop viewport");
                if(size.Id=="wide"){wideWidth=vw;wideHeight=vh;}
                await Require(core, "!!window.LeftNavV30171 && !!document.querySelector('#v30171Sidebar')", "Sidebar not ready");
                SetStage(size.Id+"-home");
                await ClickVisible(core,"#v30171PrimaryNav [data-tab=dashboard]","Home navigation not clickable");
                await Require(core, """(() => {const nav=document.querySelector('#v30171Sidebar .v30171-brand-mark img');const tab=document.querySelector('#tab-dashboard.active');const visible=e=>!!e&&!e.hidden&&e.getBoundingClientRect().width>0&&e.getBoundingClientRect().height>0&&getComputedStyle(e).display!=='none'&&getComputedStyle(e).visibility==='visible';const chapter=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero');const focus=document.querySelector('#mlv-desktop-focus-launcher:not([hidden]),#mlv-desktop-mini-focus:not([hidden])');return !!(nav?.naturalWidth>20&&nav.getBoundingClientRect().width>60&&visible(tab)&&visible(chapter)&&visible(focus));})()""", "Home brand/content missing");
                // Exercise a synthetic active chapter, not the empty placeholder.
                await Require(core, """
                  (()=>{const api=window.FocusStoryV30162,v=window.VisualSystemV30189;
                    if(!api||!v)return false;
                    if(!api.activeChapter?.()){
                      const created=api.createChapter('Synthetic visual chapter','Synthetic scene regression',new Date().toISOString().slice(0,10));
                      if(!created?.ok)return false;
                    }
                    state.settings.manualStage='night';applyStage();
                    if(v.chapter()!=='dark_kingdom'&&!v.setChapter('dark_kingdom'))return false;
                    window.ChapterHomeNavV30163?.renderChapterCard?.();
                    v.applyChapter(false);return true;
                  })()
                  ""","Active chapter fixture unavailable");
                await Require(core, """
                  (()=>{const h=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero'),a=h?.querySelector('#mlv184ChapterArt');
                    return !!(a?.complete&&a.naturalWidth>0&&a.currentSrc===a.dataset.mlv189Scene&&new URL(a.currentSrc).pathname.endsWith('/sky/chapter_scene_packs/dark_kingdom/night.jpg')&&h.dataset.mlv189Art==='loaded'&&getComputedStyle(a).visibility==='visible'&&getComputedStyle(a).opacity==='1'&&a.getBoundingClientRect().width>100);
                  })()
                  ""","Installed chapter artwork failed to decode or show",25);
                await Require(core, """
                  (()=>{const h=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero'),a=h?.querySelector('#mlv184ChapterArt'),src=a?.currentSrc;
                    if(!a?.naturalWidth)return false;
                    h.dataset.v30165HeroSig='native-chapter-refresh-fixture';
                    window.ChapterHomeNavV30163.renderChapterCard();
                    const next=h.querySelector('#mlv184ChapterArt');
                    return next===a&&next.currentSrc===src&&next.naturalWidth>0&&!!h.querySelector('#mlv184ChapterShade')?.style.background;
                  })()
                  ""","Installed chapter refresh destroyed decoded artwork");
                checks.Add("native-chapter-decoded-art-retained-"+size.Id);
                await VerifyChapterPixels();
                checks.Add("native-chapter-painted-art-contribution-"+size.Id);
                await core.ExecuteScriptAsync("window.scrollTo(0,0)");
                await Capture("home",size.Id);
                SetStage(size.Id+"-alarm-no-scroll");
                await ExerciseAlarmNoScrollAsync(core,size.Id,checks);
                SetStage(size.Id+"-about-header");
                // The fixed header must remain outside the scrollable workspace
                // and clickable after scrolling, not merely visible in Settings.
                await Require(core,"""(() => {const h=document.querySelector('#mlvDesktopAppHeader'),b=h?.querySelector('button');if(!b)return false;const r=b.getBoundingClientRect();return h.parentElement===document.body&&getComputedStyle(h).position==='fixed'&&r.width>=60&&r.height>=28&&r.left>=0&&r.top>=0&&r.right<=innerWidth&&r.bottom<=innerHeight&&b.contains(document.elementFromPoint(r.left+r.width/2,r.top+r.height/2));})()""","Fixed About header missing or obstructed");
                await core.ExecuteScriptAsync("window.scrollTo(0,Math.min(500,document.documentElement.scrollHeight-innerHeight))");
                await Require(core,"""(() => {const b=document.querySelector('#mlvDesktopAppHeader button');if(!b)return false;const r=b.getBoundingClientRect();return r.top>=0&&r.bottom<=innerHeight&&b.contains(document.elementFromPoint(r.left+r.width/2,r.top+r.height/2));})()""","About header not accessible after scroll");
                SetStage(size.Id+"-about-navigation");
                await ClickVisible(core,"#mlvDesktopAppHeader [data-mlv-desktop-about]","About navigation not clickable");
                await Require(core,"!!document.querySelector('#tab-settings.active [data-v30171-pane=about].active')","About pane did not activate");
                // Verify the real navigation result. Do not scroll in the probe:
                // a test-only scroll could hide the actual user-facing route bug.
                await Task.Delay(1250);
                SetStage(size.Id+"-about-identity");
                // Measure a fixed allowlist of booleans and dimensions only. Never export DOM,
                // private text, URLs, localStorage, session data or arbitrary JavaScript results.
                var deadline=DateTime.UtcNow.AddSeconds(30);
                JsonElement metrics=default;
                while (DateTime.UtcNow < deadline)
                {
                    if (!Local(core.Source)) throw new InvalidOperationException("Probe origin changed");
                    var raw=await core.ExecuteScriptAsync(NativeAboutEvidence.MetricsScript);
                    using(var doc=JsonDocument.Parse(raw)) metrics=doc.RootElement.Clone();
                    if(NativeAboutEvidence.Accept(metrics)) break;
                    await Task.Delay(300);
                }
                if(metrics.ValueKind==JsonValueKind.Object) aboutMetrics.Add(metrics);
                if(!NativeAboutEvidence.Accept(metrics))
                    throw new InvalidOperationException("About native identity checks failed; see bounded about_metrics");
                await Capture("about",size.Id);
            }
            if (captures.Count != 4 || Onboarding.Unexpected) throw new InvalidOperationException("Incomplete native capture or unexpected dialog");
            SetStage("native-recovery-storage-clean");
            await ExerciseRecoveryAsync(core,web,root,checks);
            SetStage("complete");
            status = "PASS";
            Environment.ExitCode = 0;
        }
        catch (Exception ex) { error = ex.GetType().Name + ": " + ex.Message; }
        finally
        {
            string stagedResult=Path.Combine(root,"probe-result.pending");
            File.WriteAllText(stagedResult,
                JsonSerializer.Serialize(new {status,error,stage,last_progress_stage=_lastProbeStage,checks,captures,pid=Environment.ProcessId,recovery_profile="synthetic-profile/WebView2Profile",resize_metrics=resizeMetrics,display_metrics=displayMetrics,about_metrics=aboutMetrics,onboarding_confirmed=Onboarding.Confirmed,unexpected_dialog=Onboarding.Unexpected,startup_metrics=startup.Evidence}, new JsonSerializerOptions{WriteIndented=true}));
            File.Move(stagedResult,Path.Combine(root,"probe-result.json"),overwrite:false);
            if(status!="PASS")form.BeginInvoke(new Action(form.Close));
        }

        // Compare pixels from the real installed WebView2 compositor, not DOM metadata.
        // Keep all production shade/opacity settings; remove only the actual art layer.
        async Task VerifyChapterPixels()
        {
            await Require(core,"""
                (()=>{const h=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero');
                if(!h)return false;h.scrollIntoView({block:'center'});
                const s=document.createElement('style');s.id='nativeChapterPixelFreeze';
                s.textContent='#mlv184ChapterArt,#mlv184FogA,#mlv184FogB,#mlv184Beam{animation:none!important;transition:none!important}';
                document.head.append(s);return true;})()
                ""","Native Chapter pixel fixture unavailable");
            try
            {
                await Task.Delay(300);
                using var geometry=JsonDocument.Parse(await core.ExecuteScriptAsync("""
                    (()=>{const h=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero'),r=h.getBoundingClientRect();
                    return {left:r.left,right:r.right,top:r.top,bottom:r.bottom,width:innerWidth,height:innerHeight};})()
                    """));
                var g=geometry.RootElement;
                using var before=new MemoryStream();
                await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,before);
                await Require(core,"""
                    (()=>{const a=document.getElementById('mlv184ChapterArt');
                    const s=document.getElementById('nativeChapterPixelFreeze');
                    s.textContent+='#v176StatusPanel #mlv184ChapterArt{opacity:0!important;visibility:hidden!important}';
                    return getComputedStyle(a).opacity==='0'&&getComputedStyle(a).visibility==='hidden';})()
                    ""","Native Chapter negative pixel control did not hide art");
                await Task.Delay(300);
                using var after=new MemoryStream();
                await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,after);
                before.Position=after.Position=0;
                using var x=new System.Drawing.Bitmap(before);
                using var y=new System.Drawing.Bitmap(after);
                if(x.Width!=y.Width||x.Height!=y.Height)throw new InvalidOperationException("Native Chapter capture dimensions changed");
                double sx=x.Width/g.GetProperty("width").GetDouble(),sy=x.Height/g.GetProperty("height").GetDouble();
                double left=g.GetProperty("left").GetDouble(),right=g.GetProperty("right").GetDouble(),top=g.GetProperty("top").GetDouble(),bottom=g.GetProperty("bottom").GetDouble();
                int x0=Math.Max(0,(int)Math.Ceiling((left+12)*sx)),x1=Math.Min(x.Width,(int)Math.Floor((right-12)*sx));
                int y0=Math.Max(0,(int)Math.Ceiling((top+12)*sy)),y1=Math.Min(x.Height,(int)Math.Floor((bottom-12)*sy));
                int total=0,changed=0;
                for(int row=y0;row<y1;row+=4)for(int col=x0;col<x1;col+=4)
                {
                    double fraction=(col/sx-left)/(right-left);
                    if(fraction>.18&&fraction<.82)continue;
                    var p=x.GetPixel(col,row);var q=y.GetPixel(col,row);
                    if(Math.Abs(p.R-q.R)+Math.Abs(p.G-q.G)+Math.Abs(p.B-q.B)>=24)changed++;
                    total++;
                }
                if(total<200||(double)changed/total<=.10)
                    throw new InvalidOperationException($"Native Chapter artwork obscured: {changed}/{total} sampled edge pixels changed");
            }
            finally
            {
                await core.ExecuteScriptAsync("document.getElementById('nativeChapterPixelFreeze')?.remove()");
            }
        }

        async Task Capture(string surface,string viewport)
        {
            // Wait for fonts, layout and native compositing; capture actual WebView2 render.
            await Require(core, "!document.fonts || document.fonts.status==='loaded'", "Native fonts not ready", 20);
            await Task.Delay(1200);
            var path = $"windows-{viewport}-{surface}.png";
            var full = Path.Combine(root,path);
            await using (var file = new FileStream(full,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
                await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
            var bytes = await File.ReadAllBytesAsync(full);
            if (bytes.Length < 10000 || bytes.Length < 24 || bytes[0]!=137 || bytes[1]!=80)
                throw new InvalidOperationException("Invalid native WebView2 image");
            var w = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16,4));
            var h = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20,4));
            if(w<640 || h<480 || w>3000 || h>2000) throw new InvalidOperationException("Unexpected native viewport");
            captures.Add(new {surface,viewport,path,width=w,height=h,sha256=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
                capture_method="native-webview2-capturepreview",pid=Environment.ProcessId,hwnd=form.Handle.ToInt64()});
        }
    }
}
