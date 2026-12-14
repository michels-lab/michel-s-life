using System.Text.Json;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

namespace MichelsLife;

internal sealed class NativeDurableCheckpoint : IDisposable
{
    private readonly WebView2 _web;
    private readonly WindowsRecoveryStore _store;
    private readonly DeviceAlarmRecoveryStore? _alarms;
    private bool _alarmBootChecked,_vaultBootChecked;
    private string? _vaultWarningCode;
    internal string LastVaultCaptureOutcome {get;private set;}="not-run";
    private string? _alarmWarningCode;
    private readonly Action<string> _warning;
    private readonly System.Windows.Forms.Timer _timer=new(){Interval=2000};
    private readonly System.Windows.Forms.Timer _hintTimer=new(){Interval=750};
    private bool _hintPending,_automaticSuspended;
    private const string HintMessage="mlv-native-checkpoint-v1";
    private const string AccountCheckpointChannel="mlv-native-account-checkpoint-v1";
    private static string? AccountRequestNonce(string raw)
    {
        if(raw.Length>160||!raw.StartsWith('{'))return null;
        try
        {
            using var doc=JsonDocument.Parse(raw);var r=doc.RootElement;
            if(r.ValueKind!=JsonValueKind.Object||r.EnumerateObject().Count()!=2||
               !r.TryGetProperty("channel",out var channel)||channel.ValueKind!=JsonValueKind.String||
               channel.GetString()!=AccountCheckpointChannel||!r.TryGetProperty("nonce",out var token)||
               token.ValueKind!=JsonValueKind.String)return null;
            string? nonce=token.GetString();
            return Guid.TryParseExact(nonce,"D",out _)?nonce:null;
        }catch(JsonException){return null;}
    }
    internal static bool IsHint(CoreWebView2WebMessageReceivedEventArgs e)
        =>e.WebMessageAsJson==JsonSerializer.Serialize(HintMessage)||AccountRequestNonce(e.WebMessageAsJson) is not null;
    private bool _busy,_disposed,_review,_bootChecked;
    private string? _scope,_warningCode;
    private Task? _capture;
    private ulong? _navigationId;
    private long _documentEpoch;
    private bool _selecting,_readingResume;
    private string? _capturedBoard,_capturedAlarm,_capturedVaults;
    private long _exitVerificationGeneration;
    internal string LastExitVerificationOutcome {get;private set;}="not-run";
    internal string LastResumeOutcome {get;private set;}="not-run";
    internal string LastResumeChangeKind {get;private set;}="none";
    // Fixed diagnostic categories only: never include a board, path, ID or arbitrary exception message.
    internal string LastCaptureOutcome {get;private set;}="not-run";
    internal string LastAlarmCaptureOutcome {get;private set;}="not-run";
    private static string FailureCode(Exception ex)=>ex switch
    {
        InvalidDataException e when e.Message=="Unsafe recovery field"=>"unsafe-field",
        InvalidDataException e when e.Message=="Conflicting recovery boards"=>"conflicting-board",
        InvalidDataException e when e.Message=="Invalid recovery mission identity"=>"invalid-mission-identity",
        InvalidDataException e when e.Message=="Nonshareable recovery storage"=>"storage-policy",
        InvalidDataException e when e.Message=="Invalid recovery XP"=>"invalid-xp",
        InvalidDataException=>"invalid-data",
        JsonException=>"invalid-json",
        UnauthorizedAccessException=>"access-denied",
        IOException=>"io-failed",
        _=>"capture-failed"
    };
    // The boot flag is set BEFORE app scripts initialize default state; it is
    // not based on a later empty/default board which can hide profile loss.
    internal const string BootScript="""
        (()=>{if(window.top!==window||location.origin!=='https://michelslife.local'||location.pathname!=='/index.html')return;
        try{
        // A hint contains no state, path, account, credentials or command.
        // The native host reads its existing allowlisted snapshot independently.
        Object.defineProperty(window,'__MLVRequestNativeCheckpoint',{value:()=>{
          try{if(window.top===window&&location.origin==='https://michelslife.local'&&location.pathname==='/index.html'&&window.chrome?.webview){
            window.chrome.webview.postMessage('mlv-native-checkpoint-v1');return true;}}catch(_){}return false;
        },configurable:false,writable:false});
        // Only a nonce crosses the bridge. Native independently reads the
        // actual account-bound board and acknowledges verified durable bytes.
        Object.defineProperty(window,'__MLVPreserveAccountCheckpoint',{value:()=>new Promise(resolve=>{
          try{
            if(window.top!==window||location.origin!=='https://michelslife.local'||location.pathname!=='/index.html'||!window.chrome?.webview){resolve(false);return;}
            const channel='mlv-native-account-checkpoint-v1',nonce=crypto.randomUUID(),host=window.chrome.webview;
            let timer=0,done=false;
            const finish=ok=>{if(done)return;done=true;clearTimeout(timer);host.removeEventListener('message',receive);resolve(ok===true);};
            const receive=e=>{const d=e.data;if(d?.channel===channel&&d.nonce===nonce)finish(d.ok===true);};
            host.addEventListener('message',receive);
            timer=setTimeout(()=>finish(false),15000);
            try{host.postMessage({channel,nonce});}catch(_){finish(false);}
          }catch(_){resolve(false);}
        }),configurable:false,writable:false});
        const raw=localStorage.getItem('vida_rpg_personal_progress_v2');let valid=false;
        // Inspect before migrations/defaults can erase the evidence of a corrupt
        // but parseable board. Mirror native identity and XP invariants without
        // rejecting older records just because an optional field is absent.
        try{
          const board=JSON.parse(raw||'null'),ids=new Set();
          valid=!!board&&Array.isArray(board.missions)&&
            (!Object.prototype.hasOwnProperty.call(board,'xp')||(typeof board.xp==='number'&&Number.isFinite(board.xp)&&board.xp>=0&&board.xp<=Number.MAX_SAFE_INTEGER))&&
            board.missions.every(m=>{
              if(!m||typeof m!=='object'||Array.isArray(m)||!['string','number'].includes(typeof m.id)||
                 (typeof m.id==='number'&&!Number.isFinite(m.id))||!String(m.id).trim()||ids.has(String(m.id)))return false;
              ids.add(String(m.id));return true;
            });
        }catch(_){}
        Object.defineProperty(window,'__MLVRecoveryMissingAtBoot',{value:!valid,configurable:false,writable:false});
        let alarmValid=false;
        try{
          const alarms=JSON.parse(localStorage.getItem('michelsLife.alarms.v1')||'null'),ids=new Set();
          const dateValid=v=>{
            if(typeof v!=='string'||!/^\d{4}-\d{2}-\d{2}$/.test(v))return false;
            const d=new Date(v+'T00:00:00Z');return Number.isFinite(d.getTime())&&d.toISOString().slice(0,10)===v;
          };
          alarmValid=Array.isArray(alarms)&&alarms.length<=80&&alarms.every(a=>{
            if(!a||typeof a!=='object'||typeof a.id!=='string'||!/^[a-zA-Z0-9_-]{1,64}$/.test(a.id)||ids.has(a.id)||
               typeof a.time!=='string'||!/^(?:[01]\d|2[0-3]):[0-5]\d$/.test(a.time)||
               !['once','daily','weekly'].includes(a.repeat)||typeof a.enabled!=='boolean'||
               (a.repeat==='once'&&!dateValid(a.date))||
               (a.repeat==='weekly'&&(!Array.isArray(a.days)||!a.days.length||a.days.some(d=>!Number.isInteger(d)||d<0||d>6)||new Set(a.days).size!==a.days.length))||
               (a.dueAt!==undefined&&(!Number.isSafeInteger(a.dueAt)||a.dueAt<0||(a.repeat!=='once'&&a.dueAt!==0))))return false;
            ids.add(a.id);return true;
          });
        }catch(_){}
        Object.defineProperty(window,'__MLVAlarmMissingAtBoot',{value:!alarmValid,configurable:false,writable:false});
        const owner=localStorage.getItem('michelsLife.supabase.boardOwner.v30218')||'';
        if(!valid&&owner&&localStorage.getItem('michelsLife.restoreReview.v1')===null)
            localStorage.setItem('michelsLife.restoreReview.v1',JSON.stringify({version:1,ownerId:owner,source:'native-profile-recovery',createdAt:new Date().toISOString()}));
        }catch(_){}})()
        """;
    internal const string ReadScript="""
        (()=>{try{
          if(window.top!==window||location.origin!=='https://michelslife.local'||location.pathname!=='/index.html'||
             !window.LeftNavV30171||document.documentElement.classList.contains('v3084-start-cover'))return null;
          const policy=window.MLVCloudSharedStorageV30216,auth=window.SupabaseSyncV30216;
          if(typeof policy?.capture!=='function'||typeof auth?.session!=='function')return null;
          const owner=localStorage.getItem('michelsLife.supabase.boardOwner.v30218')||'';
          const session=auth.session(),account=String(session?.user?.id||'');
          if((owner||account)&&(!owner||owner!==account))return null;
          if(session&&!account)return null;
          const local=policy.capture(),raw=local.vida_rpg_personal_progress_v2;
          if(typeof raw!=='string'||raw.length>25*1024*1024)return null;
          const board=JSON.parse(raw);if(!Array.isArray(board?.missions))return null;
          // An empty guest or newly created account must not replace a
          // previously nonempty checkpoint after cleaning or sign-out.
          const meaningful=Number(board.xp||0)>0||Number(board.coins||0)>0||Number(board.totalCoinsEarned||0)>0||
            (!!board.equipped&&typeof board.equipped==='object'&&!Array.isArray(board.equipped)&&Object.values(board.equipped).some(v=>typeof v==='string'&&v.trim().length>0))||
            ['missions','goals','history','owned','achievements','projects','chapters','premiumContracts','contracts','v30162StoryChapters','v30162FocusSessions'].some(k=>Array.isArray(board[k])&&board[k].length>0)||
            ['v30106Projects','v30106Inbox','v30106Decisions','v260DeletedMissionIds','v260DeletedMissionKeys','v259DeletedMissionIds','v259DeletedMissionKeys','deletedMissionIds','deletedMissionKeys'].some(k=>Array.isArray(board.settings?.[k])&&board.settings[k].length>0)||
            (typeof board.settings?.characterName==='string'&&!['','Player'].includes(board.settings.characterName))||
            (!!local['michelsLife.journal.v30184']&&!['{}','[]','null'].includes(local['michelsLife.journal.v30184']));
          const preferencesReady=localStorage.getItem('michelsLife.onboarding.v30200')==='done'||board.settings?.onboardingRequired===false;
          return {scope:owner||'guest',missing:window.__MLVRecoveryMissingAtBoot!==false,meaningful,preferencesReady,
            backupJson:JSON.stringify({app:"Michel's Life",type:'portable',cloudPayloadVersion:2,state:board,localStorage:local})};
        }catch(_){return null}})()
        """;
    // Project identity-bound v2 vaults; never activate them or copy metadata.
    internal const string VaultReadScript="""
        (()=>{try{
          if(window.top!==window||location.origin!=='https://michelslife.local'||location.pathname!=='/index.html')return null;
          const policy=window.MLVCloudSharedStorageV30216,auth=window.SupabaseSyncV30216;
          if(typeof policy?.allowed!=='function'||typeof auth?.session!=='function')return null;
          const owner=localStorage.getItem('michelsLife.supabase.boardOwner.v30218')||'';
          const session=auth.session(),account=String(session?.user?.id||'');
          if(owner!==account||(session&&!account))return null;
          const prefix='michelsLife.supabase.localAccount.v30218.',guest='michelsLife.supabase.localGuest.v30218',boardKey='vida_rpg_personal_progress_v2';
          const entries=[];let rejected=0,seen=0,budget=0;
          for(let i=0;i<localStorage.length;i++){
            const key=localStorage.key(i);
            if(typeof key!=='string'||(key!==guest&&!key.startsWith(prefix)))continue;
            if(++seen>64){rejected++;break;}
            try{
              const expected=key===guest?'':key.slice(prefix.length);
              if(key!==guest&&!/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/.test(expected))throw Error('identity');
              const raw=localStorage.getItem(key);
              if(typeof raw!=='string'||raw.length>8*1024*1024)throw Error('size');
              const v=JSON.parse(raw),snap=v?.snapshot,board=snap?.state,local=snap?.localStorage;
              if(v?.version!==2||v.ownerId!==expected||snap?.cloudPayloadVersion!==2||
                !board||typeof board!=='object'||Array.isArray(board)||!Array.isArray(board.missions)||
                !local||typeof local!=='object'||Array.isArray(local)||local[boardKey]!==JSON.stringify(board)||
                Object.entries(local).some(([k,value])=>typeof value!=='string'||!policy.allowed(k)))throw Error('vault');
              const backupJson=JSON.stringify({app:"Michel's Life",type:'portable',cloudPayloadVersion:2,state:board,localStorage:local});
              if(budget+backupJson.length>8*1024*1024)throw Error('budget');
              budget+=backupJson.length;entries.push({vaultKey:key,ownerId:expected,backupJson});
            }catch(_){rejected++;}
          }
          return {entries,rejected};
        }catch(_){return null}})()
        """;
    internal const string AlarmReadScript="""
        (()=>{if(window.top!==window||location.origin!=='https://michelslife.local'||location.pathname!=='/index.html')return null;
          const api=window.MichelsLifeAlarms;if(typeof api?.recoverySnapshot!=='function'||api.recoveryReady?.()!==true)return null;
          return {missing:window.__MLVAlarmMissingAtBoot!==false,snapshot:api.recoverySnapshot()};})()
        """;
    internal NativeDurableCheckpoint(WebView2 web,WindowsRecoveryStore store,Action<string> warning,DeviceAlarmRecoveryStore? alarms=null)
    {
        _web=web;_store=store;_warning=warning;_alarms=alarms;
        _web.CoreWebView2.NavigationStarting+=OnNavigationStarting;
        _web.CoreWebView2.NavigationCompleted+=OnNavigationCompleted;
        _web.CoreWebView2.WebMessageReceived+=OnHint;
        _hintTimer.Tick+=async (_,_)=>{
            _hintTimer.Stop();
            if(_disposed||_automaticSuspended||!_hintPending)return;
            if(_busy||_selecting||_navigationId.HasValue){_hintTimer.Start();return;}
            _hintPending=false;
            await CaptureAsync();
        };
        _timer.Tick+=async (_,_)=>{if(!_automaticSuspended)await CaptureAsync();};
        _timer.Start();
    }
    private async void OnHint(object? sender,CoreWebView2WebMessageReceivedEventArgs e)
    {
        if(_disposed||_navigationId.HasValue||!Local()||!LocalUri(e.Source)||!IsHint(e))return;
        string? nonce=AccountRequestNonce(e.WebMessageAsJson);
        if(nonce is not null)
        {
            long epoch=_documentEpoch;
            bool ok=false;
            try{if(!_automaticSuspended)ok=await PreserveCurrentAccountAsync(epoch);}catch{Warn("failed");}
            if(!_disposed&&!_navigationId.HasValue&&epoch==_documentEpoch&&Local())
                try{_web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new {channel=AccountCheckpointChannel,nonce,ok}));}catch{}
            return;
        }
        if(_automaticSuspended)return;
        _hintPending=true;
        // Do not reset an already running timer: sustained writes must not
        // postpone capture indefinitely. One fixed coalesced hint per interval.
        if(!_hintTimer.Enabled)_hintTimer.Start();
    }
    internal string LastOutgoingOutcome {get;private set;}="not-run";
    internal string LastOutgoingChangeKind {get;private set;}="none";
    internal string? LastOutgoingVerifiedDigest {get;private set;}
    internal async Task<bool> PreserveCurrentAccountAsync(long? confirmedEpoch=null)
    {
        long epoch=confirmedEpoch??_documentEpoch;
        LastOutgoingOutcome="not-ready";LastOutgoingChangeKind="none";LastOutgoingVerifiedDigest=null;
        bool Current()=>!_disposed&&!_navigationId.HasValue&&epoch==_documentEpoch&&Local();
        if(!Current()||_selecting||_automaticSuspended)return false;
        // Own the selection boundary BEFORE awaiting the existing capture.
        // Timer/hint callbacks must not start another capture in the gap.
        _selecting=true;
        try
        {
            if(_capture is {IsCompleted:false} capture)
                await capture.WaitAsync(TimeSpan.FromSeconds(6));
            if(!Current()||_busy)return false;
            async Task<RecoveryOutgoingCheckpoint.Snapshot?> Read()
            {
                if(!Current())return null;
                string raw=await _web.CoreWebView2.ExecuteScriptAsync(ReadScript);
                if(!Current()||raw.Length>WindowsRecoveryStore.MaxBytes*2)return null;
                using var doc=JsonDocument.Parse(raw);var snapshot=doc.RootElement;
                if(snapshot.ValueKind!=JsonValueKind.Object)return null;
                string scope=snapshot.GetProperty("scope").GetString()??"",payload=snapshot.GetProperty("backupJson").GetString()??"";
                _=WindowsRecoveryStore.Scope(scope);WindowsRecoveryStore.Validate(payload);
                return new(scope,payload,snapshot.GetProperty("meaningful").GetBoolean()||snapshot.GetProperty("preferencesReady").GetBoolean());
            }
            var result=await RecoveryOutgoingCheckpoint.PreserveLatestAsync(Read,
                candidate=>_store.PreserveOutgoingAsync(candidate.Scope,candidate.Json));
            LastOutgoingOutcome=result.Outcome;LastOutgoingChangeKind=result.ChangeKind;
            if(!Current()){LastOutgoingOutcome="document-changed";return false;}
            LastOutgoingVerifiedDigest=result.Digest;
            return result.Verified;
        }
        catch(TimeoutException){LastOutgoingOutcome="capture-timeout";return false;}
        catch(Exception ex){LastOutgoingOutcome=FailureCode(ex);Warn("failed");return false;}
        finally{_selecting=false;}
    }
    private void OnNavigationStarting(object? sender,CoreWebView2NavigationStartingEventArgs e)
    {
        _navigationId=e.NavigationId;
        _hintPending=false;_hintTimer.Stop();
        _documentEpoch++;
        _capturedBoard=_capturedAlarm=_capturedVaults=null;
        _bootChecked=false;
        _alarmBootChecked=false;_vaultBootChecked=false;LastVaultCaptureOutcome="not-run";
        _scope=null;
        _timer.Interval=2000;
    }
    private void OnNavigationCompleted(object? sender,CoreWebView2NavigationCompletedEventArgs e)
    {
        if(_navigationId==e.NavigationId)_navigationId=null;
    }
    private static bool LocalUri(string? source)=>Uri.TryCreate(source,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.Host=="michelslife.local"&&u.IsDefaultPort&&string.IsNullOrEmpty(u.UserInfo)&&u.AbsolutePath=="/index.html";
    private bool Local()=>LocalUri(_web.CoreWebView2?.Source);
    private void Warn(string code){if(_warningCode==code)return;_warningCode=code;_warning(code);}
    private void WarnAlarm(string code){if(_alarmWarningCode==code)return;_alarmWarningCode=code;_warning(code);}
    internal Task CaptureAsync()
    {
        if(_capture is {IsCompleted:false})return _capture;
        return _capture=CaptureCoreAsync();
    }
    internal async Task FlushAsync()
    {
        if(_disposed)return;
        _timer.Stop();_hintTimer.Stop();_hintPending=false;
        await CaptureAsync();
        while(_busy&&!_disposed)await Task.Delay(50);
        _vaultBootChecked=false; // reverify on explicit close
        if(!_disposed)await CaptureAsync();
    }
    internal async Task<bool> FlushForExitAsync()
    {
        _automaticSuspended=true;
        long generation=++_exitVerificationGeneration,epoch=_documentEpoch;
        bool Current()=>!_disposed&&_automaticSuspended&&generation==_exitVerificationGeneration&&
            epoch==_documentEpoch&&!_navigationId.HasValue&&Local();
        LastExitVerificationOutcome="not-verified";
        try
        {
            async Task<RecoveryExitPolicy.Revision?> Read()
            {
                if(!Current())return null;
                // All three projections are read in the same JS turn. No
                // storage changes, cache clearing or page script replacement.
                string raw=await _web.CoreWebView2.ExecuteScriptAsync("(()=>({board:("+ReadScript+"),alarms:("+
                    (_alarms is null?"null":AlarmReadScript)+"),vaults:("+VaultReadScript+")}))()");
                if(!Current()||raw.Length>WindowsRecoveryStore.MaxBytes*3)return null;
                using var doc=JsonDocument.Parse(raw);
                var r=doc.RootElement;var board=r.GetProperty("board");var alarms=r.GetProperty("alarms");var vaults=r.GetProperty("vaults");
                if(board.ValueKind!=JsonValueKind.Object||vaults.ValueKind!=JsonValueKind.Object||
                    (_alarms is not null&&alarms.ValueKind!=JsonValueKind.Object))return null;
                string? payload=board.GetProperty("backupJson").GetString();
                string? scope=board.GetProperty("scope").GetString();
                string? schedule=_alarms is null?"not-configured":alarms.GetProperty("snapshot").GetString();
                if(payload is null||scope is null||schedule is null)return null;
                return RecoveryExitPolicy.Revision.From(scope,payload,schedule,JsonSerializer.Serialize(vaults));
            }
            async Task<RecoveryExitPolicy.Revision?> Capture()
            {
                if(!Current())return null;
                await FlushAsync();
                if(!Current()||!RecoveryExitPolicy.Verified(LastCaptureOutcome,LastAlarmCaptureOutcome)||
                   LastVaultCaptureOutcome!="verified"||_scope is null||_capturedBoard is null||
                   _capturedAlarm is null||_capturedVaults is null)return null;
                return RecoveryExitPolicy.Revision.From(_scope,_capturedBoard,_capturedAlarm,_capturedVaults);
            }
            bool verified=await RecoveryExitPolicy.VerifyLatestAsync(Read,Capture);
            LastExitVerificationOutcome=verified&&Current()?"verified":"live-revision-unverified";
            return verified&&Current();
        }
        catch{LastExitVerificationOutcome="failed";return false;}
    }
    internal void ResumeAfterExitCanceled()
    {
        if(_disposed)return;
        ++_exitVerificationGeneration;
        _automaticSuspended=false;
        _timer.Start();
        _hintPending=true;
        if(!_hintTimer.Enabled)_hintTimer.Start();
    }
    private async Task CaptureVaultsAsync(long epoch)
    {
        if(_vaultBootChecked)return;
        _capturedVaults=null;
        string outcome="failed";
        try
        {
            string raw=await _web.CoreWebView2.ExecuteScriptAsync(VaultReadScript);
            if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local())return;
            bool verified=await _store.ArchiveInactiveVaultsAsync(raw);
            outcome=verified?"verified":"review-needed";
            if(verified){using var proof=JsonDocument.Parse(raw);_capturedVaults=JsonSerializer.Serialize(proof.RootElement);}
        }
        catch{ /* Fixed diagnostic only, no vault identity or content. */ }
        if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local())return;
        LastVaultCaptureOutcome=outcome;
        _vaultBootChecked=outcome=="verified";
        string? warning=outcome=="verified"?null:"vault-"+outcome;
        if(warning is not null&&warning!=_vaultWarningCode)_warning(warning);
        _vaultWarningCode=warning;
    }
    private async Task CaptureCoreAsync()
    {
        _capturedBoard=null;_capturedAlarm=_alarms is null?"not-configured":null;
        LastAlarmCaptureOutcome=_alarms is null?"not-configured":"not-ready";
        if(_disposed||_busy||_selecting||_navigationId.HasValue||!Local())
        {LastCaptureOutcome="not-ready";return;}
        LastCaptureOutcome="reading";
        long epoch=_documentEpoch;
        _busy=true;_scope=null;
        try
        {
            if(_alarms is not null)
            {
                try
                {
                    string alarmRaw=await _web.CoreWebView2.ExecuteScriptAsync(AlarmReadScript);
                    using var alarmDoc=JsonDocument.Parse(alarmRaw);
                    var a=alarmDoc.RootElement;
                    if(!_disposed&&!_navigationId.HasValue&&epoch==_documentEpoch&&Local()&&a.ValueKind==JsonValueKind.Object)
                    {
                        string? schedule=a.GetProperty("snapshot").GetString();
                        await _alarms.CaptureAsync(schedule,!_alarmBootChecked&&a.GetProperty("missing").GetBoolean());
                        _alarmBootChecked=true;
                        LastAlarmCaptureOutcome=_alarms.ReviewPending?"review-pending":schedule is null?"not-ready":"verified";
                        if(_alarms.ReviewPending)WarnAlarm("alarm-review");
                        else{_alarmWarningCode=null;if(LastAlarmCaptureOutcome=="verified")_capturedAlarm=schedule;}
                    }
                }
                catch{LastAlarmCaptureOutcome="failed";WarnAlarm("alarm-failed");}
            }
            if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local())return;
            var raw=await _web.CoreWebView2.ExecuteScriptAsync(ReadScript);
            if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||raw.Length>WindowsRecoveryStore.MaxBytes*2)
            {LastCaptureOutcome="navigation-or-size";return;}
            using var doc=JsonDocument.Parse(raw);var r=doc.RootElement;
            if(r.ValueKind!=JsonValueKind.Object){LastCaptureOutcome="no-eligible-snapshot";return;}
            string scope=r.GetProperty("scope").GetString()??"";
            _=WindowsRecoveryStore.Scope(scope);_scope=scope;
            if(!_vaultBootChecked)
            {
                await CaptureVaultsAsync(epoch);
                if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()){LastCaptureOutcome="navigation-or-size";return;}
                string liveRaw=await _web.CoreWebView2.ExecuteScriptAsync(ReadScript);
                if(liveRaw.Length>WindowsRecoveryStore.MaxBytes*2){LastCaptureOutcome="navigation-or-size";return;}
                using var afterVaults=JsonDocument.Parse(liveRaw);
                var live=afterVaults.RootElement;
                if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||live.ValueKind!=JsonValueKind.Object||
                   live.GetProperty("scope").GetString()!=scope||live.GetProperty("backupJson").GetString()!=r.GetProperty("backupJson").GetString())
                {LastCaptureOutcome="changed-before-write";return;}
            }
            if(!_bootChecked)
            {
                if(r.GetProperty("missing").GetBoolean()&&_store.Any())
                { _review=true;_store.FreezeExisting();Warn("review"); }
                // A failed freeze must be retried before any rotation.
                _bootChecked=true;
                _timer.Interval=15000;
            }
            if(_store.ReviewPending(scope)){LastCaptureOutcome="review-pending";Warn("review");return;}
            string payload=r.GetProperty("backupJson").GetString()??throw new InvalidDataException("Missing recovery payload");
            if(_review||!r.GetProperty("meaningful").GetBoolean())
            {
                if(_review){LastCaptureOutcome="review-held";return;}
                if(!r.GetProperty("preferencesReady").GetBoolean()){LastCaptureOutcome="empty-board";_capturedBoard=payload;return;}
                if(!await _store.CanCapturePreferencesAsync(scope,payload))
                {
                    _store.RequireReview(scope);LastCaptureOutcome="review-pending";Warn("review");return;
                }
                // Eligibility reads disk asynchronously. Never commit an old
                // preference-only snapshot after the live account/board changed.
                if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()){LastCaptureOutcome="navigation-or-size";return;}
                string liveRaw=await _web.CoreWebView2.ExecuteScriptAsync(ReadScript);
                using var liveDoc=JsonDocument.Parse(liveRaw);
                var live=liveDoc.RootElement;
                if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||
                   live.ValueKind!=JsonValueKind.Object||live.GetProperty("scope").GetString()!=scope||
                   live.GetProperty("backupJson").GetString()!=payload||!live.GetProperty("preferencesReady").GetBoolean())
                {LastCaptureOutcome="changed-before-write";return;}
            }
            if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()){LastCaptureOutcome="navigation-or-size";return;}
            bool saved=await _store.SaveAsync(scope,payload);
            LastCaptureOutcome=saved?"saved":_store.ReviewPending(scope)?"review-pending":"unchanged";
            if(LastCaptureOutcome=="review-pending"){Warn("review");return;}
            _capturedBoard=payload;
            _warningCode=null;
        }
        catch(Exception ex)
        {
            LastCaptureOutcome=FailureCode(ex);
            // The store marks only invalid existing generations for review.
            // A malformed incoming snapshot does not change the saved copies.
            Warn("failed");
        }
        finally{_busy=false;}
    }
    internal async Task OpenCopiesAsync(Form owner)
    {
        await CaptureAsync();
        if(_busy||_selecting||_scope is null||!Local())
        {
            MessageBox.Show(owner,"No hay copias de la cuenta actual. Inicia sesión en la misma cuenta antes de recuperar. / No copies for the current account.","Michel’s Life",MessageBoxButtons.OK,MessageBoxIcon.Information);
            return;
        }
        string chosenScope=_scope;
        long confirmedEpoch=_documentEpoch;
        _selecting=true;
        try
        {
            var catalog=await _store.InspectCopiesAsync(chosenScope);
            var copies=catalog.Copies;
            if(confirmedEpoch!=_documentEpoch||_navigationId.HasValue||!Local())return;
            if(copies.Count==0)
            {
                MessageBox.Show(owner,"No hay copias verificadas de la cuenta actual. Los archivos existentes se conservan. / No verified copies for the current account; existing files retained.","Michel’s Life",MessageBoxButtons.OK,MessageBoxIcon.Information);
                return;
            }
            using var dialog=new Form {Text="Michel’s Life · Recuperación / Recovery",StartPosition=FormStartPosition.CenterParent,
                ClientSize=new System.Drawing.Size(570,360),MinimumSize=new System.Drawing.Size(420,300),
                AutoScaleMode=AutoScaleMode.Dpi,MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false};
            var label=new Label {Text="Elige una copia de la cuenta actual. Se verificará antes de restaurar. / Choose a current-account copy; it will be verified before restore.",
                Dock=DockStyle.Top,Height=48,Padding=new Padding(8)};
            if(catalog.Unavailable>0){
                label.Text+=$"\n{catalog.Unavailable} copias no verificables se conservaron; puedes exportar las válidas. / {catalog.Unavailable} unverifiable copies were retained; valid copies can be exported.";
                label.Height=100;
            }
            var list=new ListBox {Dock=DockStyle.Fill,IntegralHeight=false,HorizontalScrollbar=true};
            foreach(var copy in copies)
            {
                string kind=copy.Archive is null?"Actual / Current":WindowsRecoveryStore.IsOutgoingArchive(copy.Archive)?"Salida de cuenta / Account exit":"Preservada / Preserved";
                string generation=copy.Interrupted is not null?"Escritura interrumpida / Interrupted write":copy.Previous?"Anterior / Previous":"Última / Latest";
                list.Items.Add($"{kind} · {generation} · {copy.Saved.ToLocalTime():g}");
            }
            var buttons=new TableLayoutPanel {Dock=DockStyle.Bottom,Height=88,ColumnCount=2,RowCount=2,Padding=new Padding(4)};
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            buttons.RowStyles.Add(new RowStyle(SizeType.Percent,50));buttons.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            var cancel=new Button {Text="Cancelar / Cancel",Dock=DockStyle.Fill,DialogResult=DialogResult.Cancel};
            var select=new Button {Text="Revisar / Review",Dock=DockStyle.Fill,DialogResult=DialogResult.OK,Enabled=false};
            var export=new Button {Text="Exportar / Export",Dock=DockStyle.Fill,DialogResult=DialogResult.Retry,Enabled=false};
            list.SelectedIndexChanged+=(_,_)=>select.Enabled=export.Enabled=list.SelectedIndex>=0;
            buttons.Controls.Add(export,0,0);buttons.Controls.Add(cancel,0,1);buttons.Controls.Add(select,1,1);
            dialog.Controls.Add(list);dialog.Controls.Add(label);dialog.Controls.Add(buttons);
            dialog.AcceptButton=select;dialog.CancelButton=cancel;
            var action=dialog.ShowDialog(owner);
            if(action is not (DialogResult.OK or DialogResult.Retry)||list.SelectedIndex<0)return;
            var selected=copies[list.SelectedIndex];
            if(confirmedEpoch!=_documentEpoch||_navigationId.HasValue||!Local())return;
            if(action==DialogResult.Retry)
            {
                using var save=new SaveFileDialog {Title="Exportar copia personal / Export personal backup",
                    Filter="Michel’s Life JSON (*.json)|*.json",DefaultExt="json",AddExtension=true,
                    FileName="MichelsLife-Recovery-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".json",
                    CheckPathExists=true,OverwritePrompt=false,RestoreDirectory=true};
                if(save.ShowDialog(owner)!=DialogResult.OK)return;
                // Modal UI may outlive a sign-out or navigation. Recheck the
                // live account without rotating the selected checkpoint.
                if(confirmedEpoch!=_documentEpoch||!await IsCurrentScopeAsync(chosenScope)||confirmedEpoch!=_documentEpoch)return;
                await _store.ExportCopyAsync(chosenScope,selected,save.FileName);
                MessageBox.Show(owner,"Copia verificada exportada. Contiene información personal: guárdala en un lugar seguro. / Verified backup exported. Keep it private.","Michel’s Life",MessageBoxButtons.OK,MessageBoxIcon.Information);
                return;
            }
            var candidate=await _store.ReadCopyAsync(chosenScope,selected);
            if(!await IsCurrentScopeAsync(chosenScope)||confirmedEpoch!=_documentEpoch||_navigationId.HasValue||!Local())return;
            string argument=JsonSerializer.Serialize(new {scope=chosenScope,backupJson=candidate.Json,
                fileName=selected.Interrupted is not null?"interrupted recovery":selected.Archive is null?(selected.Previous?"previous recovery":"latest recovery"):"preserved recovery"});
            await _web.CoreWebView2.ExecuteScriptAsync("void window.MLV202ReleaseReadiness?.importRecovery?.("+argument+")");
        }
        catch
        {
            MessageBox.Show(owner,"No se pudo verificar la copia. No se modificaron los archivos de recuperación. Elige otra copia o vuelve a intentarlo. / Copy could not be verified; recovery files were retained.","Michel’s Life",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
        finally{_selecting=false;}
    }
    internal async Task OpenAlarmCopiesAsync(Form owner)
    {
        if(_alarms is null)return;
        await CaptureAsync();
        if(_busy||_selecting||!Local()||_navigationId.HasValue)return;
        _selecting=true;long epoch=_documentEpoch;
        try
        {
            var catalog=_alarms.InspectCopies();var copies=catalog.Copies;
            using var dialog=new Form {Text="Michel’s Life · Alarmas / Alarms",StartPosition=FormStartPosition.CenterParent,
                ClientSize=new System.Drawing.Size(570,360),MinimumSize=new System.Drawing.Size(420,300),
                AutoScaleMode=AutoScaleMode.Dpi,MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false};
            var label=new Label {Text="Elige una copia verificada o importa un archivo. Las alarmas actuales se conservan; las recuperadas quedan desactivadas. / Choose a verified copy or import a file. Existing alarms stay unchanged; recovered alarms are disabled.",
                Dock=DockStyle.Top,Height=65,Padding=new Padding(8)};
            if(catalog.Unavailable>0){
                label.Text+=$"\n{catalog.Unavailable} copias no verificables se conservaron; puedes exportar las válidas. / {catalog.Unavailable} unverifiable copies were retained; valid copies can be exported.";
                label.Height=110;
            }
            var list=new ListBox {Dock=DockStyle.Fill,IntegralHeight=false,HorizontalScrollbar=true};
            foreach(var copy in copies)
            {
                string kind=copy.Archive is null?"Actual / Current":"Preservada / Preserved";
                string generation=copy.Generation switch {"latest.json"=>"Última / Latest","previous.json"=>"Anterior / Previous","before-merge.json"=>"Antes de combinar / Before merge",_=>"Escritura interrumpida / Interrupted write"};
                list.Items.Add($"{kind} · {generation} · {copy.Saved.ToLocalTime():g}");
            }
            var buttons=new TableLayoutPanel {Dock=DockStyle.Bottom,Height=88,ColumnCount=2,RowCount=2,Padding=new Padding(4)};
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            buttons.RowStyles.Add(new RowStyle(SizeType.Percent,50));buttons.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            var cancel=new Button {Text="Cancelar / Cancel",Dock=DockStyle.Fill,DialogResult=DialogResult.Cancel};
            var select=new Button {Text="Recuperar / Recover",Dock=DockStyle.Fill,DialogResult=DialogResult.OK,Enabled=false};
            var export=new Button {Text="Exportar / Export",Dock=DockStyle.Fill,DialogResult=DialogResult.Retry,Enabled=false};
            var import=new Button {Text="Importar archivo / Import file",Dock=DockStyle.Fill,DialogResult=DialogResult.Yes};
            list.SelectedIndexChanged+=(_,_)=>select.Enabled=export.Enabled=list.SelectedIndex>=0;
            buttons.Controls.Add(export,0,0);buttons.Controls.Add(import,1,0);buttons.Controls.Add(cancel,0,1);buttons.Controls.Add(select,1,1);
            dialog.Controls.Add(list);dialog.Controls.Add(label);dialog.Controls.Add(buttons);
            dialog.AcceptButton=cancel;dialog.CancelButton=cancel;
            var action=dialog.ShowDialog(owner);
            if(epoch!=_documentEpoch||_navigationId.HasValue||!Local())return;
            if(action==DialogResult.Retry&&list.SelectedIndex>=0)
            {
                using var save=new SaveFileDialog{Title="Exportar alarmas locales / Export local alarms",Filter="Michel’s Life alarms (*.json)|*.json",DefaultExt="json",
                    AddExtension=true,CheckPathExists=true,OverwritePrompt=false,RestoreDirectory=true,
                    FileName="MichelsLife-Alarms-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".json"};
                if(save.ShowDialog(owner)!=DialogResult.OK||epoch!=_documentEpoch||_navigationId.HasValue||!Local())return;
                NativeVisualProbe.ObserveAlarmScheduleDestination(save.FileName,true);
                await _alarms.ExportCopyAsync(copies[list.SelectedIndex],save.FileName);
                MessageBox.Show(owner,"Copia de alarmas verificada exportada. Guárdala en privado. / Verified alarm copy exported. Keep it private.","Michel’s Life",MessageBoxButtons.OK,MessageBoxIcon.Information,MessageBoxDefaultButton.Button1);
                return;
            }
            string selected;
            if(action==DialogResult.Yes)
            {
                using var open=new OpenFileDialog{Title="Importar alarmas locales / Import local alarms",Filter="Michel’s Life alarms (*.json)|*.json",CheckFileExists=true,Multiselect=false,RestoreDirectory=true};
                if(open.ShowDialog(owner)!=DialogResult.OK||epoch!=_documentEpoch||_navigationId.HasValue||!Local())return;
                NativeVisualProbe.ObserveAlarmScheduleDestination(open.FileName,false);
                selected=await _alarms.ReadExternalAsync(open.FileName);
            }
            else if(action==DialogResult.OK&&list.SelectedIndex>=0)
                selected=await _alarms.ReadCopyAsync(copies[list.SelectedIndex]);
            else return;
            // Both entry points share one exact preflight/consent contract.
            var plan=await ReadAlarmMergePlanAsync(selected,epoch);
            if(plan is null)
            {
                if(!_disposed&&epoch==_documentEpoch&&!_navigationId.HasValue&&Local())
                    throw new InvalidOperationException("Alarm recovery plan unavailable");
                return;
            }
            using var preview=JsonDocument.Parse(selected);
            int count=preview.RootElement.GetArrayLength();
            if(epoch!=_documentEpoch||_navigationId.HasValue||!Local()||
                MessageBox.Show(owner,$"{count} alarmas en la copia verificada; {plan.Missing} faltantes. Se conservarán las actuales; solo se agregarán las faltantes y estarán desactivadas. / {count} alarms in the verified copy; {plan.Missing} missing. Existing alarms stay unchanged; only missing alarms are added disabled.","Michel’s Life",MessageBoxButtons.OKCancel,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
            if(!await MergeAlarmSnapshotAsync(selected,epoch,plan))
                throw new InvalidOperationException("Alarm recovery plan changed or could not be confirmed");
            MessageBox.Show(owner,"Copias preservadas. Revisa las alarmas recuperadas antes de activarlas. / Copies preserved. Review restored alarms before enabling.","Michel’s Life",MessageBoxButtons.OK,MessageBoxIcon.Information,MessageBoxDefaultButton.Button1);
        }
        catch{MessageBox.Show(owner,"No se pudo completar la recuperación de alarmas. Las copias se conservaron. / Alarm recovery could not complete; copies retained.","Michel’s Life",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        finally{_selecting=false;}
    }
    // UI calls this only after explicit confirmation. The installed synthetic
    // probe exercises exactly this method without approving a real user dialog.
    internal Task<bool> RestoreAlarmCopyAsync(bool previous,long? confirmedEpoch=null)
    {
        if(_alarms is null)return Task.FromResult(false);
        var copy=_alarms.ListCopies().FirstOrDefault(x=>x.Archive is null&&x.Generation==(previous?"previous.json":"latest.json"));
        return copy is null?Task.FromResult(false):RestoreAlarmCopyAsync(copy,confirmedEpoch);
    }
    internal async Task<bool> RestoreAlarmCopyAsync(DeviceAlarmRecoveryStore.Copy copy,long? confirmedEpoch=null)
    {
        if(_alarms is null||_busy||_disposed||_navigationId.HasValue||!Local())return false;
        long epoch=confirmedEpoch??_documentEpoch;
        if(epoch!=_documentEpoch)return false;
        bool wasSelecting=_selecting;_selecting=true;
        try
        {
            string selected=await _alarms.ReadCopyAsync(copy);
            return await MergeAlarmSnapshotAsync(selected,epoch);
        }
        finally{_selecting=wasSelecting;}
    }
    internal sealed record AlarmMergePlan(long Epoch,string Current,string Selected,string Planned,int Missing);
    internal async Task<AlarmMergePlan?> ReadAlarmMergePlanAsync(string selected,long? confirmedEpoch=null)
    {
        long epoch=confirmedEpoch??_documentEpoch;
        if(_alarms is null||_busy||_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local())return null;
        DeviceAlarmRecoveryStore.Validate(selected);
        string raw=await _web.CoreWebView2.ExecuteScriptAsync(AlarmReadScript);
        using var doc=JsonDocument.Parse(raw);
        if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||doc.RootElement.ValueKind!=JsonValueKind.Object)return null;
        string? current=doc.RootElement.GetProperty("snapshot").GetString();
        if(current is null)throw new InvalidDataException("Current schedule unavailable");
        int missing=DeviceAlarmRecoveryStore.CountMissing(current,selected);
        string previewRaw=await _web.CoreWebView2.ExecuteScriptAsync("window.MichelsLifeAlarms.previewWindowsRecovery("+selected+","+JsonSerializer.Serialize(current)+")");
        using var preview=JsonDocument.Parse(previewRaw);
        if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||
            preview.RootElement.ValueKind!=JsonValueKind.Object||!preview.RootElement.GetProperty("ok").GetBoolean()||
            preview.RootElement.GetProperty("added").GetInt32()!=missing)return null;
        string planned=preview.RootElement.GetProperty("snapshot").GetString()??throw new InvalidDataException("Alarm merge preview missing");
        DeviceAlarmRecoveryStore.ValidateMerge(current,selected,planned);
        return new(epoch,current,selected,planned,missing);
    }
    internal async Task<bool> MergeAlarmSnapshotAsync(string selected,long? confirmedEpoch=null,AlarmMergePlan? confirmedPlan=null)
    {
        long epoch=confirmedEpoch??_documentEpoch;
        if(_alarms is null||_busy||_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local())return false;
        bool wasSelecting=_selecting;_selecting=true;
        try
        {
            var plan=await ReadAlarmMergePlanAsync(selected,epoch);
            if(plan is null||(confirmedPlan is not null&&plan!=confirmedPlan))return false;
            string current=plan.Current,planned=plan.Planned;
            if(await _alarms.CanSkipUnchangedMergeAsync(current,selected))
            {
                // No state or generations are changed. Recheck the exact live
                // schedule after disk awaits before reporting a no-op success.
                if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local())return false;
                string unchangedRaw=await _web.CoreWebView2.ExecuteScriptAsync(AlarmReadScript);
                using var unchanged=JsonDocument.Parse(unchangedRaw);
                return !_disposed&&!_navigationId.HasValue&&epoch==_documentEpoch&&Local()&&
                    unchanged.RootElement.ValueKind==JsonValueKind.Object&&
                    unchanged.RootElement.GetProperty("snapshot").GetString()==current;
            }
            if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local())return false;
            if(await ReadAlarmMergePlanAsync(selected,epoch)!=plan)return false;
            string archive=await _alarms.PreserveAsync(current);
            var reviewedArchive=await _alarms.VerifyMergeArchiveAsync(archive,current);
            if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local())return false;
            string result=await _web.CoreWebView2.ExecuteScriptAsync("window.MichelsLifeAlarms.mergeWindowsRecovery("+selected+","+JsonSerializer.Serialize(current)+","+JsonSerializer.Serialize(planned)+")");
            using var merged=JsonDocument.Parse(result);
            if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||
                merged.RootElement.ValueKind!=JsonValueKind.Object||!merged.RootElement.GetProperty("ok").GetBoolean())
                return false;
            string snapshot=merged.RootElement.GetProperty("snapshot").GetString()??throw new InvalidDataException("Alarm merge snapshot missing");
            if(snapshot!=planned)return false;
            DeviceAlarmRecoveryStore.ValidateMerge(current,selected,snapshot);
            // Confirm persisted browser state before and during disk activation.
            async Task<bool> StillConfirmed()
            {
                if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local())return false;
                string verifyRaw=await _web.CoreWebView2.ExecuteScriptAsync(AlarmReadScript);
                using var verified=JsonDocument.Parse(verifyRaw);
                if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||
                    verified.RootElement.ValueKind!=JsonValueKind.Object||
                    verified.RootElement.GetProperty("snapshot").GetString()!=snapshot)return false;
                return true;
            }
            if(!await StillConfirmed())return false;
            await _alarms.CompleteMergeAsync(current,selected,snapshot,archive,StillConfirmed,reviewedArchive);
            _alarmBootChecked=true;_alarmWarningCode=null;
            return true;
        }
        finally{_selecting=wasSelecting;}
    }
    private async Task<bool> IsCurrentScopeAsync(string scope)
    {
        if(_disposed||_navigationId.HasValue||!Local())return false;
        long epoch=_documentEpoch;
        string raw=await _web.CoreWebView2.ExecuteScriptAsync(ReadScript);
        using var doc=JsonDocument.Parse(raw);
        var snapshot=doc.RootElement;
        return !_disposed&&!_navigationId.HasValue&&epoch==_documentEpoch&&Local()&&
            snapshot.ValueKind==JsonValueKind.Object&&snapshot.GetProperty("scope").GetString()==scope;
    }
    // Capture a precise confirmation snapshot from the live document; the
    // installed synthetic probe uses these same methods without approving
    // a real user's modal. Never resume from a changed board or stale document.
    internal async Task<string?> ReadResumeSnapshotAsync(string chosenScope,long? confirmedEpoch=null)
    {
        long epoch=confirmedEpoch??_documentEpoch;
        if(_readingResume)return null;
        _readingResume=true;
        bool wasSelecting=_selecting;
        _selecting=true;
        try
        {
            // Native save hints can arrive while the WebView/disk awaits yield.
            // An overlapping CaptureCoreAsync clears _scope before reading;
            // serialize eligibility without stopping future automatic captures.
            if(_capture is {IsCompleted:false} capture)
                await capture.WaitAsync(TimeSpan.FromSeconds(6));
            // Before confirmation, transient background writes may invalidate
            // a candidate while disk eligibility is being checked. Re-read
            // and re-validate from scratch, never transfer eligibility from
            // the old bytes. Confirmed callers still compare exact expected
            // bytes and cannot approve a different snapshot.
            for(int attempt=0;attempt<4;attempt++)
            {
                string? candidate=await ReadResumeSnapshotCoreAsync(chosenScope,epoch);
                if(candidate is not null||LastResumeOutcome!="live-snapshot-changed"||
                    _disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||_scope!=chosenScope)
                    return candidate;
            }
            return null;
        }
        catch(TimeoutException){LastResumeOutcome="capture-timeout";return null;}
        finally{_selecting=wasSelecting;_readingResume=false;}
    }
    private async Task<string?> ReadResumeSnapshotCoreAsync(string chosenScope,long epoch)
    {
        LastResumeOutcome="scope-not-ready";LastResumeChangeKind="none";
        if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||_scope!=chosenScope)return null;
        LastResumeOutcome="snapshot-not-ready";
        string raw=await _web.CoreWebView2.ExecuteScriptAsync(ReadScript);
        if(raw.Length>WindowsRecoveryStore.MaxBytes*2){LastResumeOutcome="snapshot-size";return null;}
        using var doc=JsonDocument.Parse(raw);
        var snapshot=doc.RootElement;
        if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||_scope!=chosenScope||
            snapshot.ValueKind!=JsonValueKind.Object||snapshot.GetProperty("scope").GetString()!=chosenScope)return null;
        string replacement=snapshot.GetProperty("backupJson").GetString()??throw new InvalidDataException("Missing recovery payload");
        WindowsRecoveryStore.Validate(replacement);
        bool meaningful=snapshot.GetProperty("meaningful").GetBoolean();
        LastResumeOutcome=meaningful?"meaningful-ineligible":"preferences-ineligible";
        if(meaningful)
        {
            if(!await _store.CanResumeMeaningfulAsync(chosenScope,replacement))return null;
        }
        else if(!snapshot.GetProperty("preferencesReady").GetBoolean()||
                !await _store.CanResumePreferencesAsync(chosenScope,replacement))return null;
        // Checking verified files introduces an asynchronous boundary for
        // both routes. A changed board/account cannot inherit eligibility.
        if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||_scope!=chosenScope)return null;
        LastResumeOutcome="live-snapshot-changed";
        string liveRaw=await _web.CoreWebView2.ExecuteScriptAsync(ReadScript);
        if(liveRaw.Length>WindowsRecoveryStore.MaxBytes*2){LastResumeOutcome="snapshot-size";return null;}
        using var liveDoc=JsonDocument.Parse(liveRaw);
        var live=liveDoc.RootElement;
        if(live.ValueKind!=JsonValueKind.Object||live.GetProperty("scope").GetString()!=chosenScope)
        {LastResumeChangeKind="scope-or-document";return null;}
        if(live.GetProperty("meaningful").GetBoolean()!=meaningful||
           (!meaningful&&!live.GetProperty("preferencesReady").GetBoolean()))
        {LastResumeChangeKind="eligibility";return null;}
        if(live.GetProperty("backupJson").GetString()!=replacement)
        {
            LastResumeChangeKind=WindowsRecoveryStore.DescribeSnapshotChange(replacement,live.GetProperty("backupJson").GetString()??"");
            return null;
        }
        if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||_scope!=chosenScope)return null;
        LastResumeOutcome="eligible";
        return replacement;
    }
    internal async Task<bool> ResumeConfirmedCopiesAsync(string chosenScope,string expected,long? confirmedEpoch=null)
    {
        long epoch=confirmedEpoch??_documentEpoch;
        LastResumeOutcome="confirmation-not-ready";LastResumeChangeKind="none";
        if(_disposed||_busy||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||
            _scope!=chosenScope||!_store.ReviewPending(chosenScope))return false;
        _busy=true;
        try
        {
            string? replacement=await ReadResumeSnapshotAsync(chosenScope,epoch);
            if(replacement is null)return false;
            if(replacement!=expected)
            {
                LastResumeOutcome="confirmed-snapshot-changed";
                LastResumeChangeKind=WindowsRecoveryStore.DescribeSnapshotChange(expected,replacement);
                return false;
            }
            async Task<bool> StillConfirmed()
            {
                LastResumeOutcome="activation-fence-rejected";LastResumeChangeKind="scope-or-document";
                if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||_scope!=chosenScope)return false;
                string raw=await _web.CoreWebView2.ExecuteScriptAsync(ReadScript);
                if(raw.Length>WindowsRecoveryStore.MaxBytes*2){LastResumeChangeKind="snapshot-size";return false;}
                using var doc=JsonDocument.Parse(raw);var live=doc.RootElement;
                if(_disposed||_navigationId.HasValue||epoch!=_documentEpoch||!Local()||_scope!=chosenScope||
                    live.ValueKind!=JsonValueKind.Object||live.GetProperty("scope").GetString()!=chosenScope)return false;
                string observed=live.GetProperty("backupJson").GetString()??"";
                if(observed!=expected){LastResumeChangeKind=WindowsRecoveryStore.DescribeSnapshotChange(expected,observed);return false;}
                LastResumeOutcome="activation-fence-verified";LastResumeChangeKind="none";return true;
            }
            string? archive=await _store.PreserveAndResumeAsync(chosenScope,replacement,StillConfirmed);
            if(archive is null||_store.ReviewPending(chosenScope))return false;
            LastResumeOutcome="resumed";
            if(!_disposed&&!_navigationId.HasValue&&epoch==_documentEpoch&&Local()&&_scope==chosenScope)
            {_review=false;_warningCode=null;}
            return true;
        }
        finally{_busy=false;}
    }
    internal async Task ResumeCopiesAsync(Form owner)
    {
        await CaptureAsync();
        if(_busy||_selecting||_scope is null||!Local()||!_store.ReviewPending(_scope))return;
        string chosenScope=_scope;
        long confirmedEpoch=_documentEpoch;
        _selecting=true;
        try
        {
            string? expected=await ReadResumeSnapshotAsync(chosenScope,confirmedEpoch);
            if(confirmedEpoch!=_documentEpoch)return;
            if(expected is null)
            {
                MessageBox.Show(owner,"El tablero actual todavía no coincide con una copia verificada. Recupera y revisa tus datos antes de reanudar. / The current board is not ready to resume. Restore and review your data first.",
                    "Michel’s Life · Recuperación",MessageBoxButtons.OK,MessageBoxIcon.Information);
                return;
            }
            // Consent belongs to one exact snapshot. If it changed before any
            // archive write, obtain fresh eligibility and explicit new consent;
            // never transfer the old Yes to different bytes.
            for(int attempt=0;attempt<2;attempt++)
            {
                string prompt=attempt==0?
                    "Reanudar guardado automático con el tablero actual? Se conservarán las copias previas sin reemplazarlas. Confirma solo después de revisar tus datos. / Resume automatic copies using the current board? Prior copies will be preserved.":
                    "El tablero cambió antes de guardar. Revisa los datos antes de confirmar de nuevo. / The board changed before saving. Review the data before confirming again.";
                if(MessageBox.Show(owner,prompt,"Michel’s Life · Recuperación",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                if(await ResumeConfirmedCopiesAsync(chosenScope,expected,confirmedEpoch))break;
                if(attempt==0&&LastResumeOutcome=="confirmed-snapshot-changed")
                {
                    string? fresh=await ReadResumeSnapshotAsync(chosenScope,confirmedEpoch);
                    if(fresh is not null&&confirmedEpoch==_documentEpoch){expected=fresh;continue;}
                }
                MessageBox.Show(owner,"El tablero cambió o no se pudo verificar. Revisa tus datos y vuelve a confirmar. Las copias anteriores se conservaron. / The board changed or could not be verified. Review and confirm again.",
                    "Michel’s Life",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                break;
            }
        }
        catch{Warn("failed");}
        finally{_selecting=false;}
        await CaptureAsync();
    }
    public void Dispose()
    {
        _disposed=true;_timer.Stop();_timer.Dispose();_hintTimer.Stop();_hintTimer.Dispose();_hintPending=false;
        if(_web.CoreWebView2 is { } core)
        {
            core.NavigationStarting-=OnNavigationStarting;
            core.NavigationCompleted-=OnNavigationCompleted;
            core.WebMessageReceived-=OnHint;
        }
    }
}
