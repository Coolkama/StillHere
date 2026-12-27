# SH-009 — Personal backend provisioning and OAuth

**Status:** In progress — official-documentation review completed; practical tests not yet performed.
**Started:** 27 December 2026.

## Objective

Prove that a local client can provision a new standalone Google Apps Script backend owned by an ordinary Google account, with no developer-hosted service or paid infrastructure. Keep the existing SH-001–008 backend untouched. No real recipients or legacy data.

## Documented findings (not observed results)

- The Apps Script management API supports creating standalone projects, replacing source content (including the required `appsscript` manifest), creating immutable versions, and creating/updating deployments. Project management needs `https://www.googleapis.com/auth/script.projects`; deployment management needs `https://www.googleapis.com/auth/script.deployments`. These broad management grants must be requested only when needed.
- An application's Cloud project must have the Apps Script API enabled and OAuth credentials configured. The owner must separately enable Apps Script API access in their Apps Script dashboard. This setting permits management by individually authorised apps; it does not give arbitrary apps access without consent.
- Desktop OAuth can use system-browser authorisation, PKCE, state validation and loopback redirect. Android must use an Android-supported authorisation method rather than reuse the desktop loopback flow. Test-only external OAuth projects have tester restrictions and short-lived refresh tokens; distribution requirements and scope classification must be checked in the consent configuration.
- The Apps Script API supports deployment configuration and returns web app entry-point details. Test whether a manifest with `webapp.access = ANYONE_ANONYMOUS` and `webapp.executeAs = USER_DEPLOYING` produces the expected callable URL. Anonymous ingress is a quota-abuse risk; no private content or actions may be exposed without authentication.
- `scripts.run` requires a shared **standard** Google Cloud project for script and caller, API-executable deployment, and runtime-scope authorisation. A standalone project with its default Apps Script Cloud project does not satisfy this requirement. Do not link users' backend execution to a developer-controlled Cloud project without an explicit architecture decision.
- Management OAuth consent must not be assumed to grant MailApp or ScriptApp runtime permissions to the provisioned script. Test a separate owner-consented initialisation path. If it needs a manual editor/deployment action, document that as a fallback rather than claiming invisible provisioning.
- No persistent management refresh token is needed in the initial experiment; minimise credentials, never print or commit tokens or secret material. A disposable management authorisation may later be revoked without assuming that it also revokes the script's independent runtime permissions; test that distinction.

## Practical sequence and acceptance evidence

| Step | Test | Status |
|---|---|---|
| SH-009A | Enable account-level Apps Script API access; create isolated OAuth test client with only two management scopes | Configured — owner confirmed account/API activation and desktop client download; console showed External/Testing, one test user and both scopes classified sensitive (not restricted) |
| SH-009B | Authenticate using local C# desktop client and create new standalone test project in user's account | In progress — [test client](../../experiments/SH-009/StillHere.ProvisioningTest/README.md) built on .NET 9.0.321, 0 warnings/errors; owner observed successful browser OAuth, token exchange and both scopes granted; initial project creation returned HTTP 403/PERMISSION_DENIED because account-level Apps Script API access was disabled; after enabling it in the same account, the user confirmed successful automated creation and the project appearing in their dashboard. Passed |
| SH-009C | Upload harmless JSON health endpoint and manifest, create version and deploy; verify actual entry point and anonymous behaviour | Passed — user observed source and manifest upload, immutable version 1, versioned web deployment, ANYONE_ANONYMOUS / USER_DEPLOYING configuration, and matching health JSON from anonymous GET with no Google credentials |
| SH-009D | Update the existing deployment to a second version; verify URL stability | Passed — user observed version 2, unchanged deployment ID and /exec URL, and anonymous GET on original endpoint returned 0.0.2 |
| SH-009E | Verify separate owner runtime consent, fresh secure pairing and one-off trigger/email to owner only | In progress — E1 owner-only web app deployed automatically as version 3 (MYSELF / USER_ACCESSING); anonymous request did not return JSON; original public /exec still returned 0.0.2. Owner observed the separate unverified-app warning and granular consent for send mail and unattended execution, with identity consent also shown. E1 passed: user returned success=true, ownerIdentityAvailable=true, mailQuotaAvailable=true, triggerAccess=true, existingTriggers=0 after browser consent. E2 passed: private setup showed ARMED and exactly one test trigger; user closed the page, confirmed receiving the owner-addressed dummy email, then reopened it and observed SENT with zero test triggers. E3 passed: user confirmed private pairing, hidden key input, local Windows DPAPI protection, public HMAC deployment on existing URL, valid signed ping acceptance and rejection of identical replay, changed payload/nonce and missing auth. Prototype uses client-side Web Crypto in an owner-only page, one-time manual transfer into hidden console, Windows current-user DPAPI local protection, shared script properties and a separate public HMAC ping version. Production key recovery/revocation, Android secure storage and threat model remain open |
| SH-009F | Verify unattended execution and cleanup/rollback, including removing test triggers and deployment; document Android approach, distribution constraints and manual fallback | In progress — one-off trigger cleanup verified in E2; F1 passed: a new console invocation decrypted the saved current-user Windows DPAPI key and authenticated a fresh ping without reading OAuth credentials, access token, browser consent or cookies. A separate grant-revocation test, deployment cleanup/rollback and production distribution constraints remain |

Record reproducible observations and redacted errors per step. Start with a harmless project; add runtime scopes only when testing runtime authorisation. Abort before adding billing/payment details or exposing secrets. Do not modify the original prototype. No real monitoring or message release.

## Initial user action

Open https://script.google.com/home/usersettings with the intended test Google account. Identify the Google Apps Script API access setting and enable it if disabled, only if comfortable with the account-wide management permission model. No access token, client ID/secret, deployment URL or screenshots containing them are needed for this step.

## Official references

- [Enable API and owner access](https://developers.google.com/apps-script/api/how-tos/enable)
- [Create project](https://developers.google.com/apps-script/api/reference/rest/v1/projects/create)
- [Update project content](https://developers.google.com/apps-script/api/reference/rest/v1/projects/updateContent)
- [Create version](https://developers.google.com/apps-script/api/reference/rest/v1/projects.versions/create)
- [Create deployment](https://developers.google.com/apps-script/api/reference/rest/v1/projects.deployments/create)
- [Update deployment](https://developers.google.com/apps-script/api/reference/rest/v1/projects.deployments/update)
- [Web app manifest](https://developers.google.com/apps-script/manifest/web-app-api-executable)
- [Execute functions](https://developers.google.com/apps-script/api/how-tos/execute)
- [Standard Cloud projects](https://developers.google.com/apps-script/guides/cloud-platform-projects)
- [Desktop OAuth](https://developers.google.com/identity/protocols/oauth2/native-app)
- [Loopback migration](https://developers.google.com/identity/protocols/oauth2/resources/loopback-migration)
- [OAuth policy and verification](https://developers.google.com/identity/protocols/oauth2/production-readiness/policy-compliance)
- [OAuth scopes](https://developers.google.com/identity/protocols/oauth2/scopes)
- [Sensitive-scope verification](https://developers.google.com/identity/protocols/oauth2/production-readiness/sensitive-scope-verification)

**Result:** Not passed. This document records the documentation investigation and planned practical evidence, not a validated provisioning implementation.
