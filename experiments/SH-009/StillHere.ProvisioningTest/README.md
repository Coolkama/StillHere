# SH-009B/C - C# provisioning experiment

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

No credentials or access tokens are written by this app or logged. The app requests online access only; no refresh token is needed. If the result is ambiguous, check the account dashboard before retrying. For test account cleanup, remove the disposable project in the owner account and only then remove the local state record. Do not delete other projects.

## Status

SH-009B passed: the user confirmed successful OAuth, successful automated project creation and the created project appearing in their Apps Script account. SH-009C live deployment remains pending. Windows is an initial management API test platform; Android OAuth integration remains separate.
