internal static class PairingAssets
{
    public const string OwnerSource = """
        const PAIR_KEY = 'SH009_PAIR_SECRET';
        function doGet() {
          requireOwner_();
          return HtmlService.createHtmlOutputFromFile('Setup').setTitle('StillHere private device pairing');
        }
        function requireOwner_() {
          const active = Session.getActiveUser().getEmail();
          const effective = Session.getEffectiveUser().getEmail();
          if (!active || active !== effective) throw new Error('Owner identity unavailable.');
        }
        function getPairStatus() {
          requireOwner_();
          const p = PropertiesService.getScriptProperties();
          if (p.getProperty('SH009E2_STATUS') !== 'SENT' || ScriptApp.getProjectTriggers().length !== 0)
            return { status: 'BLOCKED_TIMER_NOT_COMPLETE' };
          return { status: p.getProperty(PAIR_KEY) ? 'PAIRED' : 'READY' };
        }
        function pairDevice(key) {
          requireOwner_();
          if (typeof key !== 'string' || !/^[A-Za-z0-9+/]{43}=$/.test(key) || Utilities.base64Decode(key).length !== 32)
            throw new Error('Invalid pairing key.');
          const lock = LockService.getScriptLock();
          lock.waitLock(10000);
          try {
            const p = PropertiesService.getScriptProperties();
            if (p.getProperty('SH009E2_STATUS') !== 'SENT' || ScriptApp.getProjectTriggers().length !== 0)
              throw new Error('Timer test not complete; pairing blocked.');
            if (p.getProperty(PAIR_KEY)) throw new Error('Already paired; no implicit overwrite.');
            p.setProperty(PAIR_KEY, key);
            // Never return or log the key. The owner's browser already holds it in memory.
            return { status: 'PAIRED' };
          } finally { lock.releaseLock(); }
        }
        """;

    public const string OwnerHtml = """
        <!doctype html><html><head><base target="_top"><meta name="viewport" content="width=device-width,initial-scale=1">
        <style>body{font:16px system-ui;background:#101923;color:#e8eff5;margin:0;padding:24px}main{max-width:620px;background:#192633;border:1px solid #385164;border-radius:16px;padding:24px;margin:30px auto}h1{font-size:25px;margin-top:0}p{line-height:1.5}button,input{font:inherit;padding:12px;border-radius:8px;border:1px solid #6a9bb0;background:#225468;color:white;margin:4px 0;box-sizing:border-box}button:disabled{opacity:.45}input{width:100%;font-family:monospace;background:#0d1520}pre{white-space:pre-wrap;background:#0d1520;padding:16px;border-radius:8px}#keyArea[hidden]{display:none}</style></head>
        <body><main><h1>StillHere - private pairing</h1><p>Generate one unique 256-bit key using your browser's secure random-number generator. Your private setup stores it on your own backend. Copy it directly into the waiting StillHere console. Do not share or screenshot the key.</p>
        <button id="generate" disabled>Generate pairing key</button><pre id="status">Checking status.</pre>
        <section id="keyArea" hidden><p>Copy this key now. It will not be displayed again if you reload this page.</p><input id="key" readonly type="text" autocomplete="off" spellcheck="false"><button id="select">Select key</button><button id="hide">Hide key</button></section></main>
        <script>
        const el=id=>document.getElementById(id);const fail=()=>{el('status').textContent='Pairing failed or outcome is uncertain. Do not retry without inspecting the state.';el('generate').disabled=true;};
        google.script.run.withSuccessHandler(r=>{el('status').textContent=r.status;el('generate').disabled=r.status!=='READY';}).withFailureHandler(fail).getPairStatus();
        el('generate').onclick=()=>{el('generate').disabled=true;let bytes=new Uint8Array(32);crypto.getRandomValues(bytes);let key=btoa(String.fromCharCode(...bytes));bytes.fill(0);el('status').textContent='Storing pairing key.';google.script.run.withSuccessHandler(r=>{if(r.status==='PAIRED'){el('status').textContent='PAIRED';el('key').value=key;el('keyArea').hidden=false;key='';}else fail();}).withFailureHandler(()=>{key='';fail();}).pairDevice(key);};
        el('select').onclick=()=>{el('key').focus();el('key').select();};el('hide').onclick=()=>{el('key').value='';el('keyArea').hidden=true;};
        </script></body></html>
        """;

    public const string PublicSource = """
        const PAIR_KEY = 'SH009_PAIR_SECRET';
        const NONCE_PREFIX = 'SH009_PAIR_NONCE_';
        const TOLERANCE = 300000;

        function doGet() {
          return json_({success:true, service:'StillHere', stage:'SH-009E3', version:'0.0.3', timestamp:new Date().toISOString()});
        }
        function doPost(e) {
          try {
            if (!e || !e.postData || typeof e.postData.contents !== 'string' || e.postData.contents.length > 4096) return reject_();
            const req = JSON.parse(e.postData.contents);
            if (!req || req.operation !== 'ping' || !Number.isSafeInteger(req.timestamp) ||
                typeof req.nonce !== 'string' || !/^[a-f0-9]{32}$/.test(req.nonce) ||
                typeof req.payload !== 'string' || req.payload.length > 1024 ||
                typeof req.signature !== 'string' || !/^[A-Za-z0-9+/]{43}=$/.test(req.signature) ||
                Math.abs(Date.now() - req.timestamp) > TOLERANCE) return reject_();
            const p = PropertiesService.getScriptProperties();
            const key = p.getProperty(PAIR_KEY);
            if (!key) return reject_();
            const canonical = req.operation+'\n'+String(req.timestamp)+'\n'+req.nonce+'\n'+req.payload;
            const expected = Utilities.base64Encode(Utilities.computeHmacSha256Signature(canonical, key, Utilities.Charset.UTF_8));
            if (!secureEquals_(expected, req.signature)) return reject_();
            const lock = LockService.getScriptLock();
            lock.waitLock(10000);
            try {
              const now = Date.now();
              if (Math.abs(now - req.timestamp) > TOLERANCE || p.getProperty(NONCE_PREFIX+req.nonce)) return reject_();
              // Only prune our test nonce namespace, preserving all other script state.
              const properties = p.getProperties();
              Object.keys(properties).filter(k=>k.startsWith(NONCE_PREFIX) && Number(properties[k]) < now).forEach(k=>p.deleteProperty(k));
              p.setProperty(NONCE_PREFIX+req.nonce, String(req.timestamp+TOLERANCE));
              return json_({success:true, authenticated:true, service:'StillHere', stage:'SH-009E3', timestamp:new Date().toISOString()});
            } finally { lock.releaseLock(); }
          } catch (err) { return reject_(); }
        }
        function secureEquals_(a,b) {
          if (a.length !== b.length) return false;
          let diff=0;
          for(let i=0;i<a.length;i++) diff|=a.charCodeAt(i)^b.charCodeAt(i);
          return diff===0;
        }
        function reject_(){return json_({success:false,error:'unauthorized'});}
        function json_(o){return ContentService.createTextOutput(JSON.stringify(o)).setMimeType(ContentService.MimeType.JSON);}
        """;
}
