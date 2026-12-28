using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

const string ProjectScope = "https://www.googleapis.com/auth/script.projects";
const string DeploymentScope = "https://www.googleapis.com/auth/script.deployments";
const string GoogleAuth = "https://accounts.google.com/o/oauth2/v2/auth";
const string GoogleToken = "https://oauth2.googleapis.com/token";
const string ScriptProjects = "https://script.googleapis.com/v1/projects";

// SH-009B/C/D: create, deploy and upgrade a harmless health endpoint in an isolated test project.
// No mail, triggers, refresh-token storage or modification of other projects.
var stateDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "StillHere", "ProvisioningTest");
var statePath = Path.Combine(stateDirectory, "sh009-state.json");

try
{
    // Static test source only: useful for offline verification, never reads local secrets or contacts Google.
    if (args.Length == 1 && args[0].Equals("dump-device-diagnostic-source", StringComparison.OrdinalIgnoreCase))
    { Console.Write(DeviceAttachmentAssets.DiagnosticSource); return 0; }
    if (args.Length == 1 && args[0].Equals("dump-device-test-source", StringComparison.OrdinalIgnoreCase))
    { Console.Write(DeviceAttachmentAssets.Source); return 0; }
    if (args.Length == 1 && args[0].Equals("ping", StringComparison.OrdinalIgnoreCase))
        return await PingSavedDevice(stateDirectory);
    if (args.Length == 1 && (args[0].Equals("attachment-device-test", StringComparison.OrdinalIgnoreCase) || args[0].Equals("attachment-device-status", StringComparison.OrdinalIgnoreCase)))
        return await DeviceAttachmentClient.Run(stateDirectory, args[0].Equals("attachment-device-status", StringComparison.OrdinalIgnoreCase));
    if (args.Length == 1 && args[0].Equals("dump-mail-attachment-test-source", StringComparison.OrdinalIgnoreCase))
    { Console.Write(MailAttachmentAssets.Source); return 0; }
    if (args.Length == 1 && args[0].Equals("dump-draft-test-source", StringComparison.OrdinalIgnoreCase))
    { Console.Write(DraftAssets.Source); return 0; }
    if (args.Length == 1 && (args[0].Equals("drafts-test", StringComparison.OrdinalIgnoreCase) || args[0].Equals("drafts-status", StringComparison.OrdinalIgnoreCase)))
        return await DeviceAttachmentClient.Run(stateDirectory, args[0].Equals("drafts-status", StringComparison.OrdinalIgnoreCase), drafts: true);
    if (args.Length == 1 && args[0].Equals("dump-recipient-test-source", StringComparison.OrdinalIgnoreCase))
    { Console.Write(RecipientAssets.Source); return 0; }
    if (args.Length == 1 && args[0].Equals("dump-monitoring-test-source", StringComparison.OrdinalIgnoreCase))
    { Console.Write(MonitoringAssets.Source); return 0; }
    if (args.Length == 1 && args[0].Equals("dump-monitoring-diagnostic-source", StringComparison.OrdinalIgnoreCase))
    { Console.Write(MonitoringDiagnosticAssets.Source); return 0; }
    if (args.Length == 1 && args[0].Equals("dump-monitoring-recurring-source", StringComparison.OrdinalIgnoreCase))
    { Console.Write(MonitoringRecurringAssets.Source); return 0; }
    if (args.Length == 1 && args[0].Equals("dump-delivery-ledger-source", StringComparison.OrdinalIgnoreCase))
    { Console.Write(DeliveryLedgerAssets.Source); return 0; }
    if (args.Length == 1 && args[0].Equals("dump-recovery-test-source", StringComparison.OrdinalIgnoreCase))
    { Console.Write(RecoveryAssets.Source); return 0; }
    if (args.Length == 1 && args[0].Equals("dump-integrated-public-source", StringComparison.OrdinalIgnoreCase))
    { Console.Write(IntegratedAssets.PublicSource); return 0; }
    if (args.Length == 1 && args[0].Equals("dump-integrated-private-source", StringComparison.OrdinalIgnoreCase))
    { Console.Write(IntegratedAssets.PrivateSource); return 0; }
    if (args.Length == 1 && args[0].Equals("integrated-crypto-local", StringComparison.OrdinalIgnoreCase))
    { IntegratedClient.LocalCryptoTest(); return 0; }
    if (args.Length == 1 && new[]{"integrated-test","integrated-status","integrated-finish"}.Contains(args[0],StringComparer.OrdinalIgnoreCase))
        return await IntegratedClient.Run(stateDirectory,args[0].ToLowerInvariant());
    if (args.Length == 1 && (args[0].Equals("recipients-test", StringComparison.OrdinalIgnoreCase) || args[0].Equals("recipients-status", StringComparison.OrdinalIgnoreCase)))
        return await DeviceAttachmentClient.Run(stateDirectory, args[0].Equals("recipients-status", StringComparison.OrdinalIgnoreCase), recipients: true);
    bool recipientRecovery = args.Length > 0 && args[0].Equals("recipients-recover", StringComparison.OrdinalIgnoreCase);
    bool monitoringDiagnostic = args.Length > 0 && args[0].Equals("monitoring-diagnostic-deploy", StringComparison.OrdinalIgnoreCase);
    bool monitoringRecurring = args.Length > 0 && args[0].Equals("monitoring-recurring-deploy", StringComparison.OrdinalIgnoreCase);
    bool deliveryLedger = args.Length > 0 && args[0].Equals("ledger-deploy", StringComparison.OrdinalIgnoreCase);
    bool recoveryProbe = args.Length > 0 && args[0].Equals("recovery-probe-deploy", StringComparison.OrdinalIgnoreCase);
    bool integratedDeployment = args.Length > 0 && args[0].Equals("integrated-deploy", StringComparison.OrdinalIgnoreCase);
    bool monitoring = integratedDeployment || recoveryProbe || deliveryLedger || monitoringRecurring || monitoringDiagnostic || (args.Length > 0 && args[0].Equals("monitoring-deploy", StringComparison.OrdinalIgnoreCase));
    bool recipientDeployment = recipientRecovery || (args.Length > 0 && args[0].Equals("recipients-deploy", StringComparison.OrdinalIgnoreCase));
    bool draftDeployment = args.Length > 0 && args[0].Equals("drafts-deploy", StringComparison.OrdinalIgnoreCase);
    bool mailAttachment = args.Length > 0 && args[0].Equals("attachment-mail", StringComparison.OrdinalIgnoreCase);
    bool deviceDiagnostic = args.Length > 0 && args[0].Equals("attachment-device-diagnostic-deploy", StringComparison.OrdinalIgnoreCase);
    bool deviceAttachment = recipientDeployment || draftDeployment || deviceDiagnostic || (args.Length > 0 && args[0].Equals("attachment-device-deploy", StringComparison.OrdinalIgnoreCase));
    bool deploy = args.Length > 0 && args[0].Equals("deploy", StringComparison.OrdinalIgnoreCase);
    bool upgrade = args.Length > 0 && args[0].Equals("upgrade", StringComparison.OrdinalIgnoreCase);
    bool runtime = args.Length > 0 && args[0].Equals("runtime", StringComparison.OrdinalIgnoreCase);
    bool timer = args.Length > 0 && args[0].Equals("timer", StringComparison.OrdinalIgnoreCase);
    bool attachment = args.Length > 0 && args[0].Equals("attachment", StringComparison.OrdinalIgnoreCase);
    bool storage = args.Length > 0 && args[0].Equals("storage", StringComparison.OrdinalIgnoreCase);
    bool pair = args.Length > 0 && args[0].Equals("pair", StringComparison.OrdinalIgnoreCase);
    var credentialArgs = deploy || upgrade || runtime || timer || pair || storage || attachment || deviceAttachment || mailAttachment || monitoring ? args.Skip(1).ToArray() : args;
    Console.WriteLine(integratedDeployment ? "StillHere - combined SH-018/019/021/022/020 integration probe" : recoveryProbe ? "StillHere - SH-017: synthetic recovery, safe read retries, and health" : deliveryLedger ? "StillHere - SH-016: owner-only synthetic delivery ledger test" : monitoringRecurring ? "StillHere - SH-015: recurrence-only after observed daily registration" : monitoringDiagnostic ? "StillHere - SH-015: owner-only trigger failure diagnostics" : monitoring ? "StillHere - SH-015: private calendar and bounded recurring timer test" : recipientRecovery ? "StillHere - SH-014A: read-only deployment recovery" :
        recipientDeployment ? "StillHere - SH-014A: deploy synthetic recipient and policy drafts" :
        draftDeployment ? "StillHere - SH-013: deploy signed synthetic draft CRUD" :
        mailAttachment ? "StillHere - SH-012: owner-only one-shot attachment email" :
        deviceDiagnostic ? "StillHere - SH-011B: deploy read-only storage diagnostics" :
        deviceAttachment ? "StillHere - SH-011B: deploy bounded authenticated device attachment test" :
        attachment ? "StillHere - SH-011A: private attachment round-trip" :
        storage ? "StillHere - SH-010: private Drive storage" :
        pair ? "StillHere — SH-009E3: private pairing and authenticated ping" :
        timer ? "StillHere — SH-009E2: owner-only one-off timer test" :
        runtime ? "StillHere — SH-009E1: owner-only runtime consent test" :
        upgrade ? "StillHere — SH-009D: upgrade the existing deployment" :
        deploy ? "StillHere — SH-009C: deploy harmless health endpoint"
        : "StillHere — SH-009B: create an isolated backend");
    if (!deploy && !upgrade && !runtime && !timer && !pair && !storage && !attachment && !deviceAttachment && !mailAttachment && !monitoring && File.Exists(statePath))
    {
        Console.WriteLine("A test project is recorded locally. Run with the deploy argument for SH-009C.");
        return 1;
    }
    if ((deploy || upgrade || runtime || timer || pair || storage || attachment || deviceAttachment || mailAttachment || monitoring) && !File.Exists(statePath))
        throw new TestFailure("No locally recorded SH-009B project. Run the create test first.");
    if (monitoring && !File.Exists(Path.Combine(stateDirectory, "sh014a-recipients.json"))) throw new TestFailure("Complete SH-014A first.");
    if (monitoringDiagnostic && !File.Exists(Path.Combine(stateDirectory, "sh015-monitoring.json"))) throw new TestFailure("No original SH-015 deployment record; inspect before recovery.");
    if (monitoringRecurring && !File.Exists(Path.Combine(stateDirectory, "sh015-monitoring-diagnostic.json"))) throw new TestFailure("No SH-015 diagnostic deployment record; inspect before proceeding.");
    if (deliveryLedger && !File.Exists(Path.Combine(stateDirectory, "sh015-monitoring-recurring.json"))) throw new TestFailure("Complete the SH-015 recurrence test first.");
    if (recoveryProbe && !File.Exists(Path.Combine(stateDirectory, "sh016-ledger.json"))) throw new TestFailure("Complete SH-016 first.");
    if (integratedDeployment && !File.Exists(Path.Combine(stateDirectory, "sh017-recovery.json"))) throw new TestFailure("Complete SH-017 first.");
    var monitoringRecordName = integratedDeployment ? "sh018-integrated.json" : recoveryProbe ? "sh017-recovery.json" : deliveryLedger ? "sh016-ledger.json" : monitoringRecurring ? "sh015-monitoring-recurring.json" : monitoringDiagnostic ? "sh015-monitoring-diagnostic.json" : "sh015-monitoring.json";
    if (monitoring && File.Exists(Path.Combine(stateDirectory, monitoringRecordName)))
    {
        using var recorded = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(stateDirectory, monitoringRecordName)));
        if (!GoogleExecUrl(recorded.RootElement.GetProperty("ownerUrl").GetString(), out var uri)) throw new TestFailure("Invalid recorded owner-only endpoint.");
        Console.WriteLine("Opening recorded owner-only setup page; no management OAuth or deployment change.");
        Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        return 0;
    }
    if (deploy && File.Exists(Path.Combine(stateDirectory, "sh009-deploy-attempt.json")))
        throw new TestFailure("A deployment attempt has already been recorded. Inspect it before retrying.");
    if (upgrade && !File.Exists(Path.Combine(stateDirectory, "sh009-deployment.json")))
        throw new TestFailure("No locally recorded SH-009C deployment. Run the deployment test first.");
    if (upgrade && File.Exists(Path.Combine(stateDirectory, "sh009-upgrade-attempt.json")))
        throw new TestFailure("An upgrade attempt has already been recorded. Inspect it before retrying.");
    if (runtime && !File.Exists(Path.Combine(stateDirectory, "sh009-upgrade.json")))
        throw new TestFailure("No recorded SH-009D upgrade. Complete that test first.");
    if (runtime && File.Exists(Path.Combine(stateDirectory, "sh009-runtime-attempt.json")))
        throw new TestFailure("A runtime deployment attempt already exists. Inspect it before retrying.");
    if (timer && !File.Exists(Path.Combine(stateDirectory, "sh009-runtime.json")))
        throw new TestFailure("No recorded SH-009E1 owner-only deployment. Complete that test first.");
    if (timer && File.Exists(Path.Combine(stateDirectory, "sh009-timer-attempt.json")))
        throw new TestFailure("A timer deployment attempt already exists. Inspect it before retrying.");
    if (pair && !File.Exists(Path.Combine(stateDirectory, "sh009-timer.json")))
        throw new TestFailure("No recorded SH-009E2 timer deployment. Complete the test and cleanup first.");
    if (pair && File.Exists(Path.Combine(stateDirectory, "sh009-pair-attempt.json")))
        throw new TestFailure("A pairing attempt already exists. Inspect its state before retrying.");

    if (storage && !File.Exists(Path.Combine(stateDirectory, "sh009-pair.json")))
        throw new TestFailure("Complete SH-009E3 pairing and verify the saved-device ping before SH-010.");
    if (storage && File.Exists(Path.Combine(stateDirectory, "sh010-storage.json")))
    {
        using var recorded = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(stateDirectory, "sh010-storage.json")));
        if (!GoogleExecUrl(recorded.RootElement.GetProperty("ownerUrl").GetString(), out var existingOwnerUri))
            throw new TestFailure("Invalid recorded owner-only endpoint.");
        Console.WriteLine("Opening recorded private storage page; no new deployment or OAuth request.");
        Process.Start(new ProcessStartInfo(existingOwnerUri.AbsoluteUri) { UseShellExecute = true });
        return 0;
    }
    if (storage && File.Exists(Path.Combine(stateDirectory, "sh010-storage-attempt.json")))
        throw new TestFailure("A storage deployment attempt is already recorded. Inspect before retrying.");
    if (attachment && !File.Exists(Path.Combine(stateDirectory, "sh010-storage.json")))
        throw new TestFailure("No SH-010 storage deployment recorded. Complete SH-010 first.");
    if (attachment && File.Exists(Path.Combine(stateDirectory, "sh011-attachment.json")))
    {
        using var recorded = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(stateDirectory, "sh011-attachment.json")));
        if (!GoogleExecUrl(recorded.RootElement.GetProperty("ownerUrl").GetString(), out var attachmentUri))
            throw new TestFailure("Invalid recorded owner-only endpoint.");
        Console.WriteLine("Opening recorded attachment test page; no management OAuth or deployment change.");
        Process.Start(new ProcessStartInfo(attachmentUri.AbsoluteUri) { UseShellExecute = true });
        return 0;
    }
    if (attachment && File.Exists(Path.Combine(stateDirectory, "sh011-attachment-attempt.json")))
        throw new TestFailure("An attachment deployment attempt already exists. Inspect before retrying.");
    if (deviceAttachment && !File.Exists(Path.Combine(stateDirectory, "sh011-attachment.json")))
        throw new TestFailure("Complete SH-011A first.");
    if (deviceDiagnostic && !File.Exists(Path.Combine(stateDirectory, "sh011b-device.json")))
        throw new TestFailure("No SH-011B deployment record found.");
    if (recipientDeployment && !File.Exists(Path.Combine(stateDirectory, "sh013-drafts.json"))) throw new TestFailure("Complete SH-013 first.");
    if (draftDeployment && !File.Exists(Path.Combine(stateDirectory, "sh012-mail.json"))) throw new TestFailure("Complete SH-012 first.");
    if (recipientRecovery && (!File.Exists(Path.Combine(stateDirectory, "sh014a-recipients-deploy-attempt.json")) || File.Exists(Path.Combine(stateDirectory, "sh014a-recipients.json"))))
        throw new TestFailure("Recovery requires an unrecorded SH-014A deployment attempt. If a record already exists, use recipients-status.");
    if (deviceAttachment && !recipientRecovery && File.Exists(Path.Combine(stateDirectory, recipientDeployment ? "sh014a-recipients-deploy-attempt.json" : draftDeployment ? "sh013-drafts-deploy-attempt.json" : deviceDiagnostic ? "sh011b-diagnostic-deploy-attempt.json" : "sh011b-device-deploy-attempt.json")))
        throw new TestFailure("A device attachment deployment attempt already exists. Use attachment-device-status if deployment succeeded; otherwise inspect before retrying.");
    if (mailAttachment && !File.Exists(Path.Combine(stateDirectory, "sh011b-device-diagnostic.json")))
        throw new TestFailure("No recorded diagnostic revision. Complete SH-011B first.");
    if (mailAttachment && File.Exists(Path.Combine(stateDirectory, "sh012-mail.json")))
    {
        using var recorded = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(stateDirectory, "sh012-mail.json")));
        if (!GoogleExecUrl(recorded.RootElement.GetProperty("ownerUrl").GetString(), out var mailUri)) throw new TestFailure("Invalid recorded owner-only endpoint.");
        Console.WriteLine("Opening recorded owner-only attachment mail test; no management OAuth or deployment change.");
        Process.Start(new ProcessStartInfo(mailUri.AbsoluteUri) { UseShellExecute = true });
        return 0;
    }
    if (mailAttachment && File.Exists(Path.Combine(stateDirectory, "sh012-mail-attempt.json")))
        throw new TestFailure("An attachment-mail deployment attempt already exists. Inspect before retrying.");
    if (credentialArgs.Length == 0)
        Console.Write("Enter the local path to your downloaded OAuth credentials JSON: ");
    var credentialsPath = (credentialArgs.Length == 0 ? Console.ReadLine() : credentialArgs[0])?.Trim().Trim('"');
    if (string.IsNullOrWhiteSpace(credentialsPath) || !File.Exists(credentialsPath))
        throw new TestFailure("No credentials file found. Supply its local path.");

    using var credentials = JsonDocument.Parse(await File.ReadAllTextAsync(credentialsPath));
    if (!credentials.RootElement.TryGetProperty("installed", out var installed) ||
        !installed.TryGetProperty("client_id", out var idProperty) ||
        string.IsNullOrWhiteSpace(idProperty.GetString()))
        throw new TestFailure("Expected a Google Desktop app OAuth credentials file.");

    var clientId = idProperty.GetString()!;
    var clientSecret = installed.TryGetProperty("client_secret", out var secretProperty)
        ? secretProperty.GetString() : null;

    // Random state prevents callback mix-ups; PKCE binds the code to this instance.
    var state = RandomUrlToken(32);
    var verifier = RandomUrlToken(64);
    var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
    var callback = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

    // Use an ephemeral IPv4 loopback port, never bind to an external interface.
    // Disable request logging so authorization codes and other parameters are not logged.
    var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args = [] });
    builder.Logging.ClearProviders();
    builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
    await using var app = builder.Build();
    app.MapGet("/oauth/callback", async (HttpContext ctx) =>
    {
        var receivedState = ctx.Request.Query["state"].ToString();
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(receivedState), Encoding.UTF8.GetBytes(state)))
        {
            ctx.Response.StatusCode = 400;
            await ctx.Response.WriteAsync("Invalid OAuth state. Return to the app and retry only if needed.");
            return;
        }

        ctx.Response.Headers.CacheControl = "no-store";
        ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
        ctx.Response.ContentType = "text/html; charset=utf-8";
        var code = ctx.Request.Query["code"].ToString();
        var denied = ctx.Request.Query.ContainsKey("error") || string.IsNullOrWhiteSpace(code);
        var result = denied ? "Authorization not granted. Return to StillHere."
            : "OAuth response received. Return to StillHere in PowerShell.";
        // Remove the one-time code and state from the visible address bar.
        // Only constant text is inserted in this HTML; no request data is reflected.
        await ctx.Response.WriteAsync("<!doctype html><meta charset=utf-8><title>StillHere</title>" +
            "<script>history.replaceState(null,'',location.pathname)</script><p>" + result + "</p>");
        await ctx.Response.CompleteAsync();
        if (denied) callback.TrySetException(new TestFailure("Google authorization was denied or incomplete."));
        else callback.TrySetResult(code);
    });

    await app.StartAsync();
    var redirect = app.Urls.Single().TrimEnd('/') + "/oauth/callback";

    var authorizationUrl = GoogleAuth + "?" + Query(new Dictionary<string, string>
    {
        ["client_id"] = clientId,
        ["redirect_uri"] = redirect,
        ["response_type"] = "code",
        ["scope"] = ProjectScope + " " + DeploymentScope,
        ["state"] = state,
        ["code_challenge"] = challenge,
        ["code_challenge_method"] = "S256",
        ["access_type"] = "online",
        ["prompt"] = "consent"
    });

    Console.WriteLine("Opening Google consent. Use the test account. No credential or token will be printed.");
    Process.Start(new ProcessStartInfo(authorizationUrl) { UseShellExecute = true });
    string authCode;
    try { authCode = await callback.Task.WaitAsync(TimeSpan.FromMinutes(5)); }
    catch (TimeoutException) { throw new TestFailure("OAuth callback timed out. No project was created."); }
    finally { await app.StopAsync(); }

    using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
    { Timeout = TimeSpan.FromSeconds(45) };
    var tokenRequest = new Dictionary<string, string>
    {
        ["client_id"] = clientId,
        ["code"] = authCode,
        ["redirect_uri"] = redirect,
        ["code_verifier"] = verifier,
        ["grant_type"] = "authorization_code"
    };
    if (!string.IsNullOrWhiteSpace(clientSecret)) tokenRequest["client_secret"] = clientSecret;
    using var tokenResponse = await http.PostAsync(GoogleToken, new FormUrlEncodedContent(tokenRequest));
    if (!tokenResponse.IsSuccessStatusCode)
        throw new TestFailure($"Google token exchange failed (HTTP {(int)tokenResponse.StatusCode}).");
    using var tokenDocument = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync());
    var token = tokenDocument.RootElement.GetProperty("access_token").GetString();
    if (string.IsNullOrWhiteSpace(token)) throw new TestFailure("Google returned no access token.");
    var granted = tokenDocument.RootElement.TryGetProperty("scope", out var scopeProperty)
        ? scopeProperty.GetString()?.Split(' ', StringSplitOptions.RemoveEmptyEntries) : null;
    if (granted is null || !granted.Contains(ProjectScope) || !granted.Contains(DeploymentScope))
        throw new TestFailure("The required two permissions were not both granted. No project was created.");
    Console.WriteLine("OAuth succeeded; both requested permissions were granted.");

    if (deploy)
        return await DeployHealthEndpoint(http, token, statePath, stateDirectory,
            [token, clientId, clientSecret, authCode, verifier, state]);
    if (upgrade)
        return await UpgradeHealthEndpoint(http, token, statePath, stateDirectory,
            [token, clientId, clientSecret, authCode, verifier, state]);
    if (runtime)
        return await PrepareRuntimeConsent(http, token, statePath, stateDirectory,
            [token, clientId, clientSecret, authCode, verifier, state]);
    if (timer)
        return await PrepareOwnerTimer(http, token, statePath, stateDirectory,
            [token, clientId, clientSecret, authCode, verifier, state]);
    if (mailAttachment)
        return await PreparePrivateStorage(http, token, statePath, stateDirectory,
            [token, clientId, clientSecret, authCode, verifier, state], mailAttachment: true);
    if (recipientRecovery)
        return await RecoverRecipientDeployment(http, token, statePath, stateDirectory,
            [token, clientId, clientSecret, authCode, verifier, state]);
    if (integratedDeployment)
        return await PrepareIntegratedProbe(http,token,statePath,stateDirectory,[token,clientId,clientSecret,authCode,verifier,state]);
    if (monitoring)
        return await PrepareMonitoringProbe(http, token, statePath, stateDirectory,
            [token, clientId, clientSecret, authCode, verifier, state], monitoringDiagnostic, monitoringRecurring, deliveryLedger, recoveryProbe);
    if (deviceAttachment)
        return await DeployDeviceAttachments(http, token, statePath, stateDirectory,
            [token, clientId, clientSecret, authCode, verifier, state], deviceDiagnostic, draftDeployment, recipientDeployment);
    if (attachment)
        return await PreparePrivateStorage(http, token, statePath, stateDirectory,
            [token, clientId, clientSecret, authCode, verifier, state], attachment: true);
    if (storage)
        return await PreparePrivateStorage(http, token, statePath, stateDirectory,
            [token, clientId, clientSecret, authCode, verifier, state]);
    if (pair)
        return await TestSecurePairing(http, token, statePath, stateDirectory,
            [token, clientId, clientSecret, authCode, verifier, state]);

    var title = $"StillHere-Provisioned-Test-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{RandomNumberGenerator.GetHexString(6)}";
    Console.WriteLine($"A new blank Apps Script project will be created: {title}");
    Console.Write("Type CREATE to proceed (anything else cancels): ");
    if (!string.Equals(Console.ReadLine()?.Trim(), "CREATE", StringComparison.Ordinal))
    {
        Console.WriteLine("Cancelled. No Apps Script project created.");
        return 0;
    }

    // Create only; no update, deployment, trigger or e-mail operation.
    Directory.CreateDirectory(stateDirectory);
    using var request = new HttpRequestMessage(HttpMethod.Post, ScriptProjects)
    { Content = JsonContent.Create(new { title }) };
    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    Console.WriteLine("Creating the test project (no automatic retry)...");
    using var response = await http.SendAsync(request);
    if (!response.IsSuccessStatusCode)
    {
        var diagnostic = await DescribeGoogleError(response, token, clientId, clientSecret, authCode, verifier, state);
        throw new TestFailure($"Project creation failed (HTTP {(int)response.StatusCode}). {diagnostic} Check whether the named test project exists before retrying.");
    }
    using var project = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    var scriptId = project.RootElement.GetProperty("scriptId").GetString();
    if (string.IsNullOrWhiteSpace(scriptId))
        throw new TestFailure("Project creation response lacked an ID. Check the Apps Script dashboard before retrying.");

    // Keep the non-public script identifier in the user's local app data, not stdout/Git.
    await using (var stateFile = new FileStream(statePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(stateFile, new { scriptId, title, createdUtc = DateTimeOffset.UtcNow });
    Console.WriteLine("PASS: new standalone Apps Script project created. Identifier saved locally.");
    Console.WriteLine("Open your Apps Script dashboard and confirm the new project title. No code or deployment has been uploaded.");
    return 0;
}
catch (TestFailure error)
{
    Console.WriteLine("STOP: " + error.Message);
    return 1;
}
catch (Exception error)
{
    // Do not dump stack traces or response bodies: they could contain credentials.
    Console.WriteLine($"STOP: {error.GetType().Name}. Check whether the named test project exists before retrying.");
    return 1;
}

static string RandomUrlToken(int bytes) => Base64Url(RandomNumberGenerator.GetBytes(bytes));
static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
static string Query(Dictionary<string, string> fields) => string.Join("&", fields.Select(p =>
    Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value)));

static async Task<int> DeployHealthEndpoint(HttpClient http, string token, string statePath,
    string stateDirectory, string?[] sensitive)
{
    // Only target the project created and recorded by the preceding test.
    using var localState = JsonDocument.Parse(await File.ReadAllTextAsync(statePath));
    var scriptId = localState.RootElement.GetProperty("scriptId").GetString() ?? "";
    var title = localState.RootElement.GetProperty("title").GetString() ?? "";
    if (!Regex.IsMatch(scriptId, @"^[A-Za-z0-9_-]{10,200}$") ||
        !title.StartsWith("StillHere-Provisioned-Test-", StringComparison.Ordinal))
        throw new TestFailure("Local record does not identify an isolated SH-009B test project.");

    var projectUrl = "https://script.googleapis.com/v1/projects/" + Uri.EscapeDataString(scriptId);
    string?[] redactions = [.. sensitive, scriptId];
    using var metadata = await GoogleRequest(http, token, HttpMethod.Get, projectUrl, null, "Read test project", redactions);
    if (metadata.RootElement.GetProperty("title").GetString() != title ||
        metadata.RootElement.GetProperty("scriptId").GetString() != scriptId)
        throw new TestFailure("Google's project metadata does not match the local test project.");

    using var current = await GoogleRequest(http, token, HttpMethod.Get, projectUrl + "/content", null, "Inspect project contents", redactions);
    var existing = current.RootElement.GetProperty("files").EnumerateArray().ToArray();
    if (existing.Any(f => f.GetProperty("name").GetString() != "appsscript" ||
                          f.GetProperty("type").GetString() != "JSON"))
        throw new TestFailure("The recorded project is no longer blank. Refusing to replace existing files.");

    Console.WriteLine("Verified the recorded test project is accessible and contains no source code.");
    Console.WriteLine("This will upload only a public JSON health endpoint, create a version and deploy it as the owner.");
    Console.WriteLine("Anyone with the endpoint URL can call it. It contains no personal data, secret, email or state-changing operation.");
    Console.Write("Type DEPLOY to proceed (anything else cancels): ");
    if (!string.Equals(Console.ReadLine()?.Trim(), "DEPLOY", StringComparison.Ordinal))
    {
        Console.WriteLine("Cancelled. No project content changed.");
        return 0;
    }

    // A conservative local marker prevents duplicate versions/deployments after ambiguous failures.
    // Do not remove it until the test project's actual remote state has been inspected.
    await using (var attempt = new FileStream(Path.Combine(stateDirectory, "sh009-deploy-attempt.json"),
        FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(attempt, new { title, startedUtc = DateTimeOffset.UtcNow });

    var manifest = JsonSerializer.Serialize(new
    {
        timeZone = "Europe/London",
        exceptionLogging = "STACKDRIVER",
        runtimeVersion = "V8",
        webapp = new { access = "ANYONE_ANONYMOUS", executeAs = "USER_DEPLOYING" }
    });
    var source = HealthSource("0.0.1");
    using var uploaded = await GoogleRequest(http, token, HttpMethod.Put, projectUrl + "/content", new
    {
        files = new[]
        {
            new { name = "appsscript", type = "JSON", source = manifest },
            new { name = "Code", type = "SERVER_JS", source }
        }
    }, "Upload test source and manifest", redactions);
    Console.WriteLine("PASS: harmless source and manifest uploaded.");

    using var version = await GoogleRequest(http, token, HttpMethod.Post, projectUrl + "/versions",
        new { description = "SH-009C health endpoint v1" }, "Create version", redactions);
    var versionNumber = version.RootElement.GetProperty("versionNumber").GetInt32();
    if (versionNumber < 1) throw new TestFailure("Google did not return a valid version number.");
    Console.WriteLine($"PASS: version {versionNumber} created.");

    using var deployment = await GoogleRequest(http, token, HttpMethod.Post, projectUrl + "/deployments",
        new { versionNumber, manifestFileName = "appsscript", description = "SH-009C public test health endpoint" },
        "Create web app deployment", redactions);
    var deploymentId = deployment.RootElement.GetProperty("deploymentId").GetString();
    if (string.IsNullOrWhiteSpace(deploymentId)) throw new TestFailure("No deployment ID returned. Inspect the remote deployment before retrying.");
    string? publicUrl = null;
    string? access = null;
    string? executeAs = null;
    if (deployment.RootElement.TryGetProperty("entryPoints", out var entryPoints) && entryPoints.ValueKind == JsonValueKind.Array)
        foreach (var entry in entryPoints.EnumerateArray())
            if (entry.TryGetProperty("entryPointType", out var type) && type.GetString() == "WEB_APP" &&
                entry.TryGetProperty("webApp", out var webApp))
            {
                publicUrl = webApp.TryGetProperty("url", out var url) ? url.GetString() : null;
                if (webApp.TryGetProperty("entryPointConfig", out var config))
                {
                    access = config.TryGetProperty("access", out var a) ? a.GetString() : null;
                    executeAs = config.TryGetProperty("executeAs", out var e) ? e.GetString() : null;
                }
                break;
            }

    await using (var deploymentFile = new FileStream(Path.Combine(stateDirectory, "sh009-deployment.json"),
        FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(deploymentFile, new { scriptId, deploymentId, versionNumber, publicUrl, access, executeAs });
    Console.WriteLine("PASS: versioned deployment created; private identifiers saved locally.");
    if (publicUrl is null || !Uri.TryCreate(publicUrl, UriKind.Absolute, out var uri) ||
        uri.Scheme != Uri.UriSchemeHttps || uri.Host != "script.google.com" ||
        !uri.AbsolutePath.EndsWith("/exec", StringComparison.Ordinal))
        throw new TestFailure("No expected Google /exec entry point was returned. Inspect the deployment in Apps Script before retrying.");
    if (access != "ANYONE_ANONYMOUS" || executeAs != "USER_DEPLOYING")
        throw new TestFailure("Deployment configuration did not match the requested public owner-executed web app.");
    Console.WriteLine("PASS: Google reports anonymous access and owner execution.");

    // No bearer token, cookies or other credentials are used for this public health request.
    using var health = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, UseCookies = false })
    { Timeout = TimeSpan.FromSeconds(60) };
    using var publicResponse = await health.GetAsync(uri);
    if (!publicResponse.IsSuccessStatusCode)
        throw new TestFailure($"Anonymous health GET returned HTTP {(int)publicResponse.StatusCode}. Deployment exists; inspect owner authorization requirements.");
    if (publicResponse.Content.Headers.ContentType?.MediaType != "application/json")
        throw new TestFailure("Anonymous GET did not return JSON. Deployment exists; inspect the web app's authorization requirements.");
    using var healthJson = JsonDocument.Parse(await publicResponse.Content.ReadAsStringAsync());
    var root = healthJson.RootElement;
    if (!root.TryGetProperty("success", out var ok) || ok.ValueKind != JsonValueKind.True ||
        !root.TryGetProperty("service", out var service) || service.GetString() != "StillHere" ||
        !root.TryGetProperty("stage", out var stage) || stage.GetString() != "SH-009C" ||
        !root.TryGetProperty("version", out var v) || v.GetString() != "0.0.1" ||
        !root.TryGetProperty("timestamp", out var t) || !DateTimeOffset.TryParse(t.GetString(), out _))
        throw new TestFailure("Anonymous health JSON did not match the expected harmless endpoint.");
    Console.WriteLine("PASS: anonymous GET returned the expected StillHere health JSON (no Google credentials used).");
    Console.WriteLine("SH-009C complete. No mail, triggers or real data were used.");
    return 0;
}

static string HealthSource(string version) => $$"""
    function doGet() {
      return ContentService.createTextOutput(JSON.stringify({
        success: true,
        service: 'StillHere',
        stage: 'SH-009C',
        version: '{{version}}',
        timestamp: new Date().toISOString()
      })).setMimeType(ContentService.MimeType.JSON);
    }
    """;

static async Task<int> UpgradeHealthEndpoint(HttpClient http, string token, string statePath,
    string stateDirectory, string?[] sensitive)
{
    using var localState = JsonDocument.Parse(await File.ReadAllTextAsync(statePath));
    using var deploymentState = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(stateDirectory, "sh009-deployment.json")));
    var scriptId = localState.RootElement.GetProperty("scriptId").GetString() ?? "";
    var title = localState.RootElement.GetProperty("title").GetString() ?? "";
    var d = deploymentState.RootElement;
    var deploymentId = d.GetProperty("deploymentId").GetString() ?? "";
    var originalUrl = d.GetProperty("publicUrl").GetString() ?? "";
    var originalVersion = d.GetProperty("versionNumber").GetInt32();
    if (!Regex.IsMatch(scriptId, @"^[A-Za-z0-9_-]{10,200}$") ||
        !Regex.IsMatch(deploymentId, @"^[A-Za-z0-9_-]{10,200}$") ||
        !title.StartsWith("StillHere-Provisioned-Test-", StringComparison.Ordinal) ||
        d.GetProperty("scriptId").GetString() != scriptId || originalVersion < 1 ||
        d.GetProperty("access").GetString() != "ANYONE_ANONYMOUS" ||
        d.GetProperty("executeAs").GetString() != "USER_DEPLOYING" ||
        !Uri.TryCreate(originalUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
        uri.Host != "script.google.com" || !uri.AbsolutePath.EndsWith("/exec", StringComparison.Ordinal))
        throw new TestFailure("The local deployment record does not identify the expected isolated test web app.");

    var projectUrl = "https://script.googleapis.com/v1/projects/" + Uri.EscapeDataString(scriptId);
    var deploymentUrl = projectUrl + "/deployments/" + Uri.EscapeDataString(deploymentId);
    string?[] redactions = [.. sensitive, scriptId, deploymentId, originalUrl];
    using var metadata = await GoogleRequest(http, token, HttpMethod.Get, projectUrl, null, "Read test project", redactions);
    if (metadata.RootElement.GetProperty("title").GetString() != title || metadata.RootElement.GetProperty("scriptId").GetString() != scriptId)
        throw new TestFailure("Google project metadata does not match the local test project.");
    using var existingDeployment = await GoogleRequest(http, token, HttpMethod.Get, deploymentUrl, null, "Inspect existing deployment", redactions);
    if (existingDeployment.RootElement.GetProperty("deploymentId").GetString() != deploymentId ||
        existingDeployment.RootElement.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32() != originalVersion ||
        !HasSameWebEntryPoint(existingDeployment.RootElement, originalUrl))
        throw new TestFailure("The existing deployment changed since SH-009C. Refusing to upgrade it automatically.");

    using var current = await GoogleRequest(http, token, HttpMethod.Get, projectUrl + "/content", null, "Inspect current source", redactions);
    var files = current.RootElement.GetProperty("files").EnumerateArray().ToArray();
    if (files.Length != 2) throw new TestFailure("Unexpected source-file count. Refusing to overwrite changes.");
    var manifest = files.Single(f => f.GetProperty("name").GetString() == "appsscript" && f.GetProperty("type").GetString() == "JSON").GetProperty("source").GetString()!;
    var oldSource = files.Single(f => f.GetProperty("name").GetString() == "Code" && f.GetProperty("type").GetString() == "SERVER_JS").GetProperty("source").GetString()!;
    if (oldSource.Replace("\r\n", "\n").Trim() != HealthSource("0.0.1").Replace("\r\n", "\n").Trim())
        throw new TestFailure("The health endpoint was edited since SH-009C. Refusing to overwrite it.");
    using var manifestJson = JsonDocument.Parse(manifest);
    var web = manifestJson.RootElement.GetProperty("webapp");
    if (web.GetProperty("access").GetString() != "ANYONE_ANONYMOUS" || web.GetProperty("executeAs").GetString() != "USER_DEPLOYING")
        throw new TestFailure("Manifest web app configuration changed. Refusing to overwrite it.");

    Console.WriteLine($"Verified the original project, source and deployment (version {originalVersion}).");
    Console.WriteLine("This will update the health JSON version to 0.0.2 and repoint the existing deployment, without creating a new deployment.");
    Console.Write("Type UPGRADE to proceed (anything else cancels): ");
    if (!string.Equals(Console.ReadLine()?.Trim(), "UPGRADE", StringComparison.Ordinal))
    { Console.WriteLine("Cancelled. No project content changed."); return 0; }

    await using (var attempt = new FileStream(Path.Combine(stateDirectory, "sh009-upgrade-attempt.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(attempt, new { title, originalVersion, startedUtc = DateTimeOffset.UtcNow });
    using var uploaded = await GoogleRequest(http, token, HttpMethod.Put, projectUrl + "/content", new
    {
        files = new[] { new { name = "appsscript", type = "JSON", source = manifest },
                        new { name = "Code", type = "SERVER_JS", source = HealthSource("0.0.2") } }
    }, "Upload upgraded health source", redactions);
    Console.WriteLine("PASS: revised health source uploaded.");
    using var version = await GoogleRequest(http, token, HttpMethod.Post, projectUrl + "/versions",
        new { description = "SH-009D health endpoint v2" }, "Create upgrade version", redactions);
    var versionNumber = version.RootElement.GetProperty("versionNumber").GetInt32();
    if (versionNumber <= originalVersion) throw new TestFailure("Google did not return a newer version number.");
    Console.WriteLine($"PASS: version {versionNumber} created.");

    using var updated = await GoogleRequest(http, token, HttpMethod.Put, deploymentUrl, new
    {
        deploymentConfig = new { scriptId, versionNumber, manifestFileName = "appsscript", description = "SH-009D health endpoint upgrade" }
    }, "Update existing deployment", redactions);
    if (updated.RootElement.GetProperty("deploymentId").GetString() != deploymentId ||
        updated.RootElement.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32() != versionNumber ||
        !HasSameWebEntryPoint(updated.RootElement, originalUrl))
        throw new TestFailure("Updated deployment response did not confirm identical deployment ID, URL and configuration. Inspect before retrying.");
    await using (var record = new FileStream(Path.Combine(stateDirectory, "sh009-upgrade.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(record, new { scriptId, deploymentId, originalVersion, versionNumber, publicUrl = originalUrl });
    Console.WriteLine("PASS: existing deployment updated; deployment ID and /exec URL are unchanged.");

    using var health = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, UseCookies = false })
    { Timeout = TimeSpan.FromSeconds(60) };
    using var response = await health.GetAsync(uri);
    if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != "application/json")
        throw new TestFailure("Anonymous GET did not return the expected JSON. Inspect the deployment before retrying.");
    using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    var root = json.RootElement;
    if (!root.TryGetProperty("success", out var ok) || ok.ValueKind != JsonValueKind.True ||
        !root.TryGetProperty("service", out var service) || service.GetString() != "StillHere" ||
        !root.TryGetProperty("version", out var v) || v.GetString() != "0.0.2")
        throw new TestFailure("The original endpoint did not yet return version 0.0.2. Inspect propagation before retrying.");
    Console.WriteLine("PASS: anonymous GET to the original /exec URL returned the upgraded health JSON (0.0.2).");
    Console.WriteLine("SH-009D complete. No new deployment, emails or triggers were created.");
    return 0;
}

static bool HasSameWebEntryPoint(JsonElement deployment, string originalUrl)
{
    if (!deployment.TryGetProperty("entryPoints", out var entries) || entries.ValueKind != JsonValueKind.Array) return false;
    foreach (var entry in entries.EnumerateArray())
        if (entry.TryGetProperty("entryPointType", out var type) && type.GetString() == "WEB_APP" &&
            entry.TryGetProperty("webApp", out var web) &&
            web.TryGetProperty("url", out var url) && url.GetString() == originalUrl &&
            web.TryGetProperty("entryPointConfig", out var config) &&
            config.TryGetProperty("access", out var access) && access.GetString() == "ANYONE_ANONYMOUS" &&
            config.TryGetProperty("executeAs", out var executeAs) && executeAs.GetString() == "USER_DEPLOYING") return true;
    return false;
}

static async Task<int> PrepareRuntimeConsent(HttpClient http, string token, string statePath,
    string stateDirectory, string?[] sensitive)
{
    using var local = JsonDocument.Parse(await File.ReadAllTextAsync(statePath));
    using var upgrade = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(stateDirectory, "sh009-upgrade.json")));
    var record = upgrade.RootElement;
    var scriptId = local.RootElement.GetProperty("scriptId").GetString() ?? "";
    var title = local.RootElement.GetProperty("title").GetString() ?? "";
    var publicDeploymentId = record.GetProperty("deploymentId").GetString() ?? "";
    var publicUrl = record.GetProperty("publicUrl").GetString() ?? "";
    var publicVersion = record.GetProperty("versionNumber").GetInt32();
    if (!Regex.IsMatch(scriptId, @"^[A-Za-z0-9_-]{10,200}$") || !Regex.IsMatch(publicDeploymentId, @"^[A-Za-z0-9_-]{10,200}$") ||
        title.StartsWith("StillHere-Provisioned-Test-", StringComparison.Ordinal) == false ||
        record.GetProperty("scriptId").GetString() != scriptId || !GoogleExecUrl(publicUrl, out var publicUri))
        throw new TestFailure("Local record does not match the isolated upgraded test project.");
    var projectUrl = "https://script.googleapis.com/v1/projects/" + Uri.EscapeDataString(scriptId);
    string?[] redactions = [.. sensitive, scriptId, publicDeploymentId, publicUrl];
    using var metadata = await GoogleRequest(http, token, HttpMethod.Get, projectUrl, null, "Read test project", redactions);
    if (metadata.RootElement.GetProperty("title").GetString() != title || metadata.RootElement.GetProperty("scriptId").GetString() != scriptId)
        throw new TestFailure("Google's test project metadata does not match the local record.");
    using var deployment = await GoogleRequest(http, token, HttpMethod.Get, projectUrl + "/deployments/" + Uri.EscapeDataString(publicDeploymentId), null, "Inspect current public deployment", redactions);
    if (deployment.RootElement.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32() != publicVersion ||
        !HasSameWebEntryPoint(deployment.RootElement, publicUrl))
        throw new TestFailure("The public deployment changed unexpectedly. Refusing to alter the test project.");
    using var current = await GoogleRequest(http, token, HttpMethod.Get, projectUrl + "/content", null, "Inspect HEAD source", redactions);
    var files = current.RootElement.GetProperty("files").EnumerateArray().ToArray();
    if (files.Length != 2) throw new TestFailure("Unexpected source-file count. Refusing to overwrite changes.");
    var currentSource = files.Single(f => f.GetProperty("name").GetString() == "Code" && f.GetProperty("type").GetString() == "SERVER_JS").GetProperty("source").GetString()!;
    if (currentSource.Replace("\r\n", "\n").Trim() != HealthSource("0.0.2").Replace("\r\n", "\n").Trim())
        throw new TestFailure("The original health source has been edited. Refusing to replace it.");

    Console.WriteLine("Verified the upgraded public version and untouched test source.");
    Console.WriteLine("This stages a separate, owner-only consent web app requesting permission to check email quota, identify its owner and inspect triggers.");
    Console.WriteLine("It will not send any email, install triggers or change the existing public deployment.");
    Console.Write("Type RUNTIME to proceed (anything else cancels): ");
    if (!string.Equals(Console.ReadLine()?.Trim(), "RUNTIME", StringComparison.Ordinal))
    { Console.WriteLine("Cancelled. No project content changed."); return 0; }
    await using (var attempt = new FileStream(Path.Combine(stateDirectory, "sh009-runtime-attempt.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(attempt, new { title, startedUtc = DateTimeOffset.UtcNow });

    var manifest = JsonSerializer.Serialize(new
    {
        timeZone = "Europe/London", exceptionLogging = "STACKDRIVER", runtimeVersion = "V8",
        oauthScopes = new[] { "https://www.googleapis.com/auth/script.send_mail", "https://www.googleapis.com/auth/script.scriptapp", "https://www.googleapis.com/auth/userinfo.email" },
        webapp = new { access = "MYSELF", executeAs = "USER_ACCESSING" }
    });
    var source = RuntimeProbeSource();
    using var uploaded = await GoogleRequest(http, token, HttpMethod.Put, projectUrl + "/content", new
    {
        files = new[] { new { name = "appsscript", type = "JSON", source = manifest }, new { name = "Code", type = "SERVER_JS", source } }
    }, "Upload owner-only runtime test", redactions);
    Console.WriteLine("PASS: runtime test uploaded to HEAD; public deployment has not been updated.");
    using var version = await GoogleRequest(http, token, HttpMethod.Post, projectUrl + "/versions",
        new { description = "SH-009E1 owner-only consent test" }, "Create owner-only runtime version", redactions);
    var versionNumber = version.RootElement.GetProperty("versionNumber").GetInt32();
    if (versionNumber <= publicVersion) throw new TestFailure("No newer runtime test version returned.");
    Console.WriteLine($"PASS: runtime consent version {versionNumber} created.");
    using var ownerDeployment = await GoogleRequest(http, token, HttpMethod.Post, projectUrl + "/deployments",
        new { versionNumber, manifestFileName = "appsscript", description = "SH-009E1 owner-only runtime consent" }, "Create owner-only setup deployment", redactions);
    var ownerId = ownerDeployment.RootElement.GetProperty("deploymentId").GetString() ?? "";
    string? ownerUrl = null;
    string? access = null;
    string? executeAs = null;
    if (ownerDeployment.RootElement.TryGetProperty("entryPoints", out var entries) && entries.ValueKind == JsonValueKind.Array)
        foreach (var entry in entries.EnumerateArray())
            if (entry.TryGetProperty("entryPointType", out var type) && type.GetString() == "WEB_APP" && entry.TryGetProperty("webApp", out var app))
            {
                ownerUrl = app.TryGetProperty("url", out var u) ? u.GetString() : null;
                if (app.TryGetProperty("entryPointConfig", out var config))
                { access = config.TryGetProperty("access", out var a) ? a.GetString() : null; executeAs = config.TryGetProperty("executeAs", out var e) ? e.GetString() : null; }
                break;
            }
    await using (var entryFile = new FileStream(Path.Combine(stateDirectory, "sh009-runtime.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(entryFile, new { scriptId, ownerDeploymentId = ownerId, ownerUrl, versionNumber, access, executeAs, publicDeploymentId, publicUrl, publicVersion });
    if (string.IsNullOrEmpty(ownerId) || ownerId == publicDeploymentId || ownerUrl == publicUrl || access != "MYSELF" || executeAs != "USER_ACCESSING" || !GoogleExecUrl(ownerUrl, out var ownerUri))
        throw new TestFailure("Owner-only deployment configuration was not confirmed. Do not open it; inspect Google deployment details.");
    Console.WriteLine("PASS: Google confirms separate owner-only setup deployment, executing as the accessing owner.");

    using var anonymous = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(60) };
    using var privateCheck = await anonymous.GetAsync(ownerUri);
    if (privateCheck.IsSuccessStatusCode && privateCheck.Content.Headers.ContentType?.MediaType == "application/json")
        throw new TestFailure("Owner-only endpoint unexpectedly returned JSON to an anonymous caller. Inspect permissions before using it.");
    Console.WriteLine("PASS: owner-only consent endpoint did not return JSON to an anonymous request.");
    using var publicCheck = await anonymous.GetAsync(publicUri);
    if (!publicCheck.IsSuccessStatusCode || publicCheck.Content.Headers.ContentType?.MediaType != "application/json")
        throw new TestFailure("Existing public health endpoint did not return JSON. Inspect before proceeding.");
    using var publicJson = JsonDocument.Parse(await publicCheck.Content.ReadAsStringAsync());
    if (!publicJson.RootElement.TryGetProperty("version", out var v) || v.GetString() != "0.0.2")
        throw new TestFailure("Existing public endpoint no longer reports version 0.0.2. Inspect before proceeding.");
    Console.WriteLine("PASS: original public /exec deployment still returns version 0.0.2.");
    Console.WriteLine("Opening the owner-only setup page. If Google asks, consent to the separate Apps Script runtime permissions. No email or trigger will be created.");
    Process.Start(new ProcessStartInfo(ownerUri.AbsoluteUri) { UseShellExecute = true });
    Console.WriteLine("Report the status shown in the browser, without posting its address bar or any credentials.");
    return 0;
}

static string RuntimeProbeSource() => """
    function doGet() {
      var ownerAvailable = Boolean(Session.getEffectiveUser().getEmail());
      var quota = MailApp.getRemainingDailyQuota();
      var triggerCount = ScriptApp.getProjectTriggers().length;
      return ContentService.createTextOutput(JSON.stringify({
        success: ownerAvailable, stage: 'SH-009E1', ownerIdentityAvailable: ownerAvailable,
        mailQuotaAvailable: quota > 0, triggerAccess: true, existingTriggers: triggerCount
      })).setMimeType(ContentService.MimeType.JSON);
    }
    """;

static async Task<int> PrepareOwnerTimer(HttpClient http, string token, string statePath, string stateDirectory, string?[] sensitive)
{
    using var local = JsonDocument.Parse(await File.ReadAllTextAsync(statePath));
    using var runtime = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(stateDirectory, "sh009-runtime.json")));
    var r = runtime.RootElement;
    var scriptId = local.RootElement.GetProperty("scriptId").GetString() ?? "";
    var title = local.RootElement.GetProperty("title").GetString() ?? "";
    var ownerId = r.GetProperty("ownerDeploymentId").GetString() ?? "";
    var ownerUrl = r.GetProperty("ownerUrl").GetString() ?? "";
    var ownerVersion = r.GetProperty("versionNumber").GetInt32();
    var publicId = r.GetProperty("publicDeploymentId").GetString() ?? "";
    var publicUrl = r.GetProperty("publicUrl").GetString() ?? "";
    var publicVersion = r.GetProperty("publicVersion").GetInt32();
    if (!Regex.IsMatch(scriptId, @"^[A-Za-z0-9_-]{10,200}$") || !Regex.IsMatch(ownerId, @"^[A-Za-z0-9_-]{10,200}$") ||
        !Regex.IsMatch(publicId, @"^[A-Za-z0-9_-]{10,200}$") || ownerId == publicId || ownerUrl == publicUrl ||
        !title.StartsWith("StillHere-Provisioned-Test-", StringComparison.Ordinal) || r.GetProperty("scriptId").GetString() != scriptId ||
        !GoogleExecUrl(ownerUrl, out var ownerUri) || !GoogleExecUrl(publicUrl, out var publicUri) ||
        r.GetProperty("access").GetString() != "MYSELF" || r.GetProperty("executeAs").GetString() != "USER_ACCESSING")
        throw new TestFailure("Local records do not identify the expected isolated private/public deployments.");
    var projectUrl = "https://script.googleapis.com/v1/projects/" + Uri.EscapeDataString(scriptId);
    var ownerDeploymentUrl = projectUrl + "/deployments/" + Uri.EscapeDataString(ownerId);
    string?[] redactions = [.. sensitive, scriptId, ownerId, ownerUrl, publicId, publicUrl];
    using var metadata = await GoogleRequest(http, token, HttpMethod.Get, projectUrl, null, "Read test project", redactions);
    if (metadata.RootElement.GetProperty("title").GetString() != title || metadata.RootElement.GetProperty("scriptId").GetString() != scriptId)
        throw new TestFailure("Google project metadata does not match the local record.");
    using var owner = await GoogleRequest(http, token, HttpMethod.Get, ownerDeploymentUrl, null, "Inspect private setup deployment", redactions);
    if (owner.RootElement.GetProperty("deploymentId").GetString() != ownerId ||
        owner.RootElement.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32() != ownerVersion ||
        !MatchesEntryPoint(owner.RootElement, ownerUrl, "MYSELF", "USER_ACCESSING"))
        throw new TestFailure("The private setup deployment changed. Refusing to update it.");
    using var published = await GoogleRequest(http, token, HttpMethod.Get, projectUrl + "/deployments/" + Uri.EscapeDataString(publicId), null, "Inspect public health deployment", redactions);
    if (published.RootElement.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32() != publicVersion ||
        !HasSameWebEntryPoint(published.RootElement, publicUrl))
        throw new TestFailure("The public health deployment changed. Refusing to update the test project.");
    using var current = await GoogleRequest(http, token, HttpMethod.Get, projectUrl + "/content", null, "Inspect runtime consent source", redactions);
    var files = current.RootElement.GetProperty("files").EnumerateArray().ToArray();
    if (files.Length != 2) throw new TestFailure("Unexpected source-file count. Refusing to overwrite changes.");
    var oldSource = files.Single(f => f.GetProperty("name").GetString() == "Code" && f.GetProperty("type").GetString() == "SERVER_JS").GetProperty("source").GetString()!;
    var manifest = files.Single(f => f.GetProperty("name").GetString() == "appsscript" && f.GetProperty("type").GetString() == "JSON").GetProperty("source").GetString()!;
    if (oldSource.Replace("\r\n", "\n").Trim() != RuntimeProbeSource().Replace("\r\n", "\n").Trim())
        throw new TestFailure("Runtime consent source has been edited. Refusing to overwrite it.");
    using var manifestDoc = JsonDocument.Parse(manifest);
    var web = manifestDoc.RootElement.GetProperty("webapp");
    if (web.GetProperty("access").GetString() != "MYSELF" || web.GetProperty("executeAs").GetString() != "USER_ACCESSING")
        throw new TestFailure("Private manifest configuration changed.");
    Console.WriteLine("Verified isolated project, exact runtime probe, and both deployments.");
    Console.WriteLine("This adds an owner-only page with an explicit button to schedule ONE test email to the owner after at least 60 seconds. It does not send or schedule anything by itself.");
    Console.Write("Type TIMER to deploy the owner-only page (anything else cancels): ");
    if (!string.Equals(Console.ReadLine()?.Trim(), "TIMER", StringComparison.Ordinal))
    { Console.WriteLine("Cancelled. No changes made."); return 0; }
    await using (var attempt = new FileStream(Path.Combine(stateDirectory, "sh009-timer-attempt.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(attempt, new { title, startedUtc = DateTimeOffset.UtcNow });

    using var uploaded = await GoogleRequest(http, token, HttpMethod.Put, projectUrl + "/content", new
    {
        files = new[] { new { name = "appsscript", type = "JSON", source = manifest },
                        new { name = "Code", type = "SERVER_JS", source = OwnerTimerAssets.Source },
                        new { name = "Setup", type = "HTML", source = OwnerTimerAssets.Html } }
    }, "Upload owner-only timer test", redactions);
    Console.WriteLine("PASS: owner-only page and one-off trigger handler uploaded to HEAD.");
    using var version = await GoogleRequest(http, token, HttpMethod.Post, projectUrl + "/versions",
        new { description = "SH-009E2 owner-only one-off test" }, "Create timer test version", redactions);
    var versionNumber = version.RootElement.GetProperty("versionNumber").GetInt32();
    using var updated = await GoogleRequest(http, token, HttpMethod.Put, ownerDeploymentUrl, new
    {
        deploymentConfig = new { scriptId, versionNumber, manifestFileName = "appsscript", description = "SH-009E2 private one-off timer test" }
    }, "Update private setup deployment", redactions);
    if (updated.RootElement.GetProperty("deploymentId").GetString() != ownerId ||
        updated.RootElement.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32() != versionNumber ||
        !MatchesEntryPoint(updated.RootElement, ownerUrl, "MYSELF", "USER_ACCESSING"))
        throw new TestFailure("Private deployment update did not confirm the original owner-only URL and access. Inspect before proceeding.");
    await using (var tr = new FileStream(Path.Combine(stateDirectory, "sh009-timer.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(tr, new { scriptId, ownerDeploymentId = ownerId, ownerUrl, versionNumber, publicDeploymentId = publicId, publicUrl, publicVersion });
    Console.WriteLine($"PASS: private owner-only deployment upgraded to version {versionNumber}, same URL and permissions.");
    using var anonymous = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(60) };
    using var publicCheck = await anonymous.GetAsync(publicUri);
    if (!publicCheck.IsSuccessStatusCode || publicCheck.Content.Headers.ContentType?.MediaType != "application/json")
        throw new TestFailure("Existing public endpoint did not return JSON. Inspect before proceeding.");
    using var publicJson = JsonDocument.Parse(await publicCheck.Content.ReadAsStringAsync());
    if (!publicJson.RootElement.TryGetProperty("version", out var v) || v.GetString() != "0.0.2")
        throw new TestFailure("Existing public endpoint no longer returns 0.0.2.");
    Console.WriteLine("PASS: original public health endpoint remains unchanged.");
    Console.WriteLine("Opening the private setup page. Click Schedule one test email only when ready. Wait for delivery and check the test status. No other recipient is possible.");
    Process.Start(new ProcessStartInfo(ownerUri.AbsoluteUri) { UseShellExecute = true });
    return 0;
}

static bool MatchesEntryPoint(JsonElement deployment, string expectedUrl, string expectedAccess, string expectedExecuteAs)
{
    if (!deployment.TryGetProperty("entryPoints", out var entries) || entries.ValueKind != JsonValueKind.Array) return false;
    foreach (var entry in entries.EnumerateArray())
        if (entry.TryGetProperty("entryPointType", out var type) && type.GetString() == "WEB_APP" &&
            entry.TryGetProperty("webApp", out var web) && web.TryGetProperty("url", out var url) && url.GetString() == expectedUrl &&
            web.TryGetProperty("entryPointConfig", out var config) && config.TryGetProperty("access", out var a) && a.GetString() == expectedAccess &&
            config.TryGetProperty("executeAs", out var e) && e.GetString() == expectedExecuteAs) return true;
    return false;
}

static async Task<int> TestSecurePairing(HttpClient http, string token, string statePath, string stateDirectory, string?[] sensitive)
{
    using var local = JsonDocument.Parse(await File.ReadAllTextAsync(statePath));
    using var timer = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(stateDirectory, "sh009-timer.json")));
    var t = timer.RootElement;
    var scriptId = local.RootElement.GetProperty("scriptId").GetString() ?? "";
    var title = local.RootElement.GetProperty("title").GetString() ?? "";
    var ownerId = t.GetProperty("ownerDeploymentId").GetString() ?? "";
    var ownerUrl = t.GetProperty("ownerUrl").GetString() ?? "";
    var ownerVersion = t.GetProperty("versionNumber").GetInt32();
    var publicId = t.GetProperty("publicDeploymentId").GetString() ?? "";
    var publicUrl = t.GetProperty("publicUrl").GetString() ?? "";
    var publicVersion = t.GetProperty("publicVersion").GetInt32();
    if (!OperatingSystem.IsWindows()) throw new TestFailure("This trial uses Windows DPAPI for the local pairing key.");
    if (!Regex.IsMatch(scriptId, @"^[A-Za-z0-9_-]{10,200}$") || !Regex.IsMatch(ownerId, @"^[A-Za-z0-9_-]{10,200}$") ||
        !Regex.IsMatch(publicId, @"^[A-Za-z0-9_-]{10,200}$") || ownerId == publicId || ownerUrl == publicUrl ||
        !title.StartsWith("StillHere-Provisioned-Test-", StringComparison.Ordinal) || t.GetProperty("scriptId").GetString() != scriptId ||
        !GoogleExecUrl(ownerUrl, out var ownerUri) || !GoogleExecUrl(publicUrl, out var publicUri))
        throw new TestFailure("Local records do not identify the expected isolated deployments.");
    var projectUrl = "https://script.googleapis.com/v1/projects/" + Uri.EscapeDataString(scriptId);
    var ownerDeploymentUrl = projectUrl + "/deployments/" + Uri.EscapeDataString(ownerId);
    var publicDeploymentUrl = projectUrl + "/deployments/" + Uri.EscapeDataString(publicId);
    string?[] redactions = [.. sensitive, scriptId, ownerId, ownerUrl, publicId, publicUrl];
    using var metadata = await GoogleRequest(http, token, HttpMethod.Get, projectUrl, null, "Read test project", redactions);
    if (metadata.RootElement.GetProperty("title").GetString() != title || metadata.RootElement.GetProperty("scriptId").GetString() != scriptId)
        throw new TestFailure("Google project metadata does not match the local record.");
    using var owner = await GoogleRequest(http, token, HttpMethod.Get, ownerDeploymentUrl, null, "Inspect private timer deployment", redactions);
    if (owner.RootElement.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32() != ownerVersion ||
        !MatchesEntryPoint(owner.RootElement, ownerUrl, "MYSELF", "USER_ACCESSING"))
        throw new TestFailure("Private setup deployment changed. Refusing to proceed.");
    using var published = await GoogleRequest(http, token, HttpMethod.Get, publicDeploymentUrl, null, "Inspect public health deployment", redactions);
    if (published.RootElement.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32() != publicVersion ||
        !HasSameWebEntryPoint(published.RootElement, publicUrl))
        throw new TestFailure("Public deployment changed. Refusing to proceed.");
    using var current = await GoogleRequest(http, token, HttpMethod.Get, projectUrl + "/content", null, "Inspect timer test HEAD", redactions);
    var files = current.RootElement.GetProperty("files").EnumerateArray().ToArray();
    if (files.Length != 3) throw new TestFailure("Unexpected source-file count. Refusing to overwrite changes.");
    string FileSource(string name, string kind) => files.Single(f => f.GetProperty("name").GetString() == name && f.GetProperty("type").GetString() == kind).GetProperty("source").GetString()!;
    static string Normalise(string s) => s.Replace("\r\n", "\n").Trim();
    if (Normalise(FileSource("Code", "SERVER_JS")) != Normalise(OwnerTimerAssets.Source) ||
        Normalise(FileSource("Setup", "HTML")) != Normalise(OwnerTimerAssets.Html))
        throw new TestFailure("Timer test source has changed. Refusing to overwrite it.");
    var ownerManifest = FileSource("appsscript", "JSON");
    using var manifestDoc = JsonDocument.Parse(ownerManifest);
    var privateWeb = manifestDoc.RootElement.GetProperty("webapp");
    if (privateWeb.GetProperty("access").GetString() != "MYSELF" || privateWeb.GetProperty("executeAs").GetString() != "USER_ACCESSING")
        throw new TestFailure("Private setup manifest configuration changed.");

    Console.WriteLine("Verified the exact timer assets and both recorded deployments.");
    Console.WriteLine("The next private page will verify the completed timer and let you generate a one-time 256-bit pairing key in your browser. It will be stored in Script Properties and copied into this app without echoing it.");
    Console.WriteLine("After pairing, the public deployment will accept only a harmless, HMAC-authenticated ping. No messages, email or triggers are activated.");
    Console.Write("Type PAIR to proceed (anything else cancels): ");
    if (!string.Equals(Console.ReadLine()?.Trim(), "PAIR", StringComparison.Ordinal))
    { Console.WriteLine("Cancelled. No project content changed."); return 0; }
    await using (var attempt = new FileStream(Path.Combine(stateDirectory, "sh009-pair-attempt.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(attempt, new { title, startedUtc = DateTimeOffset.UtcNow });

    // Preserve the same private setup manifest/scopes. New source does not contain a key.
    using var privateUpload = await GoogleRequest(http, token, HttpMethod.Put, projectUrl + "/content", new
    {
        files = new[] { new { name = "appsscript", type = "JSON", source = ownerManifest },
                        new { name = "Code", type = "SERVER_JS", source = PairingAssets.OwnerSource },
                        new { name = "Setup", type = "HTML", source = PairingAssets.OwnerHtml } }
    }, "Upload owner-only key pairing page", redactions);
    using var privateVersion = await GoogleRequest(http, token, HttpMethod.Post, projectUrl + "/versions", new { description = "SH-009E3 owner-only pairing" }, "Create pairing version", redactions);
    var pairingVersion = privateVersion.RootElement.GetProperty("versionNumber").GetInt32();
    using var privateUpdated = await GoogleRequest(http, token, HttpMethod.Put, ownerDeploymentUrl, new
    {
        deploymentConfig = new { scriptId, versionNumber = pairingVersion, manifestFileName = "appsscript", description = "SH-009E3 private pairing" }
    }, "Update owner-only setup deployment", redactions);
    if (privateUpdated.RootElement.GetProperty("deploymentId").GetString() != ownerId ||
        privateUpdated.RootElement.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32() != pairingVersion ||
        !MatchesEntryPoint(privateUpdated.RootElement, ownerUrl, "MYSELF", "USER_ACCESSING"))
        throw new TestFailure("Private pairing deployment did not preserve the owner-only URL and access.");
    await using (var ownerRecord = new FileStream(Path.Combine(stateDirectory, "sh009-pair-owner.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(ownerRecord, new { scriptId, ownerDeploymentId = ownerId, ownerUrl, versionNumber = pairingVersion });
    Console.WriteLine("PASS: private pairing page deployed, still owner-only and using the same URL.");
    Console.WriteLine("In the browser: confirm READY, click Generate pairing key, then select and copy the displayed key. Do not screenshot or paste it into chat.");
    Process.Start(new ProcessStartInfo(ownerUri.AbsoluteUri) { UseShellExecute = true });
    Console.WriteLine("Return here and paste the key, then press Enter. Characters are hidden (no echo). Press Escape to cancel.");
    var secret = ReadHiddenKey();
    if (secret is null) throw new TestFailure("Pairing entry cancelled. Private pairing page may have stored a key; inspect before retrying.");
    byte[] raw;
    try { raw = Convert.FromBase64String(secret); }
    catch (FormatException) { throw new TestFailure("Pairing key must be standard Base64; input was not valid."); }
    if (raw.Length != 32 || Convert.ToBase64String(raw) != secret)
        throw new TestFailure("Pairing key must represent exactly 32 random bytes in canonical Base64.");
    CryptographicOperations.ZeroMemory(raw);
    // Keep a DPAPI-protected local recovery copy before changing the public deployment.
    var keyBytes = Encoding.UTF8.GetBytes(secret);
    try
    {
        var protectedKey = WindowsDpapi.Protect(keyBytes);
        await using var keyFile = new FileStream(Path.Combine(stateDirectory, "sh009-pair-key.dpapi"), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await keyFile.WriteAsync(protectedKey);
    }
    finally { CryptographicOperations.ZeroMemory(keyBytes); }
    Console.WriteLine("PASS: pairing key captured without echo and locally protected for this Windows user.");
    redactions = [.. redactions, secret];

    // Public snapshot has no owner-only setup UI, MailApp, or trigger-management functions.
    var publicManifest = JsonSerializer.Serialize(new { timeZone = "Europe/London", exceptionLogging = "STACKDRIVER", runtimeVersion = "V8", webapp = new { access = "ANYONE_ANONYMOUS", executeAs = "USER_DEPLOYING" } });
    using var publicUpload = await GoogleRequest(http, token, HttpMethod.Put, projectUrl + "/content", new
    {
        files = new[] { new { name = "appsscript", type = "JSON", source = publicManifest },
                        new { name = "Code", type = "SERVER_JS", source = PairingAssets.PublicSource } }
    }, "Upload public authenticated-ping code", redactions);
    using var newVersion = await GoogleRequest(http, token, HttpMethod.Post, projectUrl + "/versions", new { description = "SH-009E3 authenticated ping" }, "Create authenticated-ping version", redactions);
    var versionNumber = newVersion.RootElement.GetProperty("versionNumber").GetInt32();
    using var updated = await GoogleRequest(http, token, HttpMethod.Put, publicDeploymentUrl, new
    {
        deploymentConfig = new { scriptId, versionNumber, manifestFileName = "appsscript", description = "SH-009E3 public authenticated ping" }
    }, "Update public deployment", redactions);
    if (updated.RootElement.GetProperty("deploymentId").GetString() != publicId ||
        updated.RootElement.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32() != versionNumber ||
        !HasSameWebEntryPoint(updated.RootElement, publicUrl))
        throw new TestFailure("Public deployment did not confirm the same ID, URL and configuration.");
    await using (var pairRecord = new FileStream(Path.Combine(stateDirectory, "sh009-pair.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(pairRecord, new { scriptId, ownerDeploymentId = ownerId, ownerUrl, ownerVersion = pairingVersion, publicDeploymentId = publicId, publicUrl, publicVersion = versionNumber });
    Console.WriteLine("PASS: authenticated ping code deployed to original public URL; private pairing page remains separate.");

    using var anonymous = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(60) };
    const string operation = "ping";
    const string payload = "{}";
    var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
    var canonical = operation + "\n" + timestamp.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" + nonce + "\n" + payload;
    var signature = Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(canonical)));
    var signed = new { operation, timestamp, nonce, payload, signature };
    if (!await PingResult(anonymous, publicUri, signed)) throw new TestFailure("Valid authenticated ping was rejected. Do not repeat provisioning; inspect the paired deployment.");
    Console.WriteLine("PASS: valid HMAC ping accepted without Google credentials.");
    if (await PingResult(anonymous, publicUri, signed)) throw new TestFailure("Identical replay was incorrectly accepted.");
    Console.WriteLine("PASS: identical replay rejected.");
    if (await PingResult(anonymous, publicUri, new { operation, timestamp, nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(), payload = "{\"changed\":true}", signature }))
        throw new TestFailure("Tampered payload and nonce were incorrectly accepted.");
    Console.WriteLine("PASS: tampered payload/nonce rejected.");
    if (await PingResult(anonymous, publicUri, new { operation })) throw new TestFailure("Unauthenticated ping was incorrectly accepted.");
    Console.WriteLine("PASS: missing authentication rejected.");
    Console.WriteLine("SH-009E3 complete: one-time owner pairing and basic authenticated access proven.");
    return 0;
}

static async Task<int> PreparePrivateStorage(HttpClient http, string token, string statePath, string stateDirectory, string?[] sensitive, bool attachment = false, bool mailAttachment = false)
{
    using var local = JsonDocument.Parse(await File.ReadAllTextAsync(statePath));
    using var pair = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(stateDirectory, mailAttachment ? "sh011b-device-diagnostic.json" : attachment ? "sh010-storage.json" : "sh009-pair.json")));
    var r = pair.RootElement;
    var scriptId = local.RootElement.GetProperty("scriptId").GetString() ?? "";
    var title = local.RootElement.GetProperty("title").GetString() ?? "";
    var ownerId = r.GetProperty("ownerDeploymentId").GetString() ?? "";
    var ownerUrl = r.GetProperty("ownerUrl").GetString() ?? "";
    var ownerVersion = r.GetProperty("ownerVersion").GetInt32();
    var publicId = r.GetProperty("publicDeploymentId").GetString() ?? "";
    var publicUrl = r.GetProperty("publicUrl").GetString() ?? "";
    var publicVersion = r.GetProperty("publicVersion").GetInt32();
    if (!Regex.IsMatch(scriptId, @"^[A-Za-z0-9_-]{10,200}$") || !Regex.IsMatch(ownerId, @"^[A-Za-z0-9_-]{10,200}$") ||
        !Regex.IsMatch(publicId, @"^[A-Za-z0-9_-]{10,200}$") || ownerId == publicId || ownerUrl == publicUrl ||
        !title.StartsWith("StillHere-Provisioned-Test-", StringComparison.Ordinal) || r.GetProperty("scriptId").GetString() != scriptId ||
        !GoogleExecUrl(ownerUrl, out var ownerUri) || !GoogleExecUrl(publicUrl, out var publicUri))
        throw new TestFailure("Local records do not identify the expected isolated test project and deployments.");
    var projectUrl = "https://script.googleapis.com/v1/projects/" + Uri.EscapeDataString(scriptId);
    var ownerDeploymentUrl = projectUrl + "/deployments/" + Uri.EscapeDataString(ownerId);
    var publicDeploymentUrl = projectUrl + "/deployments/" + Uri.EscapeDataString(publicId);
    string?[] redactions = [.. sensitive, scriptId, ownerId, ownerUrl, publicId, publicUrl];
    using var metadata = await GoogleRequest(http, token, HttpMethod.Get, projectUrl, null, "Read test project", redactions);
    if (metadata.RootElement.GetProperty("title").GetString() != title || metadata.RootElement.GetProperty("scriptId").GetString() != scriptId)
        throw new TestFailure("Google project metadata does not match the local record.");
    using var owner = await GoogleRequest(http, token, HttpMethod.Get, ownerDeploymentUrl, null, "Inspect private deployment", redactions);
    if (owner.RootElement.GetProperty("deploymentId").GetString() != ownerId ||
        owner.RootElement.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32() != ownerVersion ||
        !MatchesEntryPoint(owner.RootElement, ownerUrl, "MYSELF", "USER_ACCESSING"))
        throw new TestFailure("Private setup deployment changed. Refusing to proceed.");
    async Task VerifyPublic()
    {
        using var published = await GoogleRequest(http, token, HttpMethod.Get, publicDeploymentUrl, null, "Inspect public ping deployment", redactions);
        if (published.RootElement.GetProperty("deploymentId").GetString() != publicId ||
            published.RootElement.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32() != publicVersion ||
            !MatchesEntryPoint(published.RootElement, publicUrl, "ANYONE_ANONYMOUS", "USER_DEPLOYING"))
            throw new TestFailure("Public deployment changed. Stop and inspect the test project.");
        using var anon = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(60) };
        using var response = await anon.GetAsync(mailAttachment ? new Uri(publicUri.AbsoluteUri + "?check=" + RandomNumberGenerator.GetHexString(16)) : publicUri);
        if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != "application/json")
            throw new TestFailure("Public ping endpoint health check did not return JSON.");
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        if (!result.RootElement.TryGetProperty("version", out var v) || v.GetString() != (mailAttachment ? "0.0.4-diagnostic" : "0.0.3"))
            throw new TestFailure("Existing public endpoint does not return the expected health version.");
    }
    await VerifyPublic();
    using var current = await GoogleRequest(http, token, HttpMethod.Get, projectUrl + "/content", null, "Inspect authenticated-ping HEAD", redactions);
    var files = current.RootElement.GetProperty("files").EnumerateArray().ToArray();
    if (files.Length != (attachment ? 3 : 2)) throw new TestFailure("Unexpected source-file count. Refusing to overwrite changes.");
    string FileSource(string name, string kind) => files.Single(f => f.GetProperty("name").GetString() == name && f.GetProperty("type").GetString() == kind).GetProperty("source").GetString()!;
    if (FileSource("Code", "SERVER_JS").Replace("\r\n", "\n").Trim() != (mailAttachment ? DeviceAttachmentAssets.DiagnosticSource : attachment ? StorageAssets.Source : PairingAssets.PublicSource).Replace("\r\n", "\n").Trim())
        throw new TestFailure("Expected test source changed. Refusing to overwrite it.");
    using var headManifest = JsonDocument.Parse(FileSource("appsscript", "JSON"));
    var web = headManifest.RootElement.GetProperty("webapp");
    if (web.GetProperty("access").GetString() != (attachment ? "MYSELF" : "ANYONE_ANONYMOUS") ||
        web.GetProperty("executeAs").GetString() != (attachment ? "USER_ACCESSING" : "USER_DEPLOYING"))
        throw new TestFailure("Unexpected HEAD manifest configuration.");
    if (attachment)
    {
        if (FileSource("Setup", "HTML").Replace("\r\n", "\n").Trim() != StorageAssets.Html.Replace("\r\n", "\n").Trim())
            throw new TestFailure("SH-010 private HTML changed. Refusing to overwrite it.");
        // Compare the parsed manifest with the exact known scope/service configuration, independent of formatting.
        if (!JsonElement.DeepEquals(headManifest.RootElement, JsonDocument.Parse(StorageAssets.Manifest).RootElement))
            throw new TestFailure("SH-010 manifest has changed. Inspect before proceeding.");
        Console.WriteLine("Verifying saved-device authentication before changing the private deployment:");
        await PingSavedDevice(stateDirectory);
    }
    if (mailAttachment)
    {
        using var expected = JsonDocument.Parse(DeviceAttachmentAssets.Manifest);
        if (!JsonElement.DeepEquals(headManifest.RootElement, expected.RootElement)) throw new TestFailure("Diagnostic manifest changed. Refusing to overwrite it.");
        Console.WriteLine("Verifying completed signed device test before changing the private deployment:");
        await DeviceAttachmentClient.Run(stateDirectory, true, "PASS");
    }
    var stage = mailAttachment ? "SH-012" : attachment ? "SH-011A" : "SH-010";
    var prefix = mailAttachment ? "sh012-mail" : attachment ? "sh011-attachment" : "sh010-storage";
    var confirmation = mailAttachment ? "ATTACHMENTMAIL" : attachment ? "ATTACHMENT" : "STORAGE";
    Console.WriteLine("Verified the isolated project, exact previous source and both deployments.");
    Console.WriteLine(mailAttachment ? "This stages one explicitly scheduled, owner-addressed test email with the original dummy text file from Drive. No real recipients, recurring monitoring, or automatic send on deployment." : attachment
        ? "This updates only the current private setup page. A fixed 256-byte dummy attachment can be uploaded, retrieved, compared and moved to the bin. Google may request permission to fetch the file contents from its Drive API. No real file, email or trigger is involved."
        : "This updates only the existing owner-only setup page. It requests per-file Drive access, not access to your entire Drive. One private folder and dummy file can be created after an explicit click.");
    Console.Write($"Type {confirmation} to deploy the private test page (anything else cancels): ");
    if (!string.Equals(Console.ReadLine()?.Trim(), confirmation, StringComparison.Ordinal))
    { Console.WriteLine("Cancelled. No project content changed."); return 0; }
    await using (var attempt = new FileStream(Path.Combine(stateDirectory, prefix + "-attempt.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(attempt, new { title, startedUtc = DateTimeOffset.UtcNow });
    using var uploaded = await GoogleRequest(http, token, HttpMethod.Put, projectUrl + "/content", new
    {
        files = new[] { new { name = "appsscript", type = "JSON", source = mailAttachment ? MailAttachmentAssets.Manifest : attachment ? AttachmentAssets.Manifest : StorageAssets.Manifest },
                        new { name = "Code", type = "SERVER_JS", source = mailAttachment ? MailAttachmentAssets.Source : attachment ? AttachmentAssets.Source : StorageAssets.Source },
                        new { name = "Setup", type = "HTML", source = mailAttachment ? MailAttachmentAssets.Html : attachment ? AttachmentAssets.Html : StorageAssets.Html } }
    }, "Upload owner-only Drive test", redactions);
    Console.WriteLine("PASS: private Drive test uploaded to HEAD.");
    using var version = await GoogleRequest(http, token, HttpMethod.Post, projectUrl + "/versions", new { description = stage + " private Drive test" }, "Create storage test version", redactions);
    var versionNumber = version.RootElement.GetProperty("versionNumber").GetInt32();
    using var updated = await GoogleRequest(http, token, HttpMethod.Put, ownerDeploymentUrl, new
    {
        deploymentConfig = new { scriptId, versionNumber, manifestFileName = "appsscript", description = stage + " owner-only Drive test" }
    }, "Update private setup deployment", redactions);
    if (updated.RootElement.GetProperty("deploymentId").GetString() != ownerId ||
        updated.RootElement.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32() != versionNumber ||
        !MatchesEntryPoint(updated.RootElement, ownerUrl, "MYSELF", "USER_ACCESSING"))
        throw new TestFailure("Storage deployment did not preserve the original private URL and access.");
    Console.WriteLine($"PASS: owner-only Drive test deployed as version {versionNumber}, same URL and owner-only access.");
    await VerifyPublic();
    Console.WriteLine("PASS: public ping deployment and anonymous health version are unchanged.");
    await using (var record = new FileStream(Path.Combine(stateDirectory, prefix + ".json"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(record, new { scriptId, ownerDeploymentId = ownerId, ownerUrl, ownerVersion = versionNumber, publicDeploymentId = publicId, publicUrl, publicVersion });
    if (mailAttachment)
    {
        await DeviceAttachmentClient.Run(stateDirectory, true, "PASS");
        Console.WriteLine("Opening private attachment-mail page. Review runtime consent if prompted, then only schedule the explicit dummy test. Do not modify HEAD while the trigger is pending.");
    }
    else if (attachment)
    {
        Console.WriteLine("Verifying saved-device authentication after updating the private deployment:");
        await PingSavedDevice(stateDirectory);
        Console.WriteLine("Opening private attachment page. Review runtime consent if requested, then use the on-page buttons. Report status JSON without any URLs or account details.");
    }
    else Console.WriteLine("Opening private storage page. Review Google consent for per-file Drive access if requested. Click Create test storage only after READY. Report the status JSON, not the page URL or account details.");
    Process.Start(new ProcessStartInfo(ownerUri.AbsoluteUri) { UseShellExecute = true });
    return 0;
}

static async Task<int> DeployDeviceAttachments(HttpClient http, string token, string statePath, string stateDirectory, string?[] sensitive, bool diagnostic = false, bool drafts = false, bool recipients = false)
{
    using var local = JsonDocument.Parse(await File.ReadAllTextAsync(statePath));
    using var prior = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(stateDirectory, recipients ? "sh013-drafts.json" : drafts ? "sh012-mail.json" : diagnostic ? "sh011b-device.json" : "sh011-attachment.json")));
    var r = prior.RootElement;
    var scriptId = local.RootElement.GetProperty("scriptId").GetString() ?? "";
    var title = local.RootElement.GetProperty("title").GetString() ?? "";
    var ownerId = r.GetProperty("ownerDeploymentId").GetString() ?? "";
    var ownerUrl = r.GetProperty("ownerUrl").GetString() ?? "";
    var ownerVersion = r.GetProperty("ownerVersion").GetInt32();
    var publicId = r.GetProperty("publicDeploymentId").GetString() ?? "";
    var publicUrl = r.GetProperty("publicUrl").GetString() ?? "";
    var publicVersion = r.GetProperty("publicVersion").GetInt32();
    if (!Regex.IsMatch(scriptId, @"^[A-Za-z0-9_-]{10,200}$") || !Regex.IsMatch(ownerId, @"^[A-Za-z0-9_-]{10,200}$") ||
        !Regex.IsMatch(publicId, @"^[A-Za-z0-9_-]{10,200}$") || ownerId == publicId || ownerUrl == publicUrl ||
        !title.StartsWith("StillHere-Provisioned-Test-", StringComparison.Ordinal) || r.GetProperty("scriptId").GetString() != scriptId ||
        !GoogleExecUrl(ownerUrl, out _) || !GoogleExecUrl(publicUrl, out var publicUri))
        throw new TestFailure("Local records do not identify the expected isolated test project and deployments.");
    var projectUrl = "https://script.googleapis.com/v1/projects/" + Uri.EscapeDataString(scriptId);
    var ownerDeploymentUrl = projectUrl + "/deployments/" + Uri.EscapeDataString(ownerId);
    var publicDeploymentUrl = projectUrl + "/deployments/" + Uri.EscapeDataString(publicId);
    string?[] redactions = [.. sensitive, scriptId, ownerId, ownerUrl, publicId, publicUrl];
    using var metadata = await GoogleRequest(http, token, HttpMethod.Get, projectUrl, null, "Read test project", redactions);
    if (metadata.RootElement.GetProperty("title").GetString() != title || metadata.RootElement.GetProperty("scriptId").GetString() != scriptId)
        throw new TestFailure("Google project metadata does not match the local record.");
    async Task VerifyDeployment(string endpoint, string id, string url, int version, string access, string execution)
    {
        using var d = await GoogleRequest(http, token, HttpMethod.Get, endpoint, null, "Inspect existing deployment", redactions);
        if (d.RootElement.GetProperty("deploymentId").GetString() != id ||
            d.RootElement.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32() != version ||
            !MatchesEntryPoint(d.RootElement, url, access, execution))
            throw new TestFailure("Deployment changed. Refusing to proceed.");
    }
    await VerifyDeployment(ownerDeploymentUrl, ownerId, ownerUrl, ownerVersion, "MYSELF", "USER_ACCESSING");
    await VerifyDeployment(publicDeploymentUrl, publicId, publicUrl, publicVersion, "ANYONE_ANONYMOUS", "USER_DEPLOYING");
    using var current = await GoogleRequest(http, token, HttpMethod.Get, projectUrl + "/content", null, "Inspect SH-011A HEAD", redactions);
    var files = current.RootElement.GetProperty("files").EnumerateArray().ToArray();
    if (files.Length != (diagnostic || recipients ? 2 : 3)) throw new TestFailure("Unexpected source-file count. Refusing to overwrite changes.");
    string FileSource(string name, string kind) => files.Single(f => f.GetProperty("name").GetString() == name && f.GetProperty("type").GetString() == kind).GetProperty("source").GetString()!;
    static string Norm(string s) => s.Replace("\r\n", "\n").Trim();
    using var actualManifest = JsonDocument.Parse(FileSource("appsscript", "JSON"));
    using var expectedManifest = JsonDocument.Parse(recipients ? DraftAssets.Manifest : drafts ? MailAttachmentAssets.Manifest : diagnostic ? DeviceAttachmentAssets.Manifest : AttachmentAssets.Manifest);
    if (Norm(FileSource("Code", "SERVER_JS")) != Norm(recipients ? DraftAssets.Source : drafts ? MailAttachmentAssets.Source : diagnostic ? DeviceAttachmentAssets.Source : AttachmentAssets.Source) || (!diagnostic && !recipients && Norm(FileSource("Setup", "HTML")) != Norm(drafts ? MailAttachmentAssets.Html : AttachmentAssets.Html)) ||
        !JsonElement.DeepEquals(actualManifest.RootElement, expectedManifest.RootElement))
        throw new TestFailure("Previous source or manifest differs from the expected test assets.");
    await PingSavedDevice(stateDirectory);
    Console.WriteLine("Verified exact previous test source, both existing deployments and the paired device's ping.");
    if (recipients)
    {
        await DeviceAttachmentClient.Run(stateDirectory, true, "PASS", drafts: true);
        Console.WriteLine("This adds only signed synthetic individual/group draft metadata, confirmation and inert policy tests. Fictional addresses only; delivery is disabled.");
    }
    else if (drafts)
    {
        await DeviceAttachmentClient.Run(stateDirectory, true, "PASS");
        Console.WriteLine("Confirm SH-012 is SENT with zero triggers before continuing. This adds only signed CRUD for two fixed synthetic drafts; no recipients, release, email or trigger functionality.");
    }
    else if (diagnostic) Console.WriteLine("This adds only read-only, signed diagnostics of the recorded SH-010 storage. No permission changes, file creation or deletion by this deployment.");
    else Console.WriteLine("This updates the ORIGINAL public deployment in place. Only HMAC-authenticated operations for one fixed 256-byte dummy attachment are added; no arbitrary file names, IDs or real data. The private setup deployment stays unchanged. No email, triggers or monitoring.");
    var confirmation = recipients ? "RECIPIENTS" : drafts ? "DRAFTS" : diagnostic ? "DIAGNOSE" : "DEVICE";
    Console.Write($"Type {confirmation} to deploy the test revision (anything else cancels): ");
    if (!string.Equals(Console.ReadLine()?.Trim(), confirmation, StringComparison.Ordinal)) { Console.WriteLine("Cancelled. No changes made."); return 0; }
    await using (var attempt = new FileStream(Path.Combine(stateDirectory, recipients ? "sh014a-recipients-deploy-attempt.json" : drafts ? "sh013-drafts-deploy-attempt.json" : diagnostic ? "sh011b-diagnostic-deploy-attempt.json" : "sh011b-device-deploy-attempt.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(attempt, new { title, startedUtc = DateTimeOffset.UtcNow });
    using var uploaded = await GoogleRequest(http, token, HttpMethod.Put, projectUrl + "/content", new
    {
        files = new[] { new { name = "appsscript", type = "JSON", source = DeviceAttachmentAssets.Manifest },
                        new { name = "Code", type = "SERVER_JS", source = recipients ? RecipientAssets.Source : drafts ? DraftAssets.Source : diagnostic ? DeviceAttachmentAssets.DiagnosticSource : DeviceAttachmentAssets.Source } }
    }, "Upload bounded authenticated attachment test", redactions);
    Console.WriteLine("PASS: bounded device attachment code uploaded to HEAD.");
    using var version = await GoogleRequest(http, token, HttpMethod.Post, projectUrl + "/versions", new { description = recipients ? "SH-014A synthetic recipients and policy" : drafts ? "SH-013 bounded signed draft CRUD" : diagnostic ? "SH-011B read-only diagnostics" : "SH-011B authenticated dummy attachment" }, "Create attachment test version", redactions);
    var versionNumber = version.RootElement.GetProperty("versionNumber").GetInt32();
    using var updated = await GoogleRequest(http, token, HttpMethod.Put, publicDeploymentUrl, new
    {
        deploymentConfig = new { scriptId, versionNumber, manifestFileName = "appsscript", description = recipients ? "SH-014A synthetic recipients and policy" : drafts ? "SH-013 bounded signed drafts" : diagnostic ? "SH-011B signed diagnostic status" : "SH-011B bounded authenticated attachment" }
    }, "Update original public deployment", redactions);
    await VerifyDeployment(publicDeploymentUrl, publicId, publicUrl, versionNumber, "ANYONE_ANONYMOUS", "USER_DEPLOYING");
    await VerifyDeployment(ownerDeploymentUrl, ownerId, ownerUrl, ownerVersion, "MYSELF", "USER_ACCESSING");
    Console.WriteLine("PASS: public deployment updated at original URL; private setup deployment unchanged.");
    // Record the actual deployed version before testing the endpoint; never redeploy blindly after an ambiguous response.
    await using (var record = new FileStream(Path.Combine(stateDirectory, recipients ? "sh014a-recipients.json" : drafts ? "sh013-drafts.json" : diagnostic ? "sh011b-device-diagnostic.json" : "sh011b-device.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(record, new { scriptId, ownerDeploymentId = ownerId, ownerUrl, ownerVersion, publicDeploymentId = publicId, publicUrl, publicVersion = versionNumber });
    using var anon = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(60) };
    using var response = await anon.GetAsync(new Uri(publicUri.AbsoluteUri + "?check=" + RandomNumberGenerator.GetHexString(16)));
    if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != "application/json")
        throw new TestFailure("Public health did not return JSON. Owner execution may require authorization; inspect before proceeding.");
    using var health = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    if (health.RootElement.GetProperty("version").GetString() != (recipients ? "0.0.6" : drafts ? "0.0.5" : diagnostic ? "0.0.4-diagnostic" : "0.0.4")) throw new TestFailure("Unexpected public health version.");
    await PingSavedDevice(stateDirectory);
    Console.WriteLine("PASS: expected public health and saved-key ping accepted. No attachment created by deployment.");
    Console.WriteLine(recipients ? "Run recipients-test in a fresh process with no Google OAuth." : drafts ? "Run drafts-test in a fresh process with no Google OAuth." : diagnostic ? "Run attachment-device-status to obtain the read-only diagnostic report (no Google OAuth)." : "Run attachment-device-test in a new process; no Google OAuth is needed for that command.");
    return 0;
}

static async Task<int> RecoverRecipientDeployment(HttpClient http, string token, string statePath, string stateDirectory, string?[] sensitive)
{
    // Recovery never creates a version, writes source, alters a deployment or touches Drive files.
    using var local = JsonDocument.Parse(await File.ReadAllTextAsync(statePath));
    using var previous = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(stateDirectory, "sh013-drafts.json")));
    var old = previous.RootElement;
    var scriptId = local.RootElement.GetProperty("scriptId").GetString() ?? "";
    var title = local.RootElement.GetProperty("title").GetString() ?? "";
    var ownerId = old.GetProperty("ownerDeploymentId").GetString() ?? "";
    var ownerUrl = old.GetProperty("ownerUrl").GetString() ?? "";
    var ownerVersion = old.GetProperty("ownerVersion").GetInt32();
    var publicId = old.GetProperty("publicDeploymentId").GetString() ?? "";
    var publicUrl = old.GetProperty("publicUrl").GetString() ?? "";
    var oldPublicVersion = old.GetProperty("publicVersion").GetInt32();
    if (!Regex.IsMatch(scriptId, @"^[A-Za-z0-9_-]{10,200}$") || !Regex.IsMatch(ownerId, @"^[A-Za-z0-9_-]{10,200}$") ||
        !Regex.IsMatch(publicId, @"^[A-Za-z0-9_-]{10,200}$") || ownerId == publicId || ownerUrl == publicUrl ||
        !title.StartsWith("StillHere-Provisioned-Test-", StringComparison.Ordinal) || old.GetProperty("scriptId").GetString() != scriptId ||
        !GoogleExecUrl(ownerUrl, out _) || !GoogleExecUrl(publicUrl, out var publicUri))
        throw new TestFailure("Prior local records do not match the expected isolated test project.");
    var projectUrl = "https://script.googleapis.com/v1/projects/" + Uri.EscapeDataString(scriptId);
    var ownerDeploymentUrl = projectUrl + "/deployments/" + Uri.EscapeDataString(ownerId);
    var publicDeploymentUrl = projectUrl + "/deployments/" + Uri.EscapeDataString(publicId);
    string?[] redactions = [.. sensitive, scriptId, ownerId, ownerUrl, publicId, publicUrl];
    using var metadata = await GoogleRequest(http, token, HttpMethod.Get, projectUrl, null, "Read isolated project", redactions);
    if (metadata.RootElement.GetProperty("title").GetString() != title || metadata.RootElement.GetProperty("scriptId").GetString() != scriptId)
        throw new TestFailure("Project metadata mismatch; no recovery record written.");
    static string Norm(string s) => s.Replace("\r\n", "\n").Trim();
    static bool ExactRecipientContent(JsonElement source)
    {
        var files = source.GetProperty("files").EnumerateArray().ToArray();
        if (files.Length != 2) return false;
        var manifest = files.Where(f => f.GetProperty("name").GetString() == "appsscript" && f.GetProperty("type").GetString() == "JSON").ToArray();
        var code = files.Where(f => f.GetProperty("name").GetString() == "Code" && f.GetProperty("type").GetString() == "SERVER_JS").ToArray();
        if (manifest.Length != 1 || code.Length != 1) return false;
        using var actual = JsonDocument.Parse(manifest[0].GetProperty("source").GetString()!);
        using var expected = JsonDocument.Parse(RecipientAssets.Manifest);
        return JsonElement.DeepEquals(actual.RootElement, expected.RootElement) && Norm(code[0].GetProperty("source").GetString()!) == Norm(RecipientAssets.Source);
    }
    using var head = await GoogleRequest(http, token, HttpMethod.Get, projectUrl + "/content", null, "Inspect HEAD source", redactions);
    if (!ExactRecipientContent(head.RootElement)) throw new TestFailure("HEAD is not exactly the expected SH-014A test assets. Inspect before recovery.");
    Console.WriteLine("PASS: HEAD matches the expected SH-014A source and manifest.");
    using var owner = await GoogleRequest(http, token, HttpMethod.Get, ownerDeploymentUrl, null, "Inspect owner-only deployment", redactions);
    var o = owner.RootElement;
    var observedOwnerVersion = o.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32();
    bool ownerMatches = o.GetProperty("deploymentId").GetString() == ownerId && MatchesEntryPoint(o, ownerUrl, "MYSELF", "USER_ACCESSING");
    Console.WriteLine($"Private setup: expected version {ownerVersion}, observed {observedOwnerVersion}; same ID/URL/access/execution: {ownerMatches}.");
    if (!ownerMatches || observedOwnerVersion != ownerVersion) throw new TestFailure("Private deployment does not match the previous record. No changes made.");
    int publicVersion = 0;
    for (int i = 0; i < 3; i++)
    {
        using var current = await GoogleRequest(http, token, HttpMethod.Get, publicDeploymentUrl, null, "Inspect existing public deployment", redactions);
        var config = current.RootElement;
        publicVersion = config.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32();
        bool publicMatches = config.GetProperty("deploymentId").GetString() == publicId && MatchesEntryPoint(config, publicUrl, "ANYONE_ANONYMOUS", "USER_DEPLOYING");
        Console.WriteLine($"Public deployment: prior version {oldPublicVersion}, observed {publicVersion}; same ID/URL/access/execution: {publicMatches}.");
        if (!publicMatches) throw new TestFailure("Public deployment configuration or identity differs. No changes made.");
        if (publicVersion > oldPublicVersion) break;
        if (i < 2) await Task.Delay(TimeSpan.FromSeconds(3));
    }
    if (publicVersion <= oldPublicVersion) throw new TestFailure("Public deployment still points to the previous version. Initial update outcome unresolved; no new version or update attempted.");
    using var immutable = await GoogleRequest(http, token, HttpMethod.Get, projectUrl + "/content?versionNumber=" + publicVersion.ToString(System.Globalization.CultureInfo.InvariantCulture), null, "Inspect deployed immutable version", redactions);
    if (!ExactRecipientContent(immutable.RootElement)) throw new TestFailure("Deployed immutable version is not the exact SH-014A source and manifest. No changes made.");
    Console.WriteLine($"PASS: deployed version {publicVersion} matches exact SH-014A assets.");
    using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(60) };
    bool healthPassed = false;
    for (int i = 0; i < 3; i++)
    {
        using var res = await client.GetAsync(new Uri(publicUri.AbsoluteUri + "?check=" + RandomNumberGenerator.GetHexString(16)));
        if (res.IsSuccessStatusCode && res.Content.Headers.ContentType?.MediaType == "application/json")
        {
            using var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            if (json.RootElement.TryGetProperty("version", out var v) && v.GetString() == "0.0.6") { healthPassed = true; break; }
        }
        if (i < 2) await Task.Delay(TimeSpan.FromSeconds(3));
    }
    if (!healthPassed) throw new TestFailure("Verified deployment has not returned health 0.0.6 yet. No deployment modified or recovery record written.");
    await PingSavedDevice(stateDirectory);
    Console.WriteLine("PASS: public health and saved-key ping on the existing URL.");
    await using (var record = new FileStream(Path.Combine(stateDirectory, "sh014a-recipients.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(record, new { scriptId, ownerDeploymentId = ownerId, ownerUrl, ownerVersion, publicDeploymentId = publicId, publicUrl, publicVersion });
    Console.WriteLine("PASS: recovered verified deployment record locally. No new script version, deployment or Drive write.");
    await DeviceAttachmentClient.Run(stateDirectory, true, "READY", recipients: true);
    Console.WriteLine("Run recipients-test in a fresh process when ready. No management OAuth required.");
    return 0;
}

static async Task<int> PrepareMonitoringProbe(HttpClient http, string token, string statePath, string stateDirectory, string?[] sensitive, bool diagnostic = false, bool recurring = false, bool ledger = false, bool recovery = false)
{
    var prefix = recovery ? "sh017-recovery" : ledger ? "sh016-ledger" : recurring ? "sh015-monitoring-recurring" : diagnostic ? "sh015-monitoring-diagnostic" : "sh015-monitoring";
    var stage = recovery ? "SH-017" : ledger ? "SH-016" : "SH-015";
    var attemptPath = Path.Combine(stateDirectory, prefix + "-attempt.json");
    bool recovering = File.Exists(attemptPath);
    using var local = JsonDocument.Parse(await File.ReadAllTextAsync(statePath));
    using var prior = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(stateDirectory, recovery ? "sh016-ledger.json" : ledger ? "sh015-monitoring-recurring.json" : recurring ? "sh015-monitoring-diagnostic.json" : diagnostic ? "sh015-monitoring.json" : "sh014a-recipients.json")));
    var (targetManifest,targetSource,targetHtml) = recovery ? (RecoveryAssets.Manifest,RecoveryAssets.Source,RecoveryAssets.Html) : ledger ? (DeliveryLedgerAssets.Manifest,DeliveryLedgerAssets.Source,DeliveryLedgerAssets.Html) : recurring ? (MonitoringRecurringAssets.Manifest,MonitoringRecurringAssets.Source,MonitoringRecurringAssets.Html) : diagnostic ? (MonitoringDiagnosticAssets.Manifest,MonitoringDiagnosticAssets.Source,MonitoringDiagnosticAssets.Html) : (MonitoringAssets.Manifest,MonitoringAssets.Source,MonitoringAssets.Html);
    var (previousManifest,previousSource,previousHtml) = recovery ? (DeliveryLedgerAssets.Manifest,DeliveryLedgerAssets.Source,DeliveryLedgerAssets.Html) : ledger ? (MonitoringRecurringAssets.Manifest,MonitoringRecurringAssets.Source,MonitoringRecurringAssets.Html) : recurring ? (MonitoringDiagnosticAssets.Manifest,MonitoringDiagnosticAssets.Source,MonitoringDiagnosticAssets.Html) : diagnostic ? (MonitoringAssets.Manifest,MonitoringAssets.Source,MonitoringAssets.Html) : (MailAttachmentAssets.Manifest,MailAttachmentAssets.Source,MailAttachmentAssets.Html);
    var r = prior.RootElement;
    var title = local.RootElement.GetProperty("title").GetString() ?? "";
    var scriptId = local.RootElement.GetProperty("scriptId").GetString() ?? "";
    var ownerId = r.GetProperty("ownerDeploymentId").GetString() ?? "";
    var ownerUrl = r.GetProperty("ownerUrl").GetString() ?? "";
    int priorOwnerVersion = r.GetProperty("ownerVersion").GetInt32();
    var publicId = r.GetProperty("publicDeploymentId").GetString() ?? "";
    var publicUrl = r.GetProperty("publicUrl").GetString() ?? "";
    int publicVersion = r.GetProperty("publicVersion").GetInt32();
    if (!Regex.IsMatch(scriptId, @"^[A-Za-z0-9_-]{10,200}$") || !Regex.IsMatch(ownerId, @"^[A-Za-z0-9_-]{10,200}$") || !Regex.IsMatch(publicId, @"^[A-Za-z0-9_-]{10,200}$") || ownerId == publicId || ownerUrl == publicUrl ||
        !title.StartsWith("StillHere-Provisioned-Test-", StringComparison.Ordinal) || r.GetProperty("scriptId").GetString() != scriptId || !GoogleExecUrl(ownerUrl, out var ownerUri) || !GoogleExecUrl(publicUrl, out var publicUri))
        throw new TestFailure("Local records do not identify the expected isolated project and deployments.");
    var projectUrl = "https://script.googleapis.com/v1/projects/" + Uri.EscapeDataString(scriptId);
    var ownerEndpoint = projectUrl + "/deployments/" + Uri.EscapeDataString(ownerId);
    var publicEndpoint = projectUrl + "/deployments/" + Uri.EscapeDataString(publicId);
    string?[] redactions = [.. sensitive, scriptId, ownerId, ownerUrl, publicId, publicUrl];
    using var meta = await GoogleRequest(http, token, HttpMethod.Get, projectUrl, null, "Verify isolated project", redactions);
    if (meta.RootElement.GetProperty("title").GetString() != title || meta.RootElement.GetProperty("scriptId").GetString() != scriptId) throw new TestFailure("Unexpected project metadata.");
    static string Norm(string s) => s.Replace("\r\n", "\n").Trim();
    static bool Exact(JsonElement content, string manifest, string code, string? html = null)
    {
        var files = content.GetProperty("files").EnumerateArray().ToArray();
        if (files.Length != (html is null ? 2 : 3)) return false;
        string? Get(string name, string type) => files.SingleOrDefault(f => f.GetProperty("name").GetString() == name && f.GetProperty("type").GetString() == type) is var f && f.ValueKind != JsonValueKind.Undefined ? f.GetProperty("source").GetString() : null;
        var m = Get("appsscript", "JSON"); var c = Get("Code", "SERVER_JS"); var h = Get("Setup", "HTML");
        if (m is null || c is null || Norm(c) != Norm(code) || (html is not null && (h is null || Norm(h) != Norm(html)))) return false;
        using var a = JsonDocument.Parse(m); using var b = JsonDocument.Parse(manifest);
        return JsonElement.DeepEquals(a.RootElement,b.RootElement);
    }
    async Task<int> Inspect(string endpoint,string id,string url,string access,string execution)
    {
        using var response = await GoogleRequest(http, token, HttpMethod.Get, endpoint, null, "Inspect existing deployment", redactions);
        var d=response.RootElement;
        if(d.GetProperty("deploymentId").GetString()!=id || !MatchesEntryPoint(d,url,access,execution)) throw new TestFailure("Deployment identity/access/execution changed; stop and inspect.");
        return d.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32();
    }
    async Task VerifyPublic()
    {
        if (await Inspect(publicEndpoint,publicId,publicUrl,"ANYONE_ANONYMOUS","USER_DEPLOYING") != publicVersion) throw new TestFailure("Public SH-014A deployment version changed.");
        using var immutable = await GoogleRequest(http,token,HttpMethod.Get,projectUrl+"/content?versionNumber="+publicVersion,null,"Verify immutable SH-014A public source",redactions);
        if(!Exact(immutable.RootElement,RecipientAssets.Manifest,RecipientAssets.Source))throw new TestFailure("Unexpected public SH-014A assets.");
        using var client = new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=true}){Timeout=TimeSpan.FromSeconds(60)};
        using var res=await client.GetAsync(new Uri(publicUri.AbsoluteUri+"?check="+RandomNumberGenerator.GetHexString(16)));
        if(!res.IsSuccessStatusCode||res.Content.Headers.ContentType?.MediaType!="application/json")throw new TestFailure("Public health not available.");
        using var health=JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        if(!health.RootElement.TryGetProperty("version",out var v)||v.GetString()!="0.0.6")throw new TestFailure("Public health version changed.");
        await PingSavedDevice(stateDirectory);
        await DeviceAttachmentClient.Run(stateDirectory,true,"PASS",recipients:true);
    }
    await VerifyPublic();
    var observed = await Inspect(ownerEndpoint,ownerId,ownerUrl,"MYSELF","USER_ACCESSING");
    using var head = await GoogleRequest(http,token,HttpMethod.Get,projectUrl+"/content",null,"Inspect HEAD",redactions);
    int expected;
    if (recovering)
    {
        Console.WriteLine("Existing attempt detected: GET-only recovery; no new upload, version or deployment update.");
        if(observed<=priorOwnerVersion||!Exact(head.RootElement,targetManifest,targetSource,targetHtml))throw new TestFailure($"Attempt unresolved; HEAD or private version is not the expected {stage} stage. Stop and inspect.");
        expected=observed;
    }
    else
    {
        if(observed!=priorOwnerVersion||!((recovery||ledger||recurring||diagnostic)?Exact(head.RootElement,previousManifest,previousSource,previousHtml):Exact(head.RootElement,RecipientAssets.Manifest,RecipientAssets.Source)))throw new TestFailure("Previous private version or HEAD differs; refusing to overwrite.");
        using var immutable=await GoogleRequest(http,token,HttpMethod.Get,projectUrl+"/content?versionNumber="+priorOwnerVersion,null,"Verify original private version",redactions);
        if(!Exact(immutable.RootElement,previousManifest,previousSource,previousHtml))throw new TestFailure("Unexpected previous owner-only source.");
        Console.WriteLine("PASS: exact SH-014A public deployment, signed PASS, previous private version and current HEAD verified.");
        Console.WriteLine(recovery?"Confirm SH-016 PASS and zero triggers. This updates only the private page with seven deterministic simulated read failures/recovery cases. The prior synthetic delivery ledger is verified read-only and never retried. No actual external failure, mail, monitoring, trigger or Drive write.":ledger?"Confirm SH-015 PASS and zero triggers. This updates only the owner-only page with a synthetic delivery ledger. The owner must explicitly stage and verify five fictional fixtures; no real recipients, mail, triggers, monitoring or Drive writes. Prior SH-015 records remain intact.":recurring?"The previous diagnostic returned and observed a daily trigger; its delete call failed but status showed zero triggers. Confirm the current status still reports zero total and test triggers. This updates only the owner-only page; independently checks previous registration and cleanup before an explicit recurrence-only test, with no new daily trigger. The failed records remain intact.":diagnostic?"This updates only the owner-only page and adds phase/error diagnostics and bounded trigger-list polling. The prior failed run stays intact. A new isolated attempt is allowed only with zero triggers and zero previous ticks. Confirm your last SH-015 status shows zero triggers before proceeding.":"This updates only the owner-only page. No mail or Drive scope is requested by the new private code. Deployment itself creates no triggers. An explicit owner click will test daily registration and three accelerated minute ticks, then remove the test triggers.");
        var confirmation=recovery?"RECOVERY":ledger?"LEDGER":recurring?"RECURRING":diagnostic?"MONITORDIAG":"MONITORING";
        Console.Write($"Type {confirmation} to deploy this isolated test (anything else cancels): ");
        if(Console.ReadLine()?.Trim()!=confirmation){Console.WriteLine("Cancelled. No changes made.");return 0;}
        await using(var attempt=new FileStream(attemptPath,FileMode.CreateNew,FileAccess.Write,FileShare.None))await JsonSerializer.SerializeAsync(attempt,new{title,startedUtc=DateTimeOffset.UtcNow});
        using var upload=await GoogleRequest(http,token,HttpMethod.Put,projectUrl+"/content",new{files=new[]{new{name="appsscript",type="JSON",source=targetManifest},new{name="Code",type="SERVER_JS",source=targetSource},new{name="Setup",type="HTML",source=targetHtml}}},$"Upload private {stage} probe",redactions);
        using var ver=await GoogleRequest(http,token,HttpMethod.Post,projectUrl+"/versions",new{description=recovery?"SH-017 synthetic recovery probe":ledger?"SH-016 synthetic delivery ledger":recurring?"SH-015 recurrence-only probe":diagnostic?"SH-015 trigger diagnostics":"SH-015 inert calendar and recurring timer probe"},$"Create private {stage} version",redactions);
        expected=ver.RootElement.GetProperty("versionNumber").GetInt32();
        using var update=await GoogleRequest(http,token,HttpMethod.Put,ownerEndpoint,new{deploymentConfig=new{scriptId,versionNumber=expected,manifestFileName="appsscript",description=stage+" owner-only test"}},"Update original owner-only deployment",redactions);
        // Google can temporarily report the old version. Retry only reads, never writes.
        for(int i=0;i<5;i++)
        {
            observed=await Inspect(ownerEndpoint,ownerId,ownerUrl,"MYSELF","USER_ACCESSING");
            if(observed==expected)break;
            if(observed!=priorOwnerVersion)throw new TestFailure("Unexpected private deployment version. Stop and inspect.");
            if(i<4)await Task.Delay(TimeSpan.FromSeconds(3));
        }
        if(observed!=expected)throw new TestFailure("Private version verification delayed. Rerun the same command to attempt GET-only recovery; do not manually redeploy.");
    }
    using var deployed=await GoogleRequest(http,token,HttpMethod.Get,projectUrl+"/content?versionNumber="+expected,null,$"Verify immutable private {stage} source",redactions);
    if(!Exact(deployed.RootElement,targetManifest,targetSource,targetHtml))throw new TestFailure("Private version assets differ; no success record written.");
    using var finalHead=await GoogleRequest(http,token,HttpMethod.Get,projectUrl+"/content",null,$"Verify {stage} HEAD",redactions);
    if(!Exact(finalHead.RootElement,targetManifest,targetSource,targetHtml))throw new TestFailure("HEAD differs; safe trigger execution cannot be verified.");
    await VerifyPublic();
    await using(var record=new FileStream(Path.Combine(stateDirectory,prefix+".json"),FileMode.CreateNew,FileAccess.Write,FileShare.None))await JsonSerializer.SerializeAsync(record,new{scriptId,ownerDeploymentId=ownerId,ownerUrl,ownerVersion=expected,publicDeploymentId=publicId,publicUrl,publicVersion});
    Console.WriteLine($"PASS: owner-only probe version {expected} verified; original public deployment version {publicVersion} unchanged.");
    Console.WriteLine(ledger||recovery?"Open the private page in the test Google account. Stage only when READY, then verify from a separate invocation. Report only the status JSON. No real mail or triggers are created.":"Open the private page in the test Google account. Start only when READY and all calendar tests pass. Do not edit/redeploy HEAD until PASS with zero triggers or cancellation verified. Report only the status JSON.");
    Process.Start(new ProcessStartInfo(ownerUri.AbsoluteUri){UseShellExecute=true});
    return 0;
}

static async Task<int> PrepareIntegratedProbe(HttpClient http,string token,string statePath,string stateDirectory,string?[] sensitive)
{
    var attemptPath=Path.Combine(stateDirectory,"sh018-integrated-deploy-attempt.json");bool recovering=File.Exists(attemptPath);
    using var local=JsonDocument.Parse(await File.ReadAllTextAsync(statePath));using var previous=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(stateDirectory,"sh017-recovery.json")));var r=previous.RootElement;
    var title=local.RootElement.GetProperty("title").GetString()??"";var scriptId=local.RootElement.GetProperty("scriptId").GetString()??"";
    var ownerId=r.GetProperty("ownerDeploymentId").GetString()??"";var ownerUrl=r.GetProperty("ownerUrl").GetString()??"";var oldOwner=r.GetProperty("ownerVersion").GetInt32();
    var publicId=r.GetProperty("publicDeploymentId").GetString()??"";var publicUrl=r.GetProperty("publicUrl").GetString()??"";var oldPublic=r.GetProperty("publicVersion").GetInt32();
    if(!Regex.IsMatch(scriptId,@"^[A-Za-z0-9_-]{10,200}$")||!Regex.IsMatch(ownerId,@"^[A-Za-z0-9_-]{10,200}$")||!Regex.IsMatch(publicId,@"^[A-Za-z0-9_-]{10,200}$")||ownerId==publicId||ownerUrl==publicUrl||!title.StartsWith("StillHere-Provisioned-Test-",StringComparison.Ordinal)||r.GetProperty("scriptId").GetString()!=scriptId||!GoogleExecUrl(ownerUrl,out var ownerUri)||!GoogleExecUrl(publicUrl,out var publicUri))throw new TestFailure("Unexpected isolated project records.");
    var project="https://script.googleapis.com/v1/projects/"+Uri.EscapeDataString(scriptId);var privateEndpoint=project+"/deployments/"+Uri.EscapeDataString(ownerId);var publicEndpoint=project+"/deployments/"+Uri.EscapeDataString(publicId);string?[] redact=[..sensitive,scriptId,ownerId,ownerUrl,publicId,publicUrl];
    using var metadata=await GoogleRequest(http,token,HttpMethod.Get,project,null,"Verify isolated project",redact);if(metadata.RootElement.GetProperty("scriptId").GetString()!=scriptId||metadata.RootElement.GetProperty("title").GetString()!=title)throw new TestFailure("Google project metadata differs.");
    static string Norm(string s)=>s.Replace("\r\n","\n").Trim();
    static bool Exact(JsonElement content,string manifest,string code,string? html=null)
    {
        var files=content.GetProperty("files").EnumerateArray().ToArray();if(files.Length!=(html is null?2:3))return false;
        string? Get(string name,string type){var row=files.SingleOrDefault(f=>f.GetProperty("name").GetString()==name&&f.GetProperty("type").GetString()==type);return row.ValueKind==JsonValueKind.Undefined?null:row.GetProperty("source").GetString();}
        var m=Get("appsscript","JSON");var c=Get("Code","SERVER_JS");var h=Get("Setup","HTML");if(m is null||c is null||Norm(c)!=Norm(code)||html is not null&&(h is null||Norm(h)!=Norm(html)))return false;using var a=JsonDocument.Parse(m);using var b=JsonDocument.Parse(manifest);return JsonElement.DeepEquals(a.RootElement,b.RootElement);
    }
    async Task<int> Inspect(bool priv){using var d=await GoogleRequest(http,token,HttpMethod.Get,priv?privateEndpoint:publicEndpoint,null,"Verify existing deployment",redact);var x=d.RootElement;if(x.GetProperty("deploymentId").GetString()!=(priv?ownerId:publicId)||!MatchesEntryPoint(x,priv?ownerUrl:publicUrl,priv?"MYSELF":"ANYONE_ANONYMOUS",priv?"USER_ACCESSING":"USER_DEPLOYING"))throw new TestFailure("Existing deployment access or identity changed.");return x.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32();}
    async Task VerifyContent(int? version,string manifest,string code,string? html=null){using var d=await GoogleRequest(http,token,HttpMethod.Get,project+"/content"+(version.HasValue?"?versionNumber="+version.Value.ToString(System.Globalization.CultureInfo.InvariantCulture):""),null,"Verify exact script assets",redact);if(!Exact(d.RootElement,manifest,code,html))throw new TestFailure("Source mismatch; no blind retry.");}
    async Task VerifyHealth(string version)
    {
        using var anon=new HttpClient(new HttpClientHandler{AllowAutoRedirect=true,UseCookies=false}){Timeout=TimeSpan.FromSeconds(60)};bool ok=false;
        for(int i=0;i<5;i++){using var res=await anon.GetAsync(new Uri(publicUri.AbsoluteUri+"?check="+RandomNumberGenerator.GetHexString(16)));if(res.IsSuccessStatusCode&&res.Content.Headers.ContentType?.MediaType=="application/json"){using var json=JsonDocument.Parse(await res.Content.ReadAsStringAsync());if(json.RootElement.TryGetProperty("version",out var v)&&v.GetString()==version){ok=true;break;}}if(i<4)await Task.Delay(TimeSpan.FromSeconds(3));}
        if(!ok)throw new TestFailure("Expected public health version not observed. No write retry.");await PingSavedDevice(stateDirectory);await DeviceAttachmentClient.Run(stateDirectory,true,"PASS",recipients:true);
    }
    async Task<int> Upload(bool priv,int oldVersion)
    {
        var files=new List<object>{new{name="appsscript",type="JSON",source=priv?IntegratedAssets.PrivateManifest:IntegratedAssets.PublicManifest},new{name="Code",type="SERVER_JS",source=priv?IntegratedAssets.PrivateSource:IntegratedAssets.PublicSource}};if(priv)files.Add(new{name="Setup",type="HTML",source=IntegratedAssets.Html});
        using var uploaded=await GoogleRequest(http,token,HttpMethod.Put,project+"/content",new{files},"Upload integrated test source",redact);
        using var ver=await GoogleRequest(http,token,HttpMethod.Post,project+"/versions",new{description=priv?"Integrated owner-only synthetic lifecycle":"Integrated signed synthetic device operations"},"Create bounded integrated version",redact);int target=ver.RootElement.GetProperty("versionNumber").GetInt32();
        using var updated=await GoogleRequest(http,token,HttpMethod.Put,priv?privateEndpoint:publicEndpoint,new{deploymentConfig=new{scriptId,versionNumber=target,manifestFileName="appsscript",description=priv?"Integrated owner-only dashboard":"Integrated signed device test"}},"Update original deployment",redact);
        for(int i=0;i<5;i++){int actual=await Inspect(priv);if(actual==target){Console.WriteLine($"PASS: {(priv?"private":"public")} deployment version {target} observed with same ID/URL/access.");return target;}if(actual!=oldVersion)throw new TestFailure("Unexpected deployment version. Stop and inspect.");if(i<4)await Task.Delay(TimeSpan.FromSeconds(3));}throw new TestFailure("Deployment verification uncertain; rerun only for GET-only inspection. Do not manually redeploy.");
    }
    int ownerVersion=await Inspect(true),publicVersion=await Inspect(false);
    if(!recovering)
    {
        if(ownerVersion!=oldOwner||publicVersion!=oldPublic)throw new TestFailure("Existing deployment version changed; refusing to overwrite.");
        await VerifyContent(oldPublic,RecipientAssets.Manifest,RecipientAssets.Source);await VerifyContent(oldOwner,RecoveryAssets.Manifest,RecoveryAssets.Source,RecoveryAssets.Html);await VerifyContent(null,RecoveryAssets.Manifest,RecoveryAssets.Source,RecoveryAssets.Html);await VerifyHealth("0.0.6");
        Console.WriteLine("Confirmed previous public and private source, original storage and paired ping. Verify SH-017 PASS and zero triggers. This single OAuth session updates both original deployments, preserving URLs. Only synthetic ciphertext, separate heartbeat credentials and an owner-armed simulated warning/grace/release marker are added. No real recipient or sending operation exists.");
        Console.Write("Type INTEGRATED to deploy both test versions (anything else cancels): ");if(Console.ReadLine()?.Trim()!="INTEGRATED"){Console.WriteLine("Cancelled. No changes made.");return 0;}
        await using(var a=new FileStream(attemptPath,FileMode.CreateNew,FileAccess.Write,FileShare.None))await JsonSerializer.SerializeAsync(a,new{title,startedUtc=DateTimeOffset.UtcNow});
        publicVersion=await Upload(false,oldPublic);await VerifyContent(publicVersion,IntegratedAssets.PublicManifest,IntegratedAssets.PublicSource);await VerifyHealth("0.0.7-integration");ownerVersion=await Upload(true,oldOwner);
    }
    else{Console.WriteLine("Existing attempt: GET-only recovery; no source upload, version creation or deployment writes.");if(publicVersion<=oldPublic||ownerVersion<=oldOwner)throw new TestFailure("Partial or unresolved deployment; stop and report. No writes made.");}
    await VerifyContent(publicVersion,IntegratedAssets.PublicManifest,IntegratedAssets.PublicSource);await VerifyContent(ownerVersion,IntegratedAssets.PrivateManifest,IntegratedAssets.PrivateSource,IntegratedAssets.Html);await VerifyContent(null,IntegratedAssets.PrivateManifest,IntegratedAssets.PrivateSource,IntegratedAssets.Html);
    if(await Inspect(true)!=ownerVersion||await Inspect(false)!=publicVersion)throw new TestFailure("Deployment changed during verification.");await VerifyHealth("0.0.7-integration");
    await using(var f=new FileStream(Path.Combine(stateDirectory,"sh018-integrated.json"),FileMode.CreateNew,FileAccess.Write,FileShare.None))await JsonSerializer.SerializeAsync(f,new{scriptId,ownerDeploymentId=ownerId,ownerUrl,ownerVersion,publicDeploymentId=publicId,publicUrl,publicVersion});
    Console.WriteLine("PASS: both integrated versions verified; prior public signed operations preserved. Owner dashboard opens; run integrated-test in a separate console command without OAuth.");Process.Start(new ProcessStartInfo(ownerUri.AbsoluteUri){UseShellExecute=true});return 0;
}

static string? ReadHiddenKey()
{
    if (Console.IsInputRedirected) throw new TestFailure("Interactive console required for hidden pairing-key entry.");
    var value = new StringBuilder();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Escape) { Console.WriteLine(); return null; }
        if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); return value.ToString().Trim(); }
        if (key.Key == ConsoleKey.Backspace) { if (value.Length > 0) value.Length--; }
        else if (!char.IsControl(key.KeyChar) && value.Length < 128) value.Append(key.KeyChar);
    }
}

static async Task<bool> PingResult(HttpClient client, Uri uri, object body)
{
    using var response = await client.PostAsJsonAsync(uri, body);
    if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != "application/json")
        throw new TestFailure($"Ping returned unexpected HTTP {(int)response.StatusCode} or non-JSON response.");
    using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    var root = doc.RootElement;
    return root.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.True &&
        root.TryGetProperty("authenticated", out var auth) && auth.ValueKind == JsonValueKind.True;
}

static async Task<int> PingSavedDevice(string stateDirectory)
{
    // This branch deliberately never enters the Google OAuth flow or reads its credentials file.
    Console.WriteLine("StillHere — SH-009F1: normal device authentication using saved key");
    var stateFile = Path.Combine(stateDirectory, "sh009-pair.json");
    var protectedKeyFile = Path.Combine(stateDirectory, "sh009-pair-key.dpapi");
    if (!File.Exists(stateFile) || !File.Exists(protectedKeyFile))
        throw new TestFailure("No local pairing record and protected key were found. Complete SH-009E3 first.");
    using var state = JsonDocument.Parse(await File.ReadAllTextAsync(stateFile));
    var url = state.RootElement.GetProperty("publicUrl").GetString();
    if (!GoogleExecUrl(url, out var uri)) throw new TestFailure("Recorded public endpoint is not a valid Google /exec URL.");
    var clear = WindowsDpapi.Unprotect(await File.ReadAllBytesAsync(protectedKeyFile));
    string secret;
    try
    {
        secret = Encoding.UTF8.GetString(clear);
        var raw = Convert.FromBase64String(secret);
        try
        {
            if (raw.Length != 32 || Convert.ToBase64String(raw) != secret)
                throw new TestFailure("Protected local key did not contain a valid test pairing key.");
        }
        finally { CryptographicOperations.ZeroMemory(raw); }
    }
    finally { CryptographicOperations.ZeroMemory(clear); }
    const string operation = "ping";
    const string payload = "{}";
    var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
    var canonical = operation + "\n" + timestamp.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" + nonce + "\n" + payload;
    var key = Encoding.UTF8.GetBytes(secret);
    string signature;
    try { signature = Convert.ToBase64String(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(canonical))); }
    finally { CryptographicOperations.ZeroMemory(key); }
    using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(60) };
    if (!await PingResult(client, uri, new { operation, timestamp, nonce, payload, signature }))
        throw new TestFailure("Saved-key authenticated ping was rejected.");
    Console.WriteLine("PASS: saved Windows-protected key decrypted and authenticated ping accepted.");
    Console.WriteLine("PASS: no OAuth credentials, Google access token, browser consent or cookie was used.");
    return 0;
}

static bool GoogleExecUrl(string? url, out Uri uri)
{
    if (Uri.TryCreate(url, UriKind.Absolute, out var parsed) && parsed.Scheme == Uri.UriSchemeHttps &&
        parsed.Host == "script.google.com" && parsed.AbsolutePath.EndsWith("/exec", StringComparison.Ordinal))
    { uri = parsed; return true; }
    uri = null!; return false;
}

static async Task<JsonDocument> GoogleRequest(HttpClient http, string token, HttpMethod method,
    string url, object? body, string operation, string?[] redactions)
{
    using var req = new HttpRequestMessage(method, url);
    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    if (body is not null) req.Content = JsonContent.Create(body);
    using var res = await http.SendAsync(req);
    if (!res.IsSuccessStatusCode)
        throw new TestFailure($"{operation} failed (HTTP {(int)res.StatusCode}). " + await DescribeGoogleError(res, redactions));
    return JsonDocument.Parse(await res.Content.ReadAsStringAsync());
}

static async Task<string> DescribeGoogleError(HttpResponseMessage response, params string?[] secrets)
{
    try
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        if (!doc.RootElement.TryGetProperty("error", out var error) || error.ValueKind != JsonValueKind.Object)
            return "No structured Google error returned.";

        string SafeReason(JsonElement obj, string key)
        {
            if (!obj.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.String) return "";
            var s = value.GetString() ?? "";
            return Regex.IsMatch(s, @"^[A-Za-z][A-Za-z0-9_]{0,79}$") ? s : "";
        }
        var reasons = new List<string>();
        var status = SafeReason(error, "status");
        if (status.Length > 0) reasons.Add(status);
        foreach (var field in new[] { "details", "errors" })
            if (error.TryGetProperty(field, out var items) && items.ValueKind == JsonValueKind.Array)
                foreach (var item in items.EnumerateArray())
                    if (item.ValueKind == JsonValueKind.Object)
                    {
                        var reason = SafeReason(item, "reason");
                        if (reason.Length > 0) reasons.Add(reason);
                    }

        // Only a bounded, redacted message and structured reason codes, never raw JSON.
        var message = error.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String
            ? msg.GetString() ?? "" : "";
        foreach (var secret in secrets)
            if (!string.IsNullOrWhiteSpace(secret)) message = message.Replace(secret, "[redacted]", StringComparison.Ordinal);
        message = Regex.Replace(message, @"https?://\S+", "[URL redacted]", RegexOptions.IgnoreCase);
        message = Regex.Replace(message, @"[\w.+-]+@[\w.-]+\.[A-Za-z]{2,}", "[email redacted]");
        message = Regex.Replace(message, @"[A-Za-z0-9_-]{24,}|\b\d{7,}\b", "[identifier redacted]");
        message = Regex.Replace(message, @"[\r\n\t\x00-\x1F\x7F]+", " ");
        if (message.Length > 500) message = message[..500] + "…";
        var reasonText = reasons.Count == 0 ? "(none)" : string.Join(", ", reasons.Distinct());
        return $"Google reason: {reasonText}. Message: {message}";
    }
    catch { return "Could not safely extract structured Google error."; }
}

sealed class TestFailure(string message) : Exception(message);

