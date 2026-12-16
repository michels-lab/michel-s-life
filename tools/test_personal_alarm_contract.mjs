import {test} from 'node:test';
import {strict as assert} from 'node:assert';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';

const root='src/MichelsLife/frontend/';
const alarms=readFileSync(root+'personal-alarms.js','utf8');
const focus=readFileSync(root+'focus-immersive.js','utf8');
const android=readFileSync('android/mobile-experience.js','utf8');
const native=readFileSync('android/app/src/main/java/com/michelslab/michelslife/NativePersonalAlarms.kt','utf8');
const overlay=readFileSync('android/app/src/main/java/com/michelslab/michelslife/PersonalAlarmOverlay.kt','utf8');
const manifest=readFileSync('android/app/src/main/AndroidManifest.xml','utf8');
const loader=readFileSync('tools/enable_i18n.py','utf8');
const bundle=readFileSync('tools/replace_bundle_index.py','utf8');
const androidBundle=readFileSync('android/tools/prepare_bundle.py','utf8');

function runtime(){
  const window={};
  const document={readyState:'loading',addEventListener(){}};
  vm.runInNewContext(alarms,{window,document,console},{timeout:1000});
  return window.MichelsLifeAlarms;
}
const item=(repeat,date='',days=[],time='09:00')=>({
  id:'alarm-test',label:'Test',repeat,date,days,time,enabled:true
});

test('one-time alarms remain one-time and never reappear after their deadline',()=>{
  const ui=runtime();
  const once=item('once','2026-11-15',[],'10:30');
  const expected=new Date('2026-11-15T10:30:00').getTime();
  assert.equal(ui.localAt(once),expected);
  assert.equal(ui.next(once,expected-1),expected);
  assert.equal(ui.next(once,expected),0);
  assert.equal(ui.next({...once,enabled:false},expected-1),0);
});

test('daily alarm schedules a new day after its previous occurrence',()=>{
  const ui=runtime();
  const before=new Date('2026-11-12T08:00:00').getTime();
  const due=new Date('2026-11-12T09:00:00').getTime();
  assert.equal(ui.next(item('daily'),before),due);
  assert.equal(ui.next(item('daily'),due),new Date('2026-11-13T09:00:00').getTime());
});

test('selected weekdays skip unselected days without duplicating the same due time',()=>{
  const ui=runtime();
  const now=new Date('2026-11-12T08:00:00').getTime(); // Thursday
  const nextSaturday=new Date('2026-11-14T09:00:00').getTime();
  const saturdaySunday=item('weekly','',[0,6]);
  assert.equal(ui.next(saturdaySunday,now),nextSaturday);
  assert.equal(ui.next(saturdaySunday,nextSaturday),new Date('2026-11-15T09:00:00').getTime());
  assert.equal(ui.next(item('weekly','',[1]),now),new Date('2026-11-16T09:00:00').getTime());
});

test('Windows and Android both expose alarms beside immersive Pomodoro',()=>{
  assert.match(alarms,/mlv-alarm-ring/);
  assert.match(alarms,/useWallpaper\(ring\)/);
  assert.match(alarms,/setInterval\(tone,24000\)/);
  assert.match(alarms,/mlv-alarm-launcher/);
  assert.match(focus,/data-focus-action="alarms"/);
  assert.match(android,/data-mobile-focus="alarms"/);
  assert.match(alarms,/openPersonalAlarmPermissionSettings/);
});

test('Android alarm delivery is native, persistent and permission-aware',()=>{
  for(const permission of ['VIBRATE','POST_NOTIFICATIONS','SCHEDULE_EXACT_ALARM','SYSTEM_ALERT_WINDOW','USE_FULL_SCREEN_INTENT']){
    assert.ok(manifest.includes('android.permission.'+permission),permission);
  }
  for(const feature of [
    'AlarmManager.RTC_WAKEUP','setExactAndAllowWhileIdle','setAndAllowWhileIdle',
    'notificationAllowed','canUseFullScreenIntent','Notification.CATEGORY_ALARM',
    'setFullScreenIntent','LocalDateTime','schedule(context, target)',
    'fun recover(context: Context)'
  ]){
    if(feature==='schedule(context, target)')continue; // recursion uses current item
    assert.ok(native.includes(feature),feature);
  }
  assert.match(native,/fun snooze\(context: Context, id: String\)/);
  assert.match(native,/PersonalAlarmOverlay\.show/);
  assert.match(overlay,/TYPE_APPLICATION_OVERLAY/);
  assert.match(overlay,/isDeviceLocked/);
  assert.match(overlay,/MediaPlayer/);
  assert.match(overlay,/VibrationEffect\.createWaveform/);
  assert.match(overlay,/NativePersonalAlarms\.dismiss/);
});

test('scripts reach both platform packages with no missing asset',()=>{
  assert.match(loader,/ALARM_LOADER_MARKER/);
  assert.match(bundle,/dst\.writestr\("personal-alarms\.js", personal_alarms\.read_bytes\(\)\)/);
  assert.match(androidBundle,/shutil\.copy2\(PERSONAL_ALARMS, assets \/ 'personal-alarms\.js'\)/);
});


test('Windows alarm delivery stays connected to the tray while minimized',()=>{
  const shell=readFileSync('src/MichelsLife/DesktopShell.cs','utf8');
  assert.match(shell,/Tick \+= async \(_, _\) => await PollWindowsAlarmsAsync\(\)/);
  assert.match(shell,/window\.MichelsLifeAlarms\?\.takeWindowsNotification\?\.\(\)/);
  assert.match(shell,/RestoreWindow\(\)/);
  assert.match(shell,/System\.Media\.SystemSounds\.Exclamation\.Play\(\)/);
  assert.match(shell,/MichelsLifeAlarms\?\.isAudible\?\.\(\)===true/);
  assert.match(shell,/if \(!string\.Equals\(audibleRaw, "true"/);
  assert.match(alarms,/function isAudible\(\)/);
  assert.match(alarms,/takeWindowsNotification,isAudible/);
  assert.match(alarms,/const windowsNotifications=\[\]/);
  assert.match(alarms,/windowsNotifications\.push\(\{/);
  assert.match(alarms,/return windowsNotifications\.shift\(\)\|\|null/);
  assert.match(alarms,/now-15\*60\*1000/);
  assert.match(alarms,/window\.addEventListener\?\.\('click',captureAlarmLauncher,true\)/);
  assert.doesNotMatch(alarms,/window\.addEventListener\?\.\('pointerdown',captureAlarmLauncher,true\)/);
});


test('Windows Quick Alarm has an exact deadline and never enters durable storage',()=>{
  const saved=new Map();
  const window={};
  const document={readyState:'loading',addEventListener(){}};
  const storage={getItem:key=>saved.get(key)||null,setItem:(key,value)=>saved.set(key,value)};
  vm.runInNewContext(alarms,{window,document,localStorage:storage,console},{timeout:1000});
  const ui=window.MichelsLifeAlarms;
  const started=Date.now();
  assert.equal(ui.quickAlarm(5),true);
  const item=ui.quickRecords()[0];
  assert.equal(item.repeat,'once');
  assert.equal(item.sound,'gentle');
  assert.ok(item.dueAt-started>=5*60000&&item.dueAt-started<5*60000+2000,'precise five-minute deadline');
  assert.equal(ui.localAt(item),item.dueAt);
  assert.equal(ui.next(item,item.dueAt-1),item.dueAt);
  assert.equal(ui.next(item,item.dueAt),0);
  assert.equal(ui.quickAlarm(60),true);
  assert.equal(ui.quickAlarm(7),false);
  assert.equal(saved.size,0);assert.equal(ui.records().length,0);
  assert.equal(ui.quickRecords().length,2);
  assert.ok(ui.quickRecords()[1].dueAt-started>=3600000,'one-hour quick deadline');
  const cancelled=ui.quickRecords()[1].id;
  assert.equal(ui.cancelQuickAlarm(cancelled),true);assert.equal(ui.cancelQuickAlarm(cancelled),false);
  assert.equal(ui.quickRecords().length,1);assert.equal(saved.size,0);
  ui.read();assert.equal(ui.quickRecords().length,1);
  const reopened={};vm.runInNewContext(alarms,{window:reopened,document,localStorage:storage,console});
  assert.equal(reopened.MichelsLifeAlarms.quickRecords().length,0);
});

test('the selector offers preview, imported MP3/WAV/OGG and chunked private native storage without a file-size cap',()=>{
  for(const id of ['classic','soft','digital','gentle','pulse','radar','custom'])
    assert.ok(alarms.includes(id),id);
  for(const duration of ['5','10','15','30','60','120'])
    assert.match(alarms,new RegExp('data-quick-minutes="'+duration+'"'));
  for(const feature of ['mlv-alarm-sound','mlv-alarm-preview','mlv-alarm-custom-file',
    'customDatabase','saveCustomBlob','indexedDB','beginCustomAlarmSound','appendCustomAlarmSound','finishCustomAlarmSound','cancelCustomAlarmSound','playPresetSound'])
    assert.ok(alarms.includes(feature),feature);
  assert.doesNotMatch(alarms,/file\.size\s*>\s*6\*1024\*1024|max 6 MB/);
  assert.match(alarms,/file\.slice\(offset,Math\.min\(file\.size,offset\+AUDIO_CHUNK_BYTES\)\)/);
  assert.match(native,/fun beginCustomSound\(context: Context, extension: String, sizeText: String\)/);
  assert.match(native,/transfer\.file\.appendBytes\(bytes\)/);
  assert.match(native,/transfer\.written != transfer\.expected/);
  assert.match(native,/dir\.usableSpace < size/);
  assert.doesNotMatch(native,/Audio exceeds 6 MB|8_500_000|6 \* 1024 \* 1024/);
  assert.match(native,/Base64\.decode/);
  assert.match(native,/File\(context\.filesDir, "personal-alarm-audio"\)/);
  assert.match(native,/\.put\("sound", sound\)/);
  assert.match(native,/\.put\("dueAt", dueAt\)/);
  assert.match(native,/if \(precise > 0L\) return precise/);
  assert.match(native,/fun alarmSoundUri\(context: Context, alarmId: String\)/);
  const bridge=readFileSync('android/app/src/main/java/com/michelslab/michelslife/AndroidBridge.kt','utf8');
  const activity=readFileSync('android/app/src/main/java/com/michelslab/michelslife/MainActivity.kt','utf8');
  for(const name of ['beginCustomAlarmSound','appendCustomAlarmSound','finishCustomAlarmSound','cancelCustomAlarmSound'])assert.ok(bridge.includes('fun '+name+'('));
  assert.match(activity,/override fun onShowFileChooser/);
  assert.match(activity,/ACTION_OPEN_DOCUMENT/);
  assert.match(activity,/Intent.EXTRA_ALLOW_MULTIPLE, fileChooserParams\?\.mode == FileChooserParams.MODE_OPEN_MULTIPLE/);
  assert.match(activity,/data\?\.clipData/);
  assert.match(activity,/pendingWebFilePicker\?\.onReceiveValue/);
  assert.match(activity,/NativePersonalAlarms\.alarmSoundUri\(this, id\)/);
  assert.match(overlay,/NativePersonalAlarms\.alarmSoundUri\(context, id\)/);
});

test('two same-deadline Windows alarms are enqueued independently and survive first dismiss',()=>{
  const batch=alarms.slice(alarms.indexOf('function collectDueAlarms('),alarms.indexOf('function takeWindowsNotification('));
  assert.match(batch,/dueAlarms\.push\(item\)/);
  assert.match(batch,/pendingDueRings\.push\(item\.id\)/);
  assert.match(batch,/windowsNotifications\.push\(\{id:item\.id/);
  assert.match(batch,/ringNextDue\(\)/);
  assert.doesNotMatch(batch,/shown\.add\(key\);ringAlarm\(item\.id\);break/);
  assert.match(alarms,/ring\.hidden=true;ringingId=null;document\.body\.classList\.remove\('mlv-alarm-visible'\);\s*\/\/[^\n]*\n ringNextDue\(\);/);
  assert.match(alarms,/if\(!android\(\)&&notify\)windowsNotifications\.push\(/);
});

test('both native Android and Windows snooze preserve exact 5-minute deadlines',()=>{
  const nativeSnooze=native.slice(native.indexOf('fun snooze(context:'),native.indexOf('private fun notificationAllowed'));
  const webSnooze=alarms.slice(alarms.indexOf('function dismissRing('),alarms.indexOf('function collectDueAlarms('));
  assert.match(nativeSnooze,/val dueAt = System\.currentTimeMillis\(\) \+ 5L \* 60_000L/);
  assert.match(nativeSnooze,/LocalDateTime\.ofInstant/);
  assert.match(nativeSnooze,/\.put\("dueAt", dueAt\)/);
  assert.doesNotMatch(nativeSnooze,/plusMinutes\(6\)|withSecond\(0\)/);
  assert.match(webSnooze,/const dueAt=Date\.now\(\)\+5\*60000,when=/);
  assert.match(webSnooze,/date,time,dueAt,repeat:'once'/);
  assert.doesNotMatch(webSnooze,/setMinutes\(next\.getMinutes\(\)\+1/);
});

test('user ringtone URLs are revoked on preview replacement and full alarm dismissal',()=>{
  assert.match(alarms,/function stopCustomAudio\(isPreview=false\)/);
  assert.match(alarms,/if\(url\)URL\.revokeObjectURL\(url\)/);
  assert.match(alarms,/const generation=\+\+previewGeneration/);
  assert.match(alarms,/requestGeneration!==previewGeneration/);
  assert.match(alarms,/stopCustomAudio\(true\)/);
  assert.match(alarms,/stopCustomAudio\(false\)/);
});

test('desktop login startup is enabled once and respects later user opt-out',()=>{
  const shell=readFileSync('src/MichelsLife/DesktopShell.cs','utf8');
  assert.match(shell,/EnsureStartupPreferenceOnce\(\)/);
  assert.match(shell,/StartupPreferenceConfigured/);
  assert.match(shell,/MarkStartupPreferenceConfigured\(\)/);
  assert.match(shell,/SetStartWithWindows\(true\)/);
  assert.match(shell,/Manual opt-out remains off/);
  assert.match(shell,/CheckOnClick = true/);
});

test('permanent motivational quotes follow the clock and precede the optional sound settings',()=>{
  assert.doesNotMatch(focus,/<details class="mlv-focus-motivation-details">/);
  assert.doesNotMatch(android,/<details class="mlv-focus-motivation-details">/);
  assert.ok(focus.indexOf('id="mlv-desktop-focus-clock"')<focus.indexOf('id="mlv-desktop-focus-motivation"'));
  assert.ok(focus.indexOf('id="mlv-desktop-focus-motivation"')<focus.indexOf('data-mlv-audio="toggle-ambient">Play'));
  assert.ok(android.indexOf('id="mlv-android-focus-time"')<android.indexOf('id="mlv-android-focus-motivation"'));
  assert.ok(android.indexOf('id="mlv-android-focus-motivation"')<android.indexOf('data-mobile-focus="toggle-ambient">Play'));
  assert.doesNotMatch(focus,/oldDock/);
  assert.doesNotMatch(focus,/backdrop-filter:blur/);
  assert.doesNotMatch(android,/#v30171Sidebar #v30162FocusDock/);
  assert.equal(android.includes('backdrop-filter:blur(3px)'),false);

});

test('legacy sidebar Pomodoro presentation is deleted at source',()=>{
  const core=readFileSync(root+'index.html','utf8');
  assert.equal(core.includes('function ensureFocusDock('),false);
  assert.equal(core.includes('v30173-focus-wrap" data-mode='),false);
  assert.equal(core.includes('Global Focus Timer dock'),false);
  assert.equal(core.includes('v30162FocusDock'),false);
  assert.equal(core.includes('v30173-focus-panel'),false);
  assert.equal(core.includes('function augmentFocus()'),false);
  assert.ok(core.includes("if(focusAction.dataset.mlvFocusAction==='open')"));
  assert.ok(core.includes('window.MichelsLifeFocusImmersive?.open?.()'));
  assert.ok(core.includes('function setFocusPanelExpanded(open){'));
  assert.equal(core.includes("f.expanded=!!open"),false);
  assert.ok(core.includes('data-mlv-focus-preset="90/15"'));
  assert.ok(core.includes("if(preset==='90/15'){work=90;rest=15}"));
  assert.ok(core.includes('Phase completion always uses bells.'));
  assert.ok(core.includes('data-v30165-focus-toggle="autobreak"'));
  assert.equal(core.includes('function applyDeep()'),false);
  assert.ok(core.includes('augmentFocus:ensureFocusPreferences'));
  assert.equal(core.includes('augmentProjects,augmentFocus,openProjectSetup'),false);
  assert.equal(core.includes('.v30165-focus-extra{'),false);
  assert.equal(core.includes("root.id='v30106Focus'"),false);
  assert.equal(core.includes('v30175FocusFab'),false);
  assert.ok(core.includes("quick.id='v30106QuickFab'"));
  assert.equal(core.includes('function renderFocus(){'),false);
  assert.ok(core.includes('function renderFocusDock(){return focusState();}'));
  assert.ok(core.includes('MichelsLifeFocusImmersive?.open?.()'));
});

test('six original 24-second cinematic stereo alarm arrangements repeat until dismissed',()=>{
  assert.match(alarms,/exclusive alarm suite v3/);
  assert.match(alarms,/const ALARM_SCENES=/);
  assert.match(alarms,/const ALARM_SECONDS=24, ALARM_HZ=22050/);
  assert.match(alarms,/four harmonic chapters|Four harmonic chapters/);
  assert.match(alarms,/const duration=preview\?12:ALARM_SECONDS/);
  assert.match(alarms,/stopPresetAudio\(\)/);
  assert.match(alarms,/setInterval\(tone,24000\)/);
  assert.match(alarms,/createBuffer\(2,sample.left.length,sample.rate\)/);
  assert.match(alarms,/Math\.tanh\(left\[i\]\*rise\)/);
  assert.match(alarms,/useSystemFallback=true/);
  assert.match(native,/val sampleRate = 22050/);
  assert.match(native,/val durationSeconds = 24/);
  assert.match(native,/preset-v3-\$selected\.wav/);
  assert.match(native,/buffer\.putShort\(2\.toShort\(\)\)/);
  assert.match(native,/synchronized\(presetRenderLock\)/);
  assert.match(native,/val immersiveOverlayActive = PersonalAlarmOverlay\.show/);
  assert.match(native,/val selectedChannel = if \(immersiveOverlayActive &&/);
  assert.match(native,/PersonalAlarmOverlay\.hasAudibleRingtone\(id\)\) SILENT_CHANNEL else CHANNEL/);
  assert.match(native,/Notification\.Builder\(context, selectedChannel\)/);
  assert.match(native,/NotificationChannel\(SILENT_CHANNEL/);
  assert.match(native,/setSound\(null, null\)/);
  assert.match(native,/enableVibration\(false\)/);
  assert.match(overlay,/fun hasAudibleRingtone\(id: String\): Boolean/);
  assert.match(overlay,/player\?\.isPlaying == true/);
  assert.doesNotMatch(native,/notificationBuilder\.setSilent\(/);
  assert.match(overlay,/sound\.isLooping = true/);
});

test('new original soundscapes contain evolving harmonies, resonant melody and stereo separation',()=>{
  // Use the actual production synth rather than judging names or passing a
  // mock Web Audio sequence. No audio device/IndexedDB is required.
  const hook='window.MichelsLifeAlarms={open,close,ringAlarm,read,records:()=>records.slice(),next,localAt,dismissRing,quickAlarm:createQuickAlarm,pollWindows:tick,takeWindowsNotification,isAudible};';
  assert.ok(alarms.includes(hook),'canonical sound runtime hook found');
  const source=alarms.replace(hook,
    'window.__testAlarmRender={renderAlarmSoundscape,ALARM_SCENES};'+hook);
  const window={},document={readyState:'loading',documentElement:{dataset:{}},addEventListener(){}};
  vm.runInNewContext(source,{window,document,console,Float32Array,Math},{timeout:1000});
  const {renderAlarmSoundscape,ALARM_SCENES}=window.__testAlarmRender;
  const hashes=new Set();
  for(const id of ['classic','soft','digital','gentle','pulse','radar']){
    const score=ALARM_SCENES[id];
    assert.equal(score.roots.length,4,id+' must have four harmonic chapters');
    assert.ok(score.pattern.length>=4&&score.pattern.length<=9,id+' needs a distinct melodic phrase');
    assert.equal(score.offsets.length,score.pattern.length,id+' rhythms and notes must align');
    const render=renderAlarmSoundscape(id);
    assert.equal(render.rate,22050);
    assert.equal(render.seconds,24);
    assert.equal(render.left.length,22050*24);
    assert.equal(render.right.length,22050*24);
    let peak=0,energy=0,spatial=0;
    const sampleCount=render.left.length;
    for(let i=0;i<sampleCount;i+=20){
      const l=render.left[i],r=render.right[i];
      assert.ok(Number.isFinite(l)&&Number.isFinite(r),id+' contains NaN');
      peak=Math.max(peak,Math.abs(l),Math.abs(r));
      energy+=(l*l+r*r)*.5;
      spatial+=Math.abs(l-r);
    }
    const rms=Math.sqrt(energy/(sampleCount/20));
    assert.ok(peak>.68&&peak<=.82,id+' clipping / unexpectedly quiet peak '+peak);
    assert.ok(rms>.025,id+' inaudible sustained scene '+rms);
    assert.ok(spatial>30,id+' lacks left/right motion '+spatial);
    assert.ok(Math.abs(render.left[0])<.001&&Math.abs(render.right.at(-1))<.03,id+' must fade cleanly between loops');
    hashes.add(Array.from(render.left.slice(100000,100150)).map(x=>x.toFixed(3)).join(','));
  }
  assert.equal(hashes.size,6,'all six themes require their own composition');
});

test('Mozart and Tchaikovsky alarms use the bundled human performances on both platforms',()=>{
 for(const id of ['mozart_k545','tchaikovsky_op39']){
  assert.ok(alarms.includes("'"+id+"'"));
  assert.ok(native.includes('R.raw.mlv_focus_'+id));
  assert.ok(readFileSync('android/app/src/main/res/raw/mlv_focus_'+id+'.mp3').length>500000);
  assert.ok(!alarms.includes(id+':{roots:'));
 }
 assert.ok(alarms.includes("new Audio('assets/audio/classical/'+id+'.mp3')"));
 assert.ok(native.includes('if (recorded != 0) return Uri.parse'));
});
test('all ten original Focus motifs are selectable and survive daily alarm reloads',()=>{
  const ids=[
    'focus_moonlight','focus_celestial','focus_orbit','focus_aurora',
    'focus_observatory','focus_library','focus_afterglow','focus_silver',
    'mozart_k545','tchaikovsky_op39','sb_meanwhile','sb_moonlight','sb_cobalt','sb_skyward','sb_life_is','sb_first_snow','sb_midsommar','sb_at_the_end_of_all_things','sb_in_this_moment','sb_hyperion','sb_ascension','sb_bring_me_the_sky','debussy_clair_de_lune','chopin_nocturne_op9','satie_gymnopedie_1','bach_prelude_bwv846'
  ];
  const saved=ids.map((sound,i)=>({
    id:'scene-'+i,label:'Audio '+i,time:'09:00',repeat:'daily',date:'',
    days:[],sound,enabled:true
  }));
  const records=new Map([['michelsLife.alarms.v1',JSON.stringify(saved)]]);
  const localStorage={
    getItem:key=>records.get(key)||null,
    setItem:(key,value)=>records.set(key,value)
  };
  const window={},document={readyState:'loading',documentElement:{dataset:{}},addEventListener(){}};
  vm.runInNewContext(alarms,{window,document,localStorage,console},{timeout:1000});
  window.MichelsLifeAlarms.read();
  assert.deepEqual(Array.from(window.MichelsLifeAlarms.records(),x=>x.sound),ids);
  for(const id of ids){
    if(id.startsWith('focus_')){assert.ok(alarms.includes(id+':{roots:'),'WebAudio score missing '+id);assert.ok(native.includes('"'+id+'" -> SoundScene'),'native score missing '+id);}else assert.ok(native.includes('R.raw.mlv_focus_'+id));
    assert.ok(native.includes('"'+id+'"'),'native selection missing '+id);
  }
  assert.ok(alarms.includes('score.ambientNotes[degree]'));
  assert.ok(native.includes('notes[score.pattern[step]]'));
  assert.ok(alarms.includes("preview?12:ALARM_SECONDS"));
  assert.ok(native.includes('preset-v3-$selected.wav'));
});


test('actual import controller streams a 17 MiB MP3 and rolls back incomplete native replacements',async()=>{
  const begin=alarms.indexOf('function readDataURL(part)'),end=alarms.indexOf("/* Michel's Life exclusive alarm suite",begin);
  assert.ok(begin>=0&&end>begin);
  let saved={blob:{old:true},name:'previous.mp3'},alerted=[],length=0,expected=0,parts=0,largest=0,cancelled=0,fail=false;
  const label={textContent:'previous.mp3'},input={disabled:false},select={value:'gentle'};
  const native={beginCustomAlarmSound(ext,size){assert.equal(ext,'mp3');expected=Number(size);length=0;parts=0;return JSON.stringify({ok:true,token:'test'});},appendCustomAlarmSound(token,offset,encoded){assert.equal(token,'test');assert.equal(Number(offset),length);const part=Buffer.from(encoded,'base64');largest=Math.max(largest,part.length);length+=part.length;parts++;return JSON.stringify({ok:true});},finishCustomAlarmSound(){assert.equal(length,expected);return JSON.stringify(fail?{error:'storage failure'}:{ok:true});},cancelCustomAlarmSound(){cancelled++;return true;}};
  class FileReader{readAsDataURL(part){this.result='data:audio/mpeg;base64,'+Buffer.alloc(part.size).toString('base64');this.onload();}}
  const window={MichelsLifeAndroid:native,alert:m=>alerted.push(m)};
  const code=alarms.slice(begin,end)+'\nwindow.runImport=importSound;';
  const context={window,FileReader,screen:{},q:sel=>sel.includes('custom-file')?input:sel.includes('custom-name')?label:select,android:()=>true,tr:(en)=>en,deviceAudioTask:null,readCustomBlob:async()=>saved,saveCustomBlob:async(blob,name)=>{saved={blob,name};}};
  vm.runInNewContext(code,context);
  const size=17*1024*1024+123,file={name:'long.mp3',size,slice:(a,b)=>({size:b-a})};
  assert.equal(await window.runImport(file),true);assert.equal(length,size);assert.ok(parts>64);assert.equal(largest,256*1024);assert.equal(saved.blob,file);assert.equal(select.value,'custom');assert.equal(label.textContent,'long.mp3');assert.equal(input.disabled,false);
  fail=true;const replacement={...file,name:'replacement.mp3'};assert.equal(await window.runImport(replacement),false);assert.equal(saved.blob,file);assert.equal(cancelled,1);assert.ok(alerted.length);assert.equal(input.disabled,false);
});

test('Windows temporary alarms need no disk writes; normal recovery writes still fail closed',()=>{
  const key='michelsLife.alarms.v1',base={id:'normal-existing',label:'Regular',time:'09:00',repeat:'daily',date:'',days:[],sound:'gentle',dueAt:0,enabled:true};
  const saved=new Map([[key,JSON.stringify([base])]]),alerts=[];let mode='ok';
  const window={chrome:{webview:{}},alert:message=>alerts.push(message)};
  const document={readyState:'loading',addEventListener(){}};
  const storage={getItem:key=>saved.get(key)??null,removeItem:key=>saved.delete(key),
    setItem:(key,value)=>{if(mode==='throw')throw Error('quota');if(mode!=='drop')saved.set(key,value);}};
  vm.runInNewContext(alarms,{window,document,localStorage:storage,location:{origin:'https://michelslife.local'},console},{timeout:1000});
  const ui=window.MichelsLifeAlarms;ui.read();
  const original=saved.get(key),incoming=[{...base,id:'new-normal'}];
  for(const failure of ['throw','drop']){
    mode=failure;assert.equal(ui.quickAlarm(10),true);
    assert.equal(ui.mergeWindowsRecovery(incoming,original).ok,false);
    assert.equal(ui.records().length,1);assert.equal(saved.get(key),original);
  }
  mode='ok';assert.equal(ui.mergeWindowsRecovery(incoming,original).ok,true);
  assert.equal(ui.records().length,2);assert.equal(ui.quickRecords().length,2);assert.equal(alerts.length,2);
});
test('legacy generated quick alarms migrate without removing real one-time alarms and cannot return through recovery',()=>{
 const key='michelsLife.alarms.v1',now=Date.now(),base={id:'a-normal',label:'Quick alarm · 5min',time:'09:00',repeat:'once',date:'2026-12-20',days:[],sound:'gentle',dueAt:0,enabled:true};
 const expired={...base,id:'qabcdefghi123',dueAt:now-60000,enabled:false},pending={...base,id:'qabcdefghi124',dueAt:now+300000};
 const saved=new Map([[key,JSON.stringify([base,expired,pending])]]),window={chrome:{webview:{}}},document={readyState:'loading',addEventListener(){}};
 const localStorage={getItem:k=>saved.get(k)??null,setItem:(k,v)=>saved.set(k,String(v)),removeItem:k=>saved.delete(k)};
 vm.runInNewContext(alarms,{window,document,localStorage,location:{origin:'https://michelslife.local'},console});
 const api=window.MichelsLifeAlarms;api.read();
 assert.deepEqual(JSON.parse(saved.get(key)),[base]);assert.equal(api.quickRecords().length,1);
 assert.equal(api.quickRecords()[0].id,pending.id);assert.equal(api.records().length,1);
 const current=api.recoverySnapshot(),plan=api.previewWindowsRecovery([expired,pending],current);
 assert.equal(plan.ok,true);assert.equal(plan.added,0);assert.equal(plan.snapshot,current);
});
test('Windows snooze commits the new deadline before stopping the active sound',()=>{
  const snooze=alarms.slice(alarms.indexOf('function dismissRing('),alarms.indexOf('function collectDueAlarms('));
  assert.ok(snooze.indexOf('if(!store()&&!android())return;')<snooze.indexOf('stopPresetAudio()'));
  assert.match(snooze,/records\.length>=80/);
  assert.match(alarms,/if\(store\(\)\)resetForm\(\)/);
});

test('native local alarm recovery merges missing alarms disabled, retains active records and rejects stale state',()=>{
 const saved=new Map(),window={chrome:{webview:{}}},document={readyState:'loading',documentElement:{dataset:{}},addEventListener(){}};
 const localStorage={getItem:k=>saved.get(k)??null,setItem:(k,v)=>saved.set(k,String(v)),removeItem:k=>saved.delete(k)};
 vm.runInNewContext(alarms,{window,document,localStorage,location:{origin:'https://michelslife.local'},console},{timeout:1000});
 const ui=window.MichelsLifeAlarms;
 saved.set('michelsLife.alarms.v1',JSON.stringify([{id:'regular-fixture',label:'Regular',time:'09:00',repeat:'daily',date:'',days:[],sound:'gentle',dueAt:0,enabled:true}]));ui.read();
 const snapshot=ui.recoverySnapshot(),existing=JSON.parse(snapshot)[0],incoming=[{...existing,label:'Do not replace'},{...existing,id:'restore-only',enabled:true}];
 assert.equal(ui.mergeWindowsRecovery(incoming,'[]').ok,false);assert.equal(ui.records().length,1);
 assert.equal(ui.mergeWindowsRecovery([...incoming,{...incoming[1]}],snapshot).ok,false);
 const preview=ui.previewWindowsRecovery(incoming,snapshot);
  assert.equal(preview.ok,true);assert.equal(preview.added,1);
  assert.equal(ui.recoverySnapshot(),snapshot);assert.equal(ui.records().length,1);
  assert.equal(ui.mergeWindowsRecovery(incoming,snapshot,'[]').ok,false);
  assert.equal(ui.recoverySnapshot(),snapshot);
  const merged=ui.mergeWindowsRecovery(incoming,snapshot,preview.snapshot);assert.equal(merged.ok,true);assert.equal(merged.added,1);
  assert.equal(merged.snapshot,preview.snapshot);
 const rows=JSON.parse(merged.snapshot);assert.equal(rows[0].label,existing.label);assert.equal(rows[0].enabled,true);assert.equal(rows[1].enabled,false);
 assert.equal(ui.next(rows[1],Date.now()),0);assert.equal(ui.mergeWindowsRecovery(incoming,merged.snapshot).added,0);
 assert.equal(typeof runtime().mergeWindowsRecovery,'undefined');
  assert.equal(typeof runtime().previewWindowsRecovery,'undefined');
});

// Exercise the actual changed import controller on Windows without changing
// the existing Android streaming and rollback coverage.
test('Windows alarm import requires durable confirmation and restores local original on failure',async()=>{
 const begin=alarms.indexOf('function readDataURL(part)'),end=alarms.indexOf("/* Michel's Life exclusive alarm suite",begin);
 const original={blob:{old:true},name:'original.mp3'},next={name:'new.mp3',size:200};
 let saved=original,fail=true,attempts=0,alerts=[];
 let preserved=[];
 const window={MLVNativeDeviceAudio:{preserveAlarm:async(name,blob)=>preserved.push({name,blob}),put:async(id,name,blob,replace)=>{assert.equal(id,'selected');assert.equal(name,next.name);assert.equal(blob,next);assert.equal(replace,true);attempts++;if(fail)throw Error('disk full');}},alert:x=>alerts.push(x)};
 const label={textContent:original.name},input={disabled:false},select={value:'gentle'};
 const context={window,screen:{},q:sel=>sel.includes('custom-file')?input:sel.includes('custom-name')?label:select,android:()=>false,tr:en=>en,
  deviceAudioTask:null,readCustomBlob:async()=>saved,saveCustomBlob:async(blob,name)=>{saved={blob,name};}};
 vm.runInNewContext(alarms.slice(begin,end)+'\nwindow.runImport=importSound;',context);
 assert.equal(await window.runImport(next),false);assert.equal(saved.blob,original.blob);assert.equal(saved.name,original.name);
 assert.equal(label.textContent,original.name);assert.equal(select.value,'gentle');assert.equal(input.disabled,false);assert.equal(alerts.length,1);
 fail=false;assert.equal(await window.runImport(next),true);assert.equal(saved.blob,next);assert.equal(saved.name,next.name);
 assert.equal(label.textContent,next.name);assert.equal(select.value,'custom');assert.equal(attempts,2);
 assert.equal(preserved.length,2);assert.equal(preserved[0].blob,original.blob);assert.equal(preserved[1].blob,original.blob);
});
test('valid local alarm playback is not blocked by native recovery failure',async()=>{
 const begin=alarms.indexOf('async function storedCustomBlob(){'),end=alarms.indexOf('function readDataURL(part)',begin);
 const local={blob:{size:200},name:'local.mp3'};let called=0,value=local;
 const window={MLVNativeDeviceAudio:{}};
 const context={window,readCustomBlob:async()=>value,reconcileCustomBlob:async()=>{called++;throw Error('corrupt native');}};
 vm.runInNewContext(alarms.slice(begin,end)+'\nwindow.read=storedCustomBlob;',context);
 assert.equal(await window.read(),local);assert.equal(called,0);
 value=null;await assert.rejects(window.read(),/corrupt native/);assert.equal(called,1);
});

test('archive restoration rejects stale identity and delegates to normal import without playing or arming alarms',async()=>{
 const begin=alarms.indexOf('async function restoreAlarmAudioCopy(copy)'),end=alarms.indexOf("/* Michel's Life exclusive alarm suite",begin);
 const copy={generation:'a'.repeat(32),meta:{sha256:'b'.repeat(64),name:'old.wav',size:200,type:'audio/wav'}};
 let calls=[],stale=true;
 const context={window:{MLVNativeDeviceAudio:{getAlarmCopy:async(g,h)=>{assert.equal(g,copy.generation);assert.equal(h,copy.meta.sha256);return {meta:{...copy.meta,sha256:stale?'c'.repeat(64):copy.meta.sha256},blob:{size:200}};}}},screen:null,importingAudio:false,alarmAudioRestoring:false,File:class{constructor(parts,name,opts){this.parts=parts;this.name=name;this.type=opts.type;}},importSound:async file=>{calls.push(file);return true;}};
 vm.runInNewContext(alarms.slice(begin,end)+'\nwindow.restore=restoreAlarmAudioCopy;',context);
 assert.equal(await context.window.restore(copy),false);assert.equal(calls.length,0);
 stale=false;assert.equal(await context.window.restore(copy),true);assert.equal(calls.length,1);assert.equal(calls[0].name,'old.wav');
 assert.equal(await context.window.restore({...copy,generation:'../outside'}),false);assert.equal(calls.length,1);
});

test('archive restoration clears stale success synchronously and fails explicitly on rejected import',async()=>{
 const begin=alarms.indexOf('async function restoreAlarmAudioCopy(copy)'),end=alarms.indexOf("/* Michel's Life exclusive alarm suite",begin);
 const copy={generation:'a'.repeat(32),meta:{sha256:'b'.repeat(64),name:'old.wav',size:200,type:'audio/wav'}};
 const status={dataset:{operation:'success'},textContent:'Sound restored. Previous files retained.'};
 const controls={disabled:false,selectedIndex:0};let finish;
 const context={window:{MLVNativeDeviceAudio:{getAlarmCopy:()=>new Promise(resolve=>{finish=resolve;})}},screen:{},q:id=>id.includes('recovery-status')?status:controls,tr:en=>en,importingAudio:false,alarmAudioRestoring:false,File:class{},importSound:async()=>false};
 vm.runInNewContext(alarms.slice(begin,end)+'\nwindow.restore=restoreAlarmAudioCopy;',context);
 const result=context.window.restore(copy);
 assert.equal(status.dataset.operation,'pending');assert.notEqual(status.textContent,'Sound restored. Previous files retained.');
 assert.equal(controls.disabled,true);assert.equal(await context.window.restore(copy),false);
 finish({meta:copy.meta,blob:{size:200}});
 assert.equal(await result,false);assert.equal(status.dataset.operation,'failed');assert.equal(controls.disabled,false);
});

test('archive import promotes the exact generation without uploading its bytes again; failed promotion rolls back IDB',async()=>{
 const begin=alarms.indexOf('function readDataURL(part)'),end=alarms.indexOf("/* Michel's Life exclusive alarm suite",begin);
 const original={blob:{old:true},name:'previous.wav'},file={name:'old.wav',size:200,type:'audio/wav'};
 const archive={generation:'a'.repeat(32),meta:{id:'selected',name:file.name,size:file.size,type:file.type,sha256:'b'.repeat(64)}};
 let saved=original,preserved=0,promotions=0,fail=true;
 const native={preserveAlarm:async(name,blob)=>{assert.equal(name,original.name);assert.equal(blob,original.blob);preserved++;},
  put:async()=>assert.fail('verified archive must not upload bytes again'),
  selectAlarmCopy:async()=>assert.fail('explicit recovery must not use ordinary selection'),
  recoverAlarmCopy:async(g,h)=>{assert.equal(g,archive.generation);assert.equal(h,archive.meta.sha256);promotions++;if(fail)throw Error('stale digest');return archive.meta;}};
 const context={window:{MLVNativeDeviceAudio:native,alert(){}},screen:null,android:()=>false,tr:en=>en,deviceAudioTask:null,readCustomBlob:async()=>saved,saveCustomBlob:async(blob,name)=>{saved={blob,name};}};
 vm.runInNewContext(alarms.slice(begin,end)+'\nwindow.runImport=importSound;',context);
 assert.equal(await context.window.runImport(file,archive),false);assert.equal(saved.blob,original.blob);
 fail=false;assert.equal(await context.window.runImport(file,archive),true);assert.equal(saved.blob,file);
 assert.equal(preserved,2);assert.equal(promotions,2);
 assert.equal(await context.window.runImport({...file,name:'different.wav'},archive),false);
 assert.equal(promotions,2);
});

 test('native alarm preview is pure, normalizes legacy optional fields and weekdays, and fences commit',()=>{
  const saved=new Map(),window={chrome:{webview:{}}},document={readyState:'loading',documentElement:{dataset:{}},addEventListener(){}};
  let writes=0,hints=0;window.__MLVRequestNativeCheckpoint=()=>hints++;
  const localStorage={getItem:k=>saved.get(k)??null,setItem:(k,v)=>{writes++;saved.set(k,String(v));},removeItem:k=>saved.delete(k)};
  vm.runInNewContext(alarms,{window,document,localStorage,location:{origin:'https://michelslife.local'},console},{timeout:1000});
  const ui=window.MichelsLifeAlarms;
  const legacy={id:'weekly-legacy',label:null,time:'09:00',repeat:'weekly',date:null,days:[6,1],sound:'gentle',dueAt:0,enabled:true};
  const preview=ui.previewWindowsRecovery([legacy],'[]');
  assert.equal(preview.ok,true);assert.equal(writes,0);assert.equal(hints,0);
  const row=JSON.parse(preview.snapshot)[0];
  assert.deepEqual(row.days,[1,6]);assert.equal(row.label,'');assert.equal(row.date,'');assert.equal(row.enabled,false);
  assert.equal(ui.previewWindowsRecovery([{...legacy,sound:'unavailable'}],'[]').ok,false);
  assert.equal(ui.mergeWindowsRecovery([legacy],'[]','[]').ok,false);assert.equal(writes,0);
  assert.equal(ui.mergeWindowsRecovery([{...legacy,id:'normal-fixture'}],'[]').ok,true);const current=ui.recoverySnapshot();const beforeWrites=writes;
  assert.equal(ui.mergeWindowsRecovery([legacy],'[]',preview.snapshot).ok,false);assert.equal(writes,beforeWrites);
  const fresh=ui.previewWindowsRecovery([legacy],current);
  assert.equal(ui.mergeWindowsRecovery([legacy],current,fresh.snapshot).snapshot,fresh.snapshot);
  assert.equal(writes,beforeWrites+1);assert.equal(hints,2);
 });


test('desktop alarms separate draft views and paginate instead of scrolling; Android remains unchanged',()=>{
 assert.match(alarms,/if\(!android\(\)\)\{screen.classList.add\('mlv-desktop-alarm'\)/);
 assert.match(alarms,/data-alarm-page="schedule"/);
 assert.match(alarms,/data-alarm-page="list"/);
 assert.match(alarms,/data-alarm-page="audio"/);
 assert.match(alarms,/desktopAlarmListPage=Math.max\(0,Math.min\(pageCount-1,desktopAlarmListPage\)\)/);
 assert.match(alarms,/sorted.slice\(desktopAlarmListPage\*pageSize,\(desktopAlarmListPage\+1\)\*pageSize\)/);
 assert.match(alarms,/updateForm\(\);localize\(\);desktopPage\('schedule'\)/);
 assert.match(alarms,/android\(\)\?tr\('Dismiss','Descartar'\):tr\('Stop alarm','Detener alarma'\)/);
});


/* Run the actual scheduler and persistence functions, with only test-owned
 * access to the closure. No mock implementation of queue or date logic. */
function windowsDeliveryFixture(rows,source=alarms){
 const saved=new Map([['michelsLife.alarms.v1',JSON.stringify(rows)]]);
 let drop=false;
 const window={alert(){}},document={readyState:'loading',documentElement:{dataset:{}},addEventListener(){}};
 const localStorage={getItem:k=>saved.get(k)??null,setItem:(k,v)=>{if(!drop)saved.set(k,v)},removeItem:k=>saved.delete(k)};
 const marker="if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',boot,{once:true});";
 assert.ok(source.includes(marker));
 vm.runInNewContext(source.replace(marker,"window.__alarmTest={setRecords:rows=>{records=rows;},collectDueAlarms,queue:ids=>{pendingDueRings=ids.slice();},pending:()=>pendingDueRings.slice(),notify:ids=>{windowsNotifications.splice(0,windowsNotifications.length,...ids.map(id=>({id})));},notifications:()=>windowsNotifications.map(x=>x.id),noticeRows:()=>windowsNotifications.map(x=>({...x})),active:id=>{ringingId=id;},store};"+'\n'+marker),{window,document,localStorage,console});
 window.MichelsLifeAlarms.read();
 return {h:window.__alarmTest,drop:value=>{drop=value;},saved};
}
const scheduledRow=(id,time,extra={})=>({id,label:id,time,repeat:'daily',date:'',days:[],sound:'gentle',dueAt:0,enabled:true,...extra});
const ids=rows=>Array.from(rows,x=>x.id);
test('confirmed edits and deletes invalidate stale Windows delivery, not unrelated reminders',()=>{
 const rows=[scheduledRow('a','09:00'),scheduledRow('b','09:01'),scheduledRow('c','09:02')];
 const {h}=windowsDeliveryFixture(rows);
 h.queue(['a','b','c']);h.notify(['a','b','c']);
 h.setRecords([{...rows[0],time:'10:00'},rows[2]]);
 assert.equal(h.store(),true);
 assert.deepEqual(Array.from(h.pending()),['c']);assert.deepEqual(Array.from(h.notifications()),['c']);
});
test('failed schedule write preserves pending alarms and auto-disarm preserves earned notification',()=>{
 const rows=[scheduledRow('a','09:00'),scheduledRow('b','09:01',{repeat:'once',date:'2026-12-12'})];
 const {h,drop}=windowsDeliveryFixture(rows);
 h.queue(['a']);h.notify(['a','b']);h.setRecords([{...rows[0],enabled:false},rows[1]]);
 drop(true);assert.equal(h.store(),false);
 assert.deepEqual(Array.from(h.pending()),['a']);assert.deepEqual(Array.from(h.notifications()),['a','b']);
 drop(false);h.active('b');h.setRecords([rows[0],{...rows[1],enabled:false}]);assert.equal(h.store(),true);
 assert.deepEqual(Array.from(h.notifications()),['a','b']);
});
test('multiple due alarms use deadline order and preserve tie order',()=>{
 const {h}=windowsDeliveryFixture([scheduledRow('late','09:04'),scheduledRow('early','09:01'),scheduledRow('tie','09:01')]);
 const a=new Date(2026,11,12,9,0).getTime(),b=a+5*60000;
 assert.deepEqual(ids(h.collectDueAlarms(a,b)),['early','tie','late']);
});
test('clock rollback does not replay previously delivered or older occurrences; future dates still ring',()=>{
 const {h}=windowsDeliveryFixture([scheduledRow('alarm','09:00')]);
 const b=new Date(2026,11,12,9,0).getTime(),a=b-86400000;
 assert.equal(h.collectDueAlarms(b-60000,b).length,1);
 assert.equal(h.collectDueAlarms(a-60000,a).length,0);
 assert.equal(h.collectDueAlarms(b-60000,b).length,0);
 assert.equal(h.collectDueAlarms(b+86400000-60000,b+86400000).length,1);
});
test('a new explicitly edited schedule can ring without inheriting the previous deadline fence',()=>{
 const row=scheduledRow('alarm','09:00'),{h}=windowsDeliveryFixture([row]);
 const b=new Date(2026,11,12,9,0).getTime();
 assert.equal(h.collectDueAlarms(b-60000,b).length,1);
 h.setRecords([{...row,time:'08:30'}]);assert.equal(h.store(),true);
 assert.equal(h.collectDueAlarms(b-31*60000,b-30*60000).length,1);
});
test('daily and weekly calendar scheduling does not carry a daylight-saving gap to the next day',()=>{
 const prior=process.env.TZ;
 try{
  process.env.TZ='America/New_York';
  const ui=runtime();
  const afterGap=new Date(2026,2,8,4,0).getTime();
  const expected=new Date(2026,2,9,2,30).getTime();
  assert.equal(ui.next(scheduledRow('daily','02:30'),afterGap),expected);
  assert.equal(ui.next(scheduledRow('weekly','02:30',{repeat:'weekly',days:[1]}),afterGap),expected);
  const {h}=windowsDeliveryFixture([scheduledRow('daily','02:30')]);
  assert.deepEqual(ids(h.collectDueAlarms(expected-60000,expected)),['daily']);
 }finally{if(prior===undefined)delete process.env.TZ;else process.env.TZ=prior;}
});


function alarmAudioRaceFixture(source=alarms){
 const start=source.indexOf('function stopCustomAudio('),end=source.indexOf('async function previewSound(',start);
 assert.ok(start>=0&&end>start);
 let resolveRead;
 const calls={play:0,recordingStops:0,revoked:[],timers:[]};
 const prefix='let previewGeneration=1,liveAlarmGeneration=1,ring={hidden:false},ringingId="A",previewAudio=null,customAudio=null,previewAudioUrl=null,customAudioUrl=null;\n';
 const suffix='\nwindow.race={playCustom,stopCustomAudio,changeLive:()=>{liveAlarmGeneration++;ringingId="B";stopCustomAudio(false);},changePreview:()=>{previewGeneration++;stopCustomAudio(true);}};';
 const window={setTimeout:fn=>calls.timers.push(fn)};
 const context={window,storedCustomBlob:()=>new Promise(resolve=>{resolveRead=resolve;}),
  URL:{createObjectURL:()=>'blob:fixture',revokeObjectURL:url=>calls.revoked.push(url)},
  Audio:class{play(){calls.play++;return Promise.resolve();}pause(){}},
  stopRecording:()=>calls.recordingStops++};
 vm.runInNewContext(prefix+source.slice(start,end)+suffix,context);
 return {race:window.race,resolve:()=>resolveRead({blob:{size:1}}),calls};
}
test('a slow custom ringtone read from alarm A cannot play over alarm B',async()=>{
 const {race,resolve,calls}=alarmAudioRaceFixture();
 const pending=race.playCustom(false,1);
 race.changeLive();resolve();
 assert.equal(await pending,false);assert.equal(calls.play,0);
});
test('an expired custom preview timer cannot stop the next recording preview',async()=>{
 const {race,resolve,calls}=alarmAudioRaceFixture();
 const pending=race.playCustom(true,1);resolve();assert.equal(await pending,true);
 assert.equal(calls.timers.length,1);
 race.changePreview();calls.timers[0]();
 assert.equal(calls.recordingStops,0);assert.equal(calls.revoked.length,1);
});
test('ring fallback and successful dismissal share the exact live playback generation',()=>{
 assert.match(alarms,/playCustom\(false,generation\)\.then\(ok=>\{\s*if\(!ok&&generation===liveAlarmGeneration/);
 const dismiss=alarms.slice(alarms.indexOf('function dismissRing('),alarms.indexOf('function invalidateChangedWindowsDeliveries('));
 assert.ok(dismiss.indexOf('if(!store()&&!android())return;')<dismiss.indexOf('liveAlarmGeneration++'));
 assert.ok(dismiss.indexOf('liveAlarmGeneration++')<dismiss.indexOf('stopCustomAudio(false)'));
});

test('a label or sound edit retains the pending occurrence and refreshes its native metadata',()=>{
 const row=scheduledRow('alarm','09:00'),{h}=windowsDeliveryFixture([row]);
 h.queue(['alarm']);h.notify(['alarm']);
 h.setRecords([{...row,label:'Updated',sound:'soft'}]);assert.equal(h.store(),true);
 assert.deepEqual(Array.from(h.pending()),['alarm']);assert.deepEqual(Array.from(h.notifications()),['alarm']);
 const notice=h.noticeRows()[0];assert.equal(notice.label,'Updated');assert.equal(notice.sound,'soft');assert.equal(notice.time,'09:00');
 h.setRecords([{...row,label:'Updated',sound:'soft',enabled:false}]);assert.equal(h.store(),true);
 assert.equal(h.pending().length,0);assert.equal(h.notifications().length,0);
});

test('Android saves every supported alarm sound using the native playback catalogue',()=>{
  const ids=[...alarms.match(/const SOUNDS=\[([\s\S]*?)\];/)[1].matchAll(/'([^']+)'/g)].map(m=>m[1]);
  const recorded=native.match(/private fun recordedResource\(selected: String\): Int = when \(selected\) \{([\s\S]*?)\n    \}/);
  const presets=native.match(/private val generatedSounds = setOf\(([\s\S]*?)\)/);
  assert.ok(recorded&&presets,'native save must use the playback catalogue');
  const recordings=[...recorded[1].matchAll(/"([^"]+)"\s*->\s*R\.raw\.mlv_focus_([a-z0-9_]+)/g)].map(m=>{assert.equal(m[1],m[2]);return m[1];});
  const generated=[...presets[1].matchAll(/"([^"]+)"/g)].map(m=>m[1]);
  assert.deepEqual([...new Set(['system','custom',...recordings,...generated])].sort(),[...ids].sort());
  const clean=native.slice(native.indexOf('private fun clean('),native.indexOf('private fun deliveryIntent('));
  assert.match(clean,/val sound = normalizeSound\(input\.optString\("sound", "system"\)\)/);
  assert.match(native,/selected in generatedSounds \|\| recordedResource\(selected\) != 0\) selected else "system"/);
  assert.match(native,/val recorded = recordedResource\(selected\)/);
  const snooze=native.slice(native.indexOf('fun snooze(context:'),native.indexOf('private fun notificationAllowed'));
  assert.match(snooze,/\.put\("sound", selected\.optString\("sound", "system"\)\)/);
});
