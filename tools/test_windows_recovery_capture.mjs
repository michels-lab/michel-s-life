import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const source=fs.readFileSync('src/MichelsLife/NativeDurableCheckpoint.cs','utf8');
const script=name=>source.split(name+'="""')[1].split('"""')[0];
const boardKey='vida_rpg_personal_progress_v2';
const ownerKey='michelsLife.supabase.boardOwner.v30218';
const a='11111111-1111-1111-1111-111111111111',b='22222222-2222-2222-2222-222222222222';
function fixture({board={missions:[{id:'synthetic'}],xp:17},alarms=null,owner='',session=null,origin='https://michelslife.local',path='/index.html'}={}){
 const data=new Map([[ownerKey,owner],['private.session','SECRET_SENTINEL']]);
 if(board!==null)data.set(boardKey,JSON.stringify(board));
 if(alarms!==null)data.set('michelsLife.alarms.v1',JSON.stringify(alarms));
 const hints=[];
 const ctx={chrome:{webview:{postMessage:v=>hints.push(v)}},location:{origin,pathname:path},localStorage:{getItem:k=>data.get(k)??null,setItem:(k,v)=>data.set(k,String(v))},
  document:{documentElement:{classList:{contains:()=>false}}},LeftNavV30171:{},
  MLVCloudSharedStorageV30216:{capture:()=>Object.fromEntries([...data].filter(([k])=>k===boardKey))},
  SupabaseSyncV30216:{session:()=>session}};
 ctx.window=ctx;ctx.top=ctx;vm.createContext(ctx);
 vm.runInContext(script('BootScript'),ctx);
 return {data,ctx,hints,read:()=>vm.runInContext(script('ReadScript'),ctx)};
}
test('native account checkpoint requests only nonce and channel; stale acknowledgement ignored',async()=>{
 const f=fixture(),listeners=new Set(),timers=new Map();let counter=0;
 f.ctx.crypto={randomUUID:()=>a};
 f.ctx.setTimeout=fn=>{timers.set(++counter,fn);return counter};
 f.ctx.clearTimeout=id=>timers.delete(id);
 f.ctx.chrome.webview.addEventListener=(name,fn)=>listeners.add(fn);
 f.ctx.chrome.webview.removeEventListener=(name,fn)=>listeners.delete(fn);
 const pending=f.ctx.__MLVPreserveAccountCheckpoint();
 assert.deepEqual(Object.keys(f.hints[0]).sort(),['channel','nonce']);
 assert.equal(f.hints[0].channel,'mlv-native-account-checkpoint-v1');
 assert.equal(f.hints[0].nonce,a);
 for(const fn of listeners)fn({data:{channel:f.hints[0].channel,nonce:b,ok:true}});
 assert.equal(listeners.size,1);
 for(const fn of listeners)fn({data:{channel:f.hints[0].channel,nonce:a,ok:true}});
 assert.equal(await pending,true);assert.equal(listeners.size,0);assert.equal(timers.size,0);
 const timeout=f.ctx.__MLVPreserveAccountCheckpoint();
 for(const fn of timers.values())fn();
 assert.equal(await timeout,false);assert.equal(listeners.size,0);
});
test('existing guest checkpoint contains no device/auth storage',()=>{
 const f=fixture();const result=f.read();assert.equal(result.scope,'guest');assert.equal(result.missing,false);assert.equal(result.meaningful,true);assert.equal(typeof result.backupJson,'string');assert.deepEqual(JSON.parse(result.backupJson).state,JSON.parse(f.data.get(boardKey)));assert.doesNotMatch(JSON.stringify(result),/SECRET_SENTINEL|private.session/);
});
test('account scope matches actual authenticated account only',()=>{
 assert.equal(fixture({owner:a,session:{user:{id:a},access_token:'SECRET_SENTINEL'}}).read().scope,a);
 for(const args of [{owner:a,session:{user:{id:b}}},{owner:a},{session:{user:{id:b}}},{session:{access_token:'x'}}])assert.equal(fixture(args).read(),null);
});
test('loss flag is captured before default board appears',()=>{
 const f=fixture({board:null});f.data.set(boardKey,JSON.stringify({missions:[],xp:0,settings:{characterName:'Player'}}));
 const result=f.read();assert.equal(result.missing,true);assert.equal(result.meaningful,false);
});
test('empty guest cannot qualify as meaningful; genuine empty board after edit not auto-restored',()=>{
 const f=fixture({board:{missions:[],xp:0}});assert.equal(f.read().meaningful,false);assert.equal(f.read().missing,false);
});
test('foreign document cannot produce checkpoint',()=>{
 assert.equal(fixture({origin:'https://example.invalid'}).read(),null);assert.equal(fixture({path:'/other'}).read(),null);
});

test('missing signed-in board sets cloud review before initialization, never changes board or login',()=>{
 const f=fixture({board:null,owner:a,session:{user:{id:a}}});
 const proof=JSON.parse(f.data.get('michelsLife.restoreReview.v1'));
 assert.equal(proof.ownerId,a);assert.equal(proof.source,'native-profile-recovery');
 assert.equal(f.data.has(boardKey),false);
 assert.equal(fixture({board:null}).data.has('michelsLife.restoreReview.v1'),false);
});

test('single serialized payload is immune to WebView object reordering',()=>{
 const board={missions:[{id:'synthetic',data:[1e-7,'é','✨']}],xp:17};
 const result=fixture({board}).read();
 const wire=JSON.parse(JSON.stringify({meaningful:result.meaningful,backupJson:result.backupJson,missing:result.missing,scope:result.scope}));
 const backup=JSON.parse(wire.backupJson);assert.deepEqual(backup.state,JSON.parse(backup.localStorage[boardKey]));
 assert.equal(wire.backupJson,result.backupJson);
});

test('native change hint is fixed and contains no private payload; foreign document never gets it',()=>{
 const f=fixture({owner:a,session:{user:{id:a},access_token:'SECRET_SENTINEL'}});
 assert.equal(f.ctx.__MLVRequestNativeCheckpoint(),true);
 assert.deepEqual(f.hints,['mlv-native-checkpoint-v1']);
 assert.equal(fixture({origin:'https://example.invalid'}).ctx.__MLVRequestNativeCheckpoint,undefined);
 assert.equal(fixture({path:'/other'}).ctx.__MLVRequestNativeCheckpoint,undefined);
 f.ctx.location.origin='https://example.invalid';
 assert.equal(f.ctx.__MLVRequestNativeCheckpoint(),false);
 assert.equal(f.hints.length,1);
});

test('parseable corrupt board is held before migrations; a legitimate empty/legacy board is not loss',()=>{
 for(const board of [
  {missions:[{id:'one'},{id:'one'}],xp:17},{missions:[{id:1},{id:'1'}]},
  {missions:[{id:' '}]},{missions:[{id:false}]},{missions:[null]},{missions:[],xp:-1},
  {missions:[],xp:'17'},{missions:[],xp:Number.MAX_SAFE_INTEGER+1}
 ]){
  const f=fixture({board,owner:a,session:{user:{id:a}}});
  assert.equal(f.ctx.__MLVRecoveryMissingAtBoot,true);
  assert.equal(JSON.parse(f.data.get('michelsLife.restoreReview.v1')).ownerId,a);
  assert.equal(f.data.get(boardKey),JSON.stringify(board),'preboot inspection must not replace source bytes');
 }
 for(const board of [{missions:[],xp:0},{missions:[{id:17}]},{missions:[{id:'ok'}],xp:1.5}]){
  const f=fixture({board});assert.equal(f.ctx.__MLVRecoveryMissingAtBoot,false);
  assert.equal(f.data.has('michelsLife.restoreReview.v1'),false);
 }
});
test('parseable corrupt alarm schedules are flagged before a normalizer drops entries',()=>{
 const base={id:'one',label:'Synthetic',time:'09:00',repeat:'daily',date:'',days:[],sound:'gentle',dueAt:0,enabled:true};
 const valid=[[],[base],[{...base,id:'once',repeat:'once',date:'2028-02-29',dueAt:17}],[{...base,id:'weekly',repeat:'weekly',days:[1,3]}]];
 for(const alarms of valid)assert.equal(fixture({alarms}).ctx.__MLVAlarmMissingAtBoot,false);
 for(const alarms of [[base,{...base}], [{...base,time:'24:00'}],[{...base,enabled:'false'}],
  [{...base,repeat:'once',date:'2026-02-30'}],[{...base,repeat:'weekly',days:[1,1]}],
  [{...base,repeat:'weekly',days:[7]}],[{...base,dueAt:17}],
  [{...base,id:'../outside'}],Array.from({length:81},(_,i)=>({...base,id:String(i)}))]){
  const f=fixture({alarms});assert.equal(f.ctx.__MLVAlarmMissingAtBoot,true);
  assert.equal(f.data.get('michelsLife.alarms.v1'),JSON.stringify(alarms),'preboot must retain original schedule');
 }
});

const langSource=fs.readFileSync('src/MichelsLife/NativeDeviceLanguagePreference.cs','utf8');
const langBoot=langSource.split('BootScript="""')[1].split('"""')[0];
function langFixture({base='en',choice='es',allowLegacy=choice===null,origin='https://michelslife.local',existing={}}={}){
 const key='michelsLife.language.v1',override='michelsLife.language.userOverrideBase.v1';
 const data=new Map(Object.entries(existing)),events=[],hints=[];
 const ctx={location:{origin,pathname:'/index.html'},chrome:{webview:{postMessage:x=>hints.push(x)}},document:{addEventListener:(kind,fn)=>events.push(fn)},
  localStorage:{getItem:k=>data.get(k)??null,setItem:(k,v)=>data.set(k,String(v)),removeItem:k=>data.delete(k)}};
 ctx.window=ctx;ctx.top=ctx;vm.createContext(ctx);
 vm.runInContext(langBoot.replace('__BASE_JSON__',JSON.stringify(base)).replace('__CHOICE_JSON__',JSON.stringify(choice)).replace('__ALLOW_LEGACY_JSON__',JSON.stringify(allowLegacy)),ctx);
 return {ctx,data,key,override,hints,boot:()=>events.forEach(fn=>fn())};
}
test('missing device language restored without replacing existing preference, auth or unrelated storage',()=>{
 const f=langFixture({existing:{'private.session':'SECRET_SENTINEL'}});
 assert.equal(f.data.get(f.key),'es');assert.equal(f.data.get(f.override),'en');assert.equal(f.data.get('private.session'),'SECRET_SENTINEL');
 const old=langFixture({existing:{[f.key]:'en',[f.override]:'en'}});
 assert.equal(old.data.get(f.key),'en');assert.equal(old.data.get(f.override),'en');
 const partial=langFixture({existing:{[f.override]:'en'}});
 assert.equal(partial.data.has(f.key),false);
 const foreign=langFixture({origin:'https://example.invalid'});
 assert.equal(foreign.data.has(f.key),false);assert.equal(foreign.ctx.__MLVDeviceLanguageChanged,undefined);
});
test('device language hints allow only explicit valid choice against installer base; no arbitrary data',()=>{
 const f=langFixture({choice:null,existing:{'michelsLife.language.v1':'es','michelsLife.language.userOverrideBase.v1':'en'}});
 f.boot();assert.equal(f.hints.length,1);assert.equal(f.hints[0].kind,'legacy');
 assert.equal(f.ctx.__MLVDeviceLanguageChanged('en','en'),true);
 assert.equal(f.ctx.__MLVDeviceLanguageChanged('fr','en'),false);
 assert.equal(f.ctx.__MLVDeviceLanguageChanged('es','es'),false);
 assert.equal(f.hints.length,2);assert.equal(f.hints[1].kind,'explicit');
 assert.deepEqual(Object.keys(f.hints[1]).sort(),['channel','choice','installBase','kind']);
 const baseline=langFixture({choice:null});baseline.boot();assert.equal(baseline.hints.length,0);
 const mismatched=langFixture({existing:{'michelsLife.language.installDefault.v1':'es'}});assert.equal(mismatched.data.has(mismatched.key),false);
});

test('native reset tombstone denies passive browser import but permits explicit user selection',()=>{
 const f=langFixture({choice:null,allowLegacy:false,existing:{'michelsLife.language.v1':'es','michelsLife.language.userOverrideBase.v1':'en'}});
 f.boot();assert.equal(f.hints.length,0,'existing native reset must not send stale legacy hint');
 assert.equal(f.data.get(f.key),'es','bootstrap must not silently rewrite conflicting browser bytes');
 assert.equal(f.ctx.__MLVDeviceLanguageChanged('es','en'),true);
 assert.equal(f.hints.length,1);assert.equal(f.hints[0].kind,'explicit');
 const fresh=langFixture({choice:null,allowLegacy:true,existing:{[f.key]:'es',[f.override]:'en'}});
 fresh.boot();assert.equal(fresh.hints.length,1);assert.equal(fresh.hints[0].kind,'legacy');
});

test('completed empty board can request preference-only capture without falsely claiming progress',()=>{
 const f=fixture({board:{missions:[],xp:0,createdAt:'fixture',settings:{onboardingRequired:false,textColor:'#112233'}}});
 assert.equal(f.read().meaningful,false);assert.equal(f.read().preferencesReady,true);
 assert.equal(fixture({board:{missions:[],xp:0,settings:{onboardingRequired:true}}}).read().preferencesReady,false);
});

for(const [name,board] of [
 ['projects',{missions:[],xp:0,settings:{v30106Projects:[{id:'project'}]}}],
 ['inbox',{missions:[],xp:0,settings:{v30106Inbox:[{id:'inbox'}]}}],
 ['decisions',{missions:[],xp:0,settings:{v30106Decisions:[{id:'decision'}]}}],
 ['Story',{missions:[],xp:0,v30162StoryChapters:[{id:'chapter'}]}],
 ['Focus history',{missions:[],xp:0,v30162FocusSessions:[{id:'focus'}]}],
 ['deletion history',{missions:[],xp:0,settings:{v260DeletedMissionIds:['deleted']}}],
 ['achievements',{missions:[],xp:0,achievements:[{id:'achievement'}]}]
])test(name+' alone is meaningful durable board data',()=>assert.equal(fixture({board}).read().meaningful,true));

// Economy-only records are durable personal progress, not a fresh guest board.
test('earned coin history and equipped inventory alone are meaningful, defaults are not',()=>{
 for(const board of [{missions:[],xp:0,totalCoinsEarned:120},{missions:[],xp:0,equipped:{head:'synthetic-owned'}}])assert.equal(fixture({board}).read().meaningful,true);
 for(const equipped of [{},{head:null,petHat:'',petFace:'   '},{head:false}])
  assert.equal(fixture({board:{missions:[],xp:0,totalCoinsEarned:0,equipped}}).read().meaningful,false);
});

const vaultPrefix='michelsLife.supabase.localAccount.v30218.',guestVault='michelsLife.supabase.localGuest.v30218';
function vault(owner,id='old-account'){
 const board={missions:[{id}],xp:42},local={[boardKey]:JSON.stringify(board),'michelsLife.journal.v30184':'{"note":{"body":"synthetic"}}'};
 return JSON.stringify({version:2,ownerId:owner,snapshot:{cloudPayloadVersion:2,state:board,localStorage:local},meta:{private:'NEVER_COPY_META'}});
}
function vaultFixture(records,auth=null,owner=''){
 const f=fixture({owner,session:auth});
 for(const [k,v]of records)f.data.set(k,v);
 Object.defineProperty(f.ctx.localStorage,'length',{get:()=>f.data.size});
 f.ctx.localStorage.key=i=>[...f.data.keys()][i];
 f.ctx.MLVCloudSharedStorageV30216.allowed=k=>[boardKey,'michelsLife.journal.v30184'].includes(k);
 return {f,read:()=>vm.runInContext(script('VaultReadScript'),f.ctx)};
}
test('inactive A, B and guest v2 vaults project separate portable boards without metadata or live state',()=>{
 const x=vaultFixture([[vaultPrefix+a,vault(a,'A-only')],[vaultPrefix+b,vault(b,'B-only')],[guestVault,vault('','guest-only')]]);
 const before=[...x.f.data],result=x.read();
 assert.equal(result.rejected,0);assert.equal(result.entries.length,3);
 assert.deepEqual(Array.from(result.entries,e=>e.ownerId),[a,b,'']);
 assert.deepEqual(Array.from(result.entries,e=>JSON.parse(e.backupJson).state.missions[0].id),['A-only','B-only','guest-only']);
 assert.doesNotMatch(JSON.stringify(result),/NEVER_COPY_META|SECRET_SENTINEL|private.session/);
 assert.deepEqual([...x.f.data],before,'read-only projection must not remove or rewrite vaults');
});
test('wrong scope, legacy, malformed, conflicting board and nonshareable fields are excluded without blocking valid neighbor',()=>{
 const mismatched=vault(b),legacy=JSON.stringify({snapshot:{state:{missions:[]}}});
 const corrupt=JSON.parse(vault(a));corrupt.snapshot.localStorage[boardKey]='{"missions":[]}';
 const foreign=JSON.parse(vault(a));foreign.snapshot.localStorage['private.session']='secret';
 for(const invalid of [mismatched,legacy,'{broken',JSON.stringify(corrupt),JSON.stringify(foreign)]){
  const x=vaultFixture([[vaultPrefix+a,invalid],[vaultPrefix+b,vault(b)]]);
  const result=x.read();assert.equal(result.rejected,1);assert.equal(result.entries.length,1);assert.equal(result.entries[0].ownerId,b);
  assert.equal(x.f.data.get(vaultPrefix+a),invalid);
 }
});
test('vault projection cannot run from foreign documents or mismatched current session',()=>{
 const x=vaultFixture([[vaultPrefix+a,vault(a)]],{user:{id:b}},a);assert.equal(x.read(),null);
 const y=vaultFixture([[vaultPrefix+a,vault(a)]]);y.f.ctx.location.origin='https://example.invalid';assert.equal(y.read(),null);
});
test('oversized or noncanonical vault identity is rejected without reading arbitrary keys',()=>{
 const x=vaultFixture([[vaultPrefix+'../outside',vault(a)],[vaultPrefix+a,'x'.repeat(8*1024*1024+1)],[vaultPrefix+b,vault(b)]]);
 const result=x.read();assert.equal(result.rejected,2);assert.equal(result.entries.length,1);assert.equal(result.entries[0].ownerId,b);
});


// Exercise the actual canonical board save body with synthetic storage.
// Renderer-driven identical calls should not produce a native capture storm;
// actual edits and external loss must still schedule a durable checkpoint.
test('canonical board save emits a native hint only after changed bytes persist',()=>{
 const html=fs.readFileSync('src/MichelsLife/frontend/index.html','utf8');
 const from=html.indexOf('function save(){'),to=html.indexOf('function log(',from);
 assert.ok(from>=0&&to>from);
 const data=new Map(),hints=[],writes=[];
 const context={STORAGE_KEY:boardKey,state:{missions:[],xp:0},
  localStorage:{getItem:k=>data.get(k)??null,setItem:(k,v)=>{writes.push(k);data.set(k,v)}},
  window:{__MLVRequestNativeCheckpoint:()=>hints.push(data.get(boardKey))}};
 vm.createContext(context);vm.runInContext(html.slice(from,to),context);
 for(let i=0;i<100;i++)context.save();
 assert.equal(writes.length,1);assert.equal(hints.length,1);
 context.state.xp=1;context.save();context.save();
 assert.equal(writes.length,2);assert.equal(hints.length,2);
 data.delete(boardKey);context.save();
 assert.equal(writes.length,3);assert.equal(hints.length,3);
 assert.equal(JSON.parse(hints.at(-1)).xp,1);
 context.state.xp=2;
 context.localStorage.setItem=()=>{throw new Error('synthetic quota failure')};
 assert.throws(()=>context.save(),/quota/);assert.equal(hints.length,3);
 assert.equal(JSON.parse(data.get(boardKey)).xp,1);
});

test('native Focus completion read consumes only the authorized local document',()=>{
 const notice=fs.readFileSync('src/MichelsLife/NativeFocusCompletionNotice.cs','utf8');
 const read=notice.split('ReadEventScript = """')[1].split('"""')[0];
 for(const [origin,path,allowed] of [
  ['https://michelslife.local','/index.html',true],
  ['https://untrusted.example','/index.html',false],
  ['https://michelslife.local','/other.html',false],
  ['http://michelslife.local','/index.html',false]
 ]){
  let consumed=0;
  const ctx={location:{origin,pathname:path},FocusStoryV30162:{takeWindowsNotification:()=>{consumed++;return {type:'completed',detail:'fixture'}}},MichelsLifeI18n:{language:'es'}};
  ctx.window=ctx;
  const result=vm.runInNewContext(read,ctx);
  assert.equal(consumed,allowed?1:0);
  if(allowed){assert.equal(result.type,'completed');assert.equal(result.spanish,true);}
  else assert.equal(result,null);
 }
});
