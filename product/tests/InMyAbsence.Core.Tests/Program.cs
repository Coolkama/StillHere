using InMyAbsence.Core;
int n = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception("FAIL " + name);
    Console.WriteLine("PASS " + name);
    n++;
}
const long now = 1_800_000_000_000;
long floor = now - 60_000;
Check(ActivityRules.IsAutomaticCandidate(18, now - 500, floor, 0, now), "recent keyguard dismissal candidate");
foreach (int kind in new[] { 1, 7, 8, 15, 16, 17, 19, 26, 27, 999 })
    Check(!ActivityRules.IsAutomaticCandidate(kind, now - 500, floor, 0, now), $"non-qualifying event {kind}");
Check(!ActivityRules.IsAutomaticCandidate(18, now, now + 1, 0, now), "before enrolment");
Check(!ActivityRules.IsAutomaticCandidate(18, now + 1, floor, 0, now), "future");
Check(!ActivityRules.IsAutomaticCandidate(18, now - 500, floor, now - 500, now), "duplicate");
Check(!ActivityRules.IsAutomaticCandidate(18, now - 501, floor, now - 500, now), "older");
Check(!ActivityRules.IsAutomaticCandidate(18, now - ActivityRules.MaxAgeMs - 1, 0, 0, now), "stale");
Check(ActivityRules.ScanStart(floor, now - 300, now) == floor, "overlap bounded by starting time");
Check(ActivityRules.ScanStart(0, now - 2 * ActivityRules.MaxAgeMs, now) == now - ActivityRules.MaxAgeMs, "bounded history");
Check(!ActivityRules.ClockDiscontinuity(now, 1000, now + 60_000, 61_000), "normal clock");
Check(ActivityRules.ClockDiscontinuity(now, 100_000, now + 10_000, 1_000), "reboot");
Check(ActivityRules.ClockDiscontinuity(now, 1_000, now - 1, 2_000), "clock rolls backwards");
Check(ActivityRules.ClockDiscontinuity(now, 1_000, now + 600_000, 2_000), "clock jumps forward");
Check(PreviewRules.CanQueueUnlock(true,true,false,floor,now-500,0,0,now),"fresh opted-in candidate");
Check(!PreviewRules.CanQueueUnlock(false,true,false,floor,now-500,0,0,now),"automatic preview disabled");
Check(!PreviewRules.CanQueueUnlock(true,false,false,floor,now-500,0,0,now),"permission missing");
Check(!PreviewRules.CanQueueUnlock(true,true,true,floor,now-500,0,0,now),"coverage unknown");
Check(!PreviewRules.CanQueueUnlock(true,true,false,now,now-500,0,0,now),"before new coverage floor");
Check(!PreviewRules.CanQueueUnlock(true,true,false,floor,now-500,now-500,0,now),"already queued");
Check(!PreviewRules.CanQueueUnlock(true,true,false,floor,now-500,0,now-500,now),"already acknowledged");
Check(!PreviewRules.CanSendUnlock(false,true,false,floor,now-500,now),"stop before pending send");
Check(!PreviewRules.CanSendUnlock(true,false,false,floor,now-500,now),"revocation before pending send");
Check(!PreviewRules.CanSendUnlock(true,true,true,floor,now-500,now),"gap before pending send");
Check(!PreviewRules.Fresh(now+1,now),"future timestamp");
Check(!PreviewRules.Fresh(now-ActivityRules.MaxAgeMs-1,now),"expired timestamp");

// Alternative event research is local and cannot qualify an automatic check-in.
var diagnostic = new AlternativeActivityDiagnostics();
void Observe(int kind,long t) => diagnostic.Observe(kind,t,floor,now,floor);
Observe(1,floor+10);
Check(diagnostic.InteractiveForegroundCount==0,"foreground without known screen state");
Observe(7,floor+20); Observe(7,floor+20); Observe(8,floor+21);
Check(diagnostic.UserInteractionCount==1&&diagnostic.ShortcutInvocationCount==1,"alternative events deduplicate per kind");
Observe(15,floor+30); Observe(1,floor+30); Observe(1,floor+31); Observe(1,floor+31);
Check(diagnostic.InteractiveForegroundCount==1,"known interactive foreground, not same-time wake or duplicate");
Observe(16,floor+40); Observe(1,floor+41); Observe(15,floor+40); Observe(1,floor+42);
Check(diagnostic.ScreenNonInteractiveCount==1&&diagnostic.InteractiveForegroundCount==1,"screen off and tied wake cannot corroborate");
Observe(15,floor+50); Observe(1,floor+51);
Check(diagnostic.InteractiveForegroundCount==2,"subsequent interactive foreground");
diagnostic.BreakCoverage(); Observe(1,floor+52);
Check(!diagnostic.ScreenInteractive&&diagnostic.InteractiveForegroundCount==2,"unknown screen state after coverage break");
Observe(7,floor-1); Observe(8,now);
Check(diagnostic.UserInteractionCount==1&&diagnostic.ShortcutInvocationCount==1,"diagnostics ignore outside covered interval");
Check(!AlternativeActivityDiagnostics.IsTracked(18)&&!AlternativeActivityDiagnostics.IsTracked(27),"diagnostic set excludes unlock and boot");

// Local draft modelling is independent of the activity and release simulation models.
bool Refuses(Action action)
{
    try{action();return false;}catch(ArgumentException){return true;}catch(InvalidOperationException){return true;}
}
var individual=DraftRules.Normalize(" A test ","Fictional message",[new("Alice","alice@example.com"),new("","")]);
Check(individual.Subject=="A test"&&individual.Recipients.Count==1,"individual draft normalization");
var group=DraftRules.Normalize("Group","Fictional",[new("Alice","alice@example.com"),new("Bob","bob@example.com")]);
Check(group.Recipients.Count==2,"independent shared group draft");
Check(Refuses(()=>DraftRules.Normalize("Duplicate","x",[new("A","alice@example.com"),new("B","ALICE@example.com")])),"case-insensitive recipient duplicate refused");
Check(Refuses(()=>DraftRules.Normalize("Invalid","x",[new("A","not an email")])),"invalid address refused");
Check(Refuses(()=>DraftRules.Normalize("Invalid","x",[new("A","Alice <alice@example.com>")])),"display-address injection refused");
Check(Refuses(()=>DraftRules.Normalize("Invalid\r\nSubject","x",[])),"header lines refused");
Check(Refuses(()=>DraftRules.Normalize("",new string('x',DraftRules.MaxBody+1),[])),"bounded body");
Check(Refuses(()=>DraftRules.Normalize("","  ",[])),"blank draft refused");
Check(DraftRules.Normalize("Unfinished","",[]).Recipients.Count==0,"unfinished draft permitted");
var records=DraftRules.Save([],Guid.Empty,0,individual,now);
var first=records.Single();
records=DraftRules.Save(records,Guid.Empty,0,group,now+1);
var second=records.Single(x=>x.Id!=first.Id);
Check(first.Revision==1&&second.Revision==1&&first.Id!=second.Id,"independent durable draft identities");
var edited=DraftRules.Save(records,first.Id,1,DraftRules.Normalize("Changed","Edited",[]),now+2);
Check(edited.Single(x=>x.Id==first.Id).Revision==2&&edited.Single(x=>x.Id==second.Id)==second,"revision update does not change other draft");
Check(Refuses(()=>DraftRules.Save(edited,first.Id,1,individual,now+3)),"stale update refused");
Check(Refuses(()=>DraftRules.Delete(edited,first.Id,1)),"stale delete refused");
Check(DraftRules.Delete(edited,first.Id,2).Single()==second,"delete removes only selected record");
// Preparation model, backward compatible with v1 encrypted local envelopes.
var legacy=System.Text.Json.JsonSerializer.Deserialize<LocalDraft>("{\"Id\":\"00000000-0000-0000-0000-000000000001\",\"Revision\":1,\"CreatedAt\":1,\"UpdatedAt\":1,\"Content\":{\"Subject\":\"Old\",\"Body\":\"Legacy\",\"Recipients\":[]}}")!;
DraftRules.ValidateStore([legacy]);
Check(!legacy.Reviewed&&legacy.Content.CustomSchedule is null&&legacy.Content.Attachments is null,"old encrypted draft schema remains readable");
var prefs=new ReleasePreferences(new(7,3),"owner@example.invalid","UTC",30);
prefs.Validate();
var file=new DraftAttachment(Guid.NewGuid(),"fixture.txt",[1,2,3,4]);
var withFile=DraftRules.Normalize("Group","Example",[new("Alice","alice@example.invalid"),new("Bob","bob@example.invalid")],new(10,4),[file]);
Check(ReleasePreparation.ScheduleFor(withFile,prefs)==new ReleaseSchedule(10,4),"independent custom schedule");
Check(ReleasePreparation.ScheduleFor(individual,prefs)==prefs.Schedule,"default schedule inherited");
Check(Refuses(()=>DraftRules.Normalize("Invalid","x",[],new(0,3))),"reject invalid policy");
Check(Refuses(()=>DraftRules.Normalize("Invalid","x",[],null,[file with{Name="../escape"}])),"reject file traversal names");
Check(Refuses(()=>DraftRules.Normalize("Invalid","x",[],null,[file with{Bytes=new byte[DraftRules.MaxAttachmentBytes+1]}])),"reject oversized attachment");
Check(Refuses(()=>DraftRules.Normalize("Invalid","x",[],null,[file,file])),"reject duplicate file identities");
Check(Refuses(()=>DraftRules.Save([],Guid.Empty,0,withFile,now,true,ReleasePreferences.Default)),"review requires warning email");
Check(Refuses(()=>DraftRules.Save([],Guid.Empty,0,DraftRules.Normalize("Incomplete","",[]),now,true,prefs)),"review requires complete message");
Check(Refuses(()=>DraftRules.Save([],Guid.Empty,0,withFile,now,true,prefs)), "group review requires visibility acknowledgement");
var ready=DraftRules.Save([],Guid.Empty,0,withFile,now,true,prefs,true);
Check(ready.Single().Reviewed&&ready.Single().Content.Attachments!.Single().Bytes.SequenceEqual(file.Bytes),"reviewed group content and actual attachment bytes saved");
var roundTrip=System.Text.Json.JsonSerializer.Deserialize<List<LocalDraft>>(System.Text.Json.JsonSerializer.Serialize(ready))!;
DraftRules.ValidateStore(roundTrip);
Check(roundTrip.Single().Reviewed&&roundTrip.Single().Content.Attachments!.Single().Bytes.SequenceEqual(file.Bytes),"attachment and policy survive JSON roundtrip");
var editReady=DraftRules.Save(ready,ready[0].Id,1,withFile,now+1);
Check(!editReady.Single().Reviewed&&editReady.Single().Revision==2,"ordinary edit invalidates review");
var mixed=DraftRules.Save(ready,Guid.Empty,0,individual,now,true,prefs);
var newDefaults=ReleasePreparation.ChangePreferences(mixed,prefs,prefs with{Schedule=new(14,7)});
Check(newDefaults.Single(x=>x.Id==ready[0].Id).Reviewed&&!newDefaults.Single(x=>x.Id!=ready[0].Id).Reviewed,"default changes invalidate only inherited reviews");
Check(ReleasePreparation.ChangePreferences(mixed,prefs,prefs with{WarningEmail="other@example.invalid"}).All(x=>!x.Reviewed),"warning recipient changes invalidate all reviews");
Check(ReleasePreparation.ChangePreferences(mixed,prefs,prefs with{TimeZoneId="Europe/London"}).All(x=>!x.Reviewed),"zone changes invalidate all reviews");
Check(ReleasePreparation.ChangePreferences(mixed,prefs,prefs with{ReviewAfterDays=10}).All(x=>x.Reviewed),"reminder change does not affect reviews");
Check(!ReleasePreparation.ReviewDue(ready[0],prefs,now+30*86400000L-1)&&ReleasePreparation.ReviewDue(ready[0],prefs,now+30*86400000L),"review reminder boundary");
Check(!ReleasePreparation.ReviewDue(ready[0],prefs with{ReviewAfterDays=0},now+31*86400000L),"reminders can be disabled");
Check(Refuses(()=> (prefs with{WarningEmail="invalid"}).Validate()),"invalid warning destination refused");
Check(Refuses(()=> (prefs with{TimeZoneId="Not/A/Zone"}).Validate()),"invalid zone refused");
var large=DraftRules.Normalize("Large","x",[],null,[new DraftAttachment(Guid.NewGuid(),"test.bin",new byte[DraftRules.MaxAttachmentBytes])]);
var full=DraftRules.Save([],Guid.Empty,0,large,now);
Check(Refuses(()=>DraftRules.Save(full,Guid.Empty,0,withFile,now)),"aggregate attachment cap enforced before save");
Check(full.Single().Content.Attachments!.Single().Bytes.Length==10*1024*1024,"10 MiB individual and aggregate boundary accepted");
var rich=DraftRules.Normalize("Rich","Hello & world",[new("Alice","alice@example.invalid")],null,null,
    [new("B",0,5),new("I",8,5),new("L",8,5,"https://example.invalid/?a=1&b=2")]);
Check(rich.Formatting!.Count==3,"bounded rich formatting and safe link");
Check(Refuses(()=>DraftRules.Normalize("Rich","hi",[],null,null,[new("L",0,2,"javascript:alert(1)")])), "unsafe link rejected");
Check(Refuses(()=>DraftRules.Normalize("Rich","hi",[],null,null,[new("B",1,2)])), "out of bounds formatting rejected");
Check(Refuses(()=>DraftRules.Normalize("Rich","😀",[],null,null,[new("B",0,1)])), "surrogate pair cannot be split");
var richRoundtrip=System.Text.Json.JsonSerializer.Deserialize<DraftContent>(System.Text.Json.JsonSerializer.Serialize(rich))!;
Check(richRoundtrip.Body==rich.Body&&richRoundtrip.Formatting!.SequenceEqual(rich.Formatting!),"rich formatting roundtrip");
Check(MessageFormatting.PlainText(rich)=="Hello & world\n\nLinks:\nhttps://example.invalid/?a=1&b=2","legacy formatting removed but link destination preserved");
var plainBody=DraftRules.Normalize("Plain",MessageFormatting.PlainText(rich),rich.Recipients);
Check(plainBody.Formatting is null&&plainBody.Body.EndsWith("https://example.invalid/?a=1&b=2"),"new plain editor save needs no formatting metadata");
var literal=DraftRules.Normalize("Literal","<b>literal</b>\nLine 2",rich.Recipients);
Check(MessageFormatting.PlainText(literal)==literal.Body,"plain drafts retain exact text and line breaks");
var confirmed=DraftRules.ConfirmReview(ready,ready[0].Id,1,now+31*86400000L,prefs).Single();
Check(confirmed.Reviewed&&confirmed.Revision==1&&confirmed.LastReviewedAt==now+31*86400000L&&confirmed.UpdatedAt==now,"unchanged confirmation preserves delivery revision and original update time");
Check(!ReleasePreparation.ReviewDue(confirmed,prefs,now+31*86400000L),"confirmation resets only its review age");
Check(Refuses(()=>DraftRules.ConfirmReview(ready,ready[0].Id,2,now,prefs)),"stale confirmation refused");
Check(Refuses(()=>DraftRules.ConfirmReview(DraftRules.Save([],Guid.Empty,0,withFile,now),Guid.Empty,1,now,prefs)),"unmatched confirmation refused");
var unreviewedGroup=DraftRules.Save([],Guid.Empty,0,withFile,now);
Check(Refuses(()=>DraftRules.ConfirmReview(unreviewedGroup,unreviewedGroup[0].Id,1,now,prefs)),"unacknowledged group card cannot be confirmed");
var acknowledgedGroup=DraftRules.Save([],Guid.Empty,0,withFile,now,false,null,true);
Check(DraftRules.ConfirmReview(acknowledgedGroup,acknowledgedGroup[0].Id,1,now,prefs)[0].Reviewed,"group may be confirmed without full preview after acknowledgement");
var largePlain=System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new{Version=1,Drafts=full,Preferences=prefs});
Check(largePlain.Length<WorkspaceCrypto.MaxBytes-28,"largest attachment fits encrypted workspace cap");

// Only the definitive unauthorized first project POST can be retried.
const string setupTitle="In-My-Absence-Preview-012345abcdef";
Check(SetupRecoveryRules.CanRetryRejectedCreate("GOOGLE_HTTP_401","CREATE_PROJECT",setupTitle,false,false),"definite first-create HTTP 401 recoverable");
foreach(var s in new[]{"CREATING_PROJECT","GOOGLE_OR_NETWORK_ERROR","GOOGLE_HTTP_500","GOOGLE_HTTP_403","READY"})
    Check(!SetupRecoveryRules.CanRetryRejectedCreate(s,"CREATE_PROJECT",setupTitle,false,false),"ambiguous or different outcome blocked: "+s);
Check(!SetupRecoveryRules.CanRetryRejectedCreate("GOOGLE_HTTP_401","CREATE_PROJECT",setupTitle,true,false),"known remote project/deployment evidence blocks retry");
Check(!SetupRecoveryRules.CanRetryRejectedCreate("GOOGLE_HTTP_401","VERIFY_DEPLOYMENTS",setupTitle,false,false),"later writes not retryable");
Check(!SetupRecoveryRules.CanRetryRejectedCreate("GOOGLE_HTTP_401","CREATE_PROJECT",setupTitle,false,true),"terminal closure blocks retry");
Check(!SetupRecoveryRules.CanRetryRejectedCreate("GOOGLE_HTTP_401","CREATE_PROJECT","unrelated project",false,false),"unrelated project title refused");
Check(!SetupRecoveryRules.CanRetryRejectedCreate("GOOGLE_HTTP_401","CREATE_PROJECT","In-My-Absence-Preview-012345abcXYZ",false,false),"unexpected project title refused");
foreach(int code in new[]{408,429,500,502,503,504})
{
    Check(RecoveryRules.TransientStatus("GOOGLE_HTTP_"+code),"transient management "+code);
    Check(RecoveryRules.TransientStatus("TEMPORARY_HTTP_"+code),"transient endpoint "+code);
}
foreach(int code in new[]{400,401,403,404,409,501})
    Check(!RecoveryRules.TransientStatus("GOOGLE_HTTP_"+code),"do not retry HTTP "+code);
Check(RecoveryRules.CanRepeatManagement("GET")&&RecoveryRules.CanRepeatManagement("PUT"),"read and exact replacement can retry");
Check(!RecoveryRules.CanRepeatManagement("POST")&&!RecoveryRules.CanRepeatManagement("DELETE"),"no blind creation or deletion retries");
Check(RecoveryRules.CanWaitForSetup("WAITING_FOR_OWNER_APPROVAL_OR_REFUSED"),"bounded setup propagation wait");
Check(RecoveryRules.CanWaitForCloseReceipt("ENDPOINT_NOT_JSON"),"bounded terminal endpoint propagation wait");
foreach(var error in new[]{"ACK_SIGNATURE_INVALID","ACK_NONCE_MISMATCH","BACKEND_REFUSED","RUNTIME_OR_PRIVACY_NOT_VERIFIED"})
    Check(!RecoveryRules.CanWaitForSetup(error)&&!RecoveryRules.CanWaitForCloseReceipt(error),"security failures stop: "+error);
Check(RecoveryRules.MaxImmediateAttempts==3&&RecoveryRules.DelayMs(2)>RecoveryRules.DelayMs(1),"bounded increasing delay");
Check(ClosureRules.ArchiveVersionKind(false,3,1,2,3)=="TERMINAL","retire verified terminal public version");
Check(ClosureRules.ArchiveVersionKind(false,2,1,2,3)=="ORIGINAL_PUBLIC","retire previously verified public version after signed closure");
Check(ClosureRules.ArchiveVersionKind(true,1,1,2,3)=="OWNER","retire exact owner version");
Check(ClosureRules.ArchiveVersionKind(false,4,1,2,3)=="UNVERIFIED","unknown public version refused");
Check(ClosureRules.ArchiveVersionKind(false,1,1,2,3)=="UNVERIFIED","owner version on public deployment refused");
Check(ClosureRules.ArchiveVersionKind(true,3,1,2,3)=="UNVERIFIED","terminal version on owner deployment refused");
Check(ClosureRules.ArchiveVersionKind(false,2,1,2,0)=="UNVERIFIED","no terminal version proof refused");
Check(ClosureRules.ArchiveVersionKind(false,0,1,2,3)=="UNVERIFIED","head/nonversioned deployment refused");
Check(ClosureRules.ArchiveReadAttempts==12&&ClosureRules.ArchiveReadDelayMs(1)>0&&ClosureRules.ArchiveReadDelayMs(11)<=10000,"deployment retirement gets a bounded propagation window");
Check(Enumerable.Range(1,ClosureRules.ArchiveReadAttempts-1).Sum(ClosureRules.ArchiveReadDelayMs)>=60000,"retirement allows at least one minute of read-only propagation");
Check(ClosureRules.CanRecheckArchiveRead("DEPLOYMENT_CONFIG_MISMATCH"),"bounded re-read after config mismatch");
Check(!ClosureRules.CanRecheckArchiveRead("SOURCE_MISMATCH")&&!ClosureRules.CanRecheckArchiveRead("PROJECT_IDENTITY_MISMATCH"),"never weaken source or project identity checks");
Check(SetupPresentationRules.AssetName(0)=="SetupLegacy.txt","existing installation exact legacy setup template");
Check(SetupPresentationRules.AssetName(SetupPresentationRules.CurrentRevision)=="Setup.txt","fresh installation new setup template");
Check(Refuses(()=>SetupPresentationRules.AssetName(99)),"unrecognized template revision refused");
Check(SetupPresentationRules.LooksLikeSetupPage("Setting up your private space…"),"legacy rendered setup page not proof of anonymous denial");
Check(SetupPresentationRules.LooksLikeSetupPage("In My Absence is being set up privately on your Google account."),"new rendered setup page not proof of anonymous denial");
Check(!SetupPresentationRules.LooksLikeSetupPage("You need access"),"actual access denial does not look like owner setup");
// Cloud workspace AES-GCM, independent keyed plaintext identity, tamper refusal.
var workspaceKey=System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
var workspacePlain=System.Text.Encoding.UTF8.GetBytes("fictional encrypted workspace and attachment bytes");
var wsPacked=WorkspaceCrypto.Encrypt(workspaceKey,workspacePlain);
Check(wsPacked.Length==workspacePlain.Length+28,"workspace encrypted envelope length");
Check(WorkspaceCrypto.Decrypt(workspaceKey,wsPacked).SequenceEqual(workspacePlain),"workspace AES-GCM round trip");
Check(!WorkspaceCrypto.Encrypt(workspaceKey,workspacePlain).SequenceEqual(wsPacked),"fresh workspace nonce");
Check(WorkspaceCrypto.Tag(workspaceKey,workspacePlain)==WorkspaceCrypto.Tag(workspaceKey,workspacePlain),"stable keyed content identity");
Check(WorkspaceCrypto.Tag(workspaceKey,workspacePlain)!=WorkspaceCrypto.Tag(workspaceKey,[1,2,3]),"changed workspace changes identity");
Check(WorkspaceCrypto.Digest(wsPacked).Length==64,"workspace binary SHA-256 checksum");
bool tamperRejected=false;
wsPacked[^1]^=1;
try{WorkspaceCrypto.Decrypt(workspaceKey,wsPacked);}catch(System.Security.Cryptography.CryptographicException){tamperRejected=true;}
Check(tamperRejected,"workspace ciphertext tampering fails authentication");
Check(OnboardingRules.ResumeStep("")==0,"fresh onboarding begins at welcome");
Check(OnboardingRules.ResumeStep(OnboardingRules.Requested)==1,"permission flow resumes at check-in choice");
Check(OnboardingRules.ResumeStep(OnboardingRules.Manual)==2,"manual choice resumes at Google connection");
Check(OnboardingRules.ResumeStep(OnboardingRules.Automatic)==2,"automatic selection resumes at Google connection");
Check(OnboardingRules.CompletedMilestones(false,true,true,true)==0,"no progress before account access");
Check(OnboardingRules.CompletedMilestones(true,false,true,true)==1,"no progress before verified deployments");
Check(OnboardingRules.CompletedMilestones(true,true,false,true)==2,"no progress before phone connection");
Check(OnboardingRules.CompletedMilestones(true,true,true,false)==3,"no completion before verified storage and delivery");
Check(OnboardingRules.CompletedMilestones(true,true,true,true)==4,"all setup evidence present");
Check(SetupRecoveryRules.IsPreviewTitle(SetupRecoveryRules.NewTitlePrefix+"012345abcdef"),"human-readable new project name");
Check(SetupRecoveryRules.IsPreviewTitle("In-My-Absence-Preview-012345abcdef"),"old project identity retained");
Check(!SetupRecoveryRules.IsPreviewTitle(SetupRecoveryRules.NewTitlePrefix+"012345abcdeg"),"reject inexact new project name");
Check(SetupRecoveryRules.CanRetryRejectedCreate("GOOGLE_HTTP_401","CREATE_PROJECT",SetupRecoveryRules.NewTitlePrefix+"012345abcdef",false,false),"new project name supports safe initial rejection recovery");
Check(ClosureRules.PrepareVersionKind(true,2,2,3,0,false)=="OWNER","closure preflight accepts recorded owner");
Check(ClosureRules.PrepareVersionKind(false,3,2,3,0,false)=="ORIGINAL_PUBLIC","preflight accepts exact public original without terminal");
Check(ClosureRules.PrepareVersionKind(false,4,2,3,4,false)=="TERMINAL","preflight resumes recorded terminal");
Check(ClosureRules.PrepareVersionKind(false,4,2,3,4,true)=="TERMINAL","terminal polling accepts recorded terminal only");
Check(ClosureRules.PrepareVersionKind(false,3,2,3,4,true)=="UNVERIFIED","terminal polling rejects previous public");
Check(ClosureRules.PrepareVersionKind(true,4,2,3,4,false)=="UNVERIFIED","owner cannot be terminal");
Check(ClosureRules.PrepareVersionKind(false,5,2,3,4,false)=="UNVERIFIED","unknown public generation rejected");
Check(ClosureRules.PrepareVersionKind(false,0,2,3,0,false)=="UNVERIFIED","no missing version acceptance");
Check(ClosureRules.CanRecheckPrepareRead("CLOSE_DEPLOYMENT_CHANGED"),"read-only version check can re-read");
Check(ClosureRules.CanRecheckPrepareRead("CLOSE_PREPARE_MANIFEST_MISMATCH"),"read-only manifest check can re-read");
Check(!ClosureRules.CanRecheckPrepareRead("SOURCE_MISMATCH"),"source mismatch is not auto-retried");
Check(!ClosureRules.CanRecheckPrepareRead("CLOSE_VERSION_WRITE_UNRESOLVED"),"ambiguous version write never retried");
// The update splash is reserved for an already provisioned account.
Check(UpdatePresentationRules.ExistingAccount("SETUP_COMPLETE",false,false,true,false),"existing account eligible for update splash");
Check(!UpdatePresentationRules.ExistingAccount("READY",false,false,false,false),"fresh onboarding never uses update splash");
Check(!UpdatePresentationRules.ExistingAccount("SETUP_COMPLETE",true,false,true,false),"first setup waiting for consent stays onboarding");
Check(!UpdatePresentationRules.ExistingAccount("SETUP_COMPLETE",false,true,true,false),"closure never uses update splash");
Check(!UpdatePresentationRules.ExistingAccount("SETUP_COMPLETE",false,false,true,true),"ambiguous pending provisioning not treated as update");
Check(UpdatePresentationRules.ShouldShow(true,true,false,false),"package-only update has a splash");
Check(UpdatePresentationRules.ShouldShow(true,false,true,false),"interrupted account upgrade resumes with splash");
Check(UpdatePresentationRules.ShouldShow(true,false,false,true),"pending existing account access verification has a splash");
Check(!UpdatePresentationRules.ShouldShow(true,false,false,false),"ordinary same-version launch has no update splash");
Check(!UpdatePresentationRules.ShouldShow(false,true,true,true),"fresh onboarding and closure never masked by update splash");
// History renders only acknowledged receipts; earlier counters are not events.
var firstHistory=CheckInHistory.Remember(null,22,1000,1100,PreviewRules.Unlock);
Check(firstHistory.Count==1&&firstHistory[0].ObservedAt==1000,"older installations seed only the latest confirmed receipt");
Check(CheckInHistory.Remember(null,0,1000,1100,PreviewRules.Manual).Count==0,"no accepted ledger means no history entry");
Check(CheckInHistory.Remember(firstHistory,22,1000,1100,PreviewRules.Unlock).Count==1,"retry and repeated signed ledger receipt do not duplicate");
var nextHistory=CheckInHistory.Remember(firstHistory,23,2000,2100,PreviewRules.Manual);
Check(nextHistory.Count==2&&nextHistory[0].Source==PreviewRules.Manual&&nextHistory[1].Source==PreviewRules.Unlock,"manual and automatic history sorted newest first");
Check(CheckInHistory.Remember(nextHistory,24,3000,2999,PreviewRules.Manual).Count==2,"invalid receipt times cannot add a row");
Check(CheckInHistory.Remember(nextHistory,24,3000,3100,"UNKNOWN").Count==2,"unknown source cannot add a row");
var manyHistory=Enumerable.Range(1,CheckInHistory.MaxEntries+3).Select(i=>new CheckInReceipt(i,i+1,PreviewRules.Unlock));
var boundedHistory=CheckInHistory.Remember(manyHistory,CheckInHistory.MaxEntries+3,CheckInHistory.MaxEntries+3,CheckInHistory.MaxEntries+4,PreviewRules.Unlock);
Check(boundedHistory.Count==CheckInHistory.MaxEntries&&boundedHistory[0].ObservedAt==CheckInHistory.MaxEntries+3&&boundedHistory[^1].ObservedAt==4,"bounded history retains most recent confirmed entries");
var roundtripHistory=System.Text.Json.JsonSerializer.Deserialize<List<CheckInReceipt>>(System.Text.Json.JsonSerializer.Serialize(nextHistory));
Check(roundtripHistory is not null&&roundtripHistory.SequenceEqual(nextHistory),"local history JSON roundtrips without changing confirmed entries");
Console.WriteLine($"PASS {n} local classifier, preview eligibility, draft and recovery assertions. No phone evidence yet.");


