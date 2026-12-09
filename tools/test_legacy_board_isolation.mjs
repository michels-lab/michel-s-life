import test from 'node:test';
import assert from 'node:assert/strict';
import vm from 'node:vm';
import {readFileSync} from 'node:fs';
const html=readFileSync('src/MichelsLife/frontend/index.html','utf8');
function section(start,end,offset=0){
 const i=html.indexOf(start,offset),j=html.indexOf(end,i+start.length);
 assert.ok(i>=0&&j>i,start);return html.slice(i,j);
}
const deletion=section('  function norm(s){','  function deleteMissionPermanent(id){',html.indexOf('<script id="v260-persistent-delete-fixed-top-script">'));
const carry=section('  function markDismissed(){','  function isPanelText(txt){',html.indexOf('<script id="v264-clean-no-move-status-week-script">'));
const personal=section('function hasPersonalBoard(){','function accountVaultKey(id)');
const legacy={
 'michelsLifeDeletedMissions.v260':JSON.stringify({ids:['shared-id'],keys:['shared mission|work|daily|']}),
 'michelsLifeDeletedMissions.v259':JSON.stringify({ids:['older'],keys:[]}),
 'michelsLifeMissedCarryDismissed.v264':JSON.stringify({date:'2026-12-09'}),
 'michelsLife.supabase.session.v30216':'SECRET_SENTINEL'
};
const mission={id:'shared-id',name:'Shared mission',category:'work',type:'daily'};
function fixture(){
 const data=new Map(Object.entries(legacy));let saved=0;
 const ctx={state:{missions:[{...mission}],settings:{}},localStorage:{
  getItem:k=>data.get(k)??null,setItem:(k,v)=>data.set(k,String(v)),removeItem:k=>data.delete(k)
 },todayKey:()=> '2026-12-09',safeJson:(v,d=null)=>{try{return JSON.parse(v)}catch{return d}},save:()=>{saved++;data.set('vida_rpg_personal_progress_v2',JSON.stringify(ctx.state))}};
 vm.createContext(ctx);
 vm.runInContext(deletion+'\n'+carry+'\n'+personal+'\nthis.api={loadDeleted,saveDeleted,rememberDeleted,purgeDeletedMissions,markDismissed,dismissedToday,hasPersonalBoard};',ctx);
 return {ctx,data,api:ctx.api,get saved(){return saved}};
}
test('legacy unscoped deletion mirrors cannot purge a new account or restored board',()=>{
 const x=fixture();assert.equal(x.api.purgeDeletedMissions(),0);
 assert.equal(x.ctx.state.missions.length,1);assert.equal(x.saved,0);
 x.api.saveDeleted();for(const [k,v] of Object.entries(legacy))assert.equal(x.data.get(k),v);
});
test('canonical same-board deletion remains persistent, including old state fields',()=>{
 const x=fixture();x.ctx.state.settings={v259DeletedMissionIds:['older'],v260DeletedMissionKeys:['shared mission|work|daily|']};
 assert.equal(x.api.purgeDeletedMissions(),1);assert.equal(x.ctx.state.missions.length,0);
 assert.ok(JSON.parse(x.data.get('vida_rpg_personal_progress_v2')).settings.v260DeletedMissionIds.includes('older'));
});
test('account A deletion does not cross into B or a previous recovered board',()=>{
 const x=fixture();x.api.rememberDeleted(mission);x.ctx.save();
 const a=JSON.parse(JSON.stringify(x.ctx.state));
 x.ctx.state={missions:[{...mission}],settings:{}};
 assert.equal(x.api.purgeDeletedMissions(),0);
 x.ctx.state=a;assert.equal(x.api.purgeDeletedMissions(),1);
 x.ctx.state={missions:[{...mission}],settings:{}};assert.equal(x.api.purgeDeletedMissions(),0);
 for(const [k,v] of Object.entries(legacy))assert.equal(x.data.get(k),v);
});
test('carryover dismissal belongs to current board and not a previous account',()=>{
 const x=fixture();assert.equal(x.api.dismissedToday(),false);
 x.api.markDismissed();assert.equal(x.api.dismissedToday(),true);
 const a=JSON.parse(JSON.stringify(x.ctx.state));x.ctx.state={missions:[],settings:{}};
 assert.equal(x.api.dismissedToday(),false);
 x.ctx.state=a;assert.equal(x.api.dismissedToday(),true);
 for(const [k,v] of Object.entries(legacy))assert.equal(x.data.get(k),v);
});
for(const [label,board] of [
 ['project',{missions:[],settings:{v30106Projects:[{id:'p'}]}}],
 ['inbox',{missions:[],settings:{v30106Inbox:[{id:'i'}]}}],
 ['decision',{missions:[],settings:{v30106Decisions:[{id:'d'}]}}],
 ['chapter',{missions:[],v30162StoryChapters:[{id:'c'}]}],
 ['focus history',{missions:[],v30162FocusSessions:[{id:'f'}]}],
 ['canonical deletion',{missions:[],settings:{v260DeletedMissionIds:['m']}}]
])test(label+'-only guest board is preserved before switching accounts',()=>{
 const x=fixture();x.data.set('vida_rpg_personal_progress_v2',JSON.stringify(board));assert.equal(x.api.hasPersonalBoard(),true);
});
test('unmodified empty board remains empty',()=>{
 const x=fixture();x.data.set('vida_rpg_personal_progress_v2',JSON.stringify({missions:[],xp:0,settings:{characterName:'Player'}}));assert.equal(x.api.hasPersonalBoard(),false);
});
