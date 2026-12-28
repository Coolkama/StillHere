# SH-010 — private Google Drive storage and ownership

**Status (28 December 2026): live ownership, privacy and persistence passed; independent My Drive inspection outstanding; saved-key ping confirmed.** The .NET 9 build succeeded with zero warnings and errors. Six offline scenarios passed against mocked Google services. The owner-only live setup page returned `PASS` after creating the dummy folder and file.

## Purpose and boundaries

Extend the existing isolated SH-009 backend without creating a new Apps Script project or adding Drive access to public ingress. Use only a dummy folder and dummy text file, owned by the Google account authorising the private setup deployment. Use Drive API v3 advanced service with the explicit per-file `drive.file` scope and `userinfo.email` for owner identity. Do not broaden access to the user's whole Drive; if the advanced service or consent fails, stop and investigate. The desktop management client continues using only the existing Apps Script project/deployment scopes. No real content, recipient, email or trigger is involved.

## Run and acceptance criteria

1. Run `dotnet run -- storage` in the [provisioning test directory](../../experiments/SH-009/StillHere.ProvisioningTest). It verifies the isolated project, exact SH-009 ping HEAD and existing public/private deployments; type `STORAGE` to approve the change.
2. Confirm the same private owner-only URL has been updated to a new version. Confirm the public deployment ID, URL, version and execution configuration remain unchanged; its original anonymous health endpoint must still return 0.0.3.
3. On the owner-only setup page, review the Google runtime permission screen. Confirm the page returns `READY` with owner identity and Drive access available before writing anything.
4. Click **Create test storage** once. The test creates **StillHere SH-010 Test Storage** and verifies its ownership and permissions before creating **SH-010-test.txt** inside it. It persists an attempt marker first and disallows automatic retries after ambiguous writes.
5. A successful result must contain `status: PASS` with both folder and file verified: owned by the executing owner, matching owner identity, exactly one owner permission, expected type/name/parent, and not trashed. The file must be a child of the test folder. No file IDs or email addresses should be printed.
6. Click **Check status** again, preferably after reopening the page. Independently check the folder and file in My Drive; sharing must be Restricted. Retain the dummy folder for SH-011 attachment testing. Do not touch pre-existing files.
7. Rerun `dotnet run -- ping` to confirm fresh signed device access still succeeds without Google OAuth.

## Offline tests

`node StorageAssets.test.cjs` tests the actual script with mocked Google services: success and repeat idempotence, missing Drive API, unexpected sharing, ambiguous file create, invalid owner identity, missing prerequisites. This is not verification of Google runtime behavior, actual ownership, consent, upload/download transport, or production security.

## Results

- Local .NET build: PASS (0 errors, 0 warnings).
- Offline script logic: PASS (six scenarios).
- Live private storage creation and API ownership/sharing checks: PASS. User-reported status JSON named `StillHere SH-010 Test Storage` and `SH-010-test.txt`. Both objects had `ownedByMe`, `ownerMatches`, `onlyOwner`, `expectedName`, `expectedType`, `expectedParent`, `notTrashed`, and `verified` true; both had `permissionCount: 1`. The deployed storage code requested per-file Drive access and owner identity, and demonstrated successful creation and metadata/permission inspection. No raw identifiers or personal information recorded.
- Persistence: PASS — subsequent independent SH-011A owner-only deployment re-verified the original SH-010 folder/file ownership and permission metadata at every operation. Independent My Drive sharing inspection not explicitly reported.
- Independent signed ping: PASS — user reported SH-011B deployment console confirming saved-key pings before and after version update; private SH-011A storage still verified in that earlier test. Public owner-executed storage verification itself blocked on the first SH-011B device test; investigate separately.

If a write fails or is uncertain, inspect the isolated backend and owner's test folder; do not repeat creation or delete other files.
