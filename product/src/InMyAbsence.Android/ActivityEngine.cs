using System.Text.Json;
using InMyAbsence.Core;
using Android.App;
using Android.App.Usage;
using Android.Content;
using Android.OS;
using Android.Runtime;
using AndroidX.Work;

namespace InMyAbsence.AndroidApp;

public sealed class ObservationState
{
    public bool Running { get; set; }
    public bool Gap { get; set; }
    public long SessionStart { get; set; }
    public long Floor { get; set; }
    public long LastScanEnd { get; set; }
    public long LastScanAttempt { get; set; }
    public long LastElapsed { get; set; }
    public long LastWall { get; set; }
    public long LastManual { get; set; }
    public long LastCandidate { get; set; }
    public long LastScreenWake { get; set; }
    public long LastForeground { get; set; }
    public long LastKeyguardShown { get; set; }
    public long LastWorker { get; set; }
    public int BackgroundRuns { get; set; }
    public int SuccessfulScans { get; set; }
    public int ManualCount { get; set; }
    public int CandidateCount { get; set; }
    public int WakeCount { get; set; }
    public int ForegroundCount { get; set; }
    public int GapCount { get; set; }
    public AlternativeActivityDiagnostics Alternative { get; set; } = new();
    public string Status { get; set; } = "NOT_STARTED";
}

public static class ActivityEngine
{
    static readonly object Gate = new();
    static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    static ISharedPreferences Prefs(Context c) => c.GetSharedPreferences("ima_observation", FileCreationMode.Private)!;
    static ObservationState Load(Context c)
    {
        string? raw = Prefs(c).GetString("state", null);
        return raw is null ? new ObservationState() : JsonSerializer.Deserialize<ObservationState>(raw)
            ?? throw new InvalidOperationException("Local state unreadable");
    }
    static void Save(Context c, ObservationState s)
    {
        using var edit = Prefs(c).Edit()!;
        if (!edit.PutString("state", JsonSerializer.Serialize(s))!.Commit())
            throw new InvalidOperationException("Local state write failed");
    }
    public static ObservationState Read(Context c) { lock (Gate) return Load(c); }
    public static bool HasAccess(Context c)
    {
        try
        {
            var appOps = (AppOpsManager?)c.GetSystemService(Context.AppOpsService);
            return appOps?.CheckOpNoThrow("android:get_usage_stats", global::Android.OS.Process.MyUid(), c.PackageName!) == AppOpsManagerMode.Allowed;
        }
        catch { return false; }
    }
    public static void Start(Context c)
    {
        lock (Gate)
        {
            if (!HasAccess(c)) throw new InvalidOperationException("Usage Access is not granted");
            var now = Now;
            var s = Load(c);
            if (!s.Running)
            {
                s.Running = true; s.SessionStart = now; s.Floor = now; s.LastCandidate = 0;
                s.LastScanEnd = now; s.LastWall = now; s.LastElapsed = global::Android.OS.SystemClock.ElapsedRealtime();
                s.Gap = false; s.Alternative.BreakCoverage(); s.Status = "OBSERVING_LOCAL_ONLY";
                Save(c, s);
            }
            try { ActivityScheduler.Schedule(c); }
            catch
            {
                s.Running = false; s.Status = "SCHEDULING_FAILED"; Save(c, s); throw;
            }
        }
    }
    public static void Stop(Context c)
    {
        lock (Gate)
        {
            var s = Load(c); s.Running = false; s.Status = "STOPPED"; Save(c, s);
            ActivityScheduler.Cancel(c);
        }
    }
    public static void Reset(Context c)
    {
        lock (Gate)
        {
            ActivityScheduler.Cancel(c);
            Save(c, new ObservationState());
        }
    }
    public static void Manual(Context c)
    {
        lock (Gate)
        {
            var s = Load(c);
            s.LastManual = Now; s.ManualCount++;
            Save(c, s);
        }
    }
    static void Gap(ObservationState s, long now, string status)
    {
        if (!s.Gap) s.GapCount++;
        s.Gap = true;
        s.Alternative.BreakCoverage();
        s.Floor = now;
        s.LastScanEnd = now;
        s.Status = status;
    }
    public static void Scan(Context c, bool background)
    {
        lock (Gate)
        {
            var s = Load(c);
            if (!s.Running || ActivitySync.IsClosing(c)) return;
            var now = Now;
            var elapsed = global::Android.OS.SystemClock.ElapsedRealtime();
            if (background) { s.LastWorker = now; s.BackgroundRuns++; }
            s.LastScanAttempt = now;
            var clockGap = ActivityRules.ClockDiscontinuity(s.LastWall, s.LastElapsed, now, elapsed);
            s.LastWall = now; s.LastElapsed = elapsed;
            if (!HasAccess(c))
            {
                Gap(s, now, "USAGE_ACCESS_MISSING"); Save(c,s); return;
            }
            if (clockGap || now < s.LastScanEnd || now - s.LastScanEnd > ActivityRules.MaxAgeMs)
            {
                Gap(s, now, "COVERAGE_GAP_CLOCK_REBOOT_OR_HISTORY"); Save(c,s); return;
            }
            if (s.Gap)
            {
                // Unknown interval is not retroactively interpreted as activity.
                s.Gap = false; s.Floor = now; s.LastScanEnd = now;
                s.Status = "COVERAGE_REESTABLISHED"; Save(c,s); return;
            }
            var begin = ActivityRules.ScanStart(s.Floor, s.LastScanEnd, now);
            if (begin >= now) { Save(c,s); return; }
            try
            {
                var service = (UsageStatsManager?)c.GetSystemService(Context.UsageStatsService);
                using var events = service?.QueryEvents(begin, now);
                if (events is null)
                {
                    Gap(s, now, "HISTORY_UNAVAILABLE"); Save(c,s); return;
                }

                // Do not access PackageName or ClassName. Retain only category and event time.
                var candidate = s.LastCandidate;
                var wake = s.LastScreenWake;
                var foreground = s.LastForeground;
                var shown = s.LastKeyguardShown;
                int candidates = 0, wakes = 0, foregrounds = 0;
                var rows = new List<(int Kind, long Timestamp)>();
                var diagnosticRows = new List<(int Kind, long Timestamp)>();
                bool diagnosticOverflow = false;
                using var e = new UsageEvents.Event();
                while (events.HasNextEvent && events.GetNextEvent(e))
                {
                    var kind = (int)e.EventType;
                    if (kind is 1 or 15 or 17 or 18)
                        rows.Add((kind, e.TimeStamp));
                    // Keep the research bound separate: a busy diagnostic stream
                    // must not create a gap in the existing unlock observer.
                    if (!diagnosticOverflow && AlternativeActivityDiagnostics.IsTracked(kind))
                    {
                        if (diagnosticRows.Count == 50_000)
                        { diagnosticOverflow = true; diagnosticRows.Clear(); }
                        else diagnosticRows.Add((kind, e.TimeStamp));
                    }
                    if (rows.Count > 50_000)
                    {
                        Gap(s, now, "HISTORY_BOUND_EXCEEDED"); Save(c,s); return;
                    }
                }
                foreach (var (kind, ts) in rows.OrderBy(x => x.Timestamp))
                {
                    if (ts < begin || ts >= now || ts < s.Floor) continue;
                    if (ActivityRules.IsAutomaticCandidate(kind, ts, s.Floor, candidate, now))
                    {
                        candidate = ts; candidates++;
                    }
                    else if (kind == ActivityRules.ScreenInteractive && ts > wake)
                    {
                        wake = ts; wakes++;
                    }
                    else if (kind == ActivityRules.ActivityResumed && ts > foreground)
                    {
                        foreground = ts; foregrounds++;
                    }
                    else if (kind == ActivityRules.KeyguardShown && ts > shown) shown = ts;
                }
                if (!HasAccess(c)) { Gap(s,now,"USAGE_ACCESS_REVOKED"); Save(c,s); return; }
                if (diagnosticOverflow)
                {
                    s.Alternative.SkippedScans++;
                    s.Alternative.BreakCoverage();
                }
                else
                {
                    // At a tied timestamp process screen-off before foreground;
                    // screen-on alone cannot establish interaction.
                    foreach (var (kind, ts) in diagnosticRows.OrderBy(x => x.Timestamp)
                        .ThenBy(x => x.Kind == ActivityRules.ScreenNonInteractive ? 0 : 1))
                        s.Alternative.Observe(kind, ts, begin, now, s.Floor);
                }
                s.LastCandidate = candidate; s.CandidateCount += candidates;
                s.LastScreenWake = wake; s.WakeCount += wakes;
                s.LastForeground = foreground; s.ForegroundCount += foregrounds;
                s.LastKeyguardShown = shown;
                s.LastScanEnd = now; s.SuccessfulScans++;
                s.Status = "SCAN_COMPLETE";
                Save(c,s);
            }
            catch
            {
                // Fail closed; do not expose exception contents or claim the interval was observed.
                var failed = Load(c);
                failed.LastScanAttempt = now;
                if (background) { failed.LastWorker = now; failed.BackgroundRuns++; }
                failed.LastWall = now; failed.LastElapsed = elapsed;
                Gap(failed, now, "SCAN_ERROR"); Save(c,failed);
            }
        }
    }
    public static string Time(long n) => n == 0 ? "Not observed" : DateTimeOffset.FromUnixTimeMilliseconds(n).ToLocalTime().ToString("dd MMM HH:mm:ss");
    public static string Diagnostics(Context c)
    {
        var s = Read(c);
        // No user identity, device identifier, application names, contact data or keys.
        return JsonSerializer.Serialize(new {
            stage = "SH-023-LOCAL", version = "0.1.0", networkEnabled = false,
            realDeliveryEnabled = false, realMonitoringEnabled = false,
            usageAccess = HasAccess(c), localObservationEnabled = s.Running,
            androidApi = (int)Build.VERSION.SdkInt, state = s,
            observationsAreCandidatesOnly = true
        }, new JsonSerializerOptions { WriteIndented = true });
    }
}

public static class ActivityScheduler
{
    const string WorkName = "ima-observation-v1";
    public static void Schedule(Context c)
    {
        var builder = new PeriodicWorkRequest.Builder(
            Java.Lang.Class.FromType(typeof(ActivityWorker)), 15L, Java.Util.Concurrent.TimeUnit.Minutes!);
        var request = (PeriodicWorkRequest)builder.Build();
        WorkManager.GetInstance(c).EnqueueUniquePeriodicWork(WorkName, ExistingPeriodicWorkPolicy.Keep, request);
    }
    public static void Cancel(Context c) => WorkManager.GetInstance(c).CancelUniqueWork(WorkName);
}

[Register("com/coolkama/inmyabsence/ActivityWorker")]
[Preserve(AllMembers = true)]
public sealed class ActivityWorker : Worker
{
    public ActivityWorker(Context context, WorkerParameters parameters) : base(context, parameters) { }
    public override Result DoWork()
    {
        try { ActivityEngine.Scan(ApplicationContext, true); ActivitySync.CaptureAndSchedule(ApplicationContext).GetAwaiter().GetResult(); return Result.InvokeSuccess(); }
        catch { return Result.InvokeFailure(); }
    }
}
