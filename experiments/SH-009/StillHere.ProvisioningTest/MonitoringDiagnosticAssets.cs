internal static class MonitoringDiagnosticAssets
{
    public static string Manifest => MonitoringAssets.Manifest;
    public static string Html => MonitoringAssets.Html
        .Replace("Start three-tick test", "Run one diagnostic three-tick test")
        .Replace("Checks local calendar boundaries and briefly registers a daily trigger, then removes it.", "One diagnostic attempt is allowed only after verifying the previous failed run left zero triggers and no successful ticks. Checks local calendar boundaries and briefly registers and removes a daily trigger.");
    public static string Source
    {
        get
        {
            var source = MonitoringAssets.Source
                .Replace("SH015_KEY='SH015_RUN'", "SH015_KEY='SH015_DIAGNOSTIC_RUN'")
                .Replace("function sh015Prior_(p){return ", "function sh015Prior_(p){const raw=p.getProperty('SH015_RUN');const old=raw?JSON.parse(raw):null;return !!old&&old.status==='FAILED_OR_UNKNOWN'&&old.ticks.length===0&&!old.dailyRegistrationVerified&&old.ownerHash===sh015Hash_(Session.getEffectiveUser().getEmail())&&")
                .Replace("deadline:r?r.deadline:null", "deadline:r?r.deadline:null,previousFailurePreserved:!!p.getProperty('SH015_RUN'),phase:r?r.phase:null,errorCode:r?r.errorCode:null,dailyTriggerReturned:r?!!r.dailyTriggerReturned:false,dailyTriggerObserved:r?!!r.dailyTriggerObserved:false,dailyRemovalObserved:r?!!r.dailyRemovalObserved:false");
            var start = source.IndexOf("function startMonitoringProbe()", StringComparison.Ordinal);
            var end = source.IndexOf("function sh015Finish_", start, StringComparison.Ordinal);
            return source[..start] + DiagnosticStart + "\n" + source[end..];
        }
    }

    private const string DiagnosticStart = """
        function sh015WaitFor_(predicate){
          // Bounded read-only polling: Google trigger listings can lag. Do not repeat any create/delete operation.
          for(let i=0;i<5;i++){if(predicate())return true;if(i<4)Utilities.sleep(1000);}return false;
        }
        function sh015DiagnosticError_(e){
          const m=String(e&&e.message||'').toLowerCase();
          for(const code of ['PREEXISTING_TRIGGER','DAILY_RETURN_INVALID','DAILY_NOT_VISIBLE','DAILY_REMOVAL_NOT_VISIBLE','RECURRING_RETURN_INVALID','RECURRING_NOT_VISIBLE'])if(m===code.toLowerCase())return code;
          if(/authoriz|permission|access denied|scope/.test(m))return 'AUTHORIZATION_OR_PERMISSION';
          if(/quota|too many|limit exceeded|service invoked/.test(m))return 'QUOTA_OR_LIMIT';
          if(/hour|timezone|time zone|frequency|everydays|schedule|interval|invalid argument/.test(m))return 'SCHEDULE_OR_ARGUMENT';
          if(/timeout|timed out|deadline/.test(m))return 'TIMEOUT';
          if(/internal|unavailable|temporar|server/.test(m))return 'SERVICE_ERROR';
          return 'UNCLASSIFIED_GOOGLE_OR_SCRIPT_ERROR';
        }
        function startMonitoringProbe(){
          const email=sh015Owner_(),p=sh015Props_(),lock=LockService.getScriptLock();lock.waitLock(10000);
          try{
            if(sh015Status_(p,email).status!=='READY')return sh015Status_(p,email);
            // Preserve the initial run; create at most one new diagnostic attempt and recheck zero before any trigger write.
            const r={status:'ARMING',ownerHash:sh015Hash_(email),ticks:[],dailyRegistrationVerified:false,phase:'VERIFY_EMPTY',deadline:new Date(Date.now()+15*60000).toISOString()};sh015Save_(p,r);
            let daily=null,recurring=null,dailyDeleteIssued=false;
            const phase=s=>{r.phase=s;sh015Save_(p,r);};
            try{
              Utilities.sleep(1500);
              if(ScriptApp.getProjectTriggers().length!==0)throw Error('PREEXISTING_TRIGGER');
              phase('CREATE_DAILY');daily=ScriptApp.newTrigger(SH015_DAILY).timeBased().atHour(12).everyDays(1).inTimezone(SH015_ZONE).create();
              r.dailyTriggerReturned=!!daily;phase('VALIDATE_DAILY_RETURN');
              if(!daily||daily.getHandlerFunction()!==SH015_DAILY||!daily.getUniqueId())throw Error('DAILY_RETURN_INVALID');
              const id=String(daily.getUniqueId());phase('VERIFY_DAILY_VISIBLE');
              if(!sh015WaitFor_(()=>sh015Triggers_().some(t=>t.getHandlerFunction()===SH015_DAILY&&String(t.getUniqueId())===id)))throw Error('DAILY_NOT_VISIBLE');
              r.dailyTriggerObserved=true;phase('DELETE_DAILY');dailyDeleteIssued=true;ScriptApp.deleteTrigger(daily);
              phase('VERIFY_DAILY_REMOVED');if(!sh015WaitFor_(()=>ScriptApp.getProjectTriggers().length===0))throw Error('DAILY_REMOVAL_NOT_VISIBLE');
              r.dailyRemovalObserved=true;r.dailyRegistrationVerified=true;phase('CREATE_RECURRING');
              recurring=ScriptApp.newTrigger(SH015_MINUTE).timeBased().everyMinutes(1).create();phase('VALIDATE_RECURRING_RETURN');
              if(!recurring||recurring.getHandlerFunction()!==SH015_MINUTE||!recurring.getUniqueId())throw Error('RECURRING_RETURN_INVALID');
              r.triggerId=String(recurring.getUniqueId());phase('VERIFY_RECURRING_VISIBLE');
              if(!sh015WaitFor_(()=>sh015Triggers_().some(t=>t.getHandlerFunction()===SH015_MINUTE&&String(t.getUniqueId())===r.triggerId)))throw Error('RECURRING_NOT_VISIBLE');
              r.status='ARMED';phase('RECURRING_ARMED');
            }catch(e){
              r.errorCode=sh015DiagnosticError_(e);r.status='FAILED_OR_UNKNOWN';sh015Save_(p,r);
              // The phase is persisted before operations. Use the actual returned handles as well as the named-list cleanup.
              // Never create another trigger in response to an uncertain failure. Do not delete unrelated triggers.
              try{
                if(daily&&!dailyDeleteIssued)ScriptApp.deleteTrigger(daily);
                if(recurring)ScriptApp.deleteTrigger(recurring);
                for(const t of sh015Triggers_())ScriptApp.deleteTrigger(t);
                if(!sh015WaitFor_(()=>sh015Triggers_().length===0))r.status='CLEANUP_REQUIRED';
              }catch(x){r.status='CLEANUP_REQUIRED';}
              sh015Save_(p,r);
            }
            return sh015Status_(p,email);
          }finally{lock.releaseLock();}
        }
        """;
}

