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
 const pal={bg:'#070914',panel:'#11182b',card:'#10172a',control:'#070914',accent:'#75e4ff',accent2:'#a779ff',gold:'#ab76ff',text:'#eef4ff',muted:'#9aa8c6'};
 const ap=new Function('document','currentPalette','rgb',line+'\nreturn applyPalette')({documentElement:{style},body:null},()=>pal,x=>x.slice(1));
 ap();assert(values.get('--ui-text')===pal.text&&values.get('--ui-muted')===pal.muted&&values.get('--preset-text')===pal.text&&values.get('--preset-muted')===pal.muted&&values.get('--soft')===pal.muted,'missing canonical text aliases');
 const before=writes;ap();assert(writes===before,'unchanged canonical palette still writes CSS');
 const field=html.split('\n').find(l=>l.startsWith('function persistPaletteField('));assert(!!field,'missing single-field persistence');
 let saved=null;const persist=new Function('validHex','persistPalette','currentPalette',field+'\nreturn persistPaletteField')((v,fb)=>/^#[0-9a-f]{6}$/i.test(v)?v:fb,(p,k)=>saved={p,k},()=>({gold:'#ffd166',bg:'#070914',control:'#070914'}));
 assert(persist({id:'v133Gold',value:'#ab76ff'})&&Object.keys(saved.p).length===1&&saved.p.gold==='#ab76ff','single edit overwrote other colors');
 assert(persist({id:'v133Bg',value:'#123456'})&&saved.p.control==='#123456','background/control linkage lost');
 assert(!persist({id:'v133Gold',value:'bad'}),'invalid edit accepted');
 saved=null;assert(persist({id:'v133Gold',value:'#ffd166'})&&saved===null,'unchanged color triggered a write');
}
probe(fs.readFileSync(new URL('../src/MichelsLife/frontend/index.html',import.meta.url),'utf8'),assert);
console.log('PASS: passive preset, canonical style idempotence and field isolation');
