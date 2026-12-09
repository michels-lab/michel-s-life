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
 Check(File.ReadAllText(Path.Combine(store.Folder(a),"previous.michelslife"))==Snapshot(1),"prior generation preserved");
 Check(await store.SaveAsync(b,Snapshot(8)),"separate account");
 Check(await store.SaveAsync("guest",Snapshot(3)),"separate guest");
 Check(store.Folder(a)!=store.Folder(b)&&!store.Folder(a).Contains(a)&&store.Exists("guest"),"scopes isolated and pseudonymous");
 var prior=File.ReadAllText(Path.Combine(store.Folder(a),"latest.michelslife"));
 await Reject(()=>store.SaveAsync(a,Snapshot(-1)),"invalid XP rejected");
 await Reject(()=>store.SaveAsync(a,Snapshot(5,"{\"refreshToken\":\"synthetic_secret\"}")),"nested credentials rejected");
 await Reject(()=>store.SaveAsync(a,Snapshot(5).Replace("\"xp\":5","\"xp\":5,\"xp\":6")),"duplicate board key rejected");
 await Reject(()=>store.SaveAsync(a,Snapshot(5).Replace("michelsLife.journal.v30184","michelsLife.supabase.session.v30216")),"unknown private storage rejected");
 await Reject(()=>store.SaveAsync(a,Snapshot(5).Replace("\\u0022xp\\u0022:5","\\u0022xp\\u0022:9")),"conflicting state rejected");
 Check(File.ReadAllText(Path.Combine(store.Folder(a),"latest.michelslife"))==prior,"failed candidates preserve original");
 var latest=Path.Combine(store.Folder(a),"latest.michelslife");File.WriteAllText(latest,"broken fixture");
 await Reject(()=>store.SaveAsync(a,Snapshot(6)),"corrupt existing copy retained");
 Check(File.ReadAllText(latest)=="broken fixture","corrupt bytes not overwritten");
 await Reject(()=>store.SaveAsync("../bad",Snapshot(1)),"path injection rejected");
 Check(store.Any(),"recovery exists independently of browser profile");
 Console.WriteLine($"Recovery store: {count} assertions passed");
}finally{Directory.Delete(root,true);}
