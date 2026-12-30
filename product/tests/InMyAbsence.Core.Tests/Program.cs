using InMyAbsence.Core;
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
Check(PreviewRules.CanQueueUnlock(true,true,false,floor,now-500,0,0,now),"fresh opted-in candidate");
Check(!PreviewRules.CanQueueUnlock(false,true,false,floor,now-500,0,0,now),"automatic preview disabled");
Check(!PreviewRules.CanQueueUnlock(true,false,false,floor,now-500,0,0,now),"permission missing");
Check(!PreviewRules.CanQueueUnlock(true,true,true,floor,now-500,0,0,now),"coverage unknown");
Check(!PreviewRules.CanQueueUnlock(true,true,false,now,now-500,0,0,now),"before new coverage floor");
Check(!PreviewRules.CanQueueUnlock(true,true,false,floor,now-500,now-500,0,now),"already queued");
Check(!PreviewRules.CanQueueUnlock(true,true,false,floor,now-500,0,now-500,now),"already acknowledged");
Check(!PreviewRules.CanSendUnlock(false,true,false,floor,now-500,now),"stop before pending send");
Check(!PreviewRules.CanSendUnlock(true,false,false,floor,now-500,now),"revocation before pending send");
Check(!PreviewRules.CanSendUnlock(true,true,true,floor,now-500,now),"gap before pending send");
Check(!PreviewRules.Fresh(now+1,now),"future timestamp");
Check(!PreviewRules.Fresh(now-ActivityRules.MaxAgeMs-1,now),"expired timestamp");
Console.WriteLine($"PASS {n} local classifier and preview eligibility assertions. No phone evidence yet.");
