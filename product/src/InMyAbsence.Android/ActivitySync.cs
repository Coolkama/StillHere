using System.Security.Cryptography;
using System.Text.Json;
using Android.Content;
using Android.Runtime;
using AndroidX.Work;
using InMyAbsence.Core;
using Task=System.Threading.Tasks.Task;

namespace InMyAbsence.AndroidApp;

public sealed class PreviewState
{
    public string Status {get;set;}="IDLE";
    public string PendingId {get;set;}="";
    public long PendingObserved {get;set;}
    public string PendingSource {get;set;}="";
    public long LastQueued {get;set;}
    public long LastObserved {get;set;}
    public long LastReceipt {get;set;}
    public string LastSource {get;set;}="";
    public int Attempts {get;set;}
    public int BackgroundRuns {get;set;}
    public int Accepted {get;set;}
    public int Cancellations {get;set;}
    public string Marker {get;set;}="IDLE";
    public bool Halted {get;set;}
    public List<CheckInReceipt> History {get;set;}=[];
}

// Single durable, bounded outbox. A candidate is not owner identity or release authority.
public static class ActivitySync
{
    static readonly SemaphoreSlim Gate=new(1,1);
    const string WorkName="ima-preview-flush-v1";
    static long Now=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    internal static ISharedPreferences Prefs(Context c)=>c.GetSharedPreferences("ima_preview",FileCreationMode.Private)!;
    public static PreviewState Read(Context c)
    {
        var s=JsonSerializer.Deserialize<PreviewState>(Prefs(c).GetString("state","{}")!)??throw new ProbeFailure("LOCAL_PREVIEW_UNREADABLE");
        // Backfill only the previous verified latest receipt, never synthesize history from the counter.
        s.History=CheckInHistory.Remember(s.History,s.Accepted,s.LastObserved,s.LastReceipt,s.LastSource);
        return s;
    }
    static void Save(Context c,PreviewState s)
    {
        using var edit=Prefs(c).Edit()!;
        if(!edit.PutString("state",JsonSerializer.Serialize(s))!.Commit())throw new ProbeFailure("LOCAL_OUTBOX_WRITE_FAILED");
    }
    public static bool IsClosing(Context c)
    {
        try{return (JsonSerializer.Deserialize<BackendState>(c.GetSharedPreferences("ima_backend",FileCreationMode.Private)!.GetString("state","{}")!)??throw new InvalidOperationException()).CloseRequested;}
        catch{return true;} // Unreadable closure state must never permit activity.
    }
    public static bool IsDeliveryMigrating(Context c)
    {
        try{return (JsonSerializer.Deserialize<BackendState>(c.GetSharedPreferences("ima_backend",FileCreationMode.Private)!.GetString("state","{}")!)??throw new InvalidOperationException()).BlockingDeliverySync;}
        catch{return true;}
    }
    public static void ClearClosedHistory(Context c)
    {
        using var e=Prefs(c).Edit()!;
        if(!e.Clear()!.Commit())throw new ProbeFailure("PREVIEW_HISTORY_CLEAR_FAILED");
    }
    static BackendState Backend(Context c)
    {
        var b=JsonSerializer.Deserialize<BackendState>(c.GetSharedPreferences("ima_backend",FileCreationMode.Private)!.GetString("state","{}")!)??throw new ProbeFailure("LOCAL_BACKEND_INVALID");
        var d=Device.Read(c);
        if(b.CloseRequested||b.BlockingDeliverySync||b.Status!="SETUP_COMPLETE"||b.AwaitingSetup||!b.DeploymentsVerified||b.Pending.Length>0||
            !d.Connected||!d.NegativeTests||!KeyVault.IsDeviceKey(c)||!Transport.IsEndpoint(b.PublicUrl,b.PublicId))
            throw new ProbeFailure("VERIFY_CONNECTION_FIRST");
        return b;
    }
    static void Pending(PreviewState s,long when,string source)
    {
        s.PendingId=Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        s.PendingObserved=when;s.PendingSource=source;s.LastQueued=when;
        s.Attempts=0;s.Halted=false;s.Status="ACTIVITY_PENDING";
    }
    static void ClearPending(PreviewState s)
    {s.PendingId="";s.PendingObserved=0;s.PendingSource="";s.Halted=false;}
    static void ReadLedger(PreviewState s,JsonElement j)
    {
        s.Accepted=j.GetProperty("accepted").GetInt32();
        s.Cancellations=j.GetProperty("cancellations").GetInt32();
        s.Marker=j.GetProperty("marker").GetString()??"UNKNOWN";
        s.LastObserved=j.GetProperty("lastObserved").GetInt64();
        s.LastReceipt=j.GetProperty("lastReceipt").GetInt64();
        s.LastSource=j.GetProperty("lastSource").GetString()??"";
        s.History=CheckInHistory.Remember(s.History,s.Accepted,s.LastObserved,s.LastReceipt,s.LastSource);
    }
    static async Task<JsonElement> Send(Context c,BackendState b,string op,string payload)
    {
        byte[] bytes=KeyVault.ReadOrCreate(c,false);
        try
        {
            string key=Convert.ToBase64String(bytes);
            var req=Device.Request(key,op,payload);
            return Device.Verify(await Device.Post(b,req),req.nonce,key);
        }
        finally{CryptographicOperations.ZeroMemory(bytes);}
    }
    public static async Task Manual(Context c)
    {
        await Gate.WaitAsync();
        try
        {
            _=Backend(c);
            var s=Read(c);
            if(s.PendingId.Length>0)throw new ProbeFailure("ACTIVITY_ALREADY_PENDING");
            long now=Now;
            if(now<=s.LastObserved||now<=s.LastQueued)throw new ProbeFailure("CLOCK_CHECK_REQUIRED");
            Pending(s,now,PreviewRules.Manual);Save(c,s);
        }
        finally{Gate.Release();}
        Schedule(c);
    }
    public static async Task CaptureAndSchedule(Context c)
    {
        bool schedule=false;
        await Gate.WaitAsync();
        try
        {
            var s=Read(c);
            try{_=Backend(c);}catch(ProbeFailure){return;}
            var o=ActivityEngine.Read(c);bool access=ActivityEngine.HasAccess(c);
            if(s.PendingSource==PreviewRules.Unlock&&!PreviewRules.CanSendUnlock(o.Running,access,o.Gap,o.Floor,s.PendingObserved,Now))
            {ClearPending(s);s.Status="CANDIDATE_DISCARDED_COVERAGE_OR_PERMISSION";Save(c,s);}
            if(s.PendingId.Length==0&&PreviewRules.CanQueueUnlock(o.Running,access,o.Gap,o.Floor,o.LastCandidate,s.LastQueued,s.LastObserved,Now))
            {Pending(s,o.LastCandidate,PreviewRules.Unlock);Save(c,s);}
            schedule=s.PendingId.Length>0&&!s.Halted;
        }
        finally{Gate.Release();}
        if(schedule)Schedule(c);
    }
    public static async Task StartObservation(Context c)
    {
        await Gate.WaitAsync();
        try{_=Backend(c);ActivityEngine.Start(c);}
        finally{Gate.Release();}
    }
    public static async Task StopObservation(Context c)
    {
        await Gate.WaitAsync();
        try
        {
            ActivityEngine.Stop(c);var s=Read(c);
            if(s.PendingSource==PreviewRules.Unlock){ClearPending(s);s.Status="AUTOMATIC_PREVIEW_STOPPED";Save(c,s);}
        }
        finally{Gate.Release();}
    }
    public static async Task FreezeForClose(Context c)
    {
        await Gate.WaitAsync();
        try
        {
            // Wait for any in-flight send to finish, then stop observation and remove
            // the pending preview outbox. The persistent backend fence prevents new work.
            ActivityEngine.Stop(c);
            var s=Read(c);ClearPending(s);s.Status="SERVICE_CLOSING";Save(c,s);
            WorkManager.GetInstance(c).CancelUniqueWork(WorkName);
        }
        finally{Gate.Release();}
    }
    public static async Task Discard(Context c)
    {
        await Gate.WaitAsync();
        try{var s=Read(c);ClearPending(s);s.Status="PENDING_DISCARDED_LOCALLY";Save(c,s);}
        finally{Gate.Release();}
    }
    public static async Task Arm(Context c)
    {
        await Gate.WaitAsync();
        try
        {
            var b=Backend(c);var s=Read(c);
            if(s.PendingId.Length>0)throw new ProbeFailure("ACKNOWLEDGE_PENDING_ACTIVITY_FIRST");
            var j=await Send(c,b,"armPreview","{}");
            if(j.GetProperty("status").GetString()!="SIMULATION_ARMED")throw new ProbeFailure("MARKER_ACK_INVALID");
            ReadLedger(s,j);s.Status="SIMULATION_ARMED";Save(c,s);
        }
        finally{Gate.Release();}
    }
    public static async Task<bool> Flush(Context c)
    {
        await Gate.WaitAsync();
        try
        {
            if(IsClosing(c)||IsDeliveryMigrating(c))return true;
            var s=Read(c);
            if(s.PendingId.Length==0||s.Halted)return true;
            if(s.PendingSource==PreviewRules.Unlock)
            {
                var o=ActivityEngine.Read(c);
                if(!PreviewRules.CanSendUnlock(o.Running,ActivityEngine.HasAccess(c),o.Gap,o.Floor,s.PendingObserved,Now))
                {ClearPending(s);s.Status="CANDIDATE_DISCARDED_COVERAGE_OR_PERMISSION";Save(c,s);return true;}
                // A wall-clock/reboot discontinuity since the last successful scan invalidates pending automatic evidence.
                if(ActivityRules.ClockDiscontinuity(o.LastWall,o.LastElapsed,Now,global::Android.OS.SystemClock.ElapsedRealtime()))
                {ClearPending(s);s.Status="CANDIDATE_DISCARDED_CLOCK_GAP";Save(c,s);return true;}
            }
            if(!PreviewRules.Fresh(s.PendingObserved,Now)||s.Attempts>=PreviewRules.MaxAttempts)
            {s.Halted=true;s.Status="PENDING_EXPIRED_OR_RETRY_LIMIT";Save(c,s);return true;}
            s.Attempts++;s.BackgroundRuns++;Save(c,s);
            try
            {
                var b=Backend(c);
                string payload=JsonSerializer.Serialize(new {eventId=s.PendingId,observedAt=s.PendingObserved,source=s.PendingSource});
                var j=await Send(c,b,"previewActivity",payload);
                if(j.GetProperty("eventId").GetString()!=s.PendingId||j.GetProperty("observedAt").GetInt64()!=s.PendingObserved||
                    j.GetProperty("source").GetString()!=s.PendingSource||j.GetProperty("status").GetString() is not ("ACCEPTED" or "ALREADY_ACCEPTED")||
                    j.GetProperty("lastObserved").GetInt64()!=s.PendingObserved)throw new ProbeFailure("ACK_EVENT_MISMATCH");
                ReadLedger(s,j);ClearPending(s);s.Status="ACKNOWLEDGED";Save(c,s);return true;
            }
            catch(ProbeFailure e) when(RecoveryRules.TransientStatus(e.Message))
            {s.Halted=s.Attempts>=PreviewRules.MaxAttempts;s.Status=s.Halted?"PENDING_RETRY_LIMIT":"PENDING_NETWORK_OR_UNKNOWN";Save(c,s);return s.Halted;}
            catch(ProbeFailure e){s.Halted=true;s.Status=e.Message;Save(c,s);return true;}
            catch{ s.Halted=s.Attempts>=PreviewRules.MaxAttempts;s.Status=s.Halted?"PENDING_RETRY_LIMIT":"PENDING_NETWORK_OR_UNKNOWN";Save(c,s);return s.Halted; }
        }
        finally{Gate.Release();}
    }
    public static void Schedule(Context c)
    {
        if(IsClosing(c))return;
        var builder=new OneTimeWorkRequest.Builder(Java.Lang.Class.FromType(typeof(PreviewFlushWorker)));
        builder.SetConstraints(new Constraints.Builder().SetRequiredNetworkType(NetworkType.Connected).Build());
        WorkManager.GetInstance(c).EnqueueUniqueWork(WorkName,ExistingWorkPolicy.Keep,(OneTimeWorkRequest)builder.Build());
    }
}

[Register("com/coolkama/inmyabsence/PreviewFlushWorker")]
[Preserve(AllMembers=true)]
public sealed class PreviewFlushWorker(Context context,WorkerParameters parameters):Worker(context,parameters)
{
    public override Result DoWork()
    {
        try{return ActivitySync.Flush(ApplicationContext).GetAwaiter().GetResult()?Result.InvokeSuccess():Result.InvokeRetry();}
        catch{return Result.InvokeFailure();}
    }
}


