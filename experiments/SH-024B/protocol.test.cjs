const fs=require('fs'),vm=require('vm'),crypto=require('crypto'),assert=require('assert/strict');
const dir=__dirname+'/RuntimeProbe.Android/Assets/';
const common=fs.readFileSync(dir+'Common.txt','utf8'),owner=fs.readFileSync(dir+'Owner.txt','utf8'),pub=fs.readFileSync(dir+'Public.txt','utf8');
const data=new Map(),files=new Map();let n=0,now=Date.now(),checks=0,active=true,triggerCount=0;
const p={getProperty:k=>data.get(k)||null,setProperty:(k,v)=>data.set(k,String(v)),setProperties:o=>Object.entries(o).forEach(([k,v])=>data.set(k,String(v))),deleteProperty:k=>data.delete(k)};
const email='owner@example.invalid', key=crypto.randomBytes(32).toString('base64');
const sign=(s,k=key)=>crypto.createHmac('sha256',k).update(s).digest('base64');
class Clock extends Date{static now(){return now;}}
function ctx(){return vm.createContext({Date:Clock,PropertiesService:{getScriptProperties:()=>p},Session:{getActiveUser:()=>({getEmail:()=>active?email:''}),getEffectiveUser:()=>({getEmail:()=>email})},
ScriptApp:{getProjectTriggers:()=>Array(triggerCount).fill({})},MailApp:{getRemainingDailyQuota:()=>99},
Drive:{Files:{list:()=>({files:[]}),create:o=>{let id='test'+(++n);files.set(id,{...o,id,owners:[{me:true,emailAddress:email}],parents:o.parents||['root'],ownedByMe:true,trashed:false});return {id};},get:id=>files.get(id)},Permissions:{list:()=>({permissions:[{type:'user',role:'owner'}]})}},
Utilities:{Charset:{UTF_8:'UTF_8'},DigestAlgorithm:{SHA_256:'sha256'},computeHmacSha256Signature:(s,k)=>crypto.createHmac('sha256',k).update(s).digest(),base64Encode:v=>Buffer.from(v).toString('base64'),base64Decode:v=>Buffer.from(v,'base64'),computeDigest:(a,s)=>crypto.createHash(a).update(s).digest(),newBlob:()=>({})},
LockService:{getScriptLock:()=>({tryLock:()=>true,releaseLock:()=>{}})},ContentService:{MimeType:{JSON:'json'},createTextOutput:t=>({setMimeType:()=>JSON.parse(t)})}});}
const a=ctx(),b=ctx();vm.runInContext(common+'\n'+owner,a);vm.runInContext(common+'\n'+pub,b);
function eq(x,y){assert.equal(x,y);checks++;}
function req(op,payload,changes={}){const q={operation:op,timestamp:now,nonce:crypto.randomBytes(16).toString('hex'),payload, ...changes};q.signature=sign([q.operation,q.timestamp,q.nonce,q.payload].join('\n'));return q;}
function post(q){return b.doPost({postData:{contents:JSON.stringify(q)}});}
function unwrap(r){eq(r.signature,sign('response\n'+r.nonce+'\n'+r.payload));return JSON.parse(r.payload);}
function rejected(r){eq(r.success,false);eq(r.error,'UNAUTHORIZED');}
eq(a.getStatus().status,'READY_FOR_STORAGE');
active=false;eq(a.getStatus().status,'RUNTIME_PERMISSION_OR_SERVICE_REQUIRED');active=true;
eq(a.createStorage().storageVerified,true);eq(n,2);eq(a.createStorage().status,'READY_TO_PAIR');eq(n,2);
eq(a.pairPhone('invalid').status,'INVALID_PAIRING_INPUT');eq(a.pairPhone(key).status,'PAIRED');
eq(a.pairPhone(crypto.randomBytes(32).toString('base64')).status,'PAIRED');
eq(typeof b.pairPhone,'undefined');eq(typeof b.createStorage,'undefined');eq(typeof b.armMarker,'undefined');eq(typeof b.revokePhone,'undefined');
let q=req('status','{}');eq(unwrap(post(q)).storageVerified,true);rejected(post(q));
rejected(post({...req('status','{}'),payload:'changed'}));rejected(post(req('arm','{}')));rejected(post(req('status','{}',{timestamp:now-300001})));rejected(post({}));
eq(a.armMarker().marker,'ARMED');const before=now-1000;
const payload=(id,t,source='SYNTHETIC_MANUAL')=>JSON.stringify({eventId:id,observedAt:t,source});
const one='1'.repeat(32),two='2'.repeat(32);eq(unwrap(post(req('activity',payload(one,before)))).marker,'ARMED');
now+=1000;let second=payload(two,now);let result=unwrap(post(req('activity',second)));eq(result.marker,'CANCELLED');eq(result.accepted,2);eq(result.cancellations,1);
result=unwrap(post(req('activity',second)));eq(result.status,'ALREADY_ACCEPTED');eq(result.accepted,2);eq(result.cancellations,1);
rejected(post(req('activity',payload(two,now-1))));rejected(post(req('activity',payload('3'.repeat(32),now-1))));rejected(post(req('activity',payload('3'.repeat(32),now+1))));rejected(post(req('activity',payload('3'.repeat(32),now,'AUTOMATIC'))));
triggerCount=1;eq(unwrap(post(req('status','{}'))).status,'STORAGE_OR_RUNTIME_BLOCKED');triggerCount=0;
eq(a.revokePhone().status,'REVOKED');rejected(post(req('status','{}')));
eq(a.pairPhone(key).status,'REVOKED');eq(n,2);
console.log('PASS: '+checks+' synthetic storage, owner fence, HMAC, replay, event timestamp, idempotence, inert cancellation, trigger fence and revocation assertions.');
