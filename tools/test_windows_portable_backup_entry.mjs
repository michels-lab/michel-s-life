import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
const html=readFileSync('src/MichelsLife/frontend/index.html','utf8');
const a=html.indexOf('let portableImportBusy=false;'),b=html.indexOf("document.addEventListener('click',async e=>{const b=e.target.closest?.('[data-mlv202-action]')",a);
assert.ok(a>=0&&b>a);
const source=html.slice(a,b);
function fixture(){
 let owner='A',account='A',board='original',confirmed=true,restore=0,notification=0,save={created:true},file={backupJson:'fixture'},nativeApplied=false;
 let resolveDialog=null,resolveSave=null;
 const ctx={location:{origin:'https://michelslife.local'},window:{chrome:{webview:{}},MichelsLifeI18n:{getLanguage:()=> 'es'},SupabaseSyncV30216:{session:()=>({user:{id:account}})}},
 localStorage:{getItem:()=>owner},capture:()=>board,confirm:()=>confirmed,notify:()=>notification++,
 applyBackupJson:(_,native)=>{restore++;nativeApplied=native;},bridge:async(action)=>{
  if(action==='importPortable')return resolveDialog?await new Promise(r=>resolveDialog=r):file;
  if(action==='createRestorePoint')return resolveSave?await new Promise(r=>resolveSave=r):save;
  throw Error('unexpected action');
 }};
 vm.createContext(ctx);vm.runInContext(source+'\nthis.run=importPortableFromUi;',ctx);
 return {run:ctx.run,setSave:x=>save=x,setFile:x=>file=x,setBoard:x=>board=x,deny:()=>confirmed=false,
 holdSave:()=>resolveSave=()=>{},finishSave:x=>resolveSave(x),switchAccount:()=>{owner='B';account='B'},get restored(){return restore},get nativeApplied(){return nativeApplied},get notices(){return notification}};
}
const tick=async()=>{for(let i=0;i<8;i++)await Promise.resolve()};
let x=fixture();assert.equal(await x.run(),true);assert.equal(x.restored,1);assert.equal(x.nativeApplied,false);
x=fixture();x.setSave({created:false});assert.equal(await x.run(),false);assert.equal(x.restored,0);
x=fixture();x.setBoard('');assert.equal(await x.run(),false);assert.equal(x.restored,0);
x=fixture();x.deny();assert.equal(await x.run(),false);assert.equal(x.restored,0);
x=fixture();x.setFile({cancelled:true});assert.equal(await x.run(),false);assert.equal(x.restored,0);
x=fixture();x.holdSave();let p=x.run();await tick();x.switchAccount();x.finishSave({created:true});assert.equal(await p,false);assert.equal(x.restored,0);
x=fixture();x.holdSave();p=x.run();await tick();x.setBoard('changed');x.finishSave({created:true});assert.equal(await p,false);assert.equal(x.restored,0);
x=fixture();x.holdSave();p=x.run();await tick();assert.equal(await x.run(),false);x.finishSave({created:true});assert.equal(await p,true);assert.equal(x.restored,1);
// Native recovery uses the same confirmation and backup-before-write transaction.
const candidate={scope:'A',backupJson:'verified fixture',fileName:'latest recovery'};
x=fixture();assert.equal(await x.run(candidate),true);assert.equal(x.restored,1);assert.equal(x.nativeApplied,true);
x=fixture();assert.equal(await x.run({...candidate,scope:'B'}),false);assert.equal(x.restored,0);
x=fixture();x.setSave({created:false});assert.equal(await x.run(candidate),false);assert.equal(x.restored,0);
x=fixture();x.deny();assert.equal(await x.run(candidate),false);assert.equal(x.restored,0);
x=fixture();x.holdSave();p=x.run(candidate);await tick();x.switchAccount();x.finishSave({created:true});assert.equal(await p,false);assert.equal(x.restored,0);
x=fixture();x.holdSave();p=x.run(candidate);await tick();x.setBoard('changed');x.finishSave({created:true});assert.equal(await p,false);assert.equal(x.restored,0);
console.log('PASS: six native recovery import safety cases');
const host=readFileSync('src/MichelsLife/Program.cs','utf8');
assert.ok(host.includes('void window.MLV202ReleaseReadiness.importPortable()'));
assert.ok(!host.includes('localStorage.clear();'),'legacy native destructive storage clear must not survive');
assert.ok(!host.includes('Object.entries(localStorage)'),'native raw storage export must not survive');
assert.ok(host.includes('VerifiedBackupFile.WriteAsync'));
console.log('PASS: eight native/Settings portable import safety regressions and host wiring');
