using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MichelsLife;

// Dedicated same-origin, same-document binary transfer. No filesystem paths,
// account credentials, host commands or cloud requests can be supplied.
internal sealed class NativeDeviceAudioBridge:IDisposable
{
    private const string Channel="mlv-device-audio-v1";
    private const string ResponseChannel="mlv-device-audio-result-v1";
    private static readonly JsonSerializerOptions Wire=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
    private readonly CoreWebView2 _core;
    private readonly Form _form;
    private readonly DeviceAudioRecoveryStore _store;
    private readonly SemaphoreSlim _gate=new(1,1);
    private DeviceAudioRecoveryStore.Writer? _writer;
    private DeviceAudioRecoveryStore.Reader? _reader;
    private DeviceAudioRecoveryStore.Verifier? _verifier;
    private string? _writeToken,_readToken,_verifyToken;
    private long _epoch,_sessionEpoch=-1;
    private bool _disposed,_navigating;
    private ulong? _navigationId;
    internal static void Attach(Form form,WebView2 web,string root)
    {
        var bridge=new NativeDeviceAudioBridge(form,web.CoreWebView2,new DeviceAudioRecoveryStore(root));
        form.FormClosed+=(_,_)=>bridge.Dispose();
    }
    private NativeDeviceAudioBridge(Form form,CoreWebView2 core,DeviceAudioRecoveryStore store)
    {
        _form=form;_core=core;_store=store;
        core.NavigationStarting+=OnNavigation;
        core.ContentLoading+=OnContent;
        core.NavigationCompleted+=OnCompleted;
        core.WebMessageReceived+=OnMessage;
    }
    private static bool Local(string? source)=>Uri.TryCreate(source,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&
        uri.Host=="michelslife.local"&&uri.IsDefaultPort&&string.IsNullOrEmpty(uri.UserInfo)&&uri.AbsolutePath=="/index.html";
    internal static bool IsMessage(CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc=JsonDocument.Parse(e.WebMessageAsJson);
            return doc.RootElement.ValueKind==JsonValueKind.Object&&doc.RootElement.TryGetProperty("channel",out var channel)&&
                channel.ValueKind==JsonValueKind.String&&channel.GetString()==Channel;
        }catch{return false;}
    }
    private void OnNavigation(object? sender,CoreWebView2NavigationStartingEventArgs e){_epoch++;_navigating=true;_navigationId=e.NavigationId;Retire();}
    private void OnContent(object? sender,CoreWebView2ContentLoadingEventArgs e){if(_navigationId==e.NavigationId)_navigating=false;}
    private void OnCompleted(object? sender,CoreWebView2NavigationCompletedEventArgs e){if(_navigationId==e.NavigationId){_navigating=false;_navigationId=null;}}
    private async void Retire()
    {
        await _gate.WaitAsync();
        try{if(_disposed||_sessionEpoch!=_epoch)Reset();}
        finally{_gate.Release();}
    }
    private void Reset()
    {
        try{_writer?.Dispose();}catch{}
        try{_reader?.Dispose();}catch{}
        try{_verifier?.Dispose();}catch{}
        _writer=null;_reader=null;_verifier=null;_writeToken=null;_readToken=null;_verifyToken=null;_sessionEpoch=_epoch;
    }
    private bool Eligible(long epoch)=>!_disposed&&!_navigating&&epoch==_epoch&&Local(_core.Source);
    private async void OnMessage(object? sender,CoreWebView2WebMessageReceivedEventArgs e)
    {
        if(_disposed||_navigating||!Local(e.Source)||!Local(_core.Source)||!IsMessage(e))return;
        string raw=e.WebMessageAsJson;
        if(raw.Length>DeviceAudioRecoveryStore.ChunkBytes*2) return;
        string request="";
        long epoch=_epoch;
        await _gate.WaitAsync();
        try
        {
            if(!Eligible(epoch))return;
            if(_sessionEpoch!=epoch)Reset();
            using var doc=JsonDocument.Parse(raw);
            var p=doc.RootElement;
            request=p.GetProperty("requestId").GetString()??"";
            if(!Regex.IsMatch(request,@"\A[a-f0-9]{32}\z"))return;
            string action=p.GetProperty("action").GetString()??"";
            string Str(string key)=>p.GetProperty(key).GetString()??"";
            long Num(string key)=>p.GetProperty(key).GetInt64();
            object? value;
            switch(action)
            {
                case "list":value=_store.List(Str("kind"));break;
                case "listAlarmCopies":value=_store.ListAlarmCopies();break;
                case "inspectFocus":value=_store.InspectFocus();break;
                case "selectAlarmCopy":
                    if(_reader is not null||_writer is not null||_verifier is not null)throw new InvalidOperationException("Audio transfer already open");
                    value=await _store.SelectAlarmCopyAsync(Str("generation"),Str("sha256"));break;
                case "recoverAlarmCopy":
                    if(_reader is not null||_writer is not null||_verifier is not null)throw new InvalidOperationException("Audio transfer already open");
                    value=await _store.RecoverAlarmCopyAsync(Str("generation"),Str("sha256"));break;
                case "exportAlarmCopy":
                case "exportFocusCopy":
                    if(_reader is not null||_writer is not null||_verifier is not null)throw new InvalidOperationException("Audio transfer already open");
                    bool focusExport=action=="exportFocusCopy";
                    string gen=Str(focusExport?"id":"generation"),sha=Str("sha256");
                    if(focusExport&&!Regex.IsMatch(gen,@"\Amy_[a-f0-9]{32}\z"))throw new InvalidDataException("Invalid Focus export identity");
                    string suggested;
                    using(var candidate=focusExport?await _store.OpenAsync(gen):await _store.OpenAlarmCopyAsync(gen,sha))
                    {
                        if(candidate is null||candidate.Info.Sha256!=sha)throw new InvalidDataException("Audio copy changed");
                        suggested=new string(candidate.Info.Name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c).ToArray());
                    }
                    if(!Eligible(epoch))return;
                    bool spanish=await _core.ExecuteScriptAsync("window.MichelsLifeI18n?.language==='es'")=="true";
                    if(!Eligible(epoch))return;
                    using(var dialog=new SaveFileDialog
                    {
                        Title=focusExport?(spanish?"Guardar copia de música":"Save music copy"):(spanish?"Guardar copia de sonido":"Save sound copy"),
                        FileName=suggested,Filter=spanish?"Archivos de audio (*.mp3;*.wav;*.ogg)|*.mp3;*.wav;*.ogg|Todos los archivos (*.*)|*.*":"Audio files (*.mp3;*.wav;*.ogg)|*.mp3;*.wav;*.ogg|All files (*.*)|*.*",
                        OverwritePrompt=false,CheckPathExists=true,AddExtension=false,RestoreDirectory=true
                    })
                    {
                        if(dialog.ShowDialog(_form)!=DialogResult.OK){value=false;break;}
                        if(!Eligible(epoch))return;
                        NativeVisualProbe.ObserveAudioExportDestination(dialog.FileName);
                        if(focusExport)await _store.ExportFocusCopyAsync(gen,sha,dialog.FileName);
                        else await _store.ExportAlarmCopyAsync(gen,sha,dialog.FileName);
                        value=true;
                    }
                    break;
                case "beginVerify":
                    if(_writer is not null||_reader is not null||_verifier is not null)throw new InvalidOperationException("Audio transfer already open");
                    _verifier=await _store.BeginVerifyAsync(Str("id"),Str("name"),Num("size"),Str("type"),Str("sha256"));
                    _verifyToken=Guid.NewGuid().ToString("N");value=_verifyToken;break;
                case "compare":
                    if(_verifier is null||Str("token")!=_verifyToken)throw new InvalidOperationException("Invalid audio verification token");
                    string comparison=Str("data");
                    if(comparison.Length>((DeviceAudioRecoveryStore.ChunkBytes+2)/3)*4)throw new InvalidDataException("Audio chunk too large");
                    await _verifier.CompareAsync(Num("offset"),Convert.FromBase64String(comparison));value=true;break;
                case "finishVerify":
                    if(_verifier is null||Str("token")!=_verifyToken)throw new InvalidOperationException("Invalid audio verification token");
                    try{value=_verifier.Finish();}
                    finally{_verifier.Dispose();_verifier=null;_verifyToken=null;}
                    break;
                case "cancelVerify":
                    if(_verifier is null||Str("token")!=_verifyToken)throw new InvalidOperationException("Invalid audio verification token");
                    _verifier.Dispose();_verifier=null;_verifyToken=null;value=true;break;
                case "beginWrite":
                    if(_writer is not null||_reader is not null||_verifier is not null)throw new InvalidOperationException("Audio transfer already open");
                    _writer=_store.Begin(Str("id"),Str("name"),Num("size"),Str("type"),p.GetProperty("replace").GetBoolean(),
                        p.TryGetProperty("preserve",out var preserve)&&preserve.GetBoolean());
                    _writeToken=Guid.NewGuid().ToString("N");value=_writeToken;break;
                case "append":
                    if(_writer is null||Str("token")!=_writeToken)throw new InvalidOperationException("Invalid audio write token");
                    string encoded=Str("data");
                    if(encoded.Length>((DeviceAudioRecoveryStore.ChunkBytes+2)/3)*4)throw new InvalidDataException("Audio chunk too large");
                    await _writer.AppendAsync(Num("offset"),Convert.FromBase64String(encoded));value=true;break;
                case "finish":
                    if(_writer is null||Str("token")!=_writeToken)throw new InvalidOperationException("Invalid audio write token");
                    try{value=await _writer.FinishAsync();}
                    finally{_writer.Dispose();_writer=null;_writeToken=null;}
                    break;
                case "beginRead":
                case "beginAlarmCopy":
                    if(_reader is not null||_writer is not null||_verifier is not null)throw new InvalidOperationException("Audio transfer already open");
                    _reader=action=="beginAlarmCopy"?await _store.OpenAlarmCopyAsync(Str("generation"),Str("sha256")):await _store.OpenAsync(Str("id"));
                    if(_reader is null){value=null;break;}
                    _readToken=Guid.NewGuid().ToString("N");value=new {token=_readToken,meta=_reader.Info};break;
                case "read":
                    if(_reader is null||Str("token")!=_readToken)throw new InvalidOperationException("Invalid audio read token");
                    long offset=Num("offset");
                    var data=await _reader.ReadAsync(offset);
                    value=new {offset,data=Convert.ToBase64String(data)};break;
                case "closeRead":
                    if(_reader is null||Str("token")!=_readToken)throw new InvalidOperationException("Invalid audio read token");
                    _reader.Dispose();_reader=null;_readToken=null;value=true;break;
                case "cancel":
                    if(_writer is null||Str("token")!=_writeToken)throw new InvalidOperationException("Invalid audio write token");
                    _writer.Dispose();_writer=null;_writeToken=null;value=true;break;
                default:throw new InvalidDataException("Unknown audio transfer action");
            }
            if(Eligible(epoch))_core.PostWebMessageAsJson(JsonSerializer.Serialize(new{channel=ResponseChannel,requestId=request,ok=true,value},Wire));
        }
        catch
        {
            // Do not expose exception messages, local paths, IDs or filenames
            // in diagnostics. Original generations remain unchanged on error.
            Reset();
            if(Eligible(epoch)&&Regex.IsMatch(request,@"\A[a-f0-9]{32}\z"))
                try{_core.PostWebMessageAsJson(JsonSerializer.Serialize(new{channel=ResponseChannel,requestId=request,ok=false,error="device-audio-recovery-failed"},Wire));}catch{}
        }
        finally{_gate.Release();}
    }
    public void Dispose()
    {
        if(_disposed)return;_disposed=true;_epoch++;
        try{_core.NavigationStarting-=OnNavigation;_core.ContentLoading-=OnContent;_core.NavigationCompleted-=OnCompleted;_core.WebMessageReceived-=OnMessage;}catch{}
        Retire();
    }

    internal const string BootScript="""
        (()=>{if(window.top!==window||location.origin!=='https://michelslife.local'||location.pathname!=='/index.html'||!window.chrome?.webview)return;
        const web=window.chrome.webview,chunk=256*1024,pending=new Map();
        let queue=Promise.resolve();
        const serial=fn=>{const task=queue.then(fn);queue=task.catch(()=>{});return task;};
        const rpc=(action,payload={})=>new Promise((resolve,reject)=>{
          const random=new Uint8Array(16);crypto.getRandomValues(random);
          const requestId=Array.from(random,v=>v.toString(16).padStart(2,'0')).join('');
          const timer=setTimeout(()=>{pending.delete(requestId);reject(Error('Device audio transfer timed out'));},300000);
          pending.set(requestId,{resolve,reject,timer});
          try{web.postMessage({channel:'mlv-device-audio-v1',requestId,action,...payload});}
          catch(error){clearTimeout(timer);pending.delete(requestId);reject(error);}
        });
        web.addEventListener('message',event=>{
          const data=event.data;if(!data||data.channel!=='mlv-device-audio-result-v1')return;
          const call=pending.get(data.requestId);if(!call)return;
          pending.delete(data.requestId);clearTimeout(call.timer);
          if(data.ok===true)call.resolve(data.value);else call.reject(Error('Device audio recovery unavailable'));
        });
        const encode=part=>new Promise((resolve,reject)=>{
          const reader=new FileReader();reader.onload=()=>{const raw=String(reader.result||''),index=raw.indexOf(';base64,');if(index<0)reject(Error('Invalid audio block'));else resolve(raw.slice(index+8));};
          reader.onerror=()=>reject(Error('Audio read failed'));reader.readAsDataURL(part);
        });
        const put=(id,name,blob,replace=false,preserve=false)=>serial(async()=>{
          if(!(blob instanceof Blob)||!Number.isSafeInteger(blob.size)||blob.size<128)throw Error('Invalid audio data');
          const token=await rpc('beginWrite',{id,name,size:blob.size,type:blob.type||'',replace,preserve});
          try{
            for(let offset=0;offset<blob.size;offset+=chunk){
              const data=await encode(blob.slice(offset,Math.min(blob.size,offset+chunk)));
              await rpc('append',{token,offset,data});
            }
            const result=await rpc('finish',{token});
            if(result?.id!==id||result.size!==blob.size||result.name!==name||result.type!==(blob.type||''))throw Error('Audio commit mismatch');
            return result;
          }catch(error){try{await rpc('cancel',{token});}catch(_){}throw error;}
        });
        const verify=(id,name,blob,sha256)=>serial(async()=>{
          if(!(blob instanceof Blob)||!Number.isSafeInteger(blob.size)||blob.size<128||!/^[a-f0-9]{64}$/.test(sha256))throw Error('Invalid audio verification input');
          const token=await rpc('beginVerify',{id,name,size:blob.size,type:blob.type||'',sha256});
          try{
            for(let offset=0;offset<blob.size;offset+=chunk){
              const data=await encode(blob.slice(offset,Math.min(blob.size,offset+chunk)));
              await rpc('compare',{token,offset,data});
            }
            const result=await rpc('finishVerify',{token});
            if(result?.id!==id||result.name!==name||result.size!==blob.size||result.type!==(blob.type||'')||result.sha256!==sha256)throw Error('Audio verification mismatch');
            return result;
          }catch(error){try{await rpc('cancelVerify',{token});}catch(_){}throw error;}
        });
        const get=(id,archive=null)=>serial(async()=>{
          const start=archive?await rpc('beginAlarmCopy',{generation:archive.generation,sha256:archive.sha256}):await rpc('beginRead',{id});if(start===null)return null;
          const {token,meta}=start;
          try{
            if(meta?.id!==id||(archive&&meta.sha256!==archive.sha256)||!Number.isSafeInteger(meta.size)||meta.size<128)throw Error('Invalid audio recovery metadata');
            const parts=[];
            for(let offset=0;offset<meta.size;offset+=chunk){
              const row=await rpc('read',{token,offset});
              if(row?.offset!==offset||typeof row.data!=='string')throw Error('Audio read mismatch');
              const raw=atob(row.data),bytes=Uint8Array.from(raw,c=>c.charCodeAt(0));
              if(bytes.length!==Math.min(chunk,meta.size-offset))throw Error('Audio block length mismatch');
              parts.push(bytes);
            }
            const blob=new Blob(parts,{type:meta.type});
            if(blob.size!==meta.size)throw Error('Audio recovery size mismatch');
            return {meta,blob};
          }finally{await rpc('closeRead',{token});}
        });
        Object.defineProperty(window,'MLVNativeDeviceAudio',{value:Object.freeze({list:(kind='all')=>serial(()=>rpc('list',{kind})),
          put:(id,name,blob,replace=false)=>put(id,name,blob,replace),
          verify,
          inspectFocus:()=>serial(()=>rpc('inspectFocus')),
          exportFocusCopy:(id,sha256)=>serial(()=>rpc('exportFocusCopy',{id,sha256})),
          preserveAlarm:(name,blob)=>put('selected',name,blob,false,true),
          listAlarmCopies:()=>serial(()=>rpc('listAlarmCopies')),
          getAlarmCopy:(generation,sha256)=>get('selected',{generation,sha256}),
          selectAlarmCopy:(generation,sha256)=>serial(()=>rpc('selectAlarmCopy',{generation,sha256})),
          recoverAlarmCopy:(generation,sha256)=>serial(()=>rpc('recoverAlarmCopy',{generation,sha256})),
          exportAlarmCopy:(generation,sha256)=>serial(()=>rpc('exportAlarmCopy',{generation,sha256})),
          get:id=>get(id)}),writable:false,configurable:false});
        })()
        """;
}
