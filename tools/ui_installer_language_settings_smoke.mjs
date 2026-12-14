import { chromium } from 'playwright';

const url=process.env.MLV_UI_URL||'http://127.0.0.1:4173';
function ok(v,m){if(!v)throw new Error(m)}

const browser=await chromium.launch({headless:true});
const page=await browser.newPage({viewport:{width:1500,height:980},deviceScaleFactor:1});

await page.addInitScript(()=>{
  try{
    // Simulate stale data only on the first document. sessionStorage survives
    // reloads, so later reloads can test whether a Settings choice really
    // persists instead of having the test overwrite it again.
    if(!sessionStorage.getItem('__mlvInstallerLanguageTestBootstrapped')){
      localStorage.setItem('michelsLife.language.v1','en');
      localStorage.removeItem('michelsLife.language.userOverrideBase.v1');
      localStorage.setItem('michelsLife.onboarding.v30200','done');
      sessionStorage.setItem('__mlvInstallerLanguageTestBootstrapped','1');
    }
  }catch(_){}
  try{
    // Match the installed Windows host on every document: installer explicitly
    // says Spanish while the browser/OS locale itself may still be English.
    window.__MICHELSLIFE_INSTALL_LANGUAGE__='es';
    Object.defineProperty(navigator,'language',{configurable:true,get:()=> 'en-US'});
    Object.defineProperty(navigator,'languages',{configurable:true,get:()=> ['en-US','en']});
  }catch(_){}
});

async function state(){
  return await page.evaluate(()=>({
    language:window.MichelsLifeI18n?.language,
    resolved:window.MichelsLifeI18n?.getLanguage?.(),
    htmlLang:document.documentElement.lang,
    stored:localStorage.getItem('michelsLife.language.v1'),
    overrideBase:localStorage.getItem('michelsLife.language.userOverrideBase.v1')
  }));
}

async function openGeneralSettings(){
  await page.waitForFunction(()=>window.LeftNavV30171&&window.MichelsLifeI18n,null,{timeout:60000});
  await page.evaluate(()=>window.LeftNavV30171.route('settings'));
  await page.waitForTimeout(450);
  const general=page.locator('[data-v30171-setting="general"]');
  if(await general.count())await general.first().click();
  await page.waitForFunction(()=>{
    return [...document.querySelectorAll('[data-mlv-language-choice]')].some(el=>{
      const cs=getComputedStyle(el),r=el.getBoundingClientRect();
      return cs.display!=='none'&&cs.visibility!=='hidden'&&r.width>0&&r.height>0;
    });
  },null,{timeout:20000});
}

async function chooseLanguage(value){
  await page.evaluate(value=>{
    const btn=[...document.querySelectorAll('[data-mlv-language-choice]')].find(el=>{
      const cs=getComputedStyle(el),r=el.getBoundingClientRect();
      return el.getAttribute('data-mlv-language-choice')===value &&
        cs.display!=='none'&&cs.visibility!=='hidden'&&r.width>0&&r.height>0;
    });
    if(!btn)throw new Error('visible language choice not found: '+value);
    btn.dispatchEvent(new PointerEvent('pointerdown',{
      bubbles:true,cancelable:true,pointerType:'mouse',isPrimary:true
    }));
  },value);
}


try{
  await page.goto(url,{waitUntil:'domcontentloaded',timeout:60000});
  await page.waitForFunction(()=>window.MichelsLifeI18n,null,{timeout:60000});
  await page.waitForTimeout(900);

  let s=await state();
  ok(s.language==='es'&&s.htmlLang==='es'&&s.stored==='es',
    'Spanish installer language did not override stale English localStorage: '+JSON.stringify(s));

  await openGeneralSettings();

  // Change using the actual Settings control, not the JS API.
  await chooseLanguage('en');
  await page.waitForTimeout(900);
  s=await state();
  ok(s.language==='en'&&s.htmlLang==='en'&&s.stored==='en'&&s.overrideBase==='es',
    'Settings selector did not persist English: '+JSON.stringify(s));

  // Reload: explicit Settings preference must win over installer language.
  await page.reload({waitUntil:'domcontentloaded'});
  await page.waitForFunction(()=>window.MichelsLifeI18n,null,{timeout:60000});
  await page.waitForTimeout(850);
  s=await state();
  ok(s.language==='en'&&s.htmlLang==='en',
    'Explicit English Settings preference did not survive reload: '+JSON.stringify(s));

  await openGeneralSettings();
  await chooseLanguage('es');
  await page.waitForTimeout(900);
  s=await state();
  ok(s.language==='es'&&s.htmlLang==='es'&&s.stored==='es'&&s.overrideBase==='es',
    'Settings selector rebounded instead of staying Spanish: '+JSON.stringify(s));

  const spanishTitle=await page.locator('[data-mlv-lang-title]').first().textContent();
  ok(/Idioma de la interfaz/i.test(spanishTitle||''),
    'Settings card did not visibly switch to Spanish: '+String(spanishTitle));

  // Reload again: Spanish selection must persist.
  await page.reload({waitUntil:'domcontentloaded'});
  await page.waitForFunction(()=>window.MichelsLifeI18n,null,{timeout:60000});
  await page.waitForTimeout(850);
  s=await state();
  ok(s.language==='es'&&s.htmlLang==='es',
    'Explicit Spanish Settings preference did not survive reload: '+JSON.stringify(s));

  // Reproduce a browser storage write failure without deleting any profile
  // state or mocking the actual Settings click. The native dispatch is
  // observed here; actual C# persistence is separately exercised by native QA.
  await openGeneralSettings();
  await page.evaluate(()=>{
    const original=Storage.prototype.setItem;
    window.__mlvLanguageWrites=[];
    window.__MLVDeviceLanguageChanged=(choice,base)=>{window.__mlvLanguageWrites.push({choice,base});return true;};
    Storage.prototype.setItem=function(key,value){
      if(key==='michelsLife.language.v1'||key==='michelsLife.language.userOverrideBase.v1')
        throw new DOMException('Synthetic language storage quota','QuotaExceededError');
      return original.call(this,key,value);
    };
    window.__mlvRestoreStorageWrite=()=>{Storage.prototype.setItem=original;};
  });
  try{
    await chooseLanguage('en');
    await page.waitForFunction(()=>window.MichelsLifeI18n.language==='en');
    s=await state();
    ok(s.htmlLang==='en'&&s.resolved==='en'&&s.stored==='es',
      'failed browser write reverted current explicit language: '+JSON.stringify(s));
    const writes=await page.evaluate(()=>window.__mlvLanguageWrites);
    ok(writes.some(x=>x.choice==='en'&&x.base==='es'),'native preference dispatch suppressed by browser write failure');
    await page.evaluate(()=>window.MichelsLifeI18n.applyInstalledLanguage('es'));
    s=await state();
    ok(s.language==='en'&&s.resolved==='en','same installer base discarded current explicit choice');
    // The user can retry the exact same choice once browser storage returns.
  }finally{await page.evaluate(()=>window.__mlvRestoreStorageWrite());}
  await chooseLanguage('en');
  await page.waitForFunction(()=>localStorage.getItem('michelsLife.language.v1')==='en');
  s=await state();
  ok(s.language==='en'&&s.overrideBase==='es','same-choice retry did not persist browser preference');
  await page.evaluate(()=>window.MichelsLifeI18n.applyInstalledLanguage('en'));
  await page.evaluate(()=>window.MichelsLifeI18n.applyInstalledLanguage('es'));
  s=await state();
  ok(s.language==='es'&&s.resolved==='es','installer round trip resurrected a stale session override');
  console.log('OK: installer language, native dispatch despite browser quota, explicit retry and installer epoch fence');
} finally {
  await browser.close();
}
