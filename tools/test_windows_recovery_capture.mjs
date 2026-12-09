import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const source=fs.readFileSync('src/MichelsLife/NativeDurableCheckpoint.cs','utf8');
const script=name=>source.split(name+'="""')[1].split('"""')[0];
const boardKey='vida_rpg_personal_progress_v2';
const ownerKey='michelsLife.supabase.boardOwner.v30218';
const a='11111111-1111-1111-1111-111111111111',b='22222222-2222-2222-2222-222222222222';
function fixture({board={missions:[{id:'synthetic'}],xp:17},owner='',session=null,origin='https://michelslife.local',path='/index.html'}={}){
 const data=new Map([[ownerKey,owner],['private.session','SECRET_SENTINEL']]);
 if(board!==null)data.set(boardKey,JSON.stringify(board));
 const hints=[];
 const ctx={chrome:{webview:{postMessage:v=>hints.push(v)}},location:{origin,pathname:path},localStorage:{getItem:k=>data.get(k)??null,setItem:(k,v)=>data.set(k,String(v))},
  document:{documentElement:{classList:{contains:()=>false}}},LeftNavV30171:{},
  MLVCloudSharedStorageV30216:{capture:()=>Object.fromEntries([...data].filter(([k])=>k===boardKey))},
  SupabaseSyncV30216:{session:()=>session}};
 ctx.window=ctx;ctx.top=ctx;vm.createContext(ctx);
 vm.runInContext(script('BootScript'),ctx);
 return {data,ctx,hints,read:()=>vm.runInContext(script('ReadScript'),ctx)};
}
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
