# StillHere — Backend validation register

Updated: 30 December 2026

| ID | Experiment | Status |
|---|---|---|
| SH-001 | [Cloud execution and email delivery](SH-001-Email-Delivery.md) | Passed |
| SH-002 | [Persistent heartbeat storage](SH-002-Persistent-Storage.md) | Passed |
| SH-003 | [Scheduled unattended execution](SH-003-Unattended-Execution.md) | Passed (one-off) |
| SH-004 | [HTTPS API endpoint](SH-004-HTTPS-API.md) | Passed |
| SH-005 | [C# connectivity](SH-005-CSharp-Connectivity.md) | Passed |
| SH-006 | [Secure authentication and replay protection](SH-006-Authentication.md) | Passed (basic tests) |
| SH-007 | [Heartbeat expiry and warning](SH-007-Heartbeat-Expiry.md) | Passed (basic tests) |
| SH-008 | [Automatic test message release and cancellation](SH-008-Message-Release.md) | Passed (basic simulated lifecycle) |
| SH-009 | [Personal backend provisioning and OAuth](SH-009-Provisioning-OAuth.md) | Core feasibility demonstrated (B–E3/F1 passed; F cleanup/rollback and distribution remain open) |

| SH-010 | [Private Google Drive file storage and ownership](SH-010-Private-Drive-Storage.md) | Live creation/ownership/privacy and persistence passed; independent My Drive/console confirmation outstanding |
| SH-011 | [Attachment upload, retrieval and deletion](SH-011-Attachment-Roundtrip.md) | PASS — bounded private and fresh-device round trips, including fail-closed recovery |
| SH-012 | [Email delivery with attachments](SH-012-Attachment-Mail.md) | PASS — owner receipt reported, verified attachment, SENT and zero triggers |
| SH-013 | [Message create/read/update/delete](SH-013-Draft-CRUD.md) | PASS — bounded live synthetic draft CRUD and independent revisions |
| SH-014 | [Individual and shared group recipients; independent release policies](SH-014-Recipients-Policies.md) | SH-014A live PASS; actual group delivery deferred to end-to-end testing |
| SH-015 | [Recurring daily monitoring and calendar boundaries](SH-015-Recurring-Monitoring.md) | PASS — 22/22 calendar checks, daily registration, three accelerated recurring executions and verified zero triggers; actual multi-day firing untested |
| SH-016 | [Durable duplicate-delivery prevention](SH-016-Durable-Delivery-Ledger.md) | PASS — bounded live synthetic ledger, fresh execution and duplicate/uncertain fencing; real transport reconciliation untested |
| SH-017 | [Failure recovery, retries and backend health](SH-017-Failure-Recovery.md) | PASS — bounded live synthetic retries, safe recovery, unchanged uncertain ledger; actual provider faults untested |
| SH-018 | [Data encryption, key release and privacy](Integrated-Backend-Probe.md) | Bounded live crypto PASS; server-side decryption/encrypted Drive storage/key vault remain open |
| SH-019 | [Quotas, availability and account longevity](Integrated-Backend-Probe.md) | Live quota reads PASS; longevity, exhaustion and reset untested |
| SH-020 | [Complete unattended end-to-end simulation](Integrated-Backend-Probe.md) | Synthetic unattended lifecycle PASS; actual warning/release mail and group delivery pending |
| SH-021 | [Authenticated heartbeat and cancellation](Integrated-Backend-Probe.md) | Bounded live authenticated cancellation PASS; actual Android and production policy pending |
| SH-022 | [Authentication hardening, rotation, concurrency and abuse resistance](Integrated-Backend-Probe.md) | Bounded live auth/rotation/concurrent replay PASS; production hardening pending |
| SH-023 | [Android proof-of-life signals and background operation](SH-023-Android-Integration.md) | Local-only APK + initial Samsung S25 Ultra tests PASS (manual, unlock candidates, overnight background scheduling, reboot, force-stop/relaunch, permission revoke/restore, basic contact picker); initial battery observation satisfactory. Scoped phone enrolment, signed outbox/acknowledgements, inert cancellation, cleanup, battery saver and other-device tests pending |
| SH-024 | [Phone-only provisioning, upgrades, recovery and uninstallation](SH-024-Phone-Provisioning.md) | SH-024A bounded live PASS: Android OAuth (1 interactive/5 silent), isolated creation, deployment, in-place upgrade and deployment rollback at same URL. [SH-024B](SH-024B-Phone-Runtime.md) bounded live PASS: separate owner/public endpoints, runtime consent/private Drive, Keystore-wrapped HMAC pairing, signed offline one-worker ACK, exact timestamp, inert cancellation, duplicate ACK and revocation; [SH-024C](SH-024C-Guided-Setup.md) bounded live PASS: automatic owner-approved storage/enrolment, actual browser return, no clipboard pairing, reopened authenticated verification (2 checks, unchanged OAuth/browser counters); production consent verification, actual APK update, HEAD/data rollback, recovery and cleanup pending |
| SH-025 | [Product Android integration preview](https://github.com/Coolkama/StillHere/tree/product/in-my-absence/product) | BUILD/MOCK PASS: 106 backend and 32 local C# assertions, compiled stable product app ID; live integrated automatic candidate, offline receipt/cancellation, permanent signing and install-over-update all pending; no real monitoring or delivery |

The first eight experiments passed **only their documented prototype acceptance criteria**. Additional tests were agreed/proposed during the discussion; numbering beyond SH-020 is a proposed extension. See [handover](../../HANDOVER.md) for detail and resume point. SH-024A bounded phone-only setup/upgrade/rollback passed. SH-024B bounded phone runtime/transport PASS; SH-024C guided setup and reopened reconnection PASS; continue integration of SH-023 automatic activity candidates under explicit conservative policy; retain isolated SH-009 test backend until cleanup testing (SH-024).

## UI checkpoint — requirements for later validation

The [UI prototype v7](../../prototypes/ui/StillHere-v7.html) and [UI design record](../UI-Prototype.md) demonstrate the intended experience; they do not change any backend experiment's result. The prototype's 36 local model/setup-flow assertions are not production backend evidence.

Extend SH-014 acceptance criteria to verify: single-recipient delivery; a shared group delivered as one email with every selected recipient visible in To (not BCC); explicit group address-visibility confirmation; per-message recipient list, content, attachments, warning/grace policy and delivery state; the same recipient in several independent messages; case-insensitive duplicate rejection within one message; safe handling of invalid addresses, partial failures, quotas and retries without unintended duplicate releases. Only test with consenting example recipients after the relevant safety prerequisites are met. Native device contact-picker access and selected-address handling require separate Android integration validation; no bulk address-book import.

## Constraints
Zero developer-funded infrastructure; user-owned backend; test messages only to consenting test recipients; no real legacy messages during prototyping.

Record observed results separately from assumptions. Do not mark an experiment passed until its acceptance criteria have been demonstrated.
