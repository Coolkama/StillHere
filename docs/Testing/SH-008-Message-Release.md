# SH-008 — Automatic test message release and cancellation

Date: 27 December 2026 (UTC)

Status: Passed (basic simulated lifecycle).

Configuration: three calendar days of inactivity, two calendar days of grace from recorded warning, Europe/London time zone, test mode, own email address only. Manual script execution and simulated dates.

## Observed results

| UTC time | Observation |
|---|---|
| 00:16:21 | Monitoring and release initialised |
| 00:16:37 | Heartbeat backdated |
| 00:16:58 | Warning sent after four days inactive |
| 00:17:23 | Release blocked: zero days since warning |
| 00:17:44 | Heartbeat received; pending release cancelled |
| 00:18:01 | No pending release |
| 00:18:32 | Heartbeat backdated again |
| 00:18:48 | Second warning sent |
| 00:19:10 | Warning date backdated |
| 00:19:28 | Test legacy message released: four days inactive, three days since warning |
| 00:19:51 | Message already released; duplicate suppressed |

User confirmed exactly two warning emails and one test legacy message. All eleven execution checks passed.

## Limitations
Recurring unattended lifecycle, exact boundary conditions, authenticated heartbeat cancellation, concurrent requests, and crash-safe delivery remain untested. Mail sending and recording success are not atomic. Simulation functions are development-only. The release is provisionally one-time. No actual legacy data, credentials or deployment URL recorded.
