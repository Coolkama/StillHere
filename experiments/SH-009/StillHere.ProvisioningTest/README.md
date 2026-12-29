# SH-009B/C/D/E1/E2/E3/F1 — C# provisioning experiment

This local .NET 9 console utility uses ASP.NET Core only for the ephemeral loopback OAuth callback. No NuGet packages, developer server, service account or paid infrastructure.

## Prerequisites

- Google Cloud project with Apps Script API enabled.
- External OAuth consent configuration in Testing, your account added as a test user.
- Two sensitive scopes declared: `script.projects` and `script.deployments`.
- A downloaded **Desktop app** OAuth client JSON file, kept out of the source tree.
- Account-level Apps Script API access enabled.
- .NET 9 SDK and desktop browser.

## Run

From this directory:

```powershell
dotnet run
```

When asked, provide the path to the credentials JSON (not the contents). Approve only the requested scopes on the genuine Google consent screen. Type `CREATE` only when ready to create a new, blank test project. No existing project is modified.

Verify that an Apps Script project with the generated title appears in the account's Apps Script dashboard. SH-009B creates the blank project only. The private project ID and title are recorded locally in `%LOCALAPPDATA%\StillHere\ProvisioningTest\sh009-state.json`; the program refuses to create another project while that file exists. Do not put that file in Git or paste its contents into a chat.

### SH-009C — upload and deploy

After SH-009B succeeds:

```powershell
dotnet run -- deploy
```

The tool obtains fresh OAuth consent and verifies the recorded project's title, ID and blank source before allowing mutation. Type `DEPLOY` only if you want to expose the harmless public health endpoint. It uploads a manifest and `doGet`, creates a version and deployment, verifies the returned web app configuration, and calls the `/exec` endpoint without credentials or cookies. No email, trigger or personal data is involved. The deployment identifier and URL are recorded only in local app data, not stdout or Git. If any operation is ambiguous or fails, inspect the remote project before deciding how to resume; an attempt marker prevents duplicate deployments or versions.

### SH-009D — upgrade the same deployment

After SH-009C succeeds:

```powershell
dotnet run -- upgrade
```

The client verifies the existing test project, unmodified source and original deployment. Type `UPGRADE` to upload health JSON version 0.0.2, create a new immutable script version and update the existing deployment in place. The test verifies that the deployment identifier, public endpoint URL and permissions are unchanged and that an anonymous GET to the original URL returns the new version. No new deployment is created. An attempt marker prevents blind retries after a partial or ambiguous result.

### SH-009E1 — owner-only runtime consent

After SH-009D succeeds:

```powershell
dotnet run -- runtime
```

Type `RUNTIME` after the existing project and deployment are verified. The tool stages an immutable version containing a runtime permission check, then attempts a **separate** web deployment configured `MYSELF` / `USER_ACCESSING`. No existing public web deployment is updated. It checks that anonymous access does not return JSON and that the original public endpoint still returns 0.0.2. It opens the private setup URL in the owner's browser; the owner may need to grant script runtime permissions to check their identity, email quota and installed triggers. No email or trigger is created. Report only the resulting JSON status or error text, without the address bar, personal account details or credentials. A local attempt marker prevents duplicate deployments. If API creation or browser consent is blocked, inspect the owner-only deployment and use a documented manual editor fallback rather than exposing an unrestricted privileged endpoint.

### SH-009E2 — owner-only one-off test

After the browser returned successful E1 identity, mail-quota and trigger-access checks:

```powershell
dotnet run -- timer
```

Type `TIMER` to upload the test page and handler, create a new version and upgrade the existing **private** setup deployment. The public health deployment stays on 0.0.2. The private page only schedules a one-off owner-addressed dummy email when the owner explicitly presses its schedule button. It checks the owner identity and quota, prevents multiple attempts, and allows cancelling an armed trigger. The handler requires its matching trigger UID and owner identity, persists a sending marker before the mail call and attempts cleanup even on failure; it does not promise exactly-once delivery. Do not change HEAD while the trigger is pending. Close the page if desired and wait for the inbox delivery. Reopen the owner-only page or check status to verify `SENT` and zero test triggers. If send outcome is uncertain, do not automatically retry.

### SH-009E3 — one-time pairing and authenticated ping

Only after SH-009E2 reports `SENT` and zero test triggers:

```powershell
dotnet run -- pair
```

The tool verifies both test deployments and source, then requests confirmation with `PAIR`. The owner-only page checks completed timer state and absence of triggers before enabling a single pairing. Click **Generate pairing key**, select the displayed key and copy it directly into the waiting console's hidden prompt. Do not screenshot, log, share, or paste it into chat. The browser generates 32 random bytes using Web Crypto; the private Apps Script page stores the Base64 text in script properties and reveals it only to the owner's browser that generated it. The local console stores a current-user Windows DPAPI encrypted copy. This is a manual transfer for the prototype; production Android secure storage, pairing recovery/revocation and a low-friction transfer remain open.

After key entry, the tool creates a separate public version containing only a harmless HMAC-authenticated ping and upgrades the existing public deployment in place. It tests valid ping, identical replay, payload/nonce tampering and missing authentication using no Google credentials or cookies. The owner-only pairing deployment remains versioned and separate. No new trigger, email, or message CRUD is introduced. If the result is ambiguous, do not blindly retry; inspect the local and remote records.

### SH-009F1 — normal device operation without OAuth

After SH-009E3 passed, run the following as a completely new process, without supplying a Google credentials file:

```powershell
dotnet run -- ping
```

The command reads only the local endpoint record and current-user DPAPI-protected pairing key, creates a fresh signed ping with a new nonce, and uses no Google OAuth credentials, access token, cookie or browser. This demonstrates the separation between provisioning/management access and normal device authentication. It does not prove long-term token or account-grant independence; further revocation, recovery and cleanup tests remain necessary.

### SH-010 - private Drive storage

After the fresh-process SH-009F1 ping has passed:

```powershell
dotnet run -- storage
```

The first run uses the existing management OAuth flow, checks the recorded isolated project, exact authenticated-ping source and both versioned deployments, and asks for `STORAGE` before changing anything. It upgrades only the existing owner-only setup deployment using Drive API v3 advanced service and the narrow `drive.file` plus `userinfo.email` scopes. It verifies the original public deployment ID, version, access and health JSON before and after. No public storage route, new deployment, email, or trigger is introduced.

Review Google's new runtime consent request. The private page checks owner identity and Drive access without creating anything. Only when it reports `READY`, click **Create test storage**. It creates one dummy folder and one text file in it, records the IDs in server-side script properties, and checks both ownership and permission lists. Any unexpected sharing blocks the next write. It will not retry an ambiguous creation. `PASS` means both objects are owned by the executing owner, have only an owner permission, and their expected metadata is verified. Check status again, and independently verify the folder and file in My Drive and that sharing is restricted. Leave the dummy folder for SH-011; no removal of existing user files is performed. Re-running `storage` after successful deployment opens the recorded setup page without client OAuth or deployment changes.

If permission or Drive service access cannot be established, stop and inspect; do not broaden to whole-Drive access or blindly retry. Report the status JSON without account information, raw IDs or URLs. The actual Drive integration requires a live test; `node StorageAssets.test.cjs` exercises the script logic against mocked Google services only.

### SH-011A - private attachment round-trip

After SH-010 live folder/file creation passed:

```powershell
dotnet run -- attachment
```

The tool verifies the exact SH-010 HEAD, both deployment records and fresh saved-key ping before allowing `ATTACHMENT` to upgrade only the existing private owner-only setup page. It verifies the unchanged public deployment and signed ping again afterwards. The page rechecks ownership and privacy of the original SH-010 folder and file. The same per-file Drive scope is retained; `script.external_request` is added to fetch binary data through the fixed Google Drive API origin with the script's OAuth token. No token, file ID or URL is returned to the browser. This added runtime scope may require separate consent. No public attachment operation is introduced here.

When READY, click **Upload dummy attachment**, then **Retrieve and verify**. The browser sends only the fixed byte sequence 0–255 as canonical Base64; the server rejects any other data. The server creates one private binary file in the recorded SH-010 folder and retrieves its bytes via `files.get?alt=media`; server and browser independently compare all bytes. Only when the browser comparison passes may the user click **Move test attachment to bin**, then **Verify retrieval is blocked**. A final PASS confirms the exact dummy file is trashed, the original SH-010 storage is still verified and retrieval is blocked by the application. No permanent deletion or unrelated file mutation. If the operation is uncertain, do not retry blindly. Running `attachment` again after deployment opens the same private URL without management OAuth. This is SH-011A only; authenticated device transport (SH-011B) and actual user-file handling are separate tests.

Run `node AttachmentAssets.test.cjs` to test the script logic with mocked Google APIs.

### SH-011B - bounded authenticated device attachment round-trip

After the private SH-011A page reports PASS, use:

```powershell
dotnet run -- attachment-device-deploy
```

Approve existing management OAuth and type `DEVICE`. The tool verifies the exact SH-011A HEAD and both deployments plus the saved-key ping before updating the original public deployment at its existing URL. The separate private setup stays on its prior version. Runtime scope is the same narrow per-file Drive access, user identity and fixed Drive binary HTTPS request scope already granted for SH-011A. The new public snapshot exposes ping and four strictly HMAC-authenticated operations for **one fixed synthetic 256-byte attachment**, not arbitrary filenames, Drive IDs, real attachments or a generic proxy. Server state and metadata restrict all mutations to the verified dummy file in the recorded SH-010 folder. It explicitly requires the completed SH-011A private test. Health JSON 0.0.4 contains no data. The deploy step does not create an attachment. If runtime authorization fails, inspect before repeating; do not broaden permissions.

In a new process:

```powershell
dotnet run -- attachment-device-test
```

No Google OAuth, browser, token, client credentials or cookies are used. The test verifies authenticated status, replay, stale/altered requests, unsigned operations and non-dummy rejection before asking for `ROUNDTRIP`. It then uploads the synthetic bytes, verifies duplicate upload and premature removal are blocked, retrieves and independently compares all 256 bytes, moves only the new dummy file to the bin, verifies retrieval is blocked and confirms durable PASS. A recorded attempt prevents blindly retrying uncertain writes. `dotnet run -- attachment-device-status` is a read-only signed status command and uses no OAuth. No real files, mail or monitoring.

Offline tests: after building, `node DeviceAttachmentAssets.test.cjs` exercises the actual compiled public script against mocked Google services; live runtime execution, network transport and real API behaviour still require confirmation.

### SH-012 - one-shot Drive-backed attachment delivery

After SH-011B reports durable PASS, run:

```powershell
dotnet run -- attachment-mail
```

The utility verifies the exact diagnostic SH-011B public HEAD, both deployments, cache-busted public health, and new signed device PASS before upgrading only the separate owner-only setup page. Type `ATTACHMENTMAIL`. The public signed endpoint stays unchanged, and no email, trigger, or real recipient is added by deployment. Runtime consent may request mail-send and trigger-management permissions already trialled in SH-009E2, together with the narrow per-file Drive and binary retrieval scopes. The browser page verifies the original SH-010 dummy text file content and ownership before enabling **Schedule one attachment test email**. It schedules exactly one trigger after at least a minute, using the owner as the only recipient; no address or attachment is entered. Close the page if desired. The one-off handler rechecks owner identity, file/permission/parent/content integrity and quota, attaches only the verified dummy file read from Drive, writes a sending marker before MailApp, and removes its own trigger. An uncertain send is never automatically retried. Cancel is available while ARMED. Do not update HEAD while the trigger is pending. Confirm receipt of the exact dummy file and status SENT with zero test triggers. Re-running `attachment-mail` opens the private page without management OAuth. This does not prove recurring monitoring or production message delivery.

Offline test: `node MailAttachmentAssets.test.cjs` after building; seven mocked cases use the actual compiled script.

### SH-013 - signed synthetic draft CRUD

After SH-012 returns SENT with zero triggers, run:

```powershell
dotnet run -- drafts-deploy
```

Confirm the exact SH-012 HEAD and both recorded deployments, the existing device PASS, and that the one-off trigger has been removed. Type `DRAFTS` to update the original public version in place. The private SH-012 page remains versioned and owner-only. No mail or trigger scopes are included in the new public snapshot. Only two synthetic drafts A and B with fixed fixture text are allowed; no recipient/address, attachment reference, release condition, status transition or real text can be accepted. The shared test key is not a production management/heartbeat authorization design.

Then run in a fresh process:

```powershell
dotnet run -- drafts-test
```

Verify signed empty storage, replay/unsigned/tampered/invalid requests rejected; type `DRAFTROUNDTRIP` to create two separate private JSON files in the original SH-010 folder. The test verifies reads and list, rejects duplicate creation, updates only A from revision 1 to 2, rejects stale updates/deletes, confirms B remains unchanged, then moves only the two fixture files to the bin and verifies no active drafts remain. Every access reads actual Drive metadata/permissions and canonical fixture content; no arbitrary file IDs or names. Persistent attempt states fail closed on uncertain writes. `drafts-status` reads only signed state (without Google OAuth). No monitoring or email is performed. If deployment is ambiguous, do not redeploy; read status and inspect.

Offline `node DraftAssets.test.cjs` after building tests the actual compiled server script in mocked Google services. The live Google API media update/delete and independence still require verification.

### SH-014A - fictional individual/group recipients and per-message policy

After SH-013 returns PASS, run `dotnet run -- recipients-deploy`, approve management OAuth and type `RECIPIENTS`. This verifies the prior draft deployment/source and signed PASS, then updates the original public URL in place, retaining the owner-only private deployment and the same narrow Drive scope set. No mail/trigger scope. Run `dotnet run -- recipients-test` in a fresh process with the paired key only. Type `RECIPIENTROUNDTRIP` after signed negative checks.

The experiment creates two separate synthetic DRAFT records I (individual) and G (group) in the SH-010 test folder. Only Alice, Bob and Charlie at example.invalid are accepted; name/email pairs are normalised and duplicate addresses within a message rejected case-insensitively. The individual and group can independently include Alice. Per-message warning/grace day values are inert metadata; group preview requires explicit confirmation of visible To addresses, recipient changes invalidate confirmation, stale revisions are rejected, and policy-only changes leave the same confirmed To list intact. All records carry deliveryEnabled=false. Preview is data only, not an email; no real recipient, message send, trigger or release operation exists. Both test records are moved to the bin after checks, original storage verified. `recipients-status` is a fresh-process read-only diagnostic without OAuth. If a write is ambiguous, stop rather than retry. `node RecipientAssets.test.cjs` after build tests the actual public script with mocked APIs. Actual shared To email delivery to consenting test inboxes and recipient/attachment associations remain separate criteria.

### SH-014A deployment recovery (read-only)

If the public update reached Google but the immediate deployment verification failed and the local SH-014A record was not created, run `dotnet run -- recipients-recover`. It requires the existing attempt marker and previous SH-013 record, obtains management OAuth, makes GET-only Google management requests, validates exact HEAD, private deployment and public identity/configuration, then fetches the actual immutable public version by version number and compares exact SH-014A source/manifest. It checks a cache-busted health GET (bounded retries) and paired ping. Only after verified recovery does it write the missing local record, then check the signed READY status. No Google project/deployment/source/Drive changes, no version creation or automatic redeployment. If the old deployment is still active or configuration/content differs, stop. Run `recipients-test` only after recovery succeeds.

### SH-015 — private calendar and recurring trigger probe

Run `dotnet run -- monitoring-deploy` after SH-014A PASS. Management OAuth and `MONITORING` confirmation update only the private page; exact immutable public SH-014A and signed PASS verified before and after. An existing incomplete attempt takes the GET-only recovery branch; completed local record reopens private page without management OAuth. The new private manifest requests only owner identity and trigger scopes. No email, Drive or HTTP API is present in private source.

On READY and 22/22 calendar tests, explicitly click **Start three-tick test**. Registers and immediately removes a daily Europe/London clock trigger, then installs one accelerated one-minute probe. After three distinct UTC-minute ticks it removes itself. Test handler is inert; cancellation and an execution-time 15-minute deadline clean up test triggers (not an independent watchdog). Confirm PASS, dailyRegistrationVerified=true, successfulTicks=3, testTriggers=0, totalTriggers=0, realMonitoringEnabled=false, deliveryEnabled=false. Reopen with the same command if closed. Do not modify HEAD before confirmed cleanup. `node MonitoringAssets.test.cjs` after build: 22 calendar assertions and ten mocked scenarios PASS. Actual daily firing is not proven. Live first attempt passed 22/22 calendar tests but reported FAILED_OR_UNKNOWN, dailyRegistrationVerified=false, zero ticks and zero triggers. Exact cause unknown. Run `dotnet run -- monitoring-diagnostic-deploy` after confirming latest status zero triggers, then `MONITORDIAG`. Diagnostic revision preserves the old failed record and permits one distinct diagnostic attempt on explicit click (only with zero current triggers, matching owner and original failed run with zero ticks/daily success); phase and sanitized error fields, bounded read-only trigger-list polling. Six additional mocked scenarios PASS. Live diagnostic confirmed daily trigger returned and listed, then DELETE_DAILY errored, zero remaining triggers/ticks. Exact error cause unknown. Run `dotnet run -- monitoring-recurring-deploy` after verifying latest status zero triggers; type `RECURRING`. It preserves both prior attempts, verifies the observed daily registration and independent cleanup, and permits one explicit recurrence-only run with no additional daily registration. Three ticks, cleanupVerified=true, dailyRemovalIndependentlyVerified=true, zero test and total triggers and PASS required. Seven additional recurrence-only mocked cases PASS. Live recurrence PASS: three consecutive ticks, 22/22 calendar tests, daily registration and independent prior cleanup verified, cleanupVerified=true, zero total/test triggers, cleanupDeletionError=null, no delivery or real monitoring. Calendar grace is provisionally local date boundaries rather than exact elapsed 24-hour periods; final production policy requires agreement.

### SH-016 — private synthetic delivery ledger

After SH-015 PASS with zero triggers, run `dotnet run -- ledger-deploy`, management OAuth and confirmation `LEDGER`. Exact prior private SH-015 assets and unchanged public SH-014A verified. Incomplete attempt takes GET-only recovery; completed local record reopens the page without management OAuth. Explicit **Stage simulated deliveries** on READY, then **Verify durable replay protection** in a separate invocation. Five fixed synthetic fixtures, independently persisted non-idempotent simulated receipt count, lock, marker read back before fake transport, before/after/transport exception injection, preflight failure retry and durable duplicate fencing. STAGED has three simulated receipts; final PASS has four (3 duplicate refusals, 6 uncertain refusals, precheckRetryVerified and freshExecutionVerified true). No real mail, recipients, triggers, monitoring or Drive writes. At most one attempt, not exactly-once delivery: an uncertain outcome may represent a missed delivery and must not be automatically retried. An ambiguous warning must not enable release. Real reconciliation/abrupt termination and actual live concurrency remain separate criteria. Offline build zero warnings/errors and 12 mock cases PASS. Live bounded PASS: four simulated receipts, 3 duplicate and 6 uncertain refusals, freshExecutionVerified and precheckRetryVerified true, zero triggers, no actual delivery or monitoring. Actual provider reconciliation/abrupt runtime termination remain unproven.

### SH-017 — private synthetic recovery and health probe

After SH-016 PASS with zero triggers, run `dotnet run -- recovery-probe-deploy`, management OAuth and confirmation `RECOVERY`. Exact prior private and unchanged public SH-014A assets, public health, signed ping and status PASS checked. Incomplete deployment takes GET-only recovery; completed local record reopens page without management OAuth. Click **Run simulated failures** on READY; seven deterministic read fixtures enforce 3-attempt transient budget, test-only 100/200 ms delays and immediate stop for auth, permission, permanent and daily quota errors. STAGED read counts 3,2,3,1,1,1,1. Click **Verify recovery in new execution** for one later safe read of OUTAGE and durable PASS (3,2,4,1,1,1,1). Prior SH-016 ledger fingerprint unchanged; 3 uncertain deliveries still blocked; no automatic delivery retries or real service calls. No triggers, emails or Drive writes. Simulated health ends READ_RECOVERED_ACTION_REQUIRED; actual external service health is not established by scripted fixtures. Build PASS and 11 mocked scenarios/regression PASS. Live bounded PASS: 13 read calls across seven fixtures, three-attempt exhaustion, independent later 200, auth/permission/permanent/quota stopped, prior ledger intact, three uncertain deliveries blocked, zero delivery retries/triggers, no real mail/monitoring. Actual provider outages remain untested.

### Combined SH-018/019/021/022/020 backend programme

Use `integrated-deploy` (one management OAuth, explicit `INTEGRATED`; updates existing public and private deployments and confirms immutable sources/HEAD/health/signed prior status). Existing attempt: GET-only inspection, stop if partial; recorded success reopens page without OAuth. Fresh `integrated-test` (saved DPAPI key, type `INTEGRATIONTEST`) encrypts a fixed 256-byte fixture with native AES-GCM, reads exact ciphertext, tests tamper/auth/role/stale/future/replay/oversized and concurrent identical check-in, cancellation, separate heartbeat key rotation. Owner dashboard DEVICE_VERIFIED, inspect live quota-read flags and Start unattended simulation. Only synthetic warning/grace/release markers; >=120 seconds actual test grace, >=3 ticks, cleanup verified and zero triggers. On ELIGIBLE run `integrated-finish` fresh to obtain gated disposable key, decrypt exact bytes and remove fixture and keys; status PASS when verified. `integrated-status` is read-only. No actual email/real monitoring. Prior app key is test admin only, Script Properties escrow not end-to-end encryption from owner/Google. Production server-side decryption/key management, longevity, actual mail E2E and Android remain open. `integrated-crypto-local` and seven integrated mock scenarios plus previous SH-017/014A regressions PASS; .NET build zero warnings/errors.


Live integrated result (29 December): deploy version 19 public/20 private, saved pairing and prior storage status unchanged. Live quota reads PASS; property budget fine. Device tests passed, early finish blocked at WARNING_RECORDED, final three-tick warning/grace/release simulation PASS, gated 256-byte decrypt and tamper checks passed, both disposable keys/ciphertext removed with access blocked. No actual mail/monitoring; actual server decryption, production key vault, encrypted Drive and longevity/consenting-inbox E2E still untested.

No credentials or access tokens are written by this app or logged. The app requests online access only; no refresh token is needed. If the result is ambiguous, check the account dashboard before retrying. For test account cleanup, remove the disposable project in the owner account and only then remove the local state record. Do not delete other projects.

## Status

SH-009B passed: the user confirmed successful OAuth, successful automated project creation and the created project appearing in their Apps Script account. SH-009C passed: user observed source upload, version 1, deployment, expected anonymous owner execution configuration and valid anonymous health JSON. SH-009D passed: version 2, original deployment ID and URL unchanged, original unauthenticated endpoint returned version 0.0.2. SH-009E1 passed: user consented to script runtime permissions in the owner-only web app and received successful identity, mail quota and trigger-access checks with zero triggers. SH-009E2 passed: owner scheduled one test trigger via the private page, closed it, confirmed inbox delivery, then reopened it and observed `SENT`, `testTriggers: 0`. SH-009E3 passed: private pairing succeeded, local DPAPI protection succeeded, the original public URL accepted a correctly signed ping and rejected identical replay, payload/nonce tampering and missing authentication. SH-009F1 passed: a new process used the saved DPAPI-protected key and accepted authenticated ping without OAuth. SH-010 live file/folder creation, ownership and owner-only permissions passed; SH-011A live private binary upload, device/browser comparison, bin removal and post-removal retrieval block passed; SH-011B live device-only attachment round trip PASS, including rejection checks, detection/recovery of trashed original file, verified exact retrieval and post-bin block. SH-012 live owner-addressed Drive-backed attachment mail sent with verified 36-byte attachment and zero remaining test triggers; user reported success. SH-013 live signed draft CRUD PASS; SH-014A live PASS: read-only recovery verified original deployments (public 13, private 11), signed ping and expected assets, restoring local record without any Google-side writes. Fresh-process signed fictional individual/group draft test verified rejection safeguards, visible-To confirmation/invalidation, independent policies and safe removal, with no email, real recipients, triggers or Google OAuth. Actual group delivery deferred to consenting-inbox end-to-end testing. SH-015 bounded live PASS: 22 calendar checks, daily registration observed, three recurring ticks and successful cleanup with zero remaining triggers; actual multi-day execution untested. SH-016 live bounded synthetic ledger/replay PASS; SH-017 live bounded synthetic recovery PASS; Combined SH-018/019/021/022/020 live bounded PASS; public/private versions 19/20, quota reads, authenticated cancellation/rotation/concurrent replay, three scheduled synthetic ticks, gated 256-byte fresh decrypt, fixture/key cleanup. Production criteria remain open; SH-023 next. Windows is an initial management API test platform; Android OAuth integration remains separate.
