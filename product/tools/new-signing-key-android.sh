#!/usr/bin/env bash
# Owner-operated one-time phone-only signing setup. Use trusted F-Droid Termux.
# No private key, base64 value, password or token is printed.
set -euo pipefail
set +x
umask 077
repo=Coolkama/StillHere
keydir="$HOME/inmyabsence-signing"
keystore="$keydir/InMyAbsence-release.p12"
cert="$keydir/InMyAbsence-public-cert.der"
backup="$HOME/storage/downloads/InMyAbsence-release-backup.p12"
unset GH_TOKEN GITHUB_TOKEN
export GH_CONFIG_DIR="$HOME/.config/ima-signing-gh"
for name in keytool gh sha256sum sha1sum base64 cmp; do
    command -v "$name" >/dev/null || { printf 'Install required command: %s\n' "$name"; exit 1; }
done
[[ -t 0 && -t 1 ]] || { echo 'Run interactively in Termux, not with redirected input.'; exit 1; }
mkdir -p "$keydir" "$GH_CONFIG_DIR"
chmod 700 "$keydir" "$GH_CONFIG_DIR"
cleanup() {
    unset pass || true
    # This is an isolated GH CLI config, not your usual CLI account settings.
    if gh auth status --hostname github.com >/dev/null 2>&1; then
        gh auth logout --hostname github.com --user Coolkama >/dev/null 2>&1 || true
    fi
}
trap cleanup EXIT
if ! gh auth status --hostname github.com >/dev/null 2>&1; then
    echo 'GitHub will show its own device authorisation. Approve only for your account.'
    gh auth login --hostname github.com --git-protocol https --web
fi
login="$(gh api user --jq .login)"
[[ "${login,,}" == coolkama ]] || { echo 'Wrong GitHub account; stopping.'; exit 1; }
names="$(gh secret list --repo "$repo" --json name --jq '.[].name')"
vars="$(gh variable list --repo "$repo" --json name --jq '.[].name')"
if grep -qxE 'IMA_KEYSTORE_B64|IMA_KEY_PASSWORD' <<<"$names" || grep -qx IMA_CERT_SHA256 <<<"$vars"; then
    echo 'Signing settings already exist (or a previous setup was partially completed). Stop. Do not regenerate or overwrite the signing identity.'
    exit 1
fi
echo 'The private key will be stored in Termux private storage.'
if [[ -f "$keystore" ]]; then
    read -r -p 'A local key already exists. Type REUSE to use that exact key, or anything else to stop: ' ans
    [[ "$ans" == REUSE ]] || exit 0
else
    read -r -p 'Type CREATE to generate the dedicated product signing key, or anything else to stop: ' ans
    [[ "$ans" == CREATE ]] || exit 0
    echo 'Choose a strong, unique passphrase and save it in your password manager; it will not be displayed.'
    keytool -genkeypair -keystore "$keystore" -storetype PKCS12 -alias inmyabsence -keyalg RSA -keysize 3072 -validity 10000 -dname 'CN=In My Absence Android Signing'
fi
chmod 600 "$keystore"
# Confirm password before any GitHub writes. It never appears on a command line.
read -r -s -p 'Re-enter the keystore password (hidden): ' pass
printf '\n'
[[ -n "$pass" ]] || { echo 'Empty password; stopping.'; exit 1; }
IMA_KEY_PASSWORD="$pass" keytool -exportcert -keystore "$keystore" -storetype PKCS12 -alias inmyabsence -storepass:env IMA_KEY_PASSWORD -file "$cert"
sha256="$(sha256sum "$cert" | cut -d ' ' -f 1)"
sha1="$(sha1sum "$cert" | cut -d ' ' -f 1)"
printf 'Public certificate SHA-256: %s\nPublic certificate SHA-1:   %s\n' "$sha256" "$sha1"
if [[ ! -d "$(dirname "$backup")" ]]; then
    echo 'Allow Termux storage access to export only the encrypted backup.'
    echo 'Run termux-setup-storage, choose Allow, then rerun this script and choose REUSE.'
    exit 0
fi
if [[ -e "$backup" ]]; then
    cmp -s "$keystore" "$backup" || { echo 'Existing backup differs; do not overwrite it. Move the unrelated file elsewhere and retry.'; exit 1; }
else
    cp --no-clobber "$keystore" "$backup"
    cmp -s "$keystore" "$backup" || { echo 'Backup copy did not verify.'; exit 1; }
fi
echo 'Encrypted backup verified byte-for-byte in Downloads: InMyAbsence-release-backup.p12'
echo 'Use Files to copy it to your own separate secure backup location (e.g. encrypted USB drive or private password manager attachment). Keep the password separately.'
echo 'Do not paste or upload a key, password, device code, or base64 value into chat. Keep the Downloads copy private and remove it after confirming independent backup.'
read -r -p 'After checking that backup and password are safe, type BACKEDUP to configure GitHub signing: ' ans
[[ "$ans" == BACKEDUP ]] || { echo 'Stopped before uploading secrets. Keep the same key; rerun with REUSE later.'; exit 0; }
# GitHub CLI locally encrypts secrets for the repository before transmitting them.
base64 -w 0 "$keystore" | gh secret set IMA_KEYSTORE_B64 --repo "$repo"
printf '%s' "$pass" | gh secret set IMA_KEY_PASSWORD --repo "$repo"
unset pass
gh variable set IMA_CERT_SHA256 --repo "$repo" --body "$sha256"
echo 'PASS: permanent signing settings configured. Only the public fingerprint may be shared.'
echo 'The signed APK certificate verification remains to be performed. Do not create another key.'
