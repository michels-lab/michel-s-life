using System.Text.Json;
using MichelsLife;
string root=Path.Combine(Path.GetTempPath(),"mlv-recovery-test-"+Guid.NewGuid().ToString("N"));
int count=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;Console.WriteLine("PASS "+name);}
async Task Reject(Func<Task> action,string name){try{await action();}catch(Exception e) when(e is InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException){Check(true,name);return;}throw new Exception("Accepted "+name);}
string Snapshot(int xp,string journal="fixture")
{
 var board=new {missions=new[]{new{id="synthetic"}},xp};
 return JsonSerializer.Serialize(new {app="Michel's Life",type="portable",cloudPayloadVersion=2,state=board,
     localStorage=new Dictionary<string,string>{{"vida_rpg_personal_progress_v2",JsonSerializer.Serialize(board)},{"michelsLife.journal.v30184",journal}}});
}
try{
 foreach(var (raw,expected) in new (string?,string)[]{("spanish","es"),("SPANISH ","es"),("es","es"),("es-MX","es"),("es_ES","es"),("english","en"),("en-US","en"),(null,"en"),("","en"),("established","en")})
    Check(WindowsInstallerLanguage.Normalize(raw)==expected,"installer language normalization: "+(raw??"missing"));
 nint Pick(params NativeFilenameControl.Candidate[] items)=>NativeFilenameControl.Select(items);
 Check(Pick(new NativeFilenameControl.Candidate(1,1001,false,true),new NativeFilenameControl.Candidate(2,1001,true,true))==2,"filename host distinguishes two reused modern IDs");
 Check(Pick(new NativeFilenameControl.Candidate(1,1001,false,true),new NativeFilenameControl.Candidate(2,0,true,true))==2,"filename combo supports edit with no assigned ID");
 Check(Pick(new NativeFilenameControl.Candidate(3,0x480,false,true),new NativeFilenameControl.Candidate(4,1001,false,true))==3,"classic filename edit takes priority over unrelated search");
 Check(Pick(new NativeFilenameControl.Candidate(1,1001,false,true),new NativeFilenameControl.Candidate(2,1001,false,true))==0,"ambiguous unanchored IDs fail closed");
 Check(Pick(new NativeFilenameControl.Candidate(1,0,true,true),new NativeFilenameControl.Candidate(2,1001,true,true))==0,"ambiguous anchored fields fail closed");
 Check(Pick(new NativeFilenameControl.Candidate(1,0,true,false),new NativeFilenameControl.Candidate(2,1001,false,true))==2,"ineligible anchored field cannot be selected");
 Check(Pick(new NativeFilenameControl.Candidate(1,0,false,true))==0,"unrelated edit never selected");
 Check(Pick(new NativeFilenameControl.Candidate(1,1001,false,true),new NativeFilenameControl.Candidate(1,1001,false,true))==1,"duplicate enumeration cannot create false ambiguity");
 var store=new WindowsRecoveryStore(root);string a="11111111-1111-1111-1111-111111111111",b="22222222-2222-2222-2222-222222222222";
 Check(await store.SaveAsync(a,Snapshot(1)),"initial account checkpoint");
 Check((await store.ReadAsync(a,true)).Json==Snapshot(1),"first board write seeds two verified generations");
 string initialLatest=Path.Combine(store.Folder(a),"latest.checkpoint"),initialPrevious=Path.Combine(store.Folder(a),"previous.checkpoint");
 DateTime initialSaved=File.GetLastWriteTimeUtc(initialLatest);
 File.Delete(initialPrevious); // isolated interrupted seed
 Check(await store.SaveAsync(a,Snapshot(1))&&(await store.ReadAsync(a,true)).Json==Snapshot(1)&&File.GetLastWriteTimeUtc(initialLatest)==initialSaved,
       "unchanged board heals missing second generation without rotating latest");
 Check(!await store.SaveAsync(a,Snapshot(1)),"unchanged data does not rotate");
 Check(await store.SaveAsync(a,Snapshot(2)),"changed account checkpoint");
 Check((await store.ReadAsync(a,true)).Json==Snapshot(1),"prior generation preserved");
 // Failed staging or stale expected current must not rotate either generation.
 string rotateLatest=Path.Combine(store.Folder(a),"latest.checkpoint"),rotatePrevious=Path.Combine(store.Folder(a),"previous.checkpoint");
 string beforeLatest=File.ReadAllText(rotateLatest),beforePrevious=File.ReadAllText(rotatePrevious);
 await Reject(()=>VerifiedBackupFile.RotateAsync(rotateLatest,rotatePrevious,"{broken",beforeLatest),"malformed staged replacement rejected before rotation");
 try{await VerifiedBackupFile.RotateAsync(rotateLatest,rotatePrevious,beforeLatest,beforePrevious);throw new Exception("stale expected current accepted");}
 catch(IOException){Check(File.ReadAllText(rotateLatest)==beforeLatest&&File.ReadAllText(rotatePrevious)==beforePrevious,"stale current cannot rotate either generation");}
 string retainedStale=Directory.EnumerateFiles(store.Folder(a),".mlv-rotate-*").Single();
 Check(File.ReadAllText(retainedStale)==beforeLatest,"stale replace retains exact verified staged bytes");
 Check(await VerifiedBackupFile.HasUnreviewedStagesAsync(store.Folder(a)),"failed verified stage detected for review");
 File.Delete(retainedStale); // dispose this isolated fixture before later archive assertions
 if(OperatingSystem.IsWindows())
 {
  using(var locked=new FileStream(rotateLatest,FileMode.Open,FileAccess.Read,FileShare.Read))
  {
   try{await VerifiedBackupFile.RotateAsync(rotateLatest,rotatePrevious,WindowsRecoveryStore.Pack(WindowsRecoveryStore.Scope(a),Snapshot(3)),beforeLatest);throw new Exception("locked active generation replaced");}
   catch(IOException){Check(File.ReadAllText(rotateLatest)==beforeLatest&&File.ReadAllText(rotatePrevious)==beforePrevious,"Windows sharing denial preserves both verified generations");}
  }
  string retainedLocked=Directory.EnumerateFiles(store.Folder(a),".mlv-rotate-*").Single();
  Check(File.ReadAllText(retainedLocked)==WindowsRecoveryStore.Pack(WindowsRecoveryStore.Scope(a),Snapshot(3)),"sharing denial retains new verified stage");
  File.Delete(retainedLocked); // synthetic fixture only
 }
 Check(RecoveryExitPolicy.Verified("saved","verified")&&RecoveryExitPolicy.Verified("unchanged","verified"),"normal exit requires verified board and alarms");
 foreach(var outcome in new[]{"review-pending","review-held","io-failed","not-ready","navigation-or-size","no-eligible-snapshot"})
  Check(!RecoveryExitPolicy.Verified(outcome,"verified")&&!RecoveryExitPolicy.Verified("saved",outcome),"unverified close status rejected: "+outcome);
 // Close uses actual production ordering, with failure/dirty-state fixtures.
 var closeOrder=new List<string>();
 Task<bool> CloseStep(string name,bool result){closeOrder.Add(name);return Task.FromResult(result);}
 async Task<bool> Close(bool flush,bool capture,bool clean)
 {
   closeOrder.Clear();
   return await RecoveryExitPolicy.VerifyCloseAsync(()=>CloseStep("journal-flush",flush),
       ()=>CloseStep("durable-capture",capture),()=>CloseStep("journal-recheck",clean));
 }
 Check(await Close(true,true,true)&&closeOrder.SequenceEqual(new[]{"journal-flush","durable-capture","journal-recheck"}),"close drains journal before durable checkpoint and rechecks");
 Check(!await Close(false,true,true)&&closeOrder.SequenceEqual(new[]{"journal-flush"}),"unsaved journal cannot be certified by old checkpoint");
 Check(!await Close(true,false,true)&&closeOrder.SequenceEqual(new[]{"journal-flush","durable-capture"}),"durable failure blocks close gate");
 Check(!await Close(true,true,false)&&closeOrder.Count==3,"journal changed during disk capture blocks close gate");
 Check(!await RecoveryExitPolicy.VerifyCloseAsync(()=>Task.FromException<bool>(new IOException("synthetic journal failure")),
   ()=>Task.FromResult(true),()=>Task.FromResult(true)),"exception fails close gate without auto approval");
 // Actual production outgoing coordinator: every changed revision requires
 // its own proof; scope/lineage changes and continuous edits fail closed.
 string OutgoingPayload(int value,string lineage="2026-01-01T00:00:00Z")
 {
   var board=new {createdAt=lineage,missions=new[]{new{id="synthetic"}},xp=value};
   return JsonSerializer.Serialize(new {app="Michel's Life",type="portable",cloudPayloadVersion=2,state=board,
       localStorage=new Dictionary<string,string>{{"vida_rpg_personal_progress_v2",JsonSerializer.Serialize(board)}}});
 }
 var out1=new RecoveryOutgoingCheckpoint.Snapshot(a,OutgoingPayload(10),true);
 var out2=out1 with {Json=OutgoingPayload(11)};
 var out3=out1 with {Json=OutgoingPayload(12)};
 var out4=out1 with {Json=OutgoingPayload(13)};
 var out5=out1 with {Json=OutgoingPayload(14)};
 var preserved=new List<RecoveryOutgoingCheckpoint.Snapshot>();
 async Task<RecoveryOutgoingCheckpoint.Result> RunOutgoing(params RecoveryOutgoingCheckpoint.Snapshot?[] snapshots)
 {
   preserved.Clear();var reads=new Queue<RecoveryOutgoingCheckpoint.Snapshot?>(snapshots);
   return await RecoveryOutgoingCheckpoint.PreserveLatestAsync(()=>Task.FromResult(reads.Dequeue()),
     item=>{preserved.Add(item);return Task.CompletedTask;});
 }
 var outgoingResult=await RunOutgoing(out1,out2,out2);
 Check(outgoingResult.Verified&&outgoingResult.Digest==VerifiedBackupFile.ContentDigest(out2.Json)&&preserved.SequenceEqual(new[]{out1,out2}),"outgoing mutation during archive preserves exact final revision");
 outgoingResult=await RunOutgoing(out1,out2 with {Scope=b});
 Check(!outgoingResult.Verified&&outgoingResult.Outcome=="scope-changed"&&preserved.SequenceEqual(new[]{out1}),"outgoing scope change cannot inherit approval");
 outgoingResult=await RunOutgoing(out1,out2 with {Json=OutgoingPayload(11,"2026-02-02T00:00:00Z")});
 Check(!outgoingResult.Verified&&outgoingResult.Outcome=="lineage-changed"&&preserved.SequenceEqual(new[]{out1}),"outgoing board replacement cannot inherit approval");
 outgoingResult=await RunOutgoing(out1,out2,out3,out4,out5);
 Check(!outgoingResult.Verified&&outgoingResult.ChangeKind=="progress"&&preserved.SequenceEqual(new[]{out1,out2,out3,out4}),"continuously changing board bounded and not acknowledged");
 outgoingResult=await RunOutgoing(out1,null);
 Check(!outgoingResult.Verified&&preserved.SequenceEqual(new[]{out1}),"navigation or unavailable snapshot not acknowledged");
 var notEligible=out1 with {Eligible=false};
 outgoingResult=await RunOutgoing(notEligible,notEligible);
 Check(outgoingResult.Verified&&preserved.Count==0,"unfinished unchanged guest needs no outgoing archive");
 outgoingResult=await RunOutgoing(notEligible,out1,out1);
 Check(outgoingResult.Verified&&preserved.SequenceEqual(new[]{out1}),"newly eligible same lineage needs its own verified copy");
 outgoingResult=await RunOutgoing(out1,notEligible);
 Check(!outgoingResult.Verified&&outgoingResult.Outcome=="eligibility-lost"&&preserved.SequenceEqual(new[]{out1}),"configured board cannot become an unfinished guest during outgoing checkpoint");
 // Exercise the real disk archive together with the production coordinator.
 var liveFenceStore=new WindowsRecoveryStore(Path.Combine(root,"outgoing-live-fence"));
 await liveFenceStore.SaveAsync(a,OutgoingPayload(9));
 var liveFenceQueue=new Queue<RecoveryOutgoingCheckpoint.Snapshot?>(new[]{out1,out2,out2});
 var diskFence=await RecoveryOutgoingCheckpoint.PreserveLatestAsync(()=>Task.FromResult(liveFenceQueue.Dequeue()),
   item=>liveFenceStore.PreserveOutgoingAsync(item.Scope,item.Json));
 var archivedFence=new List<string>();
 foreach(var copy in (await liveFenceStore.ListVerifiedCopiesAsync(a)).Where(x=>WindowsRecoveryStore.IsOutgoingArchive(x.Archive)))
    archivedFence.Add((await liveFenceStore.ReadCopyAsync(a,copy)).Json);
 Check(diskFence.Verified&&archivedFence.Count==2&&archivedFence.Contains(out1.Json)&&archivedFence.Contains(out2.Json)&&
       (await liveFenceStore.ReadAsync(a,false)).Json==OutgoingPayload(9)&&(await liveFenceStore.ReadAsync(a,true)).Json==OutgoingPayload(9),
       "actual changing outgoing revisions independently verified on disk; originals untouched");
 await Reject(()=>RecoveryOutgoingCheckpoint.PreserveLatestAsync(()=>Task.FromResult<RecoveryOutgoingCheckpoint.Snapshot?>(out1),
     _=>throw new InvalidDataException("synthetic disk failure")),"outgoing write failure cannot acknowledge transition");
 // Simulate the files left by a process that died after verified staging
 // and one incomplete/foreign write. Neither is allowed to become live.
 string stagedBoard=await VerifiedBackupFile.StageRotationAsync(rotateLatest,WindowsRecoveryStore.Pack(WindowsRecoveryStore.Scope(a),Snapshot(3)));
 string malformedStage=Path.Combine(store.Folder(a),".mlv-backup-"+Guid.NewGuid().ToString("N")+".part");
 File.WriteAllText(malformedStage,"{incomplete");
 var abandoned=(await store.ListVerifiedCopiesAsync(a)).Single(x=>x.Interrupted==Path.GetFileName(stagedBoard));
 Check((await store.ReadCopyAsync(a,abandoned)).Json==Snapshot(3),"verified interrupted board offered explicitly");
 Check((await store.ReadAsync(a,false)).Json==Snapshot(2)&&(await store.ReadAsync(a,true)).Json==Snapshot(1),"interrupted board does not replace active generations");
 Check(!(await store.ListVerifiedCopiesAsync(a)).Any(x=>x.Interrupted==Path.GetFileName(malformedStage))&&File.ReadAllText(malformedStage)=="{incomplete","incomplete stage retained but never offered");
 await Reject(async()=>{_=await store.ReadAsync(a,false,null,"../outside");},"interrupted stage traversal rejected");
 string foreignStage=Path.Combine(store.Folder(a),".mlv-rotate-"+Guid.NewGuid().ToString("N")+".part");
 File.WriteAllText(foreignStage,WindowsRecoveryStore.Pack(WindowsRecoveryStore.Scope(b),Snapshot(8)));
 Check(!(await store.ListVerifiedCopiesAsync(a)).Any(x=>x.Interrupted==Path.GetFileName(foreignStage)),"foreign staged board excluded");
 // Test fixture only: remove these temporary inputs before existing archive-count checks.
 File.Delete(stagedBoard);File.Delete(malformedStage);File.Delete(foreignStage);
 Check(await store.SaveAsync(b,Snapshot(8)),"separate account");
 // Outgoing archive must preserve a final edit even between timer captures,
 // and cannot rotate or replace another active generation/account.
 string outgoingRoot=Path.Combine(root,"outgoing-accounts");
 var outgoing=new WindowsRecoveryStore(outgoingRoot);
 await outgoing.SaveAsync(a,Snapshot(11));
 await outgoing.SaveAsync(b,Snapshot(91));
 await outgoing.PreserveOutgoingAsync(a,Snapshot(12));
 var outgoingA=(await outgoing.ListVerifiedCopiesAsync(a)).Single(x=>x.Archive is not null);
 Check((await outgoing.ReadCopyAsync(a,outgoingA)).Json==Snapshot(12)&&
       (await outgoing.ReadAsync(a,false)).Json==Snapshot(11)&&
       (await outgoing.ReadAsync(b,false)).Json==Snapshot(91),"outgoing final edit independently archived without rotating either account");
 await outgoing.PreserveOutgoingAsync(a,Snapshot(12));
 Check((await outgoing.ListVerifiedCopiesAsync(a)).Count(x=>x.Archive is not null)==1,"unchanged outgoing checkpoint is not duplicated");
 outgoing.RequireReview(a);
 await outgoing.PreserveOutgoingAsync(a,Snapshot(13));
 Check(outgoing.ReviewPending(a)&&(await outgoing.ReadAsync(a,false)).Json==Snapshot(11)&&
       (await outgoing.ListVerifiedCopiesAsync(a)).Count(x=>x.Archive is not null)==2,"outgoing archive preserves existing recovery hold");
 string archiveOnly="88888888-8888-8888-8888-888888888888";
 await outgoing.PreserveOutgoingAsync(archiveOnly,Snapshot(21));
 Check(!outgoing.Exists(archiveOnly)&&outgoing.Any()&&outgoing.ListCopies(archiveOnly).Count==1,"outgoing-only archive discovered independently of live generations");
 Check(!await outgoing.SaveAsync(archiveOnly,Snapshot(0))&&outgoing.ReviewPending(archiveOnly),"archive-only account cannot silently seed a new live board");
 var archiveOnlyCopy=(await outgoing.ListVerifiedCopiesAsync(archiveOnly)).Single();
 string archiveOnlyPath=await outgoing.PreserveAndResumeAsync(archiveOnly,Snapshot(22))??throw new Exception("archive-only resume failed");
 Check(!outgoing.ReviewPending(archiveOnly)&&(await outgoing.ReadAsync(archiveOnly,false)).Json==Snapshot(22)&&
       (await outgoing.ReadAsync(archiveOnly,true)).Json==Snapshot(21)&&
       (await outgoing.ReadCopyAsync(archiveOnly,archiveOnlyCopy)).Json==Snapshot(21),"archive-only explicit resume seeds verified pair and retains original");
 await Reject(async()=>{_=await outgoing.ReadCopyAsync(b,outgoingA);},"outgoing account archive cannot be opened in another scope");
 var vaultStore=new WindowsRecoveryStore(Path.Combine(root,"inactive-vaults"));
 string VaultWire(params object[] entries)=>JsonSerializer.Serialize(new {entries,rejected=0});
 object VaultEntry(string key,string id,string payload)=>new {vaultKey=key,ownerId=id,backupJson=payload};
 const string vaultPrefix="michelsLife.supabase.localAccount.v30218.";
 string wire=VaultWire(VaultEntry(vaultPrefix+a,a,Snapshot(61)),VaultEntry(vaultPrefix+b,b,Snapshot(62)),VaultEntry("michelsLife.supabase.localGuest.v30218","",Snapshot(63)));
 Check(await vaultStore.ArchiveInactiveVaultsAsync(wire),"inactive vault projection archives three identity-scoped copies");
 Check(await vaultStore.ArchiveInactiveVaultsAsync(wire)&&(await vaultStore.ListVerifiedCopiesAsync(a)).Count==1,"inactive vault migration is idempotent");
 var vaultA=(await vaultStore.ListVerifiedCopiesAsync(a)).Single();
 Check((await vaultStore.ReadCopyAsync(a,vaultA)).Json==Snapshot(61)&&!vaultStore.Exists(a),"vault copy is independent of active generation");
 await Reject(async()=>{_=await vaultStore.ReadCopyAsync(b,vaultA);},"inactive vault cannot open under another owner");
 string badVaultId="cccccccc-cccc-cccc-cccc-cccccccccccc";
 Check(!await vaultStore.ArchiveInactiveVaultsAsync(VaultWire(VaultEntry(vaultPrefix+badVaultId,a,Snapshot(99)),VaultEntry(vaultPrefix+b,b,Snapshot(64))))&&vaultStore.ListCopies(b).Count==2&&vaultStore.ListCopies(badVaultId).Count==0,"mismatched vault rejected; valid neighbor preserved");
 Check(!await vaultStore.ArchiveInactiveVaultsAsync(VaultWire(VaultEntry(vaultPrefix+badVaultId,badVaultId,Snapshot(-1))))&&vaultStore.ListCopies(badVaultId).Count==0,"invalid vault payload never archived");
 Check(!await vaultStore.SaveAsync(a,Snapshot(0))&&vaultStore.ReviewPending(a),"inactive vault cannot authorize blank active replacement");
 string interruptedOutgoingOwner="bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
 string oldStage=Path.Combine(outgoing.Folder(interruptedOutgoingOwner),".outgoing-20261210000000-"+Guid.NewGuid().ToString("N"));
 Directory.CreateDirectory(oldStage);
 string oldStageFile=Path.Combine(oldStage,"latest.checkpoint");
 File.WriteAllText(oldStageFile,WindowsRecoveryStore.Pack(WindowsRecoveryStore.Scope(interruptedOutgoingOwner),Snapshot(65)));
 var recoveredStage=(await outgoing.ListVerifiedCopiesAsync(interruptedOutgoingOwner)).Single();
 Check((await outgoing.ReadCopyAsync(interruptedOutgoingOwner,recoveredStage)).Json==Snapshot(65),"verified legacy outgoing directory discovered after interrupted publication");
 Check(!await outgoing.SaveAsync(interruptedOutgoingOwner,Snapshot(0))&&outgoing.ReviewPending(interruptedOutgoingOwner)&&File.Exists(oldStageFile),"interrupted outgoing copy protects sole lineage");
 string preferencesOwner="55555555-5555-5555-5555-555555555555";
 string Prefs(string color,string lineage="2026-01-01T00:00:00Z",int records=0,string project="preserve")
 {
  var board=new {missions=Enumerable.Range(0,records).Select(i=>new{id="fixture-"+i}).ToArray(),xp=0,createdAt=lineage,
      settings=new {textColor=color,onboardingRequired=false,v30106Projects=new[]{project}}};
  return JsonSerializer.Serialize(new {app="Michel's Life",type="portable",cloudPayloadVersion=2,state=board,
      localStorage=new Dictionary<string,string>{{"vida_rpg_personal_progress_v2",JsonSerializer.Serialize(board)},{"michelsLife.textColor.v3042",color}}});
 }
 string outgoingFence="99999999-9999-9999-9999-999999999999";
 await outgoing.SaveAsync(outgoingFence,Prefs("#112233"));
 outgoing.RequireReview(outgoingFence);
 string foreignPreferences=Prefs("#778899","2026-03-01T00:00:00Z");
 string foreignMeaningful=Prefs("#778899","2026-03-01T00:00:00Z",records:1);
 await outgoing.PreserveOutgoingAsync(outgoingFence,foreignPreferences);
 await outgoing.PreserveOutgoingAsync(outgoingFence,foreignMeaningful);
 Check((await outgoing.ListVerifiedCopiesAsync(outgoingFence)).Count(x=>WindowsRecoveryStore.IsOutgoingArchive(x.Archive))==2,
       "outgoing foreign lineage remains independently recoverable");
 Check(!await outgoing.CanResumePreferencesAsync(outgoingFence,foreignPreferences),"outgoing fresh default is not consent to replace held preferences");
 Check(!await outgoing.CanResumeMeaningfulAsync(outgoingFence,foreignMeaningful),"outgoing meaningful foreign lineage cannot unlock established board");
 Check(await outgoing.CanResumePreferencesAsync(outgoingFence,Prefs("#445566"))&&await outgoing.CanResumeMeaningfulAsync(outgoingFence,Prefs("#445566",records:1)),
       "established lineage still qualifies for explicit resume");
 Check((await outgoing.ReadAsync(outgoingFence,false)).Json==Prefs("#112233")&&outgoing.ReviewPending(outgoingFence),
       "outgoing archive does not rotate active board or clear review");
 string outgoingFirst="aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
 await outgoing.PreserveOutgoingAsync(outgoingFirst,Prefs("#112233"));
 outgoing.RequireReview(outgoingFirst);
 Check(await outgoing.CanResumePreferencesAsync(outgoingFirst,Prefs("#445566"))&&!await outgoing.CanResumeMeaningfulAsync(outgoingFirst,foreignMeaningful),
       "only outgoing archive can supply its own original lineage when no established copy exists");
 Check(await store.CanCapturePreferencesAsync(preferencesOwner,Prefs("#112233"))&&await store.SaveAsync(preferencesOwner,Prefs("#112233")),"empty completed board may seed scoped preferences");
 Check(await store.CanCapturePreferencesAsync(preferencesOwner,Prefs("#445566"))&&await store.SaveAsync(preferencesOwner,Prefs("#445566")),"same-lineage preference-only changes rotate");
 Check((await store.ReadAsync(preferencesOwner,true)).Json==Prefs("#112233"),"earlier preferences retained");
 Check(!await store.CanCapturePreferencesAsync(preferencesOwner,Prefs("#778899","2026-02-01T00:00:00Z")),"different empty board lineage cannot replace preferences");
 Check(!await store.CanCapturePreferencesAsync(preferencesOwner,Prefs("#778899",project:"changed")),"unknown protected project data cannot be replaced by preference-only capture");
 var dropped=System.Text.Json.Nodes.JsonNode.Parse(Prefs("#778899"))!;
 dropped["localStorage"]!.AsObject().Remove("michelsLife.textColor.v3042");
 Check(!await store.CanCapturePreferencesAsync(preferencesOwner,dropped.ToJsonString()),"preference-only capture cannot drop existing shared key");
 await store.SaveAsync(preferencesOwner,Prefs("#445566",records:1));
 Check(!await store.CanCapturePreferencesAsync(preferencesOwner,Prefs("#778899")),"empty board cannot replace prior mission records");
 string emptyOwner="66666666-6666-6666-6666-666666666666";
 await store.SaveAsync(emptyOwner,Prefs("#112233"));
 await store.SaveAsync(emptyOwner,Prefs("#445566"));
 Check(!await store.CanResumePreferencesAsync(emptyOwner,Prefs("#445566")),"preference resume requires review hold");
 store.RequireReview(emptyOwner);
 Check(await store.CanResumePreferencesAsync(emptyOwner,Prefs("#445566"))&&await store.CanResumePreferencesAsync(emptyOwner,Prefs("#778899")),
       "explicit resume eligible for same verified empty board lineage");
 Check(!await store.CanResumePreferencesAsync(emptyOwner,Prefs("#778899","2026-03-01T00:00:00Z")),"fresh default lineage cannot unlock held preferences");
 Check(!await store.CanResumePreferencesAsync(emptyOwner,Prefs("#778899",project:"foreign")),"changed protected record cannot unlock held preferences");
 Check(await store.CanResumeMeaningfulAsync(emptyOwner,Prefs("#778899",records:1)),"meaningful same-lineage board may explicitly resume");
 Check(!await store.CanResumeMeaningfulAsync(emptyOwner,Prefs("#778899","2026-03-01T00:00:00Z",records:1)),"new lineage with meaningful records cannot bypass recovery hold");
 Check(!await store.CanResumeMeaningfulAsync(emptyOwner,Snapshot(99)),"missing lineage cannot bypass known recovery lineage");
 Check(!await store.CanResumeMeaningfulAsync(preferencesOwner,Prefs("#778899",records:1)),"meaningful resume requires explicit review hold");
 Check(!await store.CanResumePreferencesAsync(emptyOwner,dropped.ToJsonString()),"missing shared preference cannot unlock hold");
 Check(store.ReviewPending(emptyOwner)&&(await store.ReadAsync(emptyOwner,false)).Json==Prefs("#445566"),"eligibility alone does not change review or copies");
 // Exercise the real preservation transaction with an invalidated live
 // confirmation at each asynchronous boundary, not a timing-only mock.
 var fenced=new WindowsRecoveryStore(Path.Combine(root,"resume-confirmation-fence"));
 string fencedOwner="aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
 Check(await fenced.SaveAsync(fencedOwner,Snapshot(40)),"fence fixture first generation");
 Check(await fenced.SaveAsync(fencedOwner,Snapshot(41)),"fence fixture second generation");
 fenced.RequireReview(fencedOwner);
 int fenceChecks=0;
 var rejectedBefore=await fenced.PreserveAndResumeAsync(fencedOwner,Snapshot(42),()=>Task.FromResult(++fenceChecks!=1));
 Check(rejectedBefore is null&&fenceChecks==1&&fenced.ReviewPending(fencedOwner)&&
    (await fenced.ReadAsync(fencedOwner,false)).Json==Snapshot(41)&&
    (await fenced.ReadAsync(fencedOwner,true)).Json==Snapshot(40),"stale confirmation during archive cannot activate replacement");
 fenceChecks=0;
 var rejectedAfter=await fenced.PreserveAndResumeAsync(fencedOwner,Snapshot(42),()=>Task.FromResult(++fenceChecks==1));
 Check(rejectedAfter is null&&fenceChecks==2&&fenced.ReviewPending(fencedOwner),"stale confirmation after disk activation cannot release hold");
 Check(!await fenced.SaveAsync(fencedOwner,Snapshot(99)),"ordinary autosave cannot bypass failed final fence");
 var retainedFenceCopies=await fenced.ListVerifiedCopiesAsync(fencedOwner);
 bool prior41=false,prior40=false;
 foreach(var copy in retainedFenceCopies.Where(x=>x.Archive is not null))
 {
     string saved=(await fenced.ReadCopyAsync(fencedOwner,copy)).Json;
     prior41|=saved==Snapshot(41);prior40|=saved==Snapshot(40);
 }
 Check(prior41&&prior40,"failed final fence retains both original generations");
 Check(await fenced.PreserveAndResumeAsync(fencedOwner,Snapshot(43),()=>Task.FromResult(true)) is not null&&
      !fenced.ReviewPending(fencedOwner)&&(await fenced.ReadAsync(fencedOwner,false)).Json==Snapshot(43),"fresh exact confirmation can safely resume");
 Check(WindowsRecoveryStore.DescribeSnapshotChange(Snapshot(40),Snapshot(41))=="progress","fixed diagnostic identifies progress without values");
 Check(WindowsRecoveryStore.DescribeSnapshotChange(Prefs("#445566"),Prefs("#778899")) is "board-settings" or "shared-storage","fixed diagnostic identifies preferences without values");
 Check(WindowsRecoveryStore.DescribeSnapshotChange("bad","bad")=="invalid-snapshot","malformed diagnostic returns fixed category");

 var emptyArchive=await store.PreserveAndResumeAsync(emptyOwner,Prefs("#778899"));
 Check(emptyArchive is not null&&!store.ReviewPending(emptyOwner)&&(await store.ReadAsync(emptyOwner,false)).Json==Prefs("#778899")&&
       (await store.ReadAsync(emptyOwner,true)).Json==Prefs("#445566"),"confirmed preference-only resume keeps earlier generation");
 string onlyStageOwner="44444444-4444-4444-4444-444444444444";
 string onlyStage=await VerifiedBackupFile.StageRotationAsync(Path.Combine(store.Folder(onlyStageOwner),"latest.checkpoint"),WindowsRecoveryStore.Pack(WindowsRecoveryStore.Scope(onlyStageOwner),Snapshot(20)));
 Check(!await store.SaveAsync(onlyStageOwner,Snapshot(0))&&store.ReviewPending(onlyStageOwner),"sole interrupted board automatically holds live capture");
 var onlyChoice=(await store.ListVerifiedCopiesAsync(onlyStageOwner)).Single();
 Check((await store.ReadCopyAsync(onlyStageOwner,onlyChoice)).Json==Snapshot(20),"sole interrupted generation readable without current");
 Check(await store.CanResumeMeaningfulAsync(onlyStageOwner,Snapshot(21)),"verified legacy generation without lineage retains explicit repair path");
 var onlyArchive=await store.PreserveAndResumeAsync(onlyStageOwner,Snapshot(21));
 Check(onlyArchive is not null&&File.Exists(onlyStage)&&File.Exists(Path.Combine(onlyArchive,Path.GetFileName(onlyStage)))&&
       (await store.ReadAsync(onlyStageOwner,true)).Json==Snapshot(20),"resume preserves interrupted original and verified previous");
 Check(!await VerifiedBackupFile.HasUnreviewedStagesAsync(store.Folder(onlyStageOwner)),"exact archived stage is acknowledged without deletion");
 Check(await store.SaveAsync(onlyStageOwner,Snapshot(22))&&!store.ReviewPending(onlyStageOwner),"reviewed stage does not block subsequent board saving");
 string archivedStage=Path.Combine(onlyArchive!,Path.GetFileName(onlyStage));
 string archivedStageRaw=File.ReadAllText(archivedStage);
 File.WriteAllText(archivedStage,archivedStageRaw.Replace("20","29"));
 Check(await VerifiedBackupFile.HasUnreviewedStagesAsync(store.Folder(onlyStageOwner)),"same-name changed archive cannot acknowledge a stage");
 Check(!await store.SaveAsync(onlyStageOwner,Snapshot(23))&&store.ReviewPending(onlyStageOwner)&&
       (await store.ReadAsync(onlyStageOwner,false)).Json==Snapshot(22),"archive mismatch holds without rotating");
 File.WriteAllText(archivedStage,archivedStageRaw); // restore synthetic fixture
 Check(await store.SaveAsync("guest",Snapshot(3)),"separate guest");
 Check(store.Folder(a)!=store.Folder(b)&&!store.Folder(a).Contains(a)&&store.Exists("guest"),"scopes isolated and pseudonymous");
 store.FreezeExisting();
 var restarted=new WindowsRecoveryStore(root);
 Check(restarted.ReviewPending(a)&&restarted.ReviewPending(b)&&restarted.ReviewPending("guest"),"recovery review survives reopening store");
 Check(!await restarted.SaveAsync(a,Snapshot(99)),"review prevents automatic rotation across restart");
 Check((await restarted.ReadAsync(a,false)).Json==Snapshot(2),"review preserves current generation");
 DateTime originalSaved=DateTime.UtcNow.AddDays(-7);
 File.SetLastWriteTimeUtc(Path.Combine(store.Folder(a),"latest.checkpoint"),originalSaved);
 originalSaved=File.GetLastWriteTimeUtc(Path.Combine(store.Folder(a),"latest.checkpoint"));
 string priorLatest=File.ReadAllText(Path.Combine(store.Folder(a),"latest.checkpoint"));
 string? resumedArchive=await restarted.PreserveAndResumeAsync(a,Snapshot(3));
 Check(resumedArchive is not null&&!restarted.ReviewPending(a)&&restarted.ReviewPending(b),"explicit resume scoped to one account");
 Check(File.ReadAllText(Path.Combine(resumedArchive!,"latest.checkpoint"))==priorLatest,"resumed account prior bytes archived");
 Check(File.GetLastWriteTimeUtc(Path.Combine(resumedArchive!,"latest.checkpoint"))==originalSaved,"archive retains original checkpoint date");
 Check((await restarted.ReadAsync(a,false)).Json==Snapshot(3),"resume promotes confirmed current board");
 Check((await restarted.ReadAsync(a,true)).Json==Snapshot(2),"resume preserves last valid active generation");
 Check(await restarted.SaveAsync(a,Snapshot(4)),"reviewed account can checkpoint again");
 var archived=(await restarted.ListVerifiedCopiesAsync(a)).Where(x=>x.Archive is not null).ToArray();
 Check(archived.Length==2&&restarted.ListCopies(b).All(x=>x.Archive is null),"preserved copies visible only in owning account");
 var archivedLatest=archived.Single(x=>!x.Previous);
 Check((await restarted.ReadAsync(a,false,archivedLatest.Archive)).Json==Snapshot(2),"archived latest independently restorable after rotation");
 Check((await restarted.ReadAsync(a,true,archivedLatest.Archive)).Json==Snapshot(1),"archived previous independently restorable after rotation");
 string exportRoot=Path.Combine(root,"external"); // use a separate directory outside the store in real application
 string external=Path.Combine(Path.GetTempPath(),"mlv-recovery-export-"+Guid.NewGuid().ToString("N")+".json");
 try{
  await restarted.ExportCopyAsync(a,archivedLatest,external);
  Check(File.ReadAllText(external)==Snapshot(2),"verified archived copy exported as portable JSON");
  try{await restarted.ExportCopyAsync(a,archivedLatest,external);throw new Exception("overwrite accepted");}
  catch(IOException){Check(File.ReadAllText(external)==Snapshot(2),"export never overwrites an existing file");}
  await Reject(()=>restarted.ExportCopyAsync(a,archivedLatest,Path.Combine(exportRoot,"bad.json")),"export inside native store rejected");
  try{await restarted.ExportCopyAsync(a,archivedLatest with {Saved=archivedLatest.Saved.AddSeconds(1)},external+".new");throw new Exception("stale export accepted");}
  catch(IOException){Check(!File.Exists(external+".new"),"changed selection cannot export");}
  // Replace a valid archived payload with different valid bytes and force
  // the same timestamp; old timestamp-only UI would accept this selection.
  string archivedFile=Path.Combine(store.Folder(a),archivedLatest.Archive!,"latest.checkpoint");
  string original=File.ReadAllText(archivedFile);DateTime originalTime=File.GetLastWriteTimeUtc(archivedFile);
  File.Copy(Path.Combine(store.Folder(a),"latest.checkpoint"),archivedFile,true);File.SetLastWriteTimeUtc(archivedFile,originalTime);
  try{await restarted.ExportCopyAsync(a,archivedLatest,external+".new");throw new Exception("same-time different board accepted");}
  catch(IOException){Check(!File.Exists(external+".new"),"same timestamp different board digest rejected");}
  File.WriteAllText(archivedFile,original);File.SetLastWriteTimeUtc(archivedFile,originalTime);
 }finally{File.Delete(external);File.Delete(external+".new");}
 await Reject(async()=>{_=await restarted.ReadAsync(a,false,"../bad");},"archive path traversal rejected");
 await Reject(async()=>{_=await restarted.ReadAsync(b,false,archivedLatest.Archive);},"another account archive not readable");
 string c="33333333-3333-3333-3333-333333333333";
 await store.SaveAsync(c,Snapshot(10));await store.SaveAsync(c,Snapshot(11));
 string cLatest=Path.Combine(store.Folder(c),"latest.checkpoint"),cPrevious=Path.Combine(store.Folder(c),"previous.checkpoint");
 File.Delete(cLatest);
 string survivor=File.ReadAllText(cPrevious);
 Check(await store.SaveAsync(c,Snapshot(10))&&File.ReadAllText(cPrevious)==survivor,"identical sole previous safely heals latest");
 File.Delete(cLatest);
 Check(!await store.SaveAsync(c,Snapshot(12))&&store.ReviewPending(c)&&!File.Exists(cLatest)&&File.ReadAllText(cPrevious)==survivor,"divergent board cannot establish a new lineage over sole survivor");
 Check(!await store.SaveAsync(c,Snapshot(13))&&File.ReadAllText(cPrevious)==survivor,"second ordinary save cannot rotate away sole survivor");
 await store.PreserveAndResumeAsync(c,Snapshot(12));
 File.Delete(cLatest);File.WriteAllText(cPrevious,"corrupt sole survivor");
 await Reject(()=>store.SaveAsync(c,Snapshot(13)),"corrupt sole previous blocks automatic replacement");
 Check(!File.Exists(cLatest)&&File.ReadAllText(cPrevious)=="corrupt sole survivor","no new latest or overwrite on corrupt survivor");
 Check(store.ReviewPending(c),"corruption alone enables explicit recovery review");
 store.FreezeExisting();
 await Reject(()=>store.PreserveAndResumeAsync(c,Snapshot(-1)),"invalid resume replacement rejected before archival");
 Check(store.ReviewPending(c)&&File.ReadAllText(cPrevious)=="corrupt sole survivor","failed resume retains marker and bytes");
 var repaired=await store.PreserveAndResumeAsync(c,Snapshot(14));
 Check(repaired is not null&&File.ReadAllText(Path.Combine(repaired!,"previous.checkpoint"))=="corrupt sole survivor","explicit resume archives corrupt bytes verbatim");
 Check(!store.ReviewPending(c)&&(await store.ReadAsync(c,false)).Json==Snapshot(14),"verified replacement activates after corrupt survivor archived");
 Check(await store.SaveAsync(c,Snapshot(15))&&(await store.ReadAsync(c,true)).Json==Snapshot(14),"automatic rotation works after explicit repair");
 // Existing review markers on other accounts remain intact.
 Check(store.ReviewPending(a)&&store.ReviewPending(b),"repair does not release other accounts");
 await store.PreserveAndResumeAsync(a,Snapshot(4));
 Check(!await restarted.SaveAsync(b,Snapshot(99)),"unreviewed account stays protected");
 var prior=File.ReadAllText(Path.Combine(store.Folder(a),"latest.checkpoint"));
 await Reject(()=>store.SaveAsync(a,Snapshot(-1)),"invalid XP rejected");
 await Reject(()=>store.SaveAsync(a,Snapshot(5,"{\"refreshToken\":\"synthetic_secret\"}")),"nested credentials rejected");
 await Reject(()=>store.SaveAsync(a,Snapshot(5).Replace("\"xp\":5","\"xp\":5,\"xp\":6")),"duplicate board key rejected");
 await Reject(()=>store.SaveAsync(a,Snapshot(5).Replace("michelsLife.journal.v30184","michelsLife.supabase.session.v30216")),"unknown private storage rejected");
 // Same board crossing WebView2 object/string serialization boundaries.
 string Envelope(string stateJson,string embeddedJson)=>"{\"app\":\"Michel's Life\",\"type\":\"portable\",\"cloudPayloadVersion\":2,\"state\":"+stateJson+
     ",\"localStorage\":{\"vida_rpg_personal_progress_v2\":"+JsonSerializer.Serialize(embeddedJson)+"}}";
 string reordered="{\"xp\":5.0,\"missions\":[{\"id\":\"synthetic\",\"data\":[1e-7,{\"label\":\"\\u00e9\"}]}]}";
 string same="{\"missions\":[{\"data\":[0.0000001,{\"label\":\"é\"}],\"id\":\"synthetic\"}],\"xp\":5}";
 WindowsRecoveryStore.Validate(Envelope(reordered,same));Check(true,"WebView object order, number spelling and Unicode escaping are equivalent");
 await Reject(()=>store.SaveAsync(a,Envelope(reordered,same.Replace("0.0000001","0.0000002"))),"different nested numeric value rejected");
 await Reject(()=>store.SaveAsync(a,Envelope(reordered,same.Replace("é","e"))),"different Unicode value rejected");
 await Reject(()=>store.SaveAsync(a,Envelope(reordered,same.Replace("0.0000001","0.000000100000000000000000001"))),"rounding-equivalent but mathematically different value rejected");
 await Reject(()=>store.SaveAsync(a,Envelope(reordered,same.Replace("\"xp\":5","\"xp\":5,\"xp\":5"))),"duplicate property in embedded board rejected");
 var array1="{\"missions\":[{\"id\":\"synthetic\",\"data\":[1,2]}],\"xp\":5}";
 await Reject(()=>store.SaveAsync(a,Envelope(array1,array1.Replace("[1,2]","[2,1]"))),"array ordering remains significant");
 var divergent=JsonSerializer.Deserialize<System.Text.Json.Nodes.JsonObject>(Snapshot(5))!;
 divergent["state"]!["xp"]=9;
 await Reject(()=>store.SaveAsync(a,divergent.ToJsonString()),"conflicting state rejected");
 Check(File.ReadAllText(Path.Combine(store.Folder(a),"latest.checkpoint"))==prior,"failed candidates preserve original");
 var latest=Path.Combine(store.Folder(a),"latest.checkpoint");File.WriteAllText(latest,"broken fixture");
 await Reject(()=>store.SaveAsync(a,Snapshot(6)),"corrupt existing copy retained");
 Check(File.ReadAllText(latest)=="broken fixture","corrupt bytes not overwritten");
 await Reject(()=>store.SaveAsync("../bad",Snapshot(1)),"path injection rejected");
 var browser=Path.Combine(root,"synthetic-WebView2Profile");
 Directory.CreateDirectory(browser);File.WriteAllText(Path.Combine(browser,"Local Storage"),"synthetic");
 Directory.Delete(browser,true);
 Check(store.Any()&&store.Exists(b)&&store.Exists("guest"),"recovery survives removal of synthetic browser profile");
 WindowsRecoveryStore.Validate((await store.ReadAsync(b,false)).Json);
 var foreign=File.ReadAllText(Path.Combine(store.Folder(b),"latest.checkpoint"));
 File.WriteAllText(Path.Combine(store.Folder("guest"),"latest.checkpoint"),foreign);
 await Reject(async()=>{_=await store.ReadAsync("guest",false);},"misplaced account recovery rejected");
 var packed=System.Text.Json.Nodes.JsonNode.Parse(foreign)!;
 packed["payloadSha256"]=new string('0',64);
 File.WriteAllText(Path.Combine(store.Folder(b),"latest.checkpoint"),packed.ToJsonString());
 await Reject(async()=>{_=await store.ReadAsync(b,false);},"tampered payload digest rejected");
 Check(!Directory.Exists(browser),"no browser data recreated by native store");
 string alarmRoot=Path.Combine(root,"device-alarms");
 var device=new DeviceAlarmRecoveryStore(alarmRoot);
 string Alarm(string id,bool enabled=true)=>JsonSerializer.Serialize(new[]{new{id,label="Synthetic alarm",time="09:00",repeat="daily",date="",days=Array.Empty<int>(),sound="gentle",dueAt=0,enabled}});
 await device.CaptureAsync(Alarm("one"),false);
 Check(await device.ReadAsync(true)==Alarm("one"),"first alarm write seeds two verified generations");
 string alarmLatest=Path.Combine(alarmRoot,"latest.json");DateTime firstAlarmSaved=File.GetLastWriteTimeUtc(alarmLatest);
 File.Delete(Path.Combine(alarmRoot,"previous.json")); // isolated interrupted seed
 await device.CaptureAsync(Alarm("one"),false);
 Check(await device.ReadAsync(true)==Alarm("one")&&File.GetLastWriteTimeUtc(alarmLatest)==firstAlarmSaved,"unchanged alarms heal second copy without rotating latest");
 await device.CaptureAsync(Alarm("two"),false);
 Check(await device.ReadAsync()==Alarm("two")&&await device.ReadAsync(true)==Alarm("one"),"device alarm generations verified");
 string soleAlarmRoot=Path.Combine(root,"sole-device-alarm"),soleAlarmLatest=Path.Combine(soleAlarmRoot,"latest.json"),soleAlarmPrevious=Path.Combine(soleAlarmRoot,"previous.json");
 var soleAlarm=new DeviceAlarmRecoveryStore(soleAlarmRoot);
 await soleAlarm.CaptureAsync(Alarm("old"),false);File.Delete(soleAlarmLatest);
 await soleAlarm.CaptureAsync(Alarm("old"),false);
 Check(await soleAlarm.ReadAsync()==Alarm("old")&&!soleAlarm.ReviewPending,"identical sole alarm generation heals latest");
 File.Delete(soleAlarmLatest);string soleAlarmBytes=File.ReadAllText(soleAlarmPrevious);
 await soleAlarm.CaptureAsync(Alarm("different"),false);await soleAlarm.CaptureAsync(Alarm("another"),false);
 Check(soleAlarm.ReviewPending&&!File.Exists(soleAlarmLatest)&&File.ReadAllText(soleAlarmPrevious)==soleAlarmBytes,"divergent alarm schedule cannot rotate sole survivor");
 string alarmStage=await VerifiedBackupFile.StageRotationAsync(Path.Combine(alarmRoot,"latest.json"),DeviceAlarmRecoveryStore.Pack(Alarm("three")));
 var interruptedAlarm=device.ListCopies().Single(x=>x.Generation==Path.GetFileName(alarmStage));
 Check(await device.ReadCopyAsync(interruptedAlarm)==Alarm("three")&&await device.ReadAsync()==Alarm("two"),"interrupted alarm copy independently recoverable without activation");
 string partialAlarm=Path.Combine(alarmRoot,".mlv-backup-"+Guid.NewGuid().ToString("N")+".part");
 File.WriteAllText(partialAlarm,"{bad");
 Check(!device.ListCopies().Any(x=>x.Generation==Path.GetFileName(partialAlarm))&&File.Exists(partialAlarm),"incomplete alarm write retained and excluded");
 await device.CaptureAsync(Alarm("fresh"),false);
 Check(device.ReviewPending&&await device.ReadAsync()==Alarm("two")&&await device.ReadAsync(true)==Alarm("one"),"unreviewed stage holds live alarm capture without profile loss");
 // Keep both synthetic stages through the actual archive/merge flow.
 await device.CaptureAsync("[]",true);
 var alarmRestart=new DeviceAlarmRecoveryStore(Path.Combine(root,"device-alarms"));
 Check(alarmRestart.ReviewPending&&await alarmRestart.ReadAsync()==Alarm("two"),"profile loss freezes device alarm copies across restart");
 var archive=await alarmRestart.PreserveAsync("[]");
 Check(File.Exists(Path.Combine(archive,"before-merge.json"))&&File.Exists(Path.Combine(archive,"latest.json"))&&File.Exists(Path.Combine(archive,"previous.json")),"alarm merge archives both copies and current schedule");
 var alarmCopies=alarmRestart.ListCopies();
 var priorAlarm=alarmCopies.Single(x=>x.Archive==Path.GetFileName(archive)&&x.Generation=="previous.json");
 var preMerge=alarmCopies.Single(x=>x.Archive==Path.GetFileName(archive)&&x.Generation=="before-merge.json");
 Check(await alarmRestart.ReadCopyAsync(priorAlarm)==Alarm("one")&&await alarmRestart.ReadCopyAsync(preMerge)=="[]","archived alarms and pre-merge schedule selectable");
 string alarmExport=Path.Combine(Path.GetTempPath(),"mlv-alarm-export-"+Guid.NewGuid().ToString("N")+".json");
 try
 {
  await alarmRestart.ExportCopyAsync(priorAlarm,alarmExport);
  Check(await alarmRestart.ReadExternalAsync(alarmExport)==Alarm("one"),"verified device alarm export/import roundtrip");
  try{await alarmRestart.ExportCopyAsync(priorAlarm,alarmExport);throw new Exception("alarm export overwrite accepted");}
  catch(IOException){Check(await alarmRestart.ReadExternalAsync(alarmExport)==Alarm("one"),"alarm export never overwrites");}
  string archivedAlarm=Path.Combine(archive,"previous.json"),originalAlarm=File.ReadAllText(archivedAlarm);
  DateTime alarmTime=File.GetLastWriteTimeUtc(archivedAlarm);
  File.Copy(Path.Combine(archive,"latest.json"),archivedAlarm,true);File.SetLastWriteTimeUtc(archivedAlarm,alarmTime);
  try{_=await alarmRestart.ReadCopyAsync(priorAlarm);throw new Exception("same-time different alarms accepted");}
  catch(IOException){Check(true,"same timestamp different alarm digest rejected");}
  File.WriteAllText(archivedAlarm,originalAlarm);File.SetLastWriteTimeUtc(archivedAlarm,alarmTime);
  string originalExport=File.ReadAllText(alarmExport);
  File.WriteAllText(alarmExport,originalExport.Replace("\"kind\":\"device-alarms-v1\"","\"kind\":\"device-alarms-v1\",\"extra\":\"not-allowed\""));
  await Reject(()=>alarmRestart.ReadExternalAsync(alarmExport),"unknown alarm envelope state field rejected");
  File.WriteAllText(alarmExport,Snapshot(5));
  await Reject(()=>alarmRestart.ReadExternalAsync(alarmExport),"board backup cannot import as alarm archive");
 }
 finally{File.Delete(alarmExport);}
 await Reject(async()=>{_=await alarmRestart.ReadCopyAsync(priorAlarm with {Archive="../outside"});},"alarm archive traversal rejected");
 await Reject(async()=>{_=await alarmRestart.ReadCopyAsync(priorAlarm with {Generation="../outside.json"});},"alarm generation traversal rejected");
 try{_=await alarmRestart.ReadCopyAsync(priorAlarm with {Saved=priorAlarm.Saved.AddSeconds(1)});throw new Exception("stale alarm copy accepted");}
 catch(IOException){Check(true,"alarm selection rejects stale timestamp");}
 string incomplete=Path.Combine(root,"device-alarms",".preserving-20261209000000-"+Guid.NewGuid().ToString("N"));
 Directory.CreateDirectory(incomplete);File.Copy(Path.Combine(archive,"latest.json"),Path.Combine(incomplete,"latest.json"));
 Check(alarmRestart.ListCopies().Count==alarmCopies.Count,"incomplete alarm archive not selectable");
 await Reject(()=>alarmRestart.CompleteMergeAsync("[]",Alarm("two"),Alarm("two"),archive),"recovery cannot rearm imported alarm");
 Check(alarmRestart.ReviewPending&&await alarmRestart.ReadAsync()==Alarm("two"),"unsafe merge retains hold and generation");
 string Union(string left,string right)=>left[..^1]+","+right[1..];
 string before=Alarm("existing");
 string selectedAlarm=Union(Alarm("existing",false),Alarm("new"));
 string validMerge=Union(before,Alarm("new",false));
 DeviceAlarmRecoveryStore.ValidateMerge(before,selectedAlarm,validMerge);
 Check(true,"merge keeps conflicting existing ID unchanged and appends missing disabled alarm");
  Check(DeviceAlarmRecoveryStore.CountMissing(before,selectedAlarm)==1,"merge preflight counts only new identities");
  string legacyAlarm=Alarm("legacy").Replace("\"repeat\":\"daily\"","\"repeat\":\"weekly\"")
      .Replace("\"days\":[]","\"days\":[6,1]").Replace("\"label\":\"Synthetic alarm\"","\"label\":null").Replace("\"date\":\"\"","\"date\":null");
  string canonicalLegacy=Alarm("legacy",false).Replace("\"repeat\":\"daily\"","\"repeat\":\"weekly\"")
      .Replace("\"days\":[]","\"days\":[1,6]").Replace("\"label\":\"Synthetic alarm\"","\"label\":\"\"");
  DeviceAlarmRecoveryStore.ValidateMerge(before,legacyAlarm,Union(before,canonicalLegacy));
  Check(true,"legacy weekday order and optional null strings normalize only for recovered disabled rows");
  await Reject(()=>Task.Run(()=>DeviceAlarmRecoveryStore.ValidateMerge(before,legacyAlarm,Union(before,canonicalLegacy.Replace("\"days\":[1,6]","\"days\":[1,5]")))),"preflight rejects changed weekday");
  await Reject(()=>Task.Run(()=>DeviceAlarmRecoveryStore.ValidateMerge(before,legacyAlarm,Union(before,canonicalLegacy.Replace("\"enabled\":false","\"enabled\":true")))),"preflight rejects rearmed recovered row");
  string many="["+string.Join(",",Enumerable.Range(0,80).Select(i=>Alarm("capacity-"+i)[1..^1]))+"]";
  Check(DeviceAlarmRecoveryStore.CountMissing(many,Alarm("capacity-0"))==0,"full schedule permits duplicate no-op");
  await Reject(()=>Task.Run(()=>DeviceAlarmRecoveryStore.CountMissing(many,Alarm("new"))),"over-capacity union rejected before mutation");
  string unchangedRoot=Path.Combine(root,"alarm-noop");
  var unchangedStore=new DeviceAlarmRecoveryStore(unchangedRoot);
  await unchangedStore.CaptureAsync(Alarm("history"),false);
  await unchangedStore.CaptureAsync(before,false);
  string unchangedLatest=File.ReadAllText(Path.Combine(unchangedRoot,"latest.json"));
  string unchangedPrevious=File.ReadAllText(Path.Combine(unchangedRoot,"previous.json"));
  Check(await unchangedStore.CanSkipUnchangedMergeAsync(before,Alarm("existing",false)),"duplicate healthy import does not need archival");
  Check(File.ReadAllText(Path.Combine(unchangedRoot,"latest.json"))==unchangedLatest&&File.ReadAllText(Path.Combine(unchangedRoot,"previous.json"))==unchangedPrevious&&!unchangedStore.ReviewPending,"no-op decision is read-only");
  Check(!await unchangedStore.CanSkipUnchangedMergeAsync(before,selectedAlarm),"new identity cannot skip archive");
  File.WriteAllText(Path.Combine(unchangedRoot,"previous.json"),"{damaged");
  Check(!await unchangedStore.CanSkipUnchangedMergeAsync(before,Alarm("existing")),"damaged previous generation cannot skip recovery");
  File.WriteAllText(Path.Combine(unchangedRoot,"previous.json"),unchangedPrevious);
  await unchangedStore.CaptureAsync(null,false);
  Check(!await unchangedStore.CanSkipUnchangedMergeAsync(before,Alarm("existing")),"review-held schedule cannot skip recovery");
 await Reject(()=>Task.Run(()=>DeviceAlarmRecoveryStore.ValidateMerge(before,selectedAlarm,Alarm("new",false))),"merge cannot drop existing alarm");
 await Reject(()=>Task.Run(()=>DeviceAlarmRecoveryStore.ValidateMerge(before,selectedAlarm,Union(Alarm("existing",false),Alarm("new",false)))),"merge cannot alter existing alarm");
 await Reject(()=>Task.Run(()=>DeviceAlarmRecoveryStore.ValidateMerge(before,selectedAlarm,Union(before,Alarm("unexpected",false)))),"merge cannot introduce unrelated alarm");
 await Reject(()=>Task.Run(()=>DeviceAlarmRecoveryStore.ValidateMerge(before,selectedAlarm,validMerge.Replace("09:00","10:00"))),"merge cannot change schedule");
 await Reject(()=>Task.Run(()=>DeviceAlarmRecoveryStore.ValidateMerge(before,selectedAlarm,Union(Alarm("new",false),before))),"merge cannot reorder existing alarm");
 // A hold alone cannot authorize replacing active generations.
  string wrongAlarmArchive=await alarmRestart.PreserveAsync(Alarm("unrelated"));
  await Reject(()=>alarmRestart.CompleteMergeAsync("[]",Alarm("two"),Alarm("two",false),wrongAlarmArchive),"unrelated archive cannot authorize alarm activation");
  string priorAlarmPacked=File.ReadAllText(Path.Combine(alarmRoot,"previous.json"));
  string archivedPriorAlarmPath=Path.Combine(archive,"previous.json");
  DateTime archivedPriorAlarmTime=File.GetLastWriteTimeUtc(archivedPriorAlarmPath);
  File.WriteAllText(archivedPriorAlarmPath,DeviceAlarmRecoveryStore.Pack(Alarm("tamper")));
  try{await alarmRestart.CompleteMergeAsync("[]",Alarm("two"),Alarm("two",false),archive);throw new Exception("tampered archive accepted");}
  catch(IOException){Check(alarmRestart.ReviewPending&&File.ReadAllText(Path.Combine(alarmRoot,"previous.json"))==priorAlarmPacked,"tampered archive retains active bytes and hold");}
  File.WriteAllText(archivedPriorAlarmPath,priorAlarmPacked);
  File.SetLastWriteTimeUtc(archivedPriorAlarmPath,archivedPriorAlarmTime);
  await Reject(()=>alarmRestart.CompleteMergeAsync("[]",Alarm("two"),Alarm("two",false),archive,()=>Task.FromResult(false)),"stale live confirmation before activation rejected");
  Check(alarmRestart.ReviewPending&&File.ReadAllText(Path.Combine(alarmRoot,"previous.json"))==priorAlarmPacked,"stale consent changes no active generation");
  int confirmationCalls=0;
  await Reject(()=>alarmRestart.CompleteMergeAsync("[]",Alarm("two"),Alarm("two",false),archive,()=>Task.FromResult(++confirmationCalls<3)),"live change after writes cannot release review");
  Check(alarmRestart.ReviewPending&&await alarmRestart.ReadAsync()==Alarm("two",false)&&await alarmRestart.ReadCopyAsync(priorAlarm)==Alarm("one"),"interrupted activation preserves old archive and review marker");
  string retryAlarmArchive=await alarmRestart.PreserveAsync("[]");
  await alarmRestart.CompleteMergeAsync("[]",Alarm("two"),Alarm("two",false),retryAlarmArchive,()=>Task.FromResult(true));
 Check(!alarmRestart.ReviewPending&&await alarmRestart.ReadAsync()==Alarm("two",false),"verified alarm merge activates new copy only after archive");
 Check(File.Exists(alarmStage)&&File.Exists(partialAlarm)&&!await VerifiedBackupFile.HasUnreviewedStagesAsync(alarmRoot),"alarm stages preserved and exact archive acknowledged");
 await alarmRestart.CaptureAsync(Alarm("next"),false);
 Check(!alarmRestart.ReviewPending&&await alarmRestart.ReadAsync()==Alarm("next"),"reviewed alarm stage does not block later save");
 await alarmRestart.CaptureAsync(Alarm("two",false),false);
 Check(await alarmRestart.ReadCopyAsync(priorAlarm)==Alarm("one"),"unselected prior archive still recoverable after active generations replaced");
 await Reject(()=>alarmRestart.CaptureAsync(Alarm("bad").Replace("\"label\"","\"accessToken\""),false),"alarm recovery rejects arbitrary credential field");
 await Reject(()=>alarmRestart.CaptureAsync(Alarm("bad").Replace("\"09:00\"","\"99:99\""),false),"alarm recovery rejects invalid time");
 Check(await alarmRestart.ReadAsync()==Alarm("two",false),"rejected alarms retain prior verified schedule");
 await alarmRestart.CaptureAsync(null,false);
 Check(alarmRestart.ReviewPending&&await alarmRestart.ReadAsync()==Alarm("two",false),"inconsistent live alarm snapshot freezes existing copies");
 // Large synthetic audio exercises multiple exact offset blocks; no real audio.
 string audioRoot=Path.Combine(root,"device-audio");
 var audio=new DeviceAudioRecoveryStore(audioRoot);
 string track="my_"+new string('a',32);
 byte[] sound=Enumerable.Range(0,DeviceAudioRecoveryStore.ChunkBytes+123).Select(i=>(byte)(i%251)).ToArray();
 byte[] second=sound.Select(x=>(byte)(x^0xA5)).ToArray();
 async Task<DeviceAudioRecoveryStore.Item> PutAudio(string id,string name,byte[] data,bool replace=false,bool preserve=false)
 {
  using var writer=audio.Begin(id,name,data.Length,"audio/wav",replace,preserve);
  for(int offset=0;offset<data.Length;offset+=DeviceAudioRecoveryStore.ChunkBytes)
   await writer.AppendAsync(offset,data.Skip(offset).Take(DeviceAudioRecoveryStore.ChunkBytes).ToArray());
  return await writer.FinishAsync();
 }
 async Task<byte[]> GetAudio(DeviceAudioRecoveryStore store,string id)
 {
  using var read=await store.OpenAsync(id)??throw new Exception("Missing audio");
  using var output=new MemoryStream();
  for(long offset=0;offset<read.Info.Size;offset+=DeviceAudioRecoveryStore.ChunkBytes)
   await output.WriteAsync(await read.ReadAsync(offset));
  return output.ToArray();
 }
 var originalTrack=await PutAudio(track,"Synthetic focus.wav",sound);
 Check(originalTrack.Size==sound.Length&&audio.List().Count==1,"audio multi-chunk import is durable");
 Check((await GetAudio(new DeviceAudioRecoveryStore(audioRoot),track)).SequenceEqual(sound),"audio reopened store returns exact bytes");
 Check(await PutAudio(track,"Synthetic focus.wav",sound)==originalTrack,"same identity and content is idempotent");
 using(var verifier=await audio.BeginVerifyAsync(track,originalTrack.Name,sound.Length,"audio/wav",originalTrack.Sha256))
 {
  await verifier.CompareAsync(0,sound[..DeviceAudioRecoveryStore.ChunkBytes]);
  await verifier.CompareAsync(DeviceAudioRecoveryStore.ChunkBytes,sound[DeviceAudioRecoveryStore.ChunkBytes..]);
  Check(verifier.Finish()==originalTrack,"read-only verification compares every byte in multiple chunks");
 }
 using(var verifier=await audio.BeginVerifyAsync(track,originalTrack.Name,sound.Length,"audio/wav",originalTrack.Sha256))
 {
  await Reject(()=>verifier.CompareAsync(0,second[..DeviceAudioRecoveryStore.ChunkBytes]),"same metadata different bytes fail read-only verification");
  await Reject(()=>Task.Run(()=>verifier.Finish()),"failed comparison cannot report success");
 }
 using(var verifier=await audio.BeginVerifyAsync(track,originalTrack.Name,sound.Length,"audio/wav",originalTrack.Sha256))
 {
  await Reject(()=>verifier.CompareAsync(1,sound[..DeviceAudioRecoveryStore.ChunkBytes]),"comparison rejects skipped offset");
 }
 using(var verifier=await audio.BeginVerifyAsync(track,originalTrack.Name,sound.Length,"audio/wav",originalTrack.Sha256))
 {
  await verifier.CompareAsync(0,sound[..DeviceAudioRecoveryStore.ChunkBytes]);
  await Reject(()=>Task.Run(()=>verifier.Finish()),"comparison cannot succeed on a prefix");
 }
 await Reject(()=>audio.BeginVerifyAsync(track,originalTrack.Name,sound.Length,"audio/wav",new string('0',64)),"comparison rejects stale expected digest");
 Check(audio.List().Single()==originalTrack&&(await GetAudio(audio,track)).SequenceEqual(sound)&&!Directory.EnumerateDirectories(audioRoot,".pending-*").Any(),"verification leaves all native originals and staging untouched");
 await Reject(()=>PutAudio(track,"Synthetic focus.wav",second),"different bytes cannot overwrite a Focus identity");
 await Reject(()=>PutAudio(track,"Synthetic focus.wav",second,true),"Focus replacement is forbidden");
 await Reject(()=>Task.Run(()=>audio.Begin("../escape","bad.wav",128,"audio/wav",false)),"audio identity traversal rejected");
 await Reject(()=>Task.Run(()=>audio.Begin(track,"../escape.wav",128,"audio/wav",false)),"audio filename traversal rejected");
 using(var partial=audio.Begin("selected","Incomplete.wav",sound.Length,"audio/wav",true))
 {
  await Reject(()=>partial.AppendAsync(1,sound[..128]),"out-of-order audio offset rejected");
  await Reject(()=>partial.AppendAsync(0,sound),"oversized chunk rejected");
  await partial.AppendAsync(0,sound[..128]);
  await Reject(()=>partial.FinishAsync(),"incomplete audio is not promoted");
 }
 Check(audio.List().Count==1&&!Directory.EnumerateDirectories(audioRoot,".pending-*").Any(),"cancelled audio transfer leaves no selected generation");
 // Exercise realistic multi-megabyte transport without whole-file buffering
 // in the store and a same-length late-byte corruption before publication.
 string largeRoot=Path.Combine(root,"large-device-audio");
 var largeAudio=new DeviceAudioRecoveryStore(largeRoot);
 string largeTrack="my_"+new string('c',32);
 const int fullChunks=64;
 long largeSize=(long)DeviceAudioRecoveryStore.ChunkBytes*fullChunks+137;
 byte[] Block(int n,int length)=>Enumerable.Range(0,length).Select(i=>(byte)((i+n)%251)).ToArray();
 DeviceAudioRecoveryStore.Item largeItem;
 using(var digest=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256))
 using(var writer=largeAudio.Begin(largeTrack,"Synthetic large audio.wav",largeSize,"audio/wav",false))
 {
  for(int n=0;n<=fullChunks;n++)
  {
   byte[] block=Block(n,n==fullChunks?137:DeviceAudioRecoveryStore.ChunkBytes);
   digest.AppendData(block);await writer.AppendAsync((long)n*DeviceAudioRecoveryStore.ChunkBytes,block);
  }
  largeItem=await writer.FinishAsync();
  Check(largeItem.Size==largeSize&&largeItem.Sha256==Convert.ToHexString(digest.GetHashAndReset()).ToLowerInvariant(),
        "16 MiB plus tail verified durable audio import");
 }
 string largeDir=Path.Combine(largeRoot,"focus-"+largeTrack);
 await DeviceAudioRecoveryStore.VerifyStagedAsync(largeDir,largeItem);
 string largeExport=Path.Combine(root,"large-focus-export.wav");
 await new DeviceAudioRecoveryStore(largeRoot).ExportFocusCopyAsync(largeTrack,largeItem.Sha256,largeExport);
 using(var exportedLarge=File.OpenRead(largeExport))
  Check(exportedLarge.Length==largeSize&&Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(exportedLarge)).ToLowerInvariant()==largeItem.Sha256,
        "large audio restart and streamed export preserve all bytes");
 string syntheticStage=Path.Combine(root,"synthetic-audio-stage");
 Directory.CreateDirectory(syntheticStage);
 File.Copy(Path.Combine(largeDir,"audio.bin"),Path.Combine(syntheticStage,"audio.bin"));
 File.Copy(Path.Combine(largeDir,"metadata.json"),Path.Combine(syntheticStage,"metadata.json"));
 using(var fault=new FileStream(Path.Combine(syntheticStage,"audio.bin"),FileMode.Open,FileAccess.ReadWrite))
 {fault.Position=largeSize-1;int last=fault.ReadByte();fault.Position=largeSize-1;fault.WriteByte((byte)(last^1));}
 await Reject(()=>DeviceAudioRecoveryStore.VerifyStagedAsync(syntheticStage,largeItem),"independent staging readback rejects same-size late-byte corruption");
 using(var independent=await largeAudio.OpenAsync(largeTrack))
  Check(new FileInfo(Path.Combine(syntheticStage,"audio.bin")).Length==largeSize&&File.Exists(largeExport)&&
       independent?.Info==largeItem,"late-stage corruption leaves independent original and export intact");
 // Isolate broken metadata without hiding independent Focus tracks.
 string damagedId="my_"+new string('b',32),damagedDir=Path.Combine(audioRoot,"focus-"+damagedId);
 Directory.CreateDirectory(damagedDir);File.WriteAllText(Path.Combine(damagedDir,"metadata.json"),"{bad");
 string unknownDir=Path.Combine(audioRoot,"focus-unknown");Directory.CreateDirectory(unknownDir);
 var inventory=audio.InspectFocus();
 Check(inventory.Items.Single()==originalTrack&&inventory.DamagedIds.Single()==damagedId&&inventory.UnknownCount==1,"Focus inventory isolates damaged and unrecognized identities");
 string musicExport=Path.Combine(root,"focus-export.wav");
 await audio.ExportFocusCopyAsync(track,originalTrack.Sha256,musicExport);
 Check(File.ReadAllBytes(musicExport).SequenceEqual(sound),"independent Focus export preserves bytes even with damaged neighbor");
 await Reject(()=>audio.ExportFocusCopyAsync(track,new string('0',64),Path.Combine(root,"focus-stale.wav")),"Focus export rejects stale digest");
 await Reject(()=>audio.ExportFocusCopyAsync(track,originalTrack.Sha256,musicExport),"Focus export never overwrites");
 await Reject(()=>audio.ExportFocusCopyAsync("selected",originalTrack.Sha256,Path.Combine(root,"not-focus.wav")),"Focus export rejects alarm identity");
 Check(File.ReadAllText(Path.Combine(damagedDir,"metadata.json"))=="{bad"&&File.ReadAllBytes(musicExport).SequenceEqual(sound)&&!File.Exists(Path.Combine(root,"focus-stale.wav")),"invalid neighbor and previous export untouched");
 Directory.Delete(damagedDir,true);Directory.Delete(unknownDir,true); // synthetic test dirs only
 var alarmOriginal=await PutAudio("selected","Original.wav",sound);
 var alarmReplacement=await PutAudio("selected","Replacement.wav",second,true);
 Check((await GetAudio(audio,"selected")).SequenceEqual(second),"new selected alarm audio verified");
 var oldDir=Directory.EnumerateDirectories(audioRoot,"alarm-*").Single(dir=>File.ReadAllText(Path.Combine(dir,"metadata.json")).Contains(alarmOriginal.Sha256));
 Check(File.ReadAllBytes(Path.Combine(oldDir,"audio.bin")).SequenceEqual(sound),"previous alarm generation preserved exactly");
 Check(audio.List().Single(x=>x.Id=="selected")==alarmReplacement,"alarm list shows selected generation only");
 await Reject(()=>PutAudio("selected","Old migration.wav",sound,false),"legacy alarm migration cannot replace selected sound");
 var copies=audio.ListAlarmCopies();
 Check(copies.Count==2&&copies.Count(x=>x.Selected)==1&&copies.Single(x=>x.Selected).Meta==alarmReplacement,"archived sounds list distinct selected and previous generations");
 var oldCopy=copies.Single(x=>x.Meta==alarmOriginal);
 using(var archivedAudio=await audio.OpenAlarmCopyAsync(oldCopy.Generation,oldCopy.Meta.Sha256))
 {
  using var result=new MemoryStream();
  for(long offset=0;offset<archivedAudio.Info.Size;offset+=DeviceAudioRecoveryStore.ChunkBytes)
   await result.WriteAsync(await archivedAudio.ReadAsync(offset));
  Check(result.ToArray().SequenceEqual(sound),"archived sound reads exact original bytes");
 }
 await Reject(()=>audio.OpenAlarmCopyAsync("../outside",oldCopy.Meta.Sha256),"archived sound path traversal rejected");
 await Reject(()=>audio.OpenAlarmCopyAsync(oldCopy.Generation,new string('0',64)),"stale archive digest rejected");
 var replacementCopy=copies.Single(x=>x.Selected);
 await Reject(()=>audio.SelectAlarmCopyAsync(oldCopy.Generation,new string('0',64)),"archive selection rejects stale digest");
 Check(audio.ListAlarmCopies().Single(x=>x.Selected).Generation==replacementCopy.Generation,"failed archive selection leaves pointer unchanged");
 await audio.SelectAlarmCopyAsync(oldCopy.Generation,oldCopy.Meta.Sha256);
 Check(audio.ListAlarmCopies().Single(x=>x.Selected).Generation==oldCopy.Generation&&(await GetAudio(audio,"selected")).SequenceEqual(sound),"archive selection promotes exact verified generation");
 // Simulate two independently preserved historical identities with equal bytes.
 string duplicateGeneration=Guid.NewGuid().ToString("N"),duplicateDir=Path.Combine(audioRoot,"alarm-"+duplicateGeneration);
 Directory.CreateDirectory(duplicateDir);
 File.Copy(Path.Combine(oldDir,"metadata.json"),Path.Combine(duplicateDir,"metadata.json"));
 File.Copy(Path.Combine(oldDir,"audio.bin"),Path.Combine(duplicateDir,"audio.bin"));
 await audio.SelectAlarmCopyAsync(duplicateGeneration,oldCopy.Meta.Sha256);
 Check(audio.ListAlarmCopies().Single(x=>x.Selected).Generation==duplicateGeneration,"equal content cannot substitute for requested opaque identity");
 await audio.SelectAlarmCopyAsync(oldCopy.Generation,oldCopy.Meta.Sha256);
 Directory.Delete(duplicateDir,true); // isolated synthetic duplicate only
 await PutAudio("selected","Original.wav",sound,true);
 Check((await GetAudio(audio,"selected")).SequenceEqual(sound)&&audio.ListAlarmCopies().Count==2,"restoring existing verified archive reuses bytes");
 await PutAudio("selected","Replacement.wav",second,true);
 Check(audio.ListAlarmCopies().Count==2&&(await GetAudio(audio,"selected")).SequenceEqual(second),"repeated selection creates no duplicate generations");
 byte[] legacy=sound.Select(x=>(byte)(x^0xCC)).ToArray();
 var legacyItem=await PutAudio("selected","Local conflict.wav",legacy,false,true);
 Check(audio.ListAlarmCopies().Count==3&&audio.ListAlarmCopies().Single(x=>x.Selected).Meta==alarmReplacement,"archive-only preservation does not change selected sound");
 await PutAudio("selected","Local conflict.wav",legacy,false,true);
 Check(audio.ListAlarmCopies().Count==3,"archive-only preservation idempotent");
 await Reject(()=>PutAudio(track,"Synthetic focus.wav",sound,false,true),"archive-only transfer cannot change Focus identity");
 string corrupt=Path.Combine(audioRoot,"focus-"+track,"audio.bin");
 File.WriteAllBytes(corrupt,second);
 await Reject(()=>audio.OpenAsync(track),"same-size native audio corruption rejected by digest");
 await Reject(()=>PutAudio(track,"Synthetic focus.wav",sound),"corrupted Focus generation preserved, no silent replacement");
 Check(File.ReadAllBytes(corrupt).SequenceEqual(second),"corrupt original bytes retained for review");
 string pointer=Path.Combine(audioRoot,"alarm-current.txt");
 File.WriteAllText(pointer,new string('z',32));
 await Reject(()=>audio.OpenAsync("selected"),"corrupt alarm pointer is rejected");
 await Reject(()=>audio.SelectAlarmCopyAsync(oldCopy.Generation,oldCopy.Meta.Sha256),"archive selection cannot overwrite damaged pointer");
 await Reject(()=>PutAudio("selected","New.wav",sound,true),"corrupt alarm pointer cannot be overwritten");
 Check(File.ReadAllText(pointer)==new string('z',32)&&Directory.EnumerateDirectories(audioRoot,"alarm-*").Count()==3,"pointer failure preserves both alarm versions");
 Check(audio.ListAlarmCopies().Count==3&&audio.ListAlarmCopies().All(x=>!x.Selected),"damaged pointer does not hide valid archived copies");
 string exported=Path.Combine(root,"exported.wav");
 await audio.ExportAlarmCopyAsync(oldCopy.Generation,oldCopy.Meta.Sha256,exported);
 Check(File.ReadAllBytes(exported).SequenceEqual(sound),"archive exports exact original bytes even with damaged selected pointer");
 await Reject(()=>audio.ExportAlarmCopyAsync(oldCopy.Generation,oldCopy.Meta.Sha256,exported),"archive export refuses overwriting existing destination");
 await Reject(()=>audio.ExportAlarmCopyAsync(oldCopy.Generation,new string('0',64),Path.Combine(root,"stale.wav")),"stale archive export rejected before writing");
 await Reject(()=>audio.ExportAlarmCopyAsync(oldCopy.Generation,oldCopy.Meta.Sha256,Path.Combine(audioRoot,"inside.wav")),"archive export refuses own recovery store");
 Check(File.ReadAllBytes(exported).SequenceEqual(sound)&&!File.Exists(Path.Combine(root,"stale.wav"))&&!Directory.EnumerateFiles(root,".mlv-audio-export-*").Any(),"failed export retains original and no partial file");
 using(var archivedAudio=await audio.OpenAlarmCopyAsync(oldCopy.Generation,oldCopy.Meta.Sha256))
  Check(archivedAudio.Info==alarmOriginal,"archived read independent of corrupt selection");
 // Explicit recovery must not be confused with ordinary import or passive selection.
 byte[] brokenPointer=File.ReadAllBytes(pointer);
 await Reject(()=>audio.RecoverAlarmCopyAsync(oldCopy.Generation,new string('0',64)),"explicit repair rejects stale archive digest");
 Check(File.ReadAllBytes(pointer).SequenceEqual(brokenPointer)&&!Directory.EnumerateFiles(audioRoot,".previous-alarm-pointer-*").Any(),"failed repair does not change pointer or create archive");
 await audio.RecoverAlarmCopyAsync(oldCopy.Generation,oldCopy.Meta.Sha256);
 Check((await GetAudio(audio,"selected")).SequenceEqual(sound)&&audio.ListAlarmCopies().Single(x=>x.Selected).Generation==oldCopy.Generation,"explicit repair restores exact verified generation despite malformed pointer");
 var preservedPointers=Directory.EnumerateFiles(audioRoot,".previous-alarm-pointer-*").ToArray();
 Check(preservedPointers.Length==1&&File.ReadAllBytes(preservedPointers[0]).SequenceEqual(brokenPointer),"explicit repair preserves exact damaged pointer bytes");
 await audio.RecoverAlarmCopyAsync(oldCopy.Generation,oldCopy.Meta.Sha256);
 Check(Directory.EnumerateFiles(audioRoot,".previous-alarm-pointer-*").Count()==1,"same recovered selection is idempotent");
 string selectedDamaged=Path.Combine(audioRoot,"alarm-"+oldCopy.Generation,"audio.bin");
 File.WriteAllBytes(selectedDamaged,second); // corrupt only this synthetic fixture
 await Reject(()=>audio.RecoverAlarmCopyAsync(oldCopy.Generation,oldCopy.Meta.Sha256),"explicit repair rejects damaged target bytes");
 await audio.RecoverAlarmCopyAsync(replacementCopy.Generation,replacementCopy.Meta.Sha256);
 Check((await GetAudio(new DeviceAudioRecoveryStore(audioRoot),"selected")).SequenceEqual(second)&&File.ReadAllBytes(selectedDamaged).SequenceEqual(second),"explicit repair bypasses damaged former audio without changing it");
 Check(Directory.EnumerateDirectories(audioRoot,"alarm-*").Count()==3&&Directory.EnumerateFiles(audioRoot,".previous-alarm-pointer-*").Count()==2,"both previous selections and every audio generation survive");
 File.Delete(pointer); // isolated synthetic cleaner removed only the selection
 Check(audio.ListAlarmCopies().All(x=>!x.Selected),"missing pointer does not select a generation by guessing");
 await audio.RecoverAlarmCopyAsync(replacementCopy.Generation,replacementCopy.Meta.Sha256);
 Check((await GetAudio(new DeviceAudioRecoveryStore(audioRoot),"selected")).SequenceEqual(second)&&Directory.EnumerateFiles(audioRoot,".previous-alarm-pointer-*").Count()==2,"missing pointer recreated only through explicit verified recovery");
 var languageRoot=Path.Combine(root,"device-language");
 var preference=new DeviceLanguagePreferenceStore(languageRoot);
 Check(preference.Read() is null&&await preference.ObserveInstallerAsync("en") is null,"fresh language store does not invent an explicit override");
 Check(await preference.SaveAsync("en","es",true)==new DeviceLanguagePreferenceStore.Preference("en","es"),"legacy explicit language preference migrated");
 string initialLanguage=Path.Combine(languageRoot,"language.json"),initialLanguagePrevious=Path.Combine(languageRoot,"language.previous.json");
 Check(File.ReadAllBytes(initialLanguage).SequenceEqual(File.ReadAllBytes(initialLanguagePrevious)),"first language choice seeds independent verified previous generation");
 File.Delete(initialLanguagePrevious); // synthetic interrupted seed
 DateTime languageSaved=File.GetLastWriteTimeUtc(initialLanguage);
 Check(await preference.SaveAsync("en","es",false)==new DeviceLanguagePreferenceStore.Preference("en","es")&&
       File.GetLastWriteTimeUtc(initialLanguage)==languageSaved&&
       File.ReadAllBytes(initialLanguage).SequenceEqual(File.ReadAllBytes(initialLanguagePrevious)),
       "unchanged explicit choice heals missing previous without rotating active");
 Check(new DeviceLanguagePreferenceStore(languageRoot).Read()==new DeviceLanguagePreferenceStore.Preference("en","es"),"language choice survives store reopening");
 Check(await preference.SaveAsync("en","en",true)==new DeviceLanguagePreferenceStore.Preference("en","es"),"legacy startup cannot override a previously confirmed choice");
 Check(await preference.SaveAsync("en","en",false)==new DeviceLanguagePreferenceStore.Preference("en","en"),"explicit language change supersedes earlier choice");
 Check(await preference.ObserveInstallerAsync("es")==new DeviceLanguagePreferenceStore.Preference("es",null),"new installer language invalidates old override");
 Check(await preference.ObserveInstallerAsync("en")==new DeviceLanguagePreferenceStore.Preference("en",null),"returning installer base does not resurrect stale preference");
 await Reject(()=>preference.SaveAsync("es","en",false),"stale installer base cannot save preference");
 await Reject(()=>preference.SaveAsync("en","fr",false),"invalid preference value rejected");
 string preferencePath=Path.Combine(languageRoot,"language.json");
 File.WriteAllText(preferencePath,"{broken");
 string previousPreference=Path.Combine(languageRoot,"language.previous.json");
 byte[] previousBytes=File.ReadAllBytes(previousPreference);
 await Reject(()=>preference.SaveAsync("en","es",true),"legacy startup cannot overwrite corrupt native preference");
 Check(File.ReadAllText(preferencePath)=="{broken","corrupt preference bytes remain before explicit choice");
 Check(await preference.SaveAsync("en","es",false)==new DeviceLanguagePreferenceStore.Preference("en","es"),
       "explicit language choice recovers malformed active record");
 Check(File.ReadAllText(Directory.EnumerateFiles(languageRoot,"language.corrupt-*.json").Single())=="{broken"&&
       File.ReadAllBytes(previousPreference).SequenceEqual(previousBytes),"repair preserves malformed bytes and previous generation");
 Check(new DeviceLanguagePreferenceStore(languageRoot).Read()==new DeviceLanguagePreferenceStore.Preference("en","es"),"repaired language survives reopen");
 File.Delete(preferencePath); // isolated fixture
 Check(await preference.ObserveInstallerAsync("en") is null,"missing active never resurrects older installer epoch");
 await Reject(()=>preference.SaveAsync("en","en",true),"legacy startup cannot replace missing active with unresolved previous");
 Check(!File.Exists(preferencePath)&&File.ReadAllBytes(previousPreference).SequenceEqual(previousBytes),"missing active leaves previous intact");
 Check(await preference.SaveAsync("en","es",false)==new DeviceLanguagePreferenceStore.Preference("en","es")&&
       File.ReadAllBytes(previousPreference).SequenceEqual(previousBytes),"explicit choice reestablishes missing active");
 // Alias points at a distinct directory, not at an ancestor of itself.
 string aliasTarget=Path.GetDirectoryName(audioRoot)!;
 string externalAlias=Path.Combine(Path.GetTempPath(),"mlv-recovery-alias-"+Guid.NewGuid().ToString("N"));
 if(OperatingSystem.IsWindows())
 {
  var start=new System.Diagnostics.ProcessStartInfo("cmd.exe",$"/d /c mklink /J \"{externalAlias}\" \"{aliasTarget}\""){UseShellExecute=false,CreateNoWindow=true};
  using var process=System.Diagnostics.Process.Start(start)??throw new Exception("Cannot create junction fixture");
  await process.WaitForExitAsync();
  Check(process.ExitCode==0&&File.GetAttributes(externalAlias).HasFlag(FileAttributes.ReparsePoint),"real directory junction fixture");
 }
 else Directory.CreateSymbolicLink(externalAlias,aliasTarget);
 try
 {
  string redirectedAudio=Path.Combine(externalAlias,Path.GetFileName(audioRoot),"redirected.wav");
  await Reject(()=>audio.ExportFocusCopyAsync(track,originalTrack.Sha256,redirectedAudio),"Focus export rejects ancestor redirect into recovery store");
  await Reject(()=>audio.ExportAlarmCopyAsync(oldCopy.Generation,oldCopy.Meta.Sha256,redirectedAudio),"alarm sound export rejects ancestor redirect");
  Check(!File.Exists(Path.Combine(audioRoot,"redirected.wav")),"redirected export created no file");
  await Reject(()=>Task.Run(()=>new DeviceAudioRecoveryStore(Path.Combine(externalAlias,Path.GetFileName(audioRoot))).InspectFocus()),"audio store rejects redirected ancestor");
  await Reject(()=>Task.Run(()=>new DeviceLanguagePreferenceStore(Path.Combine(externalAlias,"device-language")).Read()),"language store rejects redirected ancestor");
  await Reject(()=>Task.Run(()=>new DeviceAlarmRecoveryStore(Path.Combine(externalAlias,"redirected-alarms")).Exists()),"alarm store rejects redirected ancestor even for missing leaf");
  await Reject(()=>Task.Run(()=>new WindowsRecoveryStore(Path.Combine(externalAlias,"redirected-board")).Folder(a)),"account board rejects redirected ancestor even for missing leaf");
  await Reject(()=>VerifiedBackupFile.WriteAsync(Path.Combine(externalAlias,"device-language","redirected.json"),Snapshot(1),overwrite:false),"verified backup writer rejects redirected ancestor");
  Check(!File.Exists(Path.Combine(languageRoot,"redirected.json")),"shared backup path guard leaves original store untouched");
 }
 finally{Directory.Delete(externalAlias);}
 Console.WriteLine($"Recovery store: {count} assertions passed");
}finally{Directory.Delete(root,true);}
