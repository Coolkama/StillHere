internal static class MonitoringAssets
{
    // The private monitoring probe has no Drive, email or HTTP scope at all.
    public const string Manifest = """
        {
          "timeZone": "Europe/London", "exceptionLogging": "STACKDRIVER", "runtimeVersion": "V8",
          "oauthScopes": ["https://www.googleapis.com/auth/userinfo.email", "https://www.googleapis.com/auth/script.scriptapp"],
          "webapp": {"access":"MYSELF", "executeAs":"USER_ACCESSING"}
        }
        """;
    public const string Source = """
        const SH015_ZONE='Europe/London', SH015_KEY='SH015_RUN', SH015_LIMIT=3;
        const SH015_MINUTE='sh015RecurringProbe_', SH015_DAILY='sh015DailyRegistrationProbe_';
        function sh015Owner_(){const a=Session.getActiveUser().getEmail(),e=Session.getEffectiveUser().getEmail();if(!a||a!==e)throw Error('Owner context required');return e;}
        function sh015Hash_(email){return Utilities.base64Encode(Utilities.computeDigest(Utilities.DigestAlgorithm.SHA_256,email,Utilities.Charset.UTF_8));}
        function doGet(){sh015Owner_();return HtmlService.createHtmlOutputFromFile('Setup').setTitle('StillHere calendar and timer test');}
        function sh015Day_(iso,zone){
          if(typeof iso!=='string'||!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d{3})?Z$/.test(iso))throw Error('Invalid UTC instant');
          const d=new Date(iso);if(!Number.isFinite(d.getTime())||d.toISOString()!==(iso.length===20?iso.replace('Z','.000Z'):iso))throw Error('Invalid UTC instant');
          const key=Utilities.formatDate(d,zone,'yyyy-MM-dd');return Date.parse(key+'T00:00:00Z')/86400000;
        }
        function sh015Days_(from,to,zone){return sh015Day_(to,zone)-sh015Day_(from,zone);}
        // INERT fixture classifier: never calls an external service, never sends or schedules delivery.
        // Provisional policy counts local date changes, not 24-hour elapsed duration.
        function sh015Classify_(now,heartbeat,warning,issued,paused,warningDays,graceDays,zone){
          try{
            if(!Number.isInteger(warningDays)||warningDays<1||!Number.isInteger(graceDays)||graceDays<1)return 'INVALID';
            const inactive=sh015Days_(heartbeat,now,zone);if(!Number.isFinite(inactive)||Date.parse(heartbeat)>Date.parse(now))return 'INVALID';
            if(paused)return 'PAUSED';
            if(inactive<warningDays)return 'ACTIVE';
            if(!warning||issued!==true)return 'WARNING_NEEDED';
            const age=sh015Days_(warning,now,zone);if(!Number.isFinite(age)||Date.parse(warning)>Date.parse(now))return 'INVALID';
            if(Date.parse(heartbeat)>=Date.parse(warning)||sh015Days_(heartbeat,warning,zone)<warningDays)return 'WARNING_NEEDED';
            return age<graceDays?'GRACE':'ELIGIBLE_SIMULATION';
          }catch(e){return 'INVALID';}
        }
        function sh015Fixtures_(){
          const z=SH015_ZONE, h='2026-03-26T23:59:00Z', w='2026-03-29T12:00:00Z';
          const c=(n,hb,wa,ok,p=false,wd=3,gd=2,zone=z)=>sh015Classify_(n,hb,wa,ok,p,wd,gd,zone);
          const tests=[
            ['justBeforeMidnight',sh015Days_('2026-07-01T22:59:00Z','2026-07-01T22:59:59Z',z)===0],
            ['summerMidnight',sh015Days_('2026-07-01T22:59:59Z','2026-07-01T23:00:00Z',z)===1],
            ['winterMidnight',sh015Days_('2026-12-01T23:59:59Z','2026-12-02T00:00:00Z',z)===1],
            ['spring23HourDay',sh015Days_('2026-03-29T00:00:00Z','2026-03-29T23:00:00Z',z)===1],
            ['autumn25HourDay',sh015Days_('2026-10-24T23:00:00Z','2026-10-26T00:00:00Z',z)===1],
            ['autumnRepeatedHour',sh015Days_('2026-10-25T00:30:00Z','2026-10-25T01:30:00Z',z)===0],
            ['yearBoundary',sh015Days_('2026-12-31T23:59:59Z','2027-01-01T00:00:00Z',z)===1],
            ['leapDay',sh015Days_('2028-02-28T12:00:00Z','2028-03-01T12:00:00Z',z)===2],
            ['halfHourZone',sh015Days_('2026-07-01T18:29:59Z','2026-07-01T18:30:00Z','Asia/Kolkata')===1],
            ['belowThreshold',c('2026-03-28T23:59:59Z',h,null,false)==='ACTIVE'],
            ['exactThreshold',c('2026-03-29T00:00:00Z',h,null,false)==='WARNING_NEEDED'],
            ['failedWarning',c('2026-03-31T00:00:00Z',h,w,false)==='WARNING_NEEDED'],
            ['prematureWarningNotReused',c('2026-03-31T00:00:00Z',h,'2026-03-28T12:00:00Z',true)==='WARNING_NEEDED'],
            ['graceNotElapsed',c('2026-03-30T22:59:59Z',h,w,true)==='GRACE'],
            ['exactGraceBoundary',c('2026-03-30T23:00:00Z',h,w,true)==='ELIGIBLE_SIMULATION'],
            ['checkInCancels',c('2026-03-30T23:00:00Z','2026-03-30T22:59:00Z',w,true)==='ACTIVE'],
            ['oldWarningNotReused',c('2026-04-05T00:00:00Z','2026-03-30T12:00:00Z',w,true)==='WARNING_NEEDED'],
            ['paused',c('2026-03-31T00:00:00Z',h,w,true,true)==='PAUSED'],
            ['futureCheckIn',c('2026-03-26T12:00:00Z',h,null,false)==='INVALID'],
            ['futureWarning',c('2026-03-29T00:00:00Z',h,'2026-03-30T00:00:00Z',true)==='INVALID'],
            ['invalidInstant',c('2026-03-31T00:00:00Z','2026-02-30T00:00:00Z',null,false)==='INVALID'],
            ['invalidPolicy',c('2026-03-31T00:00:00Z',h,w,true,false,0,2)==='INVALID']
          ];
          return {total:tests.length,passed:tests.filter(t=>t[1]).length,failed:tests.filter(t=>!t[1]).map(t=>t[0])};
        }
        function sh015Props_(){return PropertiesService.getScriptProperties();}
        function sh015Read_(p){const raw=p.getProperty(SH015_KEY);return raw?JSON.parse(raw):null;}
        function sh015Save_(p,r){p.setProperty(SH015_KEY,JSON.stringify(r));}
        function sh015Triggers_(){return ScriptApp.getProjectTriggers().filter(t=>[SH015_MINUTE,SH015_DAILY].includes(t.getHandlerFunction()));}
        function sh015Clear_(){for(const t of sh015Triggers_())ScriptApp.deleteTrigger(t);return sh015Triggers_().length===0;}
        function sh015Prior_(p){return p.getProperty('SH012_STATUS')==='SENT'&&p.getProperty('SH014A_I_STATE')==='TRASHED'&&p.getProperty('SH014A_G_STATE')==='TRASHED';}
        function sh015Status_(p,email){
          const f=sh015Fixtures_(),r=sh015Read_(p),triggers=ScriptApp.getProjectTriggers(),n=sh015Triggers_().length;
          let status=r?r.status:!sh015Prior_(p)?'BLOCKED_PREREQUISITES':triggers.length?'BLOCKED_EXISTING_TRIGGERS':f.failed.length?'BLOCKED_CALENDAR':'READY';
          if(r&&r.ownerHash!==sh015Hash_(email))status='BLOCKED_OWNER';
          else if(r&&r.status==='PASS'&&(n||triggers.length||r.ticks.length!==SH015_LIMIT||!r.dailyRegistrationVerified||f.failed.length))status='CLEANUP_REQUIRED';
          else if(r&&r.status==='ARMED'&&Date.now()>Date.parse(r.deadline))status='EXPIRED_CLEANUP_REQUIRED';
          const times=r?r.ticks:[];
          return {stage:'SH-015',status,calendarTests:f,timezone:SH015_ZONE,deliveryEnabled:false,realMonitoringEnabled:false,dailyRegistrationVerified:r?!!r.dailyRegistrationVerified:false,successfulTicks:times.length,tickTimes:times,testTriggers:n,totalTriggers:triggers.length,deadline:r?r.deadline:null};
        }
        function getMonitoringStatus(){return sh015Status_(sh015Props_(),sh015Owner_());}
        function startMonitoringProbe(){
          const email=sh015Owner_(),p=sh015Props_(),lock=LockService.getScriptLock();lock.waitLock(10000);
          try{
            if(sh015Status_(p,email).status!=='READY')return sh015Status_(p,email);
            const r={status:'ARMING',ownerHash:sh015Hash_(email),ticks:[],dailyRegistrationVerified:false,deadline:new Date(Date.now()+15*60000).toISOString()};sh015Save_(p,r);
            try{
              // Verify daily registration without leaving a daily test running. This does not prove a daily firing.
              const daily=ScriptApp.newTrigger(SH015_DAILY).timeBased().atHour(12).everyDays(1).inTimezone(SH015_ZONE).create();
              if(!sh015Triggers_().some(t=>t.getHandlerFunction()===SH015_DAILY&&t.getUniqueId()===daily.getUniqueId()))throw Error('Daily registration missing');
              ScriptApp.deleteTrigger(daily);if(ScriptApp.getProjectTriggers().length)throw Error('Daily cleanup not verified');
              r.dailyRegistrationVerified=true;sh015Save_(p,r);
              const recurring=ScriptApp.newTrigger(SH015_MINUTE).timeBased().everyMinutes(1).create();
              r.triggerId=recurring.getUniqueId();r.status='ARMED';sh015Save_(p,r);
            }catch(e){r.status='FAILED_OR_UNKNOWN';try{if(!sh015Clear_())r.status='CLEANUP_REQUIRED';}catch(x){r.status='CLEANUP_REQUIRED';}sh015Save_(p,r);}
            return sh015Status_(p,email);
          }finally{lock.releaseLock();}
        }
        function sh015Finish_(p,r,status){r.status=status;sh015Save_(p,r);try{if(!sh015Clear_()){r.status='CLEANUP_REQUIRED';sh015Save_(p,r);}}catch(e){r.status='CLEANUP_REQUIRED';sh015Save_(p,r);}}
        function sh015RecurringProbe_(e){
          const lock=LockService.getScriptLock();lock.waitLock(10000);
          try{
            const p=sh015Props_(),r=sh015Read_(p),id=e&&String(e.triggerUid||'');
            if(!id||!sh015Triggers_().some(t=>t.getHandlerFunction()===SH015_MINUTE&&t.getUniqueId()===id))return;
            if(!r){sh015Clear_();return;}
            if(r.status!=='ARMED'||r.triggerId!==id){if(r.status!=='PASS')sh015Finish_(p,r,'FAILED_OR_UNKNOWN');else sh015Clear_();return;}
            const email=Session.getEffectiveUser().getEmail(),now=new Date(),last=r.ticks[r.ticks.length-1];
            if(!email||sh015Hash_(email)!==r.ownerHash){sh015Finish_(p,r,'FAILED_OWNER_CHECK');return;}
            if(now.getTime()>Date.parse(r.deadline)||!sh015Prior_(p)){sh015Finish_(p,r,'FAILED_EXPIRED_OR_PREREQUISITES');return;}
            try{if(sh015Fixtures_().failed.length)throw Error('Calendar fixture failed');}catch(x){sh015Finish_(p,r,'FAILED_CALENDAR');return;}
            // Count at most one successful tick per UTC minute; no claim of exact timing.
            if(last&&Math.floor(Date.parse(last)/60000)>=Math.floor(now.getTime()/60000))return;
            r.ticks.push(now.toISOString());sh015Save_(p,r);
            if(r.ticks.length>=SH015_LIMIT)sh015Finish_(p,r,'PASS');
          }finally{lock.releaseLock();}
        }
        function sh015DailyRegistrationProbe_(e){
          // An accidentally retained daily probe cannot do anything except delete itself.
          const lock=LockService.getScriptLock();lock.waitLock(10000);
          try{const id=e&&String(e.triggerUid||'');for(const t of sh015Triggers_())if(t.getHandlerFunction()===SH015_DAILY&&t.getUniqueId()===id)ScriptApp.deleteTrigger(t);}finally{lock.releaseLock();}
        }
        function cancelMonitoringProbe(){
          const email=sh015Owner_(),p=sh015Props_(),lock=LockService.getScriptLock();lock.waitLock(10000);
          try{const r=sh015Read_(p);if(r&&r.ownerHash===sh015Hash_(email)&&sh015Triggers_().length)sh015Finish_(p,r,r.status==='PASS'?'PASS':'CANCELLED');return sh015Status_(p,email);}finally{lock.releaseLock();}
        }
        """;
    public const string Html = """
        <!doctype html><html><head><base target="_top"><meta name="viewport" content="width=device-width,initial-scale=1"><style>body{font:16px system-ui;background:#101923;color:#e8eff5;margin:0;padding:24px}main{max-width:680px;background:#192633;border:1px solid #385164;border-radius:16px;padding:24px;margin:30px auto}h1{font-size:25px;margin-top:0}p{line-height:1.5}button{font:inherit;padding:12px;border-radius:8px;border:1px solid #6a9bb0;background:#225468;color:white;margin:4px 4px 4px 0}button:disabled{opacity:.45}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:#0d1520;padding:16px;border-radius:8px}</style></head>
        <body><main><h1>StillHere — calendar and recurring timer test</h1><p>Checks local calendar boundaries and briefly registers a daily trigger, then removes it. A separate accelerated timer runs approximately every minute and removes itself after three successful ticks. You may close this page and return to check status.</p><p>No emails, files, real check-ins or release schedules are used. Do not edit or redeploy the script while the test runs.</p>
        <button id="start" disabled>Start three-tick test</button><button id="cancel" disabled>Cancel and remove test triggers</button><button id="status">Check status</button><pre id="result" role="status">Checking.</pre></main>
        <script>const el=id=>document.getElementById(id);function busy(){for(const id of ['start','cancel','status'])el(id).disabled=true;el('result').textContent='Checking.';}function show(r){el('result').textContent=JSON.stringify(r,null,2);el('start').disabled=r.status!=='READY';el('cancel').disabled=!r.testTriggers||r.status==='BLOCKED_OWNER';el('status').disabled=false;}function fail(){el('result').textContent='Request failed or outcome uncertain. Check status before taking further action.';el('status').disabled=false;el('start').disabled=true;el('cancel').disabled=true;}function check(){busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).getMonitoringStatus();}el('status').onclick=check;el('start').onclick=()=>{busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).startMonitoringProbe();};el('cancel').onclick=()=>{busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).cancelMonitoringProbe();};check();</script></body></html>
        """;
}

