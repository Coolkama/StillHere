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

## Live product preview checkpoint — 31 December 2026

- First permanently signed APK: [run 52864322929](https://github.com/Coolkama/StillHere/actions/runs/52864322929), commit `3c1b32c259e0f430d0b53435fda362e288c1383b`, versionCode 6, versionName 0.1.0-preview. Standard free hosted runner; all tests/packaging/signature checks and draft publication passed. The earlier signed build had actually signed correctly but failed an outdated certificate-output parser; now strictly checks the one pinned certificate with the new apksigner output. Owner installed from the private draft. Permanent Android OAuth client registered once in the existing developer Cloud project; initial generic permission refusal resolved without rebuilding or reinstalling.
- Live Samsung phone: guided setup complete, one management consent, one browser return/resume, verified private storage/runtime and anonymous private access refusal, wrapped enrolment key replaced by derived key, signed negative checks passed, no manual pairing. Normal signed preview events did not request additional Google authorisation.
- Manual and automatic unlock candidate acknowledgement, inert cancellation, offline queue (zero network attempts while offline), recovery and two distinct subsequent accepted events with only one cancellation; observed latest timestamp, exact signed response validation and emptied queue. Aggregate diagnostics do not expose each prior ledger entry independently. Missing Usage Access was detected; no candidate or cancellation inferred. Manual activity still worked without Usage Access. Restoring it re-established coverage without backfill; a fresh unlock was acknowledged and cancelled the newly armed marker. Final observed baseline: connected, setup complete, no pending mutation or activity, accepted 6, cancellations 4, candidate count 5, gap count 1, usage access granted, observation enabled, one interactive management grant. All real monitoring and delivery remained disabled.
- **Next:** version 0.1.1-preview (diagnostics IMA-PREVIEW-2), version/diagnostics-only update; no backend, app ID, signing key, preference, outbox or Keystore changes. The live upgrade must confirm persisted connection, prior counters, permissions and continued signed operation without new setup. Do not uninstall or clear application storage. Stop-observation/queued-event discard, forced closure persistence and broader reliability tests remain to be verified in this integrated build; do not infer production readiness.

## Permanent APK install-over-update — 31 December 2026 (PASS)

[Signed workflow 52872950420](https://github.com/Coolkama/StillHere/actions/runs/52872950420), source `8f5b5dd4d73f7f1d90133a2e025902fbb53c98f2`: package com.coolkama.inmyabsence, versionCode 7, versionName 0.1.1-preview, same pinned permanent signing certificate as versionCode 6. All tests, package checks, signer verification and private draft release passed. Owner installed update over existing app; IMA-PREVIEW-2 diagnostics show setup complete, connected, wrapped key, original observation session, Usage Access still granted, observation enabled, six accepted activities/four simulated cancellations, five candidates and one historical gap, no pending activity. After explicit Verify connection, SuccessfulChecks increased from 1 to 2, connected and all previous safe-state checks true, AuthInteractive remained 1, AuthSilent 0, BrowserReturns 1. Fresh authenticated backend re-verification with persisted key passed without rerunning provisioning or consent. No real monitoring or delivery. This is a version-only upgrade; data schema migration, backend updates in the integrated app, interrupted migration and recovery remain separate tests. Next build out approved native onboarding/dashboard and draft editor, keeping all release/delivery functionality disabled until individually tested.
