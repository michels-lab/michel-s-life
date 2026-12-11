import fs from 'node:fs';
import assert from 'node:assert/strict';
function probe(html,assert){
 const fn=(name)=>{const a=html.indexOf('  function '+name+'(){'),b=html.indexOf('\n  }',a);if(a<0||b<0)throw Error('missing '+name);return html.slice(a,b+4)};
 let applied=0,marked=0;
 const w={ColorThemeV30184:{current:()=>({gold:'#ab76ff'})}};
 new Function('window','currentPreset','SMART','readTheme','applySmartPreset','markActive',fn('applyCurrent')+'\napplyCurrent()')(w,()=> 'pink',{pink:{}},()=>({key:'pink'}),()=>applied++,()=>marked++);
 assert(applied===0&&marked===1,'passive render re-applied stale preset');
 const line=html.split('\n').find(l=>l.startsWith('function applyPalette(p=currentPalette())'));
 const values=new Map(),priorities=new Map();let writes=0;
 const style={getPropertyValue:k=>values.get(k)||'',getPropertyPriority:k=>priorities.get(k)||'',setProperty(k,v,p){values.set(k,v);priorities.set(k,p);writes++}};
 const pal={bg:'#070914',panel:'#11182b',card:'#10172a',control:'#070914',accent:'#75e4ff',accent2:'#a779ff',gold:'#ab76ff',text:'#eef4ff',muted:'#9aa8c6',atmosphere:'#123456'};
 const ap=new Function('document','currentPalette','rgb',line+'\nreturn applyPalette')({documentElement:{style},body:null},()=>pal,x=>x.slice(1));
 ap();assert(values.get('--ui-text')===pal.text&&values.get('--ui-muted')===pal.muted&&values.get('--preset-text')===pal.text&&values.get('--preset-muted')===pal.muted&&values.get('--soft')===pal.muted,'missing canonical text aliases');
 assert(values.get('--glass-atmosphere')===pal.atmosphere&&values.get('--ui-atmosphere')===pal.atmosphere,'missing shared atmosphere aliases');
 const before=writes;ap();assert(writes===before,'unchanged canonical palette still writes CSS');
 const field=html.split('\n').find(l=>l.startsWith('function persistPaletteField('));assert(!!field,'missing single-field persistence');
 let saved=null;const persist=new Function('validHex','persistPalette','currentPalette',field+'\nreturn persistPaletteField')((v,fb)=>/^#[0-9a-f]{6}$/i.test(v)?v:fb,(p,k)=>saved={p,k},()=>({gold:'#ffd166',bg:'#070914',control:'#070914'}));
 assert(persist({id:'v133Gold',value:'#ab76ff'})&&Object.keys(saved.p).length===1&&saved.p.gold==='#ab76ff','single edit overwrote other colors');
 assert(persist({id:'v133Bg',value:'#123456'})&&saved.p.control==='#123456','background/control linkage lost');
 assert(!persist({id:'v133Gold',value:'bad'}),'invalid edit accepted');
 saved=null;assert(persist({id:'v133Gold',value:'#ffd166'})&&saved===null,'unchanged color triggered a write');
 assert(persist({id:'v133Atmosphere',value:'#112233'})&&saved.k===undefined&&saved.p.atmosphere==='#112233','independent atmosphere cleared preset');
 const ma=html.indexOf('function mirrorPaletteRecord('),mb=html.indexOf('function persistPalette(p,preset)',ma);
 const mirror=new Function(html.slice(ma,mb)+'\nreturn mirrorPaletteRecord')();
 const custom=mirror({key:'violet',name:'violet',premium:'#abcabc',unrelated:42},pal,'');
 assert(!('key' in custom)&&!('name' in custom)&&custom.premium==='#abcabc'&&custom.unrelated===42,'custom palette retained stale preset or erased unrelated data');
 const selected=mirror(custom,pal,'gold');assert(selected.key==='gold'&&selected.name==='gold','explicit preset metadata diverged');
}
function legacyAuthorityProbe(html,assert){
 const start=html.indexOf('<script id="v3042-glass-authority-text-color-script">');
 const block=html.slice(start,html.indexOf('</script>',start));
 const a=block.indexOf('  function setVars(){'),b=block.indexOf('\n  function addRow(',a);
 const fn=block.slice(a,b);let writes=[],saves=0,stored=0;const style={setProperty:(k,v)=>writes.push(k)};
 const owner={current:()=>({text:'#abcdef',muted:'#123456',atmosphere:'#224466'}),apply(){}};
 new Function('window','document','getColor','rgb','DEF_ATM','settings','localStorage','ATM_KEY','TEXT_KEY','MUTED_KEY','THEME_KEY','readTheme','save',fn+'\nsetVars()')({ColorThemeV30184:owner},{documentElement:{style},body:{style}},()=> '#abcdef',()=> '171,205,239','#ff4f86',()=>({}),{setItem(){stored++}},'a','t','m','p',()=>({}),()=>saves++);
 assert(stored===0&&saves===0,'legacy passive renderer persisted colors');
 assert(writes.every(k=>k.startsWith('--v30')),'legacy passive renderer still wrote shared CSS tokens');
}

function legacyInputProbe(html,assert){
 const start=html.indexOf('<script id="v3042-glass-authority-text-color-script">');
 const block=html.slice(start,html.indexOf('</script>',start));
 const a=block.indexOf('  function ensureInputs(){'),b=block.indexOf('\n  function apply(){',a);
 const input={id:'v133TextColor',value:'#d0ecf8'};
 const doc={querySelectorAll:()=>[],getElementById:id=>id===input.id?input:null,activeElement:null};
 const w={ColorThemeV30184:{current:()=>({text:'#eef6ff'})}};
 new Function('document','window','addRow','getColor',block.slice(a,b)+'\nensureInputs()')(doc,w,()=>{},()=> '#eef6ff');
 assert(input.value==='#d0ecf8','passive legacy input hydration erased the explicit color before canonical handler');
 const c=block.indexOf("  document.addEventListener('input',ev=>{",b),d=block.indexOf("  document.addEventListener('change'",c);
 let calls=0;
 new Function('document','window','apply',block.slice(c,d))({addEventListener:(_type,fn)=>fn({target:input})},w,()=>calls++);
 assert(calls===0,'legacy input listener still competes with canonical owner');
}

function languageAuthorityProbe(s,assert){
 const a=s.indexOf('function ensureLanguageControl()'),b=s.indexOf('function updateLanguageControls()',a),c=s.indexOf('function setLanguage(next,'),d=s.indexOf('const mo=new MutationObserver',c);
 let cards=[],renders=0,updates=0,events=0;
 const pane={querySelector:()=>cards.find(x=>x.parentElement===pane)||null,prepend(card){card.parentElement=this;if(!cards.includes(card))cards.push(card)}},root={};
 const mk=parent=>({parentElement:parent,remove(){cards=cards.filter(x=>x!==this)},querySelectorAll:()=>[],dataset:{}});
 cards=[mk(root),mk(pane)];
 const doc={querySelector:sel=>sel.includes('general')?pane:root,querySelectorAll:()=>cards.slice(),createElement:()=>mk(null),documentElement:{},body:{}};
 const win={renderAll(){renders++},dispatchEvent(){events++}};
 const api=new Function('document','window','localStorage','installedDefault','KEY','USER_OVERRIDE_BASE_KEY','restoreTranslatedNode','restoreEnglishWeekdayInitials','refresh','updateLanguageControls','translateNode','CustomEvent','console',"let language='en';\n"+s.slice(a,b)+s.slice(c,d)+'\nreturn {ensureLanguageControl,setLanguage}')(doc,win,{setItem(){}},()=> 'en','lang','base',()=>{},()=>{},()=>{},()=>updates++,()=>{},class{}, {error(){}});
 api.ensureLanguageControl();assert(cards.length===1&&cards[0].parentElement===pane,'transient Settings generated duplicate language controls');
 api.setLanguage('en');assert(renders===0&&events===0&&updates===1,'same language rebuilt the application');
 api.setLanguage('es');assert(renders===1&&events===1,'real language switch did not rebuild exactly once');
}

languageAuthorityProbe(fs.readFileSync(new URL('../src/MichelsLife/frontend/i18n.js',import.meta.url),'utf8'),assert);
legacyAuthorityProbe(fs.readFileSync(new URL('../src/MichelsLife/frontend/index.html',import.meta.url),'utf8'),assert);
legacyInputProbe(fs.readFileSync(new URL('../src/MichelsLife/frontend/index.html',import.meta.url),'utf8'),assert);
probe(fs.readFileSync(new URL('../src/MichelsLife/frontend/index.html',import.meta.url),'utf8'),assert);
console.log('PASS: passive preset, canonical style idempotence and field isolation');
