# In My Absence (formerly StillHere)

A user-owned personal check-in and conditional message-release application. In My Absence helps people prepare messages and information for individuals or groups, with warnings and a grace period before any eligible release. A missed check-in does not establish why someone is unavailable.

**Status: experimental backend and UI prototypes — do not enter real confidential content or activate real message delivery.**

**Naming decision (29 December 2026):** In My Absence is the approved working product name. Existing StillHere technical identifiers, deployment/test records and prototype assets remain unchanged pending a controlled branding update. See [name decision and preliminary IP searches](docs/Name-and-IP-Search.md).

## Architecture

- Primary target: Android, using C#/.NET for Android; Windows support optional.
- Independent Google Apps Script backend in each user's own Google account.
- Script Properties for state; private Google Drive storage for future message/attachment management; MailApp for delivery.
- Event-driven proof-of-life checks and one daily server-side monitor using calendar days (boundary details pending).
- Goal: £0 developer-funded infrastructure, no developer-operated server.

## Project records

- [Handover and design decisions](HANDOVER.md)
- [Product name and preliminary intellectual-property searches](docs/Name-and-IP-Search.md)
- [Backend experiment register](docs/Testing/Test-Register.md)
- [UI prototype and approved product design](docs/UI-Prototype.md)
- [Standalone responsive UI prototype v7](prototypes/ui/StillHere-v7.html) — download and open locally; example data only.
- [Approved branding assets](prototypes/ui/assets/)

The first eight proof-of-concept experiments passed their limited acceptance criteria. SH-009 demonstrated automated personal backend creation, deployment, upgrades, browser runtime consent, owner-only one-off email delivery and paired-device HMAC ping without Google OAuth. Cleanup/rollback, distribution and production safeguards remain open. Next: SH-010, private Google Drive storage and ownership. Recurring daily full lifecycle, production security, storage, attachments, Android activity detection and long-term delivery remain unverified.

The UI prototype demonstrates first-run guidance, check-ins, warnings and grace periods, individual and shared group messages, independent release schedules, example contact selection, and attachments by filename only. It does not connect to a backend, access device contacts, or deliver messages. Android remains the primary production target; the HTML defines the intended experience rather than a final framework decision.

No real personal content, API keys, or deployment URLs belong in this public repository. The original SH-001–008 editor prototype still needs a sanitised source export. The separate SH-009 C# provisioning test source is committed in [experiments/SH-009](experiments/SH-009/StillHere.ProvisioningTest).
