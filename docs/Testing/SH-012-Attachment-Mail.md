# SH-012 — One-shot email delivery with a Drive attachment

**Status (28 December 2026): live owner-only one-shot attachment email PASS on the reported receipt and server verification/cleanup evidence.** SH-011A/B passed. This deliberately tests only the existing dummy storage text file and the owner's own Google account.

## Scope

Use the existing isolated project and existing separate owner-only deployment. Keep the public signed device deployment unchanged. Verify the prior exact public diagnostic HEAD/config, cache-busted public health, saved paired-device completion status before and after the private update. Add only the mail-send and trigger management scopes previously trialled in SH-009E2; retain per-file Drive, identity and fixed-origin HTTPS binary retrieval. No real recipient data, no user message text, no general mail endpoint, no recurring monitoring. The stored file remains intact.

## Acceptance

1. Run `dotnet run -- attachment-mail` in the [provisioning utility](../../experiments/SH-009/StillHere.ProvisioningTest), approve management OAuth and type `ATTACHMENTMAIL`. Verify public health and signed SH-011B PASS; private URL remains owner-only and versioned; public deployment ID/version unchanged.
2. Review any runtime consent for mail and trigger access. The private page must report READY, original storage verified, dummy attachment verified, and zero test triggers.
3. Click **Schedule one attachment test email** only when ready. Confirm ARMED with one test trigger. Cancel is available if desired. Close page, wait for a one-off execution (no sooner than 60 seconds). Do not change HEAD while a trigger is pending.
4. The exact matching trigger event and effective owner hash are checked. At send time it rechecks original file/folder privacy and integrity, file marker, size, and every byte via the fixed Drive API media request. It checks remaining mail quota. Before the single MailApp call it persists SENDING; no automatic retry after uncertain send. A matching trigger is removed on terminal result.
5. Verify the owner's inbox received exactly one test mail, subject **StillHere - SH-012 attachment test**, containing `SH-010-test.txt` with the expected line `StillHere SH-010 dummy storage test`. Verify attachment opens and exact contents. The source file remains in Drive.
6. Reopen using `dotnet run -- attachment-mail` without management OAuth or use Check status. Confirm SENT, attachmentVerified true, nonzero attachmentBytes, testTriggers 0, sentAt available. A SENT status alone does not prove actual inbox delivery. No change to HEAD until terminal state confirmed.

## Local evidence

- .NET 9 build PASS (0 warnings/errors).
- `node MailAttachmentAssets.test.cjs` PASS: seven mocked scenarios on actual compiled script, including single successful send and duplicate refusal, cancel, missing or changed source attachment, wrong owner, quota block and uncertain send. Previous storage, attachment and diagnostic suites passed.
- Live private setup: user recovered the owner-only URL in the correct browser profile after a Google multi-account/profile error. Reported ARMED with exactly one trigger; then confirmed that the test worked (inbox receipt reported). Final status at 2026-12-28T20:00:06.014Z: `SENT`, `testTriggers: 0`, `attachmentVerified: true`, `attachmentBytes: 36`. The handler verified the exact known dummy text before attaching and sending. The user did not separately report the opened attachment's exact text; do not claim independent byte-level verification from the received message. No additional trigger remains.

This is a harmless pre-arranged test, not a delivery of any real message or validation of production email guarantees.
