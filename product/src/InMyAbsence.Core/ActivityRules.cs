namespace InMyAbsence.Core;

// These are candidate observations, never proof of identity or permission to release.
public static class ActivityRules
{
    public const int ActivityResumed = 1;
    public const int UserInteraction = 7;
    public const int ShortcutInvocation = 8;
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

// Local research counters only. These observations never qualify a check-in.
// Screen state is intentionally unknown until a screen-state event occurs in
// the observed interval. Do not persist or inspect package or class names.
public sealed class AlternativeActivityDiagnostics
{
    public long LastUserInteraction { get; set; }
    public int UserInteractionCount { get; set; }
    public long LastShortcutInvocation { get; set; }
    public int ShortcutInvocationCount { get; set; }
    public long LastScreenNonInteractive { get; set; }
    public int ScreenNonInteractiveCount { get; set; }
    public long LastInteractiveForeground { get; set; }
    public int InteractiveForegroundCount { get; set; }
    public long ScreenStateChangedAt { get; set; }
    public bool ScreenInteractive { get; set; }
    public int SkippedScans { get; set; }

    public static bool IsTracked(int kind) => kind is ActivityRules.UserInteraction
        or ActivityRules.ShortcutInvocation or ActivityRules.ScreenInteractive
        or ActivityRules.ScreenNonInteractive or ActivityRules.ActivityResumed;

    public void BreakCoverage()
    {
        ScreenStateChangedAt = 0;
        ScreenInteractive = false;
    }

    // Calls are ordered by event time. Per-kind high-water marks avoid duplicate
    // counts when scans overlap. Unknown/equal/older screen state is not evidence
    // of an interactive foreground resume.
    public void Observe(int kind, long ts, long begin, long end, long floor)
    {
        if (ts <= 0 || ts < begin || ts >= end || ts < floor) return;
        switch (kind)
        {
            case ActivityRules.UserInteraction when ts > LastUserInteraction:
                LastUserInteraction = ts; UserInteractionCount++; break;
            case ActivityRules.ShortcutInvocation when ts > LastShortcutInvocation:
                LastShortcutInvocation = ts; ShortcutInvocationCount++; break;
            case ActivityRules.ScreenInteractive:
                if (ts > ScreenStateChangedAt)
                { ScreenStateChangedAt = ts; ScreenInteractive = true; }
                break;
            case ActivityRules.ScreenNonInteractive:
                if (ts > LastScreenNonInteractive)
                { LastScreenNonInteractive = ts; ScreenNonInteractiveCount++; }
                // If screen events tie, non-interactive wins conservatively.
                if (ts >= ScreenStateChangedAt)
                { ScreenStateChangedAt = ts; ScreenInteractive = false; }
                break;
            case ActivityRules.ActivityResumed when ScreenInteractive &&
                ScreenStateChangedAt > 0 && ts > ScreenStateChangedAt &&
                ts > LastInteractiveForeground:
                LastInteractiveForeground = ts; InteractiveForegroundCount++; break;
        }
    }
}
