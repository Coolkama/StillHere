internal static class StorageAssets
{
    public const string Manifest = """
        {
          "timeZone": "Europe/London",
          "exceptionLogging": "STACKDRIVER",
          "runtimeVersion": "V8",
          "dependencies": { "enabledAdvancedServices": [ { "userSymbol": "Drive", "serviceId": "drive", "version": "v3" } ] },
          "oauthScopes": [ "https://www.googleapis.com/auth/drive.file", "https://www.googleapis.com/auth/userinfo.email" ],
          "webapp": { "access": "MYSELF", "executeAs": "USER_ACCESSING" }
        }
        """;

    public const string Source = """
        const PREFIX = 'SH010_';
        const FOLDER_NAME = 'StillHere SH-010 Test Storage';
        const FILE_NAME = 'SH-010-test.txt';
        const FOLDER_TYPE = 'application/vnd.google-apps.folder';
        function requireOwner_() {
          const active = Session.getActiveUser().getEmail();
          const effective = Session.getEffectiveUser().getEmail();
          if (!active || active !== effective) throw new Error('Owner identity unavailable.');
          return active;
        }
        function doGet() {
          requireOwner_();
          return HtmlService.createHtmlOutputFromFile('Setup').setTitle('StillHere private storage test');
        }
        function errorCode_(err) {
          // Do not expose raw Drive errors, account details, URLs, or file IDs.
          const m = String(err && err.message || '').toLowerCase();
          if (m.includes('has not been used') || m.includes('disabled') || m.includes('not enabled')) return 'DRIVE_API_NOT_ENABLED';
          if (m.includes('scope') || m.includes('permission') || m.includes('authoriz') || m.includes('access denied')) return 'DRIVE_PERMISSION_OR_SCOPE';
          if (typeof Drive === 'undefined') return 'DRIVE_SERVICE_UNAVAILABLE';
          return 'DRIVE_REQUEST_FAILED';
        }
        function status_(state, extra) {
          return Object.assign({stage:'SH-010', status:state}, extra || {});
        }
        function inspect_(id, expectedName, expectedType, parent, email) {
          const f = Drive.Files.get(id, {fields:'id,name,mimeType,ownedByMe,owners(me,emailAddress),parents,trashed'});
          const permissions = Drive.Permissions.list(id, {fields:'nextPageToken,permissions(type,role)',pageSize:100});
          const ps = permissions.permissions || [];
          const ownerMatches = f.owners && f.owners.length === 1 && f.owners[0].me === true &&
            (!f.owners[0].emailAddress || f.owners[0].emailAddress === email);
          const result = {
            ownedByMe:f.ownedByMe === true,
            ownerMatches:ownerMatches === true,
            onlyOwner:!permissions.nextPageToken && ps.length === 1 && ps[0].type === 'user' && ps[0].role === 'owner',
            permissionCount:ps.length,
            expectedName:f.name === expectedName,
            expectedType:f.mimeType === expectedType,
            expectedParent:parent === null ? Array.isArray(f.parents) && f.parents.length === 1 :
              Array.isArray(f.parents) && f.parents.length === 1 && f.parents[0] === parent,
            notTrashed:f.trashed === false
          };
          result.verified = result.ownedByMe && result.ownerMatches && result.onlyOwner && result.expectedName &&
            result.expectedType && result.expectedParent && result.notTrashed;
          return result;
        }
        function readStatus_(p, email) {
          const state = p.getProperty(PREFIX+'STATUS');
          if (!p.getProperty('SH009_PAIR_SECRET') || p.getProperty('SH009E2_STATUS') !== 'SENT')
            return status_('BLOCKED_PREREQUISITES');
          if (!state) {
            // Read-only check of access before enabling the create button; restrict the query to test-marked files.
            try {
              Drive.Files.list({q:"trashed = false and appProperties has { key='StillHereTest' and value='SH010' }",fields:'files(id),nextPageToken',pageSize:1});
              return status_('READY', {ownerIdentityAvailable:true, driveAccess:true});
            } catch (err) { return status_('BLOCKED_DRIVE', {error:errorCode_(err)}); }
          }
          if (state !== 'CREATED') return status_(state, {phase:p.getProperty(PREFIX+'PHASE') || 'UNKNOWN', error:p.getProperty(PREFIX+'ERROR') || null});
          try {
            const folderId = p.getProperty(PREFIX+'FOLDER_ID');
            const fileId = p.getProperty(PREFIX+'FILE_ID');
            if (!folderId || !fileId) return status_('UNVERIFIED', {error:'MISSING_RECORD'});
            const folder = inspect_(folderId, FOLDER_NAME, FOLDER_TYPE, null, email);
            const file = inspect_(fileId, FILE_NAME, 'text/plain', folderId, email);
            return status_(folder.verified && file.verified ? 'PASS' : 'UNVERIFIED', {folderName:FOLDER_NAME, fileName:FILE_NAME, folder, file});
          } catch (err) { return status_('UNVERIFIED', {error:errorCode_(err)}); }
        }
        function getStorageStatus() {
          const email = requireOwner_();
          return readStatus_(PropertiesService.getScriptProperties(), email);
        }
        function createTestStorage() {
          const email = requireOwner_();
          const lock = LockService.getScriptLock();
          if (!lock.tryLock(10000)) return status_('BUSY');
          try {
            const p = PropertiesService.getScriptProperties();
            const current = readStatus_(p, email);
            if (current.status !== 'READY') return current;
            // Persist an attempt marker before any creation. Never retry an ambiguous write automatically.
            p.setProperties({SH010_STATUS:'CREATING', SH010_PHASE:'CREATE_FOLDER'});
            try {
              const folder = Drive.Files.create({name:FOLDER_NAME, mimeType:FOLDER_TYPE, appProperties:{StillHereTest:'SH010'}}, null,
                {fields:'id', ignoreDefaultVisibility:true});
              if (!folder.id) throw new Error('Folder ID missing');
              p.setProperties({SH010_FOLDER_ID:folder.id, SH010_PHASE:'VERIFY_FOLDER'});
              if (!inspect_(folder.id, FOLDER_NAME, FOLDER_TYPE, null, email).verified) {
                p.setProperties({SH010_STATUS:'FAILED_OR_UNKNOWN', SH010_ERROR:'FOLDER_PRIVACY_NOT_VERIFIED'});
                return readStatus_(p, email);
              }
              p.setProperty(PREFIX+'PHASE', 'CREATE_FILE');
              const blob = Utilities.newBlob('StillHere SH-010 dummy storage test\n', 'text/plain', FILE_NAME);
              const file = Drive.Files.create({name:FILE_NAME, mimeType:'text/plain', parents:[folder.id], appProperties:{StillHereTest:'SH010'}}, blob,
                {fields:'id', ignoreDefaultVisibility:true});
              if (!file.id) throw new Error('File ID missing');
              p.setProperties({SH010_FILE_ID:file.id, SH010_PHASE:'VERIFY_FILE'});
              p.setProperty(PREFIX+'STATUS', 'CREATED');
              return readStatus_(p, email);
            } catch (err) {
              p.setProperties({SH010_STATUS:'FAILED_OR_UNKNOWN', SH010_ERROR:errorCode_(err)});
              return readStatus_(p, email);
            }
          } finally { lock.releaseLock(); }
        }
        """;

    public const string Html = """
        <!doctype html><html><head><base target="_top"><meta name="viewport" content="width=device-width,initial-scale=1">
        <style>body{font:16px system-ui;background:#101923;color:#e8eff5;margin:0;padding:24px}main{max-width:660px;background:#192633;border:1px solid #385164;border-radius:16px;padding:24px;margin:30px auto}h1{font-size:25px;margin-top:0}p{line-height:1.5}button{font:inherit;padding:12px;border-radius:8px;border:1px solid #6a9bb0;background:#225468;color:white;margin:4px 4px 4px 0}button:disabled{opacity:.45}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:#0d1520;padding:16px;border-radius:8px}</style></head>
        <body><main><h1>StillHere — private storage test</h1><p>Create one folder and one harmless text file in your own Google Drive. The test checks ownership and sharing permissions. It uses no personal content and does not send email or start monitoring.</p>
        <button id="create" disabled>Create test storage</button><button id="status">Check status</button><pre id="result" role="status">Checking access…</pre></main>
        <script>
        const el=id=>document.getElementById(id);
        function busy(){el('create').disabled=true;el('status').disabled=true;el('result').textContent='Checking…';}
        function show(r){el('result').textContent=JSON.stringify(r,null,2);el('create').disabled=r.status!=='READY';el('status').disabled=false;}
        function failed(){el('result').textContent='Request failed or its outcome is uncertain. Check status; do not create another folder manually.';el('create').disabled=true;el('status').disabled=false;}
        function check(){busy();google.script.run.withSuccessHandler(show).withFailureHandler(failed).getStorageStatus();}
        el('status').onclick=check;
        el('create').onclick=()=>{busy();google.script.run.withSuccessHandler(show).withFailureHandler(failed).createTestStorage();};
        check();
        </script></body></html>
        """;
}
