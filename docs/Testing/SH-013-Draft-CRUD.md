# SH-013 — Private message draft create/read/update/delete

**Status (28 December 2026): live PASS against the bounded synthetic draft acceptance criteria.** SH-012 owner-only Drive-backed attachment send completed and final status SENT, zero triggers.

## Boundaries

Use the existing isolated project, per-file Drive + identity + fixed-origin HTTPS binary retrieval; no send-mail or trigger scope in the new public version. Preserve the existing private SH-012 deployment. The current signed device test key is for isolate feasibility only, not an approved production management/heartbeat authorization model. Only two fixed synthetic draft fixtures, A and B, with exact subject/body and revisions 1 and 2 are accepted. No recipient addresses, release settings, actual messages, attachment references, or draft-ready transitions. The original SH-010 test folder and text file remain unchanged. General message schema, user data, encryption/recovery, and individual/group recipients are later tests.

## Acceptance

1. Confirm SH-012 reported SENT with no triggers before changing HEAD. Run `dotnet run -- drafts-deploy` in the [provisioning utility](../../experiments/SH-009/StillHere.ProvisioningTest). Complete management OAuth; verify exact prior private HEAD/manifest, public and private deployment records, and saved-key ping/SH-011B PASS. Type `DRAFTS`. Verify original public URL/ID and separate private setup unchanged, health version 0.0.5 and ping. Deployment creates no data.
2. In a fresh independent process run `dotnet run -- drafts-test`. No Google OAuth, Google credentials, browser, Google access token or cookies. Verify empty authenticated list and rejection of unsigned, replay, altered operation, unsupported ID, invalid fixture content and requests for missing drafts. Type `DRAFTROUNDTRIP` to explicitly allow writes.
3. Create two separate private JSON files `SH-013-draft-A.json` and `SH-013-draft-B.json` in the recorded SH-010 folder. Verify owner-only permissions, file marker/name/type/parent/size, content read from Drive and independent revision 1. Duplicate create is refused; lists contain two active records.
4. Update A to revision 2, validate content and exact optimistic revision handling. Stale update/delete rejected; read B and confirm revision 1/content unchanged. An ambiguous write sets a persistent fail-closed marker.
5. Move only A to Bin; its retrieval is blocked, B survives unchanged and active list contains one. Move B to Bin and verify neither active record remains; signed status PASS, original storage verified. No permanent deletion and no arbitrary file IDs accepted.
6. Optional fresh read-only `drafts-status` confirms durable final status (no OAuth). Attempt marker prevents blind retry of ambiguous writes. If immediate health version mismatch after deployment, do not redeploy; inspect read-only status and deployment records.

## Evidence

- .NET 9 build PASS (zero errors and warnings).
- `node DraftAssets.test.cjs` PASS: seven scenarios using compiled public script against mocked Google services — valid independent round trip, authentication/invalid requests, conflicts, ambiguous create/update, unexpected sharing, wrong target, corrupted content, missing prerequisites. Five earlier offline suites also passed.
- Live deployment PASS: original public URL reused; private setup unchanged; paired-key ping before/after, expected health. Fresh-process signed test PASS: authenticated empty storage, unsigned/replayed/altered/invalid draft requests rejected; two independent private drafts created/read/listed with duplicate blocked; new revision saved, stale update/removal rejected, B unchanged; both test drafts moved to bin, active list empty, retrieval blocked, original storage preserved. No management OAuth used by the device test. No mail/monitoring or real message content.
