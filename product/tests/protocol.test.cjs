const fs=require('fs'),vm=require('vm'),crypto=require('crypto'),assert=require('assert/strict');
const dir=__dirname+'/../src/InMyAbsence.Android/Assets/';
const common=fs.readFileSync(dir+'Common.txt','utf8'),owner=fs.readFileSync(dir+'Owner.txt','utf8'),pub=fs.readFileSync(dir+'Public.txt','utf8');
const data=new Map(),files=new Map();let n=0,now=Date.now(),checks=0,active=true,triggerCount=0,privatePermissions=true,quota=99;
const p={getProperty:k=>data.get(k)||null,setProperty:(k,v)=>data.set(k,String(v)),setProperties:o=>Object.entries(o).forEach(([k,v])=>data.set(k,String(v))),deleteProperty:k=>data.delete(k)};
const email='owner@example.invalid',secret=crypto.randomBytes(32).toString('base64'),commit=crypto.createHash('sha256').update(secret).digest('base64'),deadline=now+7200000;
const sign=(s,k)=>crypto.createHmac('sha256',k).update(s).digest('base64');
const key=sign('IMA-1 device key v1',secret);
class Clock extends Date{static now(){return now;}}
function ctx(){return vm.createContext({Date:Clock,PropertiesService:{getScriptProperties:()=>p},Session:{getActiveUser:()=>({getEmail:()=>active?email:''}),getEffectiveUser:()=>({getEmail:()=>email})},
ScriptApp:{getProjectTriggers:()=>Array(triggerCount).fill({})},MailApp:{getRemainingDailyQuota:()=>quota},
Drive:{Files:{list:()=>({files:[]}),create:o=>{let id='test'+(++n);files.set(id,{...o,id,owners:[{me:true,emailAddress:email}],parents:o.parents||['root'],ownedByMe:true,trashed:false});return {id};},get:id=>files.get(id)},Permissions:{list:()=>({permissions:privatePermissions?[{type:'user',role:'owner'}]:[{type:'user',role:'owner'},{type:'anyone',role:'reader'}]})}},
Utilities:{Charset:{UTF_8:'UTF_8'},DigestAlgorithm:{SHA_256:'sha256'},computeHmacSha256Signature:(s,k)=>crypto.createHmac('sha256',k).update(s).digest(),base64Encode:v=>Buffer.from(v).toString('base64'),base64Decode:v=>Buffer.from(v,'base64'),computeDigest:(a,s)=>crypto.createHash(a).update(s).digest(),newBlob:()=>({})},
LockService:{getScriptLock:()=>({tryLock:()=>true,releaseLock:()=>{}})},ContentService:{MimeType:{JSON:'json'},createTextOutput:t=>({setMimeType:()=>JSON.parse(t)})}});}
const a=ctx(),b=ctx(),prefix='const ENROL_COMMITMENT='+JSON.stringify(commit)+';const ENROL_DEADLINE='+deadline+';\n';
vm.runInContext(prefix+common+'\n'+owner,a);vm.runInContext(prefix+common+'\n'+pub,b);
function eq(x,y){assert.equal(x,y);checks++;}
function nonce(){return crypto.randomBytes(16).toString('hex');}
function req(op='status',payload='{}',changes={}){const q={operation:op,timestamp:now,nonce:nonce(),payload,...changes};q.signature=sign([q.operation,q.timestamp,q.nonce,q.payload].join('\n'),key);return q;}
function post(q){return b.doPost({postData:{contents:JSON.stringify(q)}});}
function enrol(s=secret){return post({operation:'enrol',nonce:nonce(),secret:s});}
function unwrap(r){eq(r.signature,sign('response\n'+r.nonce+'\n'+r.payload,key));return JSON.parse(r.payload);}
function reject(r){eq(r.success,false);eq(r.error,'UNAUTHORIZED');}
eq(typeof b.finishSetup,'undefined');
reject(enrol());eq(n,0);eq(data.has('IMA1_KEY'),false);
active=false;eq(a.finishSetup().status,'RUNTIME_PERMISSION_OR_SERVICE_REQUIRED');active=true;eq(n,0);
triggerCount=1;eq(a.finishSetup().status,'RUNTIME_BLOCKED');triggerCount=0;
quota=0;eq(a.finishSetup().status,'RUNTIME_BLOCKED');quota=99;
eq(a.finishSetup().status,'RETURN_TO_APP');eq(n,2);eq(a.finishSetup().status,'RETURN_TO_APP');eq(n,2);
reject(enrol(crypto.randomBytes(32).toString('base64')));eq(data.has('IMA1_KEY'),false);
eq(unwrap(enrol()).status,'PAIRED');eq(data.get('IMA1_KEY'),key);eq(data.get('IMA1_ENROLLED'),'YES');eq([...data.values()].includes(secret),false);
eq(unwrap(enrol()).status,'ALREADY_PAIRED');eq(n,2);
const q=req();let connected=unwrap(post(q));eq(connected.storageVerified,true);eq(connected.approved,true);eq(connected.paired,true);
reject(post(q));reject(post({...req(),payload:'changed'}));reject(post(req('finishSetup')));reject(post(req('status','{}',{timestamp:now-300001})));reject(post({}));
privatePermissions=false;reject(post(req()));privatePermissions=true;
triggerCount=1;reject(post(req()));triggerCount=0;

const activity=(id,when,source)=>JSON.stringify({eventId:id,observedAt:when,source});
const id1=nonce(),id2=nonce(),id3=nonce();
eq(unwrap(post(req('armPreview'))).marker,'PENDING_SIMULATION');
const armed=unwrap(post(req('status'))).armedAt;
now+=1000;
const old=activity(id1,armed-1,'UNLOCK_CANDIDATE_PREVIEW');
let first=unwrap(post(req('previewActivity',old)));
eq(first.status,'ACCEPTED');eq(first.accepted,1);eq(first.cancellations,0);eq(first.marker,'PENDING_SIMULATION');
const good=activity(id2,now,'UNLOCK_CANDIDATE_PREVIEW');
let ack=unwrap(post(req('previewActivity',good)));
eq(ack.status,'ACCEPTED');eq(ack.eventId,id2);eq(ack.observedAt,now);eq(ack.lastReceipt,now);
eq(ack.marker,'CANCELLED_SIMULATION');eq(ack.cancellations,1);eq(ack.accepted,2);
let retry=unwrap(post(req('previewActivity',good)));
eq(retry.status,'ALREADY_ACCEPTED');eq(retry.accepted,2);eq(retry.cancellations,1);eq(retry.lastReceipt,now);
reject(post(req('previewActivity',activity(id2,now-1,'UNLOCK_CANDIDATE_PREVIEW'))));
reject(post(req('previewActivity',activity(id2,now,'MANUAL_PREVIEW'))));
reject(post(req('previewActivity',old)));
reject(post(req('previewActivity',activity(id3,now+1,'MANUAL_PREVIEW'))));
reject(post(req('previewActivity',activity(id3,now-86400001,'MANUAL_PREVIEW'))));
reject(post(req('previewActivity',activity(id3,now,'SCREEN_WAKE'))));
reject(post(req('previewActivity',JSON.stringify({eventId:id3,observedAt:now,source:'MANUAL_PREVIEW',extra:true}))));
reject(post(req('sendEmail')));reject(post(req('armPreview','{"real":true}')));
now+=1000;eq(unwrap(post(req('armPreview'))).marker,'PENDING_SIMULATION');
eq(unwrap(post(req('previewActivity',good))).marker,'PENDING_SIMULATION');
now+=1000;let manual=unwrap(post(req('previewActivity',activity(id3,now,'MANUAL_PREVIEW'))));
eq(manual.accepted,3);eq(manual.cancellations,2);eq(manual.marker,'CANCELLED_SIMULATION');
eq(manual.realDeliveryEnabled,false);eq(manual.realMonitoringEnabled,false);
privatePermissions=false;reject(post(req('previewActivity',activity(nonce(),now+1,'MANUAL_PREVIEW'))));privatePermissions=true;
now=deadline+1;reject(enrol());eq(unwrap(post(req())).status,'CONNECTED');
now=deadline-1;data.delete('IMA1_KEY');reject(enrol());eq(data.has('IMA1_KEY'),false);
data.set('IMA1_KEY',key);data.set('IMA1_REVOKED','YES');reject(enrol());reject(post(req()));
eq(a.finishSetup().status,'REVOKED');eq(n,2);
// Terminal closure migration: use the same property store and device key as an installed preview.
const terminal=ctx();let invalidations=0,deleteWorks=false,invalidateWorks=true;
terminal.ScriptApp.deleteTrigger=()=>{if(deleteWorks)triggerCount--;};
terminal.ScriptApp.invalidateAuth=()=>{invalidations++;if(!invalidateWorks)throw Error('simulated revoke failure');};
vm.runInContext(common+'\n'+fs.readFileSync(dir+'Close.txt','utf8'),terminal);
const stop=q=>terminal.doPost({postData:{contents:JSON.stringify(q)}});
data.delete('IMA1_REVOKED');data.set('IMA1_APPROVED','YES');data.set('IMA1_KEY',key);
let ledger=JSON.parse(data.get('IMA1_PREVIEW_LEDGER'));ledger.marker='PENDING_SIMULATION';data.set('IMA1_PREVIEW_LEDGER',JSON.stringify(ledger));
const cancels=ledger.cancellations;
reject(stop({}));reject(stop(req('status')));reject(stop(req('armPreview')));
reject(stop(req('revokeRuntime')));eq(invalidations,0);
reject(stop({...req('closeService'),signature:sign('wrong',key)}));
reject(stop(req('closeService','{}',{timestamp:now-300001})));
eq(data.has('IMA1_REVOKED'),false);
const ownerHash=data.get('IMA1_OWNER');data.set('IMA1_OWNER','wrong');
reject(stop(req('closeService')));eq(data.has('IMA1_REVOKED'),false);data.set('IMA1_OWNER',ownerHash);
triggerCount=2;
reject(stop(req('closeService'))); // Incomplete cleanup cannot receive a success receipt.
eq(data.get('IMA1_REVOKED'),'YES');eq(data.get('IMA1_APPROVED'),'NO');eq(data.has('IMA1_CLOSED'),false);
reject(post(req('status')));reject(enrol());eq(a.finishSetup().status,'REVOKED');
deleteWorks=true;
let closed=unwrap(stop(req('closeService')));eq(closed.status,'SERVICE_CLOSED');eq(closed.triggerCount,0);eq(closed.revoked,true);
eq(closed.marker,'CANCELLED_SIMULATION');eq(JSON.parse(data.get('IMA1_PREVIEW_LEDGER')).cancellations,cancels+1);
eq(closed.realDeliveryEnabled,false);eq(closed.realMonitoringEnabled,false);
eq(unwrap(stop(req('closeService'))).status,'SERVICE_CLOSED');eq(JSON.parse(data.get('IMA1_PREVIEW_LEDGER')).cancellations,cancels+1);
reject(stop(req('previewActivity',good)));reject(stop(req('armPreview')));
triggerCount=1;reject(stop(req('revokeRuntime')));eq(invalidations,0);triggerCount=0;
const revoked=unwrap(stop(req('revokeRuntime')));eq(revoked.status,'RUNTIME_REVOKED');eq(revoked.revoked,true);
eq(invalidations,1);eq(data.has('IMA1_KEY'),false);reject(stop(req('revokeRuntime')));reject(post(req('status')));
eq(data.get('IMA1_CLOSED'),'YES');eq(n,2); // No additional Drive resources; no fixture deleted.
// Simulate loss/failure of Google's runtime revocation. No success is fabricated.
data.set('IMA1_KEY',key);invalidateWorks=false;
reject(stop(req('revokeRuntime')));eq(invalidations,2);eq(data.has('IMA1_KEY'),false);eq(data.get('IMA1_CLOSED'),'YES');
console.log('PASS: '+checks+' mock owner approval, enrolment, storage, signed activity, exact receipt, idempotency, simulated cancellation, terminal shutdown, runtime revocation and refusal assertions.');

// Versioned workspace deployment: same account, original project/fixture and paired key.
// New data is an opaque binary envelope; storage uses only the existing drive.file scope.
const cloud=ctx();let cloudFile=null,created=0,updated=0,failAfterWrite=false,shareCloud=false,badChecksum=false;
const fid='testWorkspaceFile0001';
data.set('IMA1_KEY',key);data.delete('IMA1_REVOKED');data.delete('IMA1_CLOSED');data.set('IMA1_APPROVED','YES');data.set('IMA1_NONCES','{}');triggerCount=0;now=deadline-10000;
cloud.Drive.Files.generateIds=()=>({ids:[fid]});
const oldGet=cloud.Drive.Files.get;
cloud.Drive.Files.get=id=>id===fid?cloudFile:oldGet(id);
cloud.Drive.Files.list=()=>({files:cloudFile?[{id:fid}]:[]});
const oldPermissions=cloud.Drive.Permissions.list;
cloud.Drive.Permissions.list=id=>id===fid&&shareCloud?{permissions:[{type:'user',role:'owner'},{type:'anyone',role:'reader'}]}:oldPermissions(id);
cloud.Utilities.newBlob=(bytes,mime,name)=>({bytes:Buffer.from(bytes),mime,name});
cloud.Utilities.formatDate=(d,zone)=>new Intl.DateTimeFormat('en-CA',{timeZone:zone,year:'numeric',month:'2-digit',day:'2-digit'}).format(d);
function remoteFile(meta,blob){
  return {...meta,id:fid,owners:[{me:true,emailAddress:email}],ownedByMe:true,trashed:false,parents:cloudFile?.parents||meta.parents,
    size:String(blob.bytes.length),sha256Checksum:badChecksum?'0'.repeat(64):crypto.createHash('sha256').update(blob.bytes).digest('hex')};
}
cloud.Drive.Files.create=(meta,blob)=>{assert.equal(meta.id,fid);assert.equal(cloudFile,null);cloudFile=remoteFile(meta,blob);created++;if(failAfterWrite)throw Error('lost response');return {id:fid};};
cloud.Drive.Files.update=(meta,id,blob)=>{assert.equal(id,fid);cloudFile=remoteFile(meta,blob);updated++;if(failAfterWrite)throw Error('lost response');return {id:fid};};
vm.runInContext(prefix+common+'\n'+fs.readFileSync(dir+'PublicWorkspace.txt','utf8')+'\n'+fs.readFileSync(dir+'Workspace.txt','utf8')+'\n'+fs.readFileSync(dir+'Schedule.txt','utf8'),cloud);
const call=(op,payload='{}')=>cloud.doPost({postData:{contents:JSON.stringify(req(op,payload))}});
const payload=(rev,tag,bytes)=>JSON.stringify({expectedRevision:rev,tag,digest:crypto.createHash('sha256').update(bytes).digest('hex'),ciphertext:bytes.toString('base64')});
const one=crypto.randomBytes(96),two=crypto.randomBytes(128),three=crypto.randomBytes(88),tag1='a'.repeat(64),tag2='b'.repeat(64),tag3='c'.repeat(64);
eq(cloud.doGet().workspaceProtocol,1);eq(unwrap(call('workspaceStatus')).workspaceRevision,0);
reject(call('workspacePut',payload(0,tag1,Buffer.alloc(5))));eq(created,0);
reject(call('workspacePut',payload(0,tag1,one).replace(tag1,'wrong')));eq(created,0);
failAfterWrite=true;reject(call('workspacePut',payload(0,tag1,one)));eq(created,1);failAfterWrite=false;
let recovered=unwrap(call('workspaceStatus'));eq(recovered.workspaceRevision,1);eq(recovered.workspaceTag,tag1);eq(recovered.workspaceDigest,crypto.createHash('sha256').update(one).digest('hex'));
eq(unwrap(call('workspacePut',payload(0,tag1,one))).status,'WORKSPACE_SAVED');eq(created,1);
eq(unwrap(call('workspacePut',payload(0,tag2,two))).status,'WORKSPACE_CONFLICT');eq(updated,0);
shareCloud=true;reject(call('workspacePut',payload(1,tag2,two)));eq(updated,0);shareCloud=false;
eq(unwrap(call('workspacePut',payload(1,tag2,two))).workspaceRevision,2);eq(updated,1);
const goodFile=cloudFile;cloudFile={...goodFile,sha256Checksum:'0'.repeat(64)};reject(call('workspaceStatus'));cloudFile=goodFile;
const plan={action:'start',tag:tag2,zone:'UTC',plans:[{id:nonce(),warningDays:7,graceDays:3},{id:nonce(),warningDays:15,graceDays:6}]};
let sim=unwrap(call('schedulePreview',JSON.stringify(plan)));eq(sim.waiting,2);eq(sim.phase,'STARTED');
reject(call('schedulePreview',JSON.stringify({action:'grace',tag:tag2})));
sim=unwrap(call('schedulePreview',JSON.stringify({action:'warning',tag:tag2})));eq(sim.grace,2);
sim=unwrap(call('schedulePreview',JSON.stringify({action:'grace',tag:tag2})));eq(sim.eligible,2);eq(sim.realDeliveryEnabled,false);
eq(unwrap(call('schedulePreview',JSON.stringify({action:'grace',tag:tag2}))).eligible,2);
eq(unwrap(call('workspacePut',payload(2,tag3,three))).workspaceRevision,3);eq(updated,2);
eq(unwrap(call('schedulePreview',JSON.stringify({action:'status',tag:tag3}))).phase,'NOT_STARTED');
reject(call('schedulePreview',JSON.stringify({...plan,tag:tag2})));
eq(unwrap(call('schedulePreview',JSON.stringify({...plan,tag:tag3}))).waiting,2);
now+=1000;eq(unwrap(call('previewActivity',activity(nonce(),now,'MANUAL_PREVIEW'))).status,'ACCEPTED');
eq(unwrap(call('schedulePreview',JSON.stringify({action:'status',tag:tag3}))).phase,'NOT_STARTED');
reject(call('sendMail'));reject(call('activate'));eq(triggerCount,0);
console.log('PASS: '+checks+' total protocol assertions including cloud copy, lost receipt, CAS, privacy, checksum, release simulation and cancellation.');
// Integrated read/decrypt/actual provider-call path. Local node AES-GCM constructs
// the exact C# envelope; SJCL consumes it. Drive media and MailApp are mocked.
const delivery=ctx();let media=null,mail=[],failMailAt=0,badMedia=false,fetches=0;
const dKey=Buffer.from(key,'base64');
function derived(label){return crypto.createHmac('sha256',dKey).update(label).digest();}
function encryptWorkspace(env){
  const plain=Buffer.from(JSON.stringify(env)),iv=crypto.randomBytes(12),cipher=crypto.createCipheriv('aes-256-gcm',derived('IMA workspace encryption v1'),iv);
  cipher.setAAD(Buffer.from('IMA workspace v1'));const encrypted=Buffer.concat([cipher.update(plain),cipher.final()]);
  return {bytes:Buffer.concat([iv,cipher.getAuthTag(),encrypted]),tag:crypto.createHmac('sha256',derived('IMA workspace content tag v1')).update(plain).digest('hex')};
}
const testEnvelope={Version:1,Preferences:{Schedule:{WarningDays:7,GraceDays:3},WarningEmail:'owner@example.invalid',TimeZoneId:'UTC',ReviewAfterDays:30},
 Drafts:[{Id:crypto.randomUUID(),Revision:1,CreatedAt:now-1000,UpdatedAt:now-1000,Reviewed:true,
 Content:{Subject:'Fictional group',Body:'Fictional body',Recipients:[{Name:'Alice',Email:'alice@example.invalid'},{Name:'Bob',Email:'bob@example.invalid'}],
 CustomSchedule:{WarningDays:10,GraceDays:4},Attachments:[{Id:crypto.randomUUID(),Name:'test.txt',Bytes:Buffer.from('test attachment').toString('base64')}]}}]};
function setMedia(env,rev){
 const e=encryptWorkspace(env);media=e.bytes;
 cloudFile=remoteFile({name:'In My Absence encrypted workspace.ima',mimeType:'application/octet-stream',appProperties:{ImaWorkspace:'1',revision:String(rev),tag:e.tag,digest:crypto.createHash('sha256').update(media).digest('hex')}},{bytes:media});
 data.set('IMA1_WORKSPACE_ID',fid);data.set('IMA1_WORKSPACE_COMMITTED','YES');return e.tag;
}
const currentTag=setMedia(testEnvelope,4);
delivery.Drive.Files.get=id=>id===fid?cloudFile:oldGet(id);
delivery.Drive.Files.list=()=>({files:[{id:fid}]});
delivery.Utilities.newBlob=(bytes,mime,name)=>({bytes:Buffer.from(bytes),mime,name});
delivery.Utilities.formatDate=cloud.Utilities.formatDate;
delivery.ScriptApp.getOAuthToken=()=>'mock-google-token';
delivery.UrlFetchApp={fetch:(url,opts)=>{assert.equal(url,'https://www.googleapis.com/drive/v3/files/'+fid+'?alt=media');assert.equal(opts.followRedirects,false);fetches++;return{getResponseCode:()=>200,getBlob:()=>({getBytes:()=>badMedia?Buffer.alloc(media.length):media})};}};
delivery.MailApp.sendEmail=m=>{mail.push(m);if(failMailAt===mail.length)throw Error('ambiguous provider outcome');};
vm.runInContext(prefix+common+'\n'+fs.readFileSync(dir+'PublicDelivery.txt','utf8')+'\n'+fs.readFileSync(dir+'Workspace.txt','utf8')+'\n'+fs.readFileSync(dir+'Schedule.txt','utf8')+'\n'+fs.readFileSync(dir+'Sjcl.txt','utf8')+'\n'+fs.readFileSync(dir+'Delivery.txt','utf8'),delivery);
const dc=(op,payload='{}')=>delivery.doPost({postData:{contents:JSON.stringify(req(op,payload))}});
data.set('IMA1_NONCES','{}');
let ds=unwrap(dc('deliveryStatus'));eq(ds.readVerified,true);eq(ds.reviewedCount,1);eq(ds.testStatus,'NOT_RUN');eq(mail.length,0);
reject(dc('deliveryTest',JSON.stringify({confirm:'WRONG',tag:currentTag})));eq(mail.length,0);
badMedia=true;reject(dc('deliveryStatus'));eq(mail.length,0);badMedia=false;
const testRequest=JSON.stringify({confirm:'SEND_TEST_TO_ACCOUNT_OWNER',tag:currentTag});
ds=unwrap(dc('deliveryTest',testRequest));eq(ds.testStatus,'TEST_SENT');eq(ds.warningSent,true);eq(ds.reminderSent,true);eq(ds.messageSent,true);eq(mail.length,3);
eq(mail.every(m=>m.to===email),true);eq(mail[2].subject,'[In My Absence TEST] Fictional group');eq(mail[2].attachments[0].bytes.toString(),'test attachment');
eq(unwrap(dc('deliveryTest',testRequest)).testStatus,'TEST_SENT');eq(mail.length,3);eq(ds.realDeliveryEnabled,false);
const tag5=setMedia(testEnvelope,5);failMailAt=4;
ds=unwrap(dc('deliveryTest',JSON.stringify({confirm:'SEND_TEST_TO_ACCOUNT_OWNER',tag:tag5})));eq(ds.testStatus,'OUTCOME_UNKNOWN');eq(mail.length,4);
eq(unwrap(dc('deliveryTest',JSON.stringify({confirm:'SEND_TEST_TO_ACCOUNT_OWNER',tag:tag5}))).testStatus,'OUTCOME_UNKNOWN');eq(mail.length,4);
reject(dc('activateDelivery'));eq(triggerCount,0);
delivery.deliveryDailyTick({triggerUid:'fictional'});eq(mail.length,4);eq(triggerCount,0);
console.log('PASS: '+checks+' total protocol assertions including actual encrypted workspace decryption, owner-only test mail and uncertain-send fencing.');


// Consolidated setup and authenticated, non-sensitive failure diagnostics.
const integrated=ctx();let mediaCode=200,mediaThrows=false,integratedMail=[];
const integratedAssets=fs.readFileSync(dir+'Workspace.txt','utf8')+'\n'+fs.readFileSync(dir+'Schedule.txt','utf8')+'\n'+fs.readFileSync(dir+'Sjcl.txt','utf8')+'\n'+fs.readFileSync(dir+'DeliveryIntegrated.txt','utf8');
integrated.Drive.Files.get=id=>id===fid?cloudFile:oldGet(id);
integrated.Drive.Files.list=()=>({files:[{id:fid}]});
integrated.Utilities.newBlob=delivery.Utilities.newBlob;
integrated.Utilities.formatDate=delivery.Utilities.formatDate;
integrated.ScriptApp.getOAuthToken=()=>'mock-google-token';
integrated.UrlFetchApp={fetch:(url,options)=>{
  eq(url,'https://www.googleapis.com/drive/v3/files/'+fid+'?alt=media');eq(options.followRedirects,false);
  if(mediaThrows)throw Error('sensitive simulated provider message');
  return {getResponseCode:()=>mediaCode,getBlob:()=>({getBytes:()=>badMedia?Buffer.alloc(media.length):media})};
}};
integrated.MailApp.sendEmail=m=>integratedMail.push(m);
vm.runInContext(prefix+common+'\n'+fs.readFileSync(dir+'PublicIntegrated.txt','utf8')+'\n'+integratedAssets,integrated);
const ic=(op,payload='{}')=>integrated.doPost({postData:{contents:JSON.stringify(req(op,payload))}});
data.set('IMA1_NONCES','{}');
const integratedTag=setMedia(testEnvelope,6);
eq(unwrap(ic('workspaceStatus')).workspaceRevision,6);
mediaCode=403;
let ir=unwrap(ic('deliveryStatus'));eq(ir.status,'DELIVERY_NOT_READY');eq(ir.reason,'DELIVERY_MEDIA_HTTP_403');eq(ir.readVerified,false);
eq(unwrap(ic('workspaceStatus')).workspaceRevision,6);eq(integratedMail.length,0);
reject(ic('deliveryTest',JSON.stringify({confirm:'SEND_TEST_TO_ACCOUNT_OWNER',tag:integratedTag})));eq(integratedMail.length,0);
mediaCode=200;mediaThrows=true;
ir=unwrap(ic('deliveryStatus'));eq(ir.reason,'DELIVERY_FETCH_PERMISSION_OR_NETWORK');eq(JSON.stringify(ir).includes('sensitive simulated provider message'),false);
mediaThrows=false;badMedia=true;ir=unwrap(ic('deliveryStatus'));eq(ir.reason,'DELIVERY_READ_CHECKSUM');badMedia=false;
const invalid=JSON.parse(JSON.stringify(testEnvelope));invalid.Preferences.TimeZoneId=123;
setMedia(invalid,7);eq(unwrap(ic('deliveryStatus')).reason,'DELIVERY_SCHEMA');
const tag8=setMedia(testEnvelope,8);
ir=unwrap(ic('deliveryStatus'));eq(ir.status,'DELIVERY_STATUS');eq(ir.deliveryProtocol,2);eq(ir.readVerified,true);eq(ir.workspaceRevision,8);eq(ir.workspaceTag,tag8);
eq(unwrap(ic('deliveryTest',JSON.stringify({confirm:'SEND_TEST_TO_ACCOUNT_OWNER',tag:tag8}))).testStatus,'TEST_SENT');eq(integratedMail.length,3);
eq(integratedMail.every(m=>m.to===email),true);eq(integratedMail[2].attachments[0].bytes.toString(),'test attachment');
eq(unwrap(ic('deliveryTest',JSON.stringify({confirm:'SEND_TEST_TO_ACCOUNT_OWNER',tag:tag8}))).testStatus,'TEST_SENT');eq(integratedMail.length,3);
reject(ic('activateDelivery'));eq(triggerCount,0);
integrated.deliveryDailyTick({triggerUid:'fictional'});eq(integratedMail.length,3);

// A new installation has the full runtime approval before creating the
// private test folder; an already-approved account requires no new scope.
data.clear();files.clear();n=0;
const firstOwner=ctx();let grant=false;
firstOwner.ScriptApp.AuthMode={FULL:'FULL'};
firstOwner.ScriptApp.AuthorizationStatus={REQUIRED:'REQUIRED'};
firstOwner.ScriptApp.getAuthorizationInfo=()=>({getAuthorizationStatus:()=>grant?'NOT_REQUIRED':'REQUIRED',getAuthorizationUrl:()=>'https://accounts.google.com/mock-consent'});
firstOwner.ScriptApp.getOAuthToken=()=>'mock-google-token';
firstOwner.Drive.Files.create=(o,blob)=>{const id='testFileIdentifier'+(++n);files.set(id,{...o,id,owners:[{me:true,emailAddress:email}],parents:o.parents||['root'],ownedByMe:true,trashed:false,bytes:blob?.getBytes()});return {id};};
firstOwner.Utilities.newBlob=(s,mime,name)=>({getBytes:()=>Buffer.from(s),mime,name});
firstOwner.UrlFetchApp={fetch:(url,opts)=>{
  eq(opts.followRedirects,false);
  eq(url,'https://www.googleapis.com/drive/v3/files/'+data.get('IMA1_FILE')+'?alt=media');
  return {getResponseCode:()=>200,getBlob:()=>({getBytes:()=>files.get(data.get('IMA1_FILE')).bytes})};
}};
vm.runInContext(prefix+common+'\n'+fs.readFileSync(dir+'OwnerIntegrated.txt','utf8')+'\n'+integratedAssets,firstOwner);
now=deadline-1000;active=true;quota=99;
eq(firstOwner.finishIntegratedSetup().status,'ACCOUNT_ACCESS_REQUIRED');eq(n,0);
grant=true;eq(firstOwner.finishIntegratedSetup().status,'RETURN_TO_APP');eq(n,2);
eq(firstOwner.finishIntegratedSetup().status,'RETURN_TO_APP');eq(n,2);
eq(typeof integrated.finishIntegratedSetup,'undefined');
eq(data.get('IMA1_APPROVED'),'YES');eq(data.has('IMA1_KEY'),false);
// New public endpoint is the same full revision, ready for pairing and encrypted workspace upload.
integrated.Drive.Files.list=()=>({files:[]});
eq(unwrap(integrated.doPost({postData:{contents:JSON.stringify({operation:'enrol',nonce:nonce(),secret})}})).status,'PAIRED');
eq(unwrap(ic('workspaceStatus')).workspaceRevision,0);
eq(unwrap(ic('deliveryStatus')).reason,'DELIVERY_WORKSPACE_REQUIRED');
cloudFile=null;
integrated.Drive.Files.generateIds=()=>({ids:[fid]});
integrated.Drive.Files.list=()=>({files:cloudFile?[{id:fid}]:[]});
integrated.Drive.Files.create=(meta,blob)=>{cloudFile=remoteFile(meta,blob);media=blob.bytes;return {id:fid};};
const blank=encryptWorkspace({Version:1,Drafts:[],Preferences:{Schedule:{WarningDays:7,GraceDays:3},WarningEmail:'',TimeZoneId:'UTC',ReviewAfterDays:0}});
const uploaded=unwrap(ic('workspacePut',payload(0,blank.tag,blank.bytes)));
eq(uploaded.status,'WORKSPACE_SAVED');eq(uploaded.workspaceRevision,1);
const initialRead=unwrap(ic('deliveryStatus'));eq(initialRead.readVerified,true);eq(initialRead.reviewedCount,0);eq(initialRead.workspaceTag,blank.tag);
eq(initialRead.realActivationAvailable,false);eq(triggerCount,0);
console.log('PASS: '+checks+' total protocol assertions including first-install full consent, independent encrypted storage, signed redacted failure codes and owner-only send.');


// Preview 15: Drive classified the exact legacy encrypted .ima name as audio.
// Preserve the old immutable sources; only the new revision accepts this known
// historical classification, still requiring exact ownership, checksum and CAS.
const repair=ctx();
repair.Drive.Files.get=id=>id===fid?cloudFile:oldGet(id);
repair.Drive.Files.list=()=>({files:cloudFile?[{id:fid}]:[]});
repair.Drive.Files.generateIds=()=>({ids:[fid]});
repair.Utilities.newBlob=cloud.Utilities.newBlob;
repair.Utilities.formatDate=cloud.Utilities.formatDate;
repair.ScriptApp.getOAuthToken=()=>'mock-google-token';
repair.UrlFetchApp=integrated.UrlFetchApp;
repair.MailApp.sendEmail=()=>{throw Error('unexpected mail');};
repair.Drive.Permissions.list=cloud.Drive.Permissions.list;
let repairedWrites=0;
repair.Drive.Files.create=(meta,blob)=>{eq(meta.id,fid);eq(meta.name,'In My Absence encrypted workspace.bin');eq(blob.name,meta.name);eq(meta.mimeType,'application/octet-stream');cloudFile=remoteFile(meta,blob);media=blob.bytes;repairedWrites++;return {id:fid};};
repair.Drive.Files.update=(meta,id,blob)=>{eq(id,fid);eq(meta.name,'In My Absence encrypted workspace.bin');eq(blob.name,meta.name);eq(meta.mimeType,'application/octet-stream');cloudFile=remoteFile(meta,blob);media=blob.bytes;repairedWrites++;return {id:fid};};
vm.runInContext(prefix+common+'\n'+fs.readFileSync(dir+'PublicRepair.txt','utf8')+'\n'+fs.readFileSync(dir+'WorkspaceRepair.txt','utf8')+'\n'+fs.readFileSync(dir+'Schedule.txt','utf8')+'\n'+fs.readFileSync(dir+'Sjcl.txt','utf8')+'\n'+fs.readFileSync(dir+'DeliveryIntegrated.txt','utf8'),repair);
const rc=(op,payload='{}')=>repair.doPost({postData:{contents:JSON.stringify(req(op,payload))}});
data.set('IMA1_NONCES','{}');
const originalFile=cloudFile;
cloudFile={...originalFile,mimeType:'audio/mp4a-latm'};
reject(ic('workspaceStatus'));
let repaired=unwrap(rc('workspaceStatus'));eq(repaired.workspaceRevision,1);eq(repaired.workspaceTag,blank.tag);eq(repaired.workspaceDigest,crypto.createHash('sha256').update(blank.bytes).digest('hex'));
eq(unwrap(rc('workspacePut',payload(0,blank.tag,blank.bytes))).status,'WORKSPACE_SAVED');eq(repairedWrites,0);
eq(unwrap(rc('deliveryStatus')).readVerified,true);
const legacy=cloudFile;
cloudFile={...legacy,mimeType:'text/plain'};eq(unwrap(rc('workspaceStatus')).reason,'WORKSPACE_FILE_TYPE');
cloudFile={...legacy,name:'In My Absence encrypted workspace.bin'};eq(unwrap(rc('workspaceStatus')).reason,'WORKSPACE_FILE_TYPE');
cloudFile={...legacy,sha256Checksum:'0'.repeat(64)};eq(unwrap(rc('workspaceStatus')).reason,'WORKSPACE_UNVERIFIED');
cloudFile={...legacy,ownedByMe:false};eq(unwrap(rc('workspaceStatus')).reason,'WORKSPACE_UNVERIFIED');
cloudFile={...legacy,parents:['wrong-folder']};eq(unwrap(rc('workspaceStatus')).reason,'WORKSPACE_UNVERIFIED');
cloudFile=legacy;shareCloud=true;eq(unwrap(rc('workspaceStatus')).reason,'WORKSPACE_UNVERIFIED');shareCloud=false;
const badReq=req('workspaceStatus');badReq.signature='A'.repeat(43)+'=';
reject(repair.doPost({postData:{contents:JSON.stringify(badReq)}}));
const revised=encryptWorkspace(testEnvelope);
eq(unwrap(rc('workspacePut',payload(1,revised.tag,revised.bytes))).workspaceRevision,2);eq(repairedWrites,1);
eq(cloudFile.name,'In My Absence encrypted workspace.bin');eq(cloudFile.id,fid);
eq(unwrap(rc('deliveryStatus')).workspaceTag,revised.tag);
eq(unwrap(rc('deliveryStatus')).readVerified,true);
eq(triggerCount,0);
reject(rc('activateDelivery'));
// Clean installation: full permission before enrolment, generic binary file from
// the first encrypted write, no migration or additional approval step.
data.clear();files.clear();n=0;cloudFile=null;grant=false;
eq(firstOwner.finishIntegratedSetup().status,'ACCOUNT_ACCESS_REQUIRED');eq(n,0);
grant=true;eq(firstOwner.finishIntegratedSetup().status,'RETURN_TO_APP');eq(n,2);
eq(unwrap(repair.doPost({postData:{contents:JSON.stringify({operation:'enrol',nonce:nonce(),secret})}})).status,'PAIRED');
eq(unwrap(rc('workspaceStatus')).workspaceRevision,0);
eq(unwrap(rc('workspacePut',payload(0,blank.tag,blank.bytes))).workspaceRevision,1);
eq(cloudFile.name,'In My Absence encrypted workspace.bin');eq(cloudFile.mimeType,'application/octet-stream');
eq(unwrap(rc('deliveryStatus')).readVerified,true);eq(unwrap(rc('deliveryStatus')).realActivationAvailable,false);
eq(triggerCount,0);
console.log('PASS: '+checks+' total protocol assertions including exact legacy MIME recovery, tamper rejection, generic binary write, and clean-install integrated setup.');

// Composer public revision 5 preserves the old verified identity/source and
// receives a larger encrypted workspace. Real delivery remains hard-disabled.
const composer=ctx(),composerMail=[];
composer.Drive=repair.Drive;composer.Utilities=repair.Utilities;composer.UrlFetchApp=repair.UrlFetchApp;
composer.ScriptApp.getOAuthToken=repair.ScriptApp.getOAuthToken;
composer.MailApp.sendEmail=m=>composerMail.push(m);
vm.runInContext(prefix+common+'\n'+fs.readFileSync(dir+'PublicComposer.txt','utf8')+'\n'+fs.readFileSync(dir+'WorkspaceComposer.txt','utf8')+'\n'+fs.readFileSync(dir+'Schedule.txt','utf8')+'\n'+fs.readFileSync(dir+'Sjcl.txt','utf8')+'\n'+fs.readFileSync(dir+'DeliveryComposer.txt','utf8'),composer);
const cc=(op,payload='{}')=>composer.doPost({postData:{contents:JSON.stringify(req(op,payload))}});
data.set('IMA1_NONCES','{}');
eq(unwrap(cc('workspaceStatus')).workspaceRevision,1);
eq(unwrap(cc('deliveryStatus')).readVerified,true);
eq(composer.deliveryFormat_('<script> & ok', [{Kind:'B',Start:0,Length:8}]).html,'<strong>&lt;script&gt;</strong> &amp; ok');
assert.throws(()=>composer.deliveryFormat_('test',[{Kind:'L',Start:0,Length:4,Url:'javascript:alert(1)'}]),/DELIVERY_FORMAT_SCHEMA/);checks++;
assert.throws(()=>composer.deliveryFormat_('😀',[{Kind:'B',Start:0,Length:1}]),/DELIVERY_FORMAT_SCHEMA/);checks++;
assert.throws(()=>composer.deliveryFormat_('test',[{Kind:'L',Start:0,Length:3,Url:'https://x.invalid'},{Kind:'L',Start:1,Length:3,Url:'https://y.invalid'}]),/DELIVERY_FORMAT_SCHEMA/);checks++;
const formattedEnvelope=JSON.parse(JSON.stringify(testEnvelope));
formattedEnvelope.Drafts[0].Content.Body='Hello & <world>\nVisit here';
formattedEnvelope.Drafts[0].Content.Formatting=[{Kind:'B',Start:0,Length:5},{Kind:'I',Start:8,Length:7},{Kind:'U',Start:16,Length:5},{Kind:'L',Start:22,Length:4,Url:'https://example.invalid/?a=1&b=2'}];
formattedEnvelope.Drafts[0].GroupConfirmed=true;
formattedEnvelope.Drafts[0].LastReviewedAt=now;
const opaqueBytes=Buffer.alloc(10*1024*1024,0xa5);opaqueBytes[0]=0;opaqueBytes[opaqueBytes.length-1]=0x7f;
formattedEnvelope.Drafts[0].Content.Attachments=[{Id:crypto.randomUUID(),Name:'opaque.test',Bytes:opaqueBytes.toString('base64')}];
const larger=encryptWorkspace(formattedEnvelope);
eq(larger.bytes.length>6000000,true);eq(larger.bytes.length<18000000,true);
eq(unwrap(cc('workspacePut',payload(1,larger.tag,larger.bytes))).workspaceRevision,2);
eq(cloudFile.id,fid);eq(cloudFile.name,'In My Absence encrypted workspace.bin');
const delivered=unwrap(cc('deliveryTest',JSON.stringify({confirm:'SEND_TEST_TO_ACCOUNT_OWNER',tag:larger.tag})));
eq(delivered.testStatus,'TEST_SENT');eq(delivered.realDeliveryEnabled,false);eq(delivered.realMonitoringEnabled,false);eq(composerMail.length,3);
const message=composerMail[2];
eq(message.to,email);eq(message.attachments[0].name,'opaque.test');eq(message.attachments[0].bytes.length,opaqueBytes.length);
eq(crypto.createHash('sha256').update(message.attachments[0].bytes).digest('hex'),crypto.createHash('sha256').update(opaqueBytes).digest('hex'));
eq(message.htmlBody.includes('<strong>Hello</strong> &amp; <em>&lt;world&gt;</em>'),true);
eq(message.htmlBody.includes('<a href="https://example.invalid/?a=1&amp;b=2">here</a>'),true);
eq(message.body.includes('https://example.invalid/?a=1&b=2'),true);
eq(triggerCount,0);reject(cc('activateDelivery'));
// Size rejection after decryption: isolate schema validation without another
// expensive encryption pass or any send. The real near-capacity decrypt was above.
const realDecrypt=composer.deliveryDecrypt_;
const over=JSON.parse(JSON.stringify(testEnvelope));
over.Drafts[0].Content.Attachments=[{Id:crypto.randomUUID(),Name:'oversize.bin',Bytes:Buffer.alloc(10*1024*1024+1).toString('base64')}];
composer.deliveryDecrypt_=()=>over;
eq(unwrap(cc('deliveryStatus')).reason,'DELIVERY_ATTACHMENT_SIZE');
over.Drafts[0].Content.Attachments=[5*1024*1024,5*1024*1024+1].map(size=>({Id:crypto.randomUUID(),Name:'file.bin',Bytes:Buffer.alloc(size).toString('base64')}));
eq(unwrap(cc('deliveryStatus')).reason,'DELIVERY_ATTACHMENT_TOTAL');
composer.deliveryDecrypt_=realDecrypt;
eq(composerMail.length,3);
console.log('PASS: '+checks+' protocol assertions including a 10 MiB encrypted attachment upload, decrypt, byte-for-byte owner-only mail, safe HTML and plain fallback.');

// Revision 6 replaces rich delivery with plain text, including legacy Preview 18
// links. The revision 5 source remains immutable for upgrade verification.
const plainComposer=ctx(),plainMail=[];
plainComposer.Drive=repair.Drive;plainComposer.Utilities=repair.Utilities;plainComposer.UrlFetchApp=repair.UrlFetchApp;
plainComposer.ScriptApp.getOAuthToken=repair.ScriptApp.getOAuthToken;
plainComposer.MailApp.sendEmail=m=>plainMail.push(m);
vm.runInContext(prefix+common+'\n'+fs.readFileSync(dir+'PublicComposer.txt','utf8')+'\n'+fs.readFileSync(dir+'WorkspaceComposer.txt','utf8')+'\n'+fs.readFileSync(dir+'Schedule.txt','utf8')+'\n'+fs.readFileSync(dir+'Sjcl.txt','utf8')+'\n'+fs.readFileSync(dir+'DeliveryPlain.txt','utf8'),plainComposer);
const pc=(op,payload='{}')=>plainComposer.doPost({postData:{contents:JSON.stringify(req(op,payload))}});
eq(plainComposer.deliveryPlain_('<b>literal</b>\nLine 2',null),'<b>literal</b>\nLine 2');
eq(plainComposer.deliveryPlain_('Hello', [{Kind:'B',Start:0,Length:5}]),'Hello');
eq(plainComposer.deliveryPlain_('Visit here',[{Kind:'L',Start:6,Length:4,Url:'https://example.invalid/?a=1&b=2'}]),'Visit here\n\nLinks:\nhttps://example.invalid/?a=1&b=2');
assert.throws(()=>plainComposer.deliveryPlain_('test',[{Kind:'L',Start:0,Length:4,Url:'javascript:alert(1)'}]),/DELIVERY_FORMAT_SCHEMA/);checks++;
eq(unwrap(pc('workspaceStatus')).workspaceRevision,2);
eq(unwrap(pc('deliveryStatus')).readVerified,true);
eq(unwrap(pc('deliveryTest',JSON.stringify({confirm:'SEND_TEST_TO_ACCOUNT_OWNER',tag:larger.tag}))).testStatus,'TEST_SENT');
eq(plainMail.length,0); // previous receipt is preserved, never replayed
// A changed test workspace has its own explicit owner-only test.
const legacySmall=JSON.parse(JSON.stringify(formattedEnvelope));
const sample=Buffer.from([0,1,127,255]);
legacySmall.Drafts[0].Content.Attachments[0].Bytes=sample.toString('base64');
const legacyEncrypted=encryptWorkspace(legacySmall);
eq(unwrap(pc('workspacePut',payload(2,legacyEncrypted.tag,legacyEncrypted.bytes))).workspaceRevision,3);
const plainResult=unwrap(pc('deliveryTest',JSON.stringify({confirm:'SEND_TEST_TO_ACCOUNT_OWNER',tag:legacyEncrypted.tag})));
eq(plainResult.testStatus,'TEST_SENT');eq(plainResult.realDeliveryEnabled,false);eq(plainResult.realMonitoringEnabled,false);
eq(plainMail.length,3);eq(plainMail.every(m=>!Object.hasOwn(m,'htmlBody')),true);
eq(plainMail[2].to,email);eq(plainMail[2].body.endsWith('Hello & <world>\nVisit here\n\nLinks:\nhttps://example.invalid/?a=1&b=2'),true);
eq(Buffer.from(plainMail[2].attachments[0].bytes).equals(sample),true);
eq(triggerCount,0);reject(pc('activateDelivery'));
console.log('PASS: '+checks+' protocol assertions including revision 6 plain text, legacy links and receipts, and unchanged attachment bytes.');
