# SH-009B — C# provisioning experiment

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

Verify that an Apps Script project with the generated title appears in the account's Apps Script dashboard. This experiment does not upload source, create deployments, send mail, or install triggers. The private project ID and title are recorded locally in `%LOCALAPPDATA%\StillHere\ProvisioningTest\sh009-state.json`; the program refuses to create another project while that file exists. Do not put that file in Git or paste its contents into a chat.

No credentials or access tokens are written by this app or logged. The app requests online access only; no refresh token is needed. If the result is ambiguous, check the account dashboard before retrying. For test account cleanup, remove the disposable project in the owner account and only then remove the local state record. Do not delete other projects.

## Status

Built locally using .NET SDK 9.0.321 (zero warnings and errors). Live OAuth and project creation have not yet been demonstrated. Windows is an initial management API test platform; Android OAuth integration remains separate.
