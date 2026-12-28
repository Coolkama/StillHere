// Offline tests of the actual SH-010 Apps Script source with mocked Google services.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const source = fs.readFileSync(path.join(__dirname, 'StorageAssets.cs'), 'utf8').match(/public const string Source = """\r?\n([\s\S]*?)\r?\n\s*""";/)[1];
function setup(options = {}) {
  const state = { SH009_PAIR_SECRET: 'mock-only', SH009E2_STATUS: 'SENT' };
  const properties = { getProperty: k => state[k] ?? null, setProperty: (k,v) => state[k] = v, setProperties: kv => Object.assign(state,kv) };
  const files = new Map();
  let creates = 0;
  const ctx = vm.createContext({
    Session: {getActiveUser:()=>({getEmail:()=>options.wrongOwner?'other@example.invalid':'owner@example.invalid'}),getEffectiveUser:()=>({getEmail:()=> 'owner@example.invalid'})},
    PropertiesService: {getScriptProperties:()=>properties},
    LockService: {getScriptLock:()=>({tryLock:()=>true,releaseLock:()=>{}})},
    Utilities: {newBlob:(text,type,name)=>({text,type,name})},
    Drive: {
      Files: {
        list:()=>{if(options.noDrive)throw Error('Drive API is disabled');return {files:[]};},
        create:(metadata,blob,params)=>{
          assert.equal(params.ignoreDefaultVisibility,true);
          const id = String(++creates);
          if(creates===2 && options.ambiguousFile)throw Error('network failure');
          if(creates===2)assert.equal(blob.text,'StillHere SH-010 dummy storage test\n');
          files.set(id,{...metadata,id,ownedByMe:true,owners:[{me:true,emailAddress:'owner@example.invalid'}],parents:metadata.parents || ['root'],trashed:false});
          return {id};
        },
        get:id=>files.get(id)
      },
      Permissions: {list:id=>({permissions: options.sharedFolder && id==='1' ? [{type:'user',role:'owner'},{type:'anyone',role:'reader'}] : [{type:'user',role:'owner'}]})}
    }
  });
  vm.runInContext(source,ctx);
  return {ctx,state,files,creates:()=>creates,run:fn=>vm.runInContext(fn+'()',ctx)};
}
{
  const t=setup();
  assert.equal(t.run('getStorageStatus').status,'READY');
  assert.equal(t.creates(),0);
  const result=t.run('createTestStorage');
  assert.equal(result.status,'PASS');
  assert.equal(result.folder.onlyOwner,true);
  assert.equal(result.file.expectedParent,true);
  assert.equal(t.creates(),2);
  assert.equal(t.run('getStorageStatus').status,'PASS');
  assert.equal(t.run('createTestStorage').status,'PASS');
  assert.equal(t.creates(),2);
  t.files.get('2').parents=['other'];
  assert.equal(t.run('getStorageStatus').status,'UNVERIFIED');
}
{
  const t=setup({noDrive:true});
  assert.equal(t.run('getStorageStatus').error,'DRIVE_API_NOT_ENABLED');
  assert.equal(t.run('createTestStorage').status,'BLOCKED_DRIVE');
  assert.equal(t.creates(),0);
}
{
  const t=setup({sharedFolder:true});
  assert.equal(t.run('createTestStorage').error,'FOLDER_PRIVACY_NOT_VERIFIED');
  assert.equal(t.creates(),1);
  assert.equal(t.run('createTestStorage').status,'FAILED_OR_UNKNOWN');
  assert.equal(t.creates(),1);
}
{
  const t=setup({ambiguousFile:true});
  assert.equal(t.run('createTestStorage').status,'FAILED_OR_UNKNOWN');
  assert.equal(t.run('createTestStorage').status,'FAILED_OR_UNKNOWN');
  assert.equal(t.creates(),2);
}
{
  const t=setup({wrongOwner:true});
  assert.throws(()=>t.run('createTestStorage'),/Owner identity unavailable/);
  assert.equal(t.creates(),0);
}
{
  const t=setup();delete t.state.SH009_PAIR_SECRET;
  assert.equal(t.run('createTestStorage').status,'BLOCKED_PREREQUISITES');
  assert.equal(t.creates(),0);
}
console.log('PASS: six offline SH-010 scenarios (happy path, missing API, shared folder, ambiguous create, wrong owner, missing prerequisites).');
