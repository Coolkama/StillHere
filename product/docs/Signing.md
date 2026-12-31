# In My Absence — permanent Android signing

The product application ID is **com.coolkama.inmyabsence**. Keep this unchanged. Do not install an APK for this ID signed with a temporary or default debug key. Android updates require a matching app identity and signing certificate, and a non-decreasing version code. We deliberately use the same permanent signing key and increasing version codes; the build uses the workflow run number. Do not reset that numbering or recreate the workflow without a migration plan.

## Phone-only owner setup (preferred)

Use the trusted F-Droid Termux app (https://f-droid.org/packages/com.termux/). Install its OpenJDK 17 and GitHub CLI packages with `pkg update && pkg install openjdk-17 gh curl`. Do not use an unofficial APK or a Github debug build with a community-shared signer for key custody. The script below uses separate local GitHub CLI configuration; it logs out at exit because CLI may fall back to plaintext token storage on Android.

Open Termux and run these commands one at a time:

```bash
termux-setup-storage
curl --fail --silent --show-error --location --output ~/ima-signing-setup.sh https://raw.githubusercontent.com/Coolkama/StillHere/refs/heads/product/in-my-absence/product/tools/new-signing-key-android.sh
# Inspect the downloaded script before running.
cat ~/ima-signing-setup.sh
bash ~/ima-signing-setup.sh
```

The first command requests Android storage access solely so the encrypted PKCS#12 backup can be exported to Downloads. The key is generated in private Termux storage. Follow Google's/GitHub's own consent UI when using their accounts; for GitHub CLI, use the displayed GitHub device authorisation page, do not share the code. The script refuses to replace an existing certificate pin or signing secrets and reuses an already-created local key only with explicit confirmation. Save the exported, password-encrypted backup to an independent owner-controlled location, confirm byte-for-byte checked local export and keep its password separately before authorising upload. No password or key is sent to chat or public repository. The GitHub CLI encrypts secret values locally before transmission. A successful upload is **not** proof of signed APK or install-over-update; those checks follow. If setup partially completes, stop and keep the same local key; never use a new signer.

## One-time owner setup (Windows alternative)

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

The workflow compiles without signing secrets and never publishes those build outputs. Only an intentional build request or manual dispatch on the trusted product branch can produce an owner-only draft; absent or mismatched signing credentials cause failure, not a debug-signing fallback. The final APK must match the pinned certificate digest. Register one Google Android OAuth client for this fixed package and the permanent certificate's SHA-1. Once signed, perform an actual install-over-update test before storing real user data. Signing alone does not prove migration correctness. Do not uninstall the prior product installation just to resolve a signature mismatch.

The owner completed one-time GitHub-hosted bootstrap (run 52832745818), saved an independent encrypted backup and revoked the temporary token. The first pinned signed APK (run 52864322929, versionCode 6) was installed and the permanent package/certificate OAuth client registered. Do not generate or rotate the signer for the upgrade test. The Termux/Windows sections above are historical alternatives, not required for this owner setup. The owner approved automated build requests. Commit a deliberate update to `product/BUILD_REQUEST.md` on `product/in-my-absence` when ready for a new APK. Every triggered build runs tests and checks the permanent signing certificate before creating a draft release. Manual dispatch remains available on the product branch as a fallback, with no signing checkbox. Ordinary source and documentation commits do not trigger this workflow. Wait for certificate verification before downloading the draft APK.
