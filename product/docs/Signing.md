# In My Absence — permanent Android signing

The product application ID is **com.coolkama.inmyabsence**. Keep this unchanged. Do not install an APK for this ID signed with a temporary or default debug key. Android updates require a matching app identity and signing certificate, and a non-decreasing version code. We deliberately use the same permanent signing key and increasing version codes; the build uses the workflow run number. Do not reset that numbering or recreate the workflow without a migration plan.

## One-time owner setup

The owner chose a new, dedicated private PKCS#12 signing keystore. The assisted one-time Windows procedure is [New-SigningKey.ps1](../tools/New-SigningKey.ps1); review it, run it on the owner’s PC, and follow the backup prompt. It requires Java keytool and authenticated GitHub CLI. It refuses to generate if a key or signing settings already exist. If cancelled after creating the key, keep it and complete configuration manually rather than creating another.

Alternatively, generate the key on an owner-controlled device with Java keytool, outside any Git checkout:

```powershell
keytool -genkeypair -keystore InMyAbsence-release.p12 -storetype PKCS12 -alias inmyabsence -keyalg RSA -keysize 3072 -validity 10000 -dname "CN=In My Absence Android Signing"
keytool -list -v -keystore InMyAbsence-release.p12 -storetype PKCS12 -alias inmyabsence
```

Use a strong unique password entered at the secure prompt. PKCS#12 uses the same key/store password. Keep an encrypted, tested offline backup plus password in an owner-controlled password manager; never post a password, keystore or its base64 representation in chat or commit it to Git. The certificate fingerprints are public and safe to register.

For phone-downloadable CI updates, configure GitHub Actions **repository secrets** `IMA_KEYSTORE_B64` (the base64 of the encrypted PKCS#12 file, not a public file), `IMA_KEY_PASSWORD`, and repository **variable** `IMA_CERT_SHA256` (public SHA-256 certificate fingerprint, with or without colons). An owner can set the secrets locally via GitHub CLI without displaying values:

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes((Resolve-Path ".\InMyAbsence-release.p12").Path)) | gh secret set IMA_KEYSTORE_B64 --repo Coolkama/StillHere
gh secret set IMA_KEY_PASSWORD --repo Coolkama/StillHere
gh variable set IMA_CERT_SHA256 --repo Coolkama/StillHere
```

Enter values only through trusted local CLI prompts/GitHub secret settings. Prefer an owner-only protected signing environment if available under the existing cost constraints; never give untrusted PR workflows access. Review all signing-workflow changes and only sign trusted commits. Do not publish a release publicly until explicitly approved. If existing owner key is reused, ensure alias and PKCS#12 format match without altering certificate identity.

The workflow compiles without signing secrets and never publishes those build outputs. Only an explicit signed dispatch on the trusted product branch can publish an owner-only draft; absent or mismatched signing credentials cause failure, not a debug-signing fallback. The final APK must match the pinned certificate digest. Register one Google Android OAuth client for this fixed package and the permanent certificate's SHA-1. Once signed, perform an actual install-over-update test before storing real user data. Signing alone does not prove migration correctness. Do not uninstall the prior product installation just to resolve a signature mismatch.

No permanent signing credentials have yet been generated, configured or disclosed by this source change. After owner setup, use the GitHub Actions **In My Absence Android** workflow, select branch **product/in-my-absence**, and enable the signed input. The workflow file is also present on the default branch so manual dispatch is available. Wait for its certificate verification before downloading the draft APK.
