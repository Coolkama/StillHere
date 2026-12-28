internal static class DraftAssets
{
    public static string Manifest => DeviceAttachmentAssets.Manifest;
    public static string Source => DeviceAttachmentAssets.DiagnosticSource
        .Replace("version:'0.0.4-diagnostic'", "version:'0.0.5'")
        .Replace("'attachment.trash'].includes(req.operation)", "'attachment.trash','draft.status','draft.list','draft.create','draft.read','draft.update','draft.delete'].includes(req.operation)")
        .Replace("dispatchAttachment_(p,req)));", "(req.operation.startsWith('draft.')?dispatchDraft_(p,req):dispatchAttachment_(p,req))));")
        + "\n" + DraftSource;
    public const string DraftSource = """
        const DRAFT_IDS=['A','B'];
        function draftResult_(status,extra){return Object.assign({stage:'SH-013',status},extra||{});}
        function draftKey_(id,k){return 'SH013_'+id+'_'+k;}
        function draftFixture_(id,rev){return {id,revision:rev,subject:'StillHere dummy draft '+id+' v'+rev,body:'Synthetic test content '+id+' revision '+rev+'.',status:'DRAFT'};}
        function draftName_(id){return 'SH-013-draft-'+id+'.json';}
        function draftPrerequisites_(p,email){return p.getProperty('SH012_STATUS')==='SENT'&&p.getProperty('SH012_ATTACHMENT_VERIFIED')==='YES'&&p.getProperty('SH011B_STATUS')==='TRASHED'&&p.getProperty('SH011B_BLOCKED_AFTER_TRASH')==='YES'&&readStatus_(p,email).status==='PASS';}
        function draftMetadata_(p,id,rev,email,trashed){
          const fileId=p.getProperty(draftKey_(id,'ID')),parent=p.getProperty('SH010_FOLDER_ID');
          if(!fileId||!parent||[parent,p.getProperty('SH010_FILE_ID'),p.getProperty('SH011_FILE_ID'),p.getProperty('SH011B_FILE_ID'),p.getProperty(draftKey_(id==='A'?'B':'A','ID'))].includes(fileId))return false;
          const f=Drive.Files.get(fileId,{fields:'id,name,mimeType,ownedByMe,owners(me,emailAddress),parents,trashed,appProperties,size'});
          const ps=Drive.Permissions.list(fileId,{fields:'nextPageToken,permissions(type,role)',pageSize:100});const permissions=ps.permissions||[];
          return f.id===fileId&&f.name===draftName_(id)&&f.mimeType==='application/json'&&Number(f.size)===JSON.stringify(draftFixture_(id,rev)).length&&f.trashed===trashed&&f.ownedByMe===true&&
            f.owners&&f.owners.length===1&&f.owners[0].me===true&&(!f.owners[0].emailAddress||f.owners[0].emailAddress===email)&&f.parents&&f.parents.length===1&&f.parents[0]===parent&&
            f.appProperties&&f.appProperties.StillHereTest==='SH013'&&f.appProperties.DraftId===id&&!ps.nextPageToken&&permissions.length===1&&permissions[0].type==='user'&&permissions[0].role==='owner';
        }
        function draftRead_(p,id,rev,email){
          if(!draftMetadata_(p,id,rev,email,false))throw new Error('Draft metadata not verified');
          const fileId=p.getProperty(draftKey_(id,'ID'));
          const r=UrlFetchApp.fetch('https://www.googleapis.com/drive/v3/files/'+encodeURIComponent(fileId)+'?alt=media',{headers:{Authorization:'Bearer '+ScriptApp.getOAuthToken()},followRedirects:false,muteHttpExceptions:true});
          if(r.getResponseCode()!==200||r.getContentText()!==JSON.stringify(draftFixture_(id,rev)))throw new Error('Draft content not verified');
          return JSON.parse(r.getContentText());
        }
        function draftSnapshot_(p,id,email){
          const state=p.getProperty(draftKey_(id,'STATE'))||'EMPTY',rev=Number(p.getProperty(draftKey_(id,'REV'))||0);
          if(state==='EMPTY')return {id,state,revision:0};
          if(state==='ACTIVE'&&(rev===1||rev===2))return {id,state,revision:rev,draft:draftRead_(p,id,rev,email)};
          if(state==='TRASHED'&&(rev===1||rev===2)&&draftMetadata_(p,id,rev,email,true))return {id,state,revision:rev};
          throw new Error('Draft state not verified');
        }
        function draftStatus_(p,email,list){
          const a=DRAFT_IDS.map(id=>draftSnapshot_(p,id,email));
          return draftResult_(list?'OK':a.every(x=>x.state==='EMPTY')?'READY':a.every(x=>x.state==='TRASHED')?'PASS':'IN_PROGRESS',{originalStorageVerified:true,items:list?a.filter(x=>x.state==='ACTIVE').map(x=>x.draft):a.map(x=>({id:x.id,state:x.state,revision:x.revision}))});
        }
        function dispatchDraft_(p,req){
          try{
            const email=Session.getEffectiveUser().getEmail();if(!email)return draftResult_('BLOCKED_OWNER_IDENTITY');
            if(!draftPrerequisites_(p,email))return draftResult_('BLOCKED_PREREQUISITES');
            if(req.operation==='draft.status'||req.operation==='draft.list')return req.payload==='{}'?draftStatus_(p,email,req.operation==='draft.list'):draftResult_('INVALID_PAYLOAD');
            let q;try{q=JSON.parse(req.payload);}catch(err){return draftResult_('INVALID_PAYLOAD');}
            if(!q||Array.isArray(q)||!DRAFT_IDS.includes(q.id))return draftResult_('INVALID_PAYLOAD');
            const id=q.id;
            const keys=Object.keys(q).sort().join(',');
            if(req.operation==='draft.create'||req.operation==='draft.update'){
              const fixture=draftFixture_(id,req.operation==='draft.create'?1:2);
              if(keys!=='body,expectedRevision,id,subject'||!Number.isInteger(q.expectedRevision)||q.subject!==fixture.subject||q.body!==fixture.body)return draftResult_('INVALID_PAYLOAD');
            }else if(req.operation==='draft.read'&&keys!=='id'||req.operation==='draft.delete'&&(keys!=='expectedRevision,id'||!Number.isInteger(q.expectedRevision)))return draftResult_('INVALID_PAYLOAD');
            const current=draftSnapshot_(p,id,email);
            if(req.operation==='draft.read')return current.state==='ACTIVE'?draftResult_('READ',{draft:current.draft}):draftResult_(current.state==='TRASHED'?'DELETED':'NOT_FOUND');
            if(req.operation==='draft.create'){
              if(current.state!=='EMPTY')return draftResult_(current.state==='TRASHED'?'DELETED':'ALREADY_EXISTS');
              if(q.expectedRevision!==0)return draftResult_('CONFLICT');
              p.setProperty(draftKey_(id,'STATE'),'CREATING');
              try{
                const blob=Utilities.newBlob(JSON.stringify(draftFixture_(id,1)),'application/json',draftName_(id));
                const f=Drive.Files.create({name:draftName_(id),mimeType:'application/json',parents:[p.getProperty('SH010_FOLDER_ID')],appProperties:{StillHereTest:'SH013',DraftId:id}},blob,{fields:'id',ignoreDefaultVisibility:true});
                if(!f.id)throw new Error('Missing created ID');p.setProperty(draftKey_(id,'ID'),f.id);
                const d=draftRead_(p,id,1,email);p.setProperties({[draftKey_(id,'STATE')]:'ACTIVE',[draftKey_(id,'REV')]:'1'});return draftResult_('CREATED',{draft:d});
              }catch(err){p.setProperty(draftKey_(id,'STATE'),'FAILED_OR_UNKNOWN');return draftResult_('FAILED_OR_UNKNOWN');}
            }
            if(current.state!=='ACTIVE')return draftResult_(current.state==='TRASHED'?'DELETED':'NOT_FOUND');
            if(q.expectedRevision!==current.revision)return draftResult_('CONFLICT',{currentRevision:current.revision});
            const fileId=p.getProperty(draftKey_(id,'ID'));
            if(req.operation==='draft.update'){
              if(current.revision!==1)return draftResult_('REVISION_LIMIT');
              p.setProperty(draftKey_(id,'STATE'),'UPDATING');
              try{
                const blob=Utilities.newBlob(JSON.stringify(draftFixture_(id,2)),'application/json',draftName_(id));
                const f=Drive.Files.update({},fileId,blob,{fields:'id'});if(f.id!==fileId)throw new Error('Update target mismatch');
                const d=draftRead_(p,id,2,email);p.setProperties({[draftKey_(id,'STATE')]:'ACTIVE',[draftKey_(id,'REV')]:'2'});return draftResult_('UPDATED',{draft:d});
              }catch(err){p.setProperty(draftKey_(id,'STATE'),'FAILED_OR_UNKNOWN');return draftResult_('FAILED_OR_UNKNOWN');}
            }
            if(req.operation==='draft.delete'){
              p.setProperty(draftKey_(id,'STATE'),'TRASHING');
              try{
                const f=Drive.Files.update({trashed:true},fileId,null,{fields:'id,trashed'});if(f.id!==fileId||f.trashed!==true||!draftMetadata_(p,id,current.revision,email,true))throw new Error('Removal not verified');
                p.setProperty(draftKey_(id,'STATE'),'TRASHED');return draftResult_('DELETED');
              }catch(err){p.setProperty(draftKey_(id,'STATE'),'FAILED_OR_UNKNOWN');return draftResult_('FAILED_OR_UNKNOWN');}
            }
            return draftResult_('INVALID_OPERATION');
          }catch(err){return draftResult_('UNVERIFIED');}
        }
        """;
}
