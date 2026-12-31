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
