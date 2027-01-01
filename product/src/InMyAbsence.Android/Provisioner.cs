using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using InMyAbsence.Core;

namespace InMyAbsence.AndroidApp;
public sealed class ProbeFailure(string reason):Exception(reason);
public sealed class BackendState
{
    public string Title {get;set;}="";
    public string OnboardingActivityChoice {get;set;}="";
    public string ScriptId {get;set;}="";
    public string PrivateId {get;set;}="";
    public string PrivateUrl {get;set;}="";
    public string PublicId {get;set;}="";
    public string PublicUrl {get;set;}="";
    public int PrivateVersion {get;set;}
    public int SetupUiRevision {get;set;}
    public int PublicVersion {get;set;}
    public int PublicRevision {get;set;}
    public int PrivateRevision {get;set;}
    public bool DeliveryUpgradeRequested {get;set;}
    public bool DeliveryAwaitingConsent {get;set;}
    public bool DeliveryAccessConfirmed {get;set;}
    public bool DeliveryStorageAccessConfirmed {get;set;}
    public string DeliveryError {get;set;}="";
    public bool IntegratedOnboarding {get;set;}
    public int IntegratedOwnerVersion {get;set;}
    public int IntegratedPublicVersion {get;set;}
    public string IntegratedVersionPendingRole {get;set;}="";
    public string IntegratedVersionMarker {get;set;}="";
    public int PlainPublicVersion {get;set;}
    public string PlainVersionPendingRole {get;set;}="";
    public string PlainVersionMarker {get;set;}="";
    public int ComposerPublicVersion {get;set;}
    public string ComposerVersionPendingRole {get;set;}="";
    public string ComposerVersionMarker {get;set;}="";
    public int StorageRepairPublicVersion {get;set;}
    public string StorageRepairVersionPendingRole {get;set;}="";
    public string StorageRepairVersionMarker {get;set;}="";
    [System.Text.Json.Serialization.JsonIgnore]
    public bool BlockingDeliverySync=>DeliveryAwaitingConsent&&!DeliveryStorageAccessConfirmed;
    public int DeliveryOwnerVersion {get;set;}
    public int DeliveryPublicVersion {get;set;}
    public string DeliveryVersionPendingRole {get;set;}="";
    public string DeliveryVersionMarker {get;set;}="";
    public bool WorkspaceUpgradeRequested {get;set;}
    public int WorkspaceUpgradeVersion {get;set;}
    public bool WorkspaceVersionPending {get;set;}
    public string WorkspaceVersionMarker {get;set;}="";
    public string Pending {get;set;}="";
    public string Status {get;set;}="READY";
    public int AuthSilent {get;set;}
    public int AuthInteractive {get;set;}
    public int AuthCacheClears {get;set;}
    public int AuthCacheClearFailures {get;set;}
    public bool DeploymentsVerified {get;set;}
    public string EnrolCommitment {get;set;}="";
    public long EnrolDeadline {get;set;}
    public bool AwaitingSetup {get;set;}
    public int BrowserReturns {get;set;}
    public int ResumeChecks {get;set;}
    // Durable terminal workflow. CloseRequested blocks all normal preview traffic,
    // including background workers, before any remote mutation.
    public bool CloseRequested {get;set;}
    public int CloseVersion {get;set;}
    public bool CloseVersionPending {get;set;}
    public string ClosePrepareStage {get;set;}="";
    public string ClosePrepareVersionKind {get;set;}="";
    public bool ClosePrepareManifestMatches {get;set;}
    public bool ClosePrepareDescriptionMatches {get;set;}
    public bool ClosePrepareIdentityMatches {get;set;}
    public bool ClosePrepareEndpointMatches {get;set;}
    public bool ClosePrepareSourceVerified {get;set;}
    public int ClosePrepareReadbacks {get;set;}
    public string CloseArchiveTarget {get;set;}="";
    public string CloseArchiveVersionKind {get;set;}="";
    public bool CloseArchiveManifestMatches {get;set;}
    public bool CloseArchiveDescriptionMatches {get;set;}
    public bool CloseArchiveIdentityMatches {get;set;}
    public bool CloseArchiveSourceVerified {get;set;}
    public int CloseArchiveReadbacks {get;set;}
    public bool ClosePublicDeleteAcknowledged {get;set;}
    public bool ClosePrivateDeleteAcknowledged {get;set;}
    public bool CloseServerConfirmed {get;set;}
    public bool CloseRuntimeAttempted {get;set;}
    public bool CloseRuntimeRevoked {get;set;}
    public bool ClosePublicArchived {get;set;}
    public bool ClosePrivateArchived {get;set;}
    public bool CloseManagementAttempted {get;set;}
    public bool CloseManagementRevoked {get;set;}
    public bool ClosePermissionsOwnerConfirmed {get;set;}
    public bool CloseCompleted {get;set;}
    public bool CanRetryRejectedCreate()=>SetupRecoveryRules.CanRetryRejectedCreate(Status,Pending,Title,
        ScriptId.Length>0||PrivateId.Length>0||PublicId.Length>0||PrivateUrl.Length>0||PublicUrl.Length>0||
        PrivateVersion>0||PublicVersion>0||DeploymentsVerified||AwaitingSetup,CloseRequested);
}
public static class Transport
{
    public static readonly HttpClient Management=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(42)};
    static readonly HttpClient Anonymous=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(35)};
    static readonly HttpClient LargeWorkspace=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(120)};
    public static bool IsEndpoint(string url,string id)
    {
        return Uri.TryCreate(url,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.Host=="script.google.com"&&u.IsDefaultPort&&u.UserInfo.Length==0&&u.Query.Length==0&&u.Fragment.Length==0&&u.AbsolutePath=="/macros/s/"+id+"/exec";
    }
    public static async Task<JsonElement> Web(string url,string? body=null,bool largeWorkspace=false)
    {
        var uri=new Uri(url);
        if(uri.Host!="script.google.com")throw new ProbeFailure("UNEXPECTED_ENDPOINT");
        for(int i=0;i<4;i++)
        {
            if(uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo.Length>0||!(uri.Host=="script.google.com"||uri.Host=="script.googleusercontent.com"))
                throw new ProbeFailure("UNEXPECTED_REDIRECT");
            using var req=new HttpRequestMessage(body is null?HttpMethod.Get:HttpMethod.Post,uri);
            if(body is not null)req.Content=new StringContent(body,Encoding.UTF8,"application/json");
            using var res=await (largeWorkspace?LargeWorkspace:Anonymous).SendAsync(req);
            if((int)res.StatusCode is 301 or 302 or 303)
            {
                if(res.Headers.Location is null)throw new ProbeFailure("REDIRECT_FAILED");
                uri=new Uri(uri,res.Headers.Location);body=null;continue;
            }
            if(RecoveryRules.TransientHttp((int)res.StatusCode))throw new ProbeFailure("TEMPORARY_HTTP_"+(int)res.StatusCode);
            if(!res.IsSuccessStatusCode||res.Content.Headers.ContentType?.MediaType!="application/json")throw new ProbeFailure("ENDPOINT_NOT_JSON");
            var raw=await res.Content.ReadAsStringAsync();
            if(raw.Length>16000)throw new ProbeFailure("RESPONSE_TOO_LARGE");
            using var d=JsonDocument.Parse(raw);return d.RootElement.Clone();
        }
        throw new ProbeFailure("REDIRECT_LIMIT");
    }
    // OAuth token exists only in memory; never persist, log, or place it in a URL.
    public static async Task RevokeManagement(string token)
    {
        using var body=new FormUrlEncodedContent(new Dictionary<string,string>{{"token",token}});
        using var response=await Management.PostAsync("https://oauth2.googleapis.com/revoke",body);
        if((int)response.StatusCode!=200)throw new ProbeFailure("MANAGEMENT_REVOCATION_NOT_CONFIRMED");
    }
    public static async Task<bool> PrivateDenied(string url)
    {
        // Owner endpoint must not respond with its setup page to an anonymous request.
        using var r=await Anonymous.GetAsync(url);
        if(RecoveryRules.TransientHttp((int)r.StatusCode))throw new ProbeFailure("TEMPORARY_HTTP_"+(int)r.StatusCode);
        if((int)r.StatusCode is 401 or 403 or 404) return true;
        if(((int)r.StatusCode is 301 or 302 or 303) && r.Headers.Location is Uri u &&
            u.IsAbsoluteUri&&u.Scheme=="https"&&u.Host=="accounts.google.com")return true;
        if(r.IsSuccessStatusCode)
        {
            string html=await r.Content.ReadAsStringAsync();
            // Reject ambiguity instead of treating arbitrary HTML as an access-proof.
            return (html.Contains("accounts.google.com",StringComparison.OrdinalIgnoreCase)||html.Contains("You need access",StringComparison.OrdinalIgnoreCase))
                &&!SetupPresentationRules.LooksLikeSetupPage(html);
        }
        return false;
    }
}
public sealed class Provisioner(string token,BackendState s,Action save,Action<string> report,Func<string,Task<string>>? refreshToken=null)
{
    const string Base="https://script.googleapis.com/v1/projects";
    const string Stage="IMA-1";
    const string PrivateDescription="IMA-1 owner-only setup";
    const string PublicDescription="IMA-1 automatic setup scoped status";
    static readonly string[] Scopes=["https://www.googleapis.com/auth/drive.file","https://www.googleapis.com/auth/userinfo.email","https://www.googleapis.com/auth/script.send_mail","https://www.googleapis.com/auth/script.scriptapp"];
    static string Asset(string filename)
    {
        var a=typeof(Provisioner).Assembly;
        using var stream=a.GetManifestResourceStream(a.GetManifestResourceNames().Single(n=>n.EndsWith(".Assets."+filename,StringComparison.Ordinal)))!;
        using var reader=new StreamReader(stream);return reader.ReadToEnd().TrimEnd();
    }
    static string Manifest(bool owner,int revision=0)=>JsonSerializer.Serialize(new {timeZone="Europe/London",exceptionLogging="STACKDRIVER",runtimeVersion="V8",
        dependencies=new {enabledAdvancedServices=new[]{new {userSymbol="Drive",serviceId="drive",version="v3"}}},
        oauthScopes=revision>=2?Scopes.Append("https://www.googleapis.com/auth/script.external_request").ToArray():Scopes,webapp=new{access=owner?"MYSELF":"ANYONE_ANONYMOUS",executeAs=owner?"USER_ACCESSING":"USER_DEPLOYING"}});
    sealed record FileAsset(string name,string type,string source);
    FileAsset[] Files(bool owner,int? revision=null)
    {
        Require(Regex.IsMatch(s.EnrolCommitment,@"\A[A-Za-z0-9+/]{43}=\z") && s.EnrolDeadline>0,"COMMITMENT_NOT_READY");
        var prefix="const ENROL_COMMITMENT="+JsonSerializer.Serialize(s.EnrolCommitment)+";\nconst ENROL_DEADLINE="+s.EnrolDeadline+";\n";
        int rev=revision??(owner?s.PrivateRevision:s.PublicRevision);
        Require(owner?rev is 0 or 2 or 3:rev is 0 or 1 or 2 or 3 or 4 or 5 or 6,"DEPLOYMENT_REVISION_INVALID");
        string code=prefix+Asset("Common.txt")+"\n"+Asset(owner?(rev==3?"OwnerIntegrated.txt":rev==2?"OwnerDelivery.txt":"Owner.txt"):rev>=5?"PublicComposer.txt":rev==4?"PublicRepair.txt":rev==3?"PublicIntegrated.txt":rev==2?"PublicDelivery.txt":rev==1?"PublicWorkspace.txt":"Public.txt");
        if(!owner&&rev==1||rev>=2)code+="\n"+Asset(rev>=5?"WorkspaceComposer.txt":rev==4?"WorkspaceRepair.txt":"Workspace.txt")+"\n"+Asset("Schedule.txt");
        if(rev>=2)code+="\n"+Asset("Sjcl.txt")+"\n"+Asset(rev==6?"DeliveryPlain.txt":rev==5?"DeliveryComposer.txt":rev>=3?"DeliveryIntegrated.txt":"Delivery.txt");
        List<FileAsset> files=[new("appsscript","JSON",Manifest(owner,rev)),new("Code","SERVER_JS",code)];
        if(owner)files.Add(new("Setup","HTML",Asset(rev==3?"SetupIntegrated.txt":rev==2?"DeliverySetup.txt":SetupPresentationRules.AssetName(s.SetupUiRevision))));
        return files.ToArray();
    }
    static string Str(JsonElement j,string p)=>j.GetProperty(p).GetString()??"";
    static void Require(bool b,string error){if(!b)throw new ProbeFailure(error);}
    static bool Safe(string s)=>Regex.IsMatch(s,@"\A[A-Za-z0-9_-]{10,200}\z");
    string Project=>Base+"/"+s.ScriptId;
    string activeToken=token;
    public string CurrentToken=>activeToken;
    async Task<JsonElement> Req(HttpMethod method,string path,object? obj=null)
    {
        // The initial create has its own durable, exact 401 recovery fence.
        // For later operations only a definitive 401 permits a fresh-token replay.
        bool initial=method==HttpMethod.Post&&path==Base;
        bool refreshed=false;
        return await Recovery.Run(async()=>
        {
            try{return await ReqOnce(method,path,obj);}
            catch(ProbeFailure e) when(e.Message=="GOOGLE_HTTP_401"&&!initial&&!refreshed&&refreshToken is not null)
            {
                refreshed=true;activeToken=await refreshToken(activeToken);
                return await ReqOnce(method,path,obj);
            }
        },e=>RecoveryRules.CanRepeatManagement(method.Method)&&Recovery.IsTransient(e),
            ()=>report("Waiting for Google to respond…"));
    }
    async Task<JsonElement> ReqOnce(HttpMethod method,string path,object? obj)
    {
        using var req=new HttpRequestMessage(method,path);req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",activeToken);
        if(method==HttpMethod.Get)req.Headers.CacheControl=new CacheControlHeaderValue{NoCache=true,NoStore=true};
        if(obj is not null)req.Content=new StringContent(JsonSerializer.Serialize(obj),Encoding.UTF8,"application/json");
        using var r=await Transport.Management.SendAsync(req);
        var raw=await r.Content.ReadAsStringAsync();
        if(!r.IsSuccessStatusCode)
        {
            if((int)r.StatusCode==403&&raw.Contains("User has not enabled the Apps Script API",StringComparison.OrdinalIgnoreCase))throw new ProbeFailure("ACCOUNT_SCRIPT_API_DISABLED");
            throw new ProbeFailure("GOOGLE_HTTP_"+(int)r.StatusCode);
        }
        using var d=JsonDocument.Parse(string.IsNullOrWhiteSpace(raw)?"{}":raw);return d.RootElement.Clone();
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
        Require(Safe(s.ScriptId)&&SetupRecoveryRules.IsPreviewTitle(s.Title),"INVALID_LOCAL_PROJECT");
        var j=await Req(HttpMethod.Get,Project);
        Require(Str(j,"scriptId")==s.ScriptId&&Str(j,"title")==s.Title,"PROJECT_IDENTITY_MISMATCH");
    }
    Task VerifyAssets(bool owner,int version=0)=>VerifyFiles(Files(owner),version);
    async Task VerifyFiles(FileAsset[] expected,int version=0)
    {
        var j=await Req(HttpMethod.Get,Project+"/content"+(version==0?"":"?versionNumber="+version));
        var returned=j.GetProperty("files").EnumerateArray().ToArray();
        Require(returned.Length==expected.Length,"FILES_MISMATCH");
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
    string ValidateDeployment(JsonElement d,bool owner,int ver,string id="",bool checkDescription=true)
    {
        var remote=Str(d,"deploymentId");Require(Safe(remote)&&(id.Length==0||id==remote),"DEPLOYMENT_ID_MISMATCH");
        var c=d.GetProperty("deploymentConfig");
        Require(c.GetProperty("versionNumber").GetInt32()==ver&&Str(c,"manifestFileName")=="appsscript"&&(!checkDescription||Str(c,"description")== (owner?PrivateDescription:PublicDescription)),"DEPLOYMENT_CONFIG_MISMATCH");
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
        bool retry=s.CanRetryRejectedCreate();
        Require(!s.CloseRequested&&(retry||(s.Title.Length==0&&s.Pending.Length==0)),"ALREADY_ATTEMPTED");
        if(!retry)s.Title=SetupRecoveryRules.NewTitlePrefix+Guid.NewGuid().ToString("N")[..12];
        // Before EACH POST, replace the retryable status with an unresolved-write fence.
        // A crash or timeout cannot look like a definite HTTP 401 on the next launch.
        s.SetupUiRevision=SetupPresentationRules.CurrentRevision;
        // One full set of runtime scopes and features from the first deployment.
        s.PrivateRevision=3;s.PublicRevision=6;s.IntegratedOnboarding=true;
        s.WorkspaceUpgradeRequested=true;s.DeliveryUpgradeRequested=true;s.DeliveryAwaitingConsent=true;
        s.DeliveryStorageAccessConfirmed=false;s.DeliveryAccessConfirmed=false;
        s.Pending="CREATE_PROJECT";s.Status="CREATING_PROJECT";save();
        JsonElement j;
        try{j=await Req(HttpMethod.Post,Base,new{title=s.Title});}
        catch(ProbeFailure e) when(e.Message=="GOOGLE_HTTP_401")
        {
            // A 401 from this authenticated HTTPS API is a definite authentication
            // rejection; unlike a timeout/5xx, this request did not create a project.
            s.Status="GOOGLE_HTTP_401";save();throw;
        }
        s.ScriptId=Str(j,"scriptId");save();
        await VerifyTitle();
        var f=await Req(HttpMethod.Get,Project+"/content");
        Require(!f.TryGetProperty("files",out var list)||list.EnumerateArray().All(x=>Str(x,"name")=="appsscript"&&Str(x,"type")=="JSON"),"PROJECT_NOT_EMPTY");
        report("In My Absence is being set up privately on your Google account.");s.PrivateVersion=await UploadAndVersion(true);save();await Deploy(true,s.PrivateVersion);
        report("Getting everything ready…");s.PublicVersion=await UploadAndVersion(false);save();await Deploy(false,s.PublicVersion);
        s.Pending="VERIFY_DEPLOYMENTS";save();
        await VerifyDeployments();s.Pending="";s.Status="WAITING_FOR_GOOGLE";s.DeploymentsVerified=true;s.AwaitingSetup=true;save();
    }
    // Only explicitly requested workspace upgrade; verify existing immutable source and URLs.
    // No new deployment or scopes. If version creation response is lost, recover by exact
    // unique description + immutable source; never blindly repeat an ambiguous create.
    public async Task UpgradeWorkspace()
    {
        Require(!s.CloseRequested&&s.WorkspaceUpgradeRequested&&s.DeploymentsVerified&&!s.AwaitingSetup&&
            s.Pending.Length==0&&s.Status=="SETUP_COMPLETE"&&s.PublicRevision is 0 or 1,"WORKSPACE_UPGRADE_BLOCKED");
        if(s.PublicRevision==1)return;
        await VerifyTitle();await VerifyAssets(true,s.PrivateVersion);await VerifyFiles(Files(false,0),s.PublicVersion);
        var priv=await Req(HttpMethod.Get,Project+"/deployments/"+s.PrivateId);
        Require(ValidateDeployment(priv,true,s.PrivateVersion,s.PrivateId,false)==s.PrivateUrl,"ENDPOINT_MISMATCH");
        string path=Project+"/deployments/"+s.PublicId;
        var pub=await Req(HttpMethod.Get,path);
        int current=pub.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32();
        Require(current==s.PublicVersion||(s.WorkspaceUpgradeVersion>0&&current==s.WorkspaceUpgradeVersion),"WORKSPACE_DEPLOYMENT_CHANGED");
        Require(ValidateDeployment(pub,false,current,s.PublicId,false)==s.PublicUrl,"ENDPOINT_MISMATCH");
        var target=Files(false,1);
        if(s.WorkspaceUpgradeVersion==0)
        {
            if(s.WorkspaceVersionPending)
            {
                Require(s.WorkspaceVersionMarker.StartsWith("IMA workspace upgrade ",StringComparison.Ordinal),"WORKSPACE_VERSION_MARKER_INVALID");
                var versions=await Req(HttpMethod.Get,Project+"/versions?pageSize=50");
                Require(!versions.TryGetProperty("nextPageToken",out var next)||string.IsNullOrEmpty(next.GetString()),"WORKSPACE_VERSION_LIST_INCOMPLETE");
                var matches=versions.GetProperty("versions").EnumerateArray().Where(v=>v.TryGetProperty("description",out var d)&&d.GetString()==s.WorkspaceVersionMarker).ToArray();
                Require(matches.Length==1,"WORKSPACE_VERSION_UNCONFIRMED");
                int recovered=matches[0].GetProperty("versionNumber").GetInt32();
                await VerifyFiles(target,recovered);s.WorkspaceUpgradeVersion=recovered;s.WorkspaceVersionPending=false;save();
            }
            else
            {
                try{await VerifyFiles(Files(false,0));}catch(ProbeFailure){await VerifyFiles(target);}
                report("Updating In My Absence on your Google account…");
                await Req(HttpMethod.Put,Project+"/content",new {files=target});
                await VerifyFiles(target);
                s.WorkspaceVersionMarker="IMA workspace upgrade "+Guid.NewGuid().ToString("N");
                s.WorkspaceVersionPending=true;save();
                JsonElement ver;
                try{ver=await Req(HttpMethod.Post,Project+"/versions",new{description=s.WorkspaceVersionMarker});}
                catch(ProbeFailure e) when(e.Message=="GOOGLE_HTTP_401"){s.WorkspaceVersionPending=false;save();throw;}
                int number=ver.GetProperty("versionNumber").GetInt32();Require(number>0,"WORKSPACE_VERSION_INVALID");
                await VerifyFiles(target,number);s.WorkspaceUpgradeVersion=number;s.WorkspaceVersionPending=false;save();
            }
        }
        await VerifyFiles(target,s.WorkspaceUpgradeVersion);
        if(current!=s.WorkspaceUpgradeVersion)
            await Req(HttpMethod.Put,path,new{deploymentConfig=new{scriptId=s.ScriptId,versionNumber=s.WorkspaceUpgradeVersion,manifestFileName="appsscript",description=PublicDescription}});
        await Recovery.Run(async()=>{
            var observed=await Req(HttpMethod.Get,path);
            Require(ValidateDeployment(observed,false,s.WorkspaceUpgradeVersion,s.PublicId,false)==s.PublicUrl,"WORKSPACE_DEPLOYMENT_UNCONFIRMED");
        },e=>Recovery.IsTransient(e)||e is ProbeFailure p&&p.Message=="DEPLOYMENT_CONFIG_MISMATCH",
        ()=>report("Waiting for Google to confirm the update…"));
        s.PublicVersion=s.WorkspaceUpgradeVersion;s.PublicRevision=1;save();
    }
    async Task VerifyDeliveryHead()
    {
        // Only exact known HEAD states from this product's two-stage migration.
        var candidates=new[]{Files(false,0),Files(false,1),Files(true,0),Files(true,2),Files(false,2),Files(true,3),Files(false,3),Files(false,4),Files(false,5),Files(false,6)};
        foreach(var candidate in candidates)
        {
            try{await VerifyFiles(candidate);return;}
            catch(ProbeFailure e) when(e.Message is "FILES_MISMATCH" or "FILE_TYPE_MISMATCH" or "MANIFEST_MISMATCH" or "SOURCE_MISMATCH"){}
        }
        throw new ProbeFailure("DELIVERY_HEAD_UNVERIFIED");
    }
    public async Task UpgradeDelivery()
    {
        Require(!s.CloseRequested&&s.DeliveryUpgradeRequested&&s.DeploymentsVerified&&s.Pending.Length==0&&s.Status=="SETUP_COMPLETE"&&
            s.PublicRevision is 0 or 1 or 2 or 3 or 4 or 5 or 6&&s.PrivateRevision is 0 or 2 or 3,"DELIVERY_UPGRADE_BLOCKED");
        await VerifyTitle();await VerifyAssets(true,s.PrivateVersion);await VerifyAssets(false,s.PublicVersion);
        // Complete any old immutable migration whose write was interrupted before
        // creating revision 3. Never start a second project or deployment.
        if((s.PublicRevision==0&&s.WorkspaceUpgradeVersion>0)||s.WorkspaceVersionPending)await UpgradeWorkspace();
        if(s.DeliveryVersionPendingRole.Length>0||
           s.DeliveryOwnerVersion>0&&s.PrivateRevision<2||s.DeliveryPublicVersion>0&&s.PublicRevision<2)
        {
            await UpgradeDeliveryRole(true,2);await UpgradeDeliveryRole(false,2);
        }
        if(s.IntegratedVersionPendingRole.Length>0||s.IntegratedOwnerVersion>0&&s.PrivateRevision<3||s.IntegratedPublicVersion>0&&s.PublicRevision<3)
        {
            await UpgradeDeliveryRole(true,3);await UpgradeDeliveryRole(false,3);
        }
        await UpgradeDeliveryRole(true,3);
        if(s.PublicRevision<4)await UpgradeDeliveryRole(false,4);
        // Finish a recorded interrupted revision 5, but skip it on ordinary revision 4 upgrades.
        if(s.PublicRevision<5&&(s.ComposerVersionPendingRole.Length>0||s.ComposerPublicVersion>0))await UpgradeDeliveryRole(false,5);
        await UpgradeDeliveryRole(false,6);
        s.WorkspaceUpgradeRequested=true;s.DeliveryAwaitingConsent=true;save();
    }
    int TargetVersion(bool owner,int revision)=>revision==6?(owner?0:s.PlainPublicVersion):revision==5?(owner?0:s.ComposerPublicVersion):revision==4?(owner?0:s.StorageRepairPublicVersion):revision==2?
        (owner?s.DeliveryOwnerVersion:s.DeliveryPublicVersion):(owner?s.IntegratedOwnerVersion:s.IntegratedPublicVersion);
    void RecordTargetVersion(bool owner,int revision,int value)
    {
        if(revision==2){if(owner)s.DeliveryOwnerVersion=value;else s.DeliveryPublicVersion=value;}
        else if(revision==3){if(owner)s.IntegratedOwnerVersion=value;else s.IntegratedPublicVersion=value;}
        else if(revision==4){Require(!owner,"DEPLOYMENT_REVISION_INVALID");s.StorageRepairPublicVersion=value;}
        else if(revision==5){Require(!owner,"DEPLOYMENT_REVISION_INVALID");s.ComposerPublicVersion=value;}
        else{Require(!owner&&revision==6,"DEPLOYMENT_REVISION_INVALID");s.PlainPublicVersion=value;}
    }
    string PendingRole(int revision)=>revision==6?s.PlainVersionPendingRole:revision==5?s.ComposerVersionPendingRole:revision==4?s.StorageRepairVersionPendingRole:revision==2?s.DeliveryVersionPendingRole:s.IntegratedVersionPendingRole;
    string VersionMarker(int revision)=>revision==6?s.PlainVersionMarker:revision==5?s.ComposerVersionMarker:revision==4?s.StorageRepairVersionMarker:revision==2?s.DeliveryVersionMarker:s.IntegratedVersionMarker;
    void RecordPending(int revision,string role,string marker)
    {
        if(revision==2){s.DeliveryVersionPendingRole=role;s.DeliveryVersionMarker=marker;}
        else if(revision==3){s.IntegratedVersionPendingRole=role;s.IntegratedVersionMarker=marker;}
        else if(revision==4){s.StorageRepairVersionPendingRole=role;s.StorageRepairVersionMarker=marker;}
        else if(revision==5){s.ComposerVersionPendingRole=role;s.ComposerVersionMarker=marker;}
        else{Require(revision==6,"DEPLOYMENT_REVISION_INVALID");s.PlainVersionPendingRole=role;s.PlainVersionMarker=marker;}
    }
    async Task UpgradeDeliveryRole(bool owner,int revision)
    {
        int oldVersion=owner?s.PrivateVersion:s.PublicVersion;
        int oldRevision=owner?s.PrivateRevision:s.PublicRevision;
        string id=owner?s.PrivateId:s.PublicId,url=owner?s.PrivateUrl:s.PublicUrl;
        string role=owner?"OWNER":"PUBLIC",path=Project+"/deployments/"+id;
        var remote=await Req(HttpMethod.Get,path);
        int current=remote.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32();
        int targetVersion=TargetVersion(owner,revision);
        Require(current==oldVersion||(targetVersion>0&&current==targetVersion),"DELIVERY_DEPLOYMENT_CHANGED");
        Require(ValidateDeployment(remote,owner,current,id,false)==url,"ENDPOINT_MISMATCH");
        if(oldRevision>=revision){Require(current==oldVersion,"DELIVERY_DEPLOYMENT_CHANGED");return;}
        var target=Files(owner,revision);
        string markerPrefix=(revision==6?"IMA plain text ":revision==5?"IMA composer ":revision==4?"IMA storage repair ":revision==2?"IMA delivery ":"IMA integrated ")+role+" ";
        if(targetVersion==0)
        {
            if(PendingRole(revision).Length>0)
            {
                Require(PendingRole(revision)==role&&VersionMarker(revision).StartsWith(markerPrefix,StringComparison.Ordinal),"DELIVERY_VERSION_MARKER_INVALID");
                var versions=await Req(HttpMethod.Get,Project+"/versions?pageSize=50");
                Require(!versions.TryGetProperty("nextPageToken",out var n)||string.IsNullOrEmpty(n.GetString()),"DELIVERY_VERSION_LIST_INCOMPLETE");
                var found=versions.GetProperty("versions").EnumerateArray().Where(v=>v.TryGetProperty("description",out var d)&&d.GetString()==VersionMarker(revision)).ToArray();
                Require(found.Length==1,"DELIVERY_VERSION_UNCONFIRMED");
                targetVersion=found[0].GetProperty("versionNumber").GetInt32();
            }
            else
            {
                await VerifyDeliveryHead();
                report("Updating In My Absence on your Google account…");
                await Req(HttpMethod.Put,Project+"/content",new{files=target});
                await VerifyFiles(target);
                RecordPending(revision,role,markerPrefix+Guid.NewGuid().ToString("N"));save();
                JsonElement ver;
                try{ver=await Req(HttpMethod.Post,Project+"/versions",new{description=VersionMarker(revision)});}
                catch(ProbeFailure e) when(e.Message=="GOOGLE_HTTP_401"){RecordPending(revision,"","");save();throw;}
                targetVersion=ver.GetProperty("versionNumber").GetInt32();
            }
            Require(targetVersion>0,"DELIVERY_VERSION_INVALID");await VerifyFiles(target,targetVersion);
            RecordTargetVersion(owner,revision,targetVersion);RecordPending(revision,"","");save();
        }
        await VerifyFiles(target,targetVersion);
        if(current!=targetVersion)await Req(HttpMethod.Put,path,new{deploymentConfig=new{scriptId=s.ScriptId,versionNumber=targetVersion,manifestFileName="appsscript",description=owner?PrivateDescription:PublicDescription}});
        await Recovery.Run(async()=>{
            var read=await Req(HttpMethod.Get,path);
            Require(ValidateDeployment(read,owner,targetVersion,id,false)==url,"DELIVERY_DEPLOYMENT_UNCONFIRMED");
        },e=>Recovery.IsTransient(e)||e is ProbeFailure p&&p.Message=="DEPLOYMENT_CONFIG_MISMATCH",
        ()=>report("Waiting for Google to confirm the update…"));
        if(owner){s.PrivateVersion=targetVersion;s.PrivateRevision=revision;}else{s.PublicVersion=targetVersion;s.PublicRevision=revision;}save();
    }
    async Task ReconcileDeliveryForClose()
    {
        if(!s.DeliveryUpgradeRequested)return;
        foreach(var owner in new[]{true,false})
        {
            string id=owner?s.PrivateId:s.PublicId,url=owner?s.PrivateUrl:s.PublicUrl;
            int old=owner?s.PrivateVersion:s.PublicVersion;
            var read=await Req(HttpMethod.Get,Project+"/deployments/"+id);
            int current=read.GetProperty("deploymentConfig").GetProperty("versionNumber").GetInt32();
            if(current==old||!owner&&s.CloseVersion>0&&current==s.CloseVersion)continue;
            if(!owner&&s.PublicRevision==0&&s.WorkspaceUpgradeVersion>0&&current==s.WorkspaceUpgradeVersion)continue;
            int revision=!owner&&TargetVersion(owner,6)>0&&current==TargetVersion(owner,6)?6:
                !owner&&TargetVersion(owner,5)>0&&current==TargetVersion(owner,5)?5:
                !owner&&TargetVersion(owner,4)>0&&current==TargetVersion(owner,4)?4:
                TargetVersion(owner,3)>0&&current==TargetVersion(owner,3)?3:
                TargetVersion(owner,2)>0&&current==TargetVersion(owner,2)?2:0;
            Require(revision>0,"CLOSE_DEPLOYMENT_CHANGED");
            Require(ValidateDeployment(read,owner,current,id,false)==url,"ENDPOINT_MISMATCH");
            await VerifyFiles(Files(owner,revision),current);
            if(owner){s.PrivateVersion=current;s.PrivateRevision=revision;}else{s.PublicVersion=current;s.PublicRevision=revision;}save();
        }
    }
    FileAsset[] CloseFiles()=>[new("appsscript","JSON",Manifest(false)),new("Code","SERVER_JS",Asset("Common.txt")+"\n"+Asset(s.PublicRevision>=1?"CloseWorkspace.txt":"Close.txt"))];

    // Retain the original deployment identity/URL, never create a second live endpoint.
    // Check both exact recorded versions/configurations before changing any code.
    async Task<int> ReadVerifiedClosePreparation(bool owner,bool terminalOnly=false)
    {
        // This is a read-only verification pass. A mutable descriptive label
        // is not proof of identity; the exact immutable source and all security
        // properties are mandatory before accepting any recorded generation.
        s.ClosePrepareStage=owner?"VERIFY_OWNER":terminalOnly?"VERIFY_TERMINAL":"VERIFY_PUBLIC";
        s.ClosePrepareVersionKind="";s.ClosePrepareManifestMatches=false;s.ClosePrepareDescriptionMatches=false;
        s.ClosePrepareIdentityMatches=false;s.ClosePrepareEndpointMatches=false;s.ClosePrepareSourceVerified=false;
        s.ClosePrepareReadbacks++;save();
        string id=owner?s.PrivateId:s.PublicId,url=owner?s.PrivateUrl:s.PublicUrl;
        var d=await Req(HttpMethod.Get,Project+"/deployments/"+id);
        var config=d.GetProperty("deploymentConfig");
        int current=config.GetProperty("versionNumber").GetInt32();
        string kind=ClosureRules.PrepareVersionKind(owner,current,s.PrivateVersion,s.PublicVersion,s.CloseVersion,terminalOnly);
        if(!owner&&!terminalOnly&&kind=="UNVERIFIED"&&s.PublicRevision==0&&s.WorkspaceUpgradeVersion>0&&current==s.WorkspaceUpgradeVersion)
            kind="WORKSPACE_UPGRADE";
        s.ClosePrepareVersionKind=kind;
        s.ClosePrepareManifestMatches=config.TryGetProperty("manifestFileName",out var manifest)&&manifest.GetString()=="appsscript";
        s.ClosePrepareDescriptionMatches=config.TryGetProperty("description",out var description)&&description.GetString()==(owner?PrivateDescription:PublicDescription);
        s.ClosePrepareIdentityMatches=Str(d,"deploymentId")==id&&(!config.TryGetProperty("scriptId",out var script)||script.GetString()==s.ScriptId);
        save();
        Require(s.ClosePrepareIdentityMatches,"DEPLOYMENT_ID_MISMATCH");
        Require(kind!="UNVERIFIED","CLOSE_DEPLOYMENT_CHANGED");
        Require(s.ClosePrepareManifestMatches,"CLOSE_PREPARE_MANIFEST_MISMATCH");
        Require(ValidateDeployment(d,owner,current,id,false)==url,"ENDPOINT_MISMATCH");
        s.ClosePrepareEndpointMatches=true;save();
        if(kind=="TERMINAL")await VerifyFiles(CloseFiles(),current);
        else if(kind=="WORKSPACE_UPGRADE")await VerifyFiles(Files(false,1),current);
        else await VerifyAssets(owner,current);
        s.ClosePrepareSourceVerified=true;save();
        if(kind=="WORKSPACE_UPGRADE"){s.PublicRevision=1;s.PublicVersion=current;save();}
        return current;
    }
    async Task<int> VerifyClosePreparation(bool owner,bool terminalOnly=false)
    {
        // Deployment changes can take longer to propagate than normal HTTP
        // retries. Re-read only; never replay an ambiguous write here.
        for(int attempt=1;;attempt++)
        {
            try{return await ReadVerifiedClosePreparation(owner,terminalOnly);}
            catch(Exception e) when(attempt<ClosureRules.ArchiveReadAttempts&&
                (Recovery.IsTransient(e)||e is ProbeFailure p&&ClosureRules.CanRecheckPrepareRead(p.Message)))
            {
                report("Checking Google’s deployment details again…");
                await Task.Delay(ClosureRules.ArchiveReadDelayMs(attempt));
            }
        }
    }
    public async Task PrepareClose()
    {
        Require(s.CloseRequested&&s.DeploymentsVerified&&!s.AwaitingSetup&&s.Pending.Length==0&&
            Safe(s.PublicId)&&Safe(s.PrivateId)&&s.PublicId!=s.PrivateId,"CLOSE_LOCAL_STATE_INVALID");
        s.ClosePrepareStage="VERIFY_PROJECT";save();
        await VerifyTitle();
        s.ClosePrepareStage="RECONCILE_VERSIONS";save();
        await ReconcileDeliveryForClose();
        s.ClosePrepareStage="VERIFY_ORIGINAL_SOURCES";save();
        await VerifyAssets(true,s.PrivateVersion);
        await VerifyAssets(false,s.PublicVersion);
        await VerifyClosePreparation(true);
        string path=Project+"/deployments/"+s.PublicId;
        int current=await VerifyClosePreparation(false);
        if(s.CloseVersion==0)
        {
            Require(!s.CloseVersionPending,"CLOSE_VERSION_WRITE_UNRESOLVED");
            // A response may be lost after uploading HEAD. Retry only if HEAD matches
            // the original public source or this exact terminal source.
            s.ClosePrepareStage="VERIFY_TERMINAL_HEAD";save();
            var expected=CloseFiles();
            try{await VerifyAssets(false);}catch(ProbeFailure){try{await VerifyFiles(expected);}catch(ProbeFailure) when(s.DeliveryUpgradeRequested){await VerifyDeliveryHead();}catch(ProbeFailure) when(s.PublicRevision==0&&s.WorkspaceUpgradeRequested){await VerifyFiles(Files(false,1));}}
            await Req(HttpMethod.Put,Project+"/content",new {files=expected});
            await VerifyFiles(expected);
            s.ClosePrepareStage="CREATE_TERMINAL_VERSION";s.CloseVersionPending=true;save();
            JsonElement ver;
            try{ver=await Req(HttpMethod.Post,Project+"/versions",new {description="IMA-1 terminal preview closure"});}
            catch(ProbeFailure ex) when(ex.Message=="GOOGLE_HTTP_401")
            {s.CloseVersionPending=false;save();throw;}
            s.CloseVersion=ver.GetProperty("versionNumber").GetInt32();
            Require(s.CloseVersion>0,"CLOSE_VERSION_MISSING");s.CloseVersionPending=false;save();
        }
        s.ClosePrepareStage="VERIFY_TERMINAL_SOURCE";save();
        await VerifyFiles(CloseFiles(),s.CloseVersion);
        if(current!=s.CloseVersion)
        {
            s.ClosePrepareStage="UPDATE_TERMINAL_DEPLOYMENT";save();
            await Req(HttpMethod.Put,path,new {deploymentConfig=new {scriptId=s.ScriptId,versionNumber=s.CloseVersion,manifestFileName="appsscript",description=PublicDescription}});
        }
        await VerifyClosePreparation(false,true);
        s.ClosePrepareStage="TERMINAL_VERIFIED";save();
    }
    async Task<JsonElement?> ReadDeployment(string path)
    {
        try{return await Req(HttpMethod.Get,path);}
        catch(ProbeFailure e) when(e.Message=="GOOGLE_HTTP_404"){return null;}
    }
    public Task ArchiveForClose(bool owner)=>Recovery.Run(()=>ArchiveForCloseOnce(owner),Recovery.IsTransient,
        ()=>report("Checking the retired deployment again…"));
    async Task<JsonElement?> ReadVerifiedArchive(bool owner,string id,string url,string path)
    {
        s.CloseArchiveTarget=owner?"OWNER":"PUBLIC";
        s.CloseArchiveVersionKind="";s.CloseArchiveManifestMatches=false;s.CloseArchiveDescriptionMatches=false;
        s.CloseArchiveIdentityMatches=false;s.CloseArchiveSourceVerified=false;s.CloseArchiveReadbacks++;save();
        await VerifyTitle();
        var existing=await ReadDeployment(path);
        if(!existing.HasValue){s.CloseArchiveVersionKind="ABSENT";save();return null;}
        var d=existing.Value;var config=d.GetProperty("deploymentConfig");
        int current=config.GetProperty("versionNumber").GetInt32();
        s.CloseArchiveVersionKind=ClosureRules.ArchiveVersionKind(owner,current,s.PrivateVersion,s.PublicVersion,s.CloseVersion);
        s.CloseArchiveManifestMatches=config.TryGetProperty("manifestFileName",out var manifest)&&manifest.GetString()=="appsscript";
        s.CloseArchiveDescriptionMatches=config.TryGetProperty("description",out var description)&&description.GetString()==(owner?PrivateDescription:PublicDescription);
        s.CloseArchiveIdentityMatches=Str(d,"deploymentId")==id&&
            (!config.TryGetProperty("scriptId",out var script)||script.GetString()==s.ScriptId);
        save();
        Require(s.CloseArchiveIdentityMatches,"DEPLOYMENT_ID_MISMATCH");
        Require(s.CloseArchiveVersionKind!="UNVERIFIED","CLOSE_ARCHIVE_UNEXPECTED_VERSION");
        Require(s.CloseArchiveManifestMatches,"DEPLOYMENT_CONFIG_MISMATCH");
        // The description is only mutable display metadata. It is not used to
        // identify a deployment for retirement. All identity and source checks
        // remain mandatory, and this exception applies ONLY after signed closure.
        Require(ValidateDeployment(d,owner,current,id,false)==url,"ENDPOINT_MISMATCH");
        if(s.CloseArchiveVersionKind=="TERMINAL")await VerifyFiles(CloseFiles(),current);
        else await VerifyAssets(owner,current);
        s.CloseArchiveSourceVerified=true;save();
        return existing;
    }
    async Task ArchiveForCloseOnce(bool owner)
    {
        Require(s.CloseRequested&&s.CloseServerConfirmed&&s.CloseVersion>0&&s.DeploymentsVerified&&
            s.PublicId!=s.PrivateId,"CLOSE_RECEIPT_REQUIRED");
        string id=owner?s.PrivateId:s.PublicId,url=owner?s.PrivateUrl:s.PublicUrl;
        Require(Safe(id)&&Transport.IsEndpoint(url,id),"CLOSE_ENDPOINT_INVALID");
        string path=Project+"/deployments/"+id;
        // Google can return the previous known public generation while the
        // deployment change propagates. The signed closure fence applies to
        // both generations. Re-read and prove exact source before any deletion.
        var existing=await Recovery.Run(()=>ReadVerifiedArchive(owner,id,url,path),
            e=>e is ProbeFailure p&&ClosureRules.CanRecheckArchiveRead(p.Message),
            ()=>report("Checking the verified deployment again…"));
        if(existing.HasValue)
        {
            // A repeat is allowed only after re-proving the exact deployment.
            // No blind retry of an uncertain DELETE occurs within this call.
            try{await Req(HttpMethod.Delete,path);}
            catch(ProbeFailure e) when(e.Message=="GOOGLE_HTTP_404"){/* verify absence below */}
            if(owner)s.ClosePrivateDeleteAcknowledged=true;else s.ClosePublicDeleteAcknowledged=true;save();
        }
        // Give Google time to propagate an acknowledged retirement. Confirm
        // actual absence; a successful DELETE on its own is not sufficient.
        for(int attempt=1;;attempt++)
        {
            s.CloseArchiveReadbacks++;save();
            try
            {
                Require(!(await ReadDeployment(path)).HasValue,"DEPLOYMENT_STILL_PRESENT");
                await VerifyTitle();break;
            }
            catch(Exception e) when(attempt<ClosureRules.ArchiveReadAttempts&&
                (Recovery.IsTransient(e)||e is ProbeFailure p&&p.Message=="DEPLOYMENT_STILL_PRESENT"))
            {
                report("Waiting for Google to confirm retirement…");
                await Task.Delay(ClosureRules.ArchiveReadDelayMs(attempt));
            }
        }
        if(owner)s.ClosePrivateArchived=true;else s.ClosePublicArchived=true;save();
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


