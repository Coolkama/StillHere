using System.Security.Cryptography;
using System.Text.Json;
using Android.Content;
using Android.Runtime;
using AndroidX.Work;
using InMyAbsence.Core;
using Task=System.Threading.Tasks.Task;

namespace InMyAbsence.AndroidApp;

// A single device owns this workspace. CAS + verified Drive digest protects
// against stale writes. Local edits are preserved on every error.
public sealed class WorkspaceSyncState
{
    public bool Enabled {get;set;}
    public string Status {get;set;}="LOCAL_ONLY";
    public string LastError {get;set;}="";
    public string AckTag {get;set;}="";
    public int AckRevision {get;set;}
    public string PendingTag {get;set;}="";
    public string PendingDigest {get;set;}="";
    public int PendingBaseRevision {get;set;}
    public int Attempts {get;set;}
    public long LastReceipt {get;set;}
}
public static class WorkspaceSync
{
    const string WorkName="ima-workspace-copy-v1";
    static readonly SemaphoreSlim Gate=new(1,1);
    static ISharedPreferences Prefs(Context c)=>c.GetSharedPreferences("ima_workspace_sync",FileCreationMode.Private)!;
    public static WorkspaceSyncState Read(Context c)=>JsonSerializer.Deserialize<WorkspaceSyncState>(Prefs(c).GetString("state","{}")!)??throw new ProbeFailure("WORKSPACE_LOCAL_INVALID");
    static void Save(Context c,WorkspaceSyncState s)
    {
        using var e=Prefs(c).Edit()!;if(!e.PutString("state",JsonSerializer.Serialize(s))!.Commit())throw new ProbeFailure("WORKSPACE_LOCAL_WRITE_FAILED");
    }
    static BackendState Backend(Context c)
    {
        var b=JsonSerializer.Deserialize<BackendState>(c.GetSharedPreferences("ima_backend",FileCreationMode.Private)!.GetString("state","{}")!)??throw new ProbeFailure("LOCAL_BACKEND_INVALID");
        if(b.CloseRequested||b.PublicRevision is not (1 or 2 or 3 or 4 or 5 or 6)||b.BlockingDeliverySync||b.Status!="SETUP_COMPLETE"||b.Pending.Length>0||!b.DeploymentsVerified||
           !Device.Read(c).Connected||!KeyVault.IsDeviceKey(c)||!Transport.IsEndpoint(b.PublicUrl,b.PublicId))throw new ProbeFailure("WORKSPACE_ACCOUNT_ACCESS");
        return b;
    }
    public static void Enable(Context c)
    {
        var s=Read(c);s.Enabled=true;s.Status="WAITING";s.Attempts=0;Save(c,s);
    }
    public static async Task WaitIdle()
    {
        await Gate.WaitAsync();Gate.Release();
    }
    public static async Task FreezeForClose(Context c)
    {
        await Gate.WaitAsync();
        try{WorkManager.GetInstance(c).CancelUniqueWork(WorkName);var s=Read(c);s.Enabled=false;s.Status="SERVICE_CLOSING";Save(c,s);}
        finally{Gate.Release();}
    }
    public static void ClearClosed(Context c)
    {
        using var e=Prefs(c).Edit()!;if(!e.Clear()!.Commit())throw new ProbeFailure("WORKSPACE_CLEAR_FAILED");
    }
    public static void Schedule(Context c,bool afterEdit=false)
    {
        if(ActivitySync.IsClosing(c)||!Read(c).Enabled)return;
        var builder=new OneTimeWorkRequest.Builder(Java.Lang.Class.FromType(typeof(WorkspaceWorker)));
        builder.SetConstraints(new Constraints.Builder().SetRequiredNetworkType(NetworkType.Connected).Build());
        WorkManager.GetInstance(c).EnqueueUniqueWork(WorkName,afterEdit?ExistingWorkPolicy.AppendOrReplace:ExistingWorkPolicy.Keep,(OneTimeWorkRequest)builder.Build());
    }
    static async Task<JsonElement> Send(BackendState b,string key,string op,string payload)
    {
        var q=Device.Request(key,op,payload);
        return Device.Verify(await Device.Post(b,q),q.nonce,key);
    }
    internal static void RequireReadyReceipt(JsonElement j)
    {
        if(j.GetProperty("workspaceProtocol").GetInt32()!=1)throw new ProbeFailure("WORKSPACE_PROTOCOL");
        if(j.GetProperty("status").GetString()=="WORKSPACE_NOT_READY")
        {
            string reason=j.GetProperty("reason").GetString()??"";
            throw new ProbeFailure(reason is "WORKSPACE_IDENTITY" or "WORKSPACE_MISSING" or "WORKSPACE_UNVERIFIED" or "WORKSPACE_FILE_TYPE"?reason:"WORKSPACE_SERVICE_ERROR");
        }
    }
    static (int Revision,string Tag,string Digest,int Bytes) Receipt(JsonElement j)
    {
        RequireReadyReceipt(j);
        if(j.GetProperty("workspaceProtocol").GetInt32()!=1)throw new ProbeFailure("WORKSPACE_PROTOCOL");
        var revision=j.GetProperty("workspaceRevision").GetInt32();var tag=j.GetProperty("workspaceTag").GetString()??"";
        var digest=j.GetProperty("workspaceDigest").GetString()??"";var bytes=j.GetProperty("workspaceBytes").GetInt32();
        if(revision<0||(revision==0?(tag!=""||digest!=""||bytes!=0):(tag.Length!=64||digest.Length!=64||bytes<28||bytes>WorkspaceCrypto.MaxBytes)))
            throw new ProbeFailure("WORKSPACE_RECEIPT_INVALID");
        return (revision,tag,digest,bytes);
    }
    static void Acknowledge(Context c,WorkspaceSyncState s,int revision,string tag)
    {
        s.AckRevision=revision;s.AckTag=tag;s.PendingTag="";s.PendingDigest="";s.PendingBaseRevision=0;s.LastReceipt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        s.Status="SYNCED";s.LastError="";s.Attempts=0;Save(c,s);
    }
    public static async Task<bool> Flush(Context c,bool explicitRetry=false)
    {
        await Gate.WaitAsync();
        byte[]? bytes=null,plain=null;
        WorkspaceSyncState? s=null;
        try
        {
            if(ActivitySync.IsClosing(c)||ActivitySync.IsDeliveryMigrating(c))return true;
            s=Read(c);if(!s.Enabled)return true;
            if(explicitRetry){s.Attempts=0;Save(c,s);}
            if(s.Attempts>=5)return true;
            s.Attempts++;s.Status="SYNCING";Save(c,s);var b=Backend(c);
            bytes=KeyVault.ReadOrCreate(c,false);string key=Convert.ToBase64String(bytes);
            plain=LocalDraftStore.ExportWorkspace(c);string tag=WorkspaceCrypto.Tag(bytes,plain);
            if(b.PublicRevision<5){
                var oldLimited=JsonSerializer.Deserialize<LocalDraftStore.Envelope>(plain)!;
                if(plain.Length>6_000_000-28||oldLimited.Drafts.Any(d=>(d.Content.Formatting?.Count??0)>0||
                     d.Content.Attachments?.Any(f=>f.Bytes.Length>512*1024)==true)||
                   oldLimited.Drafts.Sum(d=>d.Content.Attachments?.Sum(f=>(long)f.Bytes.Length)??0)>2*1024*1024)
                    throw new ProbeFailure("WORKSPACE_UPDATE_REQUIRED");
            }
            var remote=Receipt(await Send(b,key,"workspaceStatus","{}"));
            // Recovery: an exact pending tag + digest + next revision is a valid lost receipt.
            if(s.PendingTag.Length>0&&remote.Tag==s.PendingTag&&remote.Digest==s.PendingDigest&&remote.Revision==s.PendingBaseRevision+1)
                Acknowledge(c,s,remote.Revision,remote.Tag);
            if(remote.Revision!=s.AckRevision||remote.Tag!=s.AckTag)
                throw new ProbeFailure("WORKSPACE_CONFLICT");
            if(remote.Tag==tag){Acknowledge(c,s,remote.Revision,tag);return true;}
            var packed=WorkspaceCrypto.Encrypt(bytes,plain);
            var digest=WorkspaceCrypto.Digest(packed);
            s.PendingTag=tag;s.PendingDigest=digest;s.PendingBaseRevision=remote.Revision;Save(c,s);
            var j=await Send(b,key,"workspacePut",JsonSerializer.Serialize(new{expectedRevision=remote.Revision,tag,digest,ciphertext=Convert.ToBase64String(packed)},Device.TransportJson));
            var receipt=Receipt(j);
            if(j.GetProperty("status").GetString()!="WORKSPACE_SAVED"||receipt.Revision!=remote.Revision+1||
               receipt.Tag!=tag||receipt.Digest!=digest||receipt.Bytes!=packed.Length)throw new ProbeFailure("WORKSPACE_WRITE_UNCONFIRMED");
            Acknowledge(c,s,receipt.Revision,tag);
            // If another local edit happened during transfer, immediately request another bounded run.
            var latest=LocalDraftStore.ExportWorkspace(c);
            try{if(WorkspaceCrypto.Tag(bytes,latest)!=tag){s.Status="WAITING";Save(c,s);return false;}}
            finally{CryptographicOperations.ZeroMemory(latest);}
            return true;
        }
        catch(ProbeFailure e)
        {
            if(s is null)return true;
            s.LastError=System.Text.RegularExpressions.Regex.IsMatch(e.Message,@"\A[A-Z0-9_]{1,80}\z")?e.Message:"WORKSPACE_ERROR";
            s.Status=e.Message=="WORKSPACE_CONFLICT"?"CONFLICT":s.Attempts>=5?"NEEDS_ATTENTION":"WAITING";
            if(e.Message=="WORKSPACE_CONFLICT")s.Attempts=5;
            Save(c,s);return s.Attempts>=5;
        }
        catch
        {
            if(s is null)return true;
            s.LastError="WORKSPACE_NETWORK_OR_STORAGE_ERROR";s.Status=s.Attempts>=5?"NEEDS_ATTENTION":"WAITING";Save(c,s);return s.Attempts>=5;
        }
        finally{if(bytes is not null)CryptographicOperations.ZeroMemory(bytes);if(plain is not null)CryptographicOperations.ZeroMemory(plain);Gate.Release();}
    }
    public static async Task<JsonElement> TestSchedule(Context c,string action)
    {
        await Gate.WaitAsync();
        byte[]? bytes=null,plain=null;
        try{
            var b=Backend(c);var s=Read(c);
            if(!s.Enabled||s.AckRevision<=0)throw new ProbeFailure("WORKSPACE_SYNC_REQUIRED");
            bytes=KeyVault.ReadOrCreate(c,false);plain=LocalDraftStore.ExportWorkspace(c);
            string tag=WorkspaceCrypto.Tag(bytes,plain);
            if(s.AckTag!=tag)throw new ProbeFailure("WORKSPACE_SYNC_REQUIRED");
            var e=JsonSerializer.Deserialize<LocalDraftStore.Envelope>(plain)!;
            var prefs=e.Preferences??ReleasePreferences.Default;
            var plans=e.Drafts.Where(d=>d.Reviewed).Select(d=>{var schedule=ReleasePreparation.ScheduleFor(d.Content,prefs);return new{id=d.Id.ToString("N"),warningDays=schedule.WarningDays,graceDays=schedule.GraceDays};}).ToArray();
            if(plans.Length==0)throw new ProbeFailure("REVIEW_MESSAGE_FIRST");
            string payload=action=="start"?JsonSerializer.Serialize(new{action,tag,zone=prefs.TimeZoneId,plans}):JsonSerializer.Serialize(new{action,tag});
            var j=await Send(b,Convert.ToBase64String(bytes),"schedulePreview",payload);
            if(j.GetProperty("status").GetString()!="SCHEDULE_PREVIEW")throw new ProbeFailure("SCHEDULE_PREVIEW_INVALID");
            return j;
        }
        finally{if(bytes is not null)CryptographicOperations.ZeroMemory(bytes);if(plain is not null)CryptographicOperations.ZeroMemory(plain);Gate.Release();}
    }
}
[Register("com/coolkama/inmyabsence/WorkspaceWorker")]
[Preserve(AllMembers=true)]
public sealed class WorkspaceWorker(Context context,WorkerParameters parameters):Worker(context,parameters)
{
    public override Result DoWork(){try{return WorkspaceSync.Flush(ApplicationContext).GetAwaiter().GetResult()?Result.InvokeSuccess():Result.InvokeRetry();}catch{return Result.InvokeFailure();}}
}

