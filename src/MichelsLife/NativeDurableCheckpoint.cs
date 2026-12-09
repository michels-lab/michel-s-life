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
                { _review=true;Warn("review"); }
            }
            if(_review||!r.GetProperty("meaningful").GetBoolean())return;
            await _store.SaveAsync(scope,r.GetProperty("backup").GetRawText());
        }
        catch{Warn("failed");}
        finally{_busy=false;}
    }
    internal async Task OpenCopiesAsync(Form owner)
    {
        await CaptureAsync();
        // Re-read identity before opening, never use a cached previous
        // account scope after logout or while a capture is in flight.
        if(_busy||_scope is null||!Local()||!_store.Exists(_scope))
        {
            MessageBox.Show(owner,"No hay copias verificadas de la cuenta actual. Si perdiste el perfil, inicia sesión en la misma cuenta antes de recuperar. / No verified copies for the current account.","Michel’s Life",MessageBoxButtons.OK,MessageBoxIcon.Information);
            return;
        }
        var chosenScope=_scope;
        var result=MessageBox.Show(owner,"Estas copias son locales y privadas. Importa una copia solo después de revisar su fecha y la cuenta actual. No se reemplazará ningún dato automáticamente. / Review the backup and current account before importing.","Michel’s Life",MessageBoxButtons.OKCancel,MessageBoxIcon.Information);
        if(result!=DialogResult.OK)return;
        await CaptureAsync();
        if(_busy||_scope!=chosenScope||!Local())return;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_store.Folder(chosenScope)){UseShellExecute=true});
    }
    public void Dispose(){_disposed=true;_timer.Stop();_timer.Dispose();}
}
