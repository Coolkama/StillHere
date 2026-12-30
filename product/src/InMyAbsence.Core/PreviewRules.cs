namespace InMyAbsence.Core;

// Only used for the inert integration preview, never release eligibility.
public static class PreviewRules
{
    public const string Manual = "MANUAL_PREVIEW";
    public const string Unlock = "UNLOCK_CANDIDATE_PREVIEW";
    public const int MaxAttempts = 4;
    public static bool Fresh(long observed, long now) =>
        observed > 0 && observed <= now && now - observed <= ActivityRules.MaxAgeMs;

    public static bool CanQueueUnlock(bool running, bool access, bool gap, long floor,
        long observed, long lastQueued, long lastAcknowledged, long now) =>
        running && access && !gap && observed >= floor && observed > lastQueued &&
        observed > lastAcknowledged && Fresh(observed, now);

    public static bool CanSendUnlock(bool running, bool access, bool gap, long floor,
        long observed, long now) =>
        running && access && !gap && observed >= floor && Fresh(observed, now);
}
