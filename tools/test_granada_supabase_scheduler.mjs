import assert from 'node:assert/strict';
import fs from 'node:fs';
const html=fs.readFileSync(new URL('../src/MichelsLife/frontend/index.html',import.meta.url),'utf8');
const start=html.indexOf('function scheduleAutoSync(){',html.indexOf('<script id="mlv-v30216-supabase-sync-script">'));
const end=html.indexOf('async function refreshOverview(){',start);
assert.ok(start>=0&&end>start);
const code=html.slice(start,end);
function fixture(){
 let now=0,id=0,owner='A',state={id:'A'},dirty=false,connected=true,busy=false;
 const timers=new Map(),calls=[],writes=[];
 const runtime={get connected(){return connected},get cloudBusy(){return busy}};
 const api=new Function('boardOwner','session','meta','saveMeta','runtime','setTimeout','clearTimeout','sync','getBoard',
   'let syncTimer=0,autoSyncTicket=null,applying=false,state=getBoard();\n'+code+
   '\nreturn {scheduleAutoSync,replaceBoard:()=>{state=getBoard()}}')(
   ()=>owner,()=>owner?{user:{id:owner}}:null,()=>({dirty}),p=>{dirty=p.dirty;writes.push(p)},
   runtime,(fn,delay)=>{timers.set(++id,{fn,at:now+delay});return id},k=>timers.delete(k),
   async()=>{calls.push(owner);dirty=false},()=>state);
 function advance(ms){const target=now+ms;for(;;){const next=[...timers].sort((a,b)=>a[1].at-b[1].at)[0];if(!next||next[1].at>target)break;now=next[1].at;timers.delete(next[0]);next[1].fn();}now=target;}
 return {api,advance,calls,writes,timers,busy:v=>busy=v,change:o=>{owner=o;state={id:o};api.replaceBoard();dirty=false},disconnect:()=>connected=false};
}
{
 const x=fixture();x.api.scheduleAutoSync();
 for(let i=0;i<24;i++){x.advance(100);x.api.scheduleAutoSync();}
 assert.equal(x.timers.size,1);x.advance(100);
 assert.deepEqual(x.calls,['A'],'repeated saves cannot slide initial deadline');
 assert.equal(x.writes.length,1,'dirty metadata only written on transition');
}
{
 const x=fixture();x.busy(true);x.api.scheduleAutoSync();x.advance(2500);assert.deepEqual(x.calls,[]);
 x.busy(false);x.advance(2500);assert.deepEqual(x.calls,['A'],'busy timer must rearm');
}
{
 const x=fixture();x.api.scheduleAutoSync();x.change('B');x.advance(2500);assert.deepEqual(x.calls,[]);
 x.api.scheduleAutoSync();x.advance(2500);assert.deepEqual(x.calls,['B']);
}
{
 const x=fixture();x.api.scheduleAutoSync();x.change('B');x.change('A');x.advance(2500);
 assert.deepEqual(x.calls,[],'old A timer must not execute on replacement A board');
}
{
 const x=fixture();x.api.scheduleAutoSync();x.disconnect();x.advance(2500);assert.deepEqual(x.calls,[]);
}
console.log('PASS: 5 production auto-sync deadline and account boundary cases');
