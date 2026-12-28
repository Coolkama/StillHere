internal static class DeliveryLedgerAssets
{
    // Only identity and the ability to verify absence of triggers. No sending, Drive or network scope.
    public static string Manifest => MonitoringAssets.Manifest;
    public const string Source = """
        const SH016_RUN='SH016_RUN',SH016_IDS=['NORMAL','BEFORE_CALL','AFTER_CALL','AMBIGUOUS_CALL','PRECHECK'];
        function sh016Owner_(){const a=Session.getActiveUser().getEmail(),e=Session.getEffectiveUser().getEmail();if(!a||a!==e)throw Error('Owner context required');return e;}
        function sh016Hash_(email){return Utilities.base64Encode(Utilities.computeDigest(Utilities.DigestAlgorithm.SHA_256,email,Utilities.Charset.UTF_8));}
        function doGet(){sh016Owner_();return HtmlService.createHtmlOutputFromFile('Setup').setTitle('StillHere delivery ledger test');}
        function sh016P_(){return PropertiesService.getScriptProperties();}
        function sh016Json_(p,k){const raw=p.getProperty(k);return raw===null?null:JSON.parse(raw);}
        function sh016Write_(p,k,v){const raw=JSON.stringify(v);p.setProperty(k,raw);if(p.getProperty(k)!==raw)throw Error('WRITE_NOT_VERIFIED');}
        function sh016Key_(id){if(!SH016_IDS.includes(id))throw Error('FIXTURE_NOT_ALLOWED');return 'SH016_LEDGER_'+id;}
        function sh016SinkKey_(id){sh016Key_(id);return 'SH016_SIMULATED_RECEIPTS_'+id;}
        function sh016Prerequisite_(p,email){const prior=sh016Json_(p,'SH015_RECURRENCE_RUN');return !!prior&&prior.status==='PASS'&&prior.cleanupVerified===true&&prior.dailyRegistrationVerified===true&&prior.dailyRemovalIndependentlyVerified===true&&Array.isArray(prior.ticks)&&prior.ticks.length===3&&prior.ownerHash===sh016Hash_(email)&&ScriptApp.getProjectTriggers().length===0;}
        function sh016Count_(p,id){const raw=p.getProperty(sh016SinkKey_(id));if(raw===null)return 0;if(!/^\d+$/.test(raw)||!Number.isSafeInteger(Number(raw)))throw Error('INVALID_RECEIPT_COUNT');return Number(raw);}
        function sh016Snapshot_(p,id){
          const v=sh016Json_(p,sh016Key_(id)),count=sh016Count_(p,id);
          if(!v){if(count!==0)throw Error('ORPHAN_SIMULATED_RECEIPT');return {id,state:'EMPTY',attempts:0,simulatedReceipts:0};}
          if(v.id!==id||v.revision!==1||v.deliveryId!=='SH016:'+id+':1'||!['PRECHECK_FAILED','SENDING','SENT','UNKNOWN'].includes(v.state)||!Number.isInteger(v.attempts)||v.attempts<0||v.attempts>1)throw Error('INVALID_LEDGER');
          if(v.state==='PRECHECK_FAILED'?(v.attempts!==0||count!==0):v.attempts!==1||count>1||(v.state==='SENT'&&count!==1))throw Error('INCONSISTENT_LEDGER');
          return {id,state:v.state,attempts:v.attempts,simulatedReceipts:count};
        }
        // Deliberately non-idempotent simulated transport. Each invocation increments its own independently persisted count.
        // It does not contain any real address, transport API, attachment or message content.
        function sh016MockSend_(p,id){const k=sh016SinkKey_(id),n=sh016Count_(p,id)+1;p.setProperty(k,String(n));if(p.getProperty(k)!==String(n))throw Error('SIMULATED_RECEIPT_NOT_VERIFIED');}
        // Caller holds the script lock. Stable fixture ID and revision identify the same logical delivery on every retry.
        function sh016Attempt_(p,id,revision,preflight,fault){
          if(!SH016_IDS.includes(id)||revision!==1)return 'INVALID_FIXTURE';
          const key=sh016Key_(id),existing=sh016Snapshot_(p,id);
          if(existing.state==='SENT')return 'ALREADY_SENT';
          if(existing.state==='SENDING'||existing.state==='UNKNOWN')return 'BLOCKED_UNCERTAIN';
          if(existing.state!=='EMPTY'&&existing.state!=='PRECHECK_FAILED')return 'BLOCKED_STATE';
          const record={id,revision,deliveryId:'SH016:'+id+':1',state:'PRECHECK_FAILED',attempts:0};
          if(preflight!==true){sh016Write_(p,key,record);return 'PRECHECK_FAILED';}
          // Persist and read back the marker BEFORE invoking the simulated external side effect.
          record.state='SENDING';record.attempts=1;sh016Write_(p,key,record);
          if(fault==='BEFORE_CALL')throw Error('INJECTED_BEFORE_CALL');
          try{sh016MockSend_(p,id);if(fault==='AMBIGUOUS_CALL')throw Error('INJECTED_TRANSPORT_EXCEPTION');}
          catch(e){record.state='UNKNOWN';sh016Write_(p,key,record);return 'BLOCKED_UNCERTAIN';}
          if(fault==='AFTER_CALL')throw Error('INJECTED_AFTER_CALL');
          record.state='SENT';sh016Write_(p,key,record);return 'SENT';
        }
        function sh016Matches_(p,expected){return SH016_IDS.every((id,i)=>{const a=sh016Snapshot_(p,id),b=expected[i];return a.state===b[0]&&a.attempts===b[1]&&a.simulatedReceipts===b[2];});}
        const SH016_STAGED=[['SENT',1,1],['SENDING',1,0],['SENDING',1,1],['UNKNOWN',1,1],['PRECHECK_FAILED',0,0]];
        const SH016_FINAL=[['SENT',1,1],['SENDING',1,0],['SENDING',1,1],['UNKNOWN',1,1],['SENT',1,1]];
        function sh016Status_(p,email){
          try{
            const run=sh016Json_(p,SH016_RUN),totalTriggers=ScriptApp.getProjectTriggers().length;
            if(run&&run.ownerHash!==sh016Hash_(email))return {stage:'SH-016',status:'BLOCKED_OWNER',realDeliveryEnabled:false};
            const cases=SH016_IDS.map(id=>sh016Snapshot_(p,id));
            let status=run?run.status:cases.every(x=>x.state==='EMPTY')?'READY':'BLOCKED_UNRECORDED_STATE';
            if(!sh016Prerequisite_(p,email))status='BLOCKED_PREREQUISITES';
            if(status==='STAGED'&&!sh016Matches_(p,SH016_STAGED)||status==='PASS'&&!sh016Matches_(p,SH016_FINAL))status='BLOCKED_UNVERIFIED_STATE';
            return {stage:'SH-016',status,realDeliveryEnabled:false,realMonitoringEnabled:false,totalTriggers,cases,simulatedReceiptTotal:cases.reduce((n,c)=>n+c.simulatedReceipts,0),freshExecutionVerified:!!(run&&run.freshExecutionVerified),duplicateRefusals:run?run.duplicateRefusals||0:0,uncertainRefusals:run?run.uncertainRefusals||0:0,precheckRetryVerified:!!(run&&run.precheckRetryVerified)};
          }catch(e){return {stage:'SH-016',status:'BLOCKED_UNVERIFIED_STATE',realDeliveryEnabled:false,realMonitoringEnabled:false};}
        }
        function getDeliveryLedgerStatus(){return sh016Status_(sh016P_(),sh016Owner_());}
        function stageDeliveryLedger(){
          const email=sh016Owner_(),p=sh016P_(),lock=LockService.getScriptLock();if(!lock.tryLock(10000))return {stage:'SH-016',status:'BUSY',realDeliveryEnabled:false};
          try{
            if(sh016Status_(p,email).status!=='READY')return sh016Status_(p,email);
            const run={status:'STAGING',ownerHash:sh016Hash_(email),freshExecutionVerified:false};sh016Write_(p,SH016_RUN,run);
            try{
              if(sh016Attempt_(p,'NORMAL',1,true,null)!=='SENT')throw Error('EXPECTED_SENT');
              for(const id of ['BEFORE_CALL','AFTER_CALL']){
                let interrupted=false;try{sh016Attempt_(p,id,1,true,id);}catch(e){if(String(e.message)==='INJECTED_'+id)interrupted=true;else throw e;}
                if(!interrupted)throw Error('EXPECTED_INJECTED_STOP');
              }
              if(sh016Attempt_(p,'AMBIGUOUS_CALL',1,true,'AMBIGUOUS_CALL')!=='BLOCKED_UNCERTAIN')throw Error('EXPECTED_UNCERTAIN');
              if(sh016Attempt_(p,'PRECHECK',1,false,null)!=='PRECHECK_FAILED')throw Error('EXPECTED_PRECHECK_FAILURE');
              if(!sh016Matches_(p,SH016_STAGED))throw Error('STAGE_MISMATCH');
              run.status='STAGED';sh016Write_(p,SH016_RUN,run);
            }catch(e){run.status='FAILED_OR_UNKNOWN';sh016Write_(p,SH016_RUN,run);}
            return sh016Status_(p,email);
          }finally{lock.releaseLock();}
        }
        function verifyDeliveryLedger(){
          const email=sh016Owner_(),p=sh016P_(),lock=LockService.getScriptLock();if(!lock.tryLock(10000))return {stage:'SH-016',status:'BUSY',realDeliveryEnabled:false};
          try{
            if(sh016Status_(p,email).status!=='STAGED')return sh016Status_(p,email);
            // A different google.script.run invocation reads the durable records. An uncertain write is never silently reset.
            const run=sh016Json_(p,SH016_RUN);run.status='VERIFYING';run.freshExecutionVerified=true;run.duplicateRefusals=0;run.uncertainRefusals=0;sh016Write_(p,SH016_RUN,run);
            try{
              for(let n=0;n<2;n++){
                if(sh016Attempt_(p,'NORMAL',1,true,null)!=='ALREADY_SENT')throw Error('DUPLICATE_NOT_BLOCKED');run.duplicateRefusals++;
                for(const id of ['BEFORE_CALL','AFTER_CALL','AMBIGUOUS_CALL']){if(sh016Attempt_(p,id,1,true,null)!=='BLOCKED_UNCERTAIN')throw Error('UNCERTAIN_NOT_BLOCKED');run.uncertainRefusals++;}
              }
              if(sh016Attempt_(p,'NORMAL',2,true,null)!=='INVALID_FIXTURE'||sh016Attempt_(p,'NOT_ALLOWED',1,true,null)!=='INVALID_FIXTURE')throw Error('FIXTURE_NOT_BLOCKED');
              if(!sh016Matches_(p,SH016_STAGED))throw Error('REPLAY_CHANGED_DURABLE_STATE');
              if(sh016Attempt_(p,'PRECHECK',1,true,null)!=='SENT'||sh016Attempt_(p,'PRECHECK',1,true,null)!=='ALREADY_SENT')throw Error('PRECHECK_RETRY_NOT_FENCED');
              run.duplicateRefusals++;run.precheckRetryVerified=true;
              if(!sh016Matches_(p,SH016_FINAL))throw Error('FINAL_MISMATCH');
              run.status='PASS';sh016Write_(p,SH016_RUN,run);
            }catch(e){run.status='FAILED_OR_UNKNOWN';sh016Write_(p,SH016_RUN,run);}
            return sh016Status_(p,email);
          }finally{lock.releaseLock();}
        }
        """;
    public const string Html = """
        <!doctype html><html><head><base target="_top"><meta name="viewport" content="width=device-width,initial-scale=1"><style>body{font:16px system-ui;background:#101923;color:#e8eff5;margin:0;padding:24px}main{max-width:760px;background:#192633;border:1px solid #385164;border-radius:16px;padding:24px;margin:30px auto}h1{font-size:25px;margin-top:0}p{line-height:1.5}button{font:inherit;padding:12px;border-radius:8px;border:1px solid #6a9bb0;background:#225468;color:white;margin:4px 4px 4px 0}button:disabled{opacity:.45}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:#0d1520;padding:16px;border-radius:8px}</style></head>
        <body><main><h1>StillHere — durable delivery ledger test</h1><p>Five fictional cases simulate a successful delivery, a stop before calling the transport, a stop after the transport accepts, an uncertain transport response and a failed preflight. The simulated transport writes only test counters. No emails, recipients, files or real monitoring are used.</p><p>Stage the fixtures, then close/reopen the page if you wish. The second button checks persistence in a new server execution and attempts controlled replays. Uncertain deliveries must never be retried automatically.</p><button id="stage" disabled>Stage simulated deliveries</button><button id="verify" disabled>Verify durable replay protection</button><button id="status">Check status</button><pre id="result" role="status">Checking.</pre></main>
        <script>const el=id=>document.getElementById(id);function busy(){for(const id of ['stage','verify','status'])el(id).disabled=true;el('result').textContent='Checking.';}function show(r){el('result').textContent=JSON.stringify(r,null,2);el('stage').disabled=r.status!=='READY';el('verify').disabled=r.status!=='STAGED';el('status').disabled=false;}function fail(){el('result').textContent='Uncertain result. Check status; do not reset or retry writes.';el('status').disabled=false;}function check(){busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).getDeliveryLedgerStatus();}el('status').onclick=check;el('stage').onclick=()=>{busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).stageDeliveryLedger();};el('verify').onclick=()=>{busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).verifyDeliveryLedger();};check();</script></body></html>
        """;
}

