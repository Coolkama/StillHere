# SH-023 local Android probe (0.1.0)
First phase of the [Android integration investigation](../../docs/Testing/SH-023-Android-Integration.md).

**Local-only diagnostic app:** no INTERNET permission, no Google sign-in, no backend pairing, no real monitoring or message delivery. It is deliberately separate from the future production app. Uses C#/.NET 10 Android, WorkManager (15-minute *requested* test interval), Usage Access (optional) and native email contact picker. Test unlock candidates are NOT verified identity. Package/class names from the usage API are never read. Only category timestamps/counts are stored; manually chosen contact is shown in-memory and not in diagnostics. Local settings disable backup. No permanent foreground service or battery exemption.

## Phone test
1. Install the owner-accessible **draft** test APK. Temporarily approve installation from your browser only if needed, then restore the setting. This is a disposable, differently signed test package; future builds may require uninstalling this package first and losing test state.
2. Open it; with Usage Access off, tap **I'm here**. Confirm local manual count and no reported server connection.
3. Select **Open Usage Access settings**, choose In My Absence Test and enable optional access. Return, **Start 15-minute background observation**. Note the local baseline. Do not grant unnecessary permissions.
4. Lock and unlock, then **Scan now** to check whether the actual unlock candidate appears. Repeat scan: count shouldn't rise absent new qualifying events. With phone locked, allow notification/screen wakes and a worker run; those are not themselves candidates.
5. Leave app in background and wait 20–40 minutes; scheduling is inexact. Reopen and refresh displayed status (does not itself scan). Note recorded worker timestamp/count, coverage and candidate timestamps. Test reboot/first unlock, battery saver, airplane mode (probe is already offline), dismiss from recents, force stop and explicit reopen; permission revocation/restoration; report misses rather than assuming success. Pause/reset when finished.
6. Optional contact picker: choose only a dummy contact or fictional address, cancel, test missing/multiple addresses. The selection remains in memory and is excluded from diagnostics. No bulk contacts access.
7. Copy diagnostics if comfortable sharing timestamps/counts, never actual contacts or keys. Stop/reset and revoke Usage Access when done.

The build uses the standard public-repo Ubuntu hosted runner, no paid runner, no Actions artifact uploads/caches. A temporary signing key is regenerated per run (not uploaded); APK and SHA256 checksums go to an owner-accessible draft release. No production or public release authorised. No phone evidence exists merely because source code or an APK builds.

## Remaining
Backend enrolment, authentication/role separation, Android Keystore phone credential, durable offline signed outbox and server confirmations, inert cancellation, extended battery/coverage tests and cleanup remain to be implemented and verified. This APK only probes local activity and the selected-contact path. WorkManager version, actual SDK compatibility and OEM behaviour must be checked on real device.
