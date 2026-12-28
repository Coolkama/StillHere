internal static class RecipientAssets
{
    public static string Manifest => DraftAssets.Manifest;
    public static string Source => DraftAssets.Source
        .Replace("version:'0.0.5'", "version:'0.0.6'")
        .Replace("'draft.delete'].includes(req.operation)", "'draft.delete','recipient.status','recipient.create','recipient.read','recipient.confirm','recipient.update','recipient.preview','recipient.delete'].includes(req.operation)")
        .Replace("req.operation.startsWith('draft.')?dispatchDraft_(p,req):dispatchAttachment_(p,req)", "req.operation.startsWith('recipient.')?dispatchRecipient_(p,req):req.operation.startsWith('draft.')?dispatchDraft_(p,req):dispatchAttachment_(p,req)")
        + "\n" + RecipientSource;
    public const string RecipientSource = """
        const RECIPIENT_IDS=['I','G'];
        const RECIPIENTS={'alice@example.invalid':'Alice Example','bob@example.invalid':'Bob Example','charlie@example.invalid':'Charlie Example'};
        function recipientResult_(status,extra){return Object.assign({stage:'SH-014A',status},extra||{});}
        function recipientKey_(id,key){return 'SH014A_'+id+'_'+key;}
        function recipientName_(id){return 'SH-014A-message-'+id+'.json';}
        function normalRecipients_(addresses,id){
          if(!Array.isArray(addresses)||addresses.length!==(id==='I'?1:2))return null;
          const seen=new Set(),result=[];
          for(const address of addresses){if(typeof address!=='string'||address.length>100)return null;const email=address.trim().toLowerCase();if(!Object.prototype.hasOwnProperty.call(RECIPIENTS,email)||seen.has(email))return null;seen.add(email);result.push({name:RECIPIENTS[email],email});}
          return result;
        }
        function recipientFixture_(id,rev){
          if(id==='I'&&rev!==1||id==='G'&&(!Number.isInteger(rev)||rev<1||rev>5))throw new Error('Fixture revision not allowed');
          const recipients=normalRecipients_(id==='I'?['alice@example.invalid']:rev<=2?['alice@example.invalid','bob@example.invalid']:['alice@example.invalid','charlie@example.invalid'],id);
          const policy=id==='I'?{warningDays:3,graceDays:2}:rev===5?{warningDays:10,graceDays:4}:{warningDays:7,graceDays:3};
          return {id,revision:rev,kind:id==='I'?'individual':'group',recipients,subject:'StillHere synthetic message '+id,body:'Synthetic test content only.',policy,groupVisibilityConfirmed:id==='G'&&[2,4,5].includes(rev),status:'DRAFT',deliveryEnabled:false};
        }
        function recipientPrerequisites_(p,email){
          return p.getProperty('SH012_STATUS')==='SENT'&&p.getProperty('SH013_A_STATE')==='TRASHED'&&p.getProperty('SH013_B_STATE')==='TRASHED'&&draftStatus_(p,email,false).status==='PASS'&&readStatus_(p,email).status==='PASS';
        }
        function recipientMetadata_(p,id,rev,email,trashed){
          const fileId=p.getProperty(recipientKey_(id,'ID')),parent=p.getProperty('SH010_FOLDER_ID');
          if(!fileId||!parent||[parent,p.getProperty('SH010_FILE_ID'),p.getProperty('SH011_FILE_ID'),p.getProperty('SH011B_FILE_ID'),p.getProperty('SH013_A_ID'),p.getProperty('SH013_B_ID'),p.getProperty(recipientKey_(id==='I'?'G':'I','ID'))].includes(fileId))return false;
          const f=Drive.Files.get(fileId,{fields:'id,name,mimeType,ownedByMe,owners(me,emailAddress),parents,trashed,appProperties,size'});
          const ps=Drive.Permissions.list(fileId,{fields:'nextPageToken,permissions(type,role)',pageSize:100});const permissions=ps.permissions||[];
          return f.id===fileId&&f.name===recipientName_(id)&&f.mimeType==='application/json'&&Number(f.size)===JSON.stringify(recipientFixture_(id,rev)).length&&f.trashed===trashed&&f.ownedByMe===true&&
            f.owners&&f.owners.length===1&&f.owners[0].me===true&&(!f.owners[0].emailAddress||f.owners[0].emailAddress===email)&&f.parents&&f.parents.length===1&&f.parents[0]===parent&&
            f.appProperties&&f.appProperties.StillHereTest==='SH014A'&&f.appProperties.MessageId===id&&!ps.nextPageToken&&permissions.length===1&&permissions[0].type==='user'&&permissions[0].role==='owner';
        }
        function recipientRead_(p,id,rev,email){
          if(!recipientMetadata_(p,id,rev,email,false))throw new Error('Message metadata not verified');
          const r=UrlFetchApp.fetch('https://www.googleapis.com/drive/v3/files/'+encodeURIComponent(p.getProperty(recipientKey_(id,'ID')))+'?alt=media',{headers:{Authorization:'Bearer '+ScriptApp.getOAuthToken()},followRedirects:false,muteHttpExceptions:true});
          if(r.getResponseCode()!==200||r.getContentText()!==JSON.stringify(recipientFixture_(id,rev)))throw new Error('Message content not verified');
          return JSON.parse(r.getContentText());
        }
        function recipientSnapshot_(p,id,email){
          const state=p.getProperty(recipientKey_(id,'STATE'))||'EMPTY',rev=Number(p.getProperty(recipientKey_(id,'REV'))||0);
          if(state==='EMPTY')return {id,state,revision:0};
          if(state==='ACTIVE')return {id,state,revision:rev,message:recipientRead_(p,id,rev,email)};
          if(state==='TRASHED'&&recipientMetadata_(p,id,rev,email,true))return {id,state,revision:rev};
          throw new Error('Unverified message state');
        }
        function recipientStatus_(p,email){
          const a=RECIPIENT_IDS.map(id=>recipientSnapshot_(p,id,email));return recipientResult_(a.every(x=>x.state==='EMPTY')?'READY':a.every(x=>x.state==='TRASHED')?'PASS':'IN_PROGRESS',{originalStorageVerified:true,deliveryEnabled:false,items:a.map(x=>({id:x.id,state:x.state,revision:x.revision}))});
        }
        function recipientSave_(p,id,rev,email,create){
          const key=k=>recipientKey_(id,k);p.setProperty(key('STATE'),create?'CREATING':'UPDATING');
          try{
            const blob=Utilities.newBlob(JSON.stringify(recipientFixture_(id,rev)),'application/json',recipientName_(id));
            if(create){const f=Drive.Files.create({name:recipientName_(id),mimeType:'application/json',parents:[p.getProperty('SH010_FOLDER_ID')],appProperties:{StillHereTest:'SH014A',MessageId:id}},blob,{fields:'id',ignoreDefaultVisibility:true});if(!f.id)throw new Error('Missing ID');p.setProperty(key('ID'),f.id);}
            else {const target=p.getProperty(key('ID'));const f=Drive.Files.update({},target,blob,{fields:'id'});if(f.id!==target)throw new Error('Wrong update target');}
            const message=recipientRead_(p,id,rev,email);p.setProperties({[key('STATE')]:'ACTIVE',[key('REV')]:String(rev)});return recipientResult_(create?'CREATED':'UPDATED',{message});
          }catch(err){p.setProperty(key('STATE'),'FAILED_OR_UNKNOWN');return recipientResult_('FAILED_OR_UNKNOWN');}
        }
        function dispatchRecipient_(p,req){
          try{
            const email=Session.getEffectiveUser().getEmail();if(!email)return recipientResult_('BLOCKED_OWNER_IDENTITY');
            if(!recipientPrerequisites_(p,email))return recipientResult_('BLOCKED_PREREQUISITES');
            if(req.operation==='recipient.status')return req.payload==='{}'?recipientStatus_(p,email):recipientResult_('INVALID_PAYLOAD');
            let q;try{q=JSON.parse(req.payload);}catch(err){return recipientResult_('INVALID_PAYLOAD');}
            if(!q||Array.isArray(q)||!RECIPIENT_IDS.includes(q.id))return recipientResult_('INVALID_PAYLOAD');
            const id=q.id,keys=Object.keys(q).sort().join(',');
            if(req.operation==='recipient.read'||req.operation==='recipient.preview') {if(keys!=='id')return recipientResult_('INVALID_PAYLOAD');}
            else if(req.operation==='recipient.confirm'){if(keys!=='confirmed,expectedRevision,id'||q.confirmed!==true||!Number.isInteger(q.expectedRevision))return recipientResult_('INVALID_PAYLOAD');}
            else if(req.operation==='recipient.delete'){if(keys!=='expectedRevision,id'||!Number.isInteger(q.expectedRevision))return recipientResult_('INVALID_PAYLOAD');}
            else if(keys!=='addresses,expectedRevision,graceDays,id,warningDays'||!Number.isInteger(q.expectedRevision)||!Number.isInteger(q.warningDays)||!Number.isInteger(q.graceDays))return recipientResult_('INVALID_PAYLOAD');
            const current=recipientSnapshot_(p,id,email);
            if(req.operation==='recipient.read')return current.state==='ACTIVE'?recipientResult_('READ',{message:current.message}):recipientResult_(current.state==='TRASHED'?'DELETED':'NOT_FOUND');
            if(req.operation==='recipient.preview'){
              if(current.state!=='ACTIVE')return recipientResult_(current.state==='TRASHED'?'DELETED':'NOT_FOUND');
              const m=current.message;if(m.kind==='group'&&!m.groupVisibilityConfirmed)return recipientResult_('CONFIRM_VISIBILITY_REQUIRED');
              return recipientResult_('PREVIEW',{to:m.recipients.map(x=>x.email),oneSharedEmail:m.kind==='group',deliveryEnabled:false,policy:m.policy});
            }
            if(req.operation==='recipient.create'||req.operation==='recipient.update'){
              const recipients=normalRecipients_(q.addresses,id);if(!recipients)return recipientResult_('INVALID_RECIPIENTS');
              if(req.operation==='recipient.create'){
                if(current.state!=='EMPTY')return recipientResult_(current.state==='TRASHED'?'DELETED':'ALREADY_EXISTS');
                if(q.expectedRevision!==0)return recipientResult_('CONFLICT');
                const fixture=recipientFixture_(id,1);
                if(JSON.stringify(recipients)!==JSON.stringify(fixture.recipients)||q.warningDays!==fixture.policy.warningDays||q.graceDays!==fixture.policy.graceDays)return recipientResult_('INVALID_FIXTURE');
                return recipientSave_(p,id,1,email,true);
              }
              if(current.state!=='ACTIVE')return recipientResult_(current.state==='TRASHED'?'DELETED':'NOT_FOUND');
              if(q.expectedRevision!==current.revision)return recipientResult_('CONFLICT',{currentRevision:current.revision});
              if(id!=='G'||![2,4].includes(current.revision))return recipientResult_('INVALID_FIXTURE_TRANSITION');
              const fixture=recipientFixture_(id,current.revision+1);
              if(JSON.stringify(recipients)!==JSON.stringify(fixture.recipients)||q.warningDays!==fixture.policy.warningDays||q.graceDays!==fixture.policy.graceDays)return recipientResult_('INVALID_FIXTURE');
              return recipientSave_(p,id,current.revision+1,email,false);
            }
            if(current.state!=='ACTIVE')return recipientResult_(current.state==='TRASHED'?'DELETED':'NOT_FOUND');
            if(q.expectedRevision!==current.revision)return recipientResult_('CONFLICT',{currentRevision:current.revision});
            if(req.operation==='recipient.confirm'){
              if(id!=='G')return recipientResult_('NOT_GROUP');
              if(![1,3].includes(current.revision))return recipientResult_('ALREADY_CONFIRMED');
              const result=recipientSave_(p,id,current.revision+1,email,false);if(result.status==='UPDATED')result.status='CONFIRMED';return result;
            }
            if(req.operation==='recipient.delete'){
              const key=k=>recipientKey_(id,k);p.setProperty(key('STATE'),'TRASHING');
              try{const target=p.getProperty(key('ID'));const f=Drive.Files.update({trashed:true},target,null,{fields:'id,trashed'});if(f.id!==target||f.trashed!==true||!recipientMetadata_(p,id,current.revision,email,true))throw new Error('Removal not verified');p.setProperty(key('STATE'),'TRASHED');return recipientResult_('DELETED');}catch(err){p.setProperty(key('STATE'),'FAILED_OR_UNKNOWN');return recipientResult_('FAILED_OR_UNKNOWN');}
            }
            return recipientResult_('INVALID_OPERATION');
          }catch(err){return recipientResult_('UNVERIFIED');}
        }
        """;
}
