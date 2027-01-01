# In My Absence (formerly StillHere)

A user-owned personal check-in and conditional message-release application. Prepare individual or shared messages and attachments, with warnings and a grace period before any eligible release. A missed check-in does not establish why someone is unavailable.

**Current checkpoint (1 January 2027): native Android IMA-PREVIEW-17 / 0.5.3-preview, versionCode 24.** On the owner's Samsung S25 Ultra, fresh onboarding, Google connection, optional automatic check-in setup, empty encrypted workspace synchronisation and manual preview check-in passed. The integrated owner-only delivery test has not yet been run. Real unattended monitoring and recipient delivery are disabled; use fictional test data only.

## Start here

- [Current project handover](HANDOVER.md) — next session's starting point, current live evidence, remaining release gates and user decisions.
- [Native Android product: implementation and test history](product/README.md) — active development line on `product/in-my-absence`.
- [Stable signing and build instructions](product/docs/Signing.md).
- [Preview 17 signed CI run](https://github.com/Coolkama/StillHere/actions/runs/53144015169) — 419 backend and 155 C# assertions, Android compile and permanent signer PASS. APK available to the owner in the private draft release.

**Next:** leave this installation in place and exercise the complete fictional-message lifecycle (review, attachment, nonempty workspace sync, owner-only warning/reminder/message inbox test and inert release cancellation). Do not repeat accepted onboarding unnecessarily. Google consent verification, daily activation and safety/recovery remain public-release blockers.

## Architecture

- Native C#/.NET Android; Windows optional.
- Independent Google Apps Script backend, Drive and MailApp within each user's own Google account; £0 developer-funded infrastructure goal.
- Encrypted device workspace and server-readable encrypted owner-only Drive copy; authenticated HMAC connection and activity receipts. This is not zero-knowledge encryption.
- Optional qualifying unlock-based activity and manual check-ins. Server-side daily monitoring is intended but not active in the preview.
- Mandatory safe closure, bounded known-condition recovery, warning/grace and release safeguards prior to production.

## Historical design and experiment records

- [Name decision and preliminary IP searches](docs/Name-and-IP-Search.md) — approved working name In My Absence; technical identifiers retain legacy names where necessary.
- [Backend experiment register](docs/Testing/Test-Register.md), [SH-009 C# provisioning test](experiments/SH-009/StillHere.ProvisioningTest).
- [UI prototype and product design](docs/UI-Prototype.md), [approved standalone v7 prototype](prototypes/ui/StillHere-v7.html) (example data, unconnected), [branding assets](prototypes/ui/assets/).

No real confidential content, personal identifiers, API credentials or live Google deployment URLs belong in this public repository. Earlier experiment records are historical, not the current implementation.
