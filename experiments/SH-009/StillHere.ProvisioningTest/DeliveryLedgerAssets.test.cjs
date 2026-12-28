const assert=require('node:assert/strict'),vm=require('node:vm'),crypto=require('node:crypto'),cp=require('node:child_process'),path=require('node:path');
const source=cp.execFileSync('dotnet',[path.join(__dirname,'bin','Debug','net9.0','StillHere.ProvisioningTest.dll'),'dump-delivery-ledger-source'],{encoding:'utf8'});
assert.ok(!/\b(?:MailApp|GmailApp|DriveApp|UrlFetchApp|Drive\.Files|newTrigger)\b/.test(source));
const owner='owner@example.invalid',ownerHash=crypto.createHash('sha256').update(owner).digest('base64');
function initial(){return {SH015_RECURRENCE_RUN:JSON.stringify({status:'PASS',cleanupVerified:true,dailyRegistrationVerified:true,dailyRemovalIndependentlyVerified:true,ticks:['1','2','3'],ownerHash})};}
function setup(state=initial(),opts={}){
  let held=false,writes=0,active=opts.active||owner,effective=opts.effective||owner,blocked=!!opts.busy;
  const p={getProperty:k=>Object.prototype.hasOwnProperty.call(state,k)?state[k]:null,setProperty(k,v){assert.equal(held,true,'mutation without script lock');writes++;if(opts.failBefore&&opts.failBefore(k,v))throw Error('injected write refused');state[k]=String(v);if(opts.failAfter&&opts.failAfter(k,v))throw Error('injected ambiguous write');}};
  const context=vm.createContext({Session:{getActiveUser:()=>({getEmail:()=>active}),getEffectiveUser:()=>({getEmail:()=>effective})},PropertiesService:{getScriptProperties:()=>p},LockService:{getScriptLock:()=>({tryLock(){if(blocked||held)return false;held=true;return true;},releaseLock(){assert.equal(held,true);held=false;}})},Utilities:{DigestAlgorithm:{SHA_256:'SHA_256'},Charset:{UTF_8:'UTF_8'},computeDigest:(_,v)=>crypto.createHash('sha256').update(v).digest(),base64Encode:b=>Buffer.from(b).toString('base64')},ScriptApp:{getProjectTriggers:()=>Array(opts.triggers||0).fill({})}});vm.runInContext(source,context);
  return {state,status:()=>context.getDeliveryLedgerStatus(),stage:()=>context.stageDeliveryLedger(),verify:()=>context.verifyDeliveryLedger(),get writes(){return writes;}};
}
const summary=r=>JSON.parse(JSON.stringify(r.cases)).map(c=>[c.id,c.state,c.attempts,c.simulatedReceipts]);
const staged=[['NORMAL','SENT',1,1],['BEFORE_CALL','SENDING',1,0],['AFTER_CALL','SENDING',1,1],['AMBIGUOUS_CALL','UNKNOWN',1,1],['PRECHECK','PRECHECK_FAILED',0,0]];
const final=[...staged.slice(0,4),['PRECHECK','SENT',1,1]];
{
  const t=setup();assert.equal(t.status().status,'READY');assert.equal(t.writes,0);assert.equal(t.verify().status,'READY');assert.equal(t.writes,0);
  const s=t.stage();assert.equal(s.status,'STAGED');assert.deepEqual(summary(s),staged);assert.equal(s.simulatedReceiptTotal,3);assert.equal(s.realDeliveryEnabled,false);assert.equal(s.totalTriggers,0);
  const writes=t.writes;assert.equal(t.stage().status,'STAGED');assert.equal(t.writes,writes);
  // Recreate script VM — the second phase has no memory of the first VM, only durable properties.
  const restart=setup(t.state);assert.equal(restart.status().status,'STAGED');assert.equal(restart.writes,0);const r=restart.verify();assert.equal(r.status,'PASS');assert.equal(r.freshExecutionVerified,true);assert.equal(r.precheckRetryVerified,true);assert.equal(r.duplicateRefusals,3);assert.equal(r.uncertainRefusals,6);assert.deepEqual(summary(r),final);assert.equal(r.simulatedReceiptTotal,4);
  const again=setup(t.state);assert.equal(again.verify().status,'PASS');assert.equal(again.stage().status,'PASS');assert.equal(again.writes,0);assert.deepEqual(summary(again.status()),final);
}
{const t=setup(initial(),{busy:true});assert.equal(t.stage().status,'BUSY');assert.equal(t.verify().status,'BUSY');assert.equal(t.writes,0);}
{const t=setup(initial(),{triggers:1});assert.equal(t.stage().status,'BLOCKED_PREREQUISITES');assert.equal(t.writes,0);}
{const t=setup(initial(),{active:'different@example.invalid'});assert.throws(()=>t.stage(),/Owner context/);assert.equal(t.writes,0);}
{const state=initial();state.SH015_RECURRENCE_RUN=JSON.stringify({status:'ARMED'});const t=setup(state);assert.equal(t.stage().status,'BLOCKED_PREREQUISITES');assert.equal(t.writes,0);}
{const t=setup(initial(),{failBefore:(k,v)=>k==='SH016_LEDGER_NORMAL'&&JSON.parse(v).state==='SENDING'});assert.equal(t.stage().status,'FAILED_OR_UNKNOWN');assert.equal(t.state.SH016_SIMULATED_RECEIPTS_NORMAL,undefined);const r=setup(t.state);assert.equal(r.stage().status,'FAILED_OR_UNKNOWN');assert.equal(r.writes,0);}
{const t=setup(initial(),{failAfter:(k,v)=>k==='SH016_LEDGER_NORMAL'&&JSON.parse(v).state==='SENDING'});assert.equal(t.stage().status,'FAILED_OR_UNKNOWN');assert.equal(t.state.SH016_SIMULATED_RECEIPTS_NORMAL,undefined);assert.equal(JSON.parse(t.state.SH016_LEDGER_NORMAL).state,'SENDING');assert.equal(setup(t.state).verify().status,'FAILED_OR_UNKNOWN');}
{const t=setup(initial(),{failAfter:k=>k==='SH016_SIMULATED_RECEIPTS_NORMAL'});assert.equal(t.stage().status,'FAILED_OR_UNKNOWN');assert.equal(t.state.SH016_SIMULATED_RECEIPTS_NORMAL,'1');assert.equal(JSON.parse(t.state.SH016_LEDGER_NORMAL).state,'UNKNOWN');const r=setup(t.state);assert.equal(r.verify().status,'FAILED_OR_UNKNOWN');assert.equal(r.writes,0);}
{const t=setup(initial(),{failAfter:(k,v)=>k==='SH016_LEDGER_NORMAL'&&JSON.parse(v).state==='SENT'});assert.equal(t.stage().status,'FAILED_OR_UNKNOWN');assert.equal(t.state.SH016_SIMULATED_RECEIPTS_NORMAL,'1');assert.equal(JSON.parse(t.state.SH016_LEDGER_NORMAL).state,'SENT');assert.equal(setup(t.state).stage().status,'FAILED_OR_UNKNOWN');}
{const t=setup();t.stage();t.state.SH016_SIMULATED_RECEIPTS_AFTER_CALL='2';const r=setup(t.state);assert.equal(r.verify().status,'BLOCKED_UNVERIFIED_STATE');assert.equal(r.writes,0);}
{const state=initial();state.SH016_SIMULATED_RECEIPTS_BEFORE_CALL='1';const t=setup(state);assert.equal(t.stage().status,'BLOCKED_UNVERIFIED_STATE');assert.equal(t.writes,0);}
{const t=setup();t.stage();const r=setup(t.state,{active:'other@example.invalid',effective:'other@example.invalid'});assert.equal(r.verify().status,'BLOCKED_OWNER');assert.equal(r.writes,0);}
console.log('PASS: twelve mock ledger scenarios (fresh VM persistence, marker-before-side-effect, before/after/provider faults, preflight retry, duplicates, ambiguous property writes, lock contention, owner/trigger/prerequisite/corruption guards); no real transport APIs.');

