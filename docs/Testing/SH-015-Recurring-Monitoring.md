# SH-015 — Recurring monitoring and calendar boundaries

**Status (28 December 2026): bounded SH-015 live PASS — 22/22 calendar tests, daily registration, three recurring executions, verified cleanup.**

## Scope

No actual monitoring, heartbeat updates, real messages, Drive changes, warning emails, or delivery. SH-014A passed. At the user's agreement, actual one-email group To-header/attachment delivery (SH-014B) is deferred to consenting-inbox end-to-end testing, not marked passed.

- Exact public SH-014A version and same URL preserved; verify immutable assets, health 0.0.6 and fresh signed recipient PASS before and after private deployment.
- Update original owner-only setup with explicit management OAuth and confirmation. Source requests only user email identity and script trigger access, not mail, Drive or HTTP. No triggers installed on deployment. HEAD must remain this exact code while either probe is pending.
- Script stores only SH-015 synthetic state/count/UTC tick times + owner identity hash. Tests use fixed simulated dates and never invoke delivery functions.
- Owner explicitly starts; verify no existing owner-visible project triggers, prior fixture cleanup and all calendar checks. Register a noon Europe/London daily time-driven probe, verify its registration and immediately delete it. Register one recurring one-minute trigger, require matching trigger UID and owner, lock access, count no more than one tick per UTC minute. Run calendar tests on each tick, stop after three successful ticks and remove test triggers. If execution arrives after 15-minute deadline, stop and clean up; this is not an independent watchdog. Cancel button attempts deletion of only named SH-015 test triggers; check actual zero count. Do not deploy other code until cleanup verified.
- Calendar policy is provisional from SH-007/008: count changes in local calendar dates, not elapsed 24-hour intervals, using UTC instants and explicit timezone. This means two calendar-day changes need not equal 48 elapsed hours. Confirm the final grace-period interpretation before production. Eligibility classification is inert and requires a recorded successful warning from the same inactivity period, threshold/grace boundaries, no fresh check-in or pause.
- Google ClockTriggerBuilder documents recurring daily/minute registration and timezone selection; exact firing times are not guaranteed: https://developers.google.com/apps-script/reference/script/clock-trigger-builder

## Live procedure

1. Run `dotnet run -- monitoring-deploy` via the existing .NET test project after SH-014A PASS and consent to management OAuth. Type `MONITORING` only after preflight passes. If an unrecorded attempt exists, this command instead performs GET-only recovery; no new source upload/version/deployment update. A completed local record reopens the private page without management OAuth.
2. Owner browser page should show READY, 22/22 calendar assertions, zero test and total triggers. Review runtime consent if prompted. Click **Start three-tick test** once. Expect ARMED and dailyRegistrationVerified true; one test trigger. Close/reopen page or check status after a few minutes. The test does not rely on a browser remaining open.
3. PASS requires all 22 calendar fixtures successful, daily registration verified, three distinct UTC-minute ticks, zero test and total triggers, deliveryEnabled and realMonitoringEnabled false. Report the status JSON only. On uncertain status, use Check status / Cancel and remove test triggers, verify zero, and stop. If necessary inspect owner Apps Script trigger dashboard. Never retry ambiguous creation or deploy new HEAD while any probe remains.

## Evidence

- .NET build PASS (zero warnings/errors).
- `node MonitoringAssets.test.cjs` PASS: 22 calendar assertions, ten mocked trigger/state scenarios (including duplicate suppression, owner/identity failure, prior-state guard, unrelated trigger guard, cancel, expiry and ambiguous creation/deletion). SH-014A mocked regression PASS.
- Live initial probe: 22/22 calendar fixtures passed in Apps Script; status FAILED_OR_UNKNOWN, dailyRegistrationVerified=false, successfulTicks=0, testTriggers=0, totalTriggers=0, deliveryEnabled=false and realMonitoringEnabled=false. Failure occurred before the daily-registration success marker was persisted; exact failing operation was not recorded. This is not an early status check (ARMED would mean pending). No retained triggers observed; actual daily registration and repeated unattended executions remain pending.
- Diagnostic revision build PASS (zero warnings/errors); original 22 calendar / ten mocked scenarios and six new diagnostic scenarios passed, plus SH-014A regression. Phase-specific sanitized error, bounded read polling of trigger list after creation/deletion, and prior failed state preserved. No blind repeat creation.

### Live diagnostic procedure

Confirm latest original status still reports zero total/test triggers. Run `dotnet run -- monitoring-diagnostic-deploy`, management OAuth, then `MONITORDIAG` only after exact prior source/private deployment and public SH-014A PASS are verified. The same command reopens the page if deployed; incomplete attempts take GET-only recovery. No triggers are created by deployment. New owner-only page permits one explicit diagnostic attempt only if original run FAILED_OR_UNKNOWN, zero ticks, no daily success, matching owner, prior synthetic state and zero current triggers. Click **Run one diagnostic three-tick test** once if READY. Inspect `phase`, `errorCode`, daily return/visibility/removal booleans and eventual three-tick/zero-trigger status; report sanitized JSON. Stop on failure, confirm all triggers removed, and do not change HEAD while active.
- Actual daily firing over consecutive days, across DST while scheduled, production delivery/cancellation, retries, quotas, durable duplicate-send prevention, device heartbeat integration and safety checks are not established by this probe.

### Diagnostic result and separate recurrence-only procedure

- User's live diagnostic JSON: phase `DELETE_DAILY`, `dailyTriggerReturned=true`, `dailyTriggerObserved=true`, `dailyRemovalObserved=false`, `dailyRegistrationVerified=false`, `errorCode=UNCLASSIFIED_GOOGLE_OR_SCRIPT_ERROR`, status `FAILED_OR_UNKNOWN`, zero test/total triggers and zero ticks, 22/22 calendar checks. Delivery and real monitoring remained false. Daily registration and visibility are demonstrated; exact deletion error cause unknown, subsequent status observed no retained trigger. A successful deletion response was not demonstrated. Do not recreate the daily probe.
- After confirming current status still shows zero total/test triggers, run `dotnet run -- monitoring-recurring-deploy`, management OAuth, then type `RECURRING`. Exact prior diagnostic assets and unchanged public SH-014A signed PASS checked. New owner page permits one explicit recurrence-only run only if the previous diagnostic record matches the observed delete-phase failure, returned/listed daily trigger, zero prior ticks, matching owner and current zero triggers. Previous records unchanged. No new daily trigger creation. Click **Start recurrence-only test** on READY; `dailyRegistrationPreviouslyObserved=true`. Wait for three separate minute ticks; `dailyRemovalIndependentlyVerified=true`, `cleanupVerified=true`, `successfulTicks=3`, `testTriggers=0`, `totalTriggers=0`, PASS. Deletion uses fresh enumerated trigger handle and bounded read checks with a second confirmation, retaining any sanitized deletion error. If a trigger remains after cleanup, status is CLEANUP_REQUIRED, no additional ticks are processed; cancel/verify or inspect dashboard. Do not change HEAD while pending.
- .NET build zero warnings/errors; seven additional recurrence-only mocked cases PASS (including deletion that reports error after actually removing trigger, still-present-trigger cleanup recovery, prior phase mismatch, unrelated trigger guard, failed creation and cancellation). Original 22 calendar fixtures, ten trigger mocks, six diagnostics and SH-014A regression all PASS. Live recurrence subsequently passed; actual daily firing is not proved.

### Final live result — PASS

User-reported status `PASS`, phase `CLEANUP_VERIFIED`, 22/22 calendar checks with no failures, `dailyRegistrationVerified=true`, `dailyRemovalIndependentlyVerified=true`, `successfulTicks=3`, `cleanupVerified=true`, `testTriggers=0`, `totalTriggers=0`, `cleanupDeletionError=null`, `errorCode=null`. Delivery and real monitoring remained disabled; prior diagnostic preserved. UTC tick times:

| Tick | UTC | Interval |
|---|---|---|
| 1 | 2026-12-28 20:51:48.109 | — |
| 2 | 2026-12-28 20:52:48.220 | 60.111 s |
| 3 | 2026-12-28 20:53:48.903 | 60.683 s |

Daily registration and actual repeated execution/cleanup were demonstrated separately; no claim of exact scheduling precision or actual daily firing across days/DST. The prior daily delete exception remains unexplained, but no retained trigger was observed and subsequent recurring cleanup completed without an error. No real monitoring or email delivery. Proceed to SH-016, durable duplicate-delivery prevention (synthetic fault injection before any real delivery).
