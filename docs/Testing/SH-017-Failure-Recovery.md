# SH-017 — Failure recovery, retries and backend health

**Status (28 December 2026): live bounded synthetic failure recovery PASS.**

## Test boundary

- Existing isolated project, SH-016 synthetic ledger PASS and zero triggers prerequisite. Prior ledger records/counters validated and fingerprinted read-only throughout. Three uncertain synthetic deliveries remain blocked. No real data, actual service outage, email, recipient, new trigger, Drive write or real monitoring.
- Existing public SH-014A immutable version/health 0.0.6, paired ping and signed recipient PASS (including original storage) checked before and after private deployment; this establishes the observed public endpoint and prior storage health, not a general service SLA. Owner-only health report separately identifies actual control-plane response from simulated service health. No new OAuth scopes; no external network call in the probe.
- Explicit owner action runs fixed simulated read cases under script lock, persists attempt counters independent of result histories. Up to 3 attempts for a retryable read, 100/200 ms test-only exponential delays. Distinguish transient failures from authorization, permission, quota and permanent failure; don't retry writes here. No claim that all production HTTP/service exceptions are classified by these fixtures. Production retry-after, jitter, execution budgets, idempotent writes, quota/reset schedules and actual provider behavior require later tests.
- A fresh separate server invocation explicitly checks the previously exhausted outage with one safe read after simulated availability returns. Recovery of read access does not clear previous uncertain deliveries or imply permission/quota/permanent issues were resolved. Health remains READ_RECOVERED_ACTION_REQUIRED and delivery remains disabled.

## Fixtures

| Case | Simulated responses | Attempts before recovery | Result |
|---|---|---:|---|
| TRANSIENT | 503, 429, 200 | 3 | RECOVERED |
| TIMEOUT | thrown read timeout, 200 | 2 | RECOVERED |
| OUTAGE | 503, 503, 503, then 200 on explicit later check | 3 | RETRY_BUDGET_EXHAUSTED |
| UNAUTHORISED | 401, unused 200 | 1 | AUTHORIZATION_REQUIRED |
| FORBIDDEN | 403, unused 200 | 1 | PERMISSION_REQUIRED |
| PERMANENT | 404, unused 200 | 1 | PERMANENT_FAILURE |
| DAILY_QUOTA | synthetic daily quota, unused 200 | 1 | QUOTA_DEFERRED |

## Live procedure

1. Confirm SH-016 PASS and zero triggers. Run `dotnet run -- recovery-probe-deploy` in the existing test project with management OAuth and type `RECOVERY`. Exact previous private and public assets checked; updates private owner page only. If deployment attempt unrecorded, the same command performs GET-only recovery; completed record reopens the page without management OAuth.
2. On owner page READY click **Run simulated failures**. Expect STAGED / DEGRADED and read counts 3,2,3,1,1,1,1 (12 total). No further automatic retry after the exhausted first budget.
3. Click **Verify recovery in new execution** (can reopen page). Expect PASS, freshExecutionVerified true, recovery OUTAGE AVAILABLE, read counts 3,2,4,1,1,1,1 (13 total), priorLedgerIntact true, uncertainDeliveriesStillBlocked=3, automaticDeliveryRetries=0, totalTriggers=0, realDeliveryEnabled=false, realMonitoringEnabled=false, actualExternalServiceHealthVerified=false. Repeated stage/verify returns durable result without new calls. Report sanitized status JSON only. Stop on unexpected state; don't clear counters or attempt ambiguous writes.
4. Live synthetic behavior proves persistence and bounded retries in Apps Script, not a provider failure or retry SLA. No actual release operation is present.

## Evidence

- .NET build PASS, zero warnings/errors.
- `node RecoveryAssets.test.cjs` PASS: 11 mocked scenarios, including transient/timeout/backoff, exhausted budget and later read, terminal auth/permission/permanent/quota, unchanged prior uncertain ledger, fresh VM, owner/lock/trigger/prerequisite guards and uncertain property write/corrupt/orphan state.
- SH-016 ledger, SH-015 monitoring and SH-014A recipient offline regressions passed.
- Live synthetic probe PASS (see result below). Real provider failure/reconciliation, revocation, real outage health monitoring and Android recovery integration still untested.

## Final live result — PASS

User-reported status PASS: TRANSIENT 503/429/200 with 100/200 ms delays, TIMEOUT/200 with 100 ms delay, OUTAGE three 503 responses then budget exhausted and one later independent 200 AVAILABLE. UNAUTHORISED 401, FORBIDDEN 403, PERMANENT 404 and DAILY_QUOTA each stopped after one attempt without a delay. Read counts 3,2,4,1,1,1,1 (13 total); freshExecutionVerified=true; simulatedHealth=READ_RECOVERED_ACTION_REQUIRED. Prior ledger intact, all three uncertain deliveries still blocked, automaticDeliveryRetries=0, zero triggers, realDeliveryEnabled=false and realMonitoringEnabled=false. Actual control plane reachable; actualExternalServiceHealthVerified=false. This confirms synthetic recovery in a real Apps Script execution, not actual provider outages/reconciliation. Continue SH-018 data encryption, key release and privacy.
