# SH-007 — Heartbeat expiry and warnings

Date: 27 December 2026 (UTC)

Status: Passed (basic tests).

## Configuration
Three calendar-day warning threshold, Europe/London time zone, manually executed Apps Script monitoring functions. Persistent warning flag and script lock.

## Observations

| UTC time | Observation |
|---|---|
| 00:12:16 | Monitoring initialised |
| 00:12:35 | Zero days inactive; threshold 3; Active |
| 00:12:55 | Heartbeat backdated to 2026-12-23T00:12:55.328Z |
| 00:13:11 | Four days inactive; warning email sent |
| 00:13:26 | Four days inactive; warning already sent |

User confirmed receipt of exactly one warning email. No legacy messages released.

## Limitations
Exact three-day boundary, daylight-saving transitions, recurring trigger, authenticated heartbeat recovery, and failure recovery remain untested. Sending and persisting the warning flag are not atomic; duplicate delivery is possible after a failure between these operations. Threshold and time zone are provisional test settings. No credentials or deployment URL recorded.
