using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhoneProvisioning;
public sealed class ProbeFailure(string reason):Exception(reason);
public sealed class ProbeState
{
    public string Title {get;set;}="";
    public string ScriptId {get;set;}="";
    public string PrivateId {get;set;}="";
    public string PrivateUrl {get;set;}="";
    public string PublicId {get;set;}="";
    public string PublicUrl {get;set;}="";
    public int PrivateVersion {get;set;}
    public int PublicVersion {get;set;}
    public string Pending {get;set;}="";
    public string Status {get;set;}="READY";
    public int AuthSilent {get;set;}
    public int AuthInteractive {get;set;}
    public bool DeploymentsVerified {get;set;}
    public string EnrolCommitment {get;set;}="";
    public long EnrolDeadline {get;set;}
    public bool AwaitingSetup {get;set;}
    public int BrowserReturns {get;set;}
    public int ResumeChecks {get;set;}
}
public static class Transport
{
    public static readonly HttpClient Management=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(42)};
    static readonly HttpClient Anonymous=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(35)};
    public static bool IsEndpoint(string url,string id)
    {
        return Uri.TryCreate(url,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.Host=="script.google.com"&&u.IsDefaultPort&&u.UserInfo.Length==0&&u.Query.Length==0&&u.Fragment.Length==0&&u.AbsolutePath=="/macros/s/"+id+"/exec";
    }
    public static async Task<JsonElement> Web(string url,string? body=null)
    {
        var uri=new Uri(url);
        if(uri.Host!="script.google.com")throw new ProbeFailure("UNEXPECTED_ENDPOINT");
        for(int i=0;i<4;i++)
        {
            if(uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo.Length>0||!(uri.Host=="script.google.com"||uri.Host=="script.googleusercontent.com"))
                throw new ProbeFailure("UNEXPECTED_REDIRECT");
            using var req=new HttpRequestMessage(body is null?HttpMethod.Get:HttpMethod.Post,uri);
            if(body is not null)req.Content=new StringContent(body,Encoding.UTF8,"application/json");
            using var res=await Anonymous.SendAsync(req);
            if((int)res.StatusCode is 301 or 302 or 303)
            {
                if(res.Headers.Location is null)throw new ProbeFailure("REDIRECT_FAILED");
                uri=new Uri(uri,res.Headers.Location);body=null;continue;
            }
            if(!res.IsSuccessStatusCode||res.Content.Headers.ContentType?.MediaType!="application/json")throw new ProbeFailure("ENDPOINT_NOT_JSON");
            var raw=await res.Content.ReadAsStringAsync();
            if(raw.Length>16000)throw new ProbeFailure("RESPONSE_TOO_LARGE");
            using var d=JsonDocument.Parse(raw);return d.RootElement.Clone();
        }
        throw new ProbeFailure("REDIRECT_LIMIT");
    }
    public static async Task<bool> PrivateDenied(string url)
    {
        // Owner endpoint must not respond with its setup page to an anonymous request.
        using var r=await Anonymous.GetAsync(url);
        if((int)r.StatusCode is 401 or 403 or 404) return true;
        if(((int)r.StatusCode is 301 or 302 or 303) && r.Headers.Location is Uri u &&
            u.IsAbsoluteUri&&u.Scheme=="https"&&u.Host=="accounts.google.com")return true;
        if(r.IsSuccessStatusCode)
        {
            string html=await r.Content.ReadAsStringAsync();
            // Reject ambiguity instead of treating arbitrary HTML as an access-proof.
            return (html.Contains("accounts.google.com",StringComparison.OrdinalIgnoreCase)||html.Contains("You need access",StringComparison.OrdinalIgnoreCase))
                &&!html.Contains("Setting up your private space",StringComparison.Ordinal);
        }
        return false;
    }
}
public sealed class Provisioner(string token,ProbeState s,Action save,Action<string> report)
{
    const string Base="https://script.googleapis.com/v1/projects";
    const string Stage="SH-024C";
    const string PrivateDescription="SH-024C owner-only setup";
    const string PublicDescription="SH-024C automatic setup scoped status";
    static readonly string[] Scopes=["https://www.googleapis.com/auth/drive.file","https://www.googleapis.com/auth/userinfo.email","https://www.googleapis.com/auth/script.send_mail","https://www.googleapis.com/auth/script.scriptapp"];
    static string Asset(string filename)
    {
        var a=typeof(Provisioner).Assembly;
        using var stream=a.GetManifestResourceStream(a.GetManifestResourceNames().Single(n=>n.EndsWith(".Assets."+filename,StringComparison.Ordinal)))!;
        using var reader=new StreamReader(stream);return reader.ReadToEnd().TrimEnd();
    }
    static string Manifest(bool owner)=>JsonSerializer.Serialize(new {timeZone="Europe/London",exceptionLogging="STACKDRIVER",runtimeVersion="V8",
        dependencies=new {enabledAdvancedServices=new[]{new {userSymbol="Drive",serviceId="drive",version="v3"}}},
        oauthScopes=Scopes,webapp=new{access=owner?"MYSELF":"ANYONE_ANONYMOUS",executeAs=owner?"USER_ACCESSING":"USER_DEPLOYING"}});
    sealed record FileAsset(string name,string type,string source);
    FileAsset[] Files(bool owner)
    {
        Require(Regex.IsMatch(s.EnrolCommitment,@"\A[A-Za-z0-9+/]{43}=\z") && s.EnrolDeadline>0,"COMMITMENT_NOT_READY");
        var prefix="const ENROL_COMMITMENT="+JsonSerializer.Serialize(s.EnrolCommitment)+";\nconst ENROL_DEADLINE="+s.EnrolDeadline+";\n";
        List<FileAsset> files=[new("appsscript","JSON",Manifest(owner)),new("Code","SERVER_JS",prefix+Asset("Common.txt")+"\n"+Asset(owner?"Owner.txt":"Public.txt"))];
        if(owner)files.Add(new("Setup","HTML",Asset("Setup.txt")));return files.ToArray();
    }
    static string Str(JsonElement j,string p)=>j.GetProperty(p).GetString()??"";
    static void Require(bool b,string error){if(!b)throw new ProbeFailure(error);}
    static bool Safe(string s)=>Regex.IsMatch(s,@"\A[A-Za-z0-9_-]{10,200}\z");
    string Project=>Base+"/"+s.ScriptId;
    async Task<JsonElement> Req(HttpMethod method,string path,object? obj=null)
    {
        using var req=new HttpRequestMessage(method,path);req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
        if(obj is not null)req.Content=new StringContent(JsonSerializer.Serialize(obj),Encoding.UTF8,"application/json");
        using var r=await Transport.Management.SendAsync(req);
        var raw=await r.Content.ReadAsStringAsync();
        if(!r.IsSuccessStatusCode)
        {
            if((int)r.StatusCode==403&&raw.Contains("User has not enabled the Apps Script API",StringComparison.OrdinalIgnoreCase))throw new ProbeFailure("ACCOUNT_SCRIPT_API_DISABLED");
            throw new ProbeFailure("GOOGLE_HTTP_"+(int)r.StatusCode);
        }
        using var d=JsonDocument.Parse(raw);return d.RootElement.Clone();
    }
    static bool EqJson(JsonElement a,JsonElement b)
    {
        if(a.ValueKind!=b.ValueKind)return false;
        if(a.ValueKind==JsonValueKind.Object)return a.EnumerateObject().Count()==b.EnumerateObject().Count()&&a.EnumerateObject().All(p=>b.TryGetProperty(p.Name,out var q)&&EqJson(p.Value,q));
        if(a.ValueKind==JsonValueKind.Array)return a.GetArrayLength()==b.GetArrayLength()&&a.EnumerateArray().Zip(b.EnumerateArray()).All(p=>EqJson(p.First,p.Second));
        return a.GetRawText()==b.GetRawText();
    }
    async Task VerifyTitle()
    {
        Require(Safe(s.ScriptId)&&s.Title.StartsWith("In-My-Absence-AutoSetup-Probe-",StringComparison.Ordinal),"INVALID_LOCAL_PROJECT");
        var j=await Req(HttpMethod.Get,Project);
        Require(Str(j,"scriptId")==s.ScriptId&&Str(j,"title")==s.Title,"PROJECT_IDENTITY_MISMATCH");
    }
    async Task VerifyAssets(bool owner,int version=0)
    {
        var j=await Req(HttpMethod.Get,Project+"/content"+(version==0?"":"?versionNumber="+version));
        var returned=j.GetProperty("files").EnumerateArray().ToArray();
        var expected=Files(owner);Require(returned.Length==expected.Length,"FILES_MISMATCH");
        foreach(var f in expected)
        {
            var r=returned.Single(x=>Str(x,"name")==f.name);
            Require(Str(r,"type")==f.type,"FILE_TYPE_MISMATCH");
            if(f.type=="JSON")
            {
                using var a=JsonDocument.Parse(Str(r,"source"));using var b=JsonDocument.Parse(f.source);
                Require(EqJson(a.RootElement,b.RootElement),"MANIFEST_MISMATCH");
            }else Require(Str(r,"source").TrimEnd()==f.source.TrimEnd(),"SOURCE_MISMATCH");
        }
    }
    async Task<int> UploadAndVersion(bool owner)
    {
        s.Pending=owner?"UPLOAD_OWNER":"UPLOAD_PUBLIC";save();
        await Req(HttpMethod.Put,Project+"/content",new {files=Files(owner)});
        await VerifyAssets(owner);
        s.Pending=owner?"VERSION_OWNER":"VERSION_PUBLIC";save();
        var ver=await Req(HttpMethod.Post,Project+"/versions",new {description=owner?PrivateDescription:PublicDescription});
        int number=ver.GetProperty("versionNumber").GetInt32();Require(number>0,"VERSION_MISSING");
        await VerifyAssets(owner,number);return number;
    }
    string ValidateDeployment(JsonElement d,bool owner,int ver,string id="")
    {
        var remote=Str(d,"deploymentId");Require(Safe(remote)&&(id.Length==0||id==remote),"DEPLOYMENT_ID_MISMATCH");
        var c=d.GetProperty("deploymentConfig");
        Require(c.GetProperty("versionNumber").GetInt32()==ver&&Str(c,"manifestFileName")=="appsscript"&&Str(c,"description")== (owner?PrivateDescription:PublicDescription),"DEPLOYMENT_CONFIG_MISMATCH");
        var web=d.GetProperty("entryPoints").EnumerateArray().Single(x=>Str(x,"entryPointType")=="WEB_APP").GetProperty("webApp");
        var cfg=web.GetProperty("entryPointConfig");
        Require(Str(cfg,"access")== (owner?"MYSELF":"ANYONE_ANONYMOUS")&&Str(cfg,"executeAs")== (owner?"USER_ACCESSING":"USER_DEPLOYING"),"UNEXPECTED_ACCESS");
        string url=Str(web,"url");Require(Transport.IsEndpoint(url,remote),"ENDPOINT_MISMATCH");return url;
    }
    async Task Deploy(bool owner,int ver)
    {
        s.Pending=owner?"DEPLOY_OWNER":"DEPLOY_PUBLIC";save();
        var d=await Req(HttpMethod.Post,Project+"/deployments",new {versionNumber=ver,manifestFileName="appsscript",description=owner?PrivateDescription:PublicDescription});
        if(owner){s.PrivateId=Str(d,"deploymentId");save();s.PrivateUrl=ValidateDeployment(d,true,ver);}
        else {s.PublicId=Str(d,"deploymentId");save();s.PublicUrl=ValidateDeployment(d,false,ver);}
        save();
    }
    public async Task Create()
    {
        Require(s.Title.Length==0&&s.Pending.Length==0,"ALREADY_ATTEMPTED");
        s.Title="In-My-Absence-AutoSetup-Probe-"+Guid.NewGuid().ToString("N")[..12];s.Pending="CREATE_PROJECT";save();
        var j=await Req(HttpMethod.Post,Base,new{title=s.Title});s.ScriptId=Str(j,"scriptId");save();
        await VerifyTitle();
        var f=await Req(HttpMethod.Get,Project+"/content");
        Require(!f.TryGetProperty("files",out var list)||list.EnumerateArray().All(x=>Str(x,"name")=="appsscript"&&Str(x,"type")=="JSON"),"PROJECT_NOT_EMPTY");
        report("Creating separate private owner setup.");s.PrivateVersion=await UploadAndVersion(true);save();await Deploy(true,s.PrivateVersion);
        report("Creating separate public signed endpoint.");s.PublicVersion=await UploadAndVersion(false);save();await Deploy(false,s.PublicVersion);
        s.Pending="VERIFY_DEPLOYMENTS";save();
        await VerifyDeployments();s.Pending="";s.Status="WAITING_FOR_GOOGLE";s.DeploymentsVerified=true;s.AwaitingSetup=true;save();
    }
    async Task VerifyDeployments()
    {
        await VerifyTitle();await VerifyAssets(true,s.PrivateVersion); await VerifyAssets(false,s.PublicVersion);await VerifyAssets(false);
        Require(Safe(s.PublicId)&&Safe(s.PrivateId)&&s.PrivateId!=s.PublicId,"DEPLOYMENT_IDS_INVALID");
        var priv=await Req(HttpMethod.Get,Project+"/deployments/"+s.PrivateId);
        var pub=await Req(HttpMethod.Get,Project+"/deployments/"+s.PublicId);
        Require(ValidateDeployment(priv,true,s.PrivateVersion,s.PrivateId)==s.PrivateUrl&&ValidateDeployment(pub,false,s.PublicVersion,s.PublicId)==s.PublicUrl,"DEPLOYMENT_URL_CHANGED");
        // Public executor may not have granted runtime permissions yet. Configuration/source proof is distinct from runtime verification.
    }
}
