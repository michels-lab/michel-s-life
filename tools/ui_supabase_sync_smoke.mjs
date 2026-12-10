import { chromium } from 'playwright';

const url=process.env.MLV_UI_URL||'http://127.0.0.1:4173';
function ok(v,m){if(!v)throw new Error(m)}

const browser=await chromium.launch({headless:true});
try{
  const page=await browser.newPage({viewport:{width:1440,height:900}});
  await page.addInitScript(()=>{
    try{
      localStorage.setItem('michelsLife.onboarding.v30200','done');
      localStorage.setItem('michelsLife.onboardingCompleted.v1','1');
    }catch(_){}
    window.__supaMock={remote:null,devices:[],history:[],pushes:0,raceOnNextPatch:false};
    const original=window.fetch.bind(window);
    window.fetch=async (input,init={})=>{
      const u=String(input);
      if(!u.startsWith('https://lqnkcqredlxrykynacwr.supabase.co'))return original(input,init);
      const path=u.split('.supabase.co')[1]||'';
      const json=(v,status=200)=>new Response(JSON.stringify(v),{status,headers:{'content-type':'application/json'}});
      const body=init.body?JSON.parse(init.body):null;
      if(path.startsWith('/auth/v1/token?grant_type=password')){
        return json({access_token:'access_test',refresh_token:'refresh_test',expires_in:3600,user:{id:'00000000-0000-0000-0000-000000000216',email:'sync-test@example.com'}});
      }
      if(path.startsWith('/auth/v1/token?grant_type=refresh_token')){
        return json({access_token:'access_test_2',refresh_token:'refresh_test_2',expires_in:3600,user:{id:'00000000-0000-0000-0000-000000000216',email:'sync-test@example.com'}});
      }
      if(path==='/auth/v1/otp'&&String(init.method||'GET').toUpperCase()==='POST'){
        window.__supaMock.lastOtpRequest=body;
        return json({});
      }
      if(path==='/auth/v1/verify'&&String(init.method||'GET').toUpperCase()==='POST'){
        window.__supaMock.lastOtpVerify=body;
        return json({access_token:'access_otp',refresh_token:'refresh_otp',expires_in:3600,user:{id:'00000000-0000-0000-0000-000000000216',email:body.email}});
      }
      if(path.startsWith('/auth/v1/logout'))return json({});
      if(path.startsWith('/rest/v1/ml_state?select='))return json(window.__supaMock.remote?[window.__supaMock.remote]:[]);
      if(path==='/rest/v1/ml_state'&&String(init.method||'GET').toUpperCase()==='POST'){
        if(window.__supaMock.remote)return json({message:'duplicate key'},409);
        window.__supaMock.remote=body;window.__supaMock.pushes++;return json([body]);
      }
      if(path.startsWith('/rest/v1/ml_state?user_id=eq.')&&String(init.method||'GET').toUpperCase()==='PATCH'){
        if(window.__supaMock.raceOnNextPatch){
          window.__supaMock.raceOnNextPatch=false;
          window.__supaMock.remote={...window.__supaMock.remote,revision:Number(window.__supaMock.remote?.revision||0)+1,updated_at:new Date(Date.now()+120000).toISOString(),source_device_id:'android_race',source_platform:'android'};
          return json([]);
        }
        const params=new URL(u).searchParams,expected=Number(String(params.get('revision')||'').replace(/^eq\./,''));
        if(!window.__supaMock.remote||Number(window.__supaMock.remote.revision)!==expected)return json([]);
        window.__supaMock.remote={...window.__supaMock.remote,...body};window.__supaMock.pushes++;
        if(window.__dirtyStorm){clearInterval(window.__dirtyStorm);window.__dirtyStorm=0;}
        return json([window.__supaMock.remote]);
      }
      if(path.startsWith('/rest/v1/ml_state?on_conflict=')){
        window.__supaMock.remote=body;window.__supaMock.pushes++;return json([body]);
      }
      if(path==='/rest/v1/ml_state_history'){
        window.__supaMock.history.push(body);return json({});
      }
      if(path.startsWith('/rest/v1/ml_devices?on_conflict=')){
        const i=window.__supaMock.devices.findIndex(x=>x.device_id===body.device_id);
        if(i>=0)window.__supaMock.devices[i]=body;else window.__supaMock.devices.push(body);
        return json({});
      }
      if(path.startsWith('/rest/v1/ml_devices?select='))return json(window.__supaMock.devices);
      if(path.startsWith('/rest/v1/ml_state_history?select='))return json(window.__supaMock.history.map((x,i)=>({id:'h'+i,revision:x.revision,source_device_id:x.source_device_id,source_platform:x.source_platform,app_version:x.app_version,reason:x.reason,created_at:new Date().toISOString()})));
      return new Response(JSON.stringify({message:'Unhandled Supabase mock '+path}),{status:500,headers:{'content-type':'application/json'}});
    };
  });
  await page.goto(url,{waitUntil:'domcontentloaded',timeout:60000});
  await page.waitForFunction(()=>window.SupabaseSyncV30216&&window.LeftNavV30171,null,{timeout:60000});

  const sourceSecurity=await page.evaluate(()=>({
    provider:window.SupabaseSyncV30216.provider,
    hasSecret:[...document.scripts].some(s=>/sb_secret_|service_role/i.test(s.textContent||'')),
    settingsText:document.body.innerText
  }));
  ok(sourceSecurity.provider==='Supabase','Supabase provider not registered');
  ok(!sourceSecurity.hasSecret,'Secret/service-role marker leaked into browser source');

  await page.evaluate(()=>{state.activeTab='settings';renderAll();});
  await page.waitForTimeout(120);
  await page.evaluate(()=>{window.LeftNavV30171.buildSettings();window.LeftNavV30171.activateSetting('sync');});
  await page.waitForTimeout(120);
  ok(await page.locator('[data-v30171-setting="sync"]').count()===1,'Dedicated Sync settings nav missing');
  ok(await page.locator('[data-mlv216-supabase-card]').count()===1,'Supabase settings card missing');

  const authDefault=await page.evaluate(()=>({
    mode:window.SupabaseSyncV30216.authMode(),
    passwordActive:document.querySelector('[data-mlv216-supa="mode-password"]')?.classList.contains('active')||false,
    codeActive:document.querySelector('[data-mlv216-supa="mode-code"]')?.classList.contains('active')||false,
    hasPassword:!!document.querySelector('[data-mlv216-supa-password]'),
    hasCode:!!document.querySelector('[data-mlv216-supa-code]')
  }));
  ok(authDefault.mode==='password'&&authDefault.passwordActive&&!authDefault.codeActive&&authDefault.hasPassword&&!authDefault.hasCode,'Password is not the default Supabase sign-in mode: '+JSON.stringify(authDefault));

  await page.click('[data-mlv216-supa="mode-code"]');
  await page.waitForTimeout(80);
  const codeMode=await page.evaluate(()=>({
    mode:window.SupabaseSyncV30216.authMode(),
    codeActive:document.querySelector('[data-mlv216-supa="mode-code"]')?.classList.contains('active')||false,
    hasCode:!!document.querySelector('[data-mlv216-supa-code]')
  }));
  ok(codeMode.mode==='code'&&codeMode.codeActive&&codeMode.hasCode,'Optional code mode did not activate: '+JSON.stringify(codeMode));
  ok((await page.evaluate(()=>localStorage.getItem('michelsLife.supabase.authMode.v30216')))===null,'Code mode must not persist as the next-session default');
  await page.fill('[data-mlv216-supa-email]','sync-test@example.com');
  await page.click('[data-mlv216-supa="send-code"]');
  await page.waitForTimeout(80);
  const otpRequested=await page.evaluate(()=>window.__supaMock.lastOtpRequest);
  ok(otpRequested?.email==='sync-test@example.com'&&otpRequested?.create_user===false,'OTP request must target an existing account without auto-signup: '+JSON.stringify(otpRequested));
  await page.fill('[data-mlv216-supa-code]','123456');
  await page.click('[data-mlv216-supa="verify-code"]');
  await page.waitForTimeout(120);
  const otpVerified=await page.evaluate(()=>({verify:window.__supaMock.lastOtpVerify,connected:window.SupabaseSyncV30216.runtime.connected}));
  ok(otpVerified.verify?.email==='sync-test@example.com'&&otpVerified.verify?.token==='123456'&&otpVerified.verify?.type==='email','OTP verification payload is wrong: '+JSON.stringify(otpVerified));
  ok(otpVerified.connected,'OTP verification did not establish a Supabase session');
  // Sign-out now intentionally reloads the shared WebView to clear cached
  // Journal/Goal/Calendar modules from the previous Supabase account.
  const loggedOutReload=page.waitForEvent('load',{timeout:30000});
  await page.evaluate(async()=>window.SupabaseSyncV30216.signOut());
  await loggedOutReload;
  await page.waitForFunction(()=>window.SupabaseSyncV30216,null,{timeout:30000});
  await page.evaluate(()=>window.SupabaseSyncV30216.setAuthMode('password'));

  await page.evaluate(async()=>window.SupabaseSyncV30216.signIn('sync-test@example.com','testpass123'));
  const first=await page.evaluate(()=>({
    runtime:{...window.SupabaseSyncV30216.runtime},
    mock:{remote:window.__supaMock.remote,pushes:window.__supaMock.pushes,devices:window.__supaMock.devices.length},
    session:window.SupabaseSyncV30216.session()
  }));
  ok(first.runtime.connected&&first.runtime.cloudReady,'Sign-in did not activate Supabase runtime');
  ok(first.mock.remote===null&&first.mock.pushes===0,
    'P0: first sign-in must NOT automatically create a cloud master: '+JSON.stringify(first.mock));
  ok(first.mock.devices>=1,'Device registration missing');
  const automatic=await page.evaluate(async()=>window.SupabaseSyncV30216.sync('auto',{silent:true}));
  ok(automatic?.requiresOwnerConfirmation===true,'Empty cloud must require an explicit owner choice');
  ok((await page.evaluate(()=>window.__supaMock.pushes))===0,'Automatic initial sync pushed data without consent');
  // Explicit owner choice through the real production API, not a mocked
  // provider write. Later dirty-sync, CAS and cloud history assertions remain.
  const created=await page.evaluate(async()=>window.SupabaseSyncV30216.sync('upload',{silent:true}));
  const initial=await page.evaluate(()=>({
    revision:window.__supaMock.remote?.revision,
    pushes:window.__supaMock.pushes,
    ownerId:window.__supaMock.remote?.user_id
  }));
  ok(created?.revision===initial.revision&&initial.revision>=1&&initial.pushes===1&&
    initial.ownerId==='00000000-0000-0000-0000-000000000216',
    'Explicit owner upload did not create a correctly scoped cloud master: '+JSON.stringify(initial));

  // Continuous saves reproduce the old sliding-debounce starvation.
  await page.evaluate(()=>{state.xp=Number(state.xp||0)+1;window.save();
    window.__dirtyStorm=setInterval(()=>window.save(),150);});
  try{
    await page.waitForFunction(expected=>window.__supaMock.remote?.revision===expected,
      initial.revision+1,{timeout:10000});
  }finally{await page.evaluate(()=>clearInterval(window.__dirtyStorm));}
  await page.waitForFunction(()=>!window.SupabaseSyncV30216.runtime.cloudBusy,null,{timeout:10000});
  const dirtyPush=await page.evaluate(()=>({revision:window.__supaMock.remote?.revision,pushes:window.__supaMock.pushes,meta:JSON.parse(localStorage.getItem('michelsLife.supabase.meta.v30216')||'{}')}));
  ok(dirtyPush.revision===initial.revision+1&&dirtyPush.pushes===initial.pushes+1,'Dirty save did not generate exactly one new revision: '+JSON.stringify(dirtyPush));
  ok(dirtyPush.meta.dirty===false,'Dirty flag was not cleared after upload');

  await page.evaluate(()=>{for(let i=0;i<10;i++)window.save();});
  await page.waitForTimeout(2900);
  ok((await page.evaluate(()=>window.__supaMock.pushes))===dirtyPush.pushes,'No-op renderer saves created another revision');
  await page.evaluate(()=>window.JournalV30189.save('2026-12-10','Synthetic journal','Direct journal mutation'));
  await page.waitForFunction(expected=>window.__supaMock.remote?.revision===expected,dirtyPush.revision+1,{timeout:10000});
  await page.waitForFunction(()=>!window.SupabaseSyncV30216.runtime.cloudBusy,null,{timeout:10000});
  const journalPush=await page.evaluate(()=>({revision:window.__supaMock.remote.revision,pushes:window.__supaMock.pushes,
    journal:JSON.parse(window.__supaMock.remote.snapshot.localStorage['michelsLife.journal.v30184']||'{}')}));
  ok(journalPush.pushes===dirtyPush.pushes+1&&journalPush.journal['2026-12-10']?.body==='Direct journal mutation','Direct Journal save did not sync exactly once');
  const beforeConflict=journalPush.pushes;
  await page.evaluate(()=>{
    window.__supaMock.remote={...window.__supaMock.remote,revision:9,updated_at:new Date(Date.now()+60000).toISOString(),source_device_id:'android_test',source_platform:'android'};
  });
  await page.evaluate(async()=>window.SupabaseSyncV30216.sync('auto',{silent:true}));
  const conflict=await page.evaluate(()=>({
    conflict:window.SupabaseSyncV30216.runtime.cloudConflict,
    pushes:window.__supaMock.pushes,
    revision:window.__supaMock.remote?.revision
  }));
  ok(conflict.conflict&&conflict.conflict.remoteRevision===9,'Newer remote revision did not create conflict: '+JSON.stringify(conflict));
  ok(conflict.pushes===beforeConflict,'Conflict path overwrote newer remote data');

  await page.evaluate(async()=>window.SupabaseSyncV30216.sync('download',{silent:true,reload:false}));
  const downloaded=await page.evaluate(()=>({
    meta:JSON.parse(localStorage.getItem('michelsLife.supabase.meta.v30216')||'{}'),
    runtime:{...window.SupabaseSyncV30216.runtime}
  }));
  ok(downloaded.meta.revision===9,'Explicit cloud download did not adopt remote revision');
  ok(downloaded.meta.dirty===false,'Download left local state dirty');
  const downloadHistory=await page.evaluate(()=>window.__supaMock.history.map(x=>({revision:x.revision,reason:x.reason,source_device_id:x.source_device_id})));
  ok(downloadHistory.some(x=>x.reason==='before_download_local'&&Number(x.revision)===journalPush.revision),'Cloud download did not preserve the pre-download local state: '+JSON.stringify(downloadHistory));

  const beforeRace=await page.evaluate(()=>window.__supaMock.pushes);
  await page.evaluate(()=>{
    const m=JSON.parse(localStorage.getItem('michelsLife.supabase.meta.v30216')||'{}');
    m.dirty=true;localStorage.setItem('michelsLife.supabase.meta.v30216',JSON.stringify(m));
    window.__supaMock.raceOnNextPatch=true;
  });
  await page.evaluate(async()=>window.SupabaseSyncV30216.sync('auto',{silent:true}));
  const race=await page.evaluate(()=>({
    conflict:window.SupabaseSyncV30216.runtime.cloudConflict,
    pushes:window.__supaMock.pushes,
    remote:window.__supaMock.remote,
    meta:JSON.parse(localStorage.getItem('michelsLife.supabase.meta.v30216')||'{}')
  }));
  ok(race.conflict?.remoteRevision===10,'Simultaneous remote write was not converted into a conflict: '+JSON.stringify(race));
  ok(race.pushes===beforeRace,'Compare-and-swap race overwrote the remote state');
  ok(race.remote?.revision===10&&race.remote?.source_device_id==='android_race','Remote race winner was not preserved: '+JSON.stringify(race.remote));
  ok(race.meta.dirty===true,'Race conflict incorrectly cleared the local dirty flag');

  await page.evaluate(async()=>window.SupabaseSyncV30216.sync('upload',{silent:true}));
  const forced=await page.evaluate(()=>({
    conflict:window.SupabaseSyncV30216.runtime.cloudConflict,
    pushes:window.__supaMock.pushes,
    remote:window.__supaMock.remote,
    history:window.__supaMock.history
  }));
  ok(!forced.conflict,'Explicit Use this PC did not clear the conflict');
  ok(forced.pushes===beforeRace+1&&forced.remote?.revision===11,'Explicit force upload did not advance the master exactly once: '+JSON.stringify(forced));
  ok(forced.history.some(x=>Number(x.revision)===10),'Force upload did not preserve the replaced remote revision in history');

  const beforeForceRace=forced.pushes;
  await page.evaluate(()=>{window.__supaMock.raceOnNextPatch=true;});
  const forcedRace=await page.evaluate(async()=>window.SupabaseSyncV30216.sync('upload',{silent:true}));
  const winner=await page.evaluate(()=>({remote:window.__supaMock.remote,pushes:window.__supaMock.pushes}));
  ok(forcedRace?.conflict===true&&winner.remote.revision===12&&winner.remote.source_device_id==='android_race'&&winner.pushes===beforeForceRace,
    'Explicit upload overwrote a revision created after its history capture');
  console.log('OK: password-default auth + optional OTP + first upload + dirty sync + remote conflict + CAS race protection + explicit force upload/download');
} finally {
  await browser.close();
}
