# SH-006 — Authentication and replay protection

Date: 27 December 2026 (UTC)

Status: Passed (basic tests only).

## Method
C# .NET 9 console client sends HTTPS POST requests to the existing Apps Script web app. HMAC-SHA256 signs operation, Unix millisecond timestamp, nonce and payload joined by newlines. The manually provisioned random secret is stored in Script Properties. Five-minute clock tolerance, persistent nonce records and script locking are implemented.

## Observed results

| Test | Result |
|---|---|
| Valid request | Accepted; authenticated=true; server timestamp 2026-12-27T00:08:32.360Z |
| Identical replay | Rejected: Unauthorized |
| Changed payload and nonce with original signature | Rejected: Unauthorized |
| Missing authentication | Rejected: Unauthorized |

All four expected outcomes were observed by the user. VS Code C# Dev Kit MSBuild task required System.Runtime 10.0; standalone PowerShell with SDK 9.0.321 ran successfully.

## Limitations
Payload-only tampering, expired timestamps, concurrent replay, quota exhaustion, rotation and secure client storage remain untested. Public endpoint quota exhaustion remains a risk. Manual provisioning is not final. Rotate the exposed test secret before introducing real data. No secret or deployment URL is recorded here.

Developer infrastructure cost: £0 reported.
