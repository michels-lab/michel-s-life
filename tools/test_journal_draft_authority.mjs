import fs from 'node:fs';
import assert from 'node:assert/strict';
function exercise(html,assert){
 const from=html.indexOf('function writeJournal('),end=html.indexOf('function prettyDate(',from);
 const a=html.indexOf('let journalTimer=0,journalDraft=null;'),b=html.indexOf('function openJournal(',a);
 const c=html.indexOf('function scheduleJournalSave(){',b),d=html.indexOf('function journalDates()',c);
 assert(from>=0&&end>from&&a>=0&&b>a&&c>=0&&d>c,'dated journal draft authority missing');
 const code=html.slice(from,end)+html.slice(a,b)+html.slice(c,d);
 const data=new Map(),timers=new Map(),nodes=new Map();let id=0,writes=0,checkpoints=0,deny=false,date='2026-12-10',tab='journal',board={id:'A'};
 const key='journal';const storage={getItem:k=>data.get(k)??null,setItem(k,v){if(deny)throw Error('quota');writes++;data.set(k,v)}};
 const doc={getElementById:k=>nodes.get(k)||null,querySelector:()=>null};
 const win={__MLVRequestNativeCheckpoint(){checkpoints++}};
 const api=new Function('localStorage','JOURNAL_KEY','window','document','activeTabId','journalDate','journalHistoryHTML','setTimeout','clearTimeout','initialBoard','let state=initialBoard;\n'+code+'\nreturn {scheduleJournalSave,flushJournalNow,hasPendingJournal,saveJournal,replaceBoard:b=>state=b}')(storage,key,win,doc,()=>tab,()=>date,()=>'',fn=>{timers.set(++id,fn);return id},n=>timers.delete(n),board);
 function editor(title,body){nodes.set('mlv184JournalTitle',{value:title});nodes.set('mlv184JournalBody',{value:body});nodes.set('mlv184JournalSaveState',{textContent:''});}
 editor('Draft A','First body');api.scheduleJournalSave();assert(api.hasPendingJournal(),'draft not captured');
 nodes.clear();date='2026-12-11';tab='dashboard';api.flushJournalNow();
 let saved=JSON.parse(data.get(key));assert(saved['2026-12-10'].title==='Draft A'&&!saved['2026-12-11'],'detached editor lost or moved draft');
 assert(!api.hasPendingJournal()&&timers.size===0,'committed draft left a stale timer');
 const count=writes;api.flushJournalNow();assert(writes===count,'idle flush mutated storage');
 tab='journal';editor('Draft B','Second body');api.scheduleJournalSave();deny=true;api.flushJournalNow();
 assert(api.hasPendingJournal()&&JSON.parse(data.get(key))['2026-12-10'].body==='First body','failed write dropped draft or existing entry');
 assert(nodes.get('mlv184JournalSaveState').textContent.includes('Could not save'),'failed save reported success');
 deny=false;api.flushJournalNow();saved=JSON.parse(data.get(key));assert(saved['2026-12-11'].body==='Second body'&&!api.hasPendingJournal(),'retry did not recover the same draft');
 const before=writes;api.saveJournal(date,'Draft B','Second body');assert(writes===before,'unchanged journal edit wrote another generation');
 editor('Old board draft','Never write into restored data');api.scheduleJournalSave();
 const restored=JSON.stringify({'2026-12-11':{title:'Restored account',body:'Protected'}});
 data.set(key,restored);api.replaceBoard({id:'B'});api.flushJournalNow();
 assert(data.get(key)===restored&&api.hasPendingJournal(),'delayed draft overwrote new board');
 editor('New account editor','Must not replace the old pending draft');assert(api.scheduleJournalSave()===false,'foreign editor replaced pending draft');
 api.replaceBoard(board);data.set(key,JSON.stringify(saved));api.flushJournalNow();
 assert(JSON.parse(data.get(key))['2026-12-11'].body==='Never write into restored data'&&!api.hasPendingJournal(),'original draft could not resume on original board');
 data.set(key,'{bad json');editor('Do not overwrite','Old content');api.scheduleJournalSave();api.flushJournalNow();assert(data.get(key)==='{bad json'&&api.hasPendingJournal(),'corrupt prior store overwritten');
 assert(checkpoints===3,'native checkpoint was not scoped to successful writes');
}

exercise(fs.readFileSync(new URL('../src/MichelsLife/frontend/index.html',import.meta.url),'utf8'),assert);
console.log('PASS: dated journal drafts, detached editor, failed write retry and corrupt store preservation');
