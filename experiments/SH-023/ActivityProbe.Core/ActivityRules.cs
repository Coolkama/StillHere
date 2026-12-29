namespace ActivityProbe.Core;

// These are candidate observations, never proof of identity or permission to release.
public static class ActivityRules
{
    public const int ActivityResumed = 1;
    public const int ScreenInteractive = 15;
    public const int ScreenNonInteractive = 16;
    public const int KeyguardShown = 17;
    public const int KeyguardHidden = 18;
    public const int DeviceStartup = 27;
    public const long MaxAgeMs = 24 * 60 * 60 * 1000L;
    public const long OverlapMs = 2 * 60 * 1000L;
    public const long ClockToleranceMs = 2 * 60 * 1000L;

    public static bool IsAutomaticCandidate(int kind, long eventMs, long floorMs,
        long latestCandidateMs, long nowMs) =>
        kind == KeyguardHidden && eventMs > 0 && eventMs >= floorMs &&
        eventMs > latestCandidateMs && eventMs <= nowMs &&
        nowMs - eventMs <= MaxAgeMs;

    public static bool ClockDiscontinuity(long priorWall, long priorElapsed,
        long wall, long elapsed) =>
        priorWall > 0 && (elapsed < priorElapsed || wall < priorWall ||
            Math.Abs((wall - priorWall) - (elapsed - priorElapsed)) > ClockToleranceMs);

    public static long ScanStart(long floor, long previousEnd, long now) =>
        Math.Max(Math.Max(floor, previousEnd - OverlapMs), now - MaxAgeMs);
}
