# In My Absence

The native C#/.NET Android product development line, not another disposable APK. This is the first **inert development preview**, based on the proven SH-023/024C and SH-024B components. The product identity, local state namespaces and signing certificate must stay stable across subsequent builds. See [signing](docs/Signing.md) before installing anything.

- Guided owner-approved Google creation and separate private/public deployments, automatic one-time enrolment and persisted Android Keystore-wrapped device key.
- Local optional Android Usage Access observation, only lock-screen dismissal candidates; user explicitly opts into preview sync. Manual preview remains available without Usage Access.
- Durable single-event outbox, network-constrained WorkManager and authenticated exact-timestamp receipt. Automatic candidates blocked on missing permission, coverage gaps, old/future times, duplicates, and clock discontinuities. A dropped/uncertain response is never assumed acknowledged.
- Signed inert simulation marker can be armed in the app and cancelled by a later accepted preview event. No real warning, message, attachment, recipient, trigger, release, or mail operation exists.
- Product identity and approved icon, calm interface and redacted diagnostics; Google-managed permission screens remain. The backend is a new isolated preview and does not alter previous test resources.
- Build and tests PASS: 106 mock protocol assertions, 32 C# assertions and Android packaging on free public runner [52820715930](https://github.com/Coolkama/StillHere/actions/runs/52820715930), source `ffc280ca411ac9fd53717fd8937da1993a6ecfc1`, package com.coolkama.inmyabsence/versionCode 2; signed publication skipped deliberately. Compile warnings include Android binding nullability and obsolete Preserve annotations. New integrated live phone/Google evidence, permanent signer setup and actual APK upgrade test pending.

## Build and test

```sh
node product/tests/protocol.test.cjs
dotnet run --project product/tests/InMyAbsence.Core.Tests
dotnet build product/src/InMyAbsence.Android -c Release
```

.NET 10 Android workload and Android SDK required. Do not sideload a locally debug-signed build under the product app ID. The GitHub workflow builds using the standard free public runner, no cache/artifact upload, and only creates a draft APK after explicit stable-key signing. Build and runtime tests are separate.

## Live acceptance for this preview

1. Connect a **test** Google account, approve runtime scopes; confirm automatic native return and saved-key reconnection. Check no trigger or email is created.
2. Arm a simulated marker and manual check-in; confirm server acknowledgement and exactly one cancellation.
3. Enable Usage Access specifically for In My Absence, opt into automatic preview, arm a new marker, lock/unlock after arming, allow WorkManager to scan. Confirm only a new unlock candidate is sent, and exact observed time retained (not receipt time); wake and foreground transitions alone do not count. Do not infer owner identity.
4. Repeat with airplane mode, close app and restore connectivity; check pending vs acknowledged; duplicate receipt does not recount; no OAuth or web page needed for activity. Android background work is best-effort, not exact 15-minute scheduling.
5. Revoke Usage Access and confirm gap/no automatic submission; restore access and verify no backfill across gap. Stop observation and ensure pending auto candidate is discarded locally (cannot retract an already acknowledged event). A bounded exhausted/uncertain outbox stays visible until explicitly discarded.
6. Install the next product build over this one using the same signing certificate and higher version code; verify all previously accepted records, private backend and wrapped device key persist. Never use real message content during this test.

## Still to implement and verify

Full approved onboarding wizard, contact picker and message editor, secure draft and attachment storage, scoped credentials/rotation/recovery, production consent verification, private backend upgrades/migrations/rollback and cleanup, warning/grace policies, real consenting-inbox tests, resilient quotas/long-term reliability, production security/privacy review. Absence of phone activity is not evidence of absence and cannot cause release in this preview.
