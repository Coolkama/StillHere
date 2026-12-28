# SH-014 — Individual and shared group recipients, independent message policies

**Status (28 December 2026): SH-014A attempted; deployment verification stopped, recovery pending.** SH-013 live synthetic draft CRUD passed. Actual group delivery, recipient/attachment references and failure/retry behaviour remain separate acceptance criteria.

## SH-014A — fictional recipient metadata and inert message policy

Use the existing isolated project and per-file Drive/identity/fixed-origin media scopes. Update the original public deployment URL in place, preserve the distinct owner-only setup deployment. The two new synthetic JSON message drafts I and G are fixed fixture records; only Alice, Bob and Charlie at `example.invalid` are accepted. No real email addresses, attachment references, message delivery, triggers, or monitoring. All records remain DRAFT with `deliveryEnabled: false`; warning/grace days are metadata, not active timers. The HMAC test key is not a production management authorization design.

1. Run `dotnet run -- recipients-deploy` with management OAuth. Verify exact prior SH-013 assets, both versioned deployments and fresh signed SH-013 PASS. Type `RECIPIENTS`; update the same public URL to health 0.0.6, private setup unchanged. Deploy creates no data.
2. Fresh process `dotnet run -- recipients-test` (saved device key only, no Google OAuth). Confirm negative authentication cases, case-insensitive duplicate within a group, non-fictional recipient and invalid policy rejected before any writes. Type `RECIPIENTROUNDTRIP`.
3. Create individual draft I with Alice and warning/grace = 3/2 days, group G with Alice and Bob and 7/3 days. Confirm canonical selected name/email pairs, Alice may occur independently in both, group preview requires explicit confirmation. Individual preview has one visible To address.
4. Explicit group confirmation records revision 2, preview exactly one shared email with visible To list Alice and Bob; no BCC or email emission. Group change to Alice and Charlie invalidates confirmation (revision 3), stale confirmation rejected; new correct confirmation creates revision 4. Group-only policy edit to 10/4 days gives revision 5, same confirmed To list. Verify I remains revision 1 and 3/2 days, same recipient. All remain DRAFT and disabled for delivery.
5. Reject stale removal, move only the two synthetic files to Bin, verify each one's retrieval blocked and original verified storage preserved. Signed status PASS. Separate `recipients-status` command verifies durable state without OAuth; ambiguous writes block automatic retry.
6. The test verifies Drive metadata, sole owner permission and actual known fixture content on reads/writes. No arbitrary Drive IDs, names, real names/addresses, real message bodies, recipient changes outside fixed fixtures or active release policies.

## Evidence

- .NET 9 build PASS (zero warnings and errors).
- `node RecipientAssets.test.cjs` PASS: six mocked cases on actual compiled script, including duplicate/case/invalid address and policy validation, group confirmation and invalidation, policy independence, fixed target and failure guards. SH-013 regression suite PASS.
- Live attempt: management OAuth and paired ping passed; previous SH-013 was PASS. HEAD upload succeeded, but subsequent deployment verification reported `Deployment changed. Refusing to proceed.` The local SH-014A success record was not written; `recipients-test` stopped before fixture writes. The cause is not yet established.
- Recovery implementation: .NET build passed with zero warnings/errors; recipient and draft mocked regressions passed. Run `-- recipients-recover` with management OAuth. It only reads Google deployments, HEAD and the immutable public version, health and signed status; checks exact expected source/manifest and unchanged original URLs/private configuration; and records the verified deployment locally only after the public code/health/ping match. If it reports READY, run `-- recipients-test` in a fresh process and type `RECIPIENTROUNDTRIP`. If verification fails, stop and inspect; do not blindly repeat deployment or SH-011B.
- Live recovery, fixture storage/preview and independence: pending.

## Remaining SH-014 criteria (not proven by SH-014A)

Actual single-recipient and one shared To-header email delivery with attachment(s) and only consenting test inboxes; group visibility confirmation and recipient change invalidation in production UI/backend; validation of general email addresses, independent attachment references, failure/quotas and retries. Separate testing of Android native selected-contact access only. No real legacy messages or active delivery policies until safety prerequisites and authorisation are addressed.
