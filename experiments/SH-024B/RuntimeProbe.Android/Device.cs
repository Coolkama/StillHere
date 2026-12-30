using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Android.Content;
using Android.Runtime;
using Android.Security.Keystore;
using AndroidX.Work;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
using Task=System.Threading.Tasks.Task;

namespace PhoneProvisioning;
public static class KeyVault
{
    const string Alias="ima_sh024b_wrap_1";
    static ISharedPreferences Prefs(Context c)=>c.GetSharedPreferences("sh024b_key",FileCreationMode.Private)!;
    public static bool Exists(Context c)=>Prefs(c).Contains("wrapped");
    static KeyStore Store()
    {
        var k=KeyStore.GetInstance("AndroidKeyStore")!; k.Load(null);return k;
    }
    public static byte[] ReadOrCreate(Context c,bool create)
    {
        var p=Prefs(c);
        using var store=Store();
        string? wrapped=p.GetString("wrapped",null);
        if(wrapped is not null)
        {
            if(!store.ContainsAlias(Alias))throw new ProbeFailure("KEYSTORE_KEY_MISSING");
            byte[] packed=Convert.FromBase64String(wrapped);
            if(packed.Length!=60)throw new ProbeFailure("KEYSTORE_RECORD_INVALID");
            using var cipher=Cipher.GetInstance("AES/GCM/NoPadding")!;
            using var key=store.GetKey(Alias,null)!;
            using var spec=new GCMParameterSpec(128,packed[..12]);
            cipher.Init(Javax.Crypto.CipherMode.DecryptMode,key,spec);
            var plain=cipher.DoFinal(packed[12..])!;
            if(plain.Length!=32){CryptographicOperations.ZeroMemory(plain);throw new ProbeFailure("KEYSTORE_RECORD_INVALID");}
            return plain;
        }
        if(!create)throw new ProbeFailure("PAIR_KEY_NOT_CREATED");
        if(store.ContainsAlias(Alias))throw new ProbeFailure("KEYSTORE_UNRESOLVED_RECORD");
        using var gen=KeyGenerator.GetInstance("AES","AndroidKeyStore")!;
        using var builder=new KeyGenParameterSpec.Builder(Alias,KeyStorePurpose.Encrypt|KeyStorePurpose.Decrypt);
        builder.SetKeySize(256);builder.SetBlockModes("GCM");builder.SetEncryptionPaddings("NoPadding");
        using var parameters=builder.Build();gen.Init(parameters);
        using var wrappingKey=gen.GenerateKey()!;
        byte[] secret=RandomNumberGenerator.GetBytes(32);
        try
        {
            using var cipher=Cipher.GetInstance("AES/GCM/NoPadding")!;
            cipher.Init(Javax.Crypto.CipherMode.EncryptMode,wrappingKey);
            byte[] iv=cipher.GetIV()!,encrypted=cipher.DoFinal(secret)!;
            if(iv.Length!=12||encrypted.Length!=48)throw new ProbeFailure("KEYSTORE_WRAP_FAILED");
            using var edit=p.Edit()!;
            if(!edit.PutString("wrapped",Convert.ToBase64String([..iv,..encrypted]))!.Commit())throw new ProbeFailure("KEYSTORE_SAVE_FAILED");
            return secret;
        }catch{CryptographicOperations.ZeroMemory(secret);throw;}
    }
}
public sealed class DeviceState
{
    public string Status {get;set;}="NOT_PAIRED";
    public bool Connected {get;set;}
    public bool StorageVerified {get;set;}
    public bool RuntimeVerified {get;set;}
    public bool PrivateAnonymousDenied {get;set;}
    public bool NegativeTests {get;set;}
    public int Accepted {get;set;}
    public int Cancellations {get;set;}
    public string Marker {get;set;}="UNKNOWN";
    public long LastObserved {get;set;}
    public long LastReceipt {get;set;}
    public string LastEventId {get;set;}="";
    public bool DuplicateVerified {get;set;}
    public string PendingId {get;set;}="";
    public long PendingObserved {get;set;}
    public int Attempts {get;set;}
    public int BackgroundRuns {get;set;}
    public bool RevocationVerified {get;set;}
}
public static class Device
{
    static readonly SemaphoreSlim Gate=new(1,1);
    static long Now=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    static ISharedPreferences Prefs(Context c)=>c.GetSharedPreferences("sh024b_device",FileCreationMode.Private)!;
    public static DeviceState Read(Context c)=>JsonSerializer.Deserialize<DeviceState>(Prefs(c).GetString("state","{}")!)??throw new ProbeFailure("LOCAL_STATE_INVALID");
    static void Save(Context c,DeviceState s)
    {
        using var edit=Prefs(c).Edit()!;if(!edit.PutString("state",JsonSerializer.Serialize(s))!.Commit())throw new ProbeFailure("LOCAL_OUTBOX_WRITE_FAILED");
    }
    public static ProbeState Backend(Context c)=>JsonSerializer.Deserialize<ProbeState>(c.GetSharedPreferences("sh024b_backend",FileCreationMode.Private)!.GetString("state","{}")!)??throw new ProbeFailure("LOCAL_BACKEND_INVALID");
    static ProbeState ValidBackend(Context c)
    {
        var b=Backend(c);
        if(!b.DeploymentsVerified||b.Pending.Length>0||!Transport.IsEndpoint(b.PublicUrl,b.PublicId)||!Transport.IsEndpoint(b.PrivateUrl,b.PrivateId))throw new ProbeFailure("BACKEND_UNVERIFIED");
        return b;
    }
    static string Sign(string key,string text)=>Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(key),Encoding.UTF8.GetBytes(text)));
    sealed record SignedRequest(string operation,long timestamp,string nonce,string payload,string signature);
    static SignedRequest Request(string key,string op,string payload,long? time=null)
    {
        long ts=time??Now;string nonce=Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        return new(op,ts,nonce,payload,Sign(key,op+"\n"+ts+"\n"+nonce+"\n"+payload));
    }
    static string Str(JsonElement j,string p)=>j.GetProperty(p).GetString()??"";
    static bool Unauthorized(JsonElement j)=>j.TryGetProperty("success",out var b)&&b.ValueKind==JsonValueKind.False&&
        j.TryGetProperty("error",out var e)&&e.GetString()=="UNAUTHORIZED"&&Str(j,"stage")=="SH-024B";
    static async Task<JsonElement> Send(ProbeState b,SignedRequest req)=>await Transport.Web(b.PublicUrl,JsonSerializer.Serialize(req));
    static JsonElement Verify(JsonElement envelope,SignedRequest req,string key)
    {
        if(Unauthorized(envelope))throw new ProbeFailure("DEVICE_AUTH_REFUSED");
        if(Str(envelope,"stage")!="SH-024B"||Str(envelope,"nonce")!=req.nonce)throw new ProbeFailure("ACK_NONCE_MISMATCH");
        string payload=Str(envelope,"payload"),sig=Str(envelope,"signature");
        if(!CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(sig),Convert.FromBase64String(Sign(key,"response\n"+req.nonce+"\n"+payload))))throw new ProbeFailure("ACK_SIGNATURE_INVALID");
        using var d=JsonDocument.Parse(payload);var j=d.RootElement;
        if(Str(j,"stage")!="SH-024B"||!j.GetProperty("success").GetBoolean()||j.GetProperty("realDeliveryEnabled").GetBoolean()||j.GetProperty("realMonitoringEnabled").GetBoolean())throw new ProbeFailure("BACKEND_REFUSED");
        return j.Clone();
    }
    static string GetSecret(Context c)
    {
        byte[] bytes=KeyVault.ReadOrCreate(c,false);
        try{return Convert.ToBase64String(bytes);}finally{CryptographicOperations.ZeroMemory(bytes);}
    }
    public static async Task Check(Context c,bool testNegative)
    {
        await Gate.WaitAsync();
        try
        {
            var s=Read(c);var b=ValidBackend(c);string key=GetSecret(c);
            var get=await Transport.Web(b.PublicUrl);
            if(Str(get,"stage")!="SH-024B"||Str(get,"status")!="HEALTH"||get.GetProperty("realDeliveryEnabled").GetBoolean()||get.GetProperty("realMonitoringEnabled").GetBoolean())throw new ProbeFailure("PUBLIC_HEALTH_INVALID");
            var req=Request(key,"status","{}");
            var raw=await Send(b,req);
            if(Unauthorized(raw))
            {
                // Refusal after previously successful pairing is not by itself proof that owner revoked the key.
                s.Connected=false;s.Status="DEVICE_AUTH_REFUSED";Save(c,s);return;
            }
            var j=Verify(raw,req,key);
            s.StorageVerified=j.GetProperty("storageVerified").GetBoolean();
            s.RuntimeVerified=j.GetProperty("ownerMatches").GetBoolean()&&j.GetProperty("ownerIdentityAvailable").GetBoolean()&&j.GetProperty("mailQuotaAvailable").GetBoolean()&&j.GetProperty("triggerCount").GetInt32()==0;
            s.PrivateAnonymousDenied=await Transport.PrivateDenied(b.PrivateUrl);
            s.Connected=s.StorageVerified&&s.RuntimeVerified&&s.PrivateAnonymousDenied;
            if(!s.Connected)throw new ProbeFailure("RUNTIME_OR_PRIVACY_NOT_VERIFIED");
            s.Accepted=j.GetProperty("accepted").GetInt32();s.LastObserved=j.GetProperty("lastObserved").GetInt64();s.Cancellations=j.GetProperty("cancellations").GetInt32();s.Marker=Str(j,"marker");
            if(testNegative)
            {
                bool replay=Unauthorized(await Send(b,req));
                var tamper=Request(key,"status","{}") with {payload="{\"altered\":true}"};
                bool changed=Unauthorized(await Send(b,tamper));
                bool stale=Unauthorized(await Send(b,Request(key,"status","{}",Now-600001)));
                bool role=Unauthorized(await Send(b,Request(key,"arm","{}")));
                bool missing=Unauthorized(await Transport.Web(b.PublicUrl,"{}"));
                s.NegativeTests=replay&&changed&&stale&&role&&missing;
                if(!s.NegativeTests)throw new ProbeFailure("NEGATIVE_TEST_FAILED");
            }
            s.Status="CONNECTED";Save(c,s);
        }
        catch(ProbeFailure e){var s=Read(c);s.Status=e.Message;s.Connected=false;Save(c,s);}
        catch{var s=Read(c);s.Status="CONNECTION_OR_RUNTIME_ERROR";s.Connected=false;Save(c,s);}
        finally{Gate.Release();}
    }
    public static async Task Queue(Context c)
    {
        await Gate.WaitAsync();
        try
        {
            var s=Read(c);if(!s.Connected||!s.NegativeTests)throw new ProbeFailure("CHECK_CONNECTION_FIRST");
            if(s.PendingId.Length>0)throw new ProbeFailure("ACTIVITY_ALREADY_PENDING");
            long when=Now;if(when<=s.LastObserved)throw new ProbeFailure("LOCAL_CLOCK_INVALID");
            s.PendingId=Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();s.PendingObserved=when;
            s.Attempts=0;s.Status="ACTIVITY_PENDING";Save(c,s);
        }finally{Gate.Release();}
        Schedule(c);
    }
    public static async Task<bool> Flush(Context c,bool background)
    {
        await Gate.WaitAsync();
        try
        {
            var s=Read(c);
            if(s.PendingId.Length==0)return true;
            if(background)s.BackgroundRuns++;
            if(Now<s.PendingObserved||Now-s.PendingObserved>86400000){s.Status="PENDING_EXPIRED_OR_CLOCK_INVALID";Save(c,s);return true;}
            if(background&&s.Attempts>=4){s.Status="PENDING_RETRY_LIMIT";Save(c,s);return true;}
            s.Attempts++;Save(c,s);
            try
            {
                var b=ValidBackend(c);string key=GetSecret(c);
                var payload=JsonSerializer.Serialize(new {eventId=s.PendingId,observedAt=s.PendingObserved,source="SYNTHETIC_MANUAL"});
                var req=Request(key,"activity",payload);
                var j=Verify(await Send(b,req),req,key);
                if(Str(j,"eventId")!=s.PendingId||j.GetProperty("observedAt").GetInt64()!=s.PendingObserved||
                    Str(j,"status") is not ("ACCEPTED" or "ALREADY_ACCEPTED"))throw new ProbeFailure("ACK_EVENT_MISMATCH");
                s.Accepted=j.GetProperty("accepted").GetInt32();s.Cancellations=j.GetProperty("cancellations").GetInt32();s.Marker=Str(j,"marker");
                s.LastObserved=s.PendingObserved;s.LastEventId=s.PendingId;s.LastReceipt=Now;s.PendingId="";s.PendingObserved=0;s.Status="ACKNOWLEDGED";Save(c,s);return true;
            }
            catch(ProbeFailure e){s.Status=e.Message;Save(c,s);return true;} // refusal: no automatic retries
            catch{s.Status="PENDING_NETWORK_OR_UNKNOWN";Save(c,s);return false;} // retry with same event identity
        }finally{Gate.Release();}
    }
    public static async Task VerifyDuplicate(Context c)
    {
        await Gate.WaitAsync();
        try
        {
            var s=Read(c);
            if(!s.Connected||s.LastEventId.Length==0||s.PendingId.Length>0)throw new ProbeFailure("ACKNOWLEDGED_EVENT_REQUIRED");
            var b=ValidBackend(c);string key=GetSecret(c);
            var payload=JsonSerializer.Serialize(new {eventId=s.LastEventId,observedAt=s.LastObserved,source="SYNTHETIC_MANUAL"});
            var req=Request(key,"activity",payload);
            var j=Verify(await Send(b,req),req,key);
            s.DuplicateVerified=Str(j,"status")=="ALREADY_ACCEPTED"&&Str(j,"eventId")==s.LastEventId&&
                j.GetProperty("observedAt").GetInt64()==s.LastObserved&&j.GetProperty("accepted").GetInt32()==s.Accepted&&j.GetProperty("cancellations").GetInt32()==s.Cancellations;
            s.Status=s.DuplicateVerified?"DUPLICATE_REFUSED_WITH_ACK":"DUPLICATE_TEST_FAILED";Save(c,s);
        }finally{Gate.Release();}
    }
    public static async Task ConfirmRevoked(Context c)
    {
        await Gate.WaitAsync();
        try
        {
            var s=Read(c);var b=ValidBackend(c);var q=Request(GetSecret(c),"status","{}");
            if(!s.Connected&&s.Accepted==0)throw new ProbeFailure("PREVIOUS_CONNECTION_REQUIRED");
            s.RevocationVerified=Unauthorized(await Send(b,q));s.Connected=false;
            s.Status=s.RevocationVerified?"SIGNED_ACCESS_REFUSED":"REVOCATION_NOT_VERIFIED";Save(c,s);
        }finally{Gate.Release();}
    }
    public static void Schedule(Context c)
    {
        var builder=new OneTimeWorkRequest.Builder(Java.Lang.Class.FromType(typeof(FlushWorker)));
        builder.SetConstraints(new Constraints.Builder().SetRequiredNetworkType(NetworkType.Connected).Build());
        WorkManager.GetInstance(c).EnqueueUniqueWork("sh024b-flush",ExistingWorkPolicy.Keep,(OneTimeWorkRequest)builder.Build());
    }
}
[Register("com/coolkama/inmyabsence/runtimeprobe/FlushWorker")]
[Preserve(AllMembers=true)]
public sealed class FlushWorker(Context context,WorkerParameters parameters):Worker(context,parameters)
{
    public override Result DoWork()
    {
        try{return Device.Flush(ApplicationContext,true).GetAwaiter().GetResult()?Result.InvokeSuccess():Result.InvokeRetry();}
        catch{return Result.InvokeFailure();}
    }
}
