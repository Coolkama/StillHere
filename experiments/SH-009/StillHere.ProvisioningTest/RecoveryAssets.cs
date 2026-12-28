internal static class RecoveryAssets
{
    public static string Manifest => MonitoringAssets.Manifest;
    public const string Source = """
        const SH017_RUN='SH017_RUN',SH017_IDS=['TRANSIENT','TIMEOUT','OUTAGE','UNAUTHORISED','FORBIDDEN','PERMANENT','DAILY_QUOTA'];
        const SH017_SEQUENCES={TRANSIENT:['503','429','200'],TIMEOUT:['TIMEOUT','200'],OUTAGE:['503','503','503','200'],UNAUTHORISED:['401','200'],FORBIDDEN:['403','200'],PERMANENT:['404','200'],DAILY_QUOTA:['DAILY_QUOTA','200']};
        const SH017_EXPECTED_COUNTS=[3,2,3,1,1,1,1];
        const SH017_EXPECTED_OUTCOMES=['RECOVERED','RECOVERED','RETRY_BUDGET_EXHAUSTED','AUTHORIZATION_REQUIRED','PERMISSION_REQUIRED','PERMANENT_FAILURE','QUOTA_DEFERRED'];
        function sh017Owner_(){const a=Session.getActiveUser().getEmail(),e=Session.getEffectiveUser().getEmail();if(!a||a!==e)throw Error('Owner context required');return e;}
        function sh017Hash_(v){return Utilities.base64Encode(Utilities.computeDigest(Utilities.DigestAlgorithm.SHA_256,v,Utilities.Charset.UTF_8));}
        function doGet(){sh017Owner_();return HtmlService.createHtmlOutputFromFile('Setup').setTitle('StillHere - failure recovery test');}
        function sh017Props_(){return PropertiesService.getScriptProperties();}
        function sh017Json_(p,k){const raw=p.getProperty(k);return raw===null?null:JSON.parse(raw);}
        function sh017Write_(p,k,v){const raw=JSON.stringify(v);p.setProperty(k,raw);if(p.getProperty(k)!==raw)throw Error('WRITE_NOT_VERIFIED');}
        // Revalidate the actual persisted SH-016 result without changing it. Fingerprint all its fixture records and receipt counters.
        function sh017Prior_(p,email){
          const raw=p.getProperty('SH016_RUN'),r=raw===null?null:JSON.parse(raw);
          if(!r||r.status!=='PASS'||r.ownerHash!==sh017Hash_(email)||r.freshExecutionVerified!==true||r.precheckRetryVerified!==true||r.duplicateRefusals!==3||r.uncertainRefusals!==6)return null;
          const keys=['NORMAL','BEFORE_CALL','AFTER_CALL','AMBIGUOUS_CALL','PRECHECK'],states=['SENT','SENDING','SENDING','UNKNOWN','SENT'],counts=['1','0','1','1','1'];
          const records=[raw];let uncertain=0;
          for(let i=0;i<keys.length;i++){
            const id=keys[i],ledger=p.getProperty('SH016_LEDGER_'+id),receipt=p.getProperty('SH016_SIMULATED_RECEIPTS_'+id),row=ledger===null?null:JSON.parse(ledger);
            if(!row||row.id!==id||row.revision!==1||row.deliveryId!=='SH016:'+id+':1'||row.state!==states[i]||row.attempts!==1||(receipt===null?'0':receipt)!==counts[i])return null;
            if(row.state==='SENDING'||row.state==='UNKNOWN')uncertain++;
            records.push(ledger,receipt);
          }
          return {fingerprint:sh017Hash_(JSON.stringify(records)),uncertain};
        }
        function sh017ReadCount_(p,id){if(!SH017_IDS.includes(id))throw Error('INVALID_FIXTURE');const raw=p.getProperty('SH017_READS_'+id);if(raw===null)return 0;if(!/^\d+$/.test(raw)||!Number.isSafeInteger(Number(raw))||Number(raw)>SH017_SEQUENCES[id].length)throw Error('INVALID_READ_COUNT');return Number(raw);}
        // Non-network scripted read, with an independent durable per-fixture attempt counter. No external service is invoked.
        function sh017MockRead_(p,id){const n=sh017ReadCount_(p,id),sequence=SH017_SEQUENCES[id];if(n>=sequence.length)throw Error('SIMULATED_READ_LIMIT');const k='SH017_READS_'+id;p.setProperty(k,String(n+1));if(p.getProperty(k)!==String(n+1))throw Error('READ_COUNT_NOT_VERIFIED');const code=sequence[n];if(code==='TIMEOUT')throw Error('INJECTED_READ_TIMEOUT');return code;}
        function sh017SafeRead_(p,id){
          const codes=[],delays=[];
          for(let i=0;i<3;i++){
            let code;try{code=sh017MockRead_(p,id);}catch(e){if(String(e.message)==='INJECTED_READ_TIMEOUT')code='TIMEOUT';else throw e;}
            codes.push(code);
            if(code==='200')return {id,outcome:i?'RECOVERED':'AVAILABLE',codes,delays};
            if(code==='401')return {id,outcome:'AUTHORIZATION_REQUIRED',codes,delays};
            if(code==='403')return {id,outcome:'PERMISSION_REQUIRED',codes,delays};
            if(code==='DAILY_QUOTA')return {id,outcome:'QUOTA_DEFERRED',codes,delays};
            if(!['429','500','502','503','504','TIMEOUT'].includes(code))return {id,outcome:'PERMANENT_FAILURE',codes,delays};
            if(i===2)return {id,outcome:'RETRY_BUDGET_EXHAUSTED',codes,delays};
            // Short TEST-only delays. Real provider Retry-After/jitter/deadline policy is deliberately not claimed here.
            const delay=100*(2**i);delays.push(delay);Utilities.sleep(delay);
          }
          throw Error('UNEXPECTED_RETRY_STATE');
        }
        function sh017VerifyStaged_(p,r,complete){
          if(!r||!Array.isArray(r.results)||r.results.length!==SH017_IDS.length)return false;
          for(let i=0;i<SH017_IDS.length;i++){const id=SH017_IDS[i],row=r.results[i],n=SH017_EXPECTED_COUNTS[i];if(row.id!==id||row.outcome!==SH017_EXPECTED_OUTCOMES[i]||JSON.stringify(row.codes)!==JSON.stringify(SH017_SEQUENCES[id].slice(0,n))||JSON.stringify(row.delays)!==JSON.stringify(Array.from({length:n-1},(_,j)=>100*(2**j)))||sh017ReadCount_(p,id)!==n+(complete&&id==='OUTAGE'?1:0))return false;}
          return !complete||r.recovery&&r.recovery.id==='OUTAGE'&&r.recovery.outcome==='AVAILABLE'&&JSON.stringify(r.recovery.codes)==='["200"]'&&r.recovery.delays.length===0&&r.freshExecutionVerified===true;
        }
        function sh017Status_(p,email){
          try{
            const run=sh017Json_(p,SH017_RUN),prior=sh017Prior_(p,email),totalTriggers=ScriptApp.getProjectTriggers().length;
            if(run&&run.ownerHash!==sh017Hash_(email))return {stage:'SH-017',status:'BLOCKED_OWNER',realDeliveryEnabled:false};
            if(!prior||totalTriggers!==0)return {stage:'SH-017',status:'BLOCKED_PREREQUISITES',realDeliveryEnabled:false,totalTriggers};
            const readCounts=SH017_IDS.map(id=>({id,attempts:sh017ReadCount_(p,id)}));
            let status=run?run.status:readCounts.every(x=>x.attempts===0)?'READY':'BLOCKED_UNRECORDED_STATE';
            const ledgerIntact=!run||run.priorFingerprint===prior.fingerprint;
            if(!ledgerIntact||status==='STAGED'&&!sh017VerifyStaged_(p,run,false)||status==='PASS'&&!sh017VerifyStaged_(p,run,true))status='BLOCKED_UNVERIFIED_STATE';
            return {stage:'SH-017',status,simulatedHealth:status==='PASS'?'READ_RECOVERED_ACTION_REQUIRED':status==='STAGED'?'DEGRADED':status==='READY'?'NOT_EXERCISED':'UNVERIFIED',actualControlPlaneReachable:true,actualExternalServiceHealthVerified:false,realDeliveryEnabled:false,realMonitoringEnabled:false,totalTriggers,priorLedgerIntact:ledgerIntact,uncertainDeliveriesStillBlocked:prior.uncertain,automaticDeliveryRetries:0,readCounts,retryResults:run?run.results||[]:[],recovery:run?run.recovery||null:null,freshExecutionVerified:!!(run&&run.freshExecutionVerified)};
          }catch(e){return {stage:'SH-017',status:'BLOCKED_UNVERIFIED_STATE',realDeliveryEnabled:false,realMonitoringEnabled:false};}
        }
        function getRecoveryStatus(){return sh017Status_(sh017Props_(),sh017Owner_());}
        function stageRecoveryFailures(){
          const email=sh017Owner_(),p=sh017Props_(),lock=LockService.getScriptLock();if(!lock.tryLock(10000))return {stage:'SH-017',status:'BUSY',realDeliveryEnabled:false};
          try{
            if(sh017Status_(p,email).status!=='READY')return sh017Status_(p,email);
            const run={status:'STAGING',ownerHash:sh017Hash_(email),priorFingerprint:sh017Prior_(p,email).fingerprint,results:[],freshExecutionVerified:false};sh017Write_(p,SH017_RUN,run);
            try{for(const id of SH017_IDS){run.results.push(sh017SafeRead_(p,id));sh017Write_(p,SH017_RUN,run);}if(!sh017VerifyStaged_(p,run,false))throw Error('UNEXPECTED_RETRY_RESULT');run.status='STAGED';sh017Write_(p,SH017_RUN,run);}
            catch(e){run.status='FAILED_OR_UNKNOWN';sh017Write_(p,SH017_RUN,run);}
            return sh017Status_(p,email);
          }finally{lock.releaseLock();}
        }
        function verifyRecovery(){
          const email=sh017Owner_(),p=sh017Props_(),lock=LockService.getScriptLock();if(!lock.tryLock(10000))return {stage:'SH-017',status:'BUSY',realDeliveryEnabled:false};
          try{
            if(sh017Status_(p,email).status!=='STAGED')return sh017Status_(p,email);
            const run=sh017Json_(p,SH017_RUN);run.status='VERIFYING';run.freshExecutionVerified=true;sh017Write_(p,SH017_RUN,run);
            try{
              // A fresh explicit, safe read after the earlier retry budget expired. Never touch the prior delivery ledger or retry its unknown sends.
              run.recovery=sh017SafeRead_(p,'OUTAGE');if(!sh017VerifyStaged_(p,run,true)||sh017Prior_(p,email).fingerprint!==run.priorFingerprint)throw Error('RECOVERY_MISMATCH');
              run.status='PASS';sh017Write_(p,SH017_RUN,run);
            }catch(e){run.status='FAILED_OR_UNKNOWN';sh017Write_(p,SH017_RUN,run);}
            return sh017Status_(p,email);
          }finally{lock.releaseLock();}
        }
        """;
    public const string Html = """
        <!doctype html><html><head><base target="_top"><meta name="viewport" content="width=device-width,initial-scale=1"><style>body{font:16px system-ui;background:#101923;color:#e8eff5;margin:0;padding:24px}main{max-width:760px;background:#192633;border:1px solid #385164;border-radius:16px;padding:24px;margin:30px auto}h1{font-size:25px;margin-top:0}p{line-height:1.5}button{font:inherit;padding:12px;border-radius:8px;border:1px solid #6a9bb0;background:#225468;color:white;margin:4px 4px 4px 0}button:disabled{opacity:.45}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:#0d1520;padding:16px;border-radius:8px}</style></head>
        <body><main><h1>StillHere — failure recovery and health test</h1><p>Exercise synthetic service failures, retry limits and a later recovery of a safe read. Authorisation, permission, permanent failure and daily quota cases stop immediately. Previous uncertain simulated deliveries remain blocked.</p><p>No actual network failures, emails, files or monitoring are triggered.</p><button id="stage" disabled>Run simulated failures</button><button id="verify" disabled>Verify recovery in new execution</button><button id="status">Check status</button><pre id="result" role="status">Checking.</pre></main>
        <script>const el=id=>document.getElementById(id);function busy(){for(const id of ['stage','verify','status'])el(id).disabled=true;el('result').textContent='Checking.';}function show(r){el('result').textContent=JSON.stringify(r,null,2);el('stage').disabled=r.status!=='READY';el('verify').disabled=r.status!=='STAGED';el('status').disabled=false;}function fail(){el('result').textContent='Uncertain result. Check status; do not reset or retry writes.';el('status').disabled=false;}function check(){busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).getRecoveryStatus();}el('status').onclick=check;el('stage').onclick=()=>{busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).stageRecoveryFailures();};el('verify').onclick=()=>{busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).verifyRecovery();};check();</script></body></html>
        """;
}

