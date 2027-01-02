using Android.Graphics;
using Android.Views;
using Android.Widget;
using InMyAbsence.Core;
using Task=System.Threading.Tasks.Task;

namespace InMyAbsence.AndroidApp;

public sealed partial class MainActivity
{
    const string AppVersion="0.6.3-preview";
    const string PresentedVersion="last_presented_app_version";
    LinearLayout workspaceShell=null!;
    ScrollView updateSplash=null!;
    TextView updateDetail=null!;
    bool updateSplashActive,updateSplashShown,updateSplashCompleted;

    bool ExistingAccountForUpdate=>UpdatePresentationRules.ExistingAccount(state.Status,state.AwaitingSetup,state.CloseRequested,state.DeploymentsVerified,state.Pending.Length>0);
    bool ServiceUpdateNeeded=>!IntegratedDeploymentsReady&&(state.WorkspaceUpgradeRequested||state.DeliveryUpgradeRequested);
    bool VersionChanged=>Prefs.GetString(PresentedVersion,"")!=AppVersion;
    bool NeedsUpdatePresentation=>UpdatePresentationRules.ShouldShow(ExistingAccountForUpdate,VersionChanged,ServiceUpdateNeeded,state.DeliveryAwaitingConsent&&IntegratedDeploymentsReady);

    void BuildUpdateSplash(FrameLayout root)
    {
        updateSplash=new ScrollView(this){FillViewport=true,Visibility=ViewStates.Gone};
        updateSplash.SetBackgroundColor(PageBackground);
        // The entire workspace is hidden, including navigation and accessibility
        // focus. A scrollable centre panel also works on short/landscape screens.
        var panel=new LinearLayout(this){Orientation=Orientation.Vertical};
        panel.SetGravity(GravityFlags.Center);
        panel.SetPadding(Dp(36),Dp(32),Dp(36),Dp(32));
        var icon=new ImageView(this);
        icon.SetImageResource(Resources!.GetIdentifier("ima_icon","drawable",PackageName));
        icon.ImportantForAccessibility=ImportantForAccessibility.No;
        var iconSize=new LinearLayout.LayoutParams(Dp(104),Dp(104));iconSize.BottomMargin=Dp(24);
        panel.AddView(icon,iconSize);
        var wordmark=Label(panel,"In My Absence",28,true);
        wordmark.Gravity=GravityFlags.Center;
        var title=Label(panel,"Finishing update",20,true);
        title.Gravity=GravityFlags.Center;title.SetPadding(0,Dp(12),0,Dp(14));
        var bar=new ProgressBar(this,null,global::Android.Resource.Attribute.ProgressBarStyleHorizontal){Indeterminate=true};
        bar.IndeterminateTintList=global::Android.Content.Res.ColorStateList.ValueOf(Green);
        bar.ProgressBackgroundTintList=global::Android.Content.Res.ColorStateList.ValueOf(Line);
        var barSize=new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,Dp(8));barSize.BottomMargin=Dp(16);
        panel.AddView(bar,barSize);
        updateDetail=MutedLabel(panel,"Checking your account…",14);
        updateDetail.Gravity=GravityFlags.Center;
        updateDetail.AccessibilityLiveRegion=AccessibilityLiveRegion.Polite;
        updateSplash.AddView(panel,new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent));
        root.AddView(updateSplash,new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.MatchParent));
    }

    void BeginUpdatePresentation()
    {
        if(!ExistingAccountForUpdate||updateSplashActive)return;
        updateSplashActive=true;updateSplashShown=true;updateSplashCompleted=false;
        if(progress is not null)progress.Text="";
        updateDetail.Text="Checking your account…";
        workspaceShell.Visibility=ViewStates.Gone;
        updateSplash.Visibility=ViewStates.Visible;
    }
    void RenderUpdateProgress()
    {
        if(!updateSplashActive||updateDetail is null||progress is null)return;
        if(!string.IsNullOrWhiteSpace(progress.Text))updateDetail.Text=progress.Text;
    }
    void RecordPresentedVersion()
    {
        // This preference is cosmetic only. Never changes backend or local drafts.
        try{using var edit=Prefs.Edit()!;edit.PutString(PresentedVersion,AppVersion)!.Apply();}catch{}
    }
    void EndUpdatePresentation(bool completed)
    {
        if(!updateSplashActive)return;
        updateSplashCompleted=completed;
        if(completed)RecordPresentedVersion();
        updateSplashActive=false;
        updateSplash.Visibility=ViewStates.Gone;
        workspaceShell.Visibility=ViewStates.Visible;
    }

    // Package-only updates use the existing startup scan; no extra Google
    // consent, deployment write, verification or forced network call.
    async void FinishInstalledUpdate()
    {
        if(busy||!updateSplashActive)return;
        busy=true;bool completed=false;
        try
        {
            progress.Text="Checking saved activity…";
            await Task.Delay(50); // give Android a frame to draw/animate before checks
            if(state.OnboardingActivityChoice==OnboardingRules.Automatic)await StartChosenObservation();
            if(!state.BlockingDeliverySync){
                if(state.PublicRevision>=1)WorkspaceSync.Schedule(this);
                await Task.Run(()=>ActivityEngine.Scan(this,false));
                await Task.Run(()=>ActivitySync.CaptureAndSchedule(this));
            }
            progress.Text="";completed=true;
        }
        catch{progress.Text="We could not finish checking your account. Check the status in Settings. Your saved messages are unchanged.";}
        finally{busy=false;EndUpdatePresentation(completed);Refresh();}
    }
}
