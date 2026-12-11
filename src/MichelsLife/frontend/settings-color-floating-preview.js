/* Michel's Life · Granada floating color preview and persistence bridge.
 * Intentionally isolated from navigation, chapters, focus and alarm code. */
(function () {
  'use strict';
  if (window.MLColorFloatingPreview) return;
  const STORAGE='michelsLife.granadaColorPreview.v1';
  const PALETTES=['michelsLife.theme.v343','michelsLifeTheme.v3000','michelsLifePalette.v264','michelsLife.colorTheme.v30184'];
  const FIELDS={
    v133Bg:['bg','Background'],v133Panel:['panel','Panel'],v133Card:['card','Card'],
    v133Accent:['accent','Primary accent'],v133Accent2:['accent2','Secondary accent'],
    v133Gold:['gold','Gold accent'],
    v133TextColor:['text','Main text'],v30168MainText:['text','Main text'],
    v133MutedTextColor:['muted','Secondary text'],v30168SecondaryText:['muted','Secondary text'],
    v133Atmosphere:['atmosphere','Glass atmosphere']
  };
  const VARS={bg:['--bg','--ui-bg'],panel:['--panel','--ui-panel'],card:['--card','--ui-card'],
    accent:['--accent','--ui-accent'],accent2:['--accent2','--ui-accent2'],
    gold:['--gold','--ui-gold'],text:['--text','--ui-text'],muted:['--muted','--ui-muted'],
    atmosphere:['--glass-atmosphere','--ui-atmosphere']};
  const valid=s=>/^#[0-9a-f]{6}$/i.test(String(s||''))?String(s):null;
  const read=(key)=>{try{return JSON.parse(localStorage.getItem(key)||'null')||{}}catch(_){return {}}};
  // The preview cache is not a palette authority. A preset, restore or account
  // change can update canonical storage without touching this older cache.
  const paletteOwner=()=>window.ColorThemeV30184;
  function stateColors(){
    const cached=read(STORAGE), current=paletteOwner()?.current?.();
    const colors={...cached};
    if(current)for(const key of Object.keys(VARS)){
      if(valid(current[key]))colors[key]=current[key];
    }
    try{
      const atmosphere=localStorage.getItem('michelsLife.glassAtmosphere.v3042');
      if(!valid(current?.atmosphere)&&valid(atmosphere))colors.atmosphere=atmosphere;
    }catch(_){}
    return colors;
  }
  let panel, active=null, saveTimer=0, restoreTimer=null;
  let editOrigin=new WeakMap();
  const translate=(en,es)=>window.MichelsLifeI18n?.language==='es'?es:en;
  const LABEL_ES={
    bg:'Fondo',panel:'Panel',card:'Tarjeta',accent:'Acento principal',
    accent2:'Acento secundario',gold:'Dorado',text:'Texto principal',
    muted:'Texto secundario',atmosphere:'Atmósfera del cristal'
  };
  function contrast(foreground,background){
    const luminance=hex=>{
      if(!valid(hex))return null;
      const parts=[1,3,5].map(i=>parseInt(hex.slice(i,i+2),16)/255);
      const linear=parts.map(v=>v<=.04045?v/12.92:Math.pow((v+.055)/1.055,2.4));
      return linear[0]*.2126+linear[1]*.7152+linear[2]*.0722;
    };
    const a=luminance(foreground),b=luminance(background);
    if(a===null||b===null)return null;
    return Math.round((Math.max(a,b)+.05)/(Math.min(a,b)+.05)*100)/100;
  }
  function beginEdit(input){
    const field=FIELDS[input?.id];
    if(!field||!input.closest?.('#tab-settings'))return;
    if(active&&active!==input)dismissPreview();
    if(!editOrigin.has(input)){
      const initial=stateColors()[field[0]]||input.value;
      if(valid(initial))editOrigin.set(input,initial);
    }
  }
  function palette() {
    const p={};
    for(const k of PALETTES) Object.assign(p,read(k));
    return p;
  }
  // The active weekday letters come from Main text; inactive letters come
  // from Secondary text with the canonical 66% alpha (v3.0.65).
  // Notify their owning script after canonical storage/field sync, never
  // create a second weekday color store or duplicate weekday paint engine.
  function notifyDayText(){
    const CE=window.CustomEvent;
    if(typeof CE==='function'&&typeof document.dispatchEvent==='function')
      document.dispatchEvent(new CE('mlv:theme-text-changed'));
  }
  function syncRelatedInputs(key,color){
    const root=document.querySelector('#tab-settings');
    if(!root)return;
    for(const [id,[kind]] of Object.entries(FIELDS)){
      if(kind!==key)continue;
      const el=root.querySelector('#'+id);
      if(el&&el.value.toLowerCase()!==color.toLowerCase())el.value=color;
    }
  }
  function inactiveWeekdayColor(hex){
    const channels=[1,3,5].map(i=>parseInt(hex.slice(i,i+2),16));
    return 'rgba('+channels.join(',')+',0.66)';
  }
  function setVars(key,color) {
    let changed=false;
    for(const el of [document.documentElement,document.body]){
      if(!el) continue;
      for(const css of VARS[key]||[]){
        if(el.style.getPropertyValue(css).trim()===color&&el.style.getPropertyPriority(css)==='important')continue;
        el.style.setProperty(css,color,'important');changed=true;
      }
    }
    if(key==='atmosphere'){const rgb=[1,3,5].map(i=>parseInt(color.slice(i,i+2),16)).join(',');for(const el of [document.documentElement,document.body].filter(Boolean))for(const name of ['--glass-atmosphere-rgb','--ui-atmosphere-rgb']){if(el.style.getPropertyValue(name)!==rgb||el.style.getPropertyPriority(name)!=='important'){el.style.setProperty(name,rgb,'important');changed=true;}}}
    return changed;
  }
  function store(key,color) {
    if(!valid(color))return;
    const saved={...read(STORAGE),[key]:color};
    try{localStorage.setItem(STORAGE,JSON.stringify(saved))}catch(_){}
    const owner=paletteOwner();
    if(owner?.persist){
      if(owner.current()?.[key]!==color)owner.persist({[key]:color,...(key==='bg'?{control:color}:{})},key==='atmosphere'?undefined:'');
      else owner.apply?.();
      if(key==='text'||key==='muted'){syncRelatedInputs(key,color);notifyDayText();}
      return;
    }
    if(key==='atmosphere') {
      try{localStorage.setItem('michelsLife.glassAtmosphere.v3042',color)}catch(_){}
    }else{
      // A legacy installation may not have the canonical key yet. Seed its
      // complete current palette before applying the single explicit edit.
      const canonical=paletteOwner()?.current?.()||{};
      for(const storageKey of PALETTES){
        try{localStorage.setItem(storageKey,JSON.stringify({...read(storageKey),...canonical,[key]:color}))}catch(_){}
      }
      if(key==='text')try{localStorage.setItem('michelsLife.textColor.v3042',color)}catch(_){}
      if(key==='muted')try{localStorage.setItem('michelsLife.mutedTextColor.v3042',color)}catch(_){}
    }
    try{
      const s=window.state?.settings;
      if(s){
        const prop=key==='atmosphere'?'glassAtmosphere':key==='muted'?'mutedTextColor':key==='text'?'textColor':null;
        if(prop)s[prop]=color;
        for(const k of ['v133Theme','v264Palette','v3000Theme','v2910Theme']){
          s[k]={...(s[k]||{}),[key==='atmosphere'?'glassAtmosphere':key]:color};
        }
      }
    }catch(_){}
    // Mirror the explicit edit first, then let the palette owner update all
    // aliases (including RGB tokens), rather than painting a competing subset.
    if(key!=='atmosphere'&&paletteOwner()?.apply)paletteOwner().apply();
    else setVars(key,color);
    if(key==='text'||key==='muted'){
      syncRelatedInputs(key,color);
      notifyDayText();
    }
    clearTimeout(saveTimer);
    saveTimer=setTimeout(()=>{try{if(typeof window.save==='function')window.save()}catch(_){}},110);
  }
  function restore() {
    if(active&&!visiblePicker(active))dismissPreview();
    const c=stateColors(),owner=paletteOwner();
    const before=['text','muted'].map(key=>document.documentElement.style.getPropertyValue(VARS[key][0]));
    if(owner?.apply)owner.apply();
    let textChanged=false;
    for(const [key,color]of Object.entries(c)){
      if(!VARS[key]||!valid(color))continue;
      if(owner?.apply&&valid(owner.current?.()?.[key]))continue;
      if(setVars(key,color)&&(key==='text'||key==='muted'))textChanged=true;
    }
    const root=document.querySelector('#tab-settings');
    if(root)for(const [id,[key]]of Object.entries(FIELDS)){
      const input=root.querySelector('#'+id);
      if(input&&document.activeElement!==input&&valid(c[key])&&input.value.toLowerCase()!==c[key].toLowerCase()){
        input.value=c[key];
        if(key==='text'||key==='muted')textChanged=true;
      }
    }
    if(textChanged||['text','muted'].some((key,i)=>before[i]!==document.documentElement.style.getPropertyValue(VARS[key][0])))notifyDayText();
  }
  function ensure(){
    if(panel?.isConnected)return panel;
    panel=document.createElement('aside');
    panel.id='ml-granada-color-floating-preview';
    panel.setAttribute('aria-live','off');
    panel.setAttribute('role','region');
    panel.setAttribute('aria-label','Color preview');
    panel.style.cssText='position:fixed;z-index:2147482500;width:300px;box-sizing:border-box;max-width:calc(100vw - 24px);max-height:calc(100vh - 24px);overflow:auto;background:#141a29;color:#f4f6fb;border:1px solid #58647c;border-radius:16px;box-shadow:0 18px 48px #000a;padding:14px;font:13px system-ui,sans-serif;pointer-events:none;display:none;';
    panel.innerHTML='<div data-ml-label style="font-weight:750;font-size:12px;margin-bottom:10px"></div><div data-ml-sample style="border-radius:12px;padding:13px;border:1px solid #596277"><div data-ml-title style="font-size:18px;font-weight:750;margin-bottom:5px">Your next chapter</div><div data-ml-copy style="font-size:12px;margin-bottom:10px">Make today count.</div><div data-ml-sidebar style="border:1px solid;border-radius:9px;padding:8px;margin-bottom:8px"><strong data-ml-sidebar-heading style="display:block;font-size:10px;margin-bottom:5px">Sidebar navigation</strong><div style="display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:4px"><span data-ml-sidebar-active style="border-radius:6px;padding:5px 3px;text-align:center;font-size:10px">Today</span><span data-ml-sidebar-muted style="border-radius:6px;padding:5px 3px;text-align:center;font-size:10px">Pomodoro</span><span data-ml-sidebar-settings style="border-radius:6px;padding:5px 3px;text-align:center;font-size:10px">Settings</span></div></div><div data-ml-card style="border-radius:8px;padding:9px;margin-bottom:8px">Today · 3 / 5 missions</div><div data-ml-focus style="border:1px solid;border-radius:9px;padding:8px;margin-bottom:7px"><strong data-ml-focus-title>Focus · Deep work</strong><div data-ml-focus-copy>One step at a time</div></div><div data-ml-alarm style="border:1px solid;border-radius:9px;padding:8px;margin-bottom:8px"><strong data-ml-alarm-title>Alarm · First Light</strong></div><div data-ml-weekdays style="border:1px solid #657386;border-radius:9px;padding:8px;margin-bottom:8px"><strong data-ml-weekdays-heading style="display:block;font-size:11px;margin-bottom:5px">Weekday letters · Example</strong><div data-ml-weekday-strip style="display:grid;grid-template-columns:repeat(7,minmax(0,1fr));gap:3px;text-align:center"><span data-ml-day="0" style="padding:5px 0;border-radius:6px;font-weight:750;font-size:11px">D</span><span data-ml-day="1" style="padding:5px 0;border-radius:6px;font-weight:750;font-size:11px">D</span><span data-ml-day="2" style="padding:5px 0;border-radius:6px;font-weight:750;font-size:11px">D</span><span data-ml-day="3" style="padding:5px 0;border-radius:6px;font-weight:750;font-size:11px">D</span><span data-ml-day="4" style="padding:5px 0;border-radius:6px;font-weight:750;font-size:11px">D</span><span data-ml-day="5" style="padding:5px 0;border-radius:6px;font-weight:750;font-size:11px">D</span><span data-ml-day="6" style="padding:5px 0;border-radius:6px;font-weight:750;font-size:11px">D</span></div><span data-ml-weekdays-help style="display:block;font-size:10px;margin-top:5px">Active: Main text; inactive: Secondary text (66%).</span></div><span data-ml-button style="display:inline-block;padding:7px 12px;border-radius:8px;font-weight:700">Start mission</span></div><div data-ml-contrast style="font-size:12px;margin-top:9px"></div><div data-ml-hex style="font-size:11px;opacity:.75;margin-top:8px"></div><button id="ml-granada-undo-color" data-ml-undo type="button" style="margin-top:9px;min-height:34px;width:100%;background:#27334b;color:#fff;border:1px solid #7082a0;border-radius:8px;cursor:pointer;pointer-events:auto">Undo this color</button>';
    document.body.appendChild(panel);
    return panel;
  }
  function visiblePicker(input){
    if(!input||input.isConnected===false||!input.closest?.('#tab-settings'))return false;
    const root=input.closest('#tab-settings'),pane=input.closest('[data-v30171-pane]');
    if(root.classList&&!root.classList.contains('active'))return false;
    if(pane?.dataset?.v30171Pane&&pane.classList&&!pane.classList.contains('active'))return false;
    return !input.getClientRects||input.getClientRects().length>0;
  }
  function dismissPreview(){if(panel)panel.style.display='none';editOrigin=new WeakMap();active=null;}
  function preview(input){
    const field=FIELDS[input?.id];if(!field||!input.closest('#tab-settings')||!visiblePicker(input))return;
    const [key,label]=field, color=valid(input.value);if(!color)return;
    active=input;
    const p=ensure(),q=s=>p.querySelector(s),saved={...palette(),...stateColors(),[key]:color};
    q('[data-ml-label]').textContent=translate('Live preview','Vista previa')+' · '+translate(label,LABEL_ES[key]||label)+' · '+color.toUpperCase();
    q('[data-ml-title]').textContent=translate('Your next chapter','Tu siguiente capítulo');
    q('[data-ml-copy]').textContent=translate('Make today count.','Haz que hoy cuente.');
    q('[data-ml-card]').textContent=translate('Today · 3 / 5 missions','Hoy · 3 / 5 misiones');
    q('[data-ml-sidebar-heading]').textContent=translate('Sidebar navigation','Navegación lateral');
    q('[data-ml-sidebar-active]').textContent=translate('Today','Hoy');
    q('[data-ml-sidebar-muted]').textContent=translate('Pomodoro','Pomodoro');
    q('[data-ml-sidebar-settings]').textContent=translate('Settings','Ajustes');
    q('[data-ml-button]').textContent=translate('Start mission','Iniciar misión');
    q('[data-ml-hex]').textContent=translate('Applied and saved as you move the color picker.','Se aplica y guarda al mover el selector.');
    q('[data-ml-focus-title]').textContent=translate('Focus · Deep work','Pomodoro · Concentración');
    q('[data-ml-focus-copy]').textContent=translate('One step at a time','Un paso a la vez');
    q('[data-ml-alarm-title]').textContent=translate('Alarm · First Light','Alarma · Primera luz');
    q('[data-ml-weekdays-heading]').textContent=translate('Weekday letters · Example','Letras de los días · Ejemplo');
    q('[data-ml-weekdays-help]').textContent=translate(
      'Active: Main text; inactive: Secondary text (66%).',
      'Activos: Texto principal; inactivos: Texto secundario (66 %).');
    q('[data-ml-undo]').textContent=translate('Undo this color','Deshacer este color');
    const bg=valid(saved.bg)||'#070914',card=valid(saved.card)||'#1c2639';
    const fg=valid(saved.text)||'#eef4ff',muted=valid(saved.muted)||'#aab4c8';
    const accent=valid(saved.accent)||'#75e4ff',accent2=valid(saved.accent2)||'#9a8ae2';
    const gold=valid(saved.gold)||'#dec38c',surface=valid(saved.panel)||'#58647c';
    q('[data-ml-sample]').style.background=bg;
    q('[data-ml-sample]').style.borderColor=surface;
    for(const selector of ['[data-ml-title]','[data-ml-card]','[data-ml-focus-title]','[data-ml-alarm-title]'])
      q(selector).style.color=fg;
    for(const selector of ['[data-ml-copy]','[data-ml-focus-copy]'])
      q(selector).style.color=muted;
    q('[data-ml-card]').style.background=card;
    q('[data-ml-card]').style.borderLeft='3px solid '+accent2;
    q('[data-ml-sidebar]').style.background=surface;
    q('[data-ml-sidebar]').style.borderColor=accent2;
    q('[data-ml-sidebar-heading]').style.color=muted;
    q('[data-ml-sidebar-active]').style.background=accent;
    q('[data-ml-sidebar-active]').style.color='#08101b';
    for(const selector of ['[data-ml-sidebar-muted]','[data-ml-sidebar-settings]']){
      q(selector).style.color=fg;
      q(selector).style.background=card;
    }
    q('[data-ml-focus]').style.background=card;
    q('[data-ml-focus]').style.borderColor=accent2;
    q('[data-ml-alarm]').style.background=card;
    q('[data-ml-alarm]').style.borderColor=gold;
    q('[data-ml-weekdays]').style.background=card;
    q('[data-ml-weekdays]').style.borderColor=accent2;
    q('[data-ml-weekdays-heading]').style.color=fg;
    q('[data-ml-weekdays-help]').style.color=muted;
    const daySymbols=translate(['S','M','T','W','T','F','S'],['D','L','M','M','J','V','S']);
    for(let i=0;i<7;i++){
      const day=q('[data-ml-day="'+i+'"]');
      day.textContent=daySymbols[i];
      day.style.color=i===1?fg:inactiveWeekdayColor(muted);
      day.style.background=i===1?accent2+'33':'transparent';
      day.style.border=i===1?'1px solid '+accent2:'1px solid transparent';
    }
    q('[data-ml-button]').style.background=accent;
    q('[data-ml-button]').style.color='#08101b';
    q('[data-ml-label]').style.color=key==='gold'?gold:'#f4f6fb';
    q('[data-ml-sample]').style.boxShadow=key==='atmosphere'?'inset 0 0 42px '+color+'66':'none';
    const ratio=contrast(fg,bg);
    q('[data-ml-contrast]').textContent=ratio===null?'':translate('Text contrast','Contraste del texto')+': '+ratio.toFixed(2)+':1'+(ratio<4.5?' · '+translate('low contrast','contraste bajo'):'');
    q('[data-ml-contrast]').style.color=ratio!==null&&ratio<4.5?'#ffd48b':'#bfeacb';
    q('[data-ml-undo]').disabled=!editOrigin.has(input)||editOrigin.get(input)===color;
    p.style.display='block';
    const rect=input.getBoundingClientRect(),screenWidth=window.innerWidth||1024,screenHeight=window.innerHeight||768;
    const width=p.offsetWidth||Math.min(300,screenWidth-24),height=p.offsetHeight||0,gap=14;
    const maxLeft=Math.max(12,screenWidth-width-12),maxTop=Math.max(12,screenHeight-height-12);
    let left,top=rect.top-40;
    if(rect.right+gap+width<=screenWidth-12)left=rect.right+gap;
    else if(rect.left-gap-width>=12)left=rect.left-gap-width;
    else{
      left=rect.left;
      if(rect.bottom+gap+height<=screenHeight-12)top=rect.bottom+gap;
      else if(rect.top-gap-height>=12)top=rect.top-gap-height;
      else top=rect.top<screenHeight/2?maxTop:12;
    }
    p.style.left=Math.min(maxLeft,Math.max(12,left))+'px';
    p.style.top=Math.min(maxTop,Math.max(12,top))+'px';
  }
  function onInput(e){
    const target=e.target,field=FIELDS[target?.id];
    if(!field||!target.closest?.('#tab-settings'))return;
    // Hidden alias changes persist, but do not own a visible Undo session.
    if(!visiblePicker(target)){store(field[0],target.value);return;}
    beginEdit(target);
    store(field[0],target.value);
    preview(target);
  }
  function undoColor(){
    if(!active||!visiblePicker(active)){dismissPreview();return false;}
    const field=FIELDS[active.id],original=editOrigin.get(active);
    if(!field||!valid(original))return false;
    active.value=original;
    store(field[0],original);
    preview(active);
    return true;
  }
  // Navigation is a synchronous owner event, not a delayed guess about the DOM.
  document.addEventListener('mlv:settings-pane-changed',e=>{
    if(!active)return;
    const pane=active.closest?.('[data-v30171-pane]')?.dataset?.v30171Pane;
    if(!visiblePicker(active)||(pane&&pane!==e.detail?.key))dismissPreview();
  });
  document.addEventListener('input',onInput,true);
  document.addEventListener('change',onInput,true);
  document.addEventListener('focusin',e=>{if(FIELDS[e.target?.id]&&visiblePicker(e.target)){beginEdit(e.target);preview(e.target)}else if(active&&!panel?.contains(e.target))dismissPreview()},true);
  document.addEventListener('pointerdown',e=>{
    if(panel?.contains(e.target))return;
    if(active&&!e.target.closest?.('#tab-settings input[type="color"]'))dismissPreview();
  },true);
  document.addEventListener('keydown',e=>{if(e.key==='Escape'&&panel)dismissPreview()},true);
  document.addEventListener('click',e=>{
    if(e.target?.closest?.('#ml-granada-undo-color')){e.preventDefault?.();undoColor();return;}
    scheduleRestore();
  },true);
  // One pending restoration per burst. Observe rebuilt Settings, not each
  // inline style paint performed by the preview itself.
  function scheduleRestore(){
    if(restoreTimer!==null)return;
    restoreTimer=setTimeout(()=>{restoreTimer=null;restore()},80);
  }
  function observeSettingsRebuild(){
    if(typeof window.MutationObserver!=='function'||!document.body)return;
    const watch=new window.MutationObserver(scheduleRestore);
    watch.observe(document.body,{attributes:true,attributeFilter:['class','data-view','data-route'],childList:true});
    const root=document.querySelector('#tab-settings');
    if(root)watch.observe(root,{attributes:true,attributeFilter:['class','hidden'],childList:true,subtree:true});
  }
  window.addEventListener('michelslife:languagechange',scheduleRestore);
  window.addEventListener('pageshow',restore);
  window.addEventListener('focus',restore);
  window.addEventListener('storage',e=>{if(!e.key||e.key===STORAGE||PALETTES.includes(e.key))restore()});
  document.addEventListener('visibilitychange',()=>{if(!document.hidden)restore()});
  if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',()=>{restore();observeSettingsRebuild()},{once:true});
  else{restore();observeSettingsRebuild()}
  window.MLColorFloatingPreview=Object.freeze({restore,preview,colors:stateColors,contrast,undoColor,
    applyColor:(key,color)=>{if(!VARS[key]||!valid(color))return false;store(key,color);return true;}});
})();
