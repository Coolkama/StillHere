internal static class IntegratedAssets
{
    public static string PublicManifest => RecipientAssets.Manifest;
    public static string PublicSource => RecipientAssets.Source.Replace("version:'0.0.6'", "version:'0.0.7-integration'").Replace("function doPost(e)", "function previousPost_(e)") + "\n" + Common + "\n" + Public;
    public static string PrivateManifest => MailAttachmentAssets.Manifest;
    public static string PrivateSource => Common + "\n" + Private;
    public const string Common = """
        const IX_STATE='SHI_STATE',IX_ENVELOPE='SHI_ENVELOPE',IX_KEY='SHI_DATA_KEY',IX_HB='SHI_HEARTBEAT_KEY',IX_NONCE='SHI_NONCE_',IX_HANDLER='integratedTick_',IX_AAD='StillHere|SH018|fixture|revision1';
        function ixProps_(){return PropertiesService.getScriptProperties();}
        function ixHash_(s){return Utilities.base64Encode(Utilities.computeDigest(Utilities.DigestAlgorithm.SHA_256,s,Utilities.Charset.UTF_8));}
        function ixRead_(p,k=IX_STATE){const raw=p.getProperty(k);return raw===null?null:JSON.parse(raw);}
        function ixWrite_(p,k,v){p.setProperty(k,v);if(p.getProperty(k)!==v)throw Error('WRITE_NOT_VERIFIED');}
        function ixSave_(p,s){ixWrite_(p,IX_STATE,JSON.stringify(s));}
        function ixPrior_(p,email){const r=ixRead_(p,'SH017_RUN'),l=ixRead_(p,'SH016_RUN');return !!r&&r.status==='PASS'&&r.freshExecutionVerified===true&&r.recovery&&r.recovery.outcome==='AVAILABLE'&&r.ownerHash===ixHash_(email)&&!!l&&l.status==='PASS'&&l.ownerHash===ixHash_(email);}
        function ixB64_(s,n){try{return typeof s==='string'&&s.length===4*Math.ceil(n/3)&&Utilities.base64Decode(s).length===n&&Utilities.base64Encode(Utilities.base64Decode(s))===s;}catch(e){return false;}}
        function ixKeys_(q,k){return !!q&&typeof q==='object'&&!Array.isArray(q)&&Object.keys(q).sort().join(',')===k;}
        function ixEnvelope_(q){return ixKeys_(q,'aad,ciphertext,nonce,tag')&&q.aad===IX_AAD&&ixB64_(q.ciphertext,256)&&ixB64_(q.nonce,12)&&ixB64_(q.tag,16);}
        function ixState_(p,email){
          const s=ixRead_(p),ok=ixPrior_(p,email);
          if(!ok)return {stage:'SH-018/019/021/022/020',status:'BLOCKED_PREREQUISITES',realDeliveryEnabled:false};
          if(s&&s.ownerHash!==ixHash_(email))return {stage:'SH-018/019/021/022/020',status:'BLOCKED_OWNER',realDeliveryEnabled:false};
          if(!s)return {stage:'SH-018/019/021/022/020',status:p.getProperty(IX_ENVELOPE)||p.getProperty(IX_KEY)||p.getProperty(IX_HB)?'BLOCKED_UNRECORDED_STATE':'READY',realDeliveryEnabled:false};
          const r={stage:'SH-018/019/021/022/020',status:s.status,realDeliveryEnabled:false,realMonitoringEnabled:false,firstCancellationVerified:!!s.firstCancellationVerified,heartbeatCount:s.heartbeatCount||0,rotationCount:s.rotationCount||0,deviceChecksVerified:!!s.deviceChecksVerified,syntheticWarningCount:s.warningCount||0,syntheticReleaseCount:s.releaseCount||0,graceBlocked:!!s.graceBlocked,tickCount:s.tickCount||0,cleanupVerified:!!s.cleanupVerified,ciphertextStored:!!p.getProperty(IX_ENVELOPE),dataKeyStored:!!p.getProperty(IX_KEY),heartbeatKeyStored:!!p.getProperty(IX_HB),keyReleaseEligible:s.status==='ELIGIBLE'&&s.cleanupVerified===true,cryptoRoundtripVerified:!!s.cryptoRoundtripVerified,fixtureRemoved:!!s.fixtureRemoved};
          if(s.status==='PASS'&&(!s.cleanupVerified||!s.cryptoRoundtripVerified||!s.fixtureRemoved||r.ciphertextStored||r.dataKeyStored||r.heartbeatKeyStored))r.status='BLOCKED_UNVERIFIED_STATE';
          r.investigations={'SH-018':r.status==='PASS'?'BOUNDED_CRYPTO_PASS':s.deviceChecksVerified?'CIPHERTEXT_VERIFIED_GATE_PENDING':'PENDING','SH-021':s.firstCancellationVerified&&s.heartbeatCount>=2?'BOUNDED_CHECKIN_PASS':'PENDING','SH-022':s.deviceChecksVerified&&s.rotationCount===1?'BOUNDED_AUTH_PASS':'PENDING','SH-020':(r.status==='PASS'||ixEligible_(s))?'SYNTHETIC_LIFECYCLE_PASS':'PENDING'};return r;
        }
        function ixEligible_(s){return s&&s.status==='ELIGIBLE'&&s.cleanupVerified===true&&s.warningCount===1&&s.releaseCount===1&&s.graceBlocked===true&&s.tickCount>=3&&s.warningAt&&s.releaseAt&&Date.parse(s.releaseAt)-Date.parse(s.warningAt)>=120000;}
        """;
    public const string Public = """
        const IX_ADMIN_OPS=['suite.status','suite.setup','suite.cipher','suite.rotate','suite.confirm','suite.key','suite.complete'];
        function doPost(e){
          if(!e||!e.postData||typeof e.postData.contents!=='string'||e.postData.contents.length>4096)return reject_();
          let q;try{q=JSON.parse(e.postData.contents);}catch(x){return reject_();}
          if(q&&typeof q.operation==='string'&&q.operation.startsWith('suite.'))return ixPost_(q);
          return previousPost_(e);
        }
        function ixPost_(q){
          try{
            if(!ixKeys_(q,'nonce,operation,payload,signature,timestamp')||(!IX_ADMIN_OPS.includes(q.operation)&&q.operation!=='suite.checkin')||!Number.isSafeInteger(q.timestamp)||typeof q.nonce!=='string'||!/^[a-f0-9]{32}$/.test(q.nonce)||typeof q.payload!=='string'||q.payload.length>2048||!ixB64_(q.signature,32)||Math.abs(Date.now()-q.timestamp)>300000)return reject_();
            const p=ixProps_(),isHeartbeat=q.operation==='suite.checkin',keyName=isHeartbeat?IX_HB:'SH009_PAIR_SECRET';
            const valid=()=>{const key=p.getProperty(keyName);if(!key)return false;const canonical=q.operation+'\n'+String(q.timestamp)+'\n'+q.nonce+'\n'+q.payload;return secureEquals_(Utilities.base64Encode(Utilities.computeHmacSha256Signature(canonical,key,Utilities.Charset.UTF_8)),q.signature);};
            if(!valid())return reject_();const lock=LockService.getScriptLock();if(!lock.tryLock(10000))return reject_();
            try{
              if(!valid()||Math.abs(Date.now()-q.timestamp)>300000||p.getProperty(IX_NONCE+q.nonce))return reject_();
              const now=Date.now(),props=p.getProperties(),nonces=Object.keys(props).filter(k=>k.startsWith(IX_NONCE));let retained=0;
              for(const k of nonces){if(Number(props[k])<now)p.deleteProperty(k);else retained++;}if(retained>=96)return reject_();
              ixWrite_(p,IX_NONCE+q.nonce,String(q.timestamp+300000));
              let payload;try{payload=JSON.parse(q.payload);}catch(x){return json_({success:true,authenticated:true,status:'INVALID_PAYLOAD'});}
              const email=Session.getEffectiveUser().getEmail();if(!email||!ixPrior_(p,email))return json_({success:true,authenticated:true,status:'BLOCKED_PREREQUISITES'});
              return json_(Object.assign({success:true,authenticated:true},ixDispatch_(p,q.operation,payload,email)));
            }finally{lock.releaseLock();}
          }catch(e){return reject_();}
        }
        function ixDispatch_(p,op,q,email){
          const current=ixState_(p,email),s=ixRead_(p),empty=ixKeys_(q,'');
          if(op==='suite.status')return empty?current:{status:'INVALID_PAYLOAD'};
          if(op==='suite.setup'){
            if(!ixKeys_(q,'dataKey,envelope,heartbeatKey')||!ixB64_(q.dataKey,32)||!ixB64_(q.heartbeatKey,32)||q.dataKey===q.heartbeatKey||q.heartbeatKey===p.getProperty('SH009_PAIR_SECRET')||q.dataKey===p.getProperty('SH009_PAIR_SECRET')||!ixEnvelope_(q.envelope))return {status:'INVALID_PAYLOAD'};
            if(current.status!=='READY')return {status:'ALREADY_STARTED'};
            const r={status:'INITIALISING',ownerHash:ixHash_(email),heartbeatCount:0,rotationCount:0,warningCount:0,releaseCount:0,tickCount:0};ixSave_(p,r);
            ixWrite_(p,IX_ENVELOPE,JSON.stringify(q.envelope));ixWrite_(p,IX_KEY,q.dataKey);ixWrite_(p,IX_HB,q.heartbeatKey);r.status='PENDING_CANCEL';ixSave_(p,r);return ixState_(p,email);
          }
          if(!s||s.ownerHash!==ixHash_(email))return {status:'BLOCKED_STATE'};
          if(op==='suite.cipher'){if(!empty)return {status:'INVALID_PAYLOAD'};const env=ixRead_(p,IX_ENVELOPE);return ixEnvelope_(env)?{status:'CIPHERTEXT',envelope:env}:{status:'UNAVAILABLE'};}
          if(op==='suite.key'){if(!empty)return {status:'INVALID_PAYLOAD'};if(!ixEligible_(s))return {status:'BLOCKED_GATE'};const k=p.getProperty(IX_KEY);return ixB64_(k,32)?{status:'KEY_AVAILABLE',dataKey:k}:{status:'UNAVAILABLE'};}
          if(op==='suite.checkin'){
            if(!empty)return {status:'INVALID_PAYLOAD'};
            if(!['PENDING_CANCEL','CANCELLED','DEVICE_VERIFIED','ARMED','WARNING_RECORDED','GRACE','ELIGIBLE'].includes(s.status))return {status:'BLOCKED_STATE'};
            s.heartbeatCount++;s.lastCheckin=new Date().toISOString();
            if(s.status==='PENDING_CANCEL'){s.firstCancellationVerified=true;s.status='CANCELLED';}
            else if(['ARMED','WARNING_RECORDED','GRACE','ELIGIBLE'].includes(s.status)){s.status='TIMER_CANCELLED';s.cleanupVerified=false;}
            ixSave_(p,s);return ixState_(p,email);
          }
          if(op==='suite.rotate'){
            if(!ixKeys_(q,'heartbeatKey')||!ixB64_(q.heartbeatKey,32)||q.heartbeatKey===p.getProperty(IX_HB)||q.heartbeatKey===p.getProperty(IX_KEY)||q.heartbeatKey===p.getProperty('SH009_PAIR_SECRET'))return {status:'INVALID_PAYLOAD'};
            if(s.status!=='CANCELLED'||s.rotationCount!==0)return {status:'BLOCKED_STATE'};
            s.status='ROTATING';ixSave_(p,s);ixWrite_(p,IX_HB,q.heartbeatKey);s.rotationCount=1;s.status='CANCELLED';ixSave_(p,s);return ixState_(p,email);
          }
          if(op==='suite.confirm'){
            if(!empty)return {status:'INVALID_PAYLOAD'};if(s.status!=='CANCELLED'||!s.firstCancellationVerified||s.heartbeatCount<2||s.rotationCount!==1)return {status:'BLOCKED_STATE'};
            s.deviceChecksVerified=true;s.status='DEVICE_VERIFIED';ixSave_(p,s);return ixState_(p,email);
          }
          if(op==='suite.complete'){
            if(!empty)return {status:'INVALID_PAYLOAD'};if(!ixEligible_(s))return {status:'BLOCKED_GATE'};
            s.status='REMOVING_FIXTURE';s.cryptoRoundtripVerified=true;ixSave_(p,s);for(const key of [IX_ENVELOPE,IX_KEY,IX_HB])p.deleteProperty(key);
            if([IX_ENVELOPE,IX_KEY,IX_HB].some(k=>p.getProperty(k)))return {status:'CLEANUP_REQUIRED'};s.fixtureRemoved=true;s.status='PASS';ixSave_(p,s);return ixState_(p,email);
          }
          return {status:'INVALID_OPERATION'};
        }
        """;
    public const string Private = """
        function ixOwner_(){const a=Session.getActiveUser().getEmail(),e=Session.getEffectiveUser().getEmail();if(!a||a!==e)throw Error('Owner context required');return e;}
        function doGet(){ixOwner_();return HtmlService.createHtmlOutputFromFile('Setup').setTitle('StillHere integrated backend tests');}
        function ixTriggers_(){return ScriptApp.getProjectTriggers().filter(t=>t.getHandlerFunction()===IX_HANDLER);}
        function ixQuota_(){
          let mailQuotaReadable=false,mailQuotaAvailable=false,driveQuotaReadable=false,driveCapacityKnown=false;
          try{const q=MailApp.getRemainingDailyQuota();mailQuotaReadable=Number.isFinite(q);mailQuotaAvailable=mailQuotaReadable&&q>0;}catch(e){}
          try{const q=Drive.About.get({fields:'storageQuota'}).storageQuota;driveQuotaReadable=!!q;driveCapacityKnown=!!q&&Number.isFinite(Number(q.limit))&&Number(q.limit)>Number(q.usage);}catch(e){}
          const props=ixProps_().getProperties(),bytes=Utilities.newBlob(JSON.stringify(props)).getBytes().length;
          return {mailQuotaReadable,mailQuotaAvailable,driveQuotaReadable,driveCapacityKnown,propertyBytesApprox:bytes,propertyBudgetOk:bytes<400000};
        }
        function getIntegratedStatus(){const email=ixOwner_(),p=ixProps_(),r=ixState_(p,email),quota=ixQuota_();return Object.assign(r,{investigations:Object.assign(r.investigations||{}, {'SH-019':quota.mailQuotaReadable&&quota.driveQuotaReadable&&quota.propertyBudgetOk?'QUOTA_READS_PASS_LONGEVITY_PENDING':'QUOTA_READS_PARTIAL'}),testTriggers:ixTriggers_().length,totalTriggers:ScriptApp.getProjectTriggers().length,quota,actualExternalLifetimeVerified:false});}
        function ixClean_(p,s,target){
          s.status='CLEANUP_REQUIRED';s.cleanupVerified=false;s.pendingTerminal=target;ixSave_(p,s);
          try{for(const t of ixTriggers_())try{ScriptApp.deleteTrigger(t);}catch(e){}let zero=false;for(let i=0;i<5;i++){if(ScriptApp.getProjectTriggers().length===0){Utilities.sleep(1000);if(ScriptApp.getProjectTriggers().length===0){zero=true;break;}}Utilities.sleep(1000);}s.cleanupVerified=zero;s.status=zero?target:'CLEANUP_REQUIRED';ixSave_(p,s);}catch(e){s.status='CLEANUP_REQUIRED';ixSave_(p,s);}
        }
        function startIntegratedTimer(){const email=ixOwner_(),p=ixProps_(),lock=LockService.getScriptLock();lock.waitLock(10000);try{
          const s=ixRead_(p),q=ixQuota_();if(ixState_(p,email).status!=='DEVICE_VERIFIED'||!s||!q.propertyBudgetOk||!q.mailQuotaReadable||ScriptApp.getProjectTriggers().length!==0)return getIntegratedStatus();
          s.status='ARMING';s.deadline=new Date(Date.now()+15*60000).toISOString();s.tickCount=0;s.warningCount=0;s.releaseCount=0;ixSave_(p,s);
          try{const t=ScriptApp.newTrigger(IX_HANDLER).timeBased().everyMinutes(1).create();s.triggerId=String(t.getUniqueId());let visible=false;for(let i=0;i<5;i++){if(ixTriggers_().some(x=>String(x.getUniqueId())===s.triggerId)){visible=true;break;}Utilities.sleep(1000);}if(!visible)throw Error('TRIGGER_NOT_VISIBLE');s.status='ARMED';ixSave_(p,s);}catch(e){ixClean_(p,s,'FAILED_OR_UNKNOWN');}return getIntegratedStatus();
        }finally{lock.releaseLock();}}
        function integratedTick_(e){const lock=LockService.getScriptLock();lock.waitLock(10000);try{
          const p=ixProps_(),s=ixRead_(p),id=e&&String(e.triggerUid||'');if(!s||!id||!ixTriggers_().some(t=>String(t.getUniqueId())===id))return;
          if(s.status==='CLEANUP_REQUIRED'){ixClean_(p,s,s.pendingTerminal||'FAILED_OR_UNKNOWN');return;}
          if(s.status==='TIMER_CANCELLED'){ixClean_(p,s,'CANCELLED');return;}
          if(!['ARMED','WARNING_RECORDED','GRACE'].includes(s.status)||s.triggerId!==id){ixClean_(p,s,'FAILED_OR_UNKNOWN');return;}
          const email=Session.getEffectiveUser().getEmail(),now=new Date();if(!email||s.ownerHash!==ixHash_(email)||!ixPrior_(p,email)||Date.now()>Date.parse(s.deadline)){ixClean_(p,s,'FAILED_OR_UNKNOWN');return;}
          if(s.lastTick&&Math.floor(Date.parse(s.lastTick)/60000)>=Math.floor(now.getTime()/60000))return;
          s.lastTick=now.toISOString();s.tickCount++;
          // Inert synthetic warning and release markers ONLY. Separate actual elapsed two-minute test grace.
          if(s.warningCount===0){s.warningCount=1;s.warningAt=now.toISOString();s.status='WARNING_RECORDED';ixSave_(p,s);return;}
          if(s.tickCount<3||now.getTime()-Date.parse(s.warningAt)<120000){s.graceBlocked=true;s.status='GRACE';ixSave_(p,s);return;}
          if(s.warningCount!==1||!s.graceBlocked||s.releaseCount!==0){ixClean_(p,s,'FAILED_OR_UNKNOWN');return;}
          s.releaseCount=1;s.releaseAt=now.toISOString();ixSave_(p,s);ixClean_(p,s,'ELIGIBLE');
        }finally{lock.releaseLock();}}
        function cancelIntegratedTimer(){const email=ixOwner_(),p=ixProps_(),lock=LockService.getScriptLock();lock.waitLock(10000);try{const s=ixRead_(p);if(s&&s.ownerHash===ixHash_(email)&&ixTriggers_().length)ixClean_(p,s,'CANCELLED');return getIntegratedStatus();}finally{lock.releaseLock();}}
        """;
    public const string Html = """
        <!doctype html><html><head><base target="_top"><meta name="viewport" content="width=device-width,initial-scale=1"><style>body{font:16px system-ui;background:#101923;color:#e8eff5;margin:0;padding:24px}main{max-width:760px;background:#192633;border:1px solid #385164;border-radius:16px;padding:24px;margin:30px auto}h1{font-size:25px;margin-top:0}p{line-height:1.5}button{font:inherit;padding:12px;border-radius:8px;border:1px solid #6a9bb0;background:#225468;color:white;margin:4px}button:disabled{opacity:.45}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:#0d1520;padding:16px;border-radius:8px}</style></head><body><main><h1>StillHere — integrated backend test</h1><p>SH-018, 019, 021, 022 and 020. Run the signed integrated-test console command first. Once DEVICE_VERIFIED, start the inert unattended lifecycle. It records simulated warning/grace/release markers only. It does not send email or use personal content.</p><p>After ELIGIBLE with zero triggers, run integrated-finish to verify the gated key and remove the dummy fixture. Keep HEAD unchanged until cleanup.</p><button id="start" disabled>Start unattended simulation</button><button id="cancel" disabled>Cancel test timer</button><button id="status">Check status</button><pre id="result" role="status">Checking.</pre></main><script>const el=id=>document.getElementById(id);function busy(){for(const id of ['start','cancel','status'])el(id).disabled=true;el('result').textContent='Checking.';}function show(r){el('result').textContent=JSON.stringify(r,null,2);el('start').disabled=r.status!=='DEVICE_VERIFIED'||r.totalTriggers!==0;el('cancel').disabled=!r.testTriggers;el('status').disabled=false;}function fail(){el('result').textContent='Uncertain result. Check status and do not retry writes.';el('status').disabled=false;}function check(){busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).getIntegratedStatus();}el('status').onclick=check;el('start').onclick=()=>{busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).startIntegratedTimer();};el('cancel').onclick=()=>{busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).cancelIntegratedTimer();};check();</script></body></html>
        """;
}

