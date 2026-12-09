using System.Text.Json;
using MichelsLife;
string root=Path.Combine(Path.GetTempPath(),"mlv-recovery-test-"+Guid.NewGuid().ToString("N"));
int count=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;Console.WriteLine("PASS "+name);}
async Task Reject(Func<Task> action,string name){try{await action();}catch(Exception e) when(e is InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException){Check(true,name);return;}throw new Exception("Accepted "+name);}
string Snapshot(int xp,string journal="fixture")
{
 var board=new {missions=new[]{new{id="synthetic"}},xp};
 return JsonSerializer.Serialize(new {app="Michel's Life",type="portable",cloudPayloadVersion=2,state=board,
     localStorage=new Dictionary<string,string>{{"vida_rpg_personal_progress_v2",JsonSerializer.Serialize(board)},{"michelsLife.journal.v30184",journal}}});
}
try{
 var store=new WindowsRecoveryStore(root);string a="11111111-1111-1111-1111-111111111111",b="22222222-2222-2222-2222-222222222222";
 Check(await store.SaveAsync(a,Snapshot(1)),"initial account checkpoint");
 Check(!await store.SaveAsync(a,Snapshot(1)),"unchanged data does not rotate");
 Check(await store.SaveAsync(a,Snapshot(2)),"changed account checkpoint");
 Check((await store.ReadAsync(a,true)).Json==Snapshot(1),"prior generation preserved");
 Check(await store.SaveAsync(b,Snapshot(8)),"separate account");
 Check(await store.SaveAsync("guest",Snapshot(3)),"separate guest");
 Check(store.Folder(a)!=store.Folder(b)&&!store.Folder(a).Contains(a)&&store.Exists("guest"),"scopes isolated and pseudonymous");
 store.FreezeExisting();
 var restarted=new WindowsRecoveryStore(root);
 Check(restarted.ReviewPending(a)&&restarted.ReviewPending(b)&&restarted.ReviewPending("guest"),"recovery review survives reopening store");
 Check(!await restarted.SaveAsync(a,Snapshot(99)),"review prevents automatic rotation across restart");
 Check((await restarted.ReadAsync(a,false)).Json==Snapshot(2),"review preserves current generation");
 string? preserved=await restarted.PreserveAndResumeAsync(a);
 Check(preserved is not null&&!restarted.ReviewPending(a)&&restarted.ReviewPending(b),"explicit resume scoped to one account");
 Check(File.ReadAllText(Path.Combine(preserved!,"latest.checkpoint"))==File.ReadAllText(Path.Combine(store.Folder(a),"latest.checkpoint")),"resumed account prior bytes archived");
 Check(await restarted.SaveAsync(a,Snapshot(3)),"reviewed account can checkpoint again");
 Check(!await restarted.SaveAsync(b,Snapshot(99)),"unreviewed account stays protected");
 var prior=File.ReadAllText(Path.Combine(store.Folder(a),"latest.checkpoint"));
 await Reject(()=>store.SaveAsync(a,Snapshot(-1)),"invalid XP rejected");
 await Reject(()=>store.SaveAsync(a,Snapshot(5,"{\"refreshToken\":\"synthetic_secret\"}")),"nested credentials rejected");
 await Reject(()=>store.SaveAsync(a,Snapshot(5).Replace("\"xp\":5","\"xp\":5,\"xp\":6")),"duplicate board key rejected");
 await Reject(()=>store.SaveAsync(a,Snapshot(5).Replace("michelsLife.journal.v30184","michelsLife.supabase.session.v30216")),"unknown private storage rejected");
 var divergent=JsonSerializer.Deserialize<System.Text.Json.Nodes.JsonObject>(Snapshot(5))!;
 divergent["state"]!["xp"]=9;
 await Reject(()=>store.SaveAsync(a,divergent.ToJsonString()),"conflicting state rejected");
 Check(File.ReadAllText(Path.Combine(store.Folder(a),"latest.checkpoint"))==prior,"failed candidates preserve original");
 var latest=Path.Combine(store.Folder(a),"latest.checkpoint");File.WriteAllText(latest,"broken fixture");
 await Reject(()=>store.SaveAsync(a,Snapshot(6)),"corrupt existing copy retained");
 Check(File.ReadAllText(latest)=="broken fixture","corrupt bytes not overwritten");
 await Reject(()=>store.SaveAsync("../bad",Snapshot(1)),"path injection rejected");
 var browser=Path.Combine(root,"synthetic-WebView2Profile");
 Directory.CreateDirectory(browser);File.WriteAllText(Path.Combine(browser,"Local Storage"),"synthetic");
 Directory.Delete(browser,true);
 Check(store.Any()&&store.Exists(b)&&store.Exists("guest"),"recovery survives removal of synthetic browser profile");
 WindowsRecoveryStore.Validate((await store.ReadAsync(b,false)).Json);
 var foreign=File.ReadAllText(Path.Combine(store.Folder(b),"latest.checkpoint"));
 File.WriteAllText(Path.Combine(store.Folder("guest"),"latest.checkpoint"),foreign);
 await Reject(async()=>{_=await store.ReadAsync("guest",false);},"misplaced account recovery rejected");
 var packed=System.Text.Json.Nodes.JsonNode.Parse(foreign)!;
 packed["payloadSha256"]=new string('0',64);
 File.WriteAllText(Path.Combine(store.Folder(b),"latest.checkpoint"),packed.ToJsonString());
 await Reject(async()=>{_=await store.ReadAsync(b,false);},"tampered payload digest rejected");
 Check(!Directory.Exists(browser),"no browser data recreated by native store");
 Console.WriteLine($"Recovery store: {count} assertions passed");
}finally{Directory.Delete(root,true);}
