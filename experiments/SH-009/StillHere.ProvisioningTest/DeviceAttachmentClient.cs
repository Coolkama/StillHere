using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Globalization;

internal static class DeviceAttachmentClient
{
    private record Request(string operation, long timestamp, string nonce, string payload, string signature);
    public static async Task<int> Run(string stateDirectory, bool statusOnly, string? requiredStatus = null, bool drafts = false, bool recipients = false)
    {
        Console.WriteLine(recipients ? "StillHere - SH-014A: signed synthetic recipient and policy test (no Google OAuth)" : drafts ? "StillHere - SH-013: signed synthetic draft CRUD (no Google OAuth)" : "StillHere - SH-011B: signed device attachment test (no Google OAuth)");
        var recordPath = Path.Combine(stateDirectory, recipients ? "sh014a-recipients.json" : drafts ? "sh013-drafts.json" : "sh011b-device.json");
        var keyPath = Path.Combine(stateDirectory, "sh009-pair-key.dpapi");
        var attemptPath = Path.Combine(stateDirectory, recipients ? "sh014a-recipients-test-attempt.json" : drafts ? "sh013-drafts-test-attempt.json" : "sh011b-device-test-attempt.json");
        if (!File.Exists(recordPath) || !File.Exists(keyPath)) throw new TestFailure("No recorded device deployment and paired key. Deploy SH-011B first.");
        using var record = JsonDocument.Parse(await File.ReadAllTextAsync(recordPath));
        if (!Uri.TryCreate(record.RootElement.GetProperty("publicUrl").GetString(), UriKind.Absolute, out var url) ||
            url.Scheme != "https" || url.Host != "script.google.com" || !url.AbsolutePath.EndsWith("/exec", StringComparison.Ordinal))
            throw new TestFailure("Invalid recorded endpoint.");
        var secret = WindowsDpapi.Unprotect(await File.ReadAllBytesAsync(keyPath));
        try
        {
            var raw = Convert.FromBase64String(Encoding.UTF8.GetString(secret));
            try { if (raw.Length != 32 || !Encoding.UTF8.GetBytes(Convert.ToBase64String(raw)).AsSpan().SequenceEqual(secret)) throw new TestFailure("Invalid saved test pairing key."); }
            finally { CryptographicOperations.ZeroMemory(raw); }
            using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(60) };
            Request Sign(string op, string payload = "{}", long? time = null)
            {
                var timestamp = time ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
                var canonical = op + "\n" + timestamp.ToString(CultureInfo.InvariantCulture) + "\n" + nonce + "\n" + payload;
                return new Request(op, timestamp, nonce, payload, Convert.ToBase64String(HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(canonical))));
            }
            async Task<JsonElement> Send(object request)
            {
                using var res = await client.PostAsJsonAsync(url, request);
                if (!res.IsSuccessStatusCode || res.Content.Headers.ContentType?.MediaType != "application/json")
                    throw new TestFailure($"Endpoint did not return expected JSON (HTTP {(int)res.StatusCode}). No automatic retry.");
                using var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
                return json.RootElement.Clone();
            }
            static bool Flag(JsonElement x, string name) => x.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.True;
            static string State(JsonElement x) => x.TryGetProperty("status", out var p) && p.ValueKind == JsonValueKind.String && System.Text.RegularExpressions.Regex.IsMatch(p.GetString()!, "^[A-Z_]{1,64}$") ? p.GetString()! : "NO_STATUS";
            static void Require(JsonElement x, string status)
            {
                if (!Flag(x,"success") || !Flag(x,"authenticated") || State(x)!=status)
                    throw new TestFailure($"Expected {status}; received {State(x)}. Stop and inspect before retrying.");
            }
            static void Reject(JsonElement x)
            {
                if (!x.TryGetProperty("success",out var s) || s.ValueKind!=JsonValueKind.False || !x.TryGetProperty("error",out var e) || e.GetString()!="unauthorized")
                    throw new TestFailure("Invalid or replayed request was not rejected.");
            }
            if (recipients)
            {
                const string alice="alice@example.invalid", bob="bob@example.invalid", charlie="charlie@example.invalid";
                async Task<JsonElement> Call(string operation, object? payload=null)=>await Send(Sign(operation,JsonSerializer.Serialize(payload??new {})));
                object Change(string id,int expectedRevision,string[] addresses,int warningDays,int graceDays)=>new {id,expectedRevision,addresses,warningDays,graceDays};
                void CheckMessage(JsonElement r,string state,string id,int rev,string[] addresses,int warning,int grace,bool confirmed)
                {
                    Require(r,state);var m=r.GetProperty("message");
                    if(m.GetProperty("id").GetString()!=id||m.GetProperty("revision").GetInt32()!=rev||m.GetProperty("kind").GetString()!=(id=="I"?"individual":"group")||m.GetProperty("status").GetString()!="DRAFT"||m.GetProperty("deliveryEnabled").ValueKind!=JsonValueKind.False||m.GetProperty("groupVisibilityConfirmed").GetBoolean()!=confirmed||m.GetProperty("policy").GetProperty("warningDays").GetInt32()!=warning||m.GetProperty("policy").GetProperty("graceDays").GetInt32()!=grace||!m.GetProperty("recipients").EnumerateArray().Select(x=>x.GetProperty("email").GetString()).SequenceEqual(addresses))throw new TestFailure("Saved message metadata not as expected.");
                }
                void Preview(JsonElement r,string[] addresses,bool group,int warning,int grace)
                {
                    Require(r,"PREVIEW");if(r.GetProperty("deliveryEnabled").ValueKind!=JsonValueKind.False||r.GetProperty("oneSharedEmail").GetBoolean()!=group||!r.GetProperty("to").EnumerateArray().Select(x=>x.GetString()).SequenceEqual(addresses)||r.GetProperty("policy").GetProperty("warningDays").GetInt32()!=warning||r.GetProperty("policy").GetProperty("graceDays").GetInt32()!=grace)throw new TestFailure("Preview was not as expected.");
                }
                var signedStatus=Sign("recipient.status");var recipientInitial=await Send(signedStatus);
                if(statusOnly){if(!Flag(recipientInitial,"success")||!Flag(recipientInitial,"authenticated"))throw new TestFailure("Recipient status not authenticated.");if(requiredStatus is not null)Require(recipientInitial,requiredStatus);Console.WriteLine("Authenticated recipient status: "+State(recipientInitial));return 0;}
                if(File.Exists(attemptPath))throw new TestFailure("Recipient test attempt recorded. Use recipients-status; do not retry writes blindly.");
                Require(recipientInitial,"READY");if(!Flag(recipientInitial,"originalStorageVerified"))throw new TestFailure("Original storage not verified.");
                Reject(await Send(signedStatus));Reject(await Send(Sign("recipient.status") with {operation="recipient.create"}));foreach(var op in new[]{"recipient.status","recipient.create","recipient.read","recipient.update","recipient.confirm","recipient.preview","recipient.delete"})Reject(await Send(new {operation=op,payload="{}"}));
                Require(await Call("recipient.create",Change("G",0,[alice,alice.ToUpperInvariant()],7,3)),"INVALID_RECIPIENTS");
                Require(await Call("recipient.create",Change("I",0,["nobody@example.com"],3,2)),"INVALID_RECIPIENTS");
                Require(await Call("recipient.create",Change("I",0,[alice],-1,2)),"INVALID_FIXTURE");
                Require(await Call("recipient.status"),"READY");
                Console.WriteLine("PASS: unsigned/replayed/tampered requests, case-insensitive duplicate recipient, non-fictional address and invalid policy refused.");
                Console.Write("Type RECIPIENTROUNDTRIP to create and test only two fictional recipient drafts, then move them to the bin: ");
                if(!string.Equals(Console.ReadLine()?.Trim(),"RECIPIENTROUNDTRIP",StringComparison.Ordinal)){Console.WriteLine("Cancelled. No data created.");return 0;}
                await using(var f=new FileStream(attemptPath,FileMode.CreateNew,FileAccess.Write,FileShare.None))await JsonSerializer.SerializeAsync(f,new {startedUtc=DateTimeOffset.UtcNow});
                CheckMessage(await Call("recipient.create",Change("I",0,[alice.ToUpperInvariant()],3,2)),"CREATED","I",1,[alice],3,2,false);
                CheckMessage(await Call("recipient.create",Change("G",0,[alice,bob],7,3)),"CREATED","G",1,[alice,bob],7,3,false);
                Preview(await Call("recipient.preview",new {id="I"}),[alice],false,3,2);
                Require(await Call("recipient.preview",new {id="G"}),"CONFIRM_VISIBILITY_REQUIRED");
                Require(await Call("recipient.confirm",new {id="G",expectedRevision=1,confirmed=false}),"INVALID_PAYLOAD");
                CheckMessage(await Call("recipient.confirm",new {id="G",expectedRevision=1,confirmed=true}),"CONFIRMED","G",2,[alice,bob],7,3,true);
                Preview(await Call("recipient.preview",new {id="G"}),[alice,bob],true,7,3);
                Console.WriteLine("PASS: same fictional recipient can belong to two independent drafts; group preview requires explicit To-address visibility confirmation.");
                CheckMessage(await Call("recipient.update",Change("G",2,[alice,charlie],7,3)),"UPDATED","G",3,[alice,charlie],7,3,false);
                Require(await Call("recipient.preview",new {id="G"}),"CONFIRM_VISIBILITY_REQUIRED");
                Require(await Call("recipient.confirm",new {id="G",expectedRevision=2,confirmed=true}),"CONFLICT");
                CheckMessage(await Call("recipient.confirm",new {id="G",expectedRevision=3,confirmed=true}),"CONFIRMED","G",4,[alice,charlie],7,3,true);
                CheckMessage(await Call("recipient.update",Change("G",4,[alice,charlie],10,4)),"UPDATED","G",5,[alice,charlie],10,4,true);
                Preview(await Call("recipient.preview",new {id="G"}),[alice,charlie],true,10,4);
                CheckMessage(await Call("recipient.read",new {id="I"}),"READ","I",1,[alice],3,2,false);
                Console.WriteLine("PASS: group recipient change resets confirmation; stale confirmation rejected; revising group policy leaves individual recipient and policy intact.");
                Require(await Call("recipient.delete",new {id="G",expectedRevision=4}),"CONFLICT");
                Require(await Call("recipient.delete",new {id="G",expectedRevision=5}),"DELETED");
                Require(await Call("recipient.read",new {id="G"}),"DELETED");
                CheckMessage(await Call("recipient.read",new {id="I"}),"READ","I",1,[alice],3,2,false);
                Require(await Call("recipient.delete",new {id="I",expectedRevision=1}),"DELETED");
                Require(await Call("recipient.read",new {id="I"}),"DELETED");
                var status=await Call("recipient.status");Require(status,"PASS");if(!Flag(status,"originalStorageVerified")||status.GetProperty("deliveryEnabled").ValueKind!=JsonValueKind.False)throw new TestFailure("Storage or delivery safety not verified.");
                Console.WriteLine("PASS: fictional records moved to bin independently; original storage verified; delivery remained disabled.");
                Console.WriteLine("SH-014A complete: synthetic individual/group metadata and inert policies verified, no email, triggers, real recipients or Google OAuth.");return 0;
            }
            if (drafts)
            {
                async Task<JsonElement> DraftCall(string op, string payload = "{}") => await Send(Sign(op, payload));
                string Payload(string id, int revision) => JsonSerializer.Serialize(new { id, expectedRevision = revision - 1, subject = $"StillHere dummy draft {id} v{revision}", body = $"Synthetic test content {id} revision {revision}." });
                string Id(string id) => JsonSerializer.Serialize(new { id });
                string Delete(string id, int revision) => JsonSerializer.Serialize(new { id, expectedRevision = revision });
                void CheckDraft(JsonElement result, string expectedStatus, string id, int rev)
                {
                    Require(result, expectedStatus);
                    var d = result.GetProperty("draft");
                    if (d.GetProperty("id").GetString()!=id || d.GetProperty("revision").GetInt32()!=rev || d.GetProperty("subject").GetString()!=$"StillHere dummy draft {id} v{rev}" || d.GetProperty("body").GetString()!=$"Synthetic test content {id} revision {rev}." || d.GetProperty("status").GetString()!="DRAFT")
                        throw new TestFailure("Draft content, ID or revision did not match. Stop; no automatic retry.");
                }
                var signedStatus = Sign("draft.status");
                var status = await Send(signedStatus);
                if (statusOnly)
                {
                    if(!Flag(status,"success")||!Flag(status,"authenticated"))throw new TestFailure("Draft status not authenticated.");
                    if (requiredStatus is not null) Require(status, requiredStatus);
                    Console.WriteLine("Authenticated draft status: " + State(status));
                    if(status.TryGetProperty("items",out var items)&&items.ValueKind==JsonValueKind.Array)
                        foreach(var item in items.EnumerateArray())if(item.TryGetProperty("id",out var id)&&id.GetString() is "A" or "B"&&item.TryGetProperty("state",out var st)&&st.GetString() is "EMPTY" or "ACTIVE" or "TRASHED"&&item.TryGetProperty("revision",out var rev)&&rev.TryGetInt32(out var n)&&n>=0&&n<=2)
                            Console.WriteLine($"Draft {id.GetString()}: {st.GetString()}, revision {n}");
                    return 0;
                }
                if(File.Exists(attemptPath))throw new TestFailure("A draft test attempt is recorded. Use drafts-status; do not retry writes blindly.");
                Require(status,"READY");
                if(!Flag(status,"originalStorageVerified"))throw new TestFailure("Original storage not verified.");
                Reject(await Send(signedStatus));
                Reject(await Send(Sign("draft.status") with { operation="draft.create" }));
                foreach(var op in new[]{"draft.status","draft.list","draft.create","draft.read","draft.update","draft.delete"})Reject(await Send(new {operation=op,payload="{}"}));
                Require(await DraftCall("draft.create",JsonSerializer.Serialize(new {id="X",subject="test",body="test",expectedRevision=0})),"INVALID_PAYLOAD");
                Require(await DraftCall("draft.create",JsonSerializer.Serialize(new {id="A",subject="invalid",body="test",expectedRevision=0})),"INVALID_PAYLOAD");
                Require(await DraftCall("draft.read",Id("A")),"NOT_FOUND");
                var empty=await DraftCall("draft.list");Require(empty,"OK");if(empty.GetProperty("items").GetArrayLength()!=0)throw new TestFailure("Draft list not empty.");
                Console.WriteLine("PASS: authenticated empty storage; unsigned, replayed, altered and invalid draft requests rejected.");
                Console.Write("Type DRAFTROUNDTRIP to create, update, read and move only two synthetic drafts to the bin: ");
                if(!string.Equals(Console.ReadLine()?.Trim(),"DRAFTROUNDTRIP",StringComparison.Ordinal)){Console.WriteLine("Cancelled; no drafts created.");return 0;}
                await using(var f=new FileStream(attemptPath,FileMode.CreateNew,FileAccess.Write,FileShare.None))await JsonSerializer.SerializeAsync(f,new {startedUtc=DateTimeOffset.UtcNow});
                CheckDraft(await DraftCall("draft.create",Payload("A",1)),"CREATED","A",1);
                CheckDraft(await DraftCall("draft.create",Payload("B",1)),"CREATED","B",1);
                Require(await DraftCall("draft.create",Payload("A",1)),"ALREADY_EXISTS");
                CheckDraft(await DraftCall("draft.read",Id("A")),"READ","A",1);
                CheckDraft(await DraftCall("draft.read",Id("B")),"READ","B",1);
                var list=await DraftCall("draft.list");Require(list,"OK");if(list.GetProperty("items").GetArrayLength()!=2)throw new TestFailure("Expected exactly two independent drafts.");
                Console.WriteLine("PASS: two independent private drafts created, read and listed; duplicate creation blocked.");
                CheckDraft(await DraftCall("draft.update",Payload("A",2)),"UPDATED","A",2);
                Require(await DraftCall("draft.update",Payload("A",2)),"CONFLICT");
                Require(await DraftCall("draft.delete",Delete("A",1)),"CONFLICT");
                CheckDraft(await DraftCall("draft.read",Id("A")),"READ","A",2);
                CheckDraft(await DraftCall("draft.read",Id("B")),"READ","B",1);
                Console.WriteLine("PASS: saved revision update; stale revision update/removal blocked, second draft unchanged.");
                Require(await DraftCall("draft.delete",Delete("A",2)),"DELETED");
                Require(await DraftCall("draft.read",Id("A")),"DELETED");
                CheckDraft(await DraftCall("draft.read",Id("B")),"READ","B",1);
                list=await DraftCall("draft.list");Require(list,"OK");if(list.GetProperty("items").GetArrayLength()!=1||list.GetProperty("items")[0].GetProperty("id").GetString()!="B")throw new TestFailure("Unexpected surviving draft.");
                Require(await DraftCall("draft.delete",Delete("B",1)),"DELETED");
                Require(await DraftCall("draft.read",Id("B")),"DELETED");
                list=await DraftCall("draft.list");Require(list,"OK");if(list.GetProperty("items").GetArrayLength()!=0)throw new TestFailure("Drafts not removed from active list.");
                var final=await DraftCall("draft.status");Require(final,"PASS");if(!Flag(final,"originalStorageVerified"))throw new TestFailure("Original storage not verified.");
                Console.WriteLine("PASS: only the two synthetic drafts moved to bin, removed from active list, retrieval blocked, original storage preserved.");
                Console.WriteLine("SH-013 complete: authenticated device draft CRUD, no Google OAuth or mail/monitoring.");
                return 0;
            }
            var request = Sign("attachment.status");
            var initial = await Send(request);
            if (statusOnly)
            {
                if (!Flag(initial,"success") || !Flag(initial,"authenticated")) throw new TestFailure("Status request not authenticated.");
                if (requiredStatus is not null) Require(initial, requiredStatus);
                Console.WriteLine("Authenticated status: " + State(initial));
                foreach (var f in new[] { "originalStorageVerified", "attachmentPrivate", "serverBytesMatch", "attachmentTrashed", "retrievalBlockedAfterRemoval" })
                    if (initial.TryGetProperty(f,out var v) && (v.ValueKind is JsonValueKind.True or JsonValueKind.False)) Console.WriteLine($"{f}: {v.GetBoolean()}");
                if (initial.TryGetProperty("storageDiagnostic", out var probe))
                    PrintDiagnostic(probe);
                return 0;
            }
            if (File.Exists(attemptPath)) throw new TestFailure("A round-trip attempt is recorded. Use attachment-device-status; do not retry writes blindly.");
            Require(initial,"READY");
            if (!Flag(initial,"originalStorageVerified")) throw new TestFailure("Original private storage not verified.");
            Console.WriteLine("PASS: signed read-only status accepted; existing storage verified.");
            Reject(await Send(request));
            Reject(await Send(Sign("attachment.status", "{}", DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeMilliseconds())));
            Reject(await Send(Sign("attachment.status") with { operation = "attachment.upload" }));
            var payload = Convert.ToBase64String(Enumerable.Range(0,256).Select(i=>(byte)i).ToArray());
            var upload = Sign("attachment.upload",payload);
            Reject(await Send(upload with { payload = Convert.ToBase64String(new byte[256]) }));
            foreach(var op in new[] { "attachment.status", "attachment.upload", "attachment.retrieve", "attachment.trash" })
                Reject(await Send(new { operation=op, payload=op=="attachment.upload"?payload:"{}" }));
            Require(await Send(Sign("attachment.upload",Convert.ToBase64String(new byte[256]))), "INVALID_DUMMY");
            Require(await Send(Sign("attachment.status")), "READY");
            Console.WriteLine("PASS: replay, stale timestamps, altered operation/payload, unsigned operations and non-dummy data rejected before upload.");
            Console.Write("Type ROUNDTRIP to upload, retrieve and move only the synthetic file to the bin: ");
            if (!string.Equals(Console.ReadLine()?.Trim(),"ROUNDTRIP",StringComparison.Ordinal)) { Console.WriteLine("Cancelled; no attachment created."); return 0; }
            await using (var f = new FileStream(attemptPath,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                await JsonSerializer.SerializeAsync(f,new { startedUtc=DateTimeOffset.UtcNow });
            var stored = await Send(Sign("attachment.upload",payload)); Require(stored,"STORED");
            if(!Flag(stored,"attachmentPrivate")||!Flag(stored,"originalStorageVerified")||stored.GetProperty("byteCount").GetInt32()!=256) throw new TestFailure("Stored file metadata not verified.");
            Require(await Send(Sign("attachment.upload",payload)),"STORED");
            Require(await Send(Sign("attachment.trash")),"STORED");
            Console.WriteLine("PASS: private 256-byte attachment uploaded; duplicate upload and premature removal blocked.");
            var retrieved=await Send(Sign("attachment.retrieve")); Require(retrieved,"VERIFIED");
            if(!Flag(retrieved,"serverBytesMatch") || !retrieved.TryGetProperty("data",out var data) || data.GetString()!=payload) throw new TestFailure("Server or device byte comparison failed. Not moving file to bin.");
            Console.WriteLine("PASS: all 256 bytes retrieved and matched independently on the device.");
            var trashed=await Send(Sign("attachment.trash")); Require(trashed,"TRASHED");
            if(!Flag(trashed,"attachmentTrashed") || !Flag(trashed,"originalStorageVerified")) throw new TestFailure("Removal or original storage not verified.");
            var blocked=await Send(Sign("attachment.retrieve")); Require(blocked,"PASS");
            if(!Flag(blocked,"attachmentTrashed") || !Flag(blocked,"retrievalBlockedAfterRemoval") || !Flag(blocked,"originalStorageVerified") || blocked.TryGetProperty("data",out _)) throw new TestFailure("Removed attachment retrieval was not blocked.");
            Require(await Send(Sign("attachment.status")),"PASS");
            Console.WriteLine("PASS: dummy attachment moved to bin; retrieval blocked; original storage intact; durable PASS returned.");
            Console.WriteLine("SH-011B complete: normal device attachment operations used no Google OAuth, Google credentials, browser or cookies.");
            return 0;
        }
        finally { CryptographicOperations.ZeroMemory(secret); }
    }
    private static void PrintDiagnostic(JsonElement value)
    {
        // The server returns only this fixed schema; never echo raw API responses, file IDs, account data or tokens.
        var fields = new HashSet<string>(StringComparer.Ordinal)
        {
            "storageStatus", "folderRecorded", "fileRecorded", "ownerIdentityAvailable", "storageCreated", "timerCompleted", "driveAccount", "folder", "file", "recorded", "advancedMetadata", "advancedPermissions", "restMetadata", "restPermissions", "reason", "http", "me", "emailAvailable", "emailMatchesSession", "idMatches", "nameMatches", "typeMatches", "ownedByMe", "ownerCount", "ownerMe", "ownerEmailAvailable", "ownerEmailMatchesSession", "parentMatches", "notTrashed", "permissionCount", "onlyOwner"
        };
        object? Sanitize(JsonElement v, int depth)
        {
            if (depth > 5) return null;
            if (v.ValueKind == JsonValueKind.Object)
                return v.EnumerateObject().Where(p => fields.Contains(p.Name)).ToDictionary(p => p.Name, p => Sanitize(p.Value, depth + 1));
            if (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False) return v.GetBoolean();
            if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) && n >= 0 && n <= 999) return n;
            if (v.ValueKind == JsonValueKind.String && System.Text.RegularExpressions.Regex.IsMatch(v.GetString()!, "^[A-Z_]{1,64}$")) return v.GetString();
            return null;
        }
        Console.WriteLine("Read-only Drive diagnostic (sanitized):");
        Console.WriteLine(JsonSerializer.Serialize(Sanitize(value, 0), new JsonSerializerOptions { WriteIndented = true }));
    }
}
