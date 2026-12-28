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
