import test from 'node:test';
import assert from 'node:assert/strict';
import vm from 'node:vm';
import fs from 'node:fs';
const html=fs.readFileSync('src/MichelsLife/frontend/index.html','utf8');
const script=html.match(/<script id="mlv-v30216-supabase-sync-script">([\s\S]*?)<\/script>/)[1];
const extract=(a,b)=>script.slice(script.indexOf(a),script.indexOf(b,script.indexOf(a)+a.length));
const A='11111111-1111-1111-1111-111111111111',B='22222222-2222-2222-2222-222222222222';
const BOARD='vida_rpg_personal_progress_v2',JOURNAL='michelsLife.journal.v30184',OWNER='michelsLife.supabase.boardOwner.v30218',SESSION='michelsLife.supabase.session.v30216',META='michelsLife.supabase.meta.v30216',VAULT='michelsLife.supabase.localAccount.v30218.',GUEST='michelsLife.supabase.localGuest.v30218';
const initial={missions:[{id:'A-only'}],xp:12,settings:{characterName:'A'}};
function fixture(){
 let failKey=null,failOnce=false;
 const data=new Map([[BOARD,JSON.stringify(initial)],[JOURNAL,'{"private":"A journal"}'],[OWNER,A],[SESSION,JSON.stringify({access_token:'A-token',refresh_token:'A-refresh',user:{id:A}})],[META,'{"revision":4}']]);
 const storage={getItem:k=>data.get(k)??null,setItem:(k,v)=>{
  if(k===failKey){if(failOnce)failKey=null;throw Error('synthetic storage failure')}
  data.set(k,String(v));
 },removeItem:k=>data.delete(k)};
 const policy={allowed:k=>[BOARD,JOURNAL].includes(k),capture:()=>Object.fromEntries([...data].filter(([k])=>[BOARD,JOURNAL].includes(k))),restore:(values,options={})=>{
  for(const k of [BOARD,JOURNAL])storage.removeItem(k);
  for(const [k,v] of Object.entries(values||{}))if(policy.allowed(k)&&typeof v==='string')storage.setItem(k,v);
  if(options.incomingState)storage.setItem(BOARD,JSON.stringify(options.incomingState));
 }};
 let resolveCheckpoint,requests=0;
 const ctx={localStorage:storage,BOARD_OWNER_KEY:OWNER,ACCOUNT_VAULT:VAULT,GUEST_VAULT:GUEST,META_KEY:META,SESSION_KEY:SESSION,
  state:JSON.parse(JSON.stringify(initial)),applying:false,overview:{devices:['A'],backups:['A']},runtime:{},
  session:()=>JSON.parse(storage.getItem(SESSION)||'null'),meta:()=>JSON.parse(storage.getItem(META)||'{}'),
  safeJson:(raw,fallback)=>{try{return JSON.parse(raw)}catch{return fallback}},
  defaultState:()=>({missions:[],xp:0,settings:{}}),deviceId:()=> 'synthetic',deviceName:()=> 'synthetic',platform:()=> 'windows',
  es:()=>false,renderAll:()=>{},syncRuntime:()=>{},scheduleMount:()=>{},setTimeout:()=>{},location:{reload:()=>{}},
  window:{MLVCloudSharedStorageV30216:policy,chrome:{webview:{}},__MLVPreserveAccountCheckpoint:()=>{
   requests++;return new Promise(resolve=>{resolveCheckpoint=resolve});
  }}};
 vm.createContext(ctx);
 vm.runInContext(extract('function boardOwner(){','function capture(){')+'\n'+extract('function storeSession(data){','async function ensureSession(){')+'\n'+extract('function applySnapshot(snapshot){','async function pull(')+'\n'+extract('async function signOutLocal(){','async function signOut(){')+'\nthis.api={prepareAccountBoard,storeSession,preserveBeforeAccountChange,signOutLocal};',ctx);
 return {ctx,data,api:ctx.api,requests:()=>requests,ack:v=>resolveCheckpoint(v),fail:(key,once=true)=>{failKey=key;failOnce=once}};
}
test('corrupt target preflight preserves outgoing board and both vaults',()=>{
 const x=fixture();x.data.set(VAULT+B,'{corrupt');
 const before=[...x.data];
 assert.throws(()=>x.api.prepareAccountBoard(B),/Local account copy is invalid/);
 assert.deepEqual([...x.data],before);
});
test('cross-owner target v2 vault fails without clearing',()=>{
 const x=fixture();x.data.set(VAULT+B,JSON.stringify({version:2,ownerId:A,snapshot:{cloudPayloadVersion:2,state:initial,localStorage:{[BOARD]:JSON.stringify(initial)}}}));
 assert.throws(()=>x.api.prepareAccountBoard(B),/identity or board integrity mismatch/);
 assert.equal(x.data.get(OWNER),A);assert.equal(x.data.get(JOURNAL),'{"private":"A journal"}');
});
test('outgoing corrupt previous vault is not silently overwritten',()=>{
 const x=fixture();x.data.set(VAULT+A,'{old broken');
 assert.throws(()=>x.api.prepareAccountBoard(B),/Local account copy is invalid/);
 assert.equal(x.data.get(VAULT+A),'{old broken');assert.equal(x.data.get(OWNER),A);
});
test('write failure after clear rolls back board, journal, metadata and owner',()=>{
 const x=fixture();x.fail(OWNER);
 assert.throws(()=>x.api.prepareAccountBoard(B),/synthetic storage failure/);
 assert.equal(x.data.get(BOARD),JSON.stringify(initial));assert.equal(x.data.get(JOURNAL),'{"private":"A journal"}');
 assert.equal(x.data.get(META),'{"revision":4}');assert.equal(x.data.get(OWNER),A);
 assert.equal(JSON.parse(x.data.get(SESSION)).user.id,A);
 assert.equal(JSON.parse(x.data.get(VAULT+A)).ownerId,A);
});
test('failed new session write rolls back visible board and owner',()=>{
 const x=fixture();x.fail(SESSION);
 assert.throws(()=>x.api.storeSession({access_token:'B-token',user:{id:B}}),/synthetic storage failure/);
 assert.equal(x.data.get(BOARD),JSON.stringify(initial));assert.equal(x.data.get(OWNER),A);
 assert.equal(JSON.parse(x.data.get(SESSION)).user.id,A);assert.equal(x.data.get(JOURNAL),'{"private":"A journal"}');
});
test('unpersisted Journal draft blocks account switch before native capture',async()=>{
 const x=fixture();let flushes=0;
 x.ctx.window.JournalV30189={flush:()=>flushes++,hasPending:()=>true};
 await assert.rejects(x.api.preserveBeforeAccountChange(B),/Pending Journal edit/);
 assert.equal(flushes,1);assert.equal(x.requests(),0);assert.equal(x.data.get(OWNER),A);
});
test('Journal draft created during native acknowledgement blocks account switch',async()=>{
 const x=fixture();let pending=false;
 x.ctx.window.JournalV30189={flush:()=>{},hasPending:()=>pending};
 const task=x.api.preserveBeforeAccountChange(B);pending=true;x.ack(true);
 await assert.rejects(task,/Account or progress changed/);
 assert.equal(x.data.get(OWNER),A);
});
test('native negative acknowledgement and concurrent edit both cancel switch',async()=>{
 const x=fixture();let pending=x.api.preserveBeforeAccountChange(B);assert.equal(x.requests(),1);
 x.ack(false);await assert.rejects(pending,/Local recovery could not be verified/);
 pending=x.api.preserveBeforeAccountChange(B);x.data.set(JOURNAL,'{"private":"new A edit"}');x.ack(true);
 await assert.rejects(pending,/Account or progress changed/);
 assert.equal(x.data.get(OWNER),A);assert.equal(x.data.get(JOURNAL),'{"private":"new A edit"}');
});
test('native acknowledgement before actual session swap retains A and no credential inheritance',async()=>{
 const x=fixture();const pending=x.api.preserveBeforeAccountChange(B);x.ack(true);await pending;
 const assertFresh=await pending;assertFresh();
 x.api.storeSession({access_token:'B-token',user:{id:B}});
 assert.equal(x.data.get(OWNER),B);assert.equal(x.data.has(JOURNAL),false);
 assert.equal(JSON.parse(x.data.get(VAULT+A)).snapshot.state.missions[0].id,'A-only');
 assert.equal(JSON.parse(x.data.get(SESSION)).refresh_token,'');
 assert.doesNotMatch(x.data.get(VAULT+A),/A-token|A-refresh/);
});
test('post-ack microtask edits and unpersisted live state prevent switching',async()=>{
 const x=fixture();const pending=x.api.preserveBeforeAccountChange(B);x.ack(true);
 const assertFresh=await pending;
 x.data.set(JOURNAL,'{"private":"late edit"}');
 assert.throws(()=>assertFresh(),/Account or progress changed/);
 x.ctx.state.xp=19;
 await assert.rejects(x.api.preserveBeforeAccountChange(B),/live board has not been persisted/);
 x.ctx.save=()=>x.data.set(BOARD,JSON.stringify(x.ctx.state));
 const saved=x.api.preserveBeforeAccountChange(B);
 assert.equal(JSON.parse(x.data.get(BOARD)).xp,19);x.ack(true);(await saved)();
});
test('signout without native acknowledgement preserves data and inconsistent ownership cannot become guest',async()=>{
 const x=fixture();const pending=x.api.signOutLocal();x.ack(false);await assert.rejects(pending,/Local recovery could not be verified/);
 assert.equal(x.data.get(OWNER),A);assert.equal(x.data.has(GUEST),false);
 x.data.set(SESSION,JSON.stringify({access_token:'B-token',user:{id:B}}));
 await assert.rejects(x.api.signOutLocal(),/identity is inconsistent/);
 assert.equal(x.data.get(BOARD),JSON.stringify(initial));assert.equal(x.data.has(GUEST),false);
});
test('actual production auth entry points await native preservation before storing new credentials',()=>{
 for(const [a,b] of [['async function signIn','async function signUp'],['async function signUp','function authMode'],['async function verifyOtp','async function signOutLocal']]){
  const source=extract(a,b);
  assert.ok(source.indexOf('await preserveBeforeAccountChange')>=0);
  assert.ok(source.indexOf('await preserveBeforeAccountChange')<source.indexOf('storeSession(data)'));
 }
});
