const assert=require('node:assert/strict'),vm=require('node:vm'),crypto=require('node:crypto'),cp=require('node:child_process'),path=require('node:path');
const source=cp.execFileSync('dotnet',[path.join(__dirname,'bin','Debug','net9.0','StillHere.ProvisioningTest.dll'),'dump-monitoring-test-source'],{encoding:'utf8'});
assert.ok(!/\b(?:MailApp|GmailApp|DriveApp|UrlFetchApp|Drive\.Files)\b/.test(source));
function setup(opts={}){
  const state={SH012_STATUS:'SENT',SH014A_I_STATE:'TRASHED',SH014A_G_STATE:'TRASHED'},email='owner@example.invalid';
  let effective=email,active=email,now=Date.parse('2026-12-28T21:00:05Z'),triggers=[],nextId=0,failDelete=!!opts.failDelete,failCreate=!!opts.failCreate;
  class MockDate extends Date{constructor(...args){super(...(args.length?args:[now]));}static now(){return now;}}
  function create(name){const t={getHandlerFunction:()=>name,getUniqueId:()=>String(++nextId)};const id=t.getUniqueId();t.getUniqueId=()=>id;triggers.push(t);return t;}
  if(opts.unrelated)create('unrelated_handler');
  const builder=name=>{let clock,zone,hour;return {timeBased(){return this;},atHour(n){hour=n;return this;},everyDays(n){assert.equal(n,1);clock='daily';return this;},inTimezone(z){zone=z;return this;},everyMinutes(n){assert.equal(n,1);clock='minute';return this;},create(){if(clock==='daily'){assert.equal(zone,'Europe/London');assert.equal(hour,12);}else assert.equal(clock,'minute');const t=create(name);if(failCreate&&clock==='minute')throw Error('ambiguous creation');return t;}};};
  const p={getProperty:k=>state[k]??null,setProperty:(k,v)=>state[k]=v};
  const formatDate=(d,zone,pattern)=>{assert.equal(pattern,'yyyy-MM-dd');const parts=new Intl.DateTimeFormat('en-CA',{timeZone:zone,year:'numeric',month:'2-digit',day:'2-digit'}).formatToParts(d);const part=t=>parts.find(p=>p.type===t).value;return `${part('year')}-${part('month')}-${part('day')}`;};
  const ctx=vm.createContext({Date:MockDate,Session:{getActiveUser:()=>({getEmail:()=>active}),getEffectiveUser:()=>({getEmail:()=>effective})},PropertiesService:{getScriptProperties:()=>p},LockService:{getScriptLock:()=>({waitLock(){},releaseLock(){}})},Utilities:{formatDate,DigestAlgorithm:{SHA_256:'SHA_256'},Charset:{UTF_8:'UTF_8'},computeDigest:(_,v)=>crypto.createHash('sha256').update(v).digest(),base64Encode:b=>Buffer.from(b).toString('base64')},ScriptApp:{getProjectTriggers:()=>triggers.slice(),newTrigger:builder,deleteTrigger(t){if(failDelete)throw Error('delete failed');triggers=triggers.filter(x=>x!==t);}}});vm.runInContext(source,ctx);
  return {state,call:(f,...args)=>ctx[f](...args),status:()=>ctx.getMonitoringStatus(),start:()=>ctx.startMonitoringProbe(),cancel:()=>ctx.cancelMonitoringProbe(),advance:(ms=60000)=>now+=ms,tick(id=triggers[0]?.getUniqueId()){ctx.sh015RecurringProbe_({triggerUid:id});},get count(){return triggers.length;},set effective(v){effective=v;},set active(v){active=v;},set failDelete(v){failDelete=v;},set failCreate(v){failCreate=v;}};
}
{
 const t=setup(),initial=t.status();assert.equal(initial.calendarTests.passed,22);assert.equal(initial.calendarTests.total,22);assert.equal(initial.status,'READY');assert.equal(t.count,0);assert.equal(t.start().status,'ARMED');assert.equal(t.status().dailyRegistrationVerified,true);assert.equal(t.count,1);assert.equal(t.start().status,'ARMED');assert.equal(t.count,1);t.tick('wrong');assert.equal(t.status().successfulTicks,0);t.advance();t.tick();t.tick();assert.equal(t.status().successfulTicks,1);t.advance();t.tick();assert.equal(t.status().successfulTicks,2);t.advance();t.tick();const r=t.status();assert.equal(r.status,'PASS');assert.equal(r.successfulTicks,3);assert.equal(r.testTriggers,0);assert.equal(r.totalTriggers,0);assert.equal(r.deliveryEnabled,false);assert.equal(r.realMonitoringEnabled,false);assert.equal(t.start().status,'PASS');
}
{const t=setup();t.start();t.advance();t.tick();assert.equal(t.cancel().status,'CANCELLED');assert.equal(t.count,0);t.tick();assert.equal(t.status().successfulTicks,1);}
{const t=setup({unrelated:true});assert.equal(t.start().status,'BLOCKED_EXISTING_TRIGGERS');assert.equal(t.count,1);}
{const t=setup();t.state.SH014A_G_STATE='ACTIVE';assert.equal(t.start().status,'BLOCKED_PREREQUISITES');assert.equal(t.count,0);}
{const t=setup();t.start();t.effective='wrong@example.invalid';t.tick();t.effective='owner@example.invalid';assert.equal(t.status().status,'FAILED_OWNER_CHECK');assert.equal(t.count,0);}
{const t=setup();t.active='wrong@example.invalid';assert.throws(()=>t.start(),/Owner context/);assert.equal(t.count,0);}
{const t=setup();t.start();t.advance(16*60000);t.tick();assert.equal(t.status().status,'FAILED_EXPIRED_OR_PREREQUISITES');assert.equal(t.count,0);}
{const t=setup({failCreate:true});assert.equal(t.start().status,'FAILED_OR_UNKNOWN');assert.equal(t.count,0);assert.equal(t.start().status,'FAILED_OR_UNKNOWN');}
{const t=setup();t.start();t.advance();t.tick();t.advance();t.tick();t.failDelete=true;t.advance();t.tick();assert.equal(t.status().status,'CLEANUP_REQUIRED');assert.equal(t.count,1);t.failDelete=false;assert.equal(t.cancel().status,'CANCELLED');assert.equal(t.count,0);}
{const t=setup({failDelete:true});assert.equal(t.start().status,'CLEANUP_REQUIRED');assert.equal(t.count,1);t.failDelete=false;assert.equal(t.cancel().status,'CANCELLED');assert.equal(t.count,0);}
console.log('PASS: 22 calendar assertions, ten mocked trigger/state scenarios, no mail/Drive/HTTP APIs in compiled SH-015 source.');

