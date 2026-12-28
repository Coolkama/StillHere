# SH-015 — Recurring monitoring and calendar boundaries

**Status (28 December 2026): live calendar PASS (22/22); initial daily registration failed before recurrence; diagnostic revision prepared.**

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
