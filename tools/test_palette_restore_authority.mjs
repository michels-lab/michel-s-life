import fs from 'node:fs';
import assert from 'node:assert/strict';
function exercise(source,assert){
 const writes=[], timers=new Map(), observers=[], input={value:'#ab76ff'};
 let id=0;
 const makeStyle=()=>{const values=new Map(),priorities=new Map();return {
 getPropertyValue:k=>values.get(k)||'',getPropertyPriority:k=>priorities.get(k)||'',
 setProperty(k,v,p=''){values.set(k,v);priorities.set(k,p);writes.push([k,v,p])}
 }};
 const doc={documentElement:{style:makeStyle()},body:{style:makeStyle()},readyState:'complete',activeElement:null,
 querySelector:s=>s==='#tab-settings'?{querySelector:s=>s==='#v133Gold'?input:null}:null,addEventListener(){},dispatchEvent(){}};
 const key='michelsLife.colorTheme.v30184',legacy='michelsLife.granadaColorPreview.v1';
 const data=new Map([[key,JSON.stringify({gold:'#ffd166',accent:'#75e4ff'})],[legacy,JSON.stringify({gold:'#ab76ff'})]]);
 const storage={getItem:k=>data.get(k)||null,setItem:(k,v)=>data.set(k,String(v))};
 const win={addEventListener(){},MutationObserver:class{constructor(fn){observers.push(fn)}observe(){}},
 ColorThemeV30184:{current:()=>JSON.parse(storage.getItem(key)||storage.getItem('michelsLife.theme.v343')),persist(p){storage.setItem(key,JSON.stringify({...this.current(),...p}));this.apply()},apply(){for(const el of [doc.documentElement,doc.body])for(const k of ['gold','accent'])for(const alias of ['--'+k,'--ui-'+k]){const v=this.current()[k];if(el.style.getPropertyValue(alias)!==v||el.style.getPropertyPriority(alias)!=='important')el.style.setProperty(alias,v,'important')}}}};
 new Function('window','document','localStorage','setTimeout','clearTimeout',source)(win,doc,storage,(fn)=>{timers.set(++id,fn);return id},n=>timers.delete(n));
 assert(doc.body.style.getPropertyValue('--ui-gold')==='#ffd166','stale preview overwrote canonical gold on startup');
 assert(input.value==='#ffd166','stale preview overwrote reconstructed color input');
 assert(JSON.parse(storage.getItem(legacy)).gold==='#ab76ff','restore must not destroy old cache or mutate data');
 for(let i=0;i<30;i++)observers[0]();
 assert(timers.size===1,'mutation burst scheduled more than one restore');
 const run=[...timers.values()];timers.clear();run.forEach(fn=>fn());
 writes.length=0;win.MLColorFloatingPreview.restore();
 assert(writes.length===0,'stable restore wrote unchanged style');
 storage.setItem(key,JSON.stringify({gold:'#e0ad40',accent:'#75e4ff'}));
 win.MLColorFloatingPreview.restore();
 assert(doc.body.style.getPropertyValue('--ui-gold')==='#e0ad40','new palette did not win');
 assert(win.MLColorFloatingPreview.applyColor('gold','#8466cc'),'explicit color edit rejected');
 assert(JSON.parse(storage.getItem(key)).gold==='#8466cc','explicit edit did not persist canonical color');
 assert(doc.body.style.getPropertyValue('--ui-gold')==='#8466cc','explicit color did not apply');
 assert(!win.MLColorFloatingPreview.applyColor('gold','invalid'),'invalid color accepted');
 win.MLColorFloatingPreview.restore();
 assert(doc.body.style.getPropertyValue('--ui-gold')==='#8466cc','restore reverted explicit edit');
 data.delete(key);storage.setItem('michelsLife.theme.v343',JSON.stringify({gold:'#cfa041',accent:'#123456'}));
 assert(win.MLColorFloatingPreview.applyColor('gold','#c29f30'),'legacy profile edit rejected');
 assert(JSON.parse(storage.getItem(key)).accent==='#123456','legacy profile edit lost untouched accent');
 assert(doc.body.style.getPropertyValue('--ui-gold')==='#c29f30','legacy profile canonical edit was not applied');
}
exercise(fs.readFileSync(new URL('../src/MichelsLife/frontend/settings-color-floating-preview.js',import.meta.url),'utf8'),assert);
console.log('PASS: preview authority, explicit edits, stale cache, bounded restore');
