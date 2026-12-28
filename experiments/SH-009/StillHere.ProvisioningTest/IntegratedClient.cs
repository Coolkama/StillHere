using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal static class IntegratedClient
{
    private const string Aad = "StillHere|SH018|fixture|revision1";
    private static readonly byte[] Plain = Enumerable.Range(0,256).Select(i=>(byte)i).ToArray();
    private record Envelope(string aad,string ciphertext,string nonce,string tag);
    private record Request(string operation,long timestamp,string nonce,string payload,string signature);
    private static Envelope Encrypt(byte[] key)
    {
        var nonce=RandomNumberGenerator.GetBytes(12);var cipher=new byte[Plain.Length];var tag=new byte[16];
        using var aes=new AesGcm(key,16);aes.Encrypt(nonce,Plain,cipher,tag,Encoding.UTF8.GetBytes(Aad));
        return new(Aad,Convert.ToBase64String(cipher),Convert.ToBase64String(nonce),Convert.ToBase64String(tag));
    }
    private static void VerifyCrypto(byte[] key,Envelope env)
    {
        if(env.aad!=Aad)throw new TestFailure("Unexpected encryption associated data.");
        var nonce=Convert.FromBase64String(env.nonce);var ciphertext=Convert.FromBase64String(env.ciphertext);var tag=Convert.FromBase64String(env.tag);var aad=Encoding.UTF8.GetBytes(Aad);
        byte[] output=new byte[Plain.Length];
        using var aes=new AesGcm(key,16);
        try
        {
            aes.Decrypt(nonce,ciphertext,tag,output,aad);if(!output.AsSpan().SequenceEqual(Plain))throw new TestFailure("Decrypted test bytes differ.");
            void MustReject(byte[] n,byte[] c,byte[] t,byte[] a){try{aes.Decrypt(n,c,t,output,a);throw new TestFailure("AES-GCM accepted tampering.");}catch(CryptographicException){}}
            var bad=ciphertext.ToArray();bad[0]^=1;MustReject(nonce,bad,tag,aad);bad=tag.ToArray();bad[0]^=1;MustReject(nonce,ciphertext,bad,aad);bad=aad.ToArray();bad[0]^=1;MustReject(nonce,ciphertext,tag,bad);bad=nonce.ToArray();bad[0]^=1;MustReject(bad,ciphertext,tag,aad);
        }finally{CryptographicOperations.ZeroMemory(output);}
    }
    public static void LocalCryptoTest(){var key=RandomNumberGenerator.GetBytes(32);try{VerifyCrypto(key,Encrypt(key));Console.WriteLine("PASS: native AES-256-GCM round trip and ciphertext, tag, nonce, AAD tampering rejected.");}finally{CryptographicOperations.ZeroMemory(key);}}
    public static async Task<int> Run(string stateDirectory,string mode)
    {
        Console.WriteLine("StillHere - integrated signed test (no Google OAuth)");
        var recordPath=Path.Combine(stateDirectory,"sh018-integrated.json");var keyPath=Path.Combine(stateDirectory,"sh009-pair-key.dpapi");
        if(!File.Exists(recordPath)||!File.Exists(keyPath))throw new TestFailure("No integrated deployment or paired key recorded.");
        using var record=JsonDocument.Parse(await File.ReadAllTextAsync(recordPath));
        if(!Uri.TryCreate(record.RootElement.GetProperty("publicUrl").GetString(),UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.Host!="script.google.com"||!uri.AbsolutePath.EndsWith("/exec",StringComparison.Ordinal))throw new TestFailure("Invalid recorded public endpoint.");
        var admin=WindowsDpapi.Unprotect(await File.ReadAllBytesAsync(keyPath));
        using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=true,UseCookies=false}){Timeout=TimeSpan.FromSeconds(60)};
        try
        {
            Request Sign(string op,object? payload=null,byte[]? key=null,long? at=null)
            {
                var body=JsonSerializer.Serialize(payload??new{});var timestamp=at??DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();var nonce=Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();var canonical=op+"\n"+timestamp.ToString(CultureInfo.InvariantCulture)+"\n"+nonce+"\n"+body;
                return new(op,timestamp,nonce,body,Convert.ToBase64String(HMACSHA256.HashData(key??admin,Encoding.UTF8.GetBytes(canonical))));
            }
            async Task<JsonElement> Send(object q){using var res=await client.PostAsJsonAsync(uri,q);if(!res.IsSuccessStatusCode||res.Content.Headers.ContentType?.MediaType!="application/json")throw new TestFailure($"Unexpected endpoint HTTP {(int)res.StatusCode}; stop before retrying.");using var doc=JsonDocument.Parse(await res.Content.ReadAsStringAsync());return doc.RootElement.Clone();}
            async Task<JsonElement> Call(string op,object? q=null,byte[]? key=null)=>await Send(Sign(op,q,key));
            static bool Flag(JsonElement r,string name)=>r.TryGetProperty(name,out var v)&&v.ValueKind==JsonValueKind.True;
            static string State(JsonElement r)=>r.TryGetProperty("status",out var v)&&v.ValueKind==JsonValueKind.String&&System.Text.RegularExpressions.Regex.IsMatch(v.GetString()!,"^[A-Z_]{1,64}$")?v.GetString()!:"NO_STATUS";
            static void Require(JsonElement r,string expected){if(!Flag(r,"success")||!Flag(r,"authenticated")||State(r)!=expected)throw new TestFailure($"Expected {expected}; received {State(r)}. Do not retry writes blindly.");}
            static bool Rejected(JsonElement r)=>r.TryGetProperty("success",out var v)&&v.ValueKind==JsonValueKind.False&&r.TryGetProperty("error",out var e)&&e.GetString()=="unauthorized";
            static void Reject(JsonElement r){if(!Rejected(r))throw new TestFailure("Invalid or unauthorised suite request accepted.");}
            static Envelope ReadEnvelope(JsonElement r){Require(r,"CIPHERTEXT");if(r.TryGetProperty("dataKey",out _))throw new TestFailure("Unexpected key disclosure.");return r.GetProperty("envelope").Deserialize<Envelope>()??throw new TestFailure("Missing ciphertext envelope.");}
            var status=await Call("suite.status");if(!Flag(status,"authenticated"))throw new TestFailure("Status authentication failed.");
            if(mode=="integrated-status"){Console.WriteLine(JsonSerializer.Serialize(status,new JsonSerializerOptions{WriteIndented=true}));return 0;}
            if(mode=="integrated-finish")
            {
                Require(status,"ELIGIBLE");if(!Flag(status,"keyReleaseEligible")||!Flag(status,"cleanupVerified")||status.GetProperty("syntheticWarningCount").GetInt32()!=1||status.GetProperty("syntheticReleaseCount").GetInt32()!=1||!Flag(status,"graceBlocked"))throw new TestFailure("Synthetic lifecycle not verified.");
                var env=ReadEnvelope(await Call("suite.cipher"));var release=await Call("suite.key");Require(release,"KEY_AVAILABLE");var key=Convert.FromBase64String(release.GetProperty("dataKey").GetString()!);
                try{if(key.Length!=32)throw new TestFailure("Invalid returned test key length.");VerifyCrypto(key,env);}finally{CryptographicOperations.ZeroMemory(key);}
                Console.WriteLine("PASS: gated test key retrieved in a fresh process; exact 256-byte decrypt and four tamper checks passed.");
                var done=await Call("suite.complete");Require(done,"PASS");if(!Flag(done,"fixtureRemoved")||Flag(done,"ciphertextStored")||Flag(done,"dataKeyStored")||Flag(done,"heartbeatKeyStored"))throw new TestFailure("Fixture cleanup not verified.");
                Require(await Call("suite.key"),"BLOCKED_GATE");Require(await Call("suite.cipher"),"UNAVAILABLE");Console.WriteLine("PASS: encrypted fixture and both disposable keys removed; post-cleanup access blocked.");Console.WriteLine(JsonSerializer.Serialize(done,new JsonSerializerOptions{WriteIndented=true}));return 0;
            }
            Require(status,"READY");var attempt=Path.Combine(stateDirectory,"sh018-integrated-test-attempt.json");if(File.Exists(attempt))throw new TestFailure("An integrated test attempt exists; inspect status rather than retrying.");
            var original=Sign("suite.status");Require(await Send(original),"READY");Reject(await Send(original));Reject(await Send(Sign("suite.status") with {payload="{\"tampered\":true}"}));Reject(await Send(Sign("suite.status",at:DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeMilliseconds())));Reject(await Send(Sign("suite.status",at:DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeMilliseconds())));Reject(await Send(new{operation="suite.status",payload="{}"}));Reject(await Send(new{operation="suite.status",payload=new string('x',5000)}));Reject(await Send(Sign("suite.checkin")));
            Console.WriteLine("PASS: missing, replayed, stale/future, modified, oversized and wrong-role requests refused.");
            Console.Write("Type INTEGRATIONTEST to stage only one encrypted 256-byte synthetic fixture and disposable heartbeat credential: ");if(Console.ReadLine()?.Trim()!="INTEGRATIONTEST"){Console.WriteLine("Cancelled before staging.");return 0;}
            await using(var f=new FileStream(attempt,FileMode.CreateNew,FileAccess.Write,FileShare.None))await JsonSerializer.SerializeAsync(f,new{startedUtc=DateTimeOffset.UtcNow});
            var dataKey=RandomNumberGenerator.GetBytes(32);var heartbeat=Encoding.UTF8.GetBytes(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));var rotated=Encoding.UTF8.GetBytes(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
            try
            {
                var env=Encrypt(dataKey);VerifyCrypto(dataKey,env);Require(await Call("suite.setup",new{dataKey=Convert.ToBase64String(dataKey),heartbeatKey=Encoding.UTF8.GetString(heartbeat),envelope=env}),"PENDING_CANCEL");
                var read=ReadEnvelope(await Call("suite.cipher"));if(read!=env)throw new TestFailure("Stored encrypted bytes differ.");VerifyCrypto(dataKey,read);Require(await Call("suite.key"),"BLOCKED_GATE");Reject(await Send(Sign("suite.checkin")));Reject(await Send(Sign("suite.status",key:heartbeat)));Reject(await Send(Sign("suite.key",key:heartbeat)));Reject(await Send(Sign("suite.rotate",new{heartbeatKey=Encoding.UTF8.GetString(rotated)},heartbeat)));Reject(await Send(Sign("suite.confirm",key:heartbeat)));
                Console.WriteLine("PASS: AES-GCM ciphertext round trip, altered ciphertext/tag/AAD/nonce refused, early and wrong-role key access blocked.");
                var checkin=Sign("suite.checkin",key:heartbeat);var parallel=await Task.WhenAll(Send(checkin),Send(checkin));if(parallel.Count(Rejected)!=1||parallel.Count(r=>Flag(r,"authenticated")&&State(r)=="CANCELLED"&&Flag(r,"firstCancellationVerified"))!=1)throw new TestFailure("Concurrent identical check-in not fenced.");
                Console.WriteLine("PASS: signed check-in cancelled pending synthetic release; concurrent identical replay rejected.");
                Require(await Call("suite.rotate",new{heartbeatKey=Encoding.UTF8.GetString(rotated)}),"CANCELLED");Reject(await Send(Sign("suite.checkin",key:heartbeat)));var accepted=await Call("suite.checkin",key:rotated);Require(accepted,"CANCELLED");if(accepted.GetProperty("heartbeatCount").GetInt32()!=2||accepted.GetProperty("rotationCount").GetInt32()!=1)throw new TestFailure("Heartbeat rotation/count mismatch.");Reject(await Send(Sign("suite.cipher",key:rotated)));Require(await Call("suite.key"),"BLOCKED_GATE");
                var ready=await Call("suite.confirm");Require(ready,"DEVICE_VERIFIED");Console.WriteLine("PASS: rotated credential accepted, old credential revoked, heartbeat cannot manage content or keys.");Console.WriteLine("In owner setup page, check status and explicitly Start unattended simulation. Wait until ELIGIBLE with zero triggers, then run integrated-finish.");
            }finally{CryptographicOperations.ZeroMemory(dataKey);CryptographicOperations.ZeroMemory(heartbeat);CryptographicOperations.ZeroMemory(rotated);}
            return 0;
        }finally{CryptographicOperations.ZeroMemory(admin);}
    }
}

