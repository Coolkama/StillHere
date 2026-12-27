using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

const string ProjectScope = "https://www.googleapis.com/auth/script.projects";
const string DeploymentScope = "https://www.googleapis.com/auth/script.deployments";
const string GoogleAuth = "https://accounts.google.com/o/oauth2/v2/auth";
const string GoogleToken = "https://oauth2.googleapis.com/token";
const string ScriptProjects = "https://script.googleapis.com/v1/projects";

// SH-009B: create only a blank, isolated Apps Script project. No mail, triggers,
// deployment, refresh-token storage or modification of existing projects.
var stateDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "StillHere", "ProvisioningTest");
var statePath = Path.Combine(stateDirectory, "sh009-state.json");

try
{
    Console.WriteLine("StillHere - SH-009B: create an isolated backend");
    if (File.Exists(statePath))
    {
        Console.WriteLine("A previous test project is recorded locally. Stopping to avoid creating a duplicate.");
        return 1;
    }

    if (args.Length == 0)
        Console.Write("Enter the local path to your downloaded OAuth credentials JSON: ");
    var credentialsPath = (args.Length == 0 ? Console.ReadLine() : args[0])?.Trim().Trim('"');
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
        ctx.Response.ContentType = "text/plain; charset=utf-8";
        var code = ctx.Request.Query["code"].ToString();
        var denied = ctx.Request.Query.ContainsKey("error") || string.IsNullOrWhiteSpace(code);
        await ctx.Response.WriteAsync(denied
            ? "Authorization not granted. Return to StillHere."
            : "OAuth response received. Return to StillHere in PowerShell.");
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
        throw new TestFailure($"Project creation failed (HTTP {(int)response.StatusCode}). Check whether the named test project exists before retrying.");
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

sealed class TestFailure(string message) : Exception(message);
