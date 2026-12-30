using System.Collections;
using System.Reflection;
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
using Task = System.Threading.Tasks.Task;

namespace PhoneProvisioning;

[Activity(Label="In My Absence Setup Test",MainLauncher=true,Exported=true,
    ConfigurationChanges=ConfigChanges.Orientation|ConfigChanges.ScreenSize)]
public sealed class MainActivity : Activity
{
    const int ConsentRequest=431;
    const string Projects="https://www.googleapis.com/auth/script.projects";
    const string Deployments="https://www.googleapis.com/auth/script.deployments";
    readonly List<Button> buttons=[];
    TextView status=null!, progress=null!;
    ProbeState state=null!;
    bool busy;
    TaskCompletionSource<AuthorizationResult>? consent;
    ISharedPreferences Prefs => GetSharedPreferences("phone_provisioning_probe",FileCreationMode.Private)!;
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        try { state=JsonSerializer.Deserialize<ProbeState>(Prefs.GetString("state","{}")!) ?? throw new InvalidOperationException(); }
        catch { state=new ProbeState{Pending="LOCAL_STATE_UNREADABLE",Status="STOPPED"}; }
        var scroll=new ScrollView(this);
        var layout=new LinearLayout(this){Orientation=Orientation.Vertical};
        layout.SetPadding(Dp(24),Dp(30),Dp(24),Dp(30));
        layout.SetBackgroundColor(Color.ParseColor("#F1F6F3"));
        scroll.AddView(layout);SetContentView(scroll);
        Label(layout,"In My Absence",29,true);
        Label(layout,"SH-024A · Phone setup investigation",17,true);
        Label(layout,"This test creates a separate Google Apps Script project containing only a harmless health response. It will not access your messages, contacts or existing backend. No mail or monitoring.",16);
        status=Label(layout,"",17,true);
        progress=Label(layout,"",15);
        Add(layout,"Check Google permissions",()=>Run("AUTH"));
        Add(layout,"Create test backend",()=>Confirm("Create an isolated test backend?","This will create one new project and a public health endpoint. No personal data or state-changing endpoint.",()=>Run("CREATE")));
        Add(layout,"Verify installed backend",()=>Run("VERIFY"));
        Add(layout,"Upgrade backend to v2",()=>Confirm("Upgrade?","The app will update the recorded test project only and keep its existing public endpoint address.",()=>Run("UPGRADE")));
        Add(layout,"Rollback to v1",()=>Confirm("Rollback?","The existing test deployment will point back to its verified original version. No new project or deployment.",()=>Run("ROLLBACK")));
        Add(layout,"Open Google Apps Script settings",()=>StartActivity(new Intent(Intent.ActionView,global::Android.Net.Uri.Parse("https://script.google.com/home/usersettings"))));
        Add(layout,"Copy redacted diagnostics",Copy);
        Refresh();
    }
    int Dp(int x)=>(int)(x*Resources!.DisplayMetrics!.Density+0.5f);
    TextView Label(LinearLayout parent,string value,int size,bool bold=false)
    {
        var label=new TextView(this){Text=value,TextSize=size};
        label.SetTextColor(Color.ParseColor("#214638"));
        if(bold)label.SetTypeface(null,TypefaceStyle.Bold);
        label.SetPadding(0,0,0,Dp(12));parent.AddView(label);return label;
    }
    void Add(LinearLayout parent,string title,Action action)
    {
        var b=new Button(this){Text=title,TextSize=16};
        b.SetAllCaps(false); b.SetTextColor(Color.ParseColor("#214638"));
        var p=new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent);
        p.BottomMargin=Dp(9);parent.AddView(b,p);
        b.Click+=(_,_)=>action();buttons.Add(b);
    }
    void Confirm(string title,string msg,Action action)
    {
        if(busy)return;
        new AlertDialog.Builder(this)!.SetTitle(title)!.SetMessage(msg)!
            .SetNegativeButton("Cancel",(_,_)=>{})!.SetPositiveButton("Continue",(_,_)=>action())!.Show();
    }
    void Save()
    {
        using var edit=Prefs.Edit()!;
        if(!edit.PutString("state",JsonSerializer.Serialize(state))!.Commit())throw new ProbeFailure("LOCAL_SAVE_FAILED");
    }
    void Refresh()
    {
        status.Text="Status: "+state.Status+"\nBackend: "+(state.Active>0?"v"+state.Active:"Not verified")+
            "\nPermission checks: "+state.AuthSilent+" without prompt, "+state.AuthInteractive+" with prompt"+
            (state.Pending.Length>0?"\nRecovery required: "+state.Pending:"")+
            (state.Title.Length>0?"\nTest project: "+state.Title:"");
        for(int i=0;i<buttons.Count;i++)buttons[i].Enabled=!busy;
        if(!busy)
        {
            buttons[1].Enabled=state.Title.Length==0&&state.Pending.Length==0;
            buttons[2].Enabled=state.Active>0&&state.Pending.Length==0;
            buttons[3].Enabled=state.Active==1&&state.Version2==0&&state.Pending.Length==0;
            buttons[4].Enabled=state.Active==2&&state.Pending.Length==0;
        }
    }
    void Copy()
    {
        var json=JsonSerializer.Serialize(new {stage="SH-024A",state.Status,state.Pending,state.Active,
            state.AuthSilent,state.AuthInteractive,state.Verified,projectRecorded=state.ScriptId.Length>0,
            deploymentRecorded=state.DeploymentId.Length>0,realDeliveryEnabled=false,realMonitoringEnabled=false},
            new JsonSerializerOptions{WriteIndented=true});
        var clipboard=(global::Android.Content.ClipboardManager)GetSystemService(ClipboardService)!;
        clipboard.PrimaryClip=ClipData.NewPlainText("Redacted diagnostics",json);
        Toast.MakeText(this,"Diagnostics copied",ToastLength.Short)!.Show();
    }
    async void Run(string operation)
    {
        if(busy)return;
        busy=true;Refresh();progress.Text="Checking existing Google permissions…";
        try
        {
            string token=await Authorize();
            if(operation=="AUTH"){state.Status="AUTHORISED";Save();}
            else
            {
                var api=new ProbeApi(token,state,Save,s=>progress.Text=s);
                progress.Text=operation+" in progress. Please leave the app open.";
                switch(operation)
                {
                    case "CREATE":await api.Create();break;
                    case "VERIFY":await api.Verify();break;
                    case "UPGRADE":await api.Upgrade();break;
                    case "ROLLBACK":await api.Rollback();break;
                }
            }
            progress.Text="Completed.";
        }
        catch(ProbeFailure e)
        {
            state.Status=e.Message;progress.Text=state.Pending.Length==0?"No further operation performed.":"Stopped. Do not delete local app data or repeat writes. Inspect the test project first.";
            try{Save();}catch{}
        }
        catch
        {
            state.Status="GOOGLE_OR_NETWORK_ERROR";progress.Text=state.Pending.Length==0?"Check connection or Google permission.":"Stopped with an unresolved write. Inspect the test project.";
            try{Save();}catch{}
        }
        finally{busy=false;Refresh();}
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
