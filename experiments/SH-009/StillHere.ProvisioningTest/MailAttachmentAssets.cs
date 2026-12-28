internal static class MailAttachmentAssets
{
    public static string Manifest => AttachmentAssets.Manifest.Replace("\"https://www.googleapis.com/auth/script.external_request\"", "\"https://www.googleapis.com/auth/script.external_request\", \"https://www.googleapis.com/auth/script.send_mail\", \"https://www.googleapis.com/auth/script.scriptapp\"");
    public static string Source => StorageAssets.Source[..StorageAssets.Source.IndexOf("function getStorageStatus()", StringComparison.Ordinal)]
        .Replace("StillHere private storage test", "StillHere owner-only attachment delivery test") + "\n" + MailSource;
    public const string MailSource = """
        const MP='SH012_';
        const MAIL_HANDLER='sendStillHereAttachmentTest_';
        const EXPECTED_TEXT='StillHere SH-010 dummy storage test\n';
        function mailOwnerHash_(email){return Utilities.base64Encode(Utilities.computeDigest(Utilities.DigestAlgorithm.SHA_256,email,Utilities.Charset.UTF_8));}
        function mailResult_(state,extra){return Object.assign({stage:'SH-012',status:state},extra||{});}
        function mailTriggers_(){return ScriptApp.getProjectTriggers().filter(t=>t.getHandlerFunction()===MAIL_HANDLER);}
        function mailPrerequisites_(p,email){
          return p.getProperty('SH011B_STATUS')==='TRASHED' && p.getProperty('SH011B_BLOCKED_AFTER_TRASH')==='YES' && readStatus_(p,email).status==='PASS';
        }
        function verifiedMailAttachment_(p,email){
          if(!mailPrerequisites_(p,email))throw new Error('Original storage not verified');
          const id=p.getProperty('SH010_FILE_ID');
          if(!id||id===p.getProperty('SH010_FOLDER_ID')||id===p.getProperty('SH011_FILE_ID')||id===p.getProperty('SH011B_FILE_ID'))throw new Error('Unexpected attachment ID');
          const expected=Utilities.newBlob(EXPECTED_TEXT,'text/plain',FILE_NAME).getBytes();
          const f=Drive.Files.get(id,{fields:'id,size,appProperties'});
          if(f.id!==id||Number(f.size)!==expected.length||!f.appProperties||f.appProperties.StillHereTest!=='SH010')throw new Error('Unexpected attachment metadata');
          const response=UrlFetchApp.fetch('https://www.googleapis.com/drive/v3/files/'+encodeURIComponent(id)+'?alt=media',{headers:{Authorization:'Bearer '+ScriptApp.getOAuthToken()},followRedirects:false,muteHttpExceptions:true});
          if(response.getResponseCode()!==200)throw new Error('Drive media request failed');
          const bytes=response.getContent();
          if(bytes.length!==expected.length||!Array.from(bytes).every((b,i)=>(b&255)===(expected[i]&255)))throw new Error('Unexpected attachment content');
          return {blob:Utilities.newBlob(bytes,'text/plain',FILE_NAME),size:bytes.length};
        }
        function attachmentMailStatus_(p,email){
          const state=p.getProperty(MP+'STATUS');
          try{
            const triggers=mailTriggers_().length;
            if(state)return mailResult_(state,{testTriggers:triggers,sentAt:p.getProperty(MP+'SENT_AT')||null,attachmentVerified:p.getProperty(MP+'ATTACHMENT_VERIFIED')==='YES',attachmentBytes:Number(p.getProperty(MP+'ATTACHMENT_BYTES')||0)});
            if(ScriptApp.getProjectTriggers().length!==0)return mailResult_('BLOCKED_EXISTING_TRIGGERS',{testTriggers:triggers});
            if(!mailPrerequisites_(p,email))return mailResult_('BLOCKED_STORAGE_NOT_VERIFIED',{testTriggers:0});
            if(MailApp.getRemainingDailyQuota()<1)return mailResult_('BLOCKED_MAIL_QUOTA',{testTriggers:0});
            const attachment=verifiedMailAttachment_(p,email);
            return mailResult_('READY',{testTriggers:0,originalStorageVerified:true,attachmentVerified:true,attachmentBytes:attachment.size,attachmentName:FILE_NAME});
          }catch(err){return mailResult_('BLOCKED_RUNTIME',{error:errorCode_(err)});}
        }
        function getAttachmentMailStatus(){return attachmentMailStatus_(PropertiesService.getScriptProperties(),requireOwner_());}
        function scheduleAttachmentMail(){
          const email=requireOwner_();const lock=LockService.getScriptLock();if(!lock.tryLock(10000))return mailResult_('BUSY');
          try{
            const p=PropertiesService.getScriptProperties();const current=attachmentMailStatus_(p,email);
            if(current.status!=='READY')return current;
            p.setProperties({SH012_STATUS:'ARMING',SH012_OWNER_HASH:mailOwnerHash_(email)});
            try{
              const trigger=ScriptApp.newTrigger(MAIL_HANDLER).timeBased().after(60000).create();
              p.setProperties({SH012_STATUS:'ARMED',SH012_TRIGGER_ID:trigger.getUniqueId()});
            }catch(err){p.setProperty(MP+'STATUS','FAILED_OR_UNKNOWN');}
            return attachmentMailStatus_(p,email);
          }finally{lock.releaseLock();}
        }
        function removeMailTrigger_(id){if(!id)return;for(const t of mailTriggers_())if(t.getUniqueId()===id)ScriptApp.deleteTrigger(t);}
        function sendStillHereAttachmentTest_(e){
          const lock=LockService.getScriptLock();lock.waitLock(10000);
          try{
            const p=PropertiesService.getScriptProperties();const id=p.getProperty(MP+'TRIGGER_ID');
            if(!id||!e||String(e.triggerUid)!==id||p.getProperty(MP+'STATUS')!=='ARMED')return;
            try{
              const owner=Session.getEffectiveUser().getEmail();
              if(!owner||mailOwnerHash_(owner)!==p.getProperty(MP+'OWNER_HASH')){p.setProperty(MP+'STATUS','FAILED_OWNER_CHECK');return;}
              if(MailApp.getRemainingDailyQuota()<1){p.setProperty(MP+'STATUS','BLOCKED_MAIL_QUOTA');return;}
              p.setProperty(MP+'STATUS','VERIFYING_ATTACHMENT');
              let attachment;
              try{attachment=verifiedMailAttachment_(p,owner);}catch(err){p.setProperty(MP+'STATUS','BLOCKED_ATTACHMENT_NOT_VERIFIED');return;}
              // Write the sending marker before the one MailApp call. Never retry an uncertain send.
              p.setProperties({SH012_STATUS:'SENDING',SH012_ATTACHMENT_VERIFIED:'YES',SH012_ATTACHMENT_BYTES:String(attachment.size)});
              try{
                MailApp.sendEmail({to:owner,subject:'StillHere - SH-012 attachment test',body:'This is a single harmless StillHere test from your own Google account. The attached file is the original dummy storage text file. No real message or recurring monitoring is enabled.',attachments:[attachment.blob]});
                p.setProperties({SH012_STATUS:'SENT',SH012_SENT_AT:new Date().toISOString()});
              }catch(err){p.setProperty(MP+'STATUS','FAILED_OR_UNKNOWN');}
            }catch(err){p.setProperty(MP+'STATUS','FAILED_OR_UNKNOWN');}
            finally{removeMailTrigger_(id);}
          }finally{lock.releaseLock();}
        }
        function cancelAttachmentMail(){
          const email=requireOwner_();const lock=LockService.getScriptLock();if(!lock.tryLock(10000))return mailResult_('BUSY');
          try{const p=PropertiesService.getScriptProperties();if(p.getProperty(MP+'STATUS')==='ARMED'){p.setProperty(MP+'STATUS','CANCELLED');removeMailTrigger_(p.getProperty(MP+'TRIGGER_ID'));}return attachmentMailStatus_(p,email);}finally{lock.releaseLock();}
        }
        """;
    public const string Html = """
        <!doctype html><html><head><base target="_top"><meta name="viewport" content="width=device-width,initial-scale=1">
        <style>body{font:16px system-ui;background:#101923;color:#e8eff5;margin:0;padding:24px}main{max-width:660px;background:#192633;border:1px solid #385164;border-radius:16px;padding:24px;margin:30px auto}h1{font-size:25px;margin-top:0}p{line-height:1.5}button{font:inherit;padding:12px;border-radius:8px;border:1px solid #6a9bb0;background:#225468;color:white;margin:4px 4px 4px 0}button:disabled{opacity:.45}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:#0d1520;padding:16px;border-radius:8px}</style></head>
        <body><main><h1>StillHere — attachment delivery test</h1><p>Schedule one harmless email to your own Google account, with the verified SH-010 dummy text file attached. It will run no sooner than a minute after scheduling, even if you close this page. No recurring monitoring or real messages will be enabled.</p>
        <button id="schedule" disabled>Schedule one attachment test email</button><button id="cancel" disabled>Cancel pending test</button><button id="status">Check status</button><pre id="result" role="status">Checking…</pre></main>
        <script>
        const el=id=>document.getElementById(id);function busy(){for(const id of ['schedule','cancel','status'])el(id).disabled=true;el('result').textContent='Checking…';}
        function show(r){el('result').textContent=JSON.stringify(r,null,2);el('schedule').disabled=r.status!=='READY';el('cancel').disabled=r.status!=='ARMED';el('status').disabled=false;}
        function fail(){el('result').textContent='Request failed or outcome uncertain. Check status before taking further action.';el('schedule').disabled=true;el('cancel').disabled=true;el('status').disabled=false;}
        function check(){busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).getAttachmentMailStatus();}
        el('status').onclick=check;el('schedule').onclick=()=>{busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).scheduleAttachmentMail();};el('cancel').onclick=()=>{busy();google.script.run.withSuccessHandler(show).withFailureHandler(fail).cancelAttachmentMail();};check();
        </script></body></html>
        """;
}
