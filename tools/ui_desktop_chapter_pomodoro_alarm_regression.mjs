import {chromium} from 'playwright';
import {mkdir,writeFile} from 'node:fs/promises';

const url=process.env.MLV_UI_URL||'http://127.0.0.1:4173';
const assert=(condition,reason)=>{if(!condition)throw new Error(reason);};
const browser=await chromium.launch({headless:true});
try{
 const page=await browser.newPage({viewport:{width:1536,height:880},deviceScaleFactor:1});
 const errors=[];
 page.on('pageerror',error=>errors.push(String(error)));
 await page.addInitScript(()=>{
   localStorage.setItem('michelsLife.onboarding.v30200','done');
   localStorage.setItem('michelsLife.language.v1','es');
   localStorage.setItem('michelsLife.language.userOverrideBase.v1','es');
   localStorage.setItem('michelsLife.language.installDefault.v1','es');
   window.__MICHELSLIFE_INSTALL_LANGUAGE__='es';
 });
 await page.goto(url,{waitUntil:'domcontentloaded',timeout:60000});
 await page.waitForFunction(()=>!!window.FocusStoryV30162?.focusState&&
   !!window.MichelsLifeFocusImmersive?.open&&
   !!window.MichelsLifeAlarms?.open&&
   !!document.getElementById('mlv184ChapterRecovery'),null,{timeout:60000});
 const chapter=await page.evaluate(()=>{
   const hero=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero');
   const recovery=hero?.querySelector('#mlv184ChapterRecovery');
   const shade=hero?.querySelector('#mlv184ChapterShade');
   const a=hero?.getBoundingClientRect(),b=recovery?.getBoundingClientRect();
   return {hero:!!hero,recovery:!!recovery,size:[a?.width,a?.height],
     recoveredSize:[b?.width,b?.height],
     background:recovery?getComputedStyle(recovery).backgroundImage:'',
     position:recovery?getComputedStyle(recovery).position:'',
     shade:shade?.style.background||''};
 });
 assert(chapter.hero&&chapter.recovery&&chapter.size[0]>300&&chapter.recoveredSize[0]>300&&
   chapter.position==='absolute'&&chapter.background!=='none'&&chapter.background.length>30,
   'Chapter art recovery absent / black: '+JSON.stringify(chapter));

 // An active chapter's aura is decorative, never a 210px layout row.
 await page.evaluate(()=>{
   const api=window.FocusStoryV30162;
   if(!api.activeChapter?.()){
     const result=api.createChapter('Granada visual chapter','Fixed visual fixture',new Date().toISOString().slice(0,10));
     if(!result?.ok)throw Error('Chapter fixture rejected: '+JSON.stringify(result));
   }
   if(!api.activeChapter?.())throw Error('Active chapter fixture not persisted');
   window.renderAll?.();
   window.ChapterHomeNavV30163?.renderChapterCard?.();
 });
 await page.waitForFunction(()=>!!document.querySelector('#v176StatusPanel .v30165-hero-aura'),null,{timeout:15000});
 const layout=await page.evaluate(()=>{
   const hero=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero');
   const aura=hero?.querySelector('.v30165-hero-aura');
   const content=hero?.querySelector('.v30165-hero-content');
   return {active:!!content,auraPosition:aura?getComputedStyle(aura).position:null};
 });
 assert(layout.active&&layout.auraPosition==='absolute','Chapter decoration occupies the layout: '+JSON.stringify(layout));

 // Check actual decoded original chapter art, not merely presence of a CSS gradient.
 await page.evaluate(()=>{
   const visual=window.VisualSystemV30189;
   if(!visual.setChapter('celestial_citadel'))throw Error('Chapter scene selection failed');
   visual.applyChapter(true);
 });
 await page.waitForFunction(()=>{
   const h=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero'),a=h?.querySelector('#mlv184ChapterArt');
   return a?.complete&&a.naturalWidth>0&&h.dataset.mlv189Art==='loaded'&&getComputedStyle(a).visibility==='visible';
 },null,{timeout:25000});
 const stable=await page.evaluate(()=>{
   const hero=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero');
   const art=hero.querySelector('#mlv184ChapterArt'),src=art.currentSrc;
   // Force canonical text refresh without relying on a later MutationObserver.
   hero.dataset.v30165HeroSig='regression-force-content-update';
   window.ChapterHomeNavV30163.renderChapterCard();
   const current=hero.querySelector('#mlv184ChapterArt');
   return {same:current===art,loaded:current?.naturalWidth||0,source:current?.currentSrc===src,
     shade:hero.querySelector('#mlv184ChapterShade')?.style.background||''};
 });
 assert(stable.same&&stable.loaded>0&&stable.source&&stable.shade,
   'Chapter text refresh destroyed the decoded artwork: '+JSON.stringify(stable));
 // Render evidence must represent the actual revealed UI, not the
 // document underneath the application's opaque startup pseudo-elements.
 const heroLocator=page.locator('#v176StatusPanel>.v30165-rpg-chapter-hero');
 await mkdir('artifacts/ui-smoke',{recursive:true});
 const proofDir='artifacts/ui-smoke/chapter-phases';
 await mkdir(proofDir,{recursive:true});
 const revealed=()=>!document.documentElement.classList.contains('v3084-start-cover')&&
   !document.documentElement.classList.contains('v3083-clean-boot')&&
   document.querySelector('#tab-dashboard.active')!==null&&
   getComputedStyle(document.body).visibility==='visible'&&Number(getComputedStyle(document.body).opacity)>0;
 const initial=await page.evaluate(()=>({phase:window.CinematicChapterV30169.phase(),
   cover:document.documentElement.classList.contains('v3084-start-cover'),
   scene:document.getElementById('mlv184ChapterArt')?.currentSrc||''}));
 console.log('CHAPTER_RENDER_INITIAL '+JSON.stringify(initial));
 await page.waitForFunction(revealed,null,{timeout:25000});
 // Negative: the app's own startup cover can leave the art's layout and
 // decode state untouched. Its presence must invalidate render readiness.
 const coverRejected=await page.evaluate(()=>{
   const root=document.documentElement;
   if(root.classList.contains('v3084-start-cover'))return false;
   root.classList.add('v3084-start-cover');
   try{return root.classList.contains('v3084-start-cover')&&
      document.getElementById('mlv184ChapterArt')?.naturalWidth>0&&
      getComputedStyle(root,'::before').position==='fixed';}
   finally{root.classList.remove('v3084-start-cover');}
 });
 assert(coverRejected,'Startup cover negative fixture did not preserve decoded art under the actual overlay');
 // Keep the production scene's colors/shade intact. Only freeze animation
 // for comparing the same pixels, then restore the test-owned styles.
 const freeze=await page.addStyleTag({content:'#mlv184ChapterArt,#mlv184FogA,#mlv184FogB,#mlv184Beam{animation:none!important;transition:none!important}'});
 const previousPhase=await page.evaluate(()=>state.settings.manualStage);
 const results=[];
 const phases=['dawn','morning','noon','afternoon','night','late'];
 try{
   for(const phase of phases){
     await page.evaluate(phase=>{
       state.settings.manualStage=phase;
       applyStage();
       window.VisualSystemV30189.applyBackground(true);
       window.VisualSystemV30189.applyChapter(true);
     },phase);
     const expected='/sky/chapter_scene_packs/celestial_citadel/'+phase+'.jpg';
     // Exact phase image, not a stale decoded earlier phase or the preview.
     let ready=true;
     try{await page.waitForFunction(expected=>{
       const h=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero'),a=h?.querySelector('#mlv184ChapterArt');
       return a?.complete&&a.naturalWidth>0&&new URL(a.currentSrc).pathname.endsWith(expected)&&
         h.dataset.mlv189Art==='loaded'&&getComputedStyle(a).visibility==='visible'&&
         !document.documentElement.classList.contains('v3084-start-cover');
     },expected,{timeout:15000});}catch(_){ready=false;}
     const metrics=await page.evaluate(()=>{
       const h=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero'),a=h.querySelector('#mlv184ChapterArt'),s=h.querySelector('#mlv184ChapterShade'),r=h.querySelector('#mlv184ChapterRecovery'),cs=getComputedStyle(a);
       return {phase:window.CinematicChapterV30169.phase(),scene:a.currentSrc,
         natural:[a.naturalWidth,a.naturalHeight],state:h.dataset.mlv189Art,
         art:{visibility:cs.visibility,opacity:cs.opacity,zIndex:cs.zIndex,rect:a.getBoundingClientRect().toJSON()},
         shade:{background:getComputedStyle(s).background,zIndex:getComputedStyle(s).zIndex},
         recovery:{background:getComputedStyle(r).backgroundImage,zIndex:getComputedStyle(r).zIndex},
         cover:document.documentElement.classList.contains('v3084-start-cover'),
         ancestors:[h,h.parentElement,document.body].map(e=>({opacity:getComputedStyle(e).opacity,visibility:getComputedStyle(e).visibility})),
         rect:h.getBoundingClientRect().toJSON()};
     });
     await heroLocator.scrollIntoViewIfNeeded();
     await page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve))));
     const before=await heroLocator.screenshot({path:proofDir+'/'+phase+'-art.png'});
     // Assert that the actual image layer changes state, not just that a
     // lower-specificity CSS rule was injected. Restore its exact inline style.
     const prior=await page.evaluate(()=>{
       const a=document.getElementById('mlv184ChapterArt'),props=['opacity','visibility'];
       const saved=props.map(p=>[p,a.style.getPropertyValue(p),a.style.getPropertyPriority(p)]);
       a.style.setProperty('opacity','0','important');a.style.setProperty('visibility','hidden','important');return saved;
     });
     let after,hidden;
     try{
       hidden=await page.evaluate(()=>{const cs=getComputedStyle(document.getElementById('mlv184ChapterArt'));return cs.opacity==='0'&&cs.visibility==='hidden';});
       after=await heroLocator.screenshot({path:proofDir+'/'+phase+'-no-art.png'});
     }finally{
       await page.evaluate(prior=>{const a=document.getElementById('mlv184ChapterArt');for(const [p,v,priority] of prior){if(v)a.style.setProperty(p,v,priority);else a.style.removeProperty(p);}},prior);
     }
     const difference=await page.evaluate(async([a,b])=>{
       async function pixels(base64){const image=new Image();image.src='data:image/png;base64,'+base64;await image.decode();const canvas=document.createElement('canvas');canvas.width=image.width;canvas.height=image.height;const ctx=canvas.getContext('2d');ctx.drawImage(image,0,0);return {data:ctx.getImageData(0,0,image.width,image.height).data,w:image.width,h:image.height}}
       const x=await pixels(a),y=await pixels(b);if(x.w!==y.w||x.h!==y.h)return 0;
       let changed=0,total=0;
       for(let row=12;row<x.h-12;row+=3)for(let col=12;col<x.w-12;col+=3){
         if(col>x.w*.18&&col<x.w*.82)continue;
         const i=4*(row*x.w+col),d=(Math.abs(x.data[i]-y.data[i])+Math.abs(x.data[i+1]-y.data[i+1])+Math.abs(x.data[i+2]-y.data[i+2]))/3;
         if(d>=8)changed++;total++;
       }
       return changed/Math.max(1,total);
     },[before.toString('base64'),after.toString('base64')]);
     const row={phase,ready,hidden,difference,metrics};
     results.push(row);
     console.log('CHAPTER_RENDER_PHASE '+JSON.stringify(row));
     await writeFile(proofDir+'/metrics.json',JSON.stringify({initial,results},null,2));
   }
 }finally{
   await page.evaluate(previousPhase=>{
     state.settings.manualStage=previousPhase;applyStage();
     window.VisualSystemV30189.applyBackground(true);window.VisualSystemV30189.applyChapter(true);
   },previousPhase);
   await freeze.evaluate(el=>el.remove());
 }
 // Same threshold as before, now applied to every actual time of day.
 const failed=results.filter(r=>!r.ready||!r.hidden||r.metrics.cover||r.metrics.phase!==r.phase||r.difference<=.10);
 assert(!failed.length,'Decoded chapter art is visually obscured or wrong phase: '+JSON.stringify(failed));
 await heroLocator.screenshot({path:'artifacts/ui-smoke/chapter-visible-granada.png'});

 // Fail real requests for a saved canonical pack (not a deliberately invalid
 // src assigned by the test). A transient fault must not leave this phase
 // permanently black after transport is restored, without changing settings.
 const originalSelection=await page.evaluate(()=>({
   pack:window.VisualSystemV30189.chapter(),phase:state.settings.manualStage
 }));
 const chapterRoute='**/sky/chapter_scene_packs/dark_kingdom/*.jpg*';
 const failImages=route=>route.abort('failed');
 await page.route(chapterRoute,failImages);
 try{
   await page.evaluate(()=>{
     state.settings.manualStage='night';applyStage();
     if(!window.VisualSystemV30189.setChapter('dark_kingdom'))throw Error('Night pack selection failed');
   });
   await page.waitForFunction(()=>{
     const h=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero');
     return h?.dataset.mlv189Art==='recovery';
   },null,{timeout:12000});
   assert(await page.evaluate(()=>{
     const hero=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero');
     const fallback=hero?.querySelector('#mlv184ChapterRecovery');
     return hero?.dataset.mlv189Art==='recovery'&&
       getComputedStyle(fallback).backgroundImage!=='none'&&
       getComputedStyle(fallback).position==='absolute';
   }), 'Broken chapter image should retain immersive fallback.');
   await page.screenshot({path:'artifacts/ui-smoke/chapter-recovery-granada.png'});
 }finally{await page.unroute(chapterRoute,failImages);}
 // No setChapter(), phase change, reload or forced source assignment here.
 // The original implementation leaves mlv189Scene unchanged and never
 // requests the actual image again, even on normal Dashboard maintenance.
 await page.waitForFunction(()=>{
   const h=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero');
   const a=h?.querySelector('#mlv184ChapterArt');
   return window.VisualSystemV30189.chapter()==='dark_kingdom'&&
     window.CinematicChapterV30169.phase()==='night'&&
     a?.complete&&a.naturalWidth>0&&a.currentSrc===a.dataset.mlv189Scene&&
     new URL(a.currentSrc).pathname.endsWith('/sky/chapter_scene_packs/dark_kingdom/night.jpg')&&
     h.dataset.mlv189Art==='loaded'&&getComputedStyle(a).visibility==='visible';
 },null,{timeout:25000});
 await heroLocator.screenshot({path:'artifacts/ui-smoke/chapter-night-recovered.png'});
 // Exercise the original packaged art of every catalog entry and every
 // stage. A decoded but black JPEG or generic preview is not a pass.
 const catalog=await page.evaluate(()=>({packs:Object.keys(window.VisualSystemV30189.CHAPTERS),phases:[...window.ChapterScenesV30170.TIMES]}));
 assert(catalog.packs.length>0&&catalog.phases.length===6,'Chapter catalog/phase inventory incomplete');
 const brokenChapterArt=[];
 const repairedPacks=new Set(['mesoamerican_empire','brutalist_megastructures','celestial_citadel','frostveil_bastion','sunken_sanctuary','verdant_monoliths']);
 const repairedDir='artifacts/ui-smoke/chapter-phases/reconstructed';
 await mkdir(repairedDir,{recursive:true});
 for(const pack of catalog.packs){
   await page.evaluate(pack=>{if(!window.VisualSystemV30189.setChapter(pack))throw Error('Pack selection failed');},pack);
   for(const phase of catalog.phases){
     await page.evaluate(phase=>{state.settings.manualStage=phase;applyStage();window.VisualSystemV30189.applyChapter(true);},phase);
     await page.waitForFunction(({pack,phase})=>{
       const h=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero'),a=h?.querySelector('#mlv184ChapterArt');
       return a?.complete&&a.naturalWidth>0&&a.currentSrc===a.dataset.mlv189Scene&&
         new URL(a.currentSrc).pathname.endsWith('/sky/chapter_scene_packs/'+pack+'/'+phase+'.jpg')&&
         h.dataset.mlv189Art==='loaded'&&getComputedStyle(a).visibility==='visible';
     },{pack,phase},{timeout:25000});
     const image=await page.evaluate(()=>{
       const a=document.getElementById('mlv184ChapterArt'),c=document.createElement('canvas');c.width=64;c.height=36;
       const ctx=c.getContext('2d',{willReadFrequently:true});ctx.drawImage(a,0,0,64,36);
       const d=ctx.getImageData(0,0,64,36).data;let min=255,max=0;
       for(let i=0;i<d.length;i+=4){const l=.2126*d[i]+.7152*d[i+1]+.0722*d[i+2];min=Math.min(min,l);max=Math.max(max,l)}
       return {width:a.naturalWidth,height:a.naturalHeight,range:max-min,max};
     });
     if(!(image.width>=64&&image.height>=36&&image.max>18&&image.range>8)) brokenChapterArt.push({pack,phase,...image});
     if(repairedPacks.has(pack)&&['night','late'].includes(phase)){
       await heroLocator.screenshot({path:repairedDir+'/'+pack+'-'+phase+'.png'});
     }
   }
 }
 console.log('CHAPTER_ALL_PHASES '+JSON.stringify({...catalog,broken:brokenChapterArt}));
 assert(!brokenChapterArt.length,'Blank/damaged Chapter assets: '+JSON.stringify(brokenChapterArt));
 await page.evaluate(({pack,phase})=>{
   state.settings.manualStage=phase;applyStage();
   window.VisualSystemV30189.setChapter(pack);
 },originalSelection);

 // Simulate a REAL pointer click, not a direct API call: the old 3.x capture
 // handlers previously swallowed this action leaving a dead-looking button.
 await page.locator('#mlv-desktop-focus-launcher').click({timeout:12000});
 await page.waitForFunction(()=>!document.getElementById('mlv-desktop-focus-immersive')?.hidden);
 const focusLayout=await page.evaluate(()=>{
   const motivation=document.querySelector('#mlv-desktop-focus-motivation');
   const clock=document.getElementById('mlv-desktop-focus-clock')?.getBoundingClientRect();
   const start=document.querySelector('#mlv-desktop-focus-immersive [data-focus-action="toggle"]')?.getBoundingClientRect();
   return {visible:!!motivation&&motivation.querySelectorAll('.mlv-motivation-line:not([hidden])').length===2&&!motivation.closest('details:not([open])'),clock:clock?.toJSON(),start:start?.toJSON(),height:innerHeight,
     inertSidebar:!!document.querySelector('#v30171Sidebar #v30162FocusDock:not([hidden])')};
 });
 assert(focusLayout.visible&&focusLayout.clock?.height>40&&focusLayout.start?.height>35&&
   focusLayout.start.y+focusLayout.start.height<=focusLayout.height+2&&!focusLayout.inertSidebar,
   'Pomodoro clock or buttons obscured by motivational quotes/legacy sidebar: '+JSON.stringify(focusLayout));
 await page.locator('#mlv-desktop-focus-immersive [data-focus-action="toggle"]').click();
 await page.waitForFunction(()=>window.FocusStoryV30162.focusState().status==='running');
 assert(await page.locator('#mlv-desktop-focus-clock').innerText()!=='25:00'||
   (await page.evaluate(()=>window.FocusStoryV30162.focusState().status))==='running',
   'Clicking Pomodoro must start the real shared timer.');
 await page.locator('#mlv-desktop-focus-immersive [data-focus-action="minimize"]').first().click();
 await page.waitForFunction(()=>document.getElementById('mlv-desktop-focus-immersive').hidden);
 const minimized=await page.evaluate(()=>({
   stillRunning:window.FocusStoryV30162.focusState().status==='running',
   miniVisible:!document.querySelector('#mlv-desktop-mini-focus').hidden
 }));
 assert(minimized.stillRunning&&minimized.miniVisible,
   'Minimized Pomodoro lost session: '+JSON.stringify(minimized));

 // Open the ALARM UI with a real pointer click and save a recurring alarm.
 await page.locator('#mlv-alarm-launcher').click({timeout:12000});
 await page.waitForFunction(()=>!document.getElementById('mlv-alarm-screen')?.hidden);
 await page.locator('#mlv-alarm-sound').selectOption('soft');
 const beforeQuick=Date.now();
 await page.locator('[data-quick-minutes="5"]').click();
 const quick=await page.evaluate(()=>{
   const api=window.MichelsLifeAlarms;
   const quick=api.quickRecords()[0];
   return {...quick,persisted:api.records().some(x=>x.id===quick?.id)||JSON.parse(localStorage.getItem('michelsLife.alarms.v1')||'[]').some(x=>x.id===quick?.id)};
 });
 assert(quick?.repeat==='once'&&quick?.sound==='soft'&&
   quick.dueAt-beforeQuick>=5*60000&&quick.dueAt-beforeQuick<5*60000+5000,
   'Quick Alarm did not schedule accurate five minute reminder and selected tone: '+JSON.stringify(quick));
 assert(!quick.persisted,'Quick alarm leaked into durable schedule');
 await page.locator('[data-quick-minutes="10"]').click();
 const secondQuick=await page.evaluate(()=>window.MichelsLifeAlarms.quickRecords()[1]);
 await page.locator('#mlv-alarm-quick-pending').selectOption(secondQuick.id);
 await page.locator('#mlv-alarm-quick-cancel').click();
 assert(await page.evaluate(id=>!window.MichelsLifeAlarms.quickRecords().some(x=>x.id===id),secondQuick.id),'Selected quick alarm was not cancelled');
 assert(await page.evaluate(id=>window.MichelsLifeAlarms.quickRecords().some(x=>x.id===id),quick.id),'Cancellation removed a different quick alarm');
 const quickEvent=await page.evaluate(deadline=>{
   const original=Date.now;try{Date.now=()=>deadline;return window.MichelsLifeAlarms.takeWindowsNotification();}finally{Date.now=original;}
 },quick.dueAt+20*60000);
 assert(quickEvent?.id===quick.id&&await page.locator('#mlv-alarm-ring').isVisible(),'Quick alarm lost after more than 15 minutes of suspension');
 await page.locator('[data-ring-snooze]').click();
 const snoozeQuick=await page.evaluate(()=>{const api=window.MichelsLifeAlarms;return {temp:api.quickRecords(),saved:api.records()};});
 assert(snoozeQuick.temp.length===1&&snoozeQuick.temp[0].id.startsWith('s')&&!snoozeQuick.saved.some(x=>x.id===snoozeQuick.temp[0].id),'Quick snooze leaked into saved schedule');
 assert(await page.evaluate(id=>window.MichelsLifeAlarms.ringAlarm(id,{notify:false}),snoozeQuick.temp[0].id),'Temporary snooze did not ring');
 await page.locator('[data-ring-dismiss]').click();
 assert(await page.evaluate(()=>window.MichelsLifeAlarms.quickRecords().length===0),'Dismissed quick alarm was retained');
 await page.evaluate(()=>window.MichelsLifeAlarms.open());
 // Real, original 1-second PCM WAV so playback/cleanup is exercised,
 // rather than accepting an invalid RIFF header with no audio frames.
 const rate=8000,frames=8000,wav=Buffer.alloc(44+frames*2);
 wav.write('RIFF',0);wav.writeUInt32LE(wav.length-8,4);
 wav.write('WAVE',8);wav.write('fmt ',12);wav.writeUInt32LE(16,16);
 wav.writeUInt16LE(1,20);wav.writeUInt16LE(1,22);
 wav.writeUInt32LE(rate,24);wav.writeUInt32LE(rate*2,28);
 wav.writeUInt16LE(2,32);wav.writeUInt16LE(16,34);
 wav.write('data',36);wav.writeUInt32LE(frames*2,40);
 for(let i=0;i<frames;i++)wav.writeInt16LE(Math.round(Math.sin(2*Math.PI*440*i/rate)*5000),44+i*2);
 await page.locator('[data-alarm-page=audio]').click();
 await page.locator('#mlv-alarm-custom-file').setInputFiles({name:'granada-sound.wav',mimeType:'audio/wav',buffer:wav});
 await page.waitForFunction(()=>document.querySelector('#mlv-alarm-sound')?.value==='custom');
 assert(await page.locator('#mlv-alarm-custom-name').innerText()==='granada-sound.wav',
   'Custom audio import not visible in UI');
 await page.evaluate(()=>{
   const oldCreate=URL.createObjectURL.bind(URL),oldRevoke=URL.revokeObjectURL.bind(URL);
   window.__granadaAlarmUrls={created:[],revoked:[]};
   URL.createObjectURL=blob=>{
     const url=oldCreate(blob);window.__granadaAlarmUrls.created.push(url);return url;
   };
   URL.revokeObjectURL=url=>{
     window.__granadaAlarmUrls.revoked.push(url);oldRevoke(url);
   };
 });
 await page.locator('#mlv-alarm-preview').click();
 await page.waitForFunction(()=>window.__granadaAlarmUrls.created.length>0,null,{timeout:7000});
 await page.locator('#mlv-alarm-sound').selectOption('soft');
 await page.locator('#mlv-alarm-preview').click();
 assert(await page.evaluate(()=>{
   const {created,revoked}=window.__granadaAlarmUrls;
   return created.every(url=>revoked.includes(url));
 }), 'Replacing custom preview leaked its object URL');
 await page.locator('#mlv-alarm-sound').selectOption('custom');
 await page.locator('.mlv-alarm-desktop-tabs [data-alarm-page=schedule]').click();
 await page.locator('#mlv-alarm-name').fill('Granada: prueba de alarma');
 await page.locator('#mlv-alarm-repeat').selectOption('daily');
 await page.locator('#mlv-alarm-time').fill('22:15');
 await page.locator('#mlv-alarm-save').click();
 const saved=await page.evaluate(()=>{
   const r=window.MichelsLifeAlarms.records();
   return {count:r.length,alarm:r.find(x=>x.label==='Granada: prueba de alarma')};
 });
 assert(saved.alarm?.repeat==='daily'&&saved.alarm.sound==='custom'&&saved.alarm.enabled,
  'Alarm button did not save a daily recurring alarm: '+JSON.stringify(saved));
 // Presets serialize to the existing canonical weekly recurrence, not a new format.
 for(const [mode,days] of [['weekdays',[1,2,3,4,5]],['weekends',[0,6]]]){
   await page.locator('#mlv-alarm-name').fill('Preset '+mode);
   await page.locator('#mlv-alarm-time').fill('21:30');
   await page.locator('#mlv-alarm-repeat').selectOption(mode);
   await page.locator('#mlv-alarm-save').click();
   const row=await page.evaluate(mode=>window.MichelsLifeAlarms.records().find(x=>x.label==='Preset '+mode),mode);
   assert(row?.repeat==='weekly'&&JSON.stringify(row.days)===JSON.stringify(days),'Wrong saved weekday preset: '+mode);
   await page.locator('[data-alarm-page=list]').click();
   await page.locator('#mlv-alarm-list [data-alarm-id="'+row.id+'"] .edit').click();
   assert(await page.locator('#mlv-alarm-repeat').inputValue()===mode,'Preset not restored when editing');
   await page.locator('#mlv-alarm-cancel-edit').click();
 }
 await page.screenshot({path:'artifacts/ui-smoke/alarms-saved-granada.png'});
 await page.locator('#mlv-alarm-close').click();
 await page.locator('#mlv-alarm-launcher').click();
 await page.locator('[data-alarm-page=list]').click();
 assert(await page.locator('#mlv-alarm-list').innerText().then(x=>x.includes('Granada: prueba de alarma')),
  'Alarm disappeared after closing and reopening.');

 const fired=await page.evaluate(()=>{
   const a=window.MichelsLifeAlarms.records().find(x=>x.label==='Granada: prueba de alarma');
   const ok=window.MichelsLifeAlarms.ringAlarm(a.id);
   const first=window.MichelsLifeAlarms.takeWindowsNotification();
   const second=window.MichelsLifeAlarms.takeWindowsNotification();
   return {ok,first,second,ringHidden:document.getElementById('mlv-alarm-ring').hidden};
 });
 assert(fired.ok&&fired.ringHidden===false&&fired.first?.label==='Granada: prueba de alarma'&&!fired.second,
  'Alarm failed full-screen delivery or exactly-once native notification: '+JSON.stringify(fired));
 await page.locator('[data-ring-dismiss]').click();
 assert(await page.evaluate(()=>document.getElementById('mlv-alarm-ring').hidden),
  'Dismiss failed to close ringing alarm.');

 // Actual geometry, not just presence or a Playwright auto-scroll click.
 // Test weekly schedule, custom audio, paginated list and ringing controls
 // under the compact viewport and enlarged Windows-equivalent CSS sizes.
 const originalViewport=page.viewportSize();
 for(const size of [{width:1484,height:911},{width:1184,height:761},{width:1024,height:640},{width:800,height:520},{width:720,height:460}]){
   await page.setViewportSize(size);
   await page.evaluate(()=>window.MichelsLifeAlarms.open());
   await page.locator('.mlv-alarm-desktop-tabs [data-alarm-page=schedule]').click();
   const visible=async(selectors,root)=>page.evaluate(({selectors,root})=>{
     const host=document.querySelector(root),box=host.getBoundingClientRect();
     const panel=host.querySelector('.mlv-alarm-panel,.scene');
     return {scroll:Math.max(host.scrollHeight-host.clientHeight,host.scrollWidth-host.clientWidth,panel.scrollHeight-panel.clientHeight),all:selectors.every(sel=>{
       const el=document.querySelector(sel),r=el?.getBoundingClientRect();
       return !!r&&r.width>0&&r.height>0&&r.top>=box.top-1&&r.left>=box.left-1&&r.right<=box.right+1&&r.bottom<=box.bottom+1&&
         r.top>=0&&r.bottom<=innerHeight&&getComputedStyle(el).visibility!=='hidden'&&el.getClientRects().length>0&&
         el.contains(document.elementFromPoint(r.left+r.width/2,r.top+r.height/2));
     })};
   },{selectors,root});
   const common=['#mlv-alarm-close','#mlv-alarm-name','#mlv-alarm-time','#mlv-alarm-repeat','#mlv-alarm-sound','#mlv-alarm-preview','#mlv-alarm-save','[data-quick-minutes="120"]'];
   const weekdays=Array.from({length:7},(_,i)=>'#mlv-alarm-days-wrap .mlv-alarm-days label:nth-child('+(i+1)+') input');
   for(const mode of ['once','daily','weekdays','weekends','weekly']){
     await page.locator('#mlv-alarm-repeat').selectOption(mode);
     assert(await page.locator('#mlv-alarm-date-wrap').isVisible()===(mode==='once'),'Incorrect date visibility: '+mode);
     assert(await page.locator('#mlv-alarm-days-wrap').isVisible()===(mode==='weekly'),'Incorrect weekday visibility: '+mode);
     const schedule=await visible([...common,...(mode==='once'?['#mlv-alarm-date']:mode==='weekly'?weekdays:[])],'#mlv-alarm-screen');
     assert(schedule.all&&schedule.scroll<=1,'Schedule requires scrolling at '+JSON.stringify({size,mode,schedule}));
   }
   await page.locator('#mlv-alarm-close').click();
   await page.evaluate(()=>window.MichelsLifeAlarms.open());
   assert(await page.locator('#mlv-alarm-repeat').inputValue()==='weekly','Reopening must retain the weekly draft');
   assert(await page.locator('#mlv-alarm-date-wrap').isHidden(),'Reopened weekly draft must not expose once-only date');
   const reopened=await visible([...common,...weekdays],'#mlv-alarm-screen');
   assert(reopened.all&&reopened.scroll<=1,'Reopened weekly schedule requires scrolling '+JSON.stringify({size,reopened}));
   await page.locator('[data-alarm-page=audio]').click();
   const audio=await visible(['#mlv-alarm-custom-file','#mlv-alarm-preview','#mlv-alarm-audio-return'],'#mlv-alarm-screen');
   assert(audio.all&&audio.scroll<=1,'Audio controls require scrolling '+JSON.stringify({size,audio}));
   await page.locator('[data-alarm-page=list]').click();
   const list=await visible(['#mlv-alarm-close','#mlv-alarm-list .edit','#mlv-alarm-list .remove'],'#mlv-alarm-screen');
   assert(list.all&&list.scroll<=1,'Saved alarms require scrolling '+JSON.stringify({size,list}));
   await page.evaluate(()=>window.MichelsLifeAlarms.ringAlarm(window.MichelsLifeAlarms.records().find(a=>a.label==='Granada: prueba de alarma').id,{notify:false}));
   const ring=await visible(['#mlv-alarm-ring-clock','#mlv-alarm-ring-label','[data-ring-dismiss]','[data-ring-snooze]'],'#mlv-alarm-ring');
   assert(ring.all&&ring.scroll<=1,'Active alarm stop/snooze outside viewport '+JSON.stringify({size,ring}));
   await page.locator('[data-ring-dismiss]').click();
 }
 // Populate only disposable test storage; verify every record can be
 // reached via paging and editing a record from a later page preserves ID.
 await page.setViewportSize({width:800,height:520});
 const originalAlarmStorage=await page.evaluate(()=>{
   const key='michelsLife.alarms.v1',raw=localStorage.getItem(key);
   const items=Array.from({length:13},(_,i)=>({id:'paging_fixture_'+i,label:'Page fixture '+i,time:'12:'+String(i).padStart(2,'0'),repeat:'daily',date:'',days:[],sound:'soft',enabled:false}));
   localStorage.setItem(key,JSON.stringify(items));window.MichelsLifeAlarms.read();window.MichelsLifeAlarms.open();return raw;
 });
 await page.locator('[data-alarm-page=list]').click();
 const seen=new Set();
 for(let i=0;i<13;i++){
   const ids=await page.locator('#mlv-alarm-list [data-alarm-id]').evaluateAll(rows=>rows.map(x=>x.dataset.alarmId));
   for(const id of ids){assert(!seen.has(id),'Duplicate paginated alarm '+id);seen.add(id);}
   const next=page.locator('[data-alarm-page-delta="1"]');
   if(await next.isDisabled())break;
   await next.click();
 }
 assert(seen.size===13,'Not all saved alarms are accessible without scrolling');
 await page.locator('#mlv-alarm-list .edit').last().click();
 assert(await page.locator('#mlv-alarm-name').inputValue()==='Page fixture 12','Editing a later page did not preserve correct record');
 await page.locator('[data-alarm-page=audio]').click();
 await page.locator('#mlv-alarm-audio-return').click();
 assert(await page.locator('#mlv-alarm-name').inputValue()==='Page fixture 12','Audio navigation lost alarm draft');
 await page.locator('#mlv-alarm-cancel-edit').click();
 await page.evaluate(raw=>{const key='michelsLife.alarms.v1';if(raw===null)localStorage.removeItem(key);else localStorage.setItem(key,raw);window.MichelsLifeAlarms.read();window.MichelsLifeAlarms.close();},originalAlarmStorage);
 await page.setViewportSize(originalViewport);
 // Regression: old tick() used break after the first alarm, then advanced
 // lastTick, irretrievably losing the second alarm due in the same second.
 const paired=await page.evaluate(()=>{
   const dueAt=Date.now()+1700,dateTime=new Date(dueAt);
   const date=dateTime.getFullYear()+'-'+String(dateTime.getMonth()+1).padStart(2,'0')+'-'+
     String(dateTime.getDate()).padStart(2,'0');
   const time=String(dateTime.getHours()).padStart(2,'0')+':'+
     String(dateTime.getMinutes()).padStart(2,'0');
   const pair=['Parallel A','Parallel B'].map((label,i)=>({
     id:'granada-parallel-'+i,label,time,date,dueAt,
     repeat:'once',days:[],sound:'soft',enabled:true
   }));
   localStorage.setItem('michelsLife.alarms.v1',JSON.stringify(pair));
   window.MichelsLifeAlarms.read();
   return {dueAt,ids:pair.map(x=>x.id)};
 });
 await page.waitForTimeout(2650);
 const dispatched=await page.evaluate(()=>{
   const first=window.MichelsLifeAlarms.takeWindowsNotification();
   const second=window.MichelsLifeAlarms.takeWindowsNotification();
   const third=window.MichelsLifeAlarms.takeWindowsNotification();
   return {first:first?.label,second:second?.label,third:third?.label,
     active:document.querySelector('#mlv-alarm-ring-label')?.textContent,
     visible:!document.getElementById('mlv-alarm-ring').hidden};
 });
 assert(dispatched.visible&&dispatched.active==='Parallel A'&&
   dispatched.first==='Parallel A'&&dispatched.second==='Parallel B'&&!dispatched.third,
   'Simultaneous reminders must both reach Windows notifications, even while first rings: '+
   JSON.stringify({paired,dispatched}));
 await page.locator('[data-ring-dismiss]').click();
 assert(await page.evaluate(()=>!document.getElementById('mlv-alarm-ring').hidden&&
   document.querySelector('#mlv-alarm-ring-label')?.textContent==='Parallel B'),
   'Dismiss of first simultaneous alarm did not open the second ring');
 const snoozeStart=Date.now();
 await page.locator('[data-ring-snooze]').click();
 const snoozed=await page.evaluate(()=>{
   const r=window.MichelsLifeAlarms.records();
   const item=r.find(x=>x.id.startsWith('s'));
   return {item,ringHidden:document.getElementById('mlv-alarm-ring').hidden,
     third:window.MichelsLifeAlarms.takeWindowsNotification()};
 });
 assert(snoozed.ringHidden&&snoozed.item?.label==='Parallel B'&&
   snoozed.item.dueAt-snoozeStart>=300000&&snoozed.item.dueAt-snoozeStart<305000&&
   !snoozed.third,
   'Snooze must retain the exact five-minute dueAt without rounding or duplicate alerts: '+
   JSON.stringify(snoozed));
 assert(await page.evaluate(()=>{
   const {created,revoked}=window.__granadaAlarmUrls;
   return created.every(url=>revoked.includes(url));
 }), 'Custom alarm playback or preview retained an unreleased object URL');

 await page.evaluate(()=>window.FocusStoryV30162.resetFocus?.());
 assert(!errors.some(e=>/Uncaught|SyntaxError|TypeError/i.test(e)),
  'Browser runtime exception: '+errors.join('; '));
 console.log('PASS: Chapter/Focus, 5min Quick Alarm, valid WAV preview cleanup, recurring alarm, two simultaneous Windows notifications/rings and exact 5min snooze');
}finally{await browser.close();}
