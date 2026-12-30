# Run on the owner's Windows PC, outside any Git checkout. No signing secret is printed.
# Requires Java keytool and authenticated GitHub CLI with repository secret access.
[CmdletBinding()]
param(
    [string]$KeyDirectory = (Join-Path $env:USERPROFILE 'InMyAbsence-Signing')
)
$ErrorActionPreference = 'Stop'
$repo = 'Coolkama/StillHere'
$alias = 'inmyabsence'
function Run-Native([string]$Name, [string[]]$Arguments) {
    & $Name @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Name failed; stop and inspect without regenerating the key." }
}
$keytool = (Get-Command keytool -ErrorAction Stop).Source
$gh = (Get-Command gh -ErrorAction Stop).Source
Run-Native $gh @('auth','status')
$known = & $gh secret list --repo $repo --json name
if ($LASTEXITCODE -ne 0) { throw 'Could not inspect repository secret names.' }
if (($known | ConvertFrom-Json | Where-Object { $_.name -in @('IMA_KEYSTORE_B64','IMA_KEY_PASSWORD') })) {
    throw 'A signing secret already exists. Do not replace it or create a new identity.'
}
$vars = & $gh variable list --repo $repo --json name
if ($LASTEXITCODE -ne 0) { throw 'Could not inspect repository variable names.' }
if (($vars | ConvertFrom-Json | Where-Object { $_.name -eq 'IMA_CERT_SHA256' })) {
    throw 'A certificate pin already exists. Do not change it.'
}
$dir = [IO.Path]::GetFullPath($KeyDirectory)
$null = New-Item -ItemType Directory -Force -Path $dir
$keystore = Join-Path $dir 'InMyAbsence-release.p12'
if (Test-Path -LiteralPath $keystore) { throw 'Dedicated keystore already exists. Reuse it; do not generate another.' }
if (Test-Path -LiteralPath (Join-Path $dir '.git')) { throw 'Use an owner-controlled directory outside any Git checkout.' }
Write-Host "Create a dedicated signing key at: $keystore"
if ((Read-Host 'Type CREATE to proceed') -cne 'CREATE') { return }
Run-Native $keytool @('-genkeypair','-keystore',$keystore,'-storetype','PKCS12','-alias',$alias,'-keyalg','RSA','-keysize','3072','-validity','10000','-dname','CN=In My Absence Android Signing')
$publicCert = Join-Path $dir 'InMyAbsence-public-cert.der'
Run-Native $keytool @('-exportcert','-keystore',$keystore,'-storetype','PKCS12','-alias',$alias,'-file',$publicCert)
$sha256 = Get-FileHash -Algorithm SHA256 -LiteralPath $publicCert
$sha1 = Get-FileHash -Algorithm SHA1 -LiteralPath $publicCert
Write-Host "Public certificate SHA-256: $($sha256.Hash)"
Write-Host "Public certificate SHA-1:   $($sha1.Hash)"
Write-Host 'Save an encrypted backup of the .p12 file and store the password separately in your password manager.'
Write-Host 'Do not send or paste the key, base64 or password into chat, Git, or a public site.'
if ((Read-Host 'After verifying the backup, type BACKEDUP to configure the GitHub signing secrets, or cancel') -cne 'BACKEDUP') {
    Write-Host 'Key created but GitHub signing remains unconfigured. Keep this key; do not rerun the generation script.'
    return
}
# gh uses its interactive, masked prompt for the key password. No password on command line.
[Convert]::ToBase64String([IO.File]::ReadAllBytes($keystore)) | & $gh secret set IMA_KEYSTORE_B64 --repo $repo
if ($LASTEXITCODE -ne 0) { throw 'Secret upload failed. Keep the key; do not regenerate.' }
Run-Native $gh @('secret','set','IMA_KEY_PASSWORD','--repo',$repo)
Run-Native $gh @('variable','set','IMA_CERT_SHA256','--repo',$repo,'--body',$sha256.Hash)
Write-Host 'Signing settings configured (actual APK verification still pending). Keep the backup and password safe.'
Write-Host "Register Android OAuth package com.coolkama.inmyabsence with the public SHA-1 above."
