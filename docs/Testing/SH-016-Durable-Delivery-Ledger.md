# SH-016 — Durable duplicate-delivery prevention

**Status (28 December 2026): live bounded synthetic ledger and replay prevention PASS.**

## Scope and safety contract

- SH-015 bounded live PASS and verified clean trigger state prerequisite. Same isolated project; original public SH-014A deployment and signed PASS verified before and after. Only the private setup page is updated with explicit owner confirmation. No actual transport, recipients, messages, attachments, email permissions, new triggers or real monitoring. Existing private identity/trigger-read scopes only.
- A stable synthetic logical delivery ID and revision bind a durable Script Properties ledger record. Script lock serializes calls; write and read back the SENDING marker before one simulated transport call. The mock is deliberately non-idempotent: every call increments a separately persisted simulated receipt counter. A failed preflight has zero attempts and is eligible for a subsequent controlled retry; SENT, SENDING and UNKNOWN are fenced against repeat attempts. No arbitrary IDs or revisions.
- Fault injection throws before and after the simulated transport and on an ambiguous response. Simulated exceptions leave the relevant marker or UNKNOWN state; they do not actually terminate Google's process. Separate live server executions read persisted records and attempt replays. Mock VM tests recreate the execution context and inject ambiguous property writes. Durable attempt marker and external send cannot be one atomic transaction in production.
- This is a conservative **at-most-one transport attempt** strategy, not exactly-once email delivery. If a crash occurs after the marker but before the transport, the message may never have been sent. That is intentional fail-closed behaviour: do not automatically retry an uncertain outcome. Later production reconciliation, clear user-facing status/controlled manual intervention, durable storage capacity, concurrency across all real entry points, mail/provider semantics and failure recovery need further design/validation. An ambiguous warning is not evidence of successful warning issuance and must not make a release eligible.

## Live procedure

1. Complete SH-015 PASS/zero triggers. Run `dotnet run -- ledger-deploy` with management OAuth; type `LEDGER`. Existing attempt marker switches to GET-only deployment recovery; completed local record reopens owner page without OAuth. Deployment itself creates no synthetic records.
2. Owner-only setup shows READY, no triggers and all five fixtures EMPTY. Click **Stage simulated deliveries**. Expect STAGED with three simulated receipts and this durable state:

| Fixture | Ledger | Attempts | Simulated receipts |
|---|---|---:|---:|
| NORMAL | SENT | 1 | 1 |
| BEFORE_CALL | SENDING | 1 | 0 |
| AFTER_CALL | SENDING | 1 | 1 |
| AMBIGUOUS_CALL | UNKNOWN | 1 | 1 |
| PRECHECK | PRECHECK_FAILED | 0 | 0 |

3. Close and reopen the same owner page if desired (same command); click **Verify durable replay protection** in a separate Apps Script invocation. Verify two repeat attempts for each uncertain case blocked, normal duplicate attempts refused, invalid IDs/revisions rejected, and definite preflight failure retried exactly once. Only PRECHECK changes to SENT with one attempt/receipt. Final PASS requires four simulated receipts over five fixtures, three duplicate refusals, six uncertain refusals, freshExecutionVerified and precheckRetryVerified true, realDeliveryEnabled and realMonitoringEnabled false, totalTriggers zero. Repeated stage/verify must return existing state without new writes. No real release or warning sent.
4. On failures or uncertain outcomes, check status only and stop. Do not clear markers or retry fixture writes blindly. Record sanitized JSON, not browser URL or account details.

## Evidence

- .NET build PASS, no warnings/errors.
- `node DeliveryLedgerAssets.test.cjs` PASS: 12 mocked scenarios (fresh VM persistence, before/after/transport fault, preflight retry, duplicate guard, refused and ambiguous marker/receipt/SENT writes, lock contention, owner, trigger/prerequisite and corrupt/orphan state guards). Original SH-015 and SH-014A mocked regressions PASS.
- Live separate-execution ledger and replay validation: PASS (user status evidence below). Production exactly-once delivery, actual external send failure, truly abrupt runtime termination, live concurrent execution and reconciliation are not proved.

## Live result — PASS

User-reported `PASS`: `simulatedReceiptTotal=4`, `duplicateRefusals=3`, `uncertainRefusals=6`, `freshExecutionVerified=true`, `precheckRetryVerified=true`, `totalTriggers=0`, `realMonitoringEnabled=false`, `realDeliveryEnabled=false`. NORMAL SENT 1 attempt/1 receipt; BEFORE_CALL SENDING 1/0; AFTER_CALL SENDING 1/1; AMBIGUOUS_CALL UNKNOWN 1/1; PRECHECK SENT 1/1. Both before- and after-call uncertainty prevented repeat attempts across separate server executions; the definite preflight failure allowed exactly one simulated transport call. No real email or actual abrupt termination. Production at-most-one attempt vs delivery reconciliation remains a design tradeoff; continue SH-017 for failure recovery, retries and health without retrying unknown send outcomes.
