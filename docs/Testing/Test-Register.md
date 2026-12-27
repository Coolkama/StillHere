# StillHere — Backend validation register

Updated: 27 December 2026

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
| SH-009 | Personal backend provisioning and OAuth | Not started |

## Constraints
Zero developer-funded infrastructure; user-owned backend; test messages only to consenting test recipients; no real legacy messages during prototyping.

Record observed results separately from assumptions. Do not mark an experiment passed until its acceptance criteria have been demonstrated.
