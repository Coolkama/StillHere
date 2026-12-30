using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Widget;
using Android.Gms.Auth.Api.Identity;
using Android.Gms.Common.Apis;
using Android.Gms.Tasks;
using Task=System.Threading.Tasks.Task;

namespace PhoneProvisioning;
[Activity(Label="In My Absence Guided Setup Test",MainLauncher=true,Exported=true,LaunchMode=LaunchMode.SingleTop,
    ConfigurationChanges=ConfigChanges.Orientation|ConfigChanges.ScreenSize)]
[IntentFilter(new[]{Intent.ActionView},Categories=new[]{Intent.CategoryDefault,Intent.CategoryBrowsable},DataScheme="inmyabsence-autosetup-probe",DataHost="complete")]
public sealed class MainActivity:Activity
{
    const int ConsentRequest=431;
    const string Projects="https://www.googleapis.com/auth/script.projects";
    const string Deployments="https://www.googleapis.com/auth/script.deployments";
    readonly Dictionary<string,Button> buttons=[];
    TextView status=null!,progress=null!;
    ProbeState state=null!;
    bool busy;
    TaskCompletionSource<AuthorizationResult>? consent;
    ISharedPreferences Prefs=>GetSharedPreferences("sh024c_backend",FileCreationMode.Private)!;
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        try{state=JsonSerializer.Deserialize<ProbeState>(Prefs.GetString("state","{}")!)??throw new InvalidOperationException();}
        catch{state=new ProbeState{Pending="LOCAL_STATE_UNREADABLE",Status="STOPPED"};}
        var scroll=new ScrollView(this);var layout=new LinearLayout(this){Orientation=Orientation.Vertical};
        layout.SetPadding(Dp(24),Dp(30),Dp(24),Dp(30));layout.SetBackgroundColor(Color.ParseColor("#F1F6F3"));
        scroll.AddView(layout);SetContentView(scroll);
        Label(layout,"In My Absence",29,true);
        Label(layout,"Your choices, your peace of mind.",17);
        Label(layout,"SH-024C · Guided setup investigation",15,true);
        Label(layout,"Connect a private Google space. This test uses one harmless file and no real messages or monitoring. You will review Google's permissions; the app handles the technical setup.",16);
        status=Label(layout,"",19,true);progress=Label(layout,"",15);
        Add(layout,"start","Connect my Google account",()=>Confirm("Connect your private test space?","This creates one isolated Google Apps Script project and private test folder. Google will ask permission to manage the app's files, send email and run scheduled tasks. No email or task will be created in this test. Continue with your test account.",StartSetup));
        Add(layout,"continue","Continue Google setup",OpenSetup);
        Add(layout,"verify","Verify connection",()=>Finish(false));
        Add(layout,"settings","Open Google Apps Script settings",()=>StartActivity(new Intent(Intent.ActionView,global::Android.Net.Uri.Parse("https://script.google.com/home/usersettings"))));
        Add(layout,"copy","Copy redacted diagnostics",Copy);
        NoteReturn(Intent);Refresh();
    }
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        // Untrusted navigation signal only. Never use data from the incoming URI to authorise a request.
        NoteReturn(intent);Refresh();
    }
    void NoteReturn(Intent? intent)
    {
        if(intent?.Data?.Scheme=="inmyabsence-autosetup-probe"&&intent.Data.Host=="complete")
        {
            state.BrowserReturns++;try{Save();}catch{}
        }
    }
    protected override void OnResume()
    {
        base.OnResume();
        if(status is not null&&!busy)
        {
            Refresh();
            if(state.AwaitingSetup&&state.DeploymentsVerified&&state.Pending.Length==0)Finish(true);
        }
    }
    int Dp(int x)=>(int)(x*Resources!.DisplayMetrics!.Density+0.5f);
    TextView Label(LinearLayout parent,string value,int size,bool bold=false)
    {
        var t=new TextView(this){Text=value,TextSize=size};t.SetTextColor(Color.ParseColor("#214638"));
        if(bold)t.SetTypeface(null,TypefaceStyle.Bold);t.SetPadding(0,0,0,Dp(13));parent.AddView(t);return t;
    }
    void Add(LinearLayout parent,string key,string title,Action action)
    {
        var b=new Button(this){Text=title,TextSize=16};b.SetAllCaps(false);b.SetTextColor(Color.ParseColor("#214638"));
        var p=new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent);p.BottomMargin=Dp(9);parent.AddView(b,p);
        b.Click+=(_,_)=>action();buttons[key]=b;
    }
    void Confirm(string title,string msg,Action action)
    {
        if(busy)return;new AlertDialog.Builder(this)!.SetTitle(title)!.SetMessage(msg)!.SetNegativeButton("Cancel",(_,_)=>{})!.SetPositiveButton("Continue",(_,_)=>action())!.Show();
    }
    void Save()
    {
        using var e=Prefs.Edit()!;if(!e.PutString("state",JsonSerializer.Serialize(state))!.Commit())throw new ProbeFailure("LOCAL_SAVE_FAILED");
    }
    void Refresh()
    {
        ConnectionResult d;
        try{d=Device.Read(this);}catch{d=new ConnectionResult{Status="LOCAL_RESULT_INVALID"};}
        status.Text=d.Connected?"Your private space is connected.":state.AwaitingSetup?"Finish Google's permissions to connect.":state.Status=="READY"?"Let's set up your private space.":"Setup: "+state.Status;
        if(state.Pending.Length>0)status.Text+="\nRecovery required: "+state.Pending;
        if(state.AwaitingSetup&&d.Status!="NOT_CONNECTED")status.Text+="\nConnection: "+d.Status;
        foreach(var b in buttons.Values)b.Enabled=!busy;
        buttons["start"].Visibility=state.Title.Length==0&&state.Pending.Length==0?ViewStates.Visible:ViewStates.Gone;
        buttons["continue"].Visibility=state.AwaitingSetup&&state.DeploymentsVerified?ViewStates.Visible:ViewStates.Gone;
        buttons["verify"].Visibility=state.DeploymentsVerified&&!state.AwaitingSetup?ViewStates.Visible:ViewStates.Gone;
        buttons["settings"].Visibility=state.Status=="ACCOUNT_SCRIPT_API_DISABLED"?ViewStates.Visible:ViewStates.Gone;
    }
    void OpenSetup()
    {
        if(!state.DeploymentsVerified||!state.AwaitingSetup||!Transport.IsEndpoint(state.PrivateUrl,state.PrivateId))return;
        StartActivity(new Intent(Intent.ActionView,global::Android.Net.Uri.Parse(state.PrivateUrl)));
    }
    async void StartSetup()
    {
        if(busy||state.Title.Length>0||state.Pending.Length>0)return;
        busy=true;Refresh();progress.Text="Connecting to Google…";bool open=false;
        try
        {
            string token=await Authorize();
            byte[] secret=KeyVault.ReadOrCreate(this,true);
            try
            {
                if(KeyVault.IsDeviceKey(this))throw new ProbeFailure("EXISTING_DEVICE_KEY");
                state.EnrolCommitment=Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Convert.ToBase64String(secret))));
                state.EnrolDeadline=DateTimeOffset.UtcNow.AddHours(2).ToUnixTimeMilliseconds();Save();
            }finally{CryptographicOperations.ZeroMemory(secret);}
            progress.Text="Creating the private backend…";
            var api=new Provisioner(token,state,Save,s=>progress.Text=s);await api.Create();
            progress.Text="Google will now ask you to review the runtime permissions.";open=true;
        }
        catch(ProbeFailure e){state.Status=e.Message;progress.Text=state.Pending.Length==0?"Setup stopped.":"A write is unresolved. Do not reset or repeat; inspect the test project.";try{Save();}catch{}}
        catch{state.Status="GOOGLE_OR_NETWORK_ERROR";progress.Text="Setup stopped. Check the status before retrying.";try{Save();}catch{}}
        finally{busy=false;Refresh();}
        if(open)OpenSetup();
    }
    async void Finish(bool resume)
    {
        if(busy||!state.DeploymentsVerified||state.Pending.Length>0)return;
        busy=true;Refresh();progress.Text="Verifying your secure connection…";
        try
        {
            if(resume){state.ResumeChecks++;Save();}
            var d=await Device.Complete(this,state);
            if(d.Connected){state.AwaitingSetup=false;state.Status="SETUP_COMPLETE";Save();progress.Text="Ready. No pairing code or additional Google sign-in was needed.";}
            else{progress.Text="If you haven't completed Google's permission screen, tap Continue Google setup. Otherwise report the connection status.";}
        }
        catch{progress.Text="The connection could not be verified. No setup pass has been recorded.";}
        finally{busy=false;Refresh();}
    }
    void Copy()
    {
        var d=Device.Read(this);var json=JsonSerializer.Serialize(new {stage="SH-024C",state.Status,state.Pending,state.AuthSilent,state.AuthInteractive,
            state.DeploymentsVerified,state.AwaitingSetup,state.BrowserReturns,state.ResumeChecks,keyWrapped=KeyVault.Exists(this),
            deviceStatus=d.Status,d.Connected,d.EnrolmentAcknowledged,d.RuntimeVerified,d.StorageVerified,d.PrivateAnonymousDenied,d.NegativeTests,d.MasterReplaced,d.SuccessfulChecks,
            noManualPairing=true,realDeliveryEnabled=false,realMonitoringEnabled=false},new JsonSerializerOptions{WriteIndented=true});
        var clip=(global::Android.Content.ClipboardManager)GetSystemService(ClipboardService)!;
        clip.PrimaryClip=ClipData.NewPlainText("Redacted diagnostics",json);Toast.MakeText(this,"Diagnostics copied",ToastLength.Short)!.Show();
    }
    // Binding names for Java getter/has methods can vary between Microsoft binding revisions.
    static object? Member(object result,string name)
    {
        var t=result.GetType();
        return t.GetProperty(name,BindingFlags.Instance|BindingFlags.Public)?.GetValue(result)
            ??t.GetMethod(name,Type.EmptyTypes)?.Invoke(result,null)
            ??t.GetMethod("Get"+name,Type.EmptyTypes)?.Invoke(result,null);
    }
    async Task<string> Authorize()
    {
        var factory=typeof(AuthorizationRequest).GetMethods(BindingFlags.Public|BindingFlags.Static)
            .Single(m=>m.ReturnType==typeof(AuthorizationRequest.Builder)&&m.GetParameters().Length==0);
        var builder=(AuthorizationRequest.Builder)factory.Invoke(null,null)!;
        builder.SetRequestedScopes(new List<Scope>{new(Projects),new(Deployments)});
        // Only these management scopes, not tokens previously granted to other features.
        builder.SetOptOutIncludingGrantedScopes(true);
        var client=Identity.GetAuthorizationClient(this);
        var listener=new Listener();
        var task=client.Authorize(builder.Build());
        task.AddOnSuccessListener(listener);task.AddOnFailureListener(listener);task.AddOnCanceledListener(listener);
        var auth=(await listener.Result.Task).JavaCast<AuthorizationResult>();
        if(Member(auth,"HasResolution") is true)
        {
            var intent=Member(auth,"PendingIntent") as PendingIntent ?? throw new ProbeFailure("CONSENT_INTENT_MISSING");
            var completion=new TaskCompletionSource<AuthorizationResult>(); consent=completion;
            progress.Text="Google needs your permission. Select the approved test account.";
            StartIntentSenderForResult(intent.IntentSender,ConsentRequest,null,0,0,0);
            auth=await completion.Task;
            state.AuthInteractive++;
        }
        else state.AuthSilent++;
        Save();
        var grants=(Member(auth,"GrantedScopes") as IEnumerable)?.Cast<object>().Select(x=>x.ToString()).ToHashSet() ?? [];
        if(!grants.Contains(Projects)||!grants.Contains(Deployments))throw new ProbeFailure("REQUIRED_SCOPES_NOT_GRANTED");
        var token=Member(auth,"AccessToken") as string;
        if(string.IsNullOrWhiteSpace(token))throw new ProbeFailure("TOKEN_NOT_RETURNED");
        // The bearer token is used only in memory for this explicit operation; never stored or copied.
        return token;
    }
    protected override void OnActivityResult(int requestCode,Result resultCode,Intent? data)
    {
        base.OnActivityResult(requestCode,resultCode,data);
        if(requestCode!=ConsentRequest||consent is null)return;
        var completion=consent;consent=null;
        try
        {
            if(resultCode!=Result.Ok||data is null)throw new ProbeFailure("PERMISSIONS_CANCELLED");
            completion.TrySetResult(Identity.GetAuthorizationClient(this).GetAuthorizationResultFromIntent(data));
        }
        catch{completion.TrySetException(new ProbeFailure("PERMISSIONS_NOT_GRANTED"));}
    }
    sealed class Listener:Java.Lang.Object,IOnSuccessListener,IOnFailureListener,IOnCanceledListener
    {
        public TaskCompletionSource<Java.Lang.Object> Result {get;}=new();
        public void OnSuccess(Java.Lang.Object? result)
        {
            if(result is null)Result.TrySetException(new ProbeFailure("AUTH_RESULT_MISSING"));else Result.TrySetResult(result);
        }
        public void OnFailure(Java.Lang.Exception e)
        {
            // Google status codes are diagnostic; messages can contain identifiers.
            Result.TrySetException(new ProbeFailure(e is ApiException a ? "GOOGLE_AUTH_STATUS_"+a.StatusCode:"GOOGLE_AUTH_FAILED"));
        }
        public void OnCanceled()=>Result.TrySetException(new ProbeFailure("AUTH_CANCELLED"));
    }
}
