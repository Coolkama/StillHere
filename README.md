# StillHere

A user-owned digital legacy and continuity application, designed to send user-configured messages only after missing proof of life, warnings and a grace period. Missing confirmation is not confirmation of death, and StillHere is not a legal will.

**Status: experimental prototype — do not use for real legacy messages yet.**

## Architecture

- Primary target: Android, using C#/.NET for Android; Windows support optional.
- Independent Google Apps Script backend in each user's own Google account.
- Script Properties for state; private Google Drive storage for future message/attachment management; MailApp for delivery.
- Event-driven proof-of-life checks and one daily server-side monitor using calendar days (boundary details pending).
- Goal: £0 developer-funded infrastructure, no developer-operated server.

## Project records

- [Handover and design decisions](HANDOVER.md)
- [Backend experiment register](docs/Testing/Test-Register.md)

The first eight proof-of-concept experiments passed their limited acceptance criteria. SH-009 demonstrated automated personal backend creation, deployment, upgrades, browser runtime consent, owner-only one-off email delivery and paired-device HMAC ping without Google OAuth. Cleanup/rollback, distribution and production safeguards remain open. Next: SH-010, private Google Drive storage and ownership. Recurring daily full lifecycle, production security, storage, attachments, Android activity detection and long-term delivery remain unverified.

No real personal content, API keys, or deployment URLs belong in this public repository. The original SH-001–008 editor prototype still needs a sanitised source export. The separate SH-009 C# provisioning test source is committed in [experiments/SH-009](experiments/SH-009/StillHere.ProvisioningTest).
