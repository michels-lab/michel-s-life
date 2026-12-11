import { chromium } from 'playwright';
import fs from 'node:fs';
import assert from 'node:assert/strict';
const source=fs.readFileSync(new URL('../src/MichelsLife/NativeVisualProbe.cs',import.meta.url),'utf8');
const script=source.match(/internal const string PaletteTemporalScript = """\s*\n([\s\S]*?)\n\s*""";/)[1];
const url=process.env.MLV_UI_URL||'http://127.0.0.1:4173';
const browser=await chromium.launch({headless:true});
try{
 for(const viewport of [{width:1600,height:1000},{width:1184,height:761}]){
  const page=await browser.newPage({viewport,deviceScaleFactor:1});
  try{
   await page.addInitScript(()=>{
    localStorage.setItem('michelsLife.onboarding.v30200','done');
    localStorage.setItem('michelsLife.language.v1','en');
   });
   await page.goto(url,{waitUntil:'domcontentloaded',timeout:60000});
   await page.waitForFunction(()=>window.ColorThemeV30184&&window.LeftNavV30171&&window.MichelsLifeI18n&&window.MLColorFloatingPreview,null,{timeout:60000});
   assert.equal(await page.evaluate(script),true);
   await page.waitForTimeout(650);
   await page.evaluate(()=>window.__mlv265Probe.start());
   for(const lang of ['es','en']){
    const control=page.locator('#tab-settings.active [data-v30171-pane=general] [data-mlv-language-choice="'+lang+'"]');
    assert.equal(await page.locator('#tab-settings [data-mlv-language-card]').count(),1,'duplicate language card');
    await control.click();
    await page.waitForFunction(l=>window.MichelsLifeI18n.language===l,lang);
    await page.waitForTimeout(300);
   }
   for(const route of ['dashboard','calendar','journal','story','settings']){
    await page.evaluate(r=>window.LeftNavV30171.route(r),route);
    await page.waitForTimeout(250);
   }
   await page.evaluate(()=>window.LeftNavV30171.activateSetting('general'));
   await page.waitForTimeout(10000);
   const evidence=await page.evaluate(()=>window.__mlv265Probe.finish());
   assert.equal(evidence.status,'PASS',JSON.stringify({viewport,evidence}));
   console.log('PASS temporal palette '+JSON.stringify({viewport,evidence}));
  }finally{await page.close()}
 }
}finally{await browser.close()}
