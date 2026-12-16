using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;

namespace MichelsLife;

internal sealed class NativeDeviceLanguagePreference:IDisposable
{
    private const string Channel="mlv-device-language-v1";
    private readonly CoreWebView2 _core;
    private readonly DeviceLanguagePreferenceStore _store;
    private readonly string _installBase;
    private readonly SemaphoreSlim _gate=new(1,1);
    private string? _scriptId;
    private bool _disposed;
    private NativeDeviceLanguagePreference(CoreWebView2 core,string installBase,string root)
    {
        _core=core;_installBase=installBase;_store=new DeviceLanguagePreferenceStore(root);
    }
    internal static async Task AttachAsync(Form owner,WebView2 web,string installBase,string root)
    {
        if(!DeviceLanguagePreferenceStore.Valid(installBase))return;
        var bridge=new NativeDeviceLanguagePreference(web.CoreWebView2,installBase,root);
        string? choice=null;
        bool allowLegacy=false;
        try
        {
            var observed=await bridge._store.ObserveInstallerAsync(installBase);
            choice=observed?.Choice;allowLegacy=observed is null;
        }catch{/* An unreadable native record is not permission to migrate. */}
        // Heal missing redundancy independently: failure to write the
        // secondary file must not discard an already verified live choice.
        try{await bridge._store.EnsureCurrentRedundancyAsync(installBase);}catch{}
        // Storage failure must not prevent ordinary browser startup.
        try{await bridge.InstallScriptAsync(choice,allowLegacy);}catch{}
        bridge._core.WebMessageReceived+=bridge.OnMessage;
        owner.FormClosed+=(_,_)=>bridge.Dispose();
    }
    private static bool Local(string? source)=>Uri.TryCreate(source,UriKind.Absolute,out var u)&&u.Scheme=="https"&&
        u.Host=="michelslife.local"&&u.IsDefaultPort&&string.IsNullOrEmpty(u.UserInfo)&&u.AbsolutePath=="/index.html";
    internal static bool IsMessage(CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            string raw=e.WebMessageAsJson;if(raw.Length>512)return false;
            using var doc=JsonDocument.Parse(raw);
            return doc.RootElement.ValueKind==JsonValueKind.Object&&doc.RootElement.TryGetProperty("channel",out var c)&&c.ValueKind==JsonValueKind.String&&c.GetString()==Channel;
        }catch{return false;}
    }
    private async Task InstallScriptAsync(string? choice,bool allowLegacy=false)
    {
        if(_scriptId is not null){_core.RemoveScriptToExecuteOnDocumentCreated(_scriptId);_scriptId=null;}
        if(_disposed)return;
        _scriptId=await _core.AddScriptToExecuteOnDocumentCreatedAsync(BootScript
            .Replace("__BASE_JSON__",JsonSerializer.Serialize(_installBase),StringComparison.Ordinal)
            .Replace("__CHOICE_JSON__",JsonSerializer.Serialize(choice),StringComparison.Ordinal)
            .Replace("__ALLOW_LEGACY_JSON__",JsonSerializer.Serialize(allowLegacy),StringComparison.Ordinal));
    }
    private async void OnMessage(object? sender,CoreWebView2WebMessageReceivedEventArgs e)
    {
        if(_disposed||!Local(e.Source)||!Local(_core.Source)||!IsMessage(e))return;
        string raw=e.WebMessageAsJson;
        await _gate.WaitAsync();
        try
        {
            if(_disposed||!Local(_core.Source))return;
            using var doc=JsonDocument.Parse(raw);var p=doc.RootElement;
            if(p.EnumerateObject().Count()!=4||!new HashSet<string>(new[]{"channel","kind","installBase","choice"},StringComparer.Ordinal).SetEquals(p.EnumerateObject().Select(x=>x.Name)))return;
            string kind=p.GetProperty("kind").GetString()??"",baseValue=p.GetProperty("installBase").GetString()??"",choice=p.GetProperty("choice").GetString()??"";
            if(baseValue!=_installBase||!DeviceLanguagePreferenceStore.Valid(choice)||kind is not ("explicit" or "legacy"))return;
            var result=await _store.SaveAsync(_installBase,choice,kind=="legacy");
            if(!_disposed)await InstallScriptAsync(result.Choice);
        }
        catch{/* Keep original native/browser preferences; never log user content. */}
        finally{_gate.Release();}
    }
    public void Dispose()
    {
        if(_disposed)return;_disposed=true;
        try{_core.WebMessageReceived-=OnMessage;if(_scriptId is not null)_core.RemoveScriptToExecuteOnDocumentCreated(_scriptId);}catch{}
    }
    internal const string BootScript="""
        (()=>{if(window.top!==window||location.origin!=='https://michelslife.local'||location.pathname!=='/index.html'||!window.chrome?.webview)return;
        const installBase=__BASE_JSON__,choice=__CHOICE_JSON__,allowLegacy=__ALLOW_LEGACY_JSON__;
        const key='michelsLife.language.v1',override='michelsLife.language.userOverrideBase.v1',defaultKey='michelsLife.language.installDefault.v1';
        const valid=x=>x==='en'||x==='es';
        try{
          // Never replace an existing browser/account preference.
          if(valid(choice)&&localStorage.getItem(key)===null&&localStorage.getItem(override)===null&&
             (localStorage.getItem(defaultKey)===null||localStorage.getItem(defaultKey)===installBase)){
            try{localStorage.setItem(key,choice);localStorage.setItem(override,installBase);}
            catch(_){try{localStorage.removeItem(key);localStorage.removeItem(override);}catch(__){}}
          }
        }catch(_){}
        const post=(kind,value,base)=>{
          try{if(window.top!==window||location.origin!=='https://michelslife.local'||location.pathname!=='/index.html'||base!==installBase||!valid(value))return false;
            window.chrome.webview.postMessage({channel:'mlv-device-language-v1',kind,installBase:base,choice:value});return true;
          }catch(_){return false;}
        };
        Object.defineProperty(window,'__MLVDeviceLanguageChanged',{value:(value,base)=>post('explicit',value,base),configurable:false,writable:false});
        if(allowLegacy&&!valid(choice))document.addEventListener('DOMContentLoaded',()=>{
          try{const stored=localStorage.getItem(key),base=localStorage.getItem(override);
            if(valid(stored)&&base===installBase)post('legacy',stored,base);
          }catch(_){}
        },{once:true});
        })()
        """;
}
