# SH-009B/C/D/E1/E2 - C# provisioning experiment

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

### SH-009C - upload and deploy

After SH-009B succeeds:

```powershell
dotnet run -- deploy
```

The tool obtains fresh OAuth consent and verifies the recorded project's title, ID and blank source before allowing mutation. Type `DEPLOY` only if you want to expose the harmless public health endpoint. It uploads a manifest and `doGet`, creates a version and deployment, verifies the returned web app configuration, and calls the `/exec` endpoint without credentials or cookies. No email, trigger or personal data is involved. The deployment identifier and URL are recorded only in local app data, not stdout or Git. If any operation is ambiguous or fails, inspect the remote project before deciding how to resume; an attempt marker prevents duplicate deployments or versions.

### SH-009D - upgrade the same deployment

After SH-009C succeeds:

```powershell
dotnet run -- upgrade
```

The client verifies the existing test project, unmodified source and original deployment. Type `UPGRADE` to upload health JSON version 0.0.2, create a new immutable script version and update the existing deployment in place. The test verifies that the deployment identifier, public endpoint URL and permissions are unchanged and that an anonymous GET to the original URL returns the new version. No new deployment is created. An attempt marker prevents blind retries after a partial or ambiguous result.

### SH-009E1 - owner-only runtime consent

After SH-009D succeeds:

```powershell
dotnet run -- runtime
```

Type `RUNTIME` after the existing project and deployment are verified. The tool stages an immutable version containing a runtime permission check, then attempts a **separate** web deployment configured `MYSELF` / `USER_ACCESSING`. No existing public web deployment is updated. It checks that anonymous access does not return JSON and that the original public endpoint still returns 0.0.2. It opens the private setup URL in the owner's browser; the owner may need to grant script runtime permissions to check their identity, email quota and installed triggers. No email or trigger is created. Report only the resulting JSON status or error text, without the address bar, personal account details or credentials. A local attempt marker prevents duplicate deployments. If API creation or browser consent is blocked, inspect the owner-only deployment and use a documented manual editor fallback rather than exposing an unrestricted privileged endpoint.

### SH-009E2 - owner-only one-off test

After the browser returned successful E1 identity, mail-quota and trigger-access checks:

```powershell
dotnet run -- timer
```

Type `TIMER` to upload the test page and handler, create a new version and upgrade the existing **private** setup deployment. The public health deployment stays on 0.0.2. The private page only schedules a one-off owner-addressed dummy email when the owner explicitly presses its schedule button. It checks the owner identity and quota, prevents multiple attempts, and allows cancelling an armed trigger. The handler requires its matching trigger UID and owner identity, persists a sending marker before the mail call and attempts cleanup even on failure; it does not promise exactly-once delivery. Do not change HEAD while the trigger is pending. Close the page if desired and wait for the inbox delivery. Reopen the owner-only page or check status to verify `SENT` and zero test triggers. If send outcome is uncertain, do not automatically retry.

No credentials or access tokens are written by this app or logged. The app requests online access only; no refresh token is needed. If the result is ambiguous, check the account dashboard before retrying. For test account cleanup, remove the disposable project in the owner account and only then remove the local state record. Do not delete other projects.

## Status

SH-009B passed: the user confirmed successful OAuth, successful automated project creation and the created project appearing in their Apps Script account. SH-009C passed: user observed source upload, version 1, deployment, expected anonymous owner execution configuration and valid anonymous health JSON. SH-009D passed: version 2, original deployment ID and URL unchanged, original unauthenticated endpoint returned version 0.0.2. SH-009E1 passed: user consented to script runtime permissions in the owner-only web app and received successful identity, mail quota and trigger-access checks with zero triggers. SH-009E2 one-off execution is pending. Windows is an initial management API test platform; Android OAuth integration remains separate.
