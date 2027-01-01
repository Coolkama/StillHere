# In My Absence (formerly StillHere) — Project handover

## Current handover — 1 January 2027 (Europe/London)

**Read this first: all older checkpoints below are historical.** The active product branch is `product/in-my-absence`, not `main`. Native Android product code, tests and implementation history are under [product/](product/). Trevor has installed **IMA-PREVIEW-17 / 0.5.3-preview (Android versionCode 24)** on his Samsung S25 Ultra and completed fresh onboarding. Do **not** ask him to uninstall or start another onboarding cycle now. Continue on this installed test service unless new evidence requires otherwise.

### Current build and authoritative links

- Repository: [Coolkama/StillHere](https://github.com/Coolkama/StillHere/tree/product/in-my-absence); package `com.coolkama.inmyabsence`.
- Exact signed application source: `947042daf5c1e98a15270f7b2ad593f2f0277728`; [passing workflow 53144015169](https://github.com/Coolkama/StillHere/actions/runs/53144015169): 419 mocked backend protocol assertions, 155 C# assertions, Android compilation and pinned permanent signer verification.
- [Owner-only draft release / InMyAbsence.apk](https://github.com/Coolkama/StillHere/releases/tag/untagged-2f57f55e892944d0060e). Release is not public distribution. Keep package, signer, existing app data and deployment identities stable across updates. Read [signing instructions](product/docs/Signing.md). Ordinary documentation commits must not request a rebuild; use the existing deliberate build-request workflow for an actual new build.
- [Product README](product/README.md) is the detailed, chronological product implementation and acceptance record. [Approved UI](prototypes/ui/StillHere-v7.html), [earlier backend experiment register](docs/Testing/Test-Register.md), and [name/IP record](docs/Name-and-IP-Search.md) are supporting history.
- Build is an inert development preview. **No real unattended monitoring, triggers or third-party recipient delivery.** Fictional test data only.

### Preview 17 live acceptance — fresh onboarding PASS (bounded test)

Owner supplied redacted diagnostics and a ~5-minute screen recording covering fresh install, first-run screens, Android Usage Access, Google management and separate user-owned Apps Script runtime consent, native progress screen, browser return, and connected dashboard. The recording shows management consent says **In My Absence**, and the newly generated script uses the new In My Absence (Preview) name plus unique suffix. No “StillHere” consent branding observed in sampled screens. User explicitly enables automatic check-ins from onboarding, grants Android Usage Access and returns to setup; the app starts observation only after the connection is verified. Native progress reports four actual milestones, with a separate setup screen. Google still controls consent screens and browser handoff.

Redacted final device evidence:
- `Status=SETUP_COMPLETE`, no pending mutation, local draft storage ready, zero drafts; one interactive management authorisation, zero silent authorisations/cache clears/cache failures, one browser return and one native resume check. No retries observed for this run.
- Connected, deployments verified, wrapped device key, signed enrolment/runtime/storage verified, anonymous private access refused, negative tests passed, master replaced, no manual pairing.
- Workspace public revision 4, enabled, SYNCED, acknowledgement revision 1, no pending update or errors; zero attempts remaining. Delivery owner revision 3/public revision 4, delivery access and storage access confirmed, no awaiting consent or error; `testStatus=NOT_RUN`. The internal `IntegratedOnboarding=false` flag is recorded as-is; it does not negate the observed fresh-run access and sync, but don't infer that this flag itself was set. Actual nonempty workspace, attachment and email lifecycle acceptance remain pending.
- `OnboardingActivityChoice=AUTOMATIC_STARTED`, Usage Access granted, observation running, no gap, two successful scans and one background run. Explicit manual preview event accepted and acknowledged, no queued activity. No automatic unlock candidate yet in this specific run (other earlier previews demonstrated acceptance).
- `realDeliveryEnabled=false`, `realMonitoringEnabled=false`. All closure flags false in the fresh installation; **this is not proof the previous installation's blocked closure recovered**. Preserve earlier closure evidence and do not dispose of unrelated test projects. Preview 17's pre-server closure-fix live acceptance still needs separate evidence if tested later.

### Next session — one consolidated functional acceptance, not another onboarding build

1. On the installed Preview 17, use only fictional test data. Select the owner's own test warning email and phone time zone (verify the default, observed UTC until set); save settings. Prepare a fictional message with a small harmless attachment (existing limit 512 KiB per attachment, 4 per message, 2 MiB total). Exercise a recipient via the picker if appropriate; do not use real third-party addresses for sends. Mark the complete message reviewed after verifying its exact visible To list.
2. Let normal encrypted Google workspace sync complete; check an actual new acknowledged revision/no pending update, not merely the empty workspace receipt. Reopen the draft and confirm body/file retained. Use the existing explicit owner-only integrated delivery test in Settings, not hidden/granular developer warning or grace controls. This explicitly exercises real warning, reminder and reviewed-message email with attachment **only to the owner**; clock/grace are synthetic. Check actual inbox receipt and attachment content separately from provider acceptance. Do not start the test again on ambiguous send outcome.
3. Confirm a fresh manual or qualifying automatic preview event cancels an armed inert pending-release marker; inspect accepted/cancellation counters and no pending state. Confirm offline recovery if needed in one meaningful consolidated test, not repeated piecemeal experiments. Do not assert live unattended delivery from simulated evidence.
4. Record results in product README and update handover. Fix actual faults; do not request a new signed build for minor copy polish or repeat completed onboarding. Keep evidence redacted (no account addresses, secrets, Google deployment identifiers, screen recordings, private messages or actual attachments in public GitHub).

### User decisions and release gates

- Onboarding is the single most important first impression: trustworthy, straightforward, one guided process collecting all required Google permissions up front; optional Android activity choice explained at onboarding. Do not stagger known permissions across later features; preserve informed consent and allow decline/manual check-ins. Handle known transient conditions silently with bounded retry/reconciliation, never retry ambiguous writes or sends. Explicit intervention only when genuinely necessary.
- Plain language (“In My Absence is being set up privately on your Google account”), not “private personal space”, backend/technical jargon, repeated healthy-account verification. Surface genuine **account access** problems, not ongoing success banners. Distinguish preview disclosures and user-required permissions from reassuring filler. Progress should reflect real milestones and clear status rather than disabled misleading actions.
- Google OAuth management branding was changed in the existing Google Cloud project to In My Absence and verified in the recording. **Google verification remains a major public-release blocker**, especially separately generated per-owner Apps Script runtime consent, sensitive permissions, unverified warnings, missing privacy/terms/home links and possibly account-level Apps Script API enablement for a genuinely new Google account. This tester used the previously API-enabled account. Investigate supported verification/architecture routes once feature-complete; do not suppress Google warnings or promise that verifying the management app removes runtime warnings. No new OAuth clients or scopes were introduced by Preview 16/17. No unsafe consent bypass.
- Before production: explicit reviewed/armed activation and reliable independent daily scheduler, warnings and real elapsed grace, fail-closed cancellation, authenticated bounded delivery ledger and unknown outcome handling, actual third-party recipient delivery only after safe explicit activation, reminders, account-loss/permission/phone-loss recovery, private storage/key recovery and migration; privacy/security and long-term quota, background power and multi-device tests. Existing workspace encryption is server-decryptable by the user's own script, **not** zero-knowledge/end-to-end encryption; no restore after uninstall/key loss is proven.
- Android cannot execute its own uninstall cleanup; explicit service shutdown is required before uninstall if closure/revocation is intended. Uninstall/phone loss alone must not imply cancellation or proof of death; real release policy needs safe treatment of missing signals. Earlier Preview 6 and 9 closure success is recorded; Preview 14/15 closure mismatches and Preview 17 recovery change are distinct. Retain durable closure progress and keys until verified server closure, deployment retirement and revocation ack/owner confirmation. No claim of full automatic revocation from uninstallation alone.
- Owner budget £0 developer-operated infrastructure, native C#/.NET Android, user-owned Google Apps Script/Drive/MailApp; no central developer service. Design reference: native v7-inspired calm UI, British English, name **In My Absence**, tagline **Your choices, your peace of mind.** Check-in indicates qualifying phone activity, not identity or evidence of death. Daily server checks rather than continuous 15-minute server schedule; Android observation scheduling remains best effort. No confidential content until production safeguards independently verified.

---

## Historical handover (through 30 December 2026)

These entries preserve earlier experiments and their original resume instructions for provenance. Do not use them as today's starting point.

**Historical update:** 30 December 2026 (Europe/London)  
**Repository:** https://github.com/Coolkama/StillHere (public, main branch)  
**Status:** Core user-owned backend provisioning feasibility demonstrated; SH-001–008 basic tests and SH-009B–E3/F1 passed. Responsive standalone UI v7 and working branding approved for development reference; neither is a production app. Remaining backend safeguards, storage, group delivery and native contact access are open.  
**Next:** [SH-023 — Android integration programme](docs/Testing/SH-023-Android-Integration.md). Local-only native C# Android probe APK build PASS on standard free GitHub-hosted runner; 20/20 classifier assertions, signed APK and no INTERNET/READ_CONTACTS permissions verified. Source in `experiments/sh-023-phone-probe` branch; owner-accessible draft release, not publicly published. Initial on-device tests passed on Samsung S25 Ultra: manual activity, unlock candidates, unattended/overnight scheduling, reboot, permission revoke/restore, force-stop/relaunch and basic contact picker; initial battery observation satisfactory. See SH-023 for limitations. Next: extend the existing desktop provisioning workflow for a scoped, disposable phone credential and signed, offline-resilient synthetic activity acknowledgements; validate inert cancellation and cleanup. Other-device/power-saver/contact edge cases and connected battery assessment remain open. No real monitoring or delivery added. [Combined backend programme](docs/Testing/Integrated-Backend-Probe.md) live bounded PASS: public/private versions 19/20, unchanged original URLs and signed prior PASS, live AES-GCM dummy 256-byte round trip and gated key access, authenticated cancellation, concurrent replay refusal, heartbeat rotation, actual mail/Drive quota reads, three unattended ticks, one synthetic warning/release marker and verified cleanup plus test key/ciphertext removal. No real mail/monitoring. SH-018 server-side actual decryption, encrypted Drive storage and production key vault; SH-019 long-term longevity; SH-020 actual consenting-inbox delivery (including SH-014B); SH-021/022 production security and Android integration remain open. SH-024 + remaining SH-009 lifecycle management follow Android. UI unchanged.

## Phone-only backend provisioning checkpoint — 30 December 2026

[SH-024A](docs/Testing/SH-024-Phone-Provisioning.md) bounded live PASS on the owner's Android device. Separate signed native C# test app, Google Play services Android OAuth client registered in existing provisioning test Cloud project against package + temporary APK signing fingerprint. No downloaded desktop OAuth JSON or PC required. Owner-reported diagnostics: initial interactive permission request, five subsequent silent authorisations, verified create/deploy of one isolated standalone health endpoint, upgrade to v2 at identical deployment ID/URL, verified rollback to v1 at same deployment/URL, no pending mutation, six verifications, no delivery or monitoring. Source in `experiments/sh-024-phone-provisioning`, corrected build commit `579458ea41e458a11f426678a33a343956caba3a`, run 52756336936. APK owner-only draft release; temporary signer not retained. Keep original SH-009–023 backend and the separate phone probe script intact for now. Need stable development/production app signing, actual APK-in-place upgrade, Android runtime owner consent, scoped pairing and connected SH-023 signed activity/outbox/inert cancellation, production HEAD/data migrations and interrupted-update recovery, cleanup and OAuth verification. Deployment rollback did not restore HEAD: no triggers exist in this probe, but production rollback must handle HEAD and running triggers. Initial account-level Apps Script API enablement remains a manual prerequisite; this test used the already-enabled account. No new billing service.

## Phone-only runtime and authenticated offline connection — 30 December 2026

[SH-024B](docs/Testing/SH-024B-Phone-Runtime.md) bounded live PASS on the owner's Samsung Android phone. Distinct C# test APK `com.coolkama.inmyabsence.runtimeprobe`, branch `experiments/sh-024b-phone-runtime`, build commit `ec34c1611f35c136644b97dc73fe9447d08dc731`, successful free public runner run 52761671016, 51/51 mock assertions, signed draft APK; per-build temporary signing key destroyed. Native OAuth one interactive + one silent setup request, no desktop JSON, new isolated standalone script with private owner-only setup/public signed endpoints. Runtime separate Google consent granted (unverified-app warning and onboarding UX remain); owner-only marked Drive folder/file verified, mail quota accessible and zero triggers. Random 256-bit HMAC key generated on Android and encrypted with Android Keystore AES-GCM wrapping key (hardware backing not verified); temporary manual sensitive clipboard transfer to owner-only masked setup input, user confused until explicitly directed back to app; production pairing should be automated securely. Actual anonymous private refusal, authenticated signed status, replay/tamper/role/time/unsigned negative tests PASS. Explicit inert marker armed; airplane mode synthetic tap survived close/reopen, no attempts prior to connectivity; restored network, one WorkManager execution and one upload acknowledged original exact observation time `1798638701141`, receipt `1798638766394`, one accepted and one cancellation, no pending. Duplicate fresh signed retry produced idempotent ACK without recounting. Owner revoked key; signed access refused and connected false, local wrapped disposable key retained for refusal demonstration. No real monitoring/delivery/mail/trigger creation. No phone auto-unlock reporting in this build. Keep disposable project/folder for deliberate owner-account cleanup; do not delete unrelated files or earlier backends. Next SH-023 connected automatic candidate integration, conservative qualification and clear distinction between offline/cached vs server-confirmed. Remaining phone full runtime timer/send only consenting test inbox, stable Android signing, app-to-app upgrade, provisioning/migration/HEAD recovery and cleanup, consent/verification UX, longevity and broader battery/device tests.

## Guided Android setup and saved-key reconnection — 30 December 2026

[SH-024C](docs/Testing/SH-024C-Guided-Setup.md) bounded live PASS on the owner's Samsung Android phone. Source `experiments/sh-024c-guided-setup`, build commit `b2fb93fe9a9df6852de80da41bd8a0cb497727df`, run 52776416627; 55/55 mock assertions and signed test APK. One native management authorisation plus separate Google runtime consent; owner-approved private storage created automatically, browser return received, native resume verified signed enrolment, Keystore-wrapped connection credential stored, no manual pairing or secret clipboard transfer. Private anonymous access and negative authentication tests refused. After requested close/reopen and Verify connection, owner diagnostics show 2 successful checks, connected, 1 management interactive authorisation, 0 silent requests, 1 browser return, 1 resume check, no pending setup. No real delivery or monitoring. Google unverified-app warning and browser-controlled return confirmation remain visible; investigate verification of individually provisioned scripts and keep account-level API settings step conditional. No physical key erasure or hardware backing established. Stable signing, APK upgrade, recovery, cleanup, long-term reliability and connected automatic activity remain open; retain all isolated probes until deliberate cleanup. 

## Product name decision — 29 December 2026

The owner approved **In My Absence** (formerly StillHere), following preliminary product-name searches, two related US patent-application records, no identified matching UK patent, and the owner's reported negative UK IPO trade mark search. See [dated search record, sources and limitations](docs/Name-and-IP-Search.md). This is a working name decision, not formal IP clearance. Retain the existing Connection symbol, colours, app icon and approved tagline **Your choices, your peace of mind.** Update the wordmark and user-facing copy deliberately; preserve existing backend IDs, technical identifiers and historical test evidence until a controlled migration is planned. No branding assets, code, deployed resources or repository URL have been renamed by this documentation update.

## UI and product-design checkpoint — 28 December 2026

The UI work was completed on mobile while the desktop was unavailable. The backend now resumes at **the combined backend programme**, with earlier live round trips, SH-012 one-shot attachment delivery and SH-013 draft CRUD and SH-014A synthetic recipient/policy metadata and SH-015 bounded recurrence/calendar tests and SH-016 bounded durable replay protection and SH-017 bounded synthetic failure recovery passed. Refer to [UI prototype and product requirements](docs/UI-Prototype.md) and the [single-file HTML v7](prototypes/ui/StillHere-v7.html) for the current approved direction.

- Professional, caring, discreet design; mobile and desktop responsive. Avoid framing the user's reason for using StillHere: the product is a general personal check-in and conditional message-release service. The first-run wizard explains each step in plain British English before showing the dashboard. Never make technical provisioning the centre of the experience.
- Retain **check-in** and the **I'm here** manual button. Avoid “plan” in customer-facing copy because it sounds like a subscription; use release schedule, release settings, or release process as appropriate. Tagline: **Your choices, your peace of mind.** The warning commitment is “StillHere will warn you before any eligible message can be delivered.” Backend must enforce successful warning issuance and elapsed grace before release, not imply that missed activity alone is enough.
- Selected logo concept D, **Connection**: two interconnecting figures in forest green, sage and muted gold. [Horizontal wordmark](prototypes/ui/assets/StillHere-Logo.png) and [app icon](prototypes/ui/assets/StillHere-App-Icon.png) are stored with the UI. Final adaptive-icon packaging and trademark clearance have not been done.
- A message may target one person or a group. Group delivery is one shared email with every selected recipient in the visible To field; all recipients see one another's addresses and may reply to all. A person can belong to multiple different group and individual messages. Separate messages, content, attachments and release schedules remain independent. Explicitly confirm address visibility before marking a group ready. No hidden/BCC group delivery implied.
- Add recipients manually or via the intended native device contact picker; select one or more contacts and choose the correct email where necessary. Only selected name/address pairs should be retained, not the full contact list. The HTML uses fictional contacts and does not access the device address book. Prevent duplicate addresses within one message, not across separately configured messages.
- Prototype v7 is local and in-memory, with example check-in simulations, draft/ready state, message preview, pause/resume, schedule settings, and example attachment filenames. Guided setup and personal-service screens are simulations; no credential entry, OAuth, pairing, monitoring, storage, emails or file upload take place. Closing/reloading loses changes. 36 model/setup-flow assertions passed; browser-based automated visual and interaction testing was unavailable. User reviewed earlier iterations on the phone and approved the logo/wording/design direction; do not equate that with production verification.

## Backend checkpoint — after SH-009 core provisioning experiments (27 December 2026)

**Resume backend development here.** The sections below preserve the earlier SH-001–008 handover and original SH-009 experiment plan; their pre-SH-009 status statements are historical. Current evidence: [SH-009 record](docs/Testing/SH-009-Provisioning-OAuth.md), [test register](docs/Testing/Test-Register.md), and [working C# experiment](experiments/SH-009/StillHere.ProvisioningTest/README.md).

### Completed tonight

- The management app has an isolated Cloud project, Apps Script API enabled, External/Testing OAuth consent, owner test account, desktop client and only the two management scopes. Google categorised both scopes as sensitive, not restricted. Google Cloud API enablement and the account-level Apps Script API access toggle are distinct requirements. Initial HTTP 403 was resolved by enabling the account toggle in the account that actually authorised the client.
- **SH-009B passed**: C# browser PKCE OAuth, token exchange, both scopes granted, automatic creation of a new standalone user-owned isolated Apps Script project.
- **SH-009C passed**: source/manifest upload, version creation, automatic web deployment (anonymous ingress, owner execution), credential-free JSON GET.
- **SH-009D passed**: existing deployment upgraded; same deployment ID and /exec URL, anonymous GET returned new version.
- **SH-009E1 passed**: separate private setup deployment (MYSELF / USER_ACCESSING), existing public URL unchanged; owner browser consent for identity, email sending and unattended execution produced successful runtime permission checks and zero existing triggers. Google displayed unverified-app warnings; public distribution/verification remains unresolved.
- **SH-009E2 passed**: private setup page installed one one-off trigger without an editor visit, owner closed page, received dummy email, reopened page and observed SENT with zero test triggers. No recurring monitoring is installed.
- **SH-009E3 passed**: owner-only browser Web Crypto generated a 32-byte key, stored it in private Script Properties, manually transferred it into hidden console entry; Windows DPAPI protection succeeded. Separate public deployment updated in place to HMAC ping; valid request accepted, replay, modified payload/nonce and missing auth rejected.
- **SH-009F1 passed**: independent new console invocation using saved protected key and endpoint accepted a fresh authenticated ping, no Google OAuth/client credentials/access-token/cookies or browser used. This demonstrates normal device authentication, not long-term grant independence.

### Actual environment and remaining constraints

- The locally compiled Windows test utility lives at `C:\Users\Coolk\Documents\Codex\2026-12-27\new-chat\work\StillHere.ProvisioningTest`; its sanitised source is committed under `experiments/SH-009/StillHere.ProvisioningTest`. .NET SDK 9.0.321, built with zero warnings/errors. Use `dotnet run --no-build --project "<path>" -- ping` for the current authenticated test. The application uses user-specific local AppData records, which are intentionally not in Git; the owner-only setup and public URLs, script IDs, deployment IDs and the locally stored encrypted test key must remain private. Never request or print contents of credentials or key files.
- Leave both isolated test deployments in place for now. The public one contains harmless authenticated ping/health only; the owner-only one is the pairing UI and cannot pair again implicitly. The prior SH-001–008 backend is separate and unchanged; its exposed test key still needs rotation before sensitive use.
- No actual heartbeat, message CRUD, real data, daily trigger, storage or release service is deployed in the new project. No production Android client. SH-009 core feasibility is demonstrated at £0 developer infrastructure cost, but formal F cleanup/rollback, management-grant revocation independence, Google OAuth verification and distribution, secure Android storage, recovery/rotation, quota abuse resistance and longevity remain unverified.
- Production should avoid repeat consent prompts: the test deliberately uses online management OAuth and prompt=consent for provisioning stages; ordinary operation has been shown to work with the paired key only. Consider securely cached management tokens only when needed; don't conflate them with runtime permissions.

### Next experiment

**SH-010 — private Google Drive file storage and ownership.** Preserve the isolated provisioned test project; verify current Drive scope and owner-consent requirements (prefer the narrowest viable scope), then stage a deliberately harmless private file/folder storage test. No real data. Check file ownership, visibility and permissions, and avoid exposing Drive operations on anonymous public ingress. Reuse current test app and records only after validating actual remote state; do not re-run completed provisioning substeps. Defer destructive deployment removal until the disposable backend is no longer needed (SH-024 / remaining SH-009F). Do not mark full SH-009 complete until its remaining criteria are addressed.

## 1. Purpose and user requirements

StillHere is a discreet personal check-in and conditional message-release application. A user chooses a personal device they regularly use, defines inactivity and grace periods, and prepares messages and attachments for selected individuals or groups. If qualifying check-ins cease, the backend warns the owner, allows time for confirmation, and ultimately releases eligible messages only if safety conditions are satisfied. A missed check-in does not establish why someone is unavailable. StillHere is not a legally verified will or a substitute for one.

- Trevor is a C#/.NET developer; use British English. Android is the primary target, with Windows optional. Prefer native .NET for Android and a shared .NET core; UI/framework decisions remain open.
- Absolute developer infrastructure budget: £0. No central StillHere server, paid email service or developer-funded cloud storage.
- Each user owns their Google Apps Script backend, storage and email account. The app should keep operating independently of the developer and the owner's device.
- Heartbeats are event-driven and may arrive at any time. Aim for automatic reporting based on meaningful device use, supplemented with explicit identity confirmation as necessary. Do not treat background network traffic, movement or mere device availability as definitive proof of life.
- The server checks **once daily**, not every 15 minutes. Model inactivity in calendar days using the user's configured time zone; retain full UTC timestamps for auditing. Exact completed-day semantics must be decided before production.
- Individual or shared group messages, independently configurable attachments and release conditions. Each group message has a visible To list and explicit address-visibility confirmation. The same recipient may appear in other independent messages. Manual and contact-picker recipient entry; no bulk contact import. No automatic phone unlocking in MVP. A protected information vault may be considered later.
- **Periodic message review reminders (requirement added 29 December 2026; not implemented).** Life and relationships change. Let the owner choose a review interval (with a suggested six-month default, alternative intervals and an option to disable reminders). Track the last substantive saved edit or explicit confirmation that each unreleased message is still current, including recipients, addresses, attachments and release instructions. The existing daily server-side monitor should check review age and send one discreet owner-only email when one or more messages are due for review. Do not include message content, attachments or recipient details in the reminder. Avoid repeated daily email: persist reminder state, consolidate due messages and use a defined repeat cadence if they remain overdue. In the app, allow the owner to review/edit or confirm an unchanged message; reset that message's review date only on an explicit confirmation or substantive saved change. Review status and reminders must be independent of inactivity warnings, heartbeat state, grace periods and release eligibility; missing a review must never initiate delivery, postpone an otherwise eligible release, or count as inactivity, and review reminders alone are not proof of life. See [UI specification](docs/UI-Prototype.md#periodic-message-review-reminders) for behavioural acceptance criteria. This is a future product requirement, not a change to the current backend tests or the v7 prototype.
- Minimise false releases; use warnings, grace periods, optional pause/holiday mode, test mode, and eventually trusted-contact safeguards. A new valid proof of life before release should cancel pending release.
- Build a reusable C# personal-cloud integration layer rather than coupling all Google functionality tightly to StillHere. User-owned backend provisioning may benefit other apps.

## 2. Development environment and actual setup

- Windows 11 desktop, PowerShell 5.1, installed .NET SDK 9.0.321; C# console tests succeeded using standard libraries.
- Local working directory used: `C:\Users\Coolk\source\repos\StillHere`. The local console project has not been inspected by the assistant or verified to be committed.
- VS Code C# Dev Kit 11.12.10 injected an MSBuild task requiring System.Runtime 10.0.0.0, causing MSB4062. Workaround: run `dotnet run` in standalone PowerShell (not VS Code terminal). No need to change target framework for the validated console tests.
- User created an Apps Script standalone project named **StillHere-Test** in their Google account. Editor Code.gs contains progressively appended test functions. The actual editor source has not been exported or compared with repository code.
- Web app deployment: execute as **Me** (owner), access **Anyone**. Existing deployment updated by Deploy > Manage deployments > Edit > New version; /exec URL remained unchanged. The library URL shown by Google is not the callable HTTP endpoint.
- The last deployed revision was the SH-006 authentication code. SH-007/008 used manual editor execution of newer functions, without redeploying. Do not assume these functions are exposed by the live API.
- Deployment URL, deployment ID and API secret are intentionally excluded from all public documentation and this handover. The user can obtain the URL from Manage deployments. **The prototype API secret was pasted into the conversation. Treat it as compromised and rotate it before expanding the API or introducing private data.** Do not ask the user to post any fresh secret.
- Latest simulated monitoring state: releaseTestMode=true, warningSent=true, releaseSent=true, simulated old heartbeat and warning timestamp. This is dummy state, not a real activated account. No recurring monitoring trigger has been installed as part of the tests; check existing triggers before resetting or installing any further triggers.

## 3. Validated experiments

Authoritative register: [docs/Testing/Test-Register.md](https://github.com/Coolkama/StillHere/blob/main/docs/Testing/Test-Register.md). Each experiment has a separate record.

| ID | Result | Evidence |
|---|---|---|
| SH-001 | Passed | MailApp sent an owner-addressed email; first run displayed unverified-app warning and required consent to send email; repeat execution did not ask again. |
| SH-002 | Passed | ScriptProperties retained a timestamp across independent runs; 22 seconds elapsed calculated correctly. |
| SH-003 | Passed (one-off) | ScriptApp time-based after(60000) trigger required additional consent. User closed browser and received automatic test email at 23:36 on 26 Dec. Not proof of recurring daily execution or power-off testing. |
| SH-004 | Passed | Public harmless doGet JSON returned fresh timestamps in normal and InPrivate windows; no new permissions for deployment. |
| SH-005 | Passed | PowerShell Invoke-RestMethod and C# HttpClient retrieved valid JSON. No Google SDK needed. |
| SH-006 | Passed (basic) | HTTPS POST protected ping accepted valid HMAC; identical replay, changed payload+nonce with original signature, and missing auth all rejected. |
| SH-007 | Passed (basic) | Initialisation: 0 days active; simulated 4 days inactivity with 3-day threshold: one warning sent and confirmed; next check suppressed duplicate. |
| SH-008 | Passed (simulated) | Grace period blocked release, simulated user return cancelled it; second inactivity cycle and simulated expired grace sent exactly one test legacy email. User confirmed two warnings and one legacy email across both sequences. Eleven manual execution checks passed. |
| SH-009 | Not started | Personal backend provisioning and OAuth investigation/experiment. |

**£0 spent on infrastructure so far.** These are user-observed prototype results, not production security or reliability certification.

## 4. Current technical protocol and business logic

### HTTPS and authenticated request protocol (SH-004–006)

- Public GET returns only success, service=StillHere, version=0.0.1, status=online, timestamp.
- POST body is JSON with operation, timestamp (integer Unix epoch milliseconds), nonce (32 lowercase hexadecimal characters), payload (JSON encoded as a string), and signature (standard Base64 HMAC-SHA256).
- Canonical message: operation + newline + decimal timestamp (invariant culture) + newline + nonce + newline + exact payload string. Do not parse/re-serialize payload before validating.
- Test shared key is a randomly generated 32-byte value encoded as Base64, stored under API_SECRET in Script Properties. The validated implementation uses the **UTF-8 bytes of that Base64 text** for HMAC on both sides, not the decoded raw bytes. C# HMACSHA256 / Apps Script Utilities.computeHmacSha256Signature UTF-8 overload.
- Timestamp tolerance ±300,000 milliseconds. Validate input types and operation syntax. Compare calculated and supplied signatures; validate time again under script lock and persist one-time NONCE_<nonce> records until request timestamp + tolerance. Expired nonce properties are pruned. Existing code uses a fixed-length XOR comparison as a best-effort comparison, not a proven timing-side-channel guarantee.
- Only protected operation implemented: ping, returning success=true, authenticated=true, service and timestamp. Unknown operation / unauthorized / request failed return JSON errors; HTTP status alone is not sufficient. ContentService redirects are handled by tested C# and PowerShell clients.
- Public ingress is intentional for prototype use but exposes execution quota to anonymous requests; HMAC protects operations, not access to the runtime. Investigate alternative ingress/auth and quota exhaustion. The URL is not an authentication credential.
- Before sensitive operations: rotate secret; distinguish management and heartbeat credentials, secure Android storage and revocation, test stale/future timestamps, payload-only tampering, concurrent replay, malicious/oversized input, retries and quota limits. Do not let a heartbeat credential silently change recipients or release configuration.

### Current lifecycle (SH-007/008)

Script Properties keys: lastHeartbeat, warningAfterDays, monitoringTimeZone, warningSent, warningSentAt, gracePeriodDays, releaseSent, releaseSentAt, releaseTestMode.

Functions currently used in editor:
- helloStillHere, recordHeartbeat, readHeartbeat, scheduledTest, installTestTrigger, doGet;
- doPost, authenticateRequest, secureEquals, jsonResponse;
- initialiseMonitoringTest, simulateInactivity, calendarDayNumber, checkInactivity;
- initialiseReleaseTest, simulateUserReturn, simulateExpiredGracePeriod, checkMessageRelease.

The prototype uses date ordinal differences (format date as yyyy-MM-dd in the configured time zone, then parse as UTC midnight / 86400000), a 3-day warning threshold, and a 2-day grace period. Test functions backdate the heartbeat by 4 x 24h and warning date by 3 x 24h. Those durations and Europe/London are test settings, not fixed product requirements.

State flow: active -> warning issued after threshold -> grace period from actual warning -> either authenticated heartbeat resets warning/pending release or continued inactivity allows release. Warning and release flags persist and suppress duplicates in normal sequential execution. The release test sends only a dummy message to the script owner's email and requires releaseTestMode=true. Release is one-time in prototype.

**Important:** date difference in the tested code is not necessarily the number of fully completed non-check-in calendar days. Decide whether to exclude the current incomplete day (recommended) and explicitly test midnight, DST, changing zones, missed schedules and exact warning/grace boundaries. Never release immediately simply because an overdue check runs; allow the actual warning/grace period first. Sending and persisting success are not atomic, so a crash can produce duplicate mail. Discuss durability/idempotency, ambiguous send outcomes, and safe recovery instead of claiming exactly-once delivery.

No actual authenticated heartbeat endpoint, saved recipient/message CRUD, attachments, recurring full lifecycle, automatic provisioning or Android client has been implemented/verified yet.

## 5. Proposed architecture (not implemented)

Android and optional Windows -> shared C# core/backend adapter -> HTTPS Apps Script API -> Script Properties (small state) + private Drive folder (messages/attachments) + daily time-driven trigger + MailApp. Independent server timing survives device loss, but Google account health and authorisation need monitoring.

Proposed logical API operations:
- health.check / heartbeat.record / heartbeat.status
- settings.get / settings.update
- messages.list / messages.get / messages.create / messages.update / messages.delete / messages.test
- attachments.upload / attachments.download / attachments.delete
- monitoring.pause / monitoring.resume / monitoring.status

Proposed Drive structure: StillHere/messages/<message-id>/message.json and attachments/, plus logs/. Use private folders and explicit IDs/ownership, bounded uploads, validated filenames and attachment references. User-configurable recipient list (one or more explicit To recipients, with group visibility confirmed), subject, body, attachments and per-message release policy. Treat each individual or group message as one independent delivery unit; validate and deduplicate the recipient list and keep verification, delivery, and retry state distinct per message. Google's precise scopes, quotas and attachment limits must be verified before implementation. Avoid broad Drive access if a narrower feasible approach exists.

Confidentiality: encryption in transit and at rest; evaluate application-level encryption and key release. An unattended sender must have access to content/decryption keys or use recipient-held keys. Do not claim zero knowledge without a validated design. Avoid plaintext credentials in email. Provide test-only recipients, confirmation, pause, reset and safe failure handling; no real legacy messages until safeguards are proven.

## 6. Next experiment — SH-009 (highest priority)

Investigate and demonstrate a non-technical setup wizard for user-owned backend provisioning on an ordinary Google account, without the developer running infrastructure or requiring a paid subscription.

1. Verify current official Google documentation for Apps Script API enablement, OAuth native-app/browser consent, project creation/update, versions/deployments, and scope/verification requirements. Previous discussion identified manual account-level Apps Script API enablement. Do not promise full automation or fee-free verification until verified.
2. Determine whether native C# can use a standard OAuth flow with PKCE and appropriate scopes, and how to handle Google Cloud project/client IDs without distributing confidential credentials. Use a separate disposable test backend, not the existing project; keep it disabled for sends except owner-addressed dummy tests.
3. Attempt creation of a standalone project, upload files/manifest, create version and web app deployment. Verify ownership, access type, returned URL, and persistence of URL during updating.
4. Determine how the end user authorises MailApp and trigger installation. Apps Script API project/deployment calls do not necessarily grant script runtime permissions or allow remote trigger function execution. Explicitly check whether a standard Cloud project is required for scripts.run and whether its restrictions make that route unsuitable for per-user deployments.
5. Demonstrate safe provisioning/pairing: bootstrap a fresh unique secret without exposing it in logs or URLs, verify authenticated ping, install a trigger through a supported owner-consented path, test and report. If unavoidable, document the minimal manual step(s) and guided fallback.
6. Establish upgrade, recovery, uninstallation, duplicate-deployment and trigger-cleanup strategies. Confirm test backend sends only to owner; no real data, no paid services.
7. Commit evidence, acceptance criteria and remaining blockers. A partial/manual path is still useful; do not mark full automation passed unless proven.

Useful official references (previously consulted; re-check as needed):
- https://developers.google.com/apps-script/api/concepts
- https://developers.google.com/apps-script/api/samples/manage
- https://developers.google.com/apps-script/guides/web
- https://developers.google.com/apps-script/guides/triggers/installable
- https://developers.google.com/apps-script/guides/services/quotas
- https://script.google.com/home/usersettings
- https://developer.android.com/topic/libraries/architecture/workmanager

## 7. Tests after SH-009

Expanded register includes Drive storage, attachments, message CRUD, multiple recipients, recurring daily monitoring, idempotency, failure handling, privacy and quotas, end-to-end lifecycle. Add concrete boundary and authentication tests, Android proof-of-life/battery/background restrictions, and backend health, recovery, upgrade and service/account longevity tests.

Do not introduce real content until the exposed test credential is rotated and access controls are tested. Real-world inactivity is ambiguous (hospital, travel, device theft, dead battery, OS restrictions); no email should assert death based only on missing heartbeats. The free service may change quotas, revoke consent, suspend an account or fail to execute. Provide visibility and alerts for failures; no unconditional long-term delivery guarantees.

## 8. Working conventions for the next session

- Continue one experiment at a time with Trevor. Provide exact code, manual instructions and expected results; wait for actual evidence before marking passed. Confirm inbox delivery separately from execution logs.
- Keep the public GitHub repository updated after each experiment, using the current file SHA for updates. Never commit personal recipient details, actual legacy messages, the screen recording, deployment identifiers or credentials.
- Use the repository as the authoritative development record and refresh this handover when milestones change. The separately downloadable copy can be added to the ChatGPT StillHere project's files to give new sessions context; later sessions should check the repository for newer results.
- No production deployment has been made. The current prototype code is in the user's editor and local console project. Capture a sanitised export of the actual Code.gs, manifest and C# project before refactoring; compare against test records. The repository test notes identify the tested logic but do not constitute an exact source snapshot.

**Historical resume point (superseded by backend checkpoint above):** SH-008 confirmed and recorded. SH-009 then demonstrated core automated provisioning, runtime consent, unattended delivery and key pairing; resume SH-010. 

