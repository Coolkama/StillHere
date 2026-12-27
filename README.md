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

Eight of the original nine proof-of-concept experiments have passed their limited acceptance criteria. Automatic personal backend provisioning and OAuth (SH-009) is next. Recurring daily full lifecycle, production security, storage, attachments, Android activity detection and long-term delivery remain unverified.

No real personal content, API keys, or deployment URLs belong in this public repository. The test code remains in the owner's Apps Script editor and local C# project; a sanitised source export is still required.
