using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Globalization;

internal static class DeviceAttachmentClient
{
    private record Request(string operation, long timestamp, string nonce, string payload, string signature);
    public static async Task<int> Run(string stateDirectory, bool statusOnly, string? requiredStatus = null)
    {
        Console.WriteLine("StillHere - SH-011B: signed device attachment test (no Google OAuth)");
        var recordPath = Path.Combine(stateDirectory, "sh011b-device.json");
        var keyPath = Path.Combine(stateDirectory, "sh009-pair-key.dpapi");
        var attemptPath = Path.Combine(stateDirectory, "sh011b-device-test-attempt.json");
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
