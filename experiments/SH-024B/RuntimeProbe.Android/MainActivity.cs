using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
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

[Activity(Label="In My Absence Connection Test",MainLauncher=true,Exported=true,
    ConfigurationChanges=ConfigChanges.Orientation|ConfigChanges.ScreenSize)]
public sealed class MainActivity : Activity
{
    const int ConsentRequest=431;
    const string Projects="https://www.googleapis.com/auth/script.projects";
    const string Deployments="https://www.googleapis.com/auth/script.deployments";
    const string ClipLabel="In My Absence disposable pairing key";
    readonly Dictionary<string,Button> buttons=[];
    TextView status=null!, progress=null!;
    ProbeState state=null!;
    bool busy;
    TaskCompletionSource<AuthorizationResult>? consent;
    ISharedPreferences Prefs => GetSharedPreferences("sh024b_backend",FileCreationMode.Private)!;
    global::Android.Content.ClipboardManager Clipboard => (global::Android.Content.ClipboardManager)GetSystemService(ClipboardService)!;
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        try{state=Device.Backend(this);}
        catch{state=new ProbeState{Pending="LOCAL_STATE_UNREADABLE",Status="STOPPED"};}
        var scroll=new ScrollView(this);
        var layout=new LinearLayout(this){Orientation=Orientation.Vertical};
        layout.SetPadding(Dp(24),Dp(30),Dp(24),Dp(30));
        layout.SetBackgroundColor(Color.ParseColor("#F1F6F3"));
        scroll.AddView(layout);SetContentView(scroll);
        Label(layout,"In My Absence",29,true);
        Label(layout,"SH-024B · Private connection test",17,true);
        Label(layout,"Create an isolated test backend, private storage and a paired phone. Only synthetic activity can be sent. No actual messages, contacts, real monitoring or triggers.",16);
        status=Label(layout,"",17,true);progress=Label(layout,"",15);
        Add(layout,"auth","Check Google permissions",()=>Run("AUTH"));
        Add(layout,"create","Create isolated test backend",()=>Confirm("Create test backend?","One new standalone script, separate owner-only setup and signed public endpoint. The older test projects will not change.",()=>Run("CREATE")));
        Add(layout,"setup","Open private owner setup",OpenSetup);
        Add(layout,"pair","Copy pairing key and open setup",()=>Confirm("Transfer the disposable pairing key?","It will temporarily be in your clipboard. Paste only into the private Google setup page, never chat or another app. Check connection afterwards to clear it.",CopyPair));
        Add(layout,"check","Check connection and security",()=>DeviceAction(async()=>{ClearPairClip();await Device.Check(this,true);}));
        Add(layout,"queue","Record one synthetic activity",()=>DeviceAction(()=>Device.Queue(this)));
        Add(layout,"sync","Sync pending activity now",()=>DeviceAction(async()=>{await Device.Flush(this,false);}));
        Add(layout,"duplicate","Verify duplicate activity acknowledgement",()=>DeviceAction(()=>Device.VerifyDuplicate(this)));
        Add(layout,"refresh","Refresh displayed status",Refresh);
        Add(layout,"revoked","Verify revoked key refusal",()=>Confirm("Check revocation?","First revoke the disposable key on the owner setup page. This signed check must then be refused.",()=>DeviceAction(()=>Device.ConfirmRevoked(this))));
        Add(layout,"settings","Open Google Apps Script settings",()=>StartActivity(new Intent(Intent.ActionView,global::Android.Net.Uri.Parse("https://script.google.com/home/usersettings"))));
        Add(layout,"copy","Copy redacted diagnostics",Copy);
        Refresh();
    }
    protected override void OnResume()
    {
        base.OnResume();
        if(status is not null&&!busy)
        {
            Refresh();
            try{var d=Device.Read(this);if(d.PendingId.Length>0&&d.Attempts<4&&(d.Status is "ACTIVITY_PENDING" or "PENDING_NETWORK_OR_UNKNOWN"))Device.Schedule(this);}catch{}
        }
    }
    int Dp(int x)=>(int)(x*Resources!.DisplayMetrics!.Density+0.5f);
    TextView Label(LinearLayout parent,string value,int size,bool bold=false)
    {
        var label=new TextView(this){Text=value,TextSize=size};
        label.SetTextColor(Color.ParseColor("#214638"));if(bold)label.SetTypeface(null,TypefaceStyle.Bold);
        label.SetPadding(0,0,0,Dp(12));parent.AddView(label);return label;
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
        using var edit=Prefs.Edit()!;if(!edit.PutString("state",JsonSerializer.Serialize(state))!.Commit())throw new ProbeFailure("LOCAL_SAVE_FAILED");
    }
    void Refresh()
    {
        DeviceState d;try{d=Device.Read(this);}catch{d=new DeviceState{Status="LOCAL_DEVICE_STATE_UNREADABLE"};}
        status.Text="Backend: "+state.Status+"\nConnection: "+d.Status+"\nPrivate storage: "+(d.StorageVerified?"Verified":"Not verified")+
            "\nPending activity: "+(d.PendingId.Length>0?"1":"0")+" · Accepted: "+d.Accepted+"\nSimulated marker: "+d.Marker+
            (d.LastObserved>0?"\nLast accepted event: "+DateTimeOffset.FromUnixTimeMilliseconds(d.LastObserved).ToLocalTime().ToString("dd MMM HH:mm:ss"):"")+
            (state.Pending.Length>0?"\nRecovery required: "+state.Pending:"")+(state.Title.Length>0?"\nTest project: "+state.Title:"");
        foreach(var b in buttons.Values)b.Enabled=!busy;
        if(!busy)
        {
            bool created=state.DeploymentsVerified&&state.Pending.Length==0;
            buttons["create"].Enabled=state.Title.Length==0&&state.Pending.Length==0;
            buttons["setup"].Enabled=created;buttons["pair"].Enabled=created&&!d.Connected&&!d.RevocationVerified;
            buttons["check"].Enabled=created&&KeyVault.Exists(this)&&!d.RevocationVerified;
            buttons["queue"].Enabled=d.Connected&&d.NegativeTests&&d.PendingId.Length==0&&!d.RevocationVerified;
            buttons["sync"].Enabled=created&&d.PendingId.Length>0&&!d.RevocationVerified;
            buttons["duplicate"].Enabled=d.Connected&&d.LastEventId.Length>0&&d.PendingId.Length==0&&!d.RevocationVerified;
            buttons["revoked"].Enabled=created&&KeyVault.Exists(this);
        }
    }
    void OpenSetup()
    {
        if(!state.DeploymentsVerified||!Transport.IsEndpoint(state.PrivateUrl,state.PrivateId))return;
        StartActivity(new Intent(Intent.ActionView,global::Android.Net.Uri.Parse(state.PrivateUrl)));
    }
    void CopyPair()
    {
        try
        {
            byte[] secret=KeyVault.ReadOrCreate(this,true);
            try
            {
                var clip=ClipData.NewPlainText(ClipLabel,Convert.ToBase64String(secret));
                using var extras=new PersistableBundle();extras.PutBoolean("android.content.extra.IS_SENSITIVE",true);
                clip.Description!.Extras=extras;
                Clipboard.PrimaryClip=clip;
            }finally{CryptographicOperations.ZeroMemory(secret);}
            progress.Text="Pairing key copied. Paste only into the private owner setup.";
            OpenSetup();
        }catch{progress.Text="Could not protect or copy the pairing key. Do not reset the app; inspect first.";}
        Refresh();
    }
    void ClearPairClip()
    {
        try{if(Clipboard.PrimaryClipDescription?.Label==ClipLabel)Clipboard.ClearPrimaryClip();}catch{}
    }
    void Copy()
    {
        var d=Device.Read(this);
        var json=JsonSerializer.Serialize(new {stage="SH-024B",state.Status,state.Pending,state.AuthSilent,state.AuthInteractive,state.DeploymentsVerified,
            keyWrapped=KeyVault.Exists(this),deviceStatus=d.Status,d.Connected,d.StorageVerified,d.RuntimeVerified,d.PrivateAnonymousDenied,d.NegativeTests,
            d.Accepted,d.DuplicateVerified,d.Cancellations,d.Marker,d.LastObserved,d.LastReceipt,pendingActivity=d.PendingId.Length>0,d.PendingObserved,d.Attempts,d.BackgroundRuns,d.RevocationVerified,
            realDeliveryEnabled=false,realMonitoringEnabled=false},new JsonSerializerOptions{WriteIndented=true});
        Clipboard.PrimaryClip=ClipData.NewPlainText("Redacted diagnostics",json);Toast.MakeText(this,"Diagnostics copied",ToastLength.Short)!.Show();
    }
    async void DeviceAction(Func<Task> action)
    {
        if(busy)return;busy=true;Refresh();progress.Text="Working…";
        try{await action();progress.Text="Check the redacted status.";}
        catch(ProbeFailure e){progress.Text=e.Message;}
        catch{progress.Text="Connection unavailable or operation failed; check status.";}
        finally{busy=false;Refresh();}
    }
    async void Run(string operation)
    {
        if(busy)return;busy=true;Refresh();progress.Text="Checking existing Google permissions…";
        try
        {
            string token=await Authorize();
            if(operation=="AUTH"){if(!state.DeploymentsVerified)state.Status="AUTHORISED";Save();}
            else{var api=new Provisioner(token,state,Save,s=>progress.Text=s);await api.Create();}
            progress.Text="Completed. Open private owner setup.";
        }
        catch(ProbeFailure e){state.Status=e.Message;progress.Text=state.Pending.Length==0?"No further action performed.":"Stopped. Do not reset or repeat writes; inspect the exact project.";try{Save();}catch{}}
        catch{state.Status="GOOGLE_OR_NETWORK_ERROR";progress.Text="Operation stopped. If a write is unresolved, inspect the project.";try{Save();}catch{}}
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
