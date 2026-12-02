import { chromium } from 'playwright';
import { mkdir } from 'node:fs/promises';
import { dirname } from 'node:path';

const url=process.env.MLV_ANDROID_UI_URL||'http://127.0.0.1:4174';
const screenshot=process.env.MLV_ANDROID_UI_SCREENSHOT||'artifacts/ui-smoke/android-mobile.png';
function ok(value,message){if(!value)throw new Error(message)}
const sleep=ms=>new Promise(resolve=>setTimeout(resolve,ms));

const browser=await chromium.launch({headless:true});
try{
  const context=await browser.newContext({
    viewport:{width:412,height:915},
    screen:{width:412,height:915},
    deviceScaleFactor:2.625,
    isMobile:true,
    hasTouch:true
  });
  const page=await context.newPage();

  await page.addInitScript(()=>{
    try{
      const existing={
        version:2,
        settings:{characterName:'Michel',onboardingRequired:true,onboardingCompletedAt:'2026-10-01T12:00:00.000Z'},
        xp:10,coins:0,totalCoinsEarned:0,activeTab:'dashboard',
        missions:[{id:'smoke-mission',name:'Android smoke mission',canonical:'android smoke mission',description:'',category:'physical',type:'daily',difficulty:'medium',xp:25,coins:0,priority:'media',days:[1,2,3,4,5],deadline:'',fixed:false,boss:false,archived:false,hidden:false,noSuggest:false,createdAt:'2026-01-01T12:00:00.000Z',completions:[]}],
        history:[],owned:[],equipped:{},achievements:[],goals:[],affirmations:[]
      };
      localStorage.setItem('vida_rpg_personal_progress_v2',JSON.stringify(existing));
      localStorage.removeItem('michelsLife.onboarding.v30200');
      localStorage.setItem('michelsLife.language.v1','en');
      localStorage.setItem('michelsLife.language.userOverrideBase.v1','en');
      localStorage.setItem('michelsLife.language.installDefault.v1','en');
    }catch(_){}
    window.__MICHELSLIFE_INSTALL_LANGUAGE__='en';
    window.MichelsLifeAndroid={postMessage(){}};
  });

  await page.goto(url,{waitUntil:'domcontentloaded',timeout:60000});
  await page.waitForFunction(
    ()=>document.documentElement.dataset.mlvPlatform==='android' &&
        document.getElementById('mlv-android-topbar') &&
        document.getElementById('v30171Sidebar') &&
        document.getElementById('v30171PrimaryNav'),
    null,{timeout:60000}
  );

  await page.waitForTimeout(700);

  const existingOnboardingProbe=await page.evaluate(()=>{
    const rect=el=>{const r=el?.getBoundingClientRect();return r?{left:r.left,top:r.top,right:r.right,bottom:r.bottom,width:r.width,height:r.height}:null};
    const root=document.getElementById('mlv200Onboarding');
    const first=root?.querySelector('.mlv200-focus input[type="checkbox"]');
    const card=root?.querySelector('.mlv200-onboard-card');
    return {
      visible:!!(root&&root.getClientRects().length&&getComputedStyle(root).display!=='none'),
      root:rect(root),card:rect(card),checkbox:rect(first),
      grid:root?.querySelector('.mlv200-focus-grid')?getComputedStyle(root.querySelector('.mlv200-focus-grid')).gridTemplateColumns:''
    };
  });
  if(existingOnboardingProbe.visible){
    ok(existingOnboardingProbe.card&&existingOnboardingProbe.card.width<=412,'Fresh Android onboarding card overflows phone viewport: '+JSON.stringify(existingOnboardingProbe));
    ok(existingOnboardingProbe.checkbox&&existingOnboardingProbe.checkbox.width<=24&&existingOnboardingProbe.checkbox.height<=24,'Fresh Android onboarding checkbox is stretched: '+JSON.stringify(existingOnboardingProbe));
  }

  // Reproduce the user's real case: an existing Michel's Life profile whose local onboarding flag is stale/missing.
  await page.evaluate(()=>{
    const key='vida_rpg_personal_progress_v2';
    let saved={};
    try{saved=JSON.parse(localStorage.getItem(key)||'{}')||{}}catch(_){}
    saved.settings={...(saved.settings||{}),characterName:'Michel',onboardingRequired:true};
    localStorage.setItem(key,JSON.stringify(saved));
    localStorage.removeItem('michelsLife.onboarding.v30200');
  });
  await page.waitForFunction(()=>!document.getElementById('mlv200Onboarding'),null,{timeout:2500});

  const initialActive=await page.evaluate(()=>document.querySelector('#v30171PrimaryNav [aria-current="page"]')?.dataset?.tab||
    document.querySelector('#v30171PrimaryNav .active[data-tab]')?.dataset?.tab||'');
  if(initialActive!=='dashboard'){
    await page.evaluate(()=>document.querySelector('#v30171PrimaryNav [data-tab="dashboard"]')?.click());
    await page.waitForTimeout(350);
  }

  const initial=await page.evaluate(()=>{
    const rect=el=>{const r=el?.getBoundingClientRect();return r?{left:r.left,top:r.top,right:r.right,bottom:r.bottom,width:r.width,height:r.height}:null};
    const topbar=document.getElementById('mlv-android-topbar');
    const oldTop=document.querySelector('.topbar');
    const sidebar=document.getElementById('v30171Sidebar');
    const main=document.getElementById('main');
    const firstCard=main?.querySelector('.card');
    const status=document.getElementById('fixedStatusBar');
    return {
      topbar:rect(topbar),
      topbarDisplay:getComputedStyle(topbar).display,
      oldTopDisplay:oldTop?getComputedStyle(oldTop).display:'',
      sidebar:rect(sidebar),
      sidebarTransform:getComputedStyle(sidebar).transform,
      sidebarPosition:getComputedStyle(sidebar).position,
      sidebarParent:sidebar?.parentElement?.tagName||'',
      sidebarZ:Number.parseInt(getComputedStyle(sidebar).zIndex||'0',10)||0,
      backdropZ:Number.parseInt(getComputedStyle(document.getElementById('mlv-android-drawer-backdrop')).zIndex||'0',10)||0,
      onboardingVisible:(()=>{const el=document.getElementById('mlv200Onboarding');return !!(el&&el.getClientRects().length&&getComputedStyle(el).display!=='none')})(),
      onboardingExists:!!document.getElementById('mlv200Onboarding'),
      prevExists:!!document.getElementById('mlv-android-prev-section'),
      nextExists:!!document.getElementById('mlv-android-next-section'),
      actionDock:rect(document.getElementById('v30175ActionDock')),
      actionDockParent:document.getElementById('v30175ActionDock')?.parentElement?.id||'',
      quickFab:rect(document.getElementById('v30106QuickFab')),
      focusFab:rect(document.getElementById('v30175FocusFab')),
      focusDock:rect(document.getElementById('v30162FocusDock')),
      activeStatus:rect(document.getElementById('v176StatusPanel')),
      activeStatusMaxHeight:getComputedStyle(document.getElementById('v176StatusPanel')).maxHeight,
      appChildren:Array.from(document.querySelector('.app')?.children||[]).map(el=>({
        id:el.id||'',cls:String(el.className||''),display:getComputedStyle(el).display,
        position:getComputedStyle(el).position,rect:rect(el)
      })),
      main:rect(main),
      firstCard:rect(firstCard),
      status:rect(status),
      overflow:document.documentElement.scrollWidth-window.innerWidth,
      viewportHeight:window.innerHeight,
      active:document.querySelector('#v30171PrimaryNav [aria-current="page"]')?.dataset?.tab||
             document.querySelector('#v30171PrimaryNav .active[data-tab]')?.dataset?.tab||''
    };
  });

  ok(initial.topbarDisplay!=='none','Android top bar is hidden: '+JSON.stringify(initial));
  ok(initial.topbar&&initial.topbar.top<=1&&initial.topbar.height>=50,'Android top bar geometry is invalid: '+JSON.stringify(initial));
  ok(initial.oldTopDisplay==='none','Desktop top bar is still consuming phone space: '+JSON.stringify(initial));
  ok(initial.sidebar&&initial.sidebar.right<=8,'Android drawer is visible before opening: '+JSON.stringify(initial));
  ok(initial.sidebarPosition==='fixed','Android drawer is still participating in document flow: '+JSON.stringify(initial));
  ok(initial.sidebarParent==='BODY','Android drawer is trapped inside a desktop stacking context: '+JSON.stringify(initial));
  ok(initial.sidebarZ>initial.backdropZ,'Android drawer can be dimmed by its own backdrop: '+JSON.stringify(initial));
  ok(!initial.onboardingVisible,'Desktop onboarding overlay reappeared on Android: '+JSON.stringify(initial));
  ok(initial.prevExists&&initial.nextExists,'Android section navigation arrows are missing: '+JSON.stringify(initial));
  if(initial.actionDock){
    ok(initial.actionDockParent==='v30171Sidebar','Android action dock is not contained by the drawer: '+JSON.stringify(initial));
    ok(initial.actionDock.right<=8,'Closed Android drawer leaves quick actions over app content: '+JSON.stringify(initial));
  }
  if(initial.focusDock)ok(initial.focusDock.width===0&&initial.focusDock.height===0,'Legacy Focus dock still occupies Android content space: '+JSON.stringify(initial));
  // Reproduce the physical Galaxy report. Programmatic scrollTo() passing
  // proves nothing about whether a single finger can pan a WebView page.
  // Dispatch actual one-pointer Chromium touch events over a non-control KPI.
  const clockStatus=await page.evaluate(()=>{
    const r=el=>{const x=el?.getBoundingClientRect();return x?{top:x.top,bottom:x.bottom,height:x.height,width:x.width}:null;};
    const panel=document.getElementById('v176StatusPanel');
    const summary=panel?.querySelector('#mlv-android-time-summary');
    const chapter=panel?.querySelector(':scope>.v30165-rpg-chapter-hero');
    const date=document.getElementById('mlv-android-clock-date');
    const clock=panel?.querySelector('#mlv-android-clock-time');
    return {panel:r(panel),summary:r(summary),chapter:r(chapter),date:r(date),time:r(clock),
      chapterDisplay:chapter?getComputedStyle(chapter).display:'',
      chapterVisibility:chapter?getComputedStyle(chapter).visibility:'',
      dateText:date?.textContent?.trim()||'',
      clockFont:clock?getComputedStyle(clock).fontSize:null};
  });
  ok(clockStatus.panel&&clockStatus.summary&&clockStatus.summary.height<=90 &&
    clockStatus.date&&clockStatus.dateText.length>=6 &&
    clockStatus.date.top>=clockStatus.summary.top-2 &&
    clockStatus.date.bottom<=clockStatus.summary.bottom+3,
    'Android local clock must stay compact above Chapter, without clipping date: '+JSON.stringify(clockStatus));
  ok(clockStatus.chapter&&clockStatus.chapter.height>=220 &&
    clockStatus.chapterDisplay!=='none'&&clockStatus.chapterVisibility==='visible' &&
    clockStatus.chapter.top>=clockStatus.summary.bottom-2 &&
    clockStatus.chapter.bottom<=clockStatus.panel.bottom+3,
    'Current Chapter hero was hidden or cropped by Android status geometry: '+JSON.stringify(clockStatus));
  const verticalStart=await page.evaluate(()=>{
    window.__mlvTouchPreventTrace=[];
    if(!window.__mlvPreventDefaultTracing){
      window.__mlvPreventDefaultTracing=true;
      const original=Event.prototype.preventDefault;
      Event.prototype.preventDefault=function(...args){
        if(this.type==='touchstart'||this.type==='touchmove'||this.type==='pointermove'){
          window.__mlvTouchPreventTrace.push({type:this.type,element:this.target?.tagName||'',
            stack:String(new Error().stack||'').slice(0,800)});
        }
        return original.apply(this,args);
      };
    }
    const root=document.scrollingElement;
    const cards=[...document.querySelectorAll('#tab-dashboard .v131-kpi')];
    const target=cards.find(el=>{
      const rect=el.getBoundingClientRect();
      return rect.top>100&&rect.bottom<innerHeight-115;
    })||cards[0];
    const r=target?.getBoundingClientRect();
    return {x:r?.left+r?.width/2,y:r?.top+r?.height/2,
      scrollTop:root?.scrollTop,range:(root?.scrollHeight||0)-innerHeight,
      scrollElement:root?.tagName||'',
      bodyOverflowY:getComputedStyle(document.body).overflowY,
      bodyOverscrollY:getComputedStyle(document.body).overscrollBehaviorY,
      touched:target?.className||'',touchAction:target?getComputedStyle(target).touchAction:'',
      parents:(()=>{const path=[];let e=document.elementFromPoint(r?.left+r?.width/2,r?.top+r?.height/2);
        while(e&&path.length<11){const css=getComputedStyle(e);
          path.push({tag:e.tagName,id:e.id,className:String(e.className||'').slice(0,55),
            touchAction:css.touchAction,overflowY:css.overflowY,position:css.position});
          e=e.parentElement;
        }return path;})()};
  });
  ok(Number.isFinite(verticalStart.x)&&Number.isFinite(verticalStart.y)&&verticalStart.range>250,
    'Cannot exercise real one-finger Android scrolling: '+JSON.stringify(verticalStart));
  ok(!String(verticalStart.parents?.[0]?.className||'').includes('v176-card'),
    'Invisible desktop status overlay intercepts Dashboard touches: '+JSON.stringify(verticalStart));
  ok(verticalStart.scrollElement==='HTML'&&
    verticalStart.bodyOverscrollY==='auto',
    'Android body traps native scroll chaining instead of letting the HTML document pan: '+
    JSON.stringify(verticalStart));
  const verticalCdp=await context.newCDPSession(page);
  const x=verticalStart.x, y=verticalStart.y, distance=Math.min(320,y-108);
  await verticalCdp.send('Input.dispatchTouchEvent',{type:'touchStart',
    touchPoints:[{x,y,radiusX:3,radiusY:3,force:1,id:44}]});
  for(const k of [0.2,0.4,0.6,0.8,1]){
    await page.waitForTimeout(45);
    await verticalCdp.send('Input.dispatchTouchEvent',{type:'touchMove',
      touchPoints:[{x,y:y-distance*k,radiusX:3,radiusY:3,force:1,id:44}]});
  }
  await verticalCdp.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});
  await page.waitForTimeout(450);
  const verticalEnd=await page.evaluate(()=>({
    scrollTop:document.scrollingElement.scrollTop,
    range:document.scrollingElement.scrollHeight-innerHeight,
    active:document.querySelector('#v30171PrimaryNav .active[data-tab]')?.dataset?.tab||'',
    gesture:window.__mlvAndroidGestureDebug?.result||'',
    defaultPreventedBy:window.__mlvTouchPreventTrace?.slice(0,5)||[]
  }));
  ok(verticalEnd.scrollTop>=verticalStart.scrollTop+55,
    'A genuine one-finger upward drag did not scroll the Android dashboard: '+
    JSON.stringify({verticalStart,verticalEnd,clockStatus}));
  await page.evaluate(()=>window.scrollTo(0,0));
  await page.waitForTimeout(120);

  // Preserve a real screenshot for diagnosing user-visible layout drift when a regression gate fails.
  await mkdir(dirname(screenshot),{recursive:true});
  await page.screenshot({path:screenshot.endsWith('.png')?screenshot.slice(0,-4)+'-initial-dashboard.png':screenshot+'-initial-dashboard.png'});
  const preCardGeometry=await page.evaluate(()=>{
    const main=document.getElementById('main'),card=main?.querySelector('.card');
    const all=Array.from(main?.querySelectorAll('section,header,.card')||[])
      .filter(x=>x.getBoundingClientRect().height>0&&x.getBoundingClientRect().bottom<card?.getBoundingClientRect().top+3)
      .slice(0,8).map(x=>({tag:x.tagName,id:x.id,className:String(x.className||'').slice(0,120),top:x.getBoundingClientRect().top,height:x.getBoundingClientRect().height,text:(x.innerText||'').trim().slice(0,100)}));
    return {items:all,mainTop:main?.getBoundingClientRect().top,cardTop:card?.getBoundingClientRect().top};
  });
  // The approved Current Chapter is now a real hero ABOVE Today, not a
  // formerly hidden 64px status tile. Count that useful content as visible.
  ok(initial.main&&initial.activeStatus &&
    initial.main.top>=initial.activeStatus.bottom-3 &&
    initial.main.top<=initial.activeStatus.bottom+26 &&
    initial.activeStatus.top<100,
    'Dashboard starts below the visible Chapter with an unexplained gap: '+JSON.stringify(initial));
  // A real first-run "pending mission from yesterday" carry-over prompt
  // appears ABOVE Today's card and adds ~147px. Treat the prompt as content,
  // never as an unexplained blank gap or a license to hide user reminders.
  const carryoverPrompt=await page.evaluate(()=>{
    const main=document.getElementById('main');
    const card=main?.querySelector('.card');
    const buttons=Array.from(main?.querySelectorAll('button')||[]);
    const decline=buttons.find(x=>/Do not move anything/i.test(x.textContent||''));
    const accept=buttons.find(x=>/Move all without duplicates/i.test(x.textContent||''));
    const bb=x=>{const b=x?.getBoundingClientRect();return b?{top:b.top,bottom:b.bottom,width:b.width,height:b.height}:null};
    const a=bb(decline),b=bb(accept),c=bb(card);
    return {visible:!!(a&&b&&c&&a.width>30&&b.width>30&&a.bottom<=c.top&&b.bottom<=c.top),
      decline:a,accept:b,card:c,bodyContains:!!main?.textContent?.includes('pending mission from yesterday')};
  });
  // The complete Chapter scene legitimately adds vertical height before
  // the first mission card; it is not blank padding or a navigation trap.
  const chapterHeight=Math.max(0,(clockStatus.chapter?.height||0)-65);
  const firstCardMaxTop=(carryoverPrompt.visible?410:240)+chapterHeight;
  ok(initial.firstCard&&initial.firstCard.top<firstCardMaxTop,
    'First dashboard card starts too low, accounting for actionable carry-over prompt: '+JSON.stringify({initial,carryoverPrompt,preCardGeometry}));
  ok(initial.overflow<=2,'Android page has horizontal overflow: '+JSON.stringify(initial));

  // Real phone screenshot regression: the 4 metrics used to stack vertically,
  // consuming the viewport before the first mission. Require a true 2x2 grid.
  const mobileDashboardDensity=await page.evaluate(()=>{
    const grid=document.querySelector('#tab-dashboard .v131-kpis');
    const cards=[...(grid?.querySelectorAll(':scope > .v131-kpi')||[])];
    const rectangles=cards.map(card=>{const r=card.getBoundingClientRect();return {top:r.top,left:r.left,right:r.right,bottom:r.bottom,height:r.height,width:r.width}});
    const bounds=grid?.getBoundingClientRect();
    return {
      found:!!grid,count:cards.length,columns:grid?getComputedStyle(grid).gridTemplateColumns:'',
      height:bounds?.height||0,cards:rectangles
    };
  });
  ok(mobileDashboardDensity.found&&mobileDashboardDensity.count===4,
    'Missing canonical Today/Contracts/Level/Week indicators on Android: '+JSON.stringify(mobileDashboardDensity));
  ok(Math.abs(mobileDashboardDensity.cards[0].top-mobileDashboardDensity.cards[1].top)<=3 &&
    mobileDashboardDensity.cards[1].left>mobileDashboardDensity.cards[0].left+40 &&
    Math.abs(mobileDashboardDensity.cards[2].top-mobileDashboardDensity.cards[3].top)<=3 &&
    mobileDashboardDensity.cards[2].top>mobileDashboardDensity.cards[0].top+35 &&
    mobileDashboardDensity.height<245,
    'Android Dashboard metrics still stack in an oversized desktop column: '+JSON.stringify(mobileDashboardDensity));



  // Focus is a first-class Today action, before daily KPI cards, not
  // something a phone user must discover in Settings.
  const todayFocus=await page.evaluate(()=>{
    const hero=document.querySelector('#tab-dashboard .v131-hero');
    const tile=hero?.querySelector('#mlv-android-today-focus');
    const kpis=hero?.querySelector('.v131-kpis');
    const button=tile?.querySelector('button');
    const r=el=>{const x=el?.getBoundingClientRect();return x?{top:x.top,bottom:x.bottom,width:x.width,height:x.height}:null};
    return {tile:r(tile),metrics:r(kpis),button:r(button),label:button?.textContent?.trim()||''};
  });
  ok(todayFocus.tile&&todayFocus.button&&todayFocus.button.height>=44&&
      todayFocus.tile.bottom<=todayFocus.metrics.top+2&&todayFocus.label==='Start',
    'Today does not expose a touch-size Focus entry above metrics: '+JSON.stringify(todayFocus));
  await page.locator('#mlv-android-menu-button').click();
  // An opened drawer must actually enter the touch viewport; aria-expanded
  // alone is not success if an old CSS transform leaves it at -105%.
  await page.waitForFunction(()=>{
    const drawer=document.getElementById('v30171Sidebar');
    const bounds=drawer?.getBoundingClientRect();
    return document.body.classList.contains('mlv-android-nav-open')&&
      !!bounds&&bounds.left>=-2;
  },null,{timeout:1600});
  const drawerOpen=await page.evaluate(()=>{
    const side=document.getElementById('v30171Sidebar');
    const s=side.getBoundingClientRect();
    const d=document.getElementById('v30175ActionDock')?.getBoundingClientRect();
    return {
      bodyOpen:document.body.classList.contains('mlv-android-nav-open'),
      left:s.left,right:s.right,width:s.width,
      inlineTransform:side.style.getPropertyValue('transform'),
      inlineTransition:side.style.getPropertyValue('transition'),
      actionDock:d?{left:d.left,top:d.top,right:d.right,bottom:d.bottom,width:d.width,height:d.height}:null,
      expanded:document.getElementById('mlv-android-menu-button')?.getAttribute('aria-expanded')
    };
  });
  ok(drawerOpen.bodyOpen&&drawerOpen.left>=-2&&drawerOpen.expanded==='true'&&
      /^translateX\(0(?:px)?\)$/.test(drawerOpen.inlineTransform)&&drawerOpen.inlineTransition==='none',
    'Drawer did not become immediately touch-ready: '+JSON.stringify(drawerOpen));
  if(drawerOpen.actionDock)ok(drawerOpen.actionDock.left>=-2&&drawerOpen.actionDock.right<=drawerOpen.right+2,'Quick actions are not contained inside the open Android drawer: '+JSON.stringify(drawerOpen));

  await page.locator('#mlv-android-drawer-backdrop').click({position:{x:400,y:300}});
  await page.waitForTimeout(240);
  ok(!(await page.evaluate(()=>document.body.classList.contains('mlv-android-nav-open'))),'Backdrop did not close drawer');
  await page.locator('#mlv-android-menu-button').click();
  await page.waitForFunction(()=>{
    const side=document.getElementById('v30171Sidebar');
    return document.body.classList.contains('mlv-android-nav-open')&&
      !!side&&side.getBoundingClientRect().left>=-2&&
      side.style.getPropertyValue('transition')==='none';
  },null,{timeout:1600});
  await page.locator('#mlv-android-drawer-backdrop').click({position:{x:400,y:300}});
  await page.waitForFunction(()=>!document.body.classList.contains('mlv-android-nav-open'),
    null,{timeout:1400});

  await page.locator('#mlv-android-next-section').click();
  await page.waitForFunction(
    ()=>document.querySelector('#v30171PrimaryNav [data-tab="missions"]')?.classList.contains('active') ||
        document.querySelector('#v30171PrimaryNav [data-tab="missions"]')?.getAttribute('aria-current')==='page',
    null,{timeout:5000}
  );
  await page.waitForFunction(
    ()=>window.__mlvAndroidLastSwitch?.tab==='missions' && window.__mlvAndroidLastSwitch?.active==='missions',
    null,{timeout:5000}
  );
  await page.waitForFunction(()=>window.__mlvAndroidLastSwitch?.tab==='missions',null,{timeout:5000});
  const arrowSwitch=await page.evaluate(()=>window.__mlvAndroidLastSwitch||null);
  ok(arrowSwitch&&arrowSwitch.active==='missions','Android next-section arrow did not route to Missions: '+JSON.stringify(arrowSwitch));
  ok(arrowSwitch.elapsedMs<1500,'Android section switch exceeded 1500 ms in smoke environment: '+JSON.stringify(arrowSwitch));
  await page.locator('#mlv-android-prev-section').click();
  await page.waitForFunction(
    ()=>document.querySelector('#v30171PrimaryNav [data-tab="dashboard"]')?.classList.contains('active') ||
        document.querySelector('#v30171PrimaryNav [data-tab="dashboard"]')?.getAttribute('aria-current')==='page',
    null,{timeout:5000}
  );

  const missionSelector='article.v132-mission, article.v137-mission, article.mission-card, article.quest-card';
  const missionCount=await page.locator(missionSelector).count();
  ok(missionCount>0,'No mission/checklist rows rendered on Dashboard');
  const missionGeometry=await page.locator(missionSelector).first().evaluate(card=>{
    const rect=el=>{const r=el?.getBoundingClientRect();return r?{left:r.left,top:r.top,right:r.right,bottom:r.bottom,width:r.width,height:r.height}:null};
    const check=card.querySelector('.v132-check');
    const content=card.querySelector(':scope > div');
    const title=card.querySelector('h3');
    const actions=card.querySelector('.v132-mission-actions,.v132-actions,.v131-actions,.quest-actions,.actions');
    return {
      card:rect(card),check:rect(check),content:rect(content),title:rect(title),actions:rect(actions),
      columns:getComputedStyle(card).gridTemplateColumns,
      actionsColumn:actions?getComputedStyle(actions).gridColumnStart:'',
      overflow:card.scrollWidth-card.clientWidth
    };
  });
  ok(missionGeometry.check&&missionGeometry.check.width>=43&&missionGeometry.check.height>=43,'Mission checkbox must provide a 44px-class touch target: '+JSON.stringify(missionGeometry));
  ok(missionGeometry.content&&missionGeometry.check.right<=missionGeometry.content.left+2,'Mission checkbox overlaps content: '+JSON.stringify(missionGeometry));
  ok(missionGeometry.title&&Math.abs(missionGeometry.check.top-missionGeometry.title.top)<18,'Mission checkbox/title are vertically crooked: '+JSON.stringify(missionGeometry));
  ok(missionGeometry.overflow<=2,'Mission card horizontally overflows: '+JSON.stringify(missionGeometry));
  if(missionGeometry.actions){
    ok(missionGeometry.actions.left>=missionGeometry.content.left-2,'Mission actions are falling into the checkbox column: '+JSON.stringify(missionGeometry));
  }

  // Full editing belongs to the Missions section, not every compact Today
  // summary variant. Navigate there before requiring the editor action.
  await page.evaluate(()=>window.__mlvAndroidFastRoute?.('missions'));
  await page.waitForFunction(()=>{
    const entry=document.querySelector('#v30171PrimaryNav [data-tab="missions"]');
    return entry?.classList.contains('active') || entry?.getAttribute('aria-current')==='page';
  },null,{timeout:5000});
  await page.waitForSelector('#tab-missions',{state:'visible',timeout:5000});
  const editSelector='#tab-missions [data-action="v133-edit"],#tab-missions [data-action="edit-mission"],#tab-missions [data-action="edit"]';
  const candidateActions=await page.locator(editSelector).count();
  if(!candidateActions){
    const missionDiagnostics=await page.evaluate(()=>({
      tabExists:!!document.querySelector('#tab-missions'),
      visible:!!document.querySelector('#tab-missions')?.getBoundingClientRect().height,
      rows:[...document.querySelectorAll('#tab-missions article')].slice(0,5).map(x=>({class:x.className,buttons:[...x.querySelectorAll('button')].map(b=>({action:b.dataset.action,text:b.textContent?.trim()?.slice(0,50)}))})),
      available:[...document.querySelectorAll('#tab-missions button')].slice(0,30).map(b=>({text:b.textContent?.trim()?.slice(0,40),action:b.dataset.action}))
    }));
    throw new Error('Android Missions full editor action is missing: '+JSON.stringify(missionDiagnostics));
  }
  const missionEditTouchTargets=await page.locator(editSelector).first().evaluate(el=>{
    const r=el.getBoundingClientRect();return {width:r.width,height:r.height,left:r.left,right:r.right};
  });
  ok(missionEditTouchTargets.width>=43&&missionEditTouchTargets.height>=43,
    'Mission row action buttons must be accessible to a finger: '+JSON.stringify(missionEditTouchTargets));
  // Mission editing must be a genuine mobile interaction and save to the
  // same canonical mission data as the Windows editor. Check touch targets,
  // scrollable form and sticky Save, not merely the existence of CSS.
  const firstMissionEdit=page.locator(editSelector).first();
  ok(await firstMissionEdit.count()>0,'No working mission edit action on Android Today');
  await firstMissionEdit.click();
  await page.waitForSelector('#modalRoot #missionEditForm',{state:'visible',timeout:5000});
  const missionEditGeometry=await page.evaluate(()=>{
    const form=document.querySelector('#modalRoot #missionEditForm');
    const modal=document.querySelector('#modalRoot .modal');
    const save=form?.querySelector('.actions button[type="submit"]');
    const name=form?.querySelector('input[name="name"]');
    const days=[...(form?.querySelectorAll('label.day-chip')||[])];
    const box=el=>{const r=el?.getBoundingClientRect();return r?{top:r.top,bottom:r.bottom,left:r.left,right:r.right,width:r.width,height:r.height}:null};
    return {
      modal:box(modal),save:box(save),name:box(name),
      font:name?parseFloat(getComputedStyle(name).fontSize):0,
      days:days.slice(0,8).map(box),cols:form?.querySelector('.form-grid')?getComputedStyle(form.querySelector('.form-grid')).gridTemplateColumns:'',
      modalScrollable:!!modal&&modal.scrollHeight>modal.clientHeight,
      scrollTop:modal?.scrollTop||0,viewport:innerHeight
    };
  });
  ok(missionEditGeometry.modal&&missionEditGeometry.modal.top>=0&&
    missionEditGeometry.modal.bottom<=916&&missionEditGeometry.modal.width<=412,
    'Android Mission editor is clipped by viewport or navigation bar: '+JSON.stringify(missionEditGeometry));
  ok(missionEditGeometry.name?.height>=47&&missionEditGeometry.font>=16&&
    missionEditGeometry.days.length>=7&&missionEditGeometry.days.every(r=>r?.height>=44),
    'Android Mission form controls are too small for touch and keyboard: '+JSON.stringify(missionEditGeometry));
  ok(missionEditGeometry.modalScrollable,'Android Mission editor must scroll independently to all options: '+JSON.stringify(missionEditGeometry));
  await page.locator('#missionEditForm input[name="name"]').fill('Android edited canonical mission');
  await page.locator('#missionEditForm textarea[name="description"]').fill('Mobile mission editor saves actual shared state');
  const saturdayChip=page.locator('#missionEditForm .day-chip:has(input[name="days"][value="6"])');
  const saturdayInput=page.locator('#missionEditForm input[name="days"][value="6"]');
  // The chosen mission may already recur on Saturday. Exercise a real
  // touch toggle without accidentally disabling a preselected weekday.
  if(await saturdayInput.isChecked()){
    await saturdayChip.click();
    ok(!(await saturdayInput.isChecked()),'Saturday did not toggle off in the mobile editor');
  }
  await saturdayChip.click();
  ok(await saturdayInput.isChecked(),'Saturday did not toggle on in the mobile editor');
  await page.locator('#missionEditForm .actions button[type="submit"]').scrollIntoViewIfNeeded();
  const missionSaveBounds=await page.evaluate(()=>{
    const modal=document.querySelector('#modalRoot .modal'),btn=document.querySelector('#missionEditForm .actions button[type="submit"]');
    const r=btn?.getBoundingClientRect();return {top:r?.top,bottom:r?.bottom,width:r?.width,modalScroll:modal?.scrollTop};
  });
  ok(missionSaveBounds.bottom<=915&&missionSaveBounds.top>=0&&missionSaveBounds.width>=115,
    'Android Mission Save is hidden below the system navigation bar: '+JSON.stringify(missionSaveBounds));
  const modalTouchOwner=await page.evaluate(()=>{
    const button=document.querySelector('#missionEditForm .actions button[type="submit"]');
    const box=button?.getBoundingClientRect(),center=box&&{x:(box.left+box.right)/2,y:(box.top+box.bottom)/2};
    const hit=center&&document.elementFromPoint(center.x,center.y);
    const nav=document.querySelector('#mlv-android-bottom-nav'),topbar=document.querySelector('#mlv-android-topbar');
    return {active:document.body.classList.contains('mlv-android-mission-edit-open'),
      saveReceivesTap:!!hit&&(hit===button||button?.contains(hit)),
      navHidden:!!nav&&getComputedStyle(nav).visibility==='hidden',
      topbarHidden:!!topbar&&getComputedStyle(topbar).visibility==='hidden'};
  });
  ok(modalTouchOwner.active&&modalTouchOwner.saveReceivesTap&&modalTouchOwner.navHidden&&modalTouchOwner.topbarHidden,
    'Android navigation intercepted a mission modal Save tap: '+JSON.stringify(modalTouchOwner));
  await page.locator('#missionEditForm .actions button[type="submit"]').click();
  // This test uses only the generated smoke profile (no user data).
  // Show the exact form/status and saved canonical mission fields, so a
  // failing Save test diagnoses the actual domain mismatch, not a timeout.
  await page.waitForTimeout(350);
  const syntheticSaveDiagnostics=await page.evaluate(()=>{
    const key='vida_rpg_personal_progress_v2';
    const stored=JSON.parse(localStorage.getItem(key)||'{}');
    const missions=stored.missions||[];
    const mission=missions.find(m=>m.id==='smoke-mission')||missions[0];
    const editor=document.querySelector('#modalRoot #missionEditForm');
    return {
      canonicalMissionCount:missions.length,
      mission:mission?{id:mission.id,name:mission.name,description:mission.description,days:mission.days,type:mission.type}:null,
      editedMissions:missions.filter(m=>(m.name||'').includes('Android edited')||(m.description||'').includes('Mobile mission')).map(m=>({id:m.id,name:m.name,description:m.description,days:m.days})),
      firstMissions:missions.slice(0,5).map(m=>({id:m.id,name:m.name,days:m.days})),
      liveEditedMissions:(typeof state!=='undefined'&&state?.missions||[]).filter(m=>(m.name||'').includes('Android edited')).map(m=>({id:m.id,name:m.name,description:m.description,days:m.days})),
      dataStorageKeys:Object.keys(localStorage).filter(k=>/rpg|michelsLife/i.test(k)),
      formOpen:!!editor,
      formName:editor?.querySelector('input[name="name"]')?.value??null,
      formDescription:editor?.querySelector('textarea[name="description"]')?.value??null,
      chosenDays:editor?[...editor.querySelectorAll('input[name="days"]:checked')].map(x=>x.value):null
    };
  });
  console.log('MISSION_SAVE_DIAGNOSTICS '+JSON.stringify(syntheticSaveDiagnostics));

  await page.waitForFunction(()=>{
    const data=JSON.parse(localStorage.getItem('vida_rpg_personal_progress_v2')||'{}');
    return data.missions?.some(m=>
      m.name==='Android edited canonical mission'&&
      m.description==='Mobile mission editor saves actual shared state'&&
      m.days?.includes(6));
  },null,{timeout:6500});
  ok(await page.locator('#modalRoot #missionEditForm').count()===0,
    'Mission editor did not dismiss after canonical state persisted');
  await page.waitForFunction(()=>!document.body.classList.contains('mlv-android-mission-edit-open'),null,{timeout:1500});
  ok(await page.evaluate(()=>getComputedStyle(document.getElementById('mlv-android-bottom-nav')).visibility!=='hidden'),
    'Android bottom navigation was not restored after mission editor closed');


  // The Weekly Planner is a canonical Missions feature, not a second Android
  // task model. Create a real synthetic template, tap a weekday, then measure
  // the actual seven action targets at both common phone widths.
  await page.waitForSelector('#tab-missions #v169WeeklyForm',{state:'visible',timeout:10000});
  await page.locator('#v169WeeklyForm input[name="name"]').fill('Android weekly phone QA');
  await page.locator('#v169WeeklyForm button[type="submit"]').click();
  await page.waitForFunction(()=>[...document.querySelectorAll(
    '#tab-missions .v169-weekly-template h3')].some(x=>
      (x.textContent||'').includes('Android weekly phone QA')),null,{timeout:10000});
  for(const width of [412,360]){
    await page.setViewportSize({width,height:915});
    const weeklyGeometry=await page.evaluate(()=>{
      const planner=document.querySelector('#tab-missions .v169-weekly-planner');
      const form=planner?.querySelector('#v169WeeklyForm');
      const template=[...(planner?.querySelectorAll('.v169-weekly-template')||[])]
        .find(el=>el.textContent?.includes('Android weekly phone QA'));
      const boxes=els=>[...els].map(el=>{
        const r=el.getBoundingClientRect();
        return {left:r.left,right:r.right,top:r.top,width:r.width,height:r.height};
      });
      return {
        viewport:innerWidth,documentWidth:document.documentElement.scrollWidth,
        formCols:form?getComputedStyle(form).gridTemplateColumns:'',
        formInputs:boxes(form?.querySelectorAll('input,select,button')||[]),
        weekday:boxes(template?.querySelectorAll('.v169-day-btn')||[]),
        actions:boxes(template?.querySelectorAll('.v169-small-btn')||[])
      };
    });
    ok(weeklyGeometry.documentWidth<=width+3&&
      weeklyGeometry.formCols.split(' ').length===1&&
      weeklyGeometry.formInputs.length===4&&
      weeklyGeometry.formInputs.every(x=>x.height>=47.5&&x.left>=-3&&x.right<=width+3),
      'Android weekly form uses clipped desktop columns or tiny inputs: '+JSON.stringify(weeklyGeometry));
    ok(weeklyGeometry.weekday.length===7&&
      weeklyGeometry.weekday.every(x=>x.height>=47.5&&x.width>=44&&x.right<=width+3)&&
      Math.abs(weeklyGeometry.weekday[0].top-weeklyGeometry.weekday[3].top)<=3&&
      weeklyGeometry.weekday[4].top>=weeklyGeometry.weekday[0].top+43&&
      weeklyGeometry.actions.length>=3&&weeklyGeometry.actions.every(x=>x.height>=47.5),
      'Android weekly 7-day planner cannot be tapped reliably: '+JSON.stringify(weeklyGeometry));
  }
  await page.locator('#tab-missions .v169-weekly-template')
    .filter({hasText:'Android weekly phone QA'})
    .locator('.v169-day-btn[data-day="3"]').click();
  await page.waitForFunction(()=>[...document.querySelectorAll(
    '#tab-missions .v169-weekly-template')].some(template=>
      template.textContent?.includes('Android weekly phone QA')&&
      !!template.querySelector('.v169-day-btn[data-day="3"].active')),null,{timeout:10000});
  await page.setViewportSize({width:412,height:915});

  // Settings was the slowest Android transition because legacy code rebuilt it repeatedly.
  await page.evaluate(()=>window.__mlvAndroidFastRoute?.('settings'));
  await page.waitForFunction(
    ()=>!!document.getElementById('tab-settings') && (
      document.querySelector('#v30171PrimaryNav [data-tab="settings"]')?.classList.contains('active') ||
      document.querySelector('#v30171PrimaryNav [data-tab="settings"]')?.getAttribute('aria-current')==='page' ||
      document.getElementById('mlv-android-section-title')?.textContent?.trim()==='Settings'
    ),
    null,{timeout:5000}
  );
  await page.waitForFunction(
    ()=>window.__mlvAndroidLastSwitch?.tab==='settings',
    null,{timeout:5000}
  );
  const settingsSwitch=await page.evaluate(()=>window.__mlvAndroidLastSwitch||null);
  ok(settingsSwitch?.router==='android-render-main','Settings did not use Android fast route: '+JSON.stringify(settingsSwitch));
  ok(Number(settingsSwitch?.elapsedMs||99999)<1000,'Settings switch exceeded 1000 ms: '+JSON.stringify(settingsSwitch));
  const settingsAndroidState=await page.evaluate(()=>{
    const rect=el=>{const r=el?.getBoundingClientRect();return r?{left:r.left,top:r.top,right:r.right,bottom:r.bottom,width:r.width,height:r.height}:null};
    const drawer=document.getElementById('v30171Sidebar');
    const dock=document.getElementById('v30175ActionDock');
    const quick=document.getElementById('v30106QuickFab');
    const focus=document.getElementById('v30162FocusDock');
    return {
      onboardingVisible:(()=>{const el=document.getElementById('mlv200Onboarding');return !!(el&&el.getClientRects().length&&getComputedStyle(el).display!=='none')})(),
      drawer:rect(drawer),actionDock:rect(dock),quick:rect(quick),focus:rect(focus),
      actionDockParent:dock?.parentElement?.id||'',
      quickParent:quick?.parentElement?.id||''
    };
  });
  ok(!settingsAndroidState.onboardingVisible,'Existing user onboarding reappeared in Settings: '+JSON.stringify(settingsAndroidState));
  if(settingsAndroidState.actionDock)ok(settingsAndroidState.actionDock.right<=0&&settingsAndroidState.actionDockParent==='v30171Sidebar','Action dock is not safely off-canvas inside drawer in Settings: '+JSON.stringify(settingsAndroidState));
  if(settingsAndroidState.quick)ok(settingsAndroidState.quick.right<=0,'Quick Capture is visible over Settings: '+JSON.stringify(settingsAndroidState));
  if(settingsAndroidState.focus)ok(settingsAndroidState.focus.width===0||settingsAndroidState.focus.right<=0,'Focus control is visible over Settings: '+JSON.stringify(settingsAndroidState));

  const actionDockState=await page.evaluate(()=>{
    const dock=document.getElementById('v30175ActionDock');
    return {
      exists:!!dock,
      parentId:dock?.parentElement?.id||'',
      position:dock?getComputedStyle(dock).position:'',
      hint:document.getElementById('mlv-android-drawer-hint')?.textContent||''
    };
  });
  ok(actionDockState.exists&&actionDockState.parentId==='v30171Sidebar','Android Action Dock is not inside the drawer: '+JSON.stringify(actionDockState));
  ok(actionDockState.position==='sticky','Android Action Dock still floats over content: '+JSON.stringify(actionDockState));
  ok(/Swipe/.test(actionDockState.hint),'Android drawer does not explain swipe/arrow navigation: '+JSON.stringify(actionDockState));

  // Native Settings is not a 13-row desktop sidebar on a phone: the category
  // picker must be horizontally scrollable, and actual Sync/Google sections
  // must be reachable by a vertical document scroll above Android navigation.
  await page.waitForSelector('#tab-settings .v30171-settings-nav [data-v30171-setting="sync"]',{state:'visible',timeout:5000});
  ok(await page.evaluate(()=>getComputedStyle(document.getElementById('v176StatusPanel')).display==='none'),
    'Mobile Settings must not reserve the cinematic dashboard Chapter header');
  const settingsPhoneGeometry=await page.evaluate(()=>{
    const nav=document.querySelector('#tab-settings .v30171-settings-nav');
    const sync=nav?.querySelector('[data-v30171-setting="sync"]');
    const google=nav?.querySelector('[data-v30171-setting="google"]');
    const content=document.querySelector('#tab-settings .v30171-settings-content');
    const bounds=e=>{const r=e?.getBoundingClientRect();return r?{left:r.left,top:r.top,right:r.right,bottom:r.bottom,width:r.width,height:r.height}:null};
    const doc=document.scrollingElement;
    return {picker:bounds(nav),sync:bounds(sync),google:bounds(google),
      pickerOverflow:nav?.scrollWidth-nav?.clientWidth,
      content:bounds(content),documentHeight:doc?.scrollHeight,
      viewportHeight:innerHeight,documentOverflow:getComputedStyle(doc).overflowY,
      contentOverflow:content?getComputedStyle(content).overflowY:''};
  });
  ok(settingsPhoneGeometry.picker&&settingsPhoneGeometry.picker.height<94,
    'Settings category selector still fills the entire phone display: '+JSON.stringify(settingsPhoneGeometry));
  ok(settingsPhoneGeometry.sync&&settingsPhoneGeometry.google&&
    settingsPhoneGeometry.sync.left>=0&&settingsPhoneGeometry.sync.right<=412&&
    settingsPhoneGeometry.google.left>=0&&settingsPhoneGeometry.google.right<=412,
    'Sync and Google are not immediately reachable on Android: '+JSON.stringify(settingsPhoneGeometry));
  ok(settingsPhoneGeometry.content&&settingsPhoneGeometry.content.top<420,
    'Settings content begins below the phone fold: '+JSON.stringify(settingsPhoneGeometry));
  await page.evaluate(()=>window.scrollTo(0,document.scrollingElement.scrollHeight));
  await page.waitForTimeout(250);
  const settingsScroll=await page.evaluate(()=>({
    scrolled:document.scrollingElement.scrollTop,
    available:document.scrollingElement.scrollHeight-innerHeight,
    contentBottom:document.querySelector('#tab-settings .v30171-settings-content')?.getBoundingClientRect().bottom
  }));
  ok(settingsScroll.available>120&&settingsScroll.scrolled>100,
    'Settings document is still locked and cannot scroll to Sync/Google content: '+JSON.stringify({settingsScroll,settingsPhoneGeometry}));
  await page.evaluate(()=>window.scrollTo(0,0));
  await page.locator('#tab-settings .v30171-settings-nav [data-v30171-setting="sync"]').click();
  await page.waitForFunction(()=>{
    const pane=document.querySelector('#tab-settings [data-v30171-pane="sync"]');
    return pane&&pane.getBoundingClientRect().height>20;
  },null,{timeout:5000});
  await page.locator('#tab-settings .v30171-settings-nav [data-v30171-setting="google"]').click();
  await page.waitForFunction(()=>{
    const pane=document.querySelector('#tab-settings [data-v30171-pane="google"]');
    return pane&&pane.getBoundingClientRect().height>20;
  },null,{timeout:5000});
  await page.screenshot({path:screenshot.endsWith('.png')?screenshot.slice(0,-4)+'-settings-mobile-scroll.png':screenshot+'-settings-mobile-scroll.png'});


  // Phone-owned navigation must be genuinely usable in the first viewport.
  await page.waitForSelector('#mlv-android-bottom-nav [data-mobile-tab="focus"]',{state:'visible'});
  const mobileNav=await page.evaluate(()=>{
    const nav=document.getElementById('mlv-android-bottom-nav');
    const bounds=nav?.getBoundingClientRect();
    return {count:nav?.querySelectorAll('button[data-mobile-tab]').length,
      geometry:bounds?{top:bounds.top,bottom:bounds.bottom,width:bounds.width,height:bounds.height}:null,
      tabs:[...(nav?.querySelectorAll('button[data-mobile-tab]')||[])].map(el=>el.dataset.mobileTab)};
  });
  ok(mobileNav.count===6&&mobileNav.geometry&&mobileNav.geometry.bottom<=916&&mobileNav.geometry.top>780,
    'Mobile navigation is not touch-accessible above bottom system area: '+JSON.stringify(mobileNav));
  ok(mobileNav.tabs.join(',')==='dashboard,missions,story,focus,calendar,settings',
    'Mobile primary destinations diverged from platform navigation contract: '+JSON.stringify(mobileNav));
  // Owner's Galaxy screenshot showed TWO different Pomodoro surfaces:
  // the obsolete sidebar card and the proper fullscreen workspace.
  // The old dock must be neither painted nor touchable.
  const duplicateFocus=await page.evaluate(()=>{
    const dock=document.getElementById('v30162FocusDock');
    const legacy=document.querySelector('#v30171Sidebar [data-tab="focus"]');
    const hidden=el=>!el||getComputedStyle(el).display==='none';
    return {dockGone:hidden(dock),sidebarGone:hidden(legacy),
      dockPointer:dock?getComputedStyle(dock).pointerEvents:null};
  });
  ok(duplicateFocus.dockGone&&duplicateFocus.sidebarGone,
    'Old Pomodoro remains visible inside Android sidebar or floating dock: '+
    JSON.stringify(duplicateFocus));
  // Story must be a ONE-TOUCH primary Android destination, not buried
  // behind the drawer or duplicated in a separate Android chapter store.
  // Check the actual rendered chapter UI and canonical progress invariants.
  const canonicalBeforeStoryNav=await page.evaluate(()=>{
    const value=JSON.parse(localStorage.getItem('vida_rpg_personal_progress_v2')||'{}');
    return {xp:Number(value.xp||0),missionIds:(value.missions||[]).map(m=>String(m.id)).sort(),
      goalIds:(value.goals||[]).map(g=>String(g.id)).sort()};
  });
  await page.locator('#mlv-android-bottom-nav [data-mobile-tab="story"]').click();
  await page.waitForSelector('#tab-story.active',{state:'visible',timeout:16000});
  const directStory=await page.evaluate(()=>{
    const panel=document.querySelector('#tab-story.active');
    const nav=document.querySelector('#mlv-android-bottom-nav [data-mobile-tab="story"]');
    const form=panel?.querySelector('.v30162-story-form,#v30162ChapterForm');
    const hero=panel?.querySelector('.v30162-story-hero');
    const data=JSON.parse(localStorage.getItem('vida_rpg_personal_progress_v2')||'{}');
    return {panelVisible:!!panel&&panel.getBoundingClientRect().height>50,
      canonicalContent:!!(form||hero),
      tabSelected:nav?.getAttribute('aria-current')==='page',
      xp:Number(data.xp||0),missionIds:(data.missions||[]).map(m=>String(m.id)).sort(),
      goalIds:(data.goals||[]).map(g=>String(g.id)).sort()};
  });
  ok(directStory.panelVisible&&directStory.canonicalContent&&directStory.tabSelected,
    'One-tap Android Story bottom destination did not render the real chapter surface: '+
    JSON.stringify(directStory));
  ok(directStory.xp===canonicalBeforeStoryNav.xp&&
    JSON.stringify(directStory.missionIds)===JSON.stringify(canonicalBeforeStoryNav.missionIds)&&
    JSON.stringify(directStory.goalIds)===JSON.stringify(canonicalBeforeStoryNav.goalIds),
    'One-tap Story navigation changed XP, missions or contracts');
  await page.locator('#mlv-android-bottom-nav [data-mobile-tab="settings"]').click();
  await page.waitForSelector('#tab-settings.active .v30171-settings-shell',{state:'visible',timeout:16000});

  // Browser-only harness for the Android native alarm bridge. Validate that
  // existing Focus mutations drive native alarm requests without a second
  // session store; the actual BroadcastReceiver is built in Android CI.
  await page.evaluate(()=>{
    window.__mlvPreviousNativeBridge=window.MichelsLifeAndroid;
    window.__mlvFocusNativeCalls=[];
    window.MichelsLifeAndroid=Object.assign(
      {},window.__mlvPreviousNativeBridge||{},{
        requestFocusNotificationPermission(){
          window.__mlvFocusNativeCalls.push({kind:'permission'});
          return '{"notificationsGranted":true}';
        },
        focusNotificationStatus(){return '{"notificationsGranted":true}';},
        syncFocusAlarm(payload){
          const state=JSON.parse(payload);
          window.__mlvFocusNativeCalls.push({kind:'sync',...state});
          return '{"scheduled":true}';
        }
      }
    );
  });
  await page.locator('#mlv-android-bottom-nav [data-mobile-tab="focus"]').click();
  await page.waitForSelector('#mlv-android-focus-overlay:not([hidden])',{state:'visible'});

  const focusPresentation=await page.evaluate(()=>{
    const area=document.getElementById('mlv-android-focus-sheet');
    const ring=document.getElementById('mlv-android-focus-progress-ring');
    const presets=[...document.querySelectorAll('#mlv-android-focus-sheet [data-mobile-preset]')];
    const r=el=>{const x=el?.getBoundingClientRect();return x?{left:x.left,right:x.right,top:x.top,bottom:x.bottom,width:x.width,height:x.height}:null};
    return {screen:r(area),ring:r(ring),presets:presets.map(r),presetColumns:getComputedStyle(document.querySelector('#mlv-android-focus-sheet .mlv-android-focus-presets')).gridTemplateColumns.trim().split(/\s+/).length,close:r(document.querySelector('[data-mobile-focus="close"]')),
      buttons:[...document.querySelectorAll('#mlv-android-focus-sheet [data-mobile-focus]')].map(el=>({
        action:el.dataset.mobileFocus,...r(el)})),viewport:{w:innerWidth,h:innerHeight}};
  });
  ok(focusPresentation.screen&&focusPresentation.screen.top<=1&&
      focusPresentation.screen.height>=880&&focusPresentation.screen.width<=412&&
      focusPresentation.ring?.width>=175&&focusPresentation.close?.width>=44&&
      Math.abs((focusPresentation.ring.left+focusPresentation.ring.right)/2-
        (focusPresentation.screen.left+focusPresentation.screen.right)/2)<=6&&
      focusPresentation.presets.length===3&&focusPresentation.presets.every(x=>x.height>=48&&x.width>=44)&&
      focusPresentation.presetColumns===3&&focusPresentation.presets.every(x=>x.left>=focusPresentation.screen.left&&x.right<=focusPresentation.screen.right)&&
      focusPresentation.presets.every(x=>Math.abs(x.top-focusPresentation.presets[0].top)<2),
    'Focus is not a full-viewport, touch-first Android workspace: '+JSON.stringify(focusPresentation));
  const polishedFocus=await page.evaluate(()=>{
    const sheet=document.getElementById('mlv-android-focus-sheet');
    return {
      title:document.getElementById('mlv-android-focus-heading')?.textContent?.trim(),
      phase:document.getElementById('mlv-focus-session-meta')?.textContent,
      sessionStatus:document.getElementById('mlv-focus-session-state')?.textContent,
      lockLabel:sheet?.querySelector('.mlv-focus-notification-copy strong')?.textContent,
      clock:document.getElementById('mlv-android-focus-time')?.textContent,
      endTime:document.getElementById('mlv-focus-end-time')?.textContent,
      width:sheet?.scrollWidth,
      viewport:window.innerWidth
    };
  });
  ok(polishedFocus.title==='Pomodoro'&&
    /WORK SESSION/.test(polishedFocus.phase||'')&&
    polishedFocus.sessionStatus==='READY'&&
    polishedFocus.lockLabel==='Lock-screen countdown'&&
    /^\d{2}:\d{2}$/.test(polishedFocus.clock||'')&&
    polishedFocus.width<=polishedFocus.viewport+1,
    'Professional Pomodoro viewport/status/lock-screen controls regressed: '+
    JSON.stringify(polishedFocus));
  // Immersive Focus must use a real existing app image. It may darken or
  // blur it, but cannot replace the wallpaper with a generic opaque blue.
  const existingWallpaper=await page.evaluate(()=>{
    const overlay=document.getElementById('mlv-android-focus-overlay');
    const previous=document.body.style.backgroundImage;
    document.body.style.backgroundImage='url("assets/michels_life_app_icon.svg")';
    window.MichelsLifeFocusImmersive?.applyWallpaper?.(overlay);
    const result={
      sharedModule:!!window.MichelsLifeFocusImmersive?.wallpaper,
      value:overlay?.style.getPropertyValue('--mlv-focus-wallpaper'),
      paint:getComputedStyle(overlay).backgroundImage,
      fullscreen:overlay?.getBoundingClientRect().height>=window.innerHeight-2
    };
    document.body.style.backgroundImage=previous;
    return result;
  });
  ok(existingWallpaper.sharedModule&&existingWallpaper.value?.includes('url(')&&
    existingWallpaper.paint?.includes('url(')&&existingWallpaper.fullscreen,
    'Android Focus must reveal an existing selected image in a fullscreen layer: '+
    JSON.stringify(existingWallpaper));
  await page.screenshot({path:screenshot.endsWith('.png')?screenshot.slice(0,-4)+'-focus-mobile.png':screenshot+'-focus-mobile.png'});
  const focusStart=await page.evaluate(()=>({
    sharedReady:!!window.FocusStoryV30162?.focusState,
    time:document.getElementById('mlv-android-focus-time')?.textContent,
    status:window.FocusStoryV30162?.focusState?.().status,
    hasDuplicateStore:window.MichelsLifeMobileExperience?.focusState!==undefined
  }));
  ok(focusStart.sharedReady&&focusStart.time?.includes(':')&&focusStart.status==='ready'&&!focusStart.hasDuplicateStore,
    'Mobile Focus must use existing shared Pomodoro state: '+JSON.stringify(focusStart));
  await page.locator('#mlv-android-focus-overlay [data-mobile-focus="toggle"]').click();
  await page.waitForFunction(()=>window.FocusStoryV30162?.focusState?.().status==='running');
  ok(await page.evaluate(()=>document.getElementById('mlv-focus-session-state')?.textContent==='IN PROGRESS'&&
     /^Ends at /.test(document.getElementById('mlv-focus-end-time')?.textContent||'')),
     'Running Pomodoro no longer shows current phase and estimated finish time');
  const startedFocus=await page.evaluate(()=>({
    deadline:window.FocusStoryV30162.focusState().deadlineAt,
    status:window.FocusStoryV30162.focusState().status,
    stored:JSON.parse(localStorage.getItem('vida_rpg_personal_progress_v2')||'{}').v30162FocusTimer?.status
  }));
  ok(Number(startedFocus.deadline)>Date.now()&&startedFocus.stored==='running',
    'Android Focus did not start/persist authoritative desktop timer: '+JSON.stringify(startedFocus));
  const nativeStarted=await page.evaluate(()=>window.__mlvFocusNativeCalls.slice());
  ok(nativeStarted.some(x=>x.kind==='permission')&&
      nativeStarted.some(x=>x.kind==='sync'&&x.status==='running'&&x.deadlineAt>Date.now()),
    'Starting Focus did not synchronize a native Android alarm after explicit notification consent: '+
    JSON.stringify(nativeStarted));
  await page.locator('#mlv-android-focus-overlay [data-mobile-focus="toggle"]').click();
  await page.waitForFunction(()=>window.FocusStoryV30162?.focusState?.().status==='paused');
  const pausedFocus=await page.evaluate(()=>({
    status:window.FocusStoryV30162.focusState().status,
    stored:JSON.parse(localStorage.getItem('vida_rpg_personal_progress_v2')||'{}').v30162FocusTimer?.status,
    remaining:window.FocusStoryV30162.remaining()
  }));
  ok(pausedFocus.stored==='paused'&&pausedFocus.remaining>0,
    'Android Focus did not pause/persist the shared timer: '+JSON.stringify(pausedFocus));
  const nativePaused=await page.evaluate(()=>window.__mlvFocusNativeCalls.slice());
  ok(nativePaused.some(x=>x.kind==='sync'&&x.status==='paused'&&x.deadlineAt===0),
    'Pausing Focus did not revoke Android background alarm: '+JSON.stringify(nativePaused));
  ok(await page.evaluate(()=>window.__mlvAndroidHandleBack?.()),'Android Back did not close Focus sheet');
  ok(await page.evaluate(()=>document.getElementById('mlv-android-focus-overlay').hidden),
    'Mobile Focus remained over content after system Back');

  // The session must survive closing the workspace and remain one tap away
  // from every section. Its controls call the SAME FocusStory business API.
  const miniAfterBack=await page.evaluate(()=>{
    const mini=document.getElementById('mlv-android-mini-focus');
    const bottom=document.getElementById('mlv-android-bottom-nav');
    const a=mini?.getBoundingClientRect(),b=bottom?.getBoundingClientRect();
    return {visible:!!mini&&!mini.hidden,top:a?.top,bottom:a?.bottom,navTop:b?.top,
      remaining:mini?.querySelector('#mlv-android-mini-time')?.textContent||'',
      control:mini?.querySelector('.mlv-mini-toggle')?.textContent||''};
  });
  ok(miniAfterBack.visible&&miniAfterBack.bottom<=miniAfterBack.navTop-2&&
      miniAfterBack.remaining.includes(':')&&miniAfterBack.control==='Resume',
    'Paused Focus timer is not persistent, or hides mobile navigation: '+JSON.stringify(miniAfterBack));
  // Both persistent quick controls must have independent hit targets;
  // previous floating Alarms launcher covered the mini timer Resume.
  const collision=await page.evaluate(()=>{
    const mini=document.getElementById('mlv-android-mini-focus');
    const alarm=document.getElementById('mlv-alarm-launcher');
    const resume=mini?.querySelector('.mlv-mini-toggle');
    if(!mini||!alarm||!resume)return {missing:true};
    const a=alarm.getBoundingClientRect(),m=mini.getBoundingClientRect(),r=resume.getBoundingClientRect();
    const hit=document.elementFromPoint(r.left+r.width/2,r.top+r.height/2);
    const alarmHit=document.elementFromPoint(a.left+a.width/2,a.top+a.height/2);
    return {docked:alarm.parentElement?.id==='mlv-android-topbar',gap:m.top-a.bottom,resumeHit:resume.contains(hit),alarmHit:alarm.contains(alarmHit)};
  });
  ok(!collision.missing&&collision.docked&&collision.gap>=5&&collision.resumeHit&&collision.alarmHit,
    'Alarm launcher and Focus mini controls must not overlap: '+JSON.stringify(collision));
  await page.locator('#mlv-android-mini-focus .mlv-mini-toggle').click();
  await page.waitForFunction(()=>window.FocusStoryV30162?.focusState?.().status==='running');
  await page.locator('#mlv-android-mini-focus .mlv-mini-toggle').click();
  await page.waitForFunction(()=>window.FocusStoryV30162?.focusState?.().status==='paused');
  await page.locator('#mlv-android-bottom-nav [data-mobile-tab="missions"]').click();
  await page.waitForFunction(()=>
    !!document.getElementById('tab-missions') && (
      document.querySelector('#v30171PrimaryNav [data-tab="missions"]')?.classList.contains('active') ||
      document.querySelector('#v30171PrimaryNav [data-tab="missions"]')?.getAttribute('aria-current')==='page'
    ),null,{timeout:5000});
  ok(await page.evaluate(()=>document.querySelector('#mlv-android-bottom-nav [data-mobile-tab="missions"]')?.getAttribute('aria-current')==='page'),
    'Mobile nav did not reflect Missions selection');


  const miniOnMissions=await page.evaluate(()=>{
    const mini=document.getElementById('mlv-android-mini-focus');
    return {visible:!!mini&&!mini.hidden,remaining:mini?.querySelector('#mlv-android-mini-time')?.textContent||'',
      activeTab:document.body.dataset.mlvAndroidTab||''};
  });
  ok(miniOnMissions.visible&&miniOnMissions.remaining.includes(':'),
    'Focus mini-timer disappeared after navigating to Missions: '+JSON.stringify(miniOnMissions));
  // Regression from real Galaxy screenshots: an open drawer must not steal
  // Today/Missions taps from the fixed bottom bar while Focus is minimized.
  await page.locator('#mlv-android-menu-button').click();
  await page.waitForFunction(()=>document.body.classList.contains('mlv-android-nav-open'));
  await page.locator('#mlv-android-bottom-nav [data-mobile-tab="dashboard"]').click();
  await page.waitForSelector('#tab-dashboard.active',{state:'visible',timeout:12000});
  const todayNavState=await page.evaluate(()=>({
    active:window.state?.activeTab||'',
    section:document.querySelector('#tab-dashboard.active')?.id||'',
    drawerOpen:document.body.classList.contains('mlv-android-nav-open'),
    nav:document.querySelector('#mlv-android-bottom-nav [data-mobile-tab="dashboard"]')?.getAttribute('aria-current'),
    overlay:document.querySelector('#mlv-android-focus-overlay')?.hidden,
    visible:document.querySelector('#tab-dashboard.active')?.getBoundingClientRect().height||0,
    panelTransform:document.querySelector('#v30171Sidebar')?.style.transform
  }));
  ok(todayNavState.section==='tab-dashboard'&&todayNavState.nav==='page'&&
     !todayNavState.drawerOpen&&todayNavState.visible>40,
    'Today is still blocked by the open sidebar after Pomodoro minimizes: '+JSON.stringify(todayNavState));
  await page.locator('#mlv-android-bottom-nav [data-mobile-tab="missions"]').click();
  await page.waitForSelector('#tab-missions.active',{state:'visible',timeout:12000});
  const missionsNavState=await page.evaluate(()=>({
    section:document.querySelector('#tab-missions.active')?.id||'',
    height:document.querySelector('#tab-missions.active')?.getBoundingClientRect().height||0,
    nav:document.querySelector('#mlv-android-bottom-nav [data-mobile-tab="missions"]')?.getAttribute('aria-current'),
    drawerOpen:document.body.classList.contains('mlv-android-nav-open'),
    topbar:document.getElementById('mlv-android-section-title')?.textContent,
    legacyState:window.state?.activeTab||null
  }));
  ok(missionsNavState.section==='tab-missions'&&missionsNavState.height>40&&
     missionsNavState.nav==='page'&&!missionsNavState.drawerOpen,
    'Missions did not open from the bottom bar after Today: '+JSON.stringify(missionsNavState));

  const nativeAfterMini=await page.evaluate(()=>{
    const calls=window.__mlvFocusNativeCalls.slice();
    window.MichelsLifeAndroid=window.__mlvPreviousNativeBridge;
    return calls;
  });
  ok(nativeAfterMini.filter(x=>x.kind==='sync'&&x.status==='running').length>=2,
    'Resuming from the persistent mini-timer did not re-arm Android native alarm: '+
    JSON.stringify(nativeAfterMini));
  // New phase contract: a Break begins immersive even after Work was
  // minimized, but minimizing Break must let Missions remain interactive.
  const breakImmersion=await page.evaluate(()=>{
    const api=window.FocusStoryV30162,mobile=window.MichelsLifeMobileExperience;
    api.skipFocus?.(); // work paused -> ready break (canonical engine)
    api.startFocus?.();
    mobile.updateFocus?.();
    const state=api.focusState?.();
    return {mode:state?.mode,status:state?.status,
      fullscreen:!document.getElementById('mlv-android-focus-overlay')?.hidden,
      phase:document.getElementById('mlv-android-focus-phase')?.textContent};
  });
  ok(breakImmersion.mode==='break'&&breakImmersion.status==='running'&&
    breakImmersion.fullscreen,
    'New Break phase did not take over the mobile app: '+JSON.stringify(breakImmersion));
  await page.locator('#mlv-android-focus-overlay [data-mobile-focus="close"]').click();
  await page.waitForSelector('#mlv-android-focus-overlay:not([hidden])',{state:'hidden'});
  await page.evaluate(()=>{
    window.FocusStoryV30162?.pauseFocus?.();
    window.MichelsLifeMobileExperience?.updateFocus?.();
  });
  ok(await page.evaluate(()=>document.getElementById('mlv-android-focus-overlay').hidden&&
    !document.getElementById('mlv-android-mini-focus').hidden),
    'Minimized Break did not preserve a navigable mini timer');

  // Real touch-first Quick Capture: the phone header action must work from
  // Missions and must reuse shared mission and Journal engines.
  await page.waitForSelector('#mlv-android-capture-button',{state:'visible'});
  const captureButton=await page.evaluate(()=>{
    const r=document.getElementById('mlv-android-capture-button')?.getBoundingClientRect();
    const title=document.querySelector('#mlv-android-section-title')?.getBoundingClientRect();
    return {button:r?{left:r.left,right:r.right,top:r.top,bottom:r.bottom,width:r.width,height:r.height}:null,
      title:title?{left:title.left,right:title.right}:null};
  });
  ok(captureButton.button&&captureButton.button.width>=42&&captureButton.button.height>=42&&
    captureButton.button.right<=412&&captureButton.button.top>=0&&
    captureButton.title?.right<=captureButton.button.left+2,
    'Android Quick Capture header overlaps page title or misses touch-safe bounds: '+JSON.stringify(captureButton));
  await page.locator('#mlv-android-capture-button').click();
  await page.waitForSelector('[data-mlv216-qc]:not([hidden])',{state:'visible'});
  const captureSheet=await page.evaluate(()=>{
    const root=document.querySelector('[data-mlv216-qc]:not([hidden])');
    const card=root?.querySelector('.mlv216-qc-card');
    const input=root?.querySelector('[data-mlv216-qc-input]');
    const save=root?.querySelector('[data-mlv216-qc-save]');
    const r=el=>{const b=el?.getBoundingClientRect();return b?{top:b.top,bottom:b.bottom,left:b.left,right:b.right,height:b.height,width:b.width}:null};
    return {card:r(card),save:r(save),input:r(input),fontSize:input?parseFloat(getComputedStyle(input).fontSize):0};
  });
  ok(captureSheet.card&&captureSheet.card.top>=0&&captureSheet.card.bottom<=916&&
    captureSheet.card.width<=412&&captureSheet.save?.bottom<=916&&
    captureSheet.input?.height>=45&&captureSheet.fontSize>=16,
    'Mobile Quick Capture is a clipped desktop modal rather than keyboard-safe bottom sheet: '+JSON.stringify(captureSheet));
  ok(await page.evaluate(()=>window.__mlvAndroidHandleBack?.()),
    'Android system Back did not consume open Quick Capture');
  ok(await page.evaluate(()=>document.querySelector('[data-mlv216-qc]')?.hidden),
    'Quick Capture remained open after native system Back');
  await page.locator('#mlv-android-capture-button').click();
  await page.locator('[data-mlv216-qc] [data-mlv216-qc-type]').selectOption('mission');
  await page.locator('[data-mlv216-qc] [data-mlv216-qc-input]').fill('Android quick capture parity mission');
  await page.locator('[data-mlv216-qc] [data-mlv216-qc-save]').click();
  await page.waitForFunction(()=>{
    const state=JSON.parse(localStorage.getItem('vida_rpg_personal_progress_v2')||'{}');
    return state.missions?.some(m=>m.name==='Android quick capture parity mission');
  },null,{timeout:6000});
  ok(await page.evaluate(()=>document.querySelector('[data-mlv216-qc]')?.hidden),
    'Quick Capture did not close after saving the shared mission');
  await page.locator('#mlv-android-capture-button').click();
  await page.locator('[data-mlv216-qc] [data-mlv216-qc-type]').selectOption('journal');
  await page.locator('[data-mlv216-qc] [data-mlv216-qc-input]').fill('Android quick capture parity journal note');
  await page.locator('[data-mlv216-qc] [data-mlv216-qc-save]').click();
  await page.waitForFunction(()=>{
    const d=new Date(),two=n=>String(n).padStart(2,'0');
    const today=d.getFullYear()+'-'+two(d.getMonth()+1)+'-'+two(d.getDate());
    const api=window.JournalV30189||window.JournalV30188||window.JournalV30184;
    return String(api?.entry?.(today)?.body||'').includes('Android quick capture parity journal note');
  },null,{timeout:6000});
  ok(await page.evaluate(()=>document.querySelector('[data-mlv216-qc]')?.hidden),
    'Quick Capture did not close after writing to the canonical Journal');
  await page.screenshot({path:screenshot.endsWith('.png')?screenshot.slice(0,-4)+'-mobile-shell.png':screenshot+'-mobile-shell.png'});


  // Dedicated Android sections must preserve the canonical desktop renderers
  // while fitting real 412px portrait geometry and their touch controls.
  await page.evaluate(()=>window.__mlvAndroidFastRoute?.('missions'));
  await page.waitForFunction(()=>!!document.querySelector('#main .v132-mission'),null,{timeout:7000});
  const mobileMission=await page.evaluate(()=>{
    const card=document.querySelector('#main .v132-mission');
    const check=card?.querySelector('.v132-check');
    const actions=card?.querySelector('.v132-mission-actions');
    const rect=e=>{const x=e?.getBoundingClientRect();return x?{left:x.left,top:x.top,width:x.width,height:x.height,right:x.right}:null};
    return {card:rect(card),check:rect(check),actions:rect(actions)};
  });
  ok(mobileMission.card?.width<=412&&mobileMission.check?.width>=44&&mobileMission.check?.height>=44
    &&mobileMission.check?.left>=mobileMission.card.left&&mobileMission.check?.right<=mobileMission.card.right,
    'Android Missions retains cramped desktop completion controls: '+JSON.stringify(mobileMission));
  await page.evaluate(()=>window.__mlvAndroidFastRoute?.('calendar'));
  await page.waitForFunction(()=>document.querySelector('#main .v30135-grid')?.children.length>=7,null,{timeout:10000});
  const mobileCalendar=await page.evaluate(()=>{
    const grid=document.querySelector('#main .v30135-grid');
    const day=grid?.querySelector('.v30135-day');
    const rect=e=>{const x=e?.getBoundingClientRect();return x?{left:x.left,top:x.top,right:x.right,width:x.width,height:x.height}:null};
    const columns=getComputedStyle(grid).gridTemplateColumns.trim().split(/\s+/);
    return {grid:rect(grid),day:rect(day),columns,overflow:document.documentElement.scrollWidth-innerWidth};
  });
  ok(mobileCalendar.grid?.width<=412&&mobileCalendar.columns.length===7
    &&mobileCalendar.day?.height>=60&&mobileCalendar.day?.width>=28
    &&mobileCalendar.overflow<=2,
    'Android Calendar still uses a sideways desktop grid: '+JSON.stringify(mobileCalendar));
  await page.screenshot({path:screenshot.endsWith('.png')?screenshot.slice(0,-4)+'-mobile-calendar.png':screenshot+'-mobile-calendar.png'});
  // Phone Calendar MUST navigate a real selected date and view, not merely
  // fit seven static desktop columns. Exercise the canonical month/agenda
  // settings and actual day click at two touch-screen widths.
  for(const width of [412,360]){
    await page.setViewportSize({width,height:915});
    await page.evaluate(()=>window.__mlvAndroidFastRoute?.('calendar'));
    await page.waitForSelector('#tab-calendar .v30135-day[data-date]',{state:'visible'});
    const cell=page.locator('#tab-calendar .v30135-day[data-date]').nth(5);
    const date=await cell.getAttribute('data-date');
    const before=await cell.boundingBox();
    ok(!!date&&before&&before.width>=30&&before.height>=44,
      'Calendar phone day is not a usable tap target: '+JSON.stringify({width,date,before}));
    await cell.click();
    const dayProbe=await page.evaluate(date=>({
      clickedDate:date,selectedSetting:JSON.parse(localStorage.getItem('vida_rpg_personal_progress_v2')||'{}')?.settings?.v30135CalendarSelected,
      activeTab:window.state?.activeTab,
      bodyTab:document.body.dataset.mlvAndroidTab,
      selectedCells:[...document.querySelectorAll('#tab-calendar .v30135-day.selected')]
        .map(el=>el.dataset.date),
      monthVisible:!!document.querySelector('#tab-calendar .v30135-grid'),
      activeContainer:document.querySelector('#main > .tab.active')?.id
    }),date);
    console.log('ANDROID_CALENDAR_DAY_TAP '+JSON.stringify({width,...dayProbe}));
    await page.waitForFunction(date=>{
      return JSON.parse(localStorage.getItem('vida_rpg_personal_progress_v2')||'{}')?.settings?.v30135CalendarSelected===date &&
        !!document.querySelector('#tab-calendar .v30135-day.selected[data-date="'+date+'"]');
    },date,{timeout:7000});
    await page.locator('#tab-calendar [data-v30135-cal="view"][data-view="agenda"]').click();
    await page.waitForFunction(()=>JSON.parse(localStorage.getItem('vida_rpg_personal_progress_v2')||'{}')?.settings?.v30135CalendarView==='agenda'&&
      !!document.querySelector('#tab-calendar .v30135-agenda'),null,{timeout:7000});
    await page.locator('#tab-calendar [data-v30135-cal="view"][data-view="month"]').click();
    await page.waitForFunction(()=>JSON.parse(localStorage.getItem('vida_rpg_personal_progress_v2')||'{}')?.settings?.v30135CalendarView==='month'&&
      !!document.querySelector('#tab-calendar .v30135-grid'),null,{timeout:7000});
    const selected=await page.evaluate(date=>({
      expected:date,selected:JSON.parse(localStorage.getItem('vida_rpg_personal_progress_v2')||'{}').settings?.v30135CalendarSelected,
      marked:!!document.querySelector('#tab-calendar .v30135-day.selected[data-date="'+date+'"]'),
      documentWidth:document.documentElement.scrollWidth,viewport:innerWidth
    }),date);
    ok(selected.marked&&selected.selected===date&&
      selected.documentWidth<=width+3,
      'Calendar lost selected day when switching Month/Agenda: '+JSON.stringify(selected));
  }
  await page.setViewportSize({width:412,height:915});

  await page.evaluate(()=>window.__mlvAndroidFastRoute?.('journal'));
  await page.waitForSelector('#main #mlv184JournalBody',{state:'visible',timeout:9000});
  const mobileJournal=await page.evaluate(()=>{
    const sheet=document.querySelector('#main .mlv184-journal-sheet');
    const editor=document.querySelector('#main #mlv184JournalBody');
    const history=document.querySelector('#main .mlv184-journal-history');
    const rect=e=>{const x=e?.getBoundingClientRect();return x?{left:x.left,top:x.top,right:x.right,width:x.width,height:x.height}:null};
    return {sheet:rect(sheet),editor:rect(editor),history:rect(history),
      editorFont:getComputedStyle(editor).fontSize,overflow:document.documentElement.scrollWidth-innerWidth};
  });
  ok(mobileJournal.sheet?.width<=412&&mobileJournal.editor?.width<=412
    &&parseFloat(mobileJournal.editorFont)>=16&&mobileJournal.editor?.height>=150
    &&mobileJournal.overflow<=2,
    'Android Journal editor is still a clipped desktop column: '+JSON.stringify(mobileJournal));
  await page.screenshot({path:screenshot.endsWith('.png')?screenshot.slice(0,-4)+'-mobile-journal.png':screenshot+'-mobile-journal.png'});

  await page.evaluate(()=>window.__mlvAndroidFastRoute?.('dashboard'));
  await page.waitForFunction(
    ()=>!!document.getElementById('tab-dashboard') && (
      document.querySelector('#v30171PrimaryNav [data-tab="dashboard"]')?.classList.contains('active') ||
      document.querySelector('#v30171PrimaryNav [data-tab="dashboard"]')?.getAttribute('aria-current')==='page' ||
      document.getElementById('mlv-android-section-title')?.textContent?.trim()==='Dashboard'
    ),
    null,{timeout:5000}
  );

  console.log('ANDROID_GEOMETRY '+JSON.stringify({initial,drawerOpen,missionGeometry,settingsSwitch}));

  const cdp=await context.newCDPSession(page);
  async function touchSwipe(x1,y1,x2,y2){
    await cdp.send('Input.dispatchTouchEvent',{
      type:'touchStart',
      touchPoints:[{x:x1,y:y1,radiusX:2,radiusY:2,force:1,id:1}]
    });
    await page.waitForTimeout(30);
    await cdp.send('Input.dispatchTouchEvent',{
      type:'touchMove',
      touchPoints:[{x:(x1+x2)/2,y:(y1+y2)/2,radiusX:2,radiusY:2,force:1,id:1}]
    });
    await page.waitForTimeout(30);
    await cdp.send('Input.dispatchTouchEvent',{
      type:'touchMove',
      touchPoints:[{x:x2,y:y2,radiusX:2,radiusY:2,force:1,id:1}]
    });
    await page.waitForTimeout(20);
    await cdp.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});
    await page.waitForTimeout(320);
  }

  // Find a genuinely non-interactive point before swiping.
  // Inputs/buttons intentionally keep their own gestures and must never trigger section navigation.
  const swipePoint=await page.evaluate(()=>{
    const blocked=el=>!!el?.closest?.('button,a,input,select,textarea,label,[contenteditable="true"],.modal,.v132-actions,.actions,.v134-ach-filter,.v140-cat-shortcuts,.v140-library-toggle,[data-horizontal-scroll],.tabs');
    const x=window.innerWidth-22;
    for(let y=136;y<Math.min(window.innerHeight-120,760);y+=18){
      const el=document.elementFromPoint(x,y);
      if(el&&!blocked(el))return {x,y,tag:el.tagName,cls:String(el.className||'')};
    }
    return {x,y:136,tag:'fallback',cls:''};
  });
  await touchSwipe(swipePoint.x,swipePoint.y,110,swipePoint.y);
  try{
    await page.waitForFunction(
      ()=>document.querySelector('#v30171PrimaryNav [data-tab="missions"]')?.classList.contains('active') ||
          document.querySelector('#v30171PrimaryNav [data-tab="missions"]')?.getAttribute('aria-current')==='page',
      null,{timeout:5000}
    );
  }catch(error){
    const debug=await page.evaluate(()=>({
      gesture:window.__mlvAndroidGestureDebug||null,
      active:document.querySelector('#v30171PrimaryNav [aria-current="page"]')?.dataset?.tab||
             document.querySelector('#v30171PrimaryNav .active[data-tab]')?.dataset?.tab||'',
      targetAtStart:(()=>{const el=document.elementFromPoint(swipePoint.x,swipePoint.y);return el?{tag:el.tagName,cls:String(el.className||''),text:String(el.textContent||'').trim().slice(0,120)}:null})(),
      swipePoint
    }));
    throw new Error('Swipe did not navigate to Missions: '+JSON.stringify(debug));
  }
  const swipeState=await page.evaluate(()=>({
    active:document.querySelector('#v30171PrimaryNav [aria-current="page"]')?.dataset?.tab||
           document.querySelector('#v30171PrimaryNav .active[data-tab]')?.dataset?.tab||'',
    title:document.getElementById('mlv-android-section-title')?.textContent?.trim()||''
  }));
  ok(swipeState.active==='missions','Left swipe did not move to Missions: '+JSON.stringify(swipeState));

  await touchSwipe(5,720,105,720);
  ok(await page.evaluate(()=>document.body.classList.contains('mlv-android-nav-open')),'Left-edge swipe did not open drawer');
  await touchSwipe(300,720,120,720);
  ok(!(await page.evaluate(()=>document.body.classList.contains('mlv-android-nav-open'))),'Swipe-left did not close open drawer');

  const beforeFrame=await page.evaluate(()=>Number(document.getElementById('v30146Canvas')?.dataset?.frame||0));
  await sleep(260);
  const afterFrame=await page.evaluate(()=>Number(document.getElementById('v30146Canvas')?.dataset?.frame||0));
  if(beforeFrame>0)ok(afterFrame>beforeFrame,'Seasonal animation stalled in Android mobile viewport: '+JSON.stringify({beforeFrame,afterFrame}));

  const freshContext=await browser.newContext({
    viewport:{width:412,height:915},
    screen:{width:412,height:915},
    deviceScaleFactor:2.625,
    isMobile:true,
    hasTouch:true
  });
  const fresh=await freshContext.newPage();
  await fresh.addInitScript(()=>{
    try{
      localStorage.removeItem('vida_rpg_personal_progress_v2');
      localStorage.removeItem('michelsLife.onboarding.v30200');
      localStorage.setItem('michelsLife.language.v1','en');
    }catch(_){}
    window.__MICHELSLIFE_INSTALL_LANGUAGE__='en';
    window.MichelsLifeAndroid={postMessage(){}};
    // Temporary regression diagnostics: capture the source of unintended
    // palette writes, including JS stacks, without changing app behavior.
    window.__mlPaletteWrites=[];
    const nativeSet=CSSStyleDeclaration.prototype.setProperty;
    CSSStyleDeclaration.prototype.setProperty=function(k,v,p){
      if(k==='--accent'){
        const w=window.__mlPaletteWrites;
        if(w&&w.length<300)w.push({value:String(v),stack:String(new Error().stack).split(/\n/).slice(1,9).join(' | ')});
      }
      return nativeSet.call(this,k,v,p);
    };
  });
  await fresh.goto(url,{waitUntil:'domcontentloaded',timeout:60000});
  await fresh.waitForSelector('#mlv200Onboarding',{state:'visible',timeout:60000});
  await fresh.waitForTimeout(350);
  // Focus checkboxes live on onboarding step 2, not the initial name/theme step.
  if(!(await fresh.locator('#mlv200Onboarding .mlv200-focus input[type="checkbox"]').count())){
    const next=fresh.locator('#mlv200Onboarding [data-mlv200-onboard="next"]');
    ok(await next.count(),'Fresh onboarding has no Continue button');
    await fresh.waitForTimeout(1600);
    const colorState=()=>fresh.evaluate(()=>{
      const tokens=['--accent','--ui-accent-rgb','--ui-panel-rgb','--ui-card-rgb','--ui-gold-rgb'];
      const get=(el)=>Object.fromEntries(tokens.map(k=>[k,getComputedStyle(el).getPropertyValue(k).trim()]));
      const card=document.querySelector('#mlv200Onboarding .mlv200-onboard-card');
      return {html:get(document.documentElement),body:get(document.body),card:card?get(card):null,
        cardBackground:card?getComputedStyle(card).backgroundImage:null,
        savedTheme:localStorage.getItem('michelsLifeTheme.v343')||'',
        chosenWorld:document.querySelector('[data-mlv200-theme].active')?.getAttribute('data-mlv200-theme')||null
      };
    });
    const colorsStep1=await colorState();
    await next.click();
    await fresh.waitForTimeout(900);
    const colorsStep2=await colorState();
    const paletteTrace=await fresh.evaluate(()=>({
      writes:(window.__mlPaletteWrites||[]).slice(-24),
      persisted:Object.fromEntries(['michelsLifeTheme.v3000','michelsLife.theme.v343','michelsLife.themePreset.v343','michelsLifeTheme.v343'].map(k=>[k,localStorage.getItem(k)])),
      settings:{onboardingRequired:window.state?.settings?.onboardingRequired,
        v3000Theme:window.state?.settings?.v3000Theme,
        v133Theme:window.state?.settings?.v133Theme}
    }));
    console.log('ANDROID_ONBOARD_THEME_STEP1_TO_STEP2',JSON.stringify({colorsStep1,colorsStep2,paletteTrace}));
    ok(JSON.stringify(colorsStep1.html)===JSON.stringify(colorsStep2.html)&&
       JSON.stringify(colorsStep1.body)===JSON.stringify(colorsStep2.body)&&
       JSON.stringify(colorsStep1.card)===JSON.stringify(colorsStep2.card)&&
       colorsStep1.cardBackground===colorsStep2.cardBackground,
       'Unexpected Android onboarding palette recolor on Continue: '+JSON.stringify({colorsStep1,colorsStep2}));
  }
  await fresh.waitForSelector('#mlv200Onboarding .mlv200-focus input[type="checkbox"]',{state:'visible',timeout:5000});
  const freshInstallOnboarding=await fresh.evaluate(()=>{
    const root=document.getElementById('mlv200Onboarding');
    const input=root?.querySelector('.mlv200-focus input[type="checkbox"]');
    const row=input?.closest('.mlv200-focus');
    const ir=input?.getBoundingClientRect(),rr=row?.getBoundingClientRect();
    const visible=!!(root&&root.getClientRects().length&&getComputedStyle(root).display!=='none');
    return {visible,checkbox:ir?{width:ir.width,height:ir.height}:null,row:rr?{width:rr.width,height:rr.height}:null};
  });
  ok(freshInstallOnboarding.visible,'Fresh-install onboarding disappeared before focus step');
  ok(freshInstallOnboarding.checkbox&&freshInstallOnboarding.checkbox.width<=24&&freshInstallOnboarding.checkbox.height<=24,'Fresh-install onboarding checkbox is oversized: '+JSON.stringify(freshInstallOnboarding));
  ok(freshInstallOnboarding.row&&freshInstallOnboarding.row.height<=64,'Fresh-install onboarding row is too tall: '+JSON.stringify(freshInstallOnboarding));

  // Regression: actual phone screenshot showed bottom Continue under Android's
  // navigation overlay and the permanent app topbar bleeding through the wizard.
  // Test hit-testing and progression, not mere presence of an enabled button.
  await fresh.waitForFunction(()=>!!document.querySelector('#mlv200Onboarding .mlv-android-onboard-scroll'),null,{timeout:5000});
  const onboardingActionGeometry=await fresh.evaluate(()=>{
    const root=document.querySelector('#mlv200Onboarding');
    const card=root?.querySelector('.mlv200-onboard-card');
    const scroll=root?.querySelector('.mlv-android-onboard-scroll');
    const actions=root?.querySelector('.mlv200-onboard-actions');
    const next=root?.querySelector('[data-mlv200-onboard="next"]');
    const header=document.getElementById('mlv-android-topbar');
    const rc=e=>{const x=e?.getBoundingClientRect();return x?{left:x.left,right:x.right,top:x.top,bottom:x.bottom,width:x.width,height:x.height}:null};
    const buttonRect=next?.getBoundingClientRect();
    const hit=buttonRect?document.elementFromPoint(buttonRect.left+buttonRect.width/2,buttonRect.top+buttonRect.height/2):null;
    const buttonStyle=next?getComputedStyle(next):null;
    return {viewport:{width:innerWidth,height:innerHeight},root:rc(root),card:rc(card),scroll:rc(scroll),actions:rc(actions),next:rc(next),
      hitAction:!!hit?.closest('[data-mlv200-onboard="next"]'),hiddenByNativeChrome:header?getComputedStyle(header).visibility==='hidden':true,
      nextSelectable:buttonStyle?.userSelect!=='none'||buttonStyle?.webkitUserSelect!=='none',
      nextDisabled:!!next?.disabled,overflow:document.documentElement.scrollWidth-innerWidth};
  });
  ok(onboardingActionGeometry.scroll?.height>100,'Android onboarding lacks a bounded content scroller: '+JSON.stringify(onboardingActionGeometry));
  ok(onboardingActionGeometry.hiddenByNativeChrome,'Android app navigation obscures the onboarding wizard: '+JSON.stringify(onboardingActionGeometry));
  ok(onboardingActionGeometry.next&&!onboardingActionGeometry.nextDisabled,'Continue missing or disabled despite checked goals: '+JSON.stringify(onboardingActionGeometry));
  ok(onboardingActionGeometry.hitAction,'Continue is not the topmost touch target: '+JSON.stringify(onboardingActionGeometry));
  ok(!onboardingActionGeometry.nextSelectable,'Android Continue text can open the native selection toolbar and intercept a real tap: '+JSON.stringify(onboardingActionGeometry));
  ok(onboardingActionGeometry.next.bottom<=onboardingActionGeometry.viewport.height-35,'Continue is beneath Android navigation gesture area: '+JSON.stringify(onboardingActionGeometry));
  ok(onboardingActionGeometry.overflow<=2,'Onboarding introduced horizontal overflow: '+JSON.stringify(onboardingActionGeometry));

  const themeBeforeTap=await fresh.evaluate(()=>({
    palette:getComputedStyle(document.documentElement).getPropertyValue('--accent').trim(),
    stored:localStorage.getItem('michelsLifeTheme.v343')||'',
    background:document.body.className
  }));
  await fresh.locator('#mlv200Onboarding .mlv200-focus input[type="checkbox"]').nth(2).click();
  const themeAfterTap=await fresh.evaluate(()=>({
    palette:getComputedStyle(document.documentElement).getPropertyValue('--accent').trim(),
    stored:localStorage.getItem('michelsLifeTheme.v343')||'',
    background:document.body.className
  }));
  ok(JSON.stringify(themeBeforeTap)===JSON.stringify(themeAfterTap),
    'Choosing focus unexpectedly changed theme colors: '+JSON.stringify({themeBeforeTap,themeAfterTap}));
  await mkdir(dirname(screenshot),{recursive:true});
  await fresh.screenshot({path:screenshot.endsWith('.png')?screenshot.slice(0,-4)+'-onboarding-step2.png':screenshot+'-onboarding-step2.png'});

  await fresh.locator('#mlv200Onboarding [data-mlv200-onboard="next"]').click({timeout:5000});
  await fresh.waitForSelector('#mlv200Schedule',{state:'visible',timeout:5000});
  const finishGeometry=await fresh.evaluate(()=>{
    const btn=document.querySelector('#mlv200Onboarding [data-mlv200-onboard="finish"]');
    const b=btn?.getBoundingClientRect();
    const top=b?document.elementFromPoint(b.left+b.width/2,b.top+b.height/2):null;
    return {button:!!btn,disabled:!!btn?.disabled,touchable:!!top?.closest('[data-mlv200-onboard="finish"]'),
      bottom:b?.bottom,viewport:innerHeight};
  });
  ok(finishGeometry.button&&!finishGeometry.disabled&&finishGeometry.touchable&&finishGeometry.bottom<=finishGeometry.viewport-35,
    'Finish setup is still trapped beneath Android navigation: '+JSON.stringify(finishGeometry));
  await fresh.locator('#mlv200Onboarding [data-mlv200-onboard="finish"]').click({timeout:5000});
  await fresh.waitForFunction(()=>!document.getElementById('mlv200Onboarding'),null,{timeout:5000});
  ok(await fresh.evaluate(()=>localStorage.getItem('michelsLife.onboarding.v30200')==='done'),
    'Android onboarding did not persist completion after real Continue and Finish clicks');
  await freshContext.close();

  // PC-hosted Android emulator / landscape validation.
  // A wide WebView must keep the Android shell instead of reverting to the desktop layout.
  const wideContext=await browser.newContext({
    viewport:{width:1536,height:864},
    screen:{width:1536,height:864},
    deviceScaleFactor:1,
    isMobile:false,
    hasTouch:true
  });
  const wide=await wideContext.newPage();
  await wide.addInitScript(()=>{
    try{
      const existing={
        version:2,
        settings:{characterName:'Michel',onboardingRequired:false,onboardingCompletedAt:'2026-10-01T12:00:00.000Z'},
        xp:10,coins:0,totalCoinsEarned:0,activeTab:'dashboard',
        missions:[{id:'wide-mission',name:'Wide Android smoke mission',canonical:'wide android smoke mission',description:'',category:'physical',type:'daily',difficulty:'medium',xp:25,coins:0,priority:'media',days:[1,2,3,4,5],deadline:'',fixed:false,boss:false,archived:false,hidden:false,noSuggest:false,createdAt:'2026-01-01T12:00:00.000Z',completions:[]}],
        history:[],owned:[],equipped:{},achievements:[],goals:[],affirmations:[]
      };
      localStorage.setItem('vida_rpg_personal_progress_v2',JSON.stringify(existing));
      localStorage.setItem('michelsLife.onboarding.v30200','done');
      localStorage.setItem('michelsLife.language.v1','en');
    }catch(_){}
    window.__MICHELSLIFE_INSTALL_LANGUAGE__='en';
    window.MichelsLifeAndroid={postMessage(){}};
  });
  await wide.goto(url,{waitUntil:'domcontentloaded',timeout:60000});
  await wide.waitForFunction(
    ()=>document.documentElement.dataset.mlvPlatform==='android' &&
        document.getElementById('mlv-android-topbar') &&
        getComputedStyle(document.getElementById('mlv-android-topbar')).display!=='none' &&
        document.getElementById('v30171Sidebar'),
    null,{timeout:60000}
  );
  await wide.waitForTimeout(700);
  const wideState=await wide.evaluate(()=>{
    const rect=el=>{const r=el?.getBoundingClientRect();return r?{left:r.left,top:r.top,right:r.right,bottom:r.bottom,width:r.width,height:r.height}:null};
    const side=document.getElementById('v30171Sidebar');
    const top=document.getElementById('mlv-android-topbar');
    const main=document.getElementById('main');
    const oldTop=document.querySelector('.topbar');
    return {
      topbar:rect(top),topbarDisplay:getComputedStyle(top).display,
      sidebar:rect(side),sidebarPosition:getComputedStyle(side).position,
      main:rect(main),chapterStatus:rect(document.getElementById('v176StatusPanel')),
      mainMaxWidth:getComputedStyle(main).maxWidth,
      desktopTop:oldTop?getComputedStyle(oldTop).display:'',
      onboardingVisible:(()=>{const el=document.getElementById('mlv200Onboarding');return !!(el&&el.getClientRects().length&&getComputedStyle(el).display!=='none')})(),
      overflow:document.documentElement.scrollWidth-window.innerWidth
    };
  });
  ok(wideState.topbarDisplay!=='none','Wide Android emulator fell back to desktop UI: '+JSON.stringify(wideState));
  ok(wideState.desktopTop==='none','Desktop topbar is visible in wide Android emulator: '+JSON.stringify(wideState));
  ok(wideState.sidebarPosition==='fixed'&&wideState.sidebar&&wideState.sidebar.right<=8,'Wide Android drawer is not fixed/off-canvas: '+JSON.stringify(wideState));
  ok(wideState.main&&wideState.chapterStatus &&
    wideState.chapterStatus.top<100 &&
    wideState.main.top>=wideState.chapterStatus.bottom-3 &&
    wideState.main.top<=wideState.chapterStatus.bottom+26,
    'Wide Android main must follow the real cinematic Chapter without blank space: '+JSON.stringify(wideState));
  ok(wideState.main&&wideState.main.width<=1182,'Wide Android content is not bounded for emulator/landscape: '+JSON.stringify(wideState));
  ok(!wideState.onboardingVisible,'Existing profile onboarding appeared in wide Android emulator: '+JSON.stringify(wideState));
  ok(wideState.overflow<=2,'Wide Android emulator has horizontal overflow: '+JSON.stringify(wideState));

  await wide.evaluate(()=>window.__mlvAndroidFastRoute?.('settings'));
  await wide.waitForFunction(()=>window.__mlvAndroidLastSwitch?.tab==='settings',null,{timeout:5000});
  const wideSettingsSwitch=await wide.evaluate(()=>window.__mlvAndroidLastSwitch||null);
  ok(wideSettingsSwitch?.router==='android-render-main','Wide Android Settings did not use fast route: '+JSON.stringify(wideSettingsSwitch));
  ok(Number(wideSettingsSwitch?.elapsedMs||99999)<1000,'Wide Android Settings switch exceeded 1000 ms: '+JSON.stringify(wideSettingsSwitch));
  await wideContext.close();

  await mkdir(dirname(screenshot),{recursive:true});
  await page.screenshot({path:screenshot,fullPage:true});
  console.log(JSON.stringify({
    ok:true,
    viewport:{width:412,height:915},
    existingOnboardingProbe,
    freshInstallOnboarding,
    wideState,
    wideSettingsSwitch,
    initial,
    drawerOpen,
    missionGeometry,
    settingsSwitch,
    settingsAndroidState,
    actionDockState,
    arrowSwitch,
    swipeState,
    animation:{beforeFrame,afterFrame}
  },null,2));
}finally{
  await browser.close();
}
