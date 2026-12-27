internal static class OwnerTimerAssets
{
    public const string Source = """
        const TEST_PREFIX = 'SH009E2_';
        const TEST_HANDLER = 'sendStillHereOwnerTest_';

        function doGet() {
          requireOwnerContext_();
          return HtmlService.createHtmlOutputFromFile('Setup').setTitle('StillHere owner-only test');
        }

        function requireOwnerContext_() {
          // The versioned web app is restricted to MYSELF and USER_ACCESSING.
          // Require the accessing identity and execution identity to match as a second check.
          const active = Session.getActiveUser().getEmail();
          const effective = Session.getEffectiveUser().getEmail();
          if (!active || !effective || active !== effective) throw new Error('Owner identity unavailable.');
          return effective;
        }

        function ownerHash_(email) {
          return Utilities.base64Encode(Utilities.computeDigest(Utilities.DigestAlgorithm.SHA_256, email, Utilities.Charset.UTF_8));
        }

        function getOwnerTestStatus() {
          requireOwnerContext_();
          const p = PropertiesService.getScriptProperties();
          return {
            stage: 'SH-009E2', status: p.getProperty(TEST_PREFIX + 'STATUS') || 'READY',
            testTriggers: ScriptApp.getProjectTriggers().filter(t => t.getHandlerFunction() === TEST_HANDLER).length,
            sentAt: p.getProperty(TEST_PREFIX + 'SENT_AT') || null
          };
        }

        function scheduleOwnerTest() {
          const email = requireOwnerContext_();
          const lock = LockService.getScriptLock();
          lock.waitLock(10000);
          try {
            const p = PropertiesService.getScriptProperties();
            if (p.getProperty(TEST_PREFIX + 'STATUS')) throw new Error('A test attempt already exists; duplicate prevented.');
            if (ScriptApp.getProjectTriggers().length !== 0) throw new Error('Unexpected existing triggers; no test scheduled.');
            if (MailApp.getRemainingDailyQuota() < 1) throw new Error('No email quota available.');
            // Fail closed if anything is interrupted. The handler will not send until ARMED and trigger ID are stored.
            p.setProperties({ [TEST_PREFIX + 'STATUS']: 'ARMING', [TEST_PREFIX + 'OWNER_HASH']: ownerHash_(email) });
            try {
              const trigger = ScriptApp.newTrigger(TEST_HANDLER).timeBased().after(60000).create();
              p.setProperties({ [TEST_PREFIX + 'STATUS']: 'ARMED', [TEST_PREFIX + 'TRIGGER_ID']: trigger.getUniqueId() });
            } catch (e) {
              p.setProperty(TEST_PREFIX + 'STATUS', 'FAILED_OR_UNKNOWN');
              throw new Error('Scheduling did not complete. Do not retry; inspect triggers.');
            }
            return getOwnerTestStatus();
          } finally { lock.releaseLock(); }
        }

        function sendStillHereOwnerTest_(e) {
          const lock = LockService.getScriptLock();
          lock.waitLock(10000);
          try {
            const p = PropertiesService.getScriptProperties();
            const expectedId = p.getProperty(TEST_PREFIX + 'TRIGGER_ID');
            if (!e || !e.triggerUid || String(e.triggerUid) !== expectedId || p.getProperty(TEST_PREFIX + 'STATUS') !== 'ARMED') return;
            const owner = Session.getEffectiveUser().getEmail();
            if (!owner || ownerHash_(owner) !== p.getProperty(TEST_PREFIX + 'OWNER_HASH')) {
              p.setProperty(TEST_PREFIX + 'STATUS', 'FAILED_OWNER_CHECK');
              removeTestTrigger_(expectedId);
              return;
            }
            // Persist before invoking MailApp; an ambiguous send must not be repeated automatically.
            p.setProperty(TEST_PREFIX + 'STATUS', 'SENDING');
            try {
              MailApp.sendEmail(owner, 'StillHere - unattended provisioning test',
                'This is a single owner-addressed SH-009E2 test email from your own Apps Script backend. No real legacy message or recurring monitoring has been activated.');
              p.setProperties({ [TEST_PREFIX + 'STATUS']: 'SENT', [TEST_PREFIX + 'SENT_AT']: new Date().toISOString() });
            } catch (e) {
              p.setProperty(TEST_PREFIX + 'STATUS', 'FAILED_OR_UNKNOWN');
            } finally { removeTestTrigger_(expectedId); }
          } finally { lock.releaseLock(); }
        }

        function cancelOwnerTest() {
          requireOwnerContext_();
          const lock = LockService.getScriptLock();
          lock.waitLock(10000);
          try {
            const p = PropertiesService.getScriptProperties();
            if (p.getProperty(TEST_PREFIX + 'STATUS') === 'ARMED') {
              p.setProperty(TEST_PREFIX + 'STATUS', 'CANCELLED');
              removeTestTrigger_(p.getProperty(TEST_PREFIX + 'TRIGGER_ID'));
            }
            return getOwnerTestStatus();
          } finally { lock.releaseLock(); }
        }

        function removeTestTrigger_(id) {
          if (!id) return;
          for (const t of ScriptApp.getProjectTriggers())
            if (t.getUniqueId() === id && t.getHandlerFunction() === TEST_HANDLER) ScriptApp.deleteTrigger(t);
        }
        """;

    public const string Html = """
        <!doctype html>
        <html><head><base target="_top"><meta name="viewport" content="width=device-width,initial-scale=1">
        <style>
        body{font:16px system-ui,sans-serif;background:#101923;color:#e8eff5;margin:0;padding:24px}
        main{max-width:600px;margin:30px auto;padding:24px;border:1px solid #385164;background:#192633;border-radius:16px}
        h1{font-size:26px;margin-top:0} p{line-height:1.5} button{font:inherit;padding:12px;border-radius:8px;border:1px solid #6a9bb0;background:#225468;color:white;margin:4px 4px 4px 0;cursor:pointer}
        button:disabled{opacity:.45;cursor:default} pre{white-space:pre-wrap;background:#0d1520;padding:16px;border-radius:8px;line-height:1.6}
        </style></head><body><main>
        <h1>StillHere - owner-only setup</h1>
        <p>Schedule a single harmless test email to your own Google account, no sooner than one minute from now. You can close this page after scheduling. No recurring monitoring or legacy messages will be enabled.</p>
        <button id="schedule" disabled>Schedule one test email</button>
        <button id="cancel" disabled>Cancel pending test</button>
        <button id="refresh">Check status</button>
        <pre id="status">Checking status.</pre>
        </main><script>
        const el = id => document.getElementById(id);
        function show(result){el('status').textContent=JSON.stringify(result,null,2);el('schedule').disabled=result.status!=='READY';el('cancel').disabled=result.status!=='ARMED';}
        function fail(){el('status').textContent='Request failed or outcome is uncertain. Check status before taking any further action.';el('schedule').disabled=true;el('cancel').disabled=true;}
        function check(){google.script.run.withSuccessHandler(show).withFailureHandler(fail).getOwnerTestStatus();}
        el('schedule').onclick=()=>{el('schedule').disabled=true;el('status').textContent='Scheduling.';google.script.run.withSuccessHandler(show).withFailureHandler(fail).scheduleOwnerTest();};
        el('cancel').onclick=()=>{el('cancel').disabled=true;google.script.run.withSuccessHandler(show).withFailureHandler(fail).cancelOwnerTest();};
        el('refresh').onclick=check;check();
        </script></body></html>
        """;
}
