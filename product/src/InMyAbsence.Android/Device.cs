using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Android.Content;
using Android.Runtime;
using Android.Security.Keystore;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
using Task=System.Threading.Tasks.Task;

namespace InMyAbsence.AndroidApp;
public static class KeyVault
{
    const string Alias="ima_ima_wrap_1";
    static ISharedPreferences Prefs(Context c)=>c.GetSharedPreferences("ima_key",FileCreationMode.Private)!;
    public static bool Exists(Context c)=>Prefs(c).Contains("wrapped");
    public static bool IsDeviceKey(Context c)=>Prefs(c).GetString("role","ENROLMENT")=="DEVICE";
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
            if(!edit.PutString("wrapped",Convert.ToBase64String([..iv,..encrypted]))!.PutString("role","ENROLMENT")!.Commit())throw new ProbeFailure("KEYSTORE_SAVE_FAILED");
            return secret;
        }catch{CryptographicOperations.ZeroMemory(secret);throw;}
    }
    public static void Remove(Context c)
    {
        using var store=Store();if(store.ContainsAlias(Alias))store.DeleteEntry(Alias);
        using var e=Prefs(c).Edit()!;
        if(!e.Clear()!.Commit())throw new ProbeFailure("KEY_RECORD_CLEAR_FAILED");
    }
    public static void Promote(Context c,byte[] deviceKey)
    {
        if(deviceKey.Length!=32)throw new ProbeFailure("DEVICE_KEY_INVALID");
        using var store=Store();
        using var wrappingKey=store.GetKey(Alias,null)!;
        using var cipher=Cipher.GetInstance("AES/GCM/NoPadding")!;
        cipher.Init(Javax.Crypto.CipherMode.EncryptMode,wrappingKey);
        byte[] iv=cipher.GetIV()!,encrypted=cipher.DoFinal(deviceKey)!;
        if(iv.Length!=12||encrypted.Length!=48)throw new ProbeFailure("KEYSTORE_WRAP_FAILED");
        using var e=Prefs(c).Edit()!;
        if(!e.PutString("wrapped",Convert.ToBase64String([..iv,..encrypted]))!.PutString("role","DEVICE")!.Commit())
            throw new ProbeFailure("DEVICE_KEY_SAVE_FAILED");
    }
}
public sealed class ConnectionResult
{
    public string Status {get;set;}="NOT_CONNECTED";
    public bool Connected {get;set;}
    public bool EnrolmentAcknowledged {get;set;}
    public bool RuntimeVerified {get;set;}
    public bool StorageVerified {get;set;}
    public bool PrivateAnonymousDenied {get;set;}
    public bool NegativeTests {get;set;}
    public bool MasterReplaced {get;set;}
    public int SuccessfulChecks {get;set;}
}
public static class Device
{
    static long Now=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    static ISharedPreferences Prefs(Context c)=>c.GetSharedPreferences("ima_connection",FileCreationMode.Private)!;
    public static ConnectionResult Read(Context c)=>JsonSerializer.Deserialize<ConnectionResult>(Prefs(c).GetString("result","{}")!)??throw new ProbeFailure("LOCAL_RESULT_INVALID");
    static void Save(Context c,ConnectionResult s)
    {
        using var edit=Prefs(c).Edit()!;
        if(!edit.PutString("result",JsonSerializer.Serialize(s))!.Commit())throw new ProbeFailure("LOCAL_SAVE_FAILED");
    }
    static string Str(JsonElement j,string p)=>j.GetProperty(p).GetString()??"";
    static string Nonce()=>Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
    static string Sign(string key,string text)=>Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(key),Encoding.UTF8.GetBytes(text)));
    static bool Unauthorized(JsonElement j)=>j.TryGetProperty("stage",out var s)&&s.GetString()=="IMA-1"&&
        j.TryGetProperty("success",out var b)&&b.ValueKind==JsonValueKind.False&&j.TryGetProperty("error",out var e)&&e.GetString()=="UNAUTHORIZED";
    internal sealed record SignedRequest(string operation,long timestamp,string nonce,string payload,string signature);
    internal static SignedRequest Request(string key,string op,string payload)
    {
        long ts=Now;string n=Nonce();return new(op,ts,n,payload,Sign(key,op+"\n"+ts+"\n"+n+"\n"+payload));
    }
    internal static JsonElement Verify(JsonElement envelope,string nonce,string key)
    {
        if(Unauthorized(envelope))throw new ProbeFailure("WAITING_FOR_OWNER_APPROVAL_OR_REFUSED");
        if(Str(envelope,"stage")!="IMA-1"||Str(envelope,"nonce")!=nonce)throw new ProbeFailure("ACK_NONCE_MISMATCH");
        string payload=Str(envelope,"payload"),sig=Str(envelope,"signature");
        if(!CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(sig),Convert.FromBase64String(Sign(key,"response\n"+nonce+"\n"+payload))))throw new ProbeFailure("ACK_SIGNATURE_INVALID");
        using var d=JsonDocument.Parse(payload);var j=d.RootElement;
        if(Str(j,"stage")!="IMA-1"||!j.GetProperty("success").GetBoolean()||j.GetProperty("realDeliveryEnabled").GetBoolean()||j.GetProperty("realMonitoringEnabled").GetBoolean())throw new ProbeFailure("BACKEND_REFUSED");
        return j.Clone();
    }
    // Request JSON is transmitted directly over HTTPS, not embedded in HTML.
    // Avoid escaping each base64 plus twice in the large encrypted payload.
    internal static readonly JsonSerializerOptions TransportJson=new(){Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    internal static async Task<JsonElement> Post(BackendState p,object request)=>await Transport.Web(p.PublicUrl,JsonSerializer.Serialize(request,TransportJson),
        request is SignedRequest q&&(q.operation is "workspacePut" or "deliveryStatus" or "deliveryTest"));
    public static void ClearConnection(Context c)
    {
        using var e=Prefs(c).Edit()!;
        if(!e.Clear()!.Commit())throw new ProbeFailure("CONNECTION_CLEAR_FAILED");
    }
    public static async Task CloseOperation(Context c,BackendState s,bool revoke)
    {
        if(!s.CloseRequested||s.CloseVersion<=0||!KeyVault.IsDeviceKey(c)||
            !Transport.IsEndpoint(s.PublicUrl,s.PublicId))throw new ProbeFailure("CLOSE_DEVICE_INVALID");
        byte[] bytes=KeyVault.ReadOrCreate(c,false);
        try
        {
            string key=Convert.ToBase64String(bytes);
            var q=Request(key,revoke?"revokeRuntime":"closeService","{}");
            var j=Verify(await Post(s,q),q.nonce,key);
            if(Str(j,"status")!=(revoke?"RUNTIME_REVOKED":"SERVICE_CLOSED")||
                !j.GetProperty("revoked").GetBoolean()||j.GetProperty("triggerCount").GetInt32()!=0||
                (!revoke&&Str(j,"marker")=="PENDING_SIMULATION"))throw new ProbeFailure("CLOSE_ACK_INVALID");
        }
        finally{CryptographicOperations.ZeroMemory(bytes);}
    }
    public static async Task<ConnectionResult> Complete(Context c,BackendState p)
    {
        var result=Read(c);
        result.Connected=false;
        byte[]? secretBytes=null,derivedBytes=null;
        try
        {
            if(!p.DeploymentsVerified||p.Pending.Length>0||!Transport.IsEndpoint(p.PublicUrl,p.PublicId)||!Transport.IsEndpoint(p.PrivateUrl,p.PrivateId))throw new ProbeFailure("BACKEND_UNVERIFIED");
            var health=await Transport.Web(p.PublicUrl);
            if(Str(health,"stage")!="IMA-1"||Str(health,"status")!="HEALTH"||health.GetProperty("realDeliveryEnabled").GetBoolean()||health.GetProperty("realMonitoringEnabled").GetBoolean())throw new ProbeFailure("PUBLIC_HEALTH_INVALID");
            secretBytes=KeyVault.ReadOrCreate(c,false);
            bool alreadyPromoted=KeyVault.IsDeviceKey(c);
            string key;
            if(alreadyPromoted)key=Convert.ToBase64String(secretBytes);
            else
            {
                string master=Convert.ToBase64String(secretBytes);
                if(Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(master)))!=p.EnrolCommitment)throw new ProbeFailure("LOCAL_COMMITMENT_MISMATCH");
                key=Sign(master,"IMA-1 device key v1");derivedBytes=Convert.FromBase64String(key);
                // First read-only status can recover a successful enrolment whose response was lost.
                var probe=Request(key,"status","{}");var prior=await Post(p,probe);
                if(Unauthorized(prior))
                {
                    if(Now>p.EnrolDeadline)throw new ProbeFailure("ENROLMENT_WINDOW_EXPIRED");
                    string n=Nonce();
                    var ack=Verify(await Post(p,new{operation="enrol",nonce=n,secret=master}),n,key);
                    if(Str(ack,"status") is not ("PAIRED" or "ALREADY_PAIRED"))throw new ProbeFailure("PAIRING_ACK_INVALID");
                }
                else Verify(prior,probe.nonce,key);
                result.EnrolmentAcknowledged=true;Save(c,result);
            }
            var q=Request(key,"status","{}");var raw=await Post(p,q);var status=Verify(raw,q.nonce,key);
            if(Str(status,"status")!="CONNECTED")throw new ProbeFailure("CONNECTION_NOT_CONFIRMED");
            result.StorageVerified=status.GetProperty("storageVerified").GetBoolean();
            result.RuntimeVerified=status.GetProperty("ownerMatches").GetBoolean()&&status.GetProperty("ownerIdentityAvailable").GetBoolean()&&
                status.GetProperty("approved").GetBoolean()&&status.GetProperty("paired").GetBoolean()&&
                status.GetProperty("mailQuotaAvailable").GetBoolean()&&status.GetProperty("triggerCount").GetInt32()==0;
            result.PrivateAnonymousDenied=await Transport.PrivateDenied(p.PrivateUrl);
            if(!result.StorageVerified||!result.RuntimeVerified||!result.PrivateAnonymousDenied)throw new ProbeFailure("RUNTIME_OR_PRIVACY_NOT_VERIFIED");
            if(!result.NegativeTests)
            {
                bool replay=Unauthorized(await Post(p,q));
                bool tamper=Unauthorized(await Post(p,Request(key,"status","{}") with {payload="{\"altered\":true}"}));
                bool wrongRole=Unauthorized(await Post(p,Request(key,"createStorage","{}")));
                bool unsigned=Unauthorized(await Post(p,new{}));
                string wrongSecret=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
                bool wrongEnrol=Unauthorized(await Post(p,new{operation="enrol",nonce=Nonce(),secret=wrongSecret}));
                result.NegativeTests=replay&&tamper&&wrongRole&&unsigned&&wrongEnrol;
                if(!result.NegativeTests)throw new ProbeFailure("NEGATIVE_TEST_FAILED");
            }
            if(!alreadyPromoted)KeyVault.Promote(c,derivedBytes!);
            result.MasterReplaced=KeyVault.IsDeviceKey(c);
            result.EnrolmentAcknowledged=true;result.Connected=true;result.Status="CONNECTED";result.SuccessfulChecks++;
        }
        catch(ProbeFailure e){result.Status=e.Message;}
        catch{result.Status="WAITING_FOR_GOOGLE_OR_CONNECTION";}
        finally
        {
            if(secretBytes is not null)CryptographicOperations.ZeroMemory(secretBytes);
            if(derivedBytes is not null)CryptographicOperations.ZeroMemory(derivedBytes);
            Save(c,result);
        }
        return result;
    }
}
