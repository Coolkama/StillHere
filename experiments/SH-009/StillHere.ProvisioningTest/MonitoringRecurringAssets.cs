internal static class MonitoringRecurringAssets
{
    public static string Manifest => MonitoringAssets.Manifest;
    public static string Html => MonitoringAssets.Html
        .Replace("Checks local calendar boundaries and briefly registers a daily trigger, then removes it. A separate accelerated timer", "Daily registration has already been observed. This test independently verifies that the previous daily trigger is gone; it will not create another daily trigger. An accelerated timer")
        .Replace("Start three-tick test", "Start recurrence-only test");
    public static string Source
    {
        get
        {
            var s = MonitoringAssets.Source
                .Replace("SH015_KEY='SH015_RUN'", "SH015_KEY='SH015_RECURRENCE_RUN'")
                .Replace("function sh015Prior_(p){return ", "function sh015Prior_(p){const raw=p.getProperty('SH015_DIAGNOSTIC_RUN');const old=raw?JSON.parse(raw):null;return !!old&&old.status==='FAILED_OR_UNKNOWN'&&old.phase==='DELETE_DAILY'&&old.dailyTriggerReturned===true&&old.dailyTriggerObserved===true&&old.ticks.length===0&&!old.dailyRegistrationVerified&&old.ownerHash===sh015Hash_(Session.getEffectiveUser().getEmail())&&")
                .Replace("deadline:r?r.deadline:null", "deadline:r?r.deadline:null,phase:r?r.phase:null,failurePhase:r?r.failurePhase||null:null,errorCode:r?r.errorCode||null:null,dailyRegistrationPreviouslyObserved:sh015Prior_(p),dailyRemovalIndependentlyVerified:r?!!r.dailyRemovalIndependentlyVerified:false,cleanupDeletionError:r?r.cleanupDeletionError||null:null,cleanupVerified:r?!!r.cleanupVerified:false,priorDiagnosticPreserved:!!p.getProperty('SH015_DIAGNOSTIC_RUN')")
                .Replace("r.ticks.length!==SH015_LIMIT||!r.dailyRegistrationVerified||f.failed.length", "r.ticks.length!==SH015_LIMIT||!r.dailyRegistrationVerified||!r.cleanupVerified||f.failed.length")
                .Replace("t.getUniqueId()===id", "String(t.getUniqueId())===id");
            var start = s.IndexOf("function startMonitoringProbe()", StringComparison.Ordinal);
            var end = s.IndexOf("function sh015DailyRegistrationProbe_", start, StringComparison.Ordinal);
            s = s[..start] + RecurrenceSource + "\n" + s[end..];
            return s.Replace("if(r&&r.ownerHash===sh015Hash_(email)&&sh015Triggers_().length)sh015Finish_(p,r,r.status==='PASS'?'PASS':'CANCELLED');", "if(r&&r.ownerHash===sh015Hash_(email)&&(sh015Triggers_().length||r.status==='CLEANUP_REQUIRED'))sh015Finish_(p,r,r.pendingTerminalStatus==='PASS'?'PASS':'CANCELLED');");
        }
    }

    private const string RecurrenceSource = """
        function sh015WaitFor_(predicate){for(let i=0;i<5;i++){if(predicate())return true;if(i<4)Utilities.sleep(1000);}return false;}
        function sh015SanitizedError_(e){
          const m=String(e&&e.message||'').toLowerCase();
          for(const code of ['PREVIOUS_DAILY_NOT_CLEAN','RECURRING_RETURN_INVALID','RECURRING_NOT_VISIBLE'])if(m===code.toLowerCase())return code;
          if(/authoriz|permission|access denied|scope/.test(m))return 'AUTHORIZATION_OR_PERMISSION';
          if(/quota|too many|limit exceeded|service invoked/.test(m))return 'QUOTA_OR_LIMIT';
          if(/invalid argument|schedule|interval/.test(m))return 'SCHEDULE_OR_ARGUMENT';
          if(/timeout|timed out|deadline/.test(m))return 'TIMEOUT';
          if(/internal|unavailable|temporar|server/.test(m))return 'SERVICE_ERROR';
          return 'UNCLASSIFIED_GOOGLE_OR_SCRIPT_ERROR';
        }
        function sh015Finish_(p,r,target){
          // Persist cessation of work before deletion. An error from delete is not proof a trigger still exists.
          r.pendingTerminalStatus=target;r.status='CLEANUP_REQUIRED';r.phase='CLEANUP';r.cleanupVerified=false;sh015Save_(p,r);
          try{
            // Delete the handles freshly enumerated by the project, not the object from create().
            for(const t of sh015Triggers_())try{ScriptApp.deleteTrigger(t);}catch(e){r.cleanupDeletionError=sh015SanitizedError_(e);}
            let gone=sh015WaitFor_(()=>sh015Triggers_().length===0);
            if(gone){Utilities.sleep(1500);gone=sh015Triggers_().length===0;}
            r.cleanupVerified=gone;
            r.status=gone?target:'CLEANUP_REQUIRED';r.phase=gone?'CLEANUP_VERIFIED':'CLEANUP_NOT_VERIFIED';sh015Save_(p,r);
          }catch(e){r.cleanupDeletionError=sh015SanitizedError_(e);r.status='CLEANUP_REQUIRED';sh015Save_(p,r);}
        }
        function startMonitoringProbe(){
          const email=sh015Owner_(),p=sh015Props_(),lock=LockService.getScriptLock();lock.waitLock(10000);
          try{
            if(sh015Status_(p,email).status!=='READY')return sh015Status_(p,email);
            const r={status:'ARMING',ownerHash:sh015Hash_(email),ticks:[],dailyRegistrationVerified:false,dailyRemovalIndependentlyVerified:false,phase:'VERIFY_EMPTY',deadline:new Date(Date.now()+15*60000).toISOString()};sh015Save_(p,r);
            const phase=s=>{r.phase=s;sh015Save_(p,r);};
            try{
              Utilities.sleep(1500);
              if(ScriptApp.getProjectTriggers().length!==0||!sh015Prior_(p))throw Error('PREVIOUS_DAILY_NOT_CLEAN');
              r.dailyRegistrationVerified=true;r.dailyRemovalIndependentlyVerified=true;phase('CREATE_RECURRING');
              // Daily registration was already observed and cleanup independently verified. Never create another daily trigger here.
              const t=ScriptApp.newTrigger(SH015_MINUTE).timeBased().everyMinutes(1).create();phase('VALIDATE_RECURRING_RETURN');
              if(!t||t.getHandlerFunction()!==SH015_MINUTE||!t.getUniqueId())throw Error('RECURRING_RETURN_INVALID');
              r.triggerId=String(t.getUniqueId());phase('VERIFY_RECURRING_VISIBLE');
              if(!sh015WaitFor_(()=>sh015Triggers_().some(t=>t.getHandlerFunction()===SH015_MINUTE&&String(t.getUniqueId())===r.triggerId)))throw Error('RECURRING_NOT_VISIBLE');
              r.status='ARMED';phase('RECURRING_ARMED');
            }catch(e){r.errorCode=sh015SanitizedError_(e);r.failurePhase=r.phase;sh015Finish_(p,r,'FAILED_OR_UNKNOWN');}
            return sh015Status_(p,email);
          }finally{lock.releaseLock();}
        }
        function sh015RecurringProbe_(e){
          const lock=LockService.getScriptLock();lock.waitLock(10000);
          try{
            const p=sh015Props_(),r=sh015Read_(p),id=e&&String(e.triggerUid||'');
            if(!id||!sh015Triggers_().some(t=>t.getHandlerFunction()===SH015_MINUTE&&String(t.getUniqueId())===id))return;
            if(!r){sh015Clear_();return;}
            if(r.status!=='ARMED'||r.triggerId!==id){sh015Finish_(p,r,r.pendingTerminalStatus||'FAILED_OR_UNKNOWN');return;}
            const email=Session.getEffectiveUser().getEmail(),now=new Date(),last=r.ticks[r.ticks.length-1];
            if(!email||sh015Hash_(email)!==r.ownerHash){sh015Finish_(p,r,'FAILED_OWNER_CHECK');return;}
            if(now.getTime()>Date.parse(r.deadline)||!sh015Prior_(p)){sh015Finish_(p,r,'FAILED_EXPIRED_OR_PREREQUISITES');return;}
            try{if(sh015Fixtures_().failed.length)throw Error('Calendar fixture failed');}catch(x){sh015Finish_(p,r,'FAILED_CALENDAR');return;}
            if(last&&Math.floor(Date.parse(last)/60000)>=Math.floor(now.getTime()/60000))return;
            r.ticks.push(now.toISOString());r.phase='RECURRING_TICK';sh015Save_(p,r);
            if(r.ticks.length>=SH015_LIMIT)sh015Finish_(p,r,'PASS');
          }finally{lock.releaseLock();}
        }
        """;
}

