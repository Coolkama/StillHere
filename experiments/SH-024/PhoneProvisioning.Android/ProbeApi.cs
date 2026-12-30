using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhoneProvisioning;

public sealed class ProbeFailure(string reason) : Exception(reason);

public sealed class ProbeState
{
    public string Title { get; set; } = "";
    public string ScriptId { get; set; } = "";
    public string DeploymentId { get; set; } = "";
    public string Url { get; set; } = "";
    public int Version1 { get; set; }
    public int Version2 { get; set; }
    public int Active { get; set; }
    public string Pending { get; set; } = "";
    public string Status { get; set; } = "READY";
    public int AuthSilent { get; set; }
    public int AuthInteractive { get; set; }
    public int Verified { get; set; }
}

public sealed class ProbeApi(string token, ProbeState state, Action save, Action<string> report)
{
    static readonly HttpClient Management = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        { Timeout = TimeSpan.FromSeconds(40) };
    static readonly HttpClient Anonymous = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        { Timeout = TimeSpan.FromSeconds(40) };
    const string Base = "https://script.googleapis.com/v1/projects";
    const string Description = "SH-024A isolated phone health probe";
    const string Manifest = """{"timeZone":"Europe/London","exceptionLogging":"STACKDRIVER","runtimeVersion":"V8","webapp":{"access":"ANYONE_ANONYMOUS","executeAs":"USER_DEPLOYING"}}""";
    static string Source(int v) => "function doGet() { return ContentService.createTextOutput(JSON.stringify({stage:'SH-024A',version:" + v + ",realDeliveryEnabled:false,realMonitoringEnabled:false})).setMimeType(ContentService.MimeType.JSON); }";
    static bool SafeId(string s) => Regex.IsMatch(s, @"\A[A-Za-z0-9_-]{10,200}\z");
    static void Require(bool ok, string reason) { if (!ok) throw new ProbeFailure(reason); }
    string Project => Base + "/" + state.ScriptId;
    string Deployment => Project + "/deployments/" + state.DeploymentId;
    static string Str(JsonElement e, string name) => e.GetProperty(name).GetString() ?? "";
    async Task<JsonElement> Request(HttpMethod method, string url, object? body = null)
    {
        using var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        using var res = await Management.SendAsync(req);
        var raw = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode)
        {
            if ((int)res.StatusCode == 403 && raw.Contains("User has not enabled the Apps Script API", StringComparison.OrdinalIgnoreCase))
                throw new ProbeFailure("ACCOUNT_SCRIPT_API_DISABLED");
            throw new ProbeFailure("GOOGLE_HTTP_" + (int)res.StatusCode);
        }
        using var doc = JsonDocument.Parse(raw);
        return doc.RootElement.Clone();
    }
    static bool EqualJson(JsonElement a, JsonElement b)
    {
        if (a.ValueKind != b.ValueKind) return false;
        if (a.ValueKind == JsonValueKind.Object)
            return a.EnumerateObject().Count() == b.EnumerateObject().Count() &&
                a.EnumerateObject().All(p => b.TryGetProperty(p.Name, out var q) && EqualJson(p.Value,q));
        if (a.ValueKind == JsonValueKind.Array)
            return a.GetArrayLength() == b.GetArrayLength() && a.EnumerateArray().Zip(b.EnumerateArray()).All(p => EqualJson(p.First,p.Second));
        return a.GetRawText() == b.GetRawText();
    }
    async Task ConfirmTitle()
    {
        Require(SafeId(state.ScriptId) && state.Title.StartsWith("In-My-Absence-Phone-Probe-", StringComparison.Ordinal),"LOCAL_ID_NOT_VALID");
        var data = await Request(HttpMethod.Get,Project);
        Require(Str(data,"scriptId") == state.ScriptId && Str(data,"title") == state.Title,"PROJECT_IDENTITY_MISMATCH");
    }
    async Task ConfirmAssets(int variant, int version = 0)
    {
        var result = await Request(HttpMethod.Get,Project + "/content" + (version > 0 ? "?versionNumber=" + version : ""));
        var files = result.GetProperty("files").EnumerateArray().ToArray();
        Require(files.Length == 2,"UNEXPECTED_SOURCE_FILES");
        var code = files.Single(f => Str(f,"name") == "Code");
        var manifest = files.Single(f => Str(f,"name") == "appsscript");
        Require(Str(code,"type") == "SERVER_JS" && Str(code,"source").Trim() == Source(variant).Trim(),"SOURCE_MISMATCH");
        using var actual = JsonDocument.Parse(Str(manifest,"source"));
        using var expected = JsonDocument.Parse(Manifest);
        Require(Str(manifest,"type") == "JSON" && EqualJson(actual.RootElement,expected.RootElement),"MANIFEST_MISMATCH");
    }
    async Task Upload(int variant)
    {
        await Request(HttpMethod.Put,Project+"/content",new { files = new[] {
            new { name="appsscript",type="JSON",source=Manifest }, new {name="Code",type="SERVER_JS",source=Source(variant)} } });
        await ConfirmAssets(variant);
    }
    async Task<int> CreateVersion(int variant)
    {
        var ver = await Request(HttpMethod.Post,Project+"/versions",new {description=Description+" v"+variant});
        var number = ver.GetProperty("versionNumber").GetInt32();
        Require(number > 0,"VERSION_MISSING");
        await ConfirmAssets(variant, number);
        return number;
    }
    static string ValidateDeployment(JsonElement d, int ver, string id = "", string url = "")
    {
        var remoteId = Str(d,"deploymentId");
        Require(SafeId(remoteId) && (id.Length == 0 || id == remoteId),"DEPLOYMENT_ID_MISMATCH");
        var config=d.GetProperty("deploymentConfig");
        Require(config.GetProperty("versionNumber").GetInt32()==ver && Str(config,"manifestFileName")=="appsscript" &&
            Str(config,"description")==Description,"DEPLOYMENT_CONFIG_MISMATCH");
        var web = d.GetProperty("entryPoints").EnumerateArray().Single(e=>Str(e,"entryPointType")=="WEB_APP").GetProperty("webApp");
        var settings=web.GetProperty("entryPointConfig");
        var remoteUrl=Str(web,"url");
        Require(Str(settings,"access")=="ANYONE_ANONYMOUS" && Str(settings,"executeAs")=="USER_DEPLOYING","UNEXPECTED_ACCESS");
        Require(Uri.TryCreate(remoteUrl,UriKind.Absolute,out var uri) && uri.Scheme=="https" && uri.IsDefaultPort &&
            uri.Host=="script.google.com" && uri.AbsolutePath=="/macros/s/"+remoteId+"/exec" &&
            uri.Query.Length==0 && uri.Fragment.Length==0 && uri.UserInfo.Length==0 &&
            (url.Length==0 || url==remoteUrl),"ENDPOINT_MISMATCH");
        return remoteUrl;
    }
    async Task Health(int variant, int attempts=4)
    {
        for (int i=0;i<attempts;i++)
        {
            try
            {
                Uri uri=new(state.Url);
                for(int hop=0;hop<4;hop++)
                {
                    Require(uri.Scheme=="https" && uri.IsDefaultPort && uri.UserInfo.Length==0 &&
                        (uri.Host=="script.google.com" || uri.Host=="script.googleusercontent.com"),"UNEXPECTED_REDIRECT");
                    using var res=await Anonymous.GetAsync(uri);
                    if ((int)res.StatusCode is 301 or 302 or 303 or 307 or 308)
                    {
                        Require(res.Headers.Location is not null,"REDIRECT_WITHOUT_LOCATION");
                        uri=new Uri(uri,res.Headers.Location!); continue;
                    }
                    Require(res.IsSuccessStatusCode && res.Content.Headers.ContentType?.MediaType=="application/json","PUBLIC_HEALTH_UNAVAILABLE");
                    using var doc=JsonDocument.Parse(await res.Content.ReadAsStringAsync());
                    var j=doc.RootElement;
                    Require(Str(j,"stage")=="SH-024A" && j.GetProperty("version").GetInt32()==variant &&
                        !j.GetProperty("realDeliveryEnabled").GetBoolean() && !j.GetProperty("realMonitoringEnabled").GetBoolean(),"HEALTH_MISMATCH");
                    return;
                }
                throw new ProbeFailure("REDIRECT_LIMIT");
            }
            catch (ProbeFailure e) when (i+1<attempts && (e.Message is "HEALTH_MISMATCH" or "PUBLIC_HEALTH_UNAVAILABLE"))
            { await Task.Delay(TimeSpan.FromSeconds(3*(i+1))); }
        }
        throw new ProbeFailure("HEALTH_UNVERIFIED");
    }
    int CurrentVersion => state.Active==1 ? state.Version1 : state.Version2;
    async Task ConfirmDeployment(int version)
    {
        Require(SafeId(state.DeploymentId),"LOCAL_DEPLOYMENT_INVALID");
        var d=await Request(HttpMethod.Get,Deployment);
        ValidateDeployment(d,version,state.DeploymentId,state.Url);
    }
    public async Task Create()
    {
        Require(state.Title.Length==0 && state.Pending.Length==0,"ALREADY_ATTEMPTED");
        state.Title="In-My-Absence-Phone-Probe-"+Guid.NewGuid().ToString("N")[..12];
        state.Pending="CREATE_PROJECT"; save();
        var data=await Request(HttpMethod.Post,Base,new {title=state.Title});
        state.ScriptId=Str(data,"scriptId"); save();
        await ConfirmTitle();
        var c=await Request(HttpMethod.Get,Project+"/content");
        Require(!c.TryGetProperty("files",out var f) || f.EnumerateArray().All(x=>Str(x,"name")=="appsscript" && Str(x,"type")=="JSON"),"NEW_PROJECT_NOT_EMPTY");
        state.Pending="UPLOAD_V1"; save(); report("New isolated project verified.");
        await Upload(1);
        state.Pending="CREATE_VERSION_1"; save();
        state.Version1=await CreateVersion(1); save();
        state.Pending="CREATE_DEPLOYMENT";save();
        var d=await Request(HttpMethod.Post,Project+"/deployments",new {versionNumber=state.Version1,manifestFileName="appsscript",description=Description});
        state.DeploymentId=Str(d,"deploymentId"); save();
        state.Url=ValidateDeployment(d,state.Version1); state.Active=1; save();
        await ConfirmDeployment(state.Version1);
        await Health(1); state.Pending="";state.Status="CREATED_VERIFIED";state.Verified++;save();
    }
    public async Task Verify()
    {
        Require(state.Pending.Length==0 && (state.Active is 1 or 2),"RECOVERY_REQUIRED");
        await ConfirmTitle();
        await ConfirmAssets(state.Version2>0 ? 2 : 1);
        await ConfirmAssets(state.Active,CurrentVersion);
        await ConfirmDeployment(CurrentVersion);await Health(state.Active);
        state.Status="VERIFIED_V"+state.Active;state.Verified++;save();
    }
    public async Task Upgrade()
    {
        Require(state.Pending.Length==0 && state.Active==1 && state.Version2==0,"NOT_READY_FOR_UPGRADE");
        await Verify();
        state.Pending="UPLOAD_V2";save();
        await Upload(2);
        state.Pending="CREATE_VERSION_2";save();
        state.Version2=await CreateVersion(2);save();
        await ConfirmDeployment(state.Version1);
        state.Pending="REPOINT_V2";save();
        await Repoint(state.Version2,2);
        state.Pending="";state.Status="UPGRADED_SAME_URL";state.Verified++;save();
    }
    public async Task Rollback()
    {
        Require(state.Pending.Length==0 && state.Active==2 && state.Version1>0,"NOT_READY_FOR_ROLLBACK");
        await Verify();await ConfirmAssets(1,state.Version1);
        state.Pending="REPOINT_V1";save();
        await Repoint(state.Version1,1);
        state.Pending="";state.Status="ROLLED_BACK_SAME_URL";state.Verified++;save();
    }
    async Task Repoint(int version,int variant)
    {
        var d=await Request(HttpMethod.Put,Deployment,new {deploymentConfig=new {scriptId=state.ScriptId,versionNumber=version,manifestFileName="appsscript",description=Description}});
        ValidateDeployment(d,version,state.DeploymentId,state.Url);
        await ConfirmDeployment(version);await Health(variant);state.Active=variant;save();
    }
}
