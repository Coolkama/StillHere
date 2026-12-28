# SH-011 — Attachment upload, retrieval and deletion

**Status (28 December 2026): SH-011A live upload, byte-for-byte retrieval and move-to-bin passed; explicit post-removal retrieval-block test pending.** SH-011B authenticated device transport remains unimplemented. SH-010 live folder/file ownership and privacy passed; this test rechecks it and performs independent signed ping before and after private deployment update.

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
- Pending: explicit **Verify retrieval is blocked** action, durable final PASS and console confirmation of saved-key ping before/after deployment. No unrelated file mutation is reported.

No message delivery, personal content, recurring monitoring, or unrestricted Drive endpoint is activated.
