internal static class DeviceAttachmentAssets
{
    public static string Manifest => AttachmentAssets.Manifest.Replace("\"MYSELF\"", "\"ANYONE_ANONYMOUS\"").Replace("\"USER_ACCESSING\"", "\"USER_DEPLOYING\"");
    public static string Source => PairingAssets.PublicSource
        .Replace("stage:'SH-009E3', version:'0.0.3'", "stage:'SH-011B', version:'0.0.4'")
        .Replace("req.operation !== 'ping'", "!['ping','attachment.status','attachment.upload','attachment.retrieve','attachment.trash'].includes(req.operation)")
        .Replace("return json_({success:true, authenticated:true, service:'StillHere', stage:'SH-009E3', timestamp:new Date().toISOString()});",
            "return json_(req.operation==='ping' ? {success:true,authenticated:true,service:'StillHere',stage:'SH-011B'} : Object.assign({success:true,authenticated:true},dispatchAttachment_(p,req)));" )
        + "\n" + StorageAssets.Source[..StorageAssets.Source.IndexOf("function requireOwner_()", StringComparison.Ordinal)]
        + "\n" + StorageAssets.Source[StorageAssets.Source.IndexOf("function errorCode_", StringComparison.Ordinal)..StorageAssets.Source.IndexOf("function getStorageStatus()", StringComparison.Ordinal)]
        + "\n" + AttachmentAssets.AttachmentSource[..AttachmentAssets.AttachmentSource.IndexOf("function getAttachmentStatus()", StringComparison.Ordinal)]
            .Replace("SH011_", "SH011B_").Replace("SH-011-dummy-attachment.bin", "SH-011B-device-attachment.bin").Replace("SH-011A", "SH-011B").Replace("==='SH011'", "==='SH011B'")
        + "\n" + DeviceSource;

    // Diagnostic revision adds only read-only, signed status probes. Keep the exact original source for deployment verification.
    public static string DiagnosticSource => Source
        .Replace("version:'0.0.4'", "version:'0.0.4-diagnostic'")
        .Replace("if(req.operation==='attachment.status')return current;", "if(req.operation==='attachment.status')return current.status==='BLOCKED_STORAGE_NOT_VERIFIED'?Object.assign(current,{storageDiagnostic:storageDiagnostic_(p,email)}):current;")
        + "\n" + DiagnosticScript;

    public const string DiagnosticScript = """
        function diagnosticReason_(error) {
          const text=String(error&&error.message||error||'').toLowerCase();
          if(text.includes('scope')||text.includes('insufficient authentication'))return 'INSUFFICIENT_SCOPE';
          if(text.includes('not found')||text.includes('notfound')||text.includes('404'))return 'NOT_FOUND';
          if(text.includes('not enabled')||text.includes('disabled'))return 'API_DISABLED';
          if(text.includes('permission')||text.includes('forbidden')||text.includes('access denied')||text.includes('403'))return 'PERMISSION_DENIED';
          if(text.includes('authoriz')||text.includes('unauthenticat')||text.includes('401'))return 'AUTHORIZATION_REQUIRED';
          return 'OTHER_ERROR';
        }
        function diagnosticMetadata_(f,id,parent,expectedName,expectedType,email) {
          const owners=f.owners||[];
          return {idMatches:f.id===id,nameMatches:f.name===expectedName,typeMatches:f.mimeType===expectedType,ownedByMe:f.ownedByMe===true,
            ownerCount:owners.length,ownerMe:owners.length===1&&owners[0].me===true,ownerEmailAvailable:owners.length===1&&!!owners[0].emailAddress,
            ownerEmailMatchesSession:owners.length===1&&String(owners[0].emailAddress||'').toLowerCase()===email.toLowerCase(),
            parentMatches:parent===null?Array.isArray(f.parents)&&f.parents.length===1:Array.isArray(f.parents)&&f.parents.length===1&&f.parents[0]===parent,
            notTrashed:f.trashed===false};
        }
        function diagnosticPermissions_(f) {
          const ps=f.permissions||[];
          return {permissionCount:ps.length,onlyOwner:!f.nextPageToken&&ps.length===1&&ps[0].type==='user'&&ps[0].role==='owner'};
        }
        function diagnosticRest_(path,parse) {
          try {
            const r=UrlFetchApp.fetch('https://www.googleapis.com/drive/v3/'+path,{headers:{Authorization:'Bearer '+ScriptApp.getOAuthToken()},followRedirects:false,muteHttpExceptions:true});
            const code=r.getResponseCode();
            if(code!==200){let reason='OTHER_ERROR';try{const e=JSON.parse(r.getContentText()).error;reason=diagnosticReason_([e.status,e.message,...(e.errors||[]).map(x=>x.reason),...(e.details||[]).map(x=>x.reason)].join(' '));}catch(ignore){}return {http:code,reason};}
            return {http:code,...parse(JSON.parse(r.getContentText()))};
          }catch(error){return {reason:diagnosticReason_(error)};}
        }
        function storageDiagnostic_(p,email) {
          const fId=p.getProperty('SH010_FOLDER_ID'), tId=p.getProperty('SH010_FILE_ID');
          const report={storageStatus:readStatus_(p,email).status,folderRecorded:!!fId,fileRecorded:!!tId,ownerIdentityAvailable:!!email,storageCreated:p.getProperty('SH010_STATUS')==='CREATED',timerCompleted:p.getProperty('SH009E2_STATUS')==='SENT'};
          try{const user=Drive.About.get({fields:'user(me,emailAddress)'}).user||{};report.driveAccount={me:user.me===true,emailAvailable:!!user.emailAddress,emailMatchesSession:String(user.emailAddress||'').toLowerCase()===email.toLowerCase()};}
          catch(error){report.driveAccount={reason:diagnosticReason_(error)};}
          function probe(id,parent,name,type){
            if(!id)return {recorded:false};
            const fields='id,name,mimeType,ownedByMe,owners(me,emailAddress),parents,trashed';
            const permissionFields='nextPageToken,permissions(type,role)';
            const r={recorded:true};
            try{r.advancedMetadata=diagnosticMetadata_(Drive.Files.get(id,{fields}),id,parent,name,type,email);}catch(error){r.advancedMetadata={reason:diagnosticReason_(error)};}
            try{r.advancedPermissions=diagnosticPermissions_(Drive.Permissions.list(id,{fields:permissionFields,pageSize:100}));}catch(error){r.advancedPermissions={reason:diagnosticReason_(error)};}
            const file='files/'+encodeURIComponent(id);
            r.restMetadata=diagnosticRest_(file+'?fields='+encodeURIComponent(fields),f=>diagnosticMetadata_(f,id,parent,name,type,email));
            r.restPermissions=diagnosticRest_(file+'/permissions?pageSize=100&fields='+encodeURIComponent(permissionFields),diagnosticPermissions_);
            return r;
          }
          report.folder=probe(fId,null,FOLDER_NAME,FOLDER_TYPE);
          report.file=probe(tId,fId,FILE_NAME,'text/plain');
          return report;
        }
        """;

    public const string DeviceSource = """
        // Called only inside the authenticated dispatch and replay-protection lock.
        // Every Drive operation targets the exact test folder or the server-recorded SH-011B file.
        function dispatchAttachment_(p,req) {
          try {
            if(p.getProperty('SH011_STATUS')!=='TRASHED' || p.getProperty('SH011_BLOCKED_AFTER_TRASH')!=='YES')
              return attachmentResult_('BLOCKED_PRIVATE_TEST_NOT_COMPLETE');
            const email=Session.getEffectiveUser().getEmail();
            if(!email)return attachmentResult_('BLOCKED_OWNER_IDENTITY');
            if(req.operation!=='attachment.upload' && req.payload!=='{}')return attachmentResult_('INVALID_PAYLOAD');
            const current=attachmentStatus_(p,email);
            if(req.operation==='attachment.status')return current;
            if(req.operation==='attachment.upload') {
              if(typeof req.payload!=='string'||!/^[A-Za-z0-9+/]{342}==$/.test(req.payload))return attachmentResult_('INVALID_DUMMY');
              let bytes;try{bytes=Utilities.base64Decode(req.payload);}catch(err){return attachmentResult_('INVALID_DUMMY');}
              if(!dummyBytesMatch_(bytes)||Utilities.base64Encode(bytes)!==req.payload)return attachmentResult_('INVALID_DUMMY');
              if(current.status!=='READY')return current;
              p.setProperties({SH011B_STATUS:'CREATING',SH011B_PHASE:'UPLOAD'});
              try{
                const blob=Utilities.newBlob(bytes,ATTACHMENT_TYPE,ATTACHMENT_NAME);
                const f=Drive.Files.create({name:ATTACHMENT_NAME,mimeType:ATTACHMENT_TYPE,parents:[p.getProperty('SH010_FOLDER_ID')],appProperties:{StillHereTest:'SH011B'}},blob,{fields:'id',ignoreDefaultVisibility:true});
                if(!f.id)throw new Error('Missing created ID');
                p.setProperties({SH011B_FILE_ID:f.id,SH011B_PHASE:'VERIFY_UPLOAD'});
                if(!attachmentMetadata_(p,email,false))throw new Error('Attachment metadata failed verification');
                p.setProperty(AP+'STATUS','STORED');return attachmentStatus_(p,email);
              }catch(err){p.setProperties({SH011B_STATUS:'FAILED_OR_UNKNOWN',SH011B_ERROR:errorCode_(err)});return attachmentStatus_(p,email);}
            }
            if(req.operation==='attachment.retrieve'){
              if(current.status==='TRASHED'||current.status==='PASS'){
                p.setProperty(AP+'BLOCKED_AFTER_TRASH','YES');return attachmentStatus_(p,email);
              }
              if(current.status!=='STORED'&&current.status!=='VERIFIED')return current;
              try{
                const bytes=readAttachment_(p);
                if(!dummyBytesMatch_(bytes))return attachmentResult_('CONTENT_MISMATCH');
                p.setProperty(AP+'STATUS','VERIFIED');
                const verified=attachmentStatus_(p,email);
                return verified.status==='VERIFIED'?Object.assign(verified,{data:Utilities.base64Encode(bytes)}):verified;
              }catch(err){return attachmentResult_('RETRIEVAL_FAILED',{error:errorCode_(err)});}
            }
            if(req.operation==='attachment.trash'){
              if(current.status!=='VERIFIED')return current;
              p.setProperties({SH011B_STATUS:'TRASHING',SH011B_PHASE:'MOVE_TO_BIN'});
              try{
                const id=p.getProperty(AP+'FILE_ID');
                if(id===p.getProperty('SH011_FILE_ID'))throw new Error('Wrong test attachment');
                const changed=Drive.Files.update({trashed:true},id,null,{fields:'id,trashed'});
                if(changed.id!==id||changed.trashed!==true||!attachmentMetadata_(p,email,true))throw new Error('Removal not verified');
                p.setProperty(AP+'STATUS','TRASHED');return attachmentStatus_(p,email);
              }catch(err){p.setProperties({SH011B_STATUS:'FAILED_OR_UNKNOWN',SH011B_ERROR:errorCode_(err)});return attachmentStatus_(p,email);}
            }
            return attachmentResult_('INVALID_OPERATION');
          }catch(err){return attachmentResult_('UNVERIFIED',{error:errorCode_(err)});}
        }
        """;
}
