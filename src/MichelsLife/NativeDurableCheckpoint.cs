using System.Text.Json;
using Microsoft.Web.WebView2.WinForms;

namespace MichelsLife;

internal sealed class NativeDurableCheckpoint : IDisposable
{
    private readonly WebView2 _web;
    private readonly WindowsRecoveryStore _store;
    private readonly Action<string> _warning;
    private readonly System.Windows.Forms.Timer _timer=new(){Interval=15000};
    private bool _busy,_disposed,_warned,_review,_bootChecked;
    private string? _scope;
    // The boot flag is set BEFORE app scripts initialize default state; it is
    // not based on a later empty/default board which can hide profile loss.
    internal const string BootScript="""
        (()=>{if(window.top!==window||location.origin!=='https://michelslife.local'||location.pathname!=='/index.html')return;
        try{const raw=localStorage.getItem('vida_rpg_personal_progress_v2');let valid=false;
        try{valid=Array.isArray(JSON.parse(raw||'null')?.missions)}catch(_){}
        Object.defineProperty(window,'__MLVRecoveryMissingAtBoot',{value:!valid,configurable:false,writable:false});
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
          const meaningful=Number(board.xp||0)>0||Number(board.coins||0)>0||
            ['missions','goals','history','owned','projects','chapters','premiumContracts','contracts'].some(k=>Array.isArray(board[k])&&board[k].length>0)||
            (typeof board.settings?.characterName==='string'&&!['','Player'].includes(board.settings.characterName))||
            (!!local['michelsLife.journal.v30184']&&!['{}','[]','null'].includes(local['michelsLife.journal.v30184']));
          return {scope:owner||'guest',missing:window.__MLVRecoveryMissingAtBoot!==false,meaningful,
            backup:{app:"Michel's Life",type:'portable',cloudPayloadVersion:2,state:board,localStorage:local}};
        }catch(_){return null}})()
        """;
    internal NativeDurableCheckpoint(WebView2 web,WindowsRecoveryStore store,Action<string> warning)
    {
        _web=web;_store=store;_warning=warning;
        _timer.Tick+=async (_,_)=>await CaptureAsync();
        _timer.Start();
    }
    private bool Local()=>Uri.TryCreate(_web.CoreWebView2?.Source,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.Host=="michelslife.local"&&u.IsDefaultPort&&string.IsNullOrEmpty(u.UserInfo)&&u.AbsolutePath=="/index.html";
    private void Warn(string code){if(_warned)return;_warned=true;_warning(code);}
    internal async Task CaptureAsync()
    {
        if(_disposed||_busy||!Local())return;
        _busy=true;_scope=null;
        try
        {
            var raw=await _web.CoreWebView2.ExecuteScriptAsync(ReadScript);
            if(_disposed||!Local()||raw.Length>WindowsRecoveryStore.MaxBytes*2)return;
            using var doc=JsonDocument.Parse(raw);var r=doc.RootElement;
            if(r.ValueKind!=JsonValueKind.Object)return;
            string scope=r.GetProperty("scope").GetString()??"";
            _=WindowsRecoveryStore.Scope(scope);_scope=scope;
            if(!_bootChecked)
            {
                _bootChecked=true;
                if(r.GetProperty("missing").GetBoolean()&&_store.Any())
                { _review=true;_store.FreezeExisting();Warn("review"); }
            }
            if(_store.ReviewPending(scope)){Warn("review");return;}
            if(_review||!r.GetProperty("meaningful").GetBoolean())return;
            await _store.SaveAsync(scope,r.GetProperty("backup").GetRawText());
        }
        catch{Warn("failed");}
        finally{_busy=false;}
    }
    internal async Task OpenCopiesAsync(Form owner)
    {
        await CaptureAsync();
        if(_busy||_scope is null||!Local()||!_store.Exists(_scope))
        {
            MessageBox.Show(owner,"No hay copias verificadas de la cuenta actual. Si perdiste el perfil, inicia sesión en la misma cuenta antes de recuperar. / No verified copies for the current account.","Michel’s Life",MessageBoxButtons.OK,MessageBoxIcon.Information);
            return;
        }
        string chosenScope=_scope;
        (string Json,DateTime Saved)? latest=null,previous=null;
        try{latest=await _store.ReadAsync(chosenScope,false);}catch{}
        try{previous=await _store.ReadAsync(chosenScope,true);}catch{}
        if(latest is null&&previous is null)
        {
            MessageBox.Show(owner,"No se encontró una copia íntegra. Se conservaron los archivos existentes. / No intact recovery copy; existing files retained.","Michel’s Life",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return;
        }
        string latestText=latest is null?"No disponible / Unavailable":latest.Value.Saved.ToString("g");
        string previousText=previous is null?"No disponible / Unavailable":previous.Value.Saved.ToString("g");
        var choice=MessageBox.Show(owner,
            $"Copias de la cuenta actual / Current account copies\n\nSí / Yes: {latestText}\nNo: {previousText}\nCancelar / Cancel: no restaurar\n\nSe solicitará confirmación y se guardará el estado actual antes de importar.",
            "Michel’s Life · Recuperación",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Information);
        if(choice==DialogResult.Cancel)return;
        var candidate=choice==DialogResult.Yes?latest:previous;
        if(candidate is null)return;
        await CaptureAsync();
        if(_busy||_scope!=chosenScope||!Local())return;
        try
        {
            string argument=JsonSerializer.Serialize(new {scope=chosenScope,backupJson=candidate.Value.Json,
                fileName=choice==DialogResult.Yes?"latest recovery":"previous recovery"});
            // Same canonical portable import: confirmation, backup-before-write,
            // identity and revision rechecks, restore-review cloud gate.
            await _web.CoreWebView2.ExecuteScriptAsync("void window.MLV202ReleaseReadiness?.importRecovery?.("+argument+")");
        }
        catch{Warn("failed");}
    }
    internal async Task ResumeCopiesAsync(Form owner)
    {
        await CaptureAsync();
        if(_busy||_scope is null||!Local()||!_store.ReviewPending(_scope))return;
        string chosenScope=_scope;
        if(MessageBox.Show(owner,
            "Reanudar guardado automático con el tablero actual? Se conservarán las copias previas sin reemplazarlas. Confirma solo después de revisar tus datos. / Resume automatic copies using the current board? Prior copies will be preserved.",
            "Michel’s Life · Recuperación",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
        await CaptureAsync();
        if(_busy||_scope!=chosenScope||!Local())return;
        _busy=true;
        try
        {
            var raw=await _web.CoreWebView2.ExecuteScriptAsync(ReadScript);
            using var doc=JsonDocument.Parse(raw);
            var snapshot=doc.RootElement;
            if(_disposed||!Local()||snapshot.ValueKind!=JsonValueKind.Object||
                snapshot.GetProperty("scope").GetString()!=chosenScope||
                !snapshot.GetProperty("meaningful").GetBoolean())return;
            WindowsRecoveryStore.Validate(snapshot.GetProperty("backup").GetRawText());
            await _store.PreserveAndResumeAsync(chosenScope);
            _review=false;_warned=false;
        }
        catch{Warn("failed");}
        finally{_busy=false;}
        await CaptureAsync();
    }
    public void Dispose(){_disposed=true;_timer.Stop();_timer.Dispose();}
}
