import {chromium} from 'playwright';

const url=process.env.MLV_UI_URL||'http://127.0.0.1:4173';
const browser=await chromium.launch({headless:true});
const testWindows=[{width:1450,height:920},{width:412,height:915},{width:360,height:740}];
const assert=(ok,reason)=>{if(!ok)throw new Error(reason)};

async function run(viewport){
  const page=await browser.newPage({viewport});
  const faults=[];
  page.on('pageerror',e=>faults.push(String(e?.message||e)));
  await page.addInitScript(()=>{
    localStorage.setItem('michelsLife.onboarding.v30200','done');
    localStorage.setItem('michelsLife.language.v1','es');
    window.__MICHELSLIFE_INSTALL_LANGUAGE__='es';
  });
  try{
    await page.goto(url,{waitUntil:'domcontentloaded',timeout:60000});
    await page.waitForFunction(()=>!!window.MLColorFloatingPreview&&!!window.LeftNavV30171,{timeout:60000});
    await page.evaluate(()=>window.LeftNavV30171.route('settings'));
    await page.waitForTimeout(700);
    const originalEdit=await page.evaluate(()=>{
      const color=document.querySelector('#tab-settings #v133TextColor, #tab-settings #v30168MainText');
      if(!color)return null;
      color.value='#d0ecf8';color.dispatchEvent(new Event('input',{bubbles:true}));
      return {value:color.value,applied:document.documentElement.style.getPropertyValue('--text').trim(),
        persisted:JSON.parse(localStorage.getItem('michelsLife.granadaColorPreview.v1')||'{}').text,
        pane:color.closest('[data-v30171-pane]')?.dataset.v30171Pane};
    });
    assert(originalEdit?.value==='#d0ecf8'&&originalEdit.applied==='#d0ecf8'&&originalEdit.persisted==='#d0ecf8','Nonfocused picker update lost: '+JSON.stringify(originalEdit));
    assert(!!originalEdit.pane,'Canonical picker is not assigned to a Settings pane');
    await page.locator('[data-v30171-setting="'+originalEdit.pane+'"]').click();
    const picker=page.locator('#tab-settings .v30171-settings-pane.active #v133TextColor:visible, #tab-settings .v30171-settings-pane.active #v30168MainText:visible').first();
    await picker.waitFor({state:'visible'});
    await picker.scrollIntoViewIfNeeded();
    await picker.evaluate(el=>{el.focus();el.value='#a1c5dd';el.dispatchEvent(new Event('input',{bubbles:true}));});
    const selected=await page.evaluate(()=>{
      const preview=document.querySelector('#ml-granada-color-floating-preview'),r=preview?.getBoundingClientRect();
      return {shown:preview?.style.display==='block',bounds:r&&{left:r.left,top:r.top,right:r.right,bottom:r.bottom},
        passThrough:preview&&getComputedStyle(preview).pointerEvents==='none',
        undo:preview?.querySelector('[data-ml-undo]')&&getComputedStyle(preview.querySelector('[data-ml-undo]')).pointerEvents==='auto',
        focus:!!preview?.querySelector('[data-ml-focus-title]'),alarm:!!preview?.querySelector('[data-ml-alarm-title]'),
        sidebar:!!preview?.querySelector('[data-ml-sidebar-active]')&&!!preview?.querySelector('[data-ml-sidebar-muted]')&&!!preview?.querySelector('[data-ml-sidebar-settings]'),
        color:window.ColorThemeV30184.current().text};
    });
    assert(selected.shown&&selected.focus&&selected.alarm&&selected.sidebar&&selected.color==='#a1c5dd','Visible preview missing or wrong color: '+JSON.stringify(selected));
    assert(selected.passThrough&&selected.undo,'Preview must be nonmodal while Undo remains interactive');
    assert(selected.bounds&&selected.bounds.left>=0&&selected.bounds.top>=0&&selected.bounds.right<=viewport.width&&selected.bounds.bottom<=viewport.height,'Preview clipped outside viewport');
    await page.locator('#ml-granada-undo-color').click();
    assert(await page.evaluate(()=>window.ColorThemeV30184.current().text)==='#d0ecf8','Actual Undo did not restore original color');
    await page.locator('[data-v30171-setting="general"]').click();
    const navigationProof=()=>page.evaluate(()=>({
      selected:window.LeftNavV30171.currentSetting?.(),
      active:[...document.querySelectorAll('#tab-settings [data-v30171-pane].active')].map(p=>p.dataset.v30171Pane),
      preview:document.querySelector('#ml-granada-color-floating-preview')?.style.display
    }));
    let navigated=await navigationProof();
    assert(navigated.selected==='general'&&navigated.active.join(',')==='general'&&navigated.preview==='none',
      'Preview trapped navigation or remained attached to hidden picker: '+JSON.stringify({viewport,navigated}));
    // Exercise rapid category changes, then wait beyond the previous 760ms
    // stale-key callbacks. Waiting is for a negative temporal assertion.
    await page.locator('[data-v30171-setting="google"]').click();
    await page.locator('[data-v30171-setting="colors"]').click();
    await page.locator('[data-v30171-setting="general"]').click();
    await page.waitForTimeout(1000);
    navigated=await navigationProof();
    assert(navigated.selected==='general'&&navigated.active.join(',')==='general'&&navigated.preview==='none',
      'A stale category callback reopened a previous pane: '+JSON.stringify({viewport,navigated}));
    await page.evaluate(()=>window.LeftNavV30171.route('dashboard'));
    await page.waitForTimeout(350);
    await page.evaluate(()=>window.LeftNavV30171.route('settings'));
    await page.waitForTimeout(450);
    assert(await page.evaluate(()=>document.documentElement.style.getPropertyValue('--text').trim()==='#d0ecf8'),
      'Navigation Settings → Dashboard → Settings lost chosen color');
    await page.reload({waitUntil:'domcontentloaded',timeout:60000});
    await page.waitForFunction(()=>!!window.MLColorFloatingPreview,{timeout:60000});
    await page.waitForTimeout(250);
    const after=await page.evaluate(()=>({
      token:document.documentElement.style.getPropertyValue('--text').trim(),
      saved:JSON.parse(localStorage.getItem('michelsLife.granadaColorPreview.v1')||'{}').text
    }));
    assert(after.token==='#d0ecf8'&&after.saved==='#d0ecf8',
      'Page reload lost text color: '+JSON.stringify(after));
    assert(!faults.length,'Page has JS errors: '+faults.slice(0,5).join(' | '));
    console.log('PASS Settings color reload/nav preview at '+viewport.width+'px');
  }finally{await page.close()}
}
try{for(const v of testWindows)await run(v)}finally{await browser.close()}
