# SH-011 — Attachment upload, retrieval and deletion

**Status (28 December 2026): SH-011A and SH-011B live PASS against their bounded prototype acceptance criteria.** Device-only attachment handling succeeded after the original SH-010 test file was restored from the Bin. Full production attachment handling, large files, revocation, recovery and security review remain separate.

## SH-011A: owner-only binary round trip

Run the [provisioning utility](../../experiments/SH-009/StillHere.ProvisioningTest) with `dotnet run -- attachment`, consent to the existing management scopes and type `ATTACHMENT`. The utility verifies the exact SH-010 source/manifest and both deployment records before updating the existing private owner-only deployment. The original public ping stays versioned and unchanged. The page rechecks SH-010 storage ownership and sharing before accepting any upload. No new project or deployment.

The test uses the advanced Drive service, per-file Drive access and identity scope already proven in SH-010. It adds only `script.external_request` for direct authenticated HTTPS retrieval from the fixed Google Drive API endpoint. Google documents [binary download using files.get?alt=media](https://developers.google.com/workspace/drive/api/guides/manage-downloads) and [URL Fetch scope requirements](https://developers.google.com/apps-script/reference/url-fetch/url-fetch-app). The script uses its OAuth token only in the Google API Authorization header, does not follow redirects, and never returns the token or arbitrary file contents.

### Acceptance

1. Confirm existing public authenticated ping before and after private update; confirm public deployment version, URL and execution configuration are unchanged.
2. On the owner-only page, approve the additional runtime scope if requested, verify `READY` and `originalStorageVerified: true`. Independently inspect the existing SH-010 storage in My Drive, sharing Restricted; no real files selected.
3. Click **Upload dummy attachment**. A browser-generated deterministic 256-byte sequence (0–255), represented as canonical Base64, is the only allowed input. Confirm `STORED`, private sole ownership, expected type, size, marker, name and parent. No duplicate creation after repeated click or uncertain outcome. The attachment is `SH-011-dummy-attachment.bin` in the SH-010 test folder.
4. Click **Retrieve and verify**; confirm `VERIFIED`, `serverBytesMatch: true`, `browserBytesMatch: true`. The server obtains content from Drive rather than an in-memory or cached copy; browser compares every returned byte to the original.
5. Click **Move test attachment to bin**. Only the stored, marker-verified dummy ID can be modified; the server rechecks original storage and target identity/permissions. No permanent deletion.
6. Click **Verify retrieval is blocked**. Confirm `PASS`, `attachmentTrashed: true`, `retrievalBlockedAfterRemoval: true`, and `originalStorageVerified: true`. Reload to verify durable state. Check the original folder and original text file remain.
7. Record actual user results; do not declare full SH-011 complete until SH-011B demonstrates equivalent bounded authenticated device upload/download/removal without normal Google OAuth.

### Offline evidence

- .NET 9 build PASS, zero errors/warnings.
- `node AttachmentAssets.test.cjs` PASS: nine mocked-service cases (normal round trip, invalid content, sharing failure, ambiguous create, corrupted download, failed download, wrong target, original storage not verified, wrong owner).
- SH-010 offline regression tests PASS (six scenarios).
- Live owner-only runtime: user reported `STORED` with `attachmentPrivate: true`, `byteCount: 256`, `originalStorageVerified: true`.
- Live retrieval: `VERIFIED`, `serverBytesMatch: true`, `browserBytesMatch: true`, `byteCount: 256`, original storage verified.
- Live move-to-bin: `TRASHED`, `attachmentTrashed: true`, `serverBytesMatch: true`, `originalStorageVerified: true`. Repeated reported status remained `TRASHED`; `retrievalBlockedAfterRemoval: false` means the explicit retrieval-block check has not yet been recorded, not that access succeeded.
- Final live result: `PASS`, `byteCount: 256`, `serverBytesMatch: true`, `browserBytesMatch: true`, `attachmentTrashed: true`, `retrievalBlockedAfterRemoval: true`, `originalStorageVerified: true`. The prior private attachment is in the bin; the original storage remains verified. The separately versioned private test page was successfully used, demonstrating re-verification of the earlier storage. Console transcript for saved-key ping checks was not supplied; SH-011B explicitly checks them before and after deployment.

No message delivery, personal content, recurring monitoring, or unrestricted Drive endpoint is activated.

## SH-011B: authenticated device transport

The prior owner-only test passed. Now test the same operations through the original public endpoint without Google OAuth in the normal device process. Use a second, distinct synthetic file, `SH-011B-device-attachment.bin`, in the verified SH-010 folder. The server requires completed SH-011A state first. Existing private SH-011A deployment is preserved; the existing public deployment is updated in place to health 0.0.4. The scope set is the same as SH-011A. No broad Drive access, arbitrary file names/IDs, personal attachment, real message, mail or trigger.

1. Run `dotnet run -- attachment-device-deploy`. Complete management OAuth, confirm the exact SH-011A assets and both deployments, then type `DEVICE`. Verify original public deployment URL/ID unchanged, owner execution, new version, private deployment unchanged, anonymous health 0.0.4 and signed ping. This step creates no attachment.
2. Run a **fresh independent process**: `dotnet run -- attachment-device-test`. Only the saved Windows DPAPI-protected pairing key and endpoint record are used. No Google OAuth, credentials, token, browser or cookies. Verify signed status, refusal of identical replay, stale timestamp, altered operation/payload, unsigned operations and validly signed non-dummy payload. Verify no storage write occurred.
3. Type `ROUNDTRIP`. Verify private synthetic upload, repeated upload does not create a duplicate, removal before verification blocked, Drive retrieval independently matches all 256 bytes, exact dummy file moved to bin and retrieval blocked after removal. Verify the final signed status remains PASS and original storage verified. Attempt marker prevents automatic retry after ambiguity. `attachment-device-status` is a read-only signed diagnostic.
4. All public Drive operations require HMAC, timestamp and persistent nonce check before any Drive service call. Operation/payload allowlists are fixed; only the original verified test folder and server-recorded, marker-checked SH-011B attachment are accessible. No token or file ID returned. Unauthenticated GET is generic health only. Do not interpret this bounded test as a production attachment API, complete security review, large file handling or resilient recovery.

### Offline evidence

- Build PASS: .NET 9, zero warnings/errors.
- `node DeviceAttachmentAssets.test.cjs` PASS: eight mocked scenarios using the exact compiled generated public script, including unsigned, stale, replayed, altered operation/payload and invalid data requests; original file/folder preservation; exact binary round trip; shared-file rejection; ambiguous writes; corruption; fetch failure; wrong target; missing prerequisites or effective owner.
- SH-010 and SH-011A mocked regression suites PASS.
- Live deployment: PASS. User reported exact prior source verification, same public URL, original private deployment unchanged, anonymous health 0.0.4, and saved-key ping both before and after update. No attachment was created by deployment.
- Fresh-process device test: **BLOCKED_STORAGE_NOT_VERIFIED** on the initial signed status, before upload/ROUNDTRIP prompt. HMAC and API deployment work; public owner-executed access to the earlier private storage is not yet verified. Root cause unknown; no new device attachment was created. Do not broaden scopes or bypass the storage check.

### Read-only diagnostic revision (SH-011B-D)

After the first failed status, recheck the private SH-011A setup page (run `dotnet run -- attachment` to reopen without management OAuth) to distinguish whether prior storage is still independently verified. Deploy the diagnostic revision using `dotnet run -- attachment-device-diagnostic-deploy` and type `DIAGNOSE`. It validates the exact originally deployed public source/manifest, current deployment records and ping before updating that same public deployment. Existing scope set and private deployment are unchanged. The new health version is 0.0.4-diagnostic.

Run `dotnet run -- attachment-device-status` in a fresh process. A failed storage check now returns only signed, allowlisted booleans/counts/standard reason categories and HTTP status codes for recorded folder/file metadata and permission probes through advanced Drive and fixed-origin Drive REST APIs. The owner identity is compared privately; no token, ID, email, URL, raw API error or content is returned. This does not create, move, share or delete anything. No retry of writes; diagnose based on actual output.

Diagnostic build PASS (zero errors/warnings). Actual compiled source passed four offline diagnostic scenarios plus eight prior device tests. Live diagnostic: signed `BLOCKED_STORAGE_NOT_VERIFIED` with `storageStatus: UNVERIFIED`. Both Advanced Drive and direct REST returned matching recorded ID/name/type/parent, correct sole owner and owner-only permission for both objects. REST metadata and permissions all HTTP 200. Folder `notTrashed: true`; original SH-010 file `notTrashed: false` in both interfaces. Effective account matches Drive account. Scope and owner-executed access therefore work. The cause of the block is the trashed original `SH-010-test.txt`, not insufficient permission. How the file entered the bin is not established.
- Diagnostic deployment updated the same deployment and unchanged private setup, but its immediate health GET reported an unexpected version. Subsequent signed status returned the newly added diagnostic schema, which confirms diagnostic code was reachable. Exact current anonymous health version needs rechecking; do not conflate it with the storage failure.
- Recovery: restore ONLY `SH-010-test.txt` from the owner's Google Drive Bin (do not restore either SH-011 dummy attachment). Re-run read-only signed `attachment-device-status` until READY; then repeat `attachment-device-test`. No new OAuth or deployment is needed for these commands. If the original file cannot be restored, do not create a replacement manually because the stored file ID must match. No SH-011B upload occurred before the initial block.

- Recovery confirmed: fresh-process `attachment-device-status` returned `Authenticated status: READY` and `originalStorageVerified: True` after the requested restore. Same endpoint and per-file permission; no new management OAuth. Live signed round-trip can now proceed.

- **Final SH-011B live PASS**: user reported signed read-only status accepted; replay, stale timestamps, altered operation/payload, unsigned requests and non-dummy data rejected before upload; private 256-byte upload with duplicate/premature removal blocked; all bytes retrieved and independently matched on the device; dummy moved to bin and retrieval blocked; original storage intact and durable PASS returned. Fresh process used only paired key, no Google OAuth, client credentials, browser or cookies. No actual personal data. Diagnostic deployment health-version warning remains a separate read-only recheck; successful signed diagnostic and round-trip confirm live code path.
