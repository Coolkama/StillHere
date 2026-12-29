using ActivityProbe.Core;
int n = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception("FAIL " + name);
    Console.WriteLine("PASS " + name);
    n++;
}
const long now = 1_800_000_000_000;
long floor = now - 60_000;
Check(ActivityRules.IsAutomaticCandidate(18, now - 500, floor, 0, now), "recent keyguard dismissal candidate");
foreach (int kind in new[] { 1, 15, 16, 17, 19, 26, 27, 999 })
    Check(!ActivityRules.IsAutomaticCandidate(kind, now - 500, floor, 0, now), $"non-qualifying event {kind}");
Check(!ActivityRules.IsAutomaticCandidate(18, now, now + 1, 0, now), "before enrolment");
Check(!ActivityRules.IsAutomaticCandidate(18, now + 1, floor, 0, now), "future");
Check(!ActivityRules.IsAutomaticCandidate(18, now - 500, floor, now - 500, now), "duplicate");
Check(!ActivityRules.IsAutomaticCandidate(18, now - 501, floor, now - 500, now), "older");
Check(!ActivityRules.IsAutomaticCandidate(18, now - ActivityRules.MaxAgeMs - 1, 0, 0, now), "stale");
Check(ActivityRules.ScanStart(floor, now - 300, now) == floor, "overlap bounded by starting time");
Check(ActivityRules.ScanStart(0, now - 2 * ActivityRules.MaxAgeMs, now) == now - ActivityRules.MaxAgeMs, "bounded history");
Check(!ActivityRules.ClockDiscontinuity(now, 1000, now + 60_000, 61_000), "normal clock");
Check(ActivityRules.ClockDiscontinuity(now, 100_000, now + 10_000, 1_000), "reboot");
Check(ActivityRules.ClockDiscontinuity(now, 1_000, now - 1, 2_000), "clock rolls backwards");
Check(ActivityRules.ClockDiscontinuity(now, 1_000, now + 600_000, 2_000), "clock jumps forward");
Console.WriteLine($"PASS {n} local classifier assertions. No phone evidence yet.");
