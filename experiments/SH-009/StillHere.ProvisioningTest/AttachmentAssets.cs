internal static class AttachmentAssets
{
    // Keep per-file access; add only the scope needed to call the Google Drive media endpoint.
    public static string Manifest => StorageAssets.Manifest.Replace(
        "\"https://www.googleapis.com/auth/userinfo.email\"",
        "\"https://www.googleapis.com/auth/userinfo.email\", \"https://www.googleapis.com/auth/script.external_request\"");

    // Retain the proven SH-010 identity/ownership checks, not the storage creation handler.
    public static string Source => StorageAssets.Source[..StorageAssets.Source.IndexOf("function createTestStorage()", StringComparison.Ordinal)]
        .Replace("StillHere private storage test", "StillHere private attachment test") + "\n" + AttachmentSource;

    public const string AttachmentSource = """
        const AP = 'SH011_';
        const ATTACHMENT_NAME = 'SH-011-dummy-attachment.bin';
        const ATTACHMENT_TYPE = 'application/octet-stream';
        function attachmentResult_(status, extra) {
          return Object.assign({stage:'SH-011A',status},extra || {});
        }
        function dummyBytesMatch_(bytes) {
          return !!bytes && bytes.length === 256 && Array.from(bytes).every((b,i)=>(b & 255) === i);
        }
        function originalStorage_(p,email) {
          return readStatus_(p,email).status === 'PASS';
        }
        function attachmentMetadata_(p,email,trashed) {
          const id=p.getProperty(AP+'FILE_ID'), parent=p.getProperty('SH010_FOLDER_ID');
          if(!id || !parent || id===parent || id===p.getProperty('SH010_FILE_ID')) return false;
          const f=Drive.Files.get(id,{fields:'id,name,mimeType,ownedByMe,owners(me,emailAddress),parents,trashed,appProperties,size'});
          const permissions=Drive.Permissions.list(id,{fields:'nextPageToken,permissions(type,role)',pageSize:100});
          const ps=permissions.permissions || [];
          return f.id===id && f.name===ATTACHMENT_NAME && f.mimeType===ATTACHMENT_TYPE && Number(f.size)===256 &&
            f.trashed===trashed && f.ownedByMe===true && f.owners && f.owners.length===1 && f.owners[0].me===true &&
            (!f.owners[0].emailAddress || f.owners[0].emailAddress===email) &&
            f.parents && f.parents.length===1 && f.parents[0]===parent && f.appProperties && f.appProperties.StillHereTest==='SH011' &&
            !permissions.nextPageToken && ps.length===1 && ps[0].type==='user' && ps[0].role==='owner';
        }
        function readAttachment_(p) {
          // This request has a fixed Google API origin, a server-recorded file ID, no redirects, and no user URL.
          // The access token is used only in the HTTPS Authorization header; never returned or logged.
          const id=p.getProperty(AP+'FILE_ID');
          if(!id) throw new Error('Missing test attachment');
          const url='https://www.googleapis.com/drive/v3/files/'+encodeURIComponent(id)+'?alt=media';
          const response=UrlFetchApp.fetch(url,{headers:{Authorization:'Bearer '+ScriptApp.getOAuthToken()},followRedirects:false,muteHttpExceptions:true});
          if(response.getResponseCode()!==200) throw new Error('Drive media request failed');
          return response.getContent();
        }
        function attachmentStatus_(p,email) {
          try {
            if(!originalStorage_(p,email)) return attachmentResult_('BLOCKED_STORAGE_NOT_VERIFIED');
            const state=p.getProperty(AP+'STATUS');
            if(!state) return attachmentResult_('READY',{originalStorageVerified:true,bytesExpected:256});
            if(state==='STORED' || state==='VERIFIED') {
              if(!attachmentMetadata_(p,email,false)) return attachmentResult_('UNVERIFIED_ATTACHMENT');
              return attachmentResult_(state,{originalStorageVerified:true,attachmentPrivate:true,byteCount:256,serverBytesMatch:state==='VERIFIED'});
            }
            if(state==='TRASHED') {
              if(!attachmentMetadata_(p,email,true)) return attachmentResult_('UNVERIFIED_REMOVAL');
              const blocked=p.getProperty(AP+'BLOCKED_AFTER_TRASH')==='YES';
              return attachmentResult_(blocked?'PASS':'TRASHED',{originalStorageVerified:true,attachmentTrashed:true,byteCount:256,serverBytesMatch:true,retrievalBlockedAfterRemoval:blocked});
            }
            return attachmentResult_(state,{phase:p.getProperty(AP+'PHASE') || null,error:p.getProperty(AP+'ERROR') || null});
          } catch(err) {return attachmentResult_('UNVERIFIED',{error:errorCode_(err)});}
        }
        function getAttachmentStatus() {return attachmentStatus_(PropertiesService.getScriptProperties(),requireOwner_());}
        function uploadDummyAttachment(base64) {
          const email=requireOwner_();
          if(typeof base64!=='string' || !/^[A-Za-z0-9+/]{342}==$/.test(base64)) return attachmentResult_('INVALID_DUMMY');
          let bytes;
          try{bytes=Utilities.base64Decode(base64);}catch(err){return attachmentResult_('INVALID_DUMMY');}
          if(!dummyBytesMatch_(bytes) || Utilities.base64Encode(bytes)!==base64) return attachmentResult_('INVALID_DUMMY');
          const lock=LockService.getScriptLock();if(!lock.tryLock(10000))return attachmentResult_('BUSY');
          try{
            const p=PropertiesService.getScriptProperties();
            const current=attachmentStatus_(p,email);if(current.status!=='READY')return current;
            p.setProperties({SH011_STATUS:'CREATING',SH011_PHASE:'UPLOAD'});
            try{
              const blob=Utilities.newBlob(bytes,ATTACHMENT_TYPE,ATTACHMENT_NAME);
              const f=Drive.Files.create({name:ATTACHMENT_NAME,mimeType:ATTACHMENT_TYPE,parents:[p.getProperty('SH010_FOLDER_ID')],appProperties:{StillHereTest:'SH011'}},blob,{fields:'id',ignoreDefaultVisibility:true});
              if(!f.id)throw new Error('Missing created ID');
              p.setProperties({SH011_FILE_ID:f.id,SH011_PHASE:'VERIFY_UPLOAD'});
              if(!attachmentMetadata_(p,email,false))throw new Error('Attachment metadata failed verification');
              p.setProperty(AP+'STATUS','STORED');return attachmentStatus_(p,email);
            }catch(err){p.setProperties({SH011_STATUS:'FAILED_OR_UNKNOWN',SH011_ERROR:errorCode_(err)});return attachmentStatus_(p,email);}
          }finally{lock.releaseLock();}
        }
        function retrieveDummyAttachment() {
          const email=requireOwner_();const lock=LockService.getScriptLock();if(!lock.tryLock(10000))return attachmentResult_('BUSY');
          try{
            const p=PropertiesService.getScriptProperties();const current=attachmentStatus_(p,email);
            if(current.status==='TRASHED' || current.status==='PASS'){
              // No media request after removal. Explicitly verify that the app blocks retrieval.
              p.setProperty(AP+'BLOCKED_AFTER_TRASH','YES');return attachmentStatus_(p,email);
            }
            if(current.status!=='STORED' && current.status!=='VERIFIED')return current;
            try{
              const bytes=readAttachment_(p);
              if(!dummyBytesMatch_(bytes))return attachmentResult_('CONTENT_MISMATCH');
              p.setProperty(AP+'STATUS','VERIFIED');
              const verified=attachmentStatus_(p,email);
              if(verified.status!=='VERIFIED')return verified;
              return Object.assign(verified,{data:Utilities.base64Encode(bytes)});
            }catch(err){return attachmentResult_('RETRIEVAL_FAILED',{error:errorCode_(err)});}
          }finally{lock.releaseLock();}
        }
        function trashDummyAttachment() {
          const email=requireOwner_();const lock=LockService.getScriptLock();if(!lock.tryLock(10000))return attachmentResult_('BUSY');
          try{
            const p=PropertiesService.getScriptProperties();const current=attachmentStatus_(p,email);
            if(current.status!=='VERIFIED')return current;
            // The only permitted mutation is moving the exact verified SH-011 dummy file to the bin.
            p.setProperties({SH011_STATUS:'TRASHING',SH011_PHASE:'MOVE_TO_BIN'});
            try{
              const id=p.getProperty(AP+'FILE_ID');
              const changed=Drive.Files.update({trashed:true},id,null,{fields:'id,trashed'});
              if(changed.id!==id || changed.trashed!==true || !attachmentMetadata_(p,email,true))throw new Error('Removal not verified');
              p.setProperty(AP+'STATUS','TRASHED');return attachmentStatus_(p,email);
            }catch(err){p.setProperties({SH011_STATUS:'FAILED_OR_UNKNOWN',SH011_ERROR:errorCode_(err)});return attachmentStatus_(p,email);}
          }finally{lock.releaseLock();}
        }
        """;
    public const string Html = """
        <!doctype html><html><head><base target="_top"><meta name="viewport" content="width=device-width,initial-scale=1">
        <style>body{font:16px system-ui;background:#101923;color:#e8eff5;margin:0;padding:24px}main{max-width:660px;background:#192633;border:1px solid #385164;border-radius:16px;padding:24px;margin:30px auto}h1{font-size:25px;margin-top:0}p{line-height:1.5}button{font:inherit;padding:12px;border-radius:8px;border:1px solid #6a9bb0;background:#225468;color:white;margin:4px 4px 4px 0}button:disabled{opacity:.45}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:#0d1520;padding:16px;border-radius:8px}</style></head>
        <body><main><h1>StillHere — private attachment test</h1><p>Upload a generated 256-byte dummy attachment, retrieve and compare every byte, then move only that test attachment to the bin. No real file is selected or modified. The original test folder and text file stay in place.</p>
        <button id="upload" disabled>Upload dummy attachment</button><button id="retrieve" disabled>Retrieve and verify</button><button id="trash" disabled>Move test attachment to bin</button><button id="status">Check status</button><pre id="result" role="status">Checking existing storage…</pre></main>
        <script>
        const el=id=>document.getElementById(id);const dummy=btoa(String.fromCharCode(...Array.from({length:256},(_,i)=>i)));let browserVerified=false;
        function busy(){for(const id of ['upload','retrieve','trash','status'])el(id).disabled=true;el('result').textContent='Checking…';}
        function show(r){if(typeof r.data==='string'){browserVerified=r.data===dummy;delete r.data;r.browserBytesMatch=browserVerified;}else if(r.status==='VERIFIED')r.browserBytesMatch=browserVerified;if(r.status==='PASS')r.browserBytesMatch=browserVerified||'Not checked in this browser session';el('result').textContent=JSON.stringify(r,null,2);el('upload').disabled=r.status!=='READY';el('retrieve').disabled=!['STORED','VERIFIED','TRASHED','RETRIEVAL_FAILED','CONTENT_MISMATCH'].includes(r.status);el('retrieve').textContent=r.status==='TRASHED'?'Verify retrieval is blocked':'Retrieve and verify';el('trash').disabled=r.status!=='VERIFIED'||!browserVerified;el('status').disabled=false;}
        function failed(){el('result').textContent='Request failed or its outcome is uncertain. Check status; do not repeat a write until its outcome is verified.';el('status').disabled=false;}
        function check(){busy();google.script.run.withSuccessHandler(show).withFailureHandler(failed).getAttachmentStatus();}
        el('status').onclick=check;el('upload').onclick=()=>{busy();google.script.run.withSuccessHandler(show).withFailureHandler(failed).uploadDummyAttachment(dummy);};
        el('retrieve').onclick=()=>{busy();google.script.run.withSuccessHandler(show).withFailureHandler(failed).retrieveDummyAttachment();};
        el('trash').onclick=()=>{busy();google.script.run.withSuccessHandler(show).withFailureHandler(failed).trashDummyAttachment();};check();
        </script></body></html>
        """;
}
