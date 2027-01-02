using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Widget;
using Android.Gms.Auth.Api.Identity;
using Android.Gms.Common.Apis;
using Android.Gms.Tasks;
using InMyAbsence.Core;
using Task=System.Threading.Tasks.Task;

namespace InMyAbsence.AndroidApp;
[Activity(Label="In My Absence",MainLauncher=true,Exported=true,LaunchMode=LaunchMode.SingleTop,
    ConfigurationChanges=ConfigChanges.Orientation|ConfigChanges.ScreenSize)]
[IntentFilter(new[]{Intent.ActionView},Categories=new[]{Intent.CategoryDefault,Intent.CategoryBrowsable},DataScheme="inmyabsence-setup",DataHost="complete")]
public sealed partial class MainActivity:Activity
{
    const int ConsentRequest=431;
    const string Projects="https://www.googleapis.com/auth/script.projects";
    const string Deployments="https://www.googleapis.com/auth/script.deployments";
    readonly Dictionary<string,Button> buttons=[];
    TextView status=null!,progress=null!,activityStatus=null!,homeActivity=null!,usageHelp=null!,simulationStatus=null!,homeHeadline=null!,homeLast=null!,activityHeadline=null!,activityLast=null!,activityHeroCopy=null!,recentActivity=null!;
    ImageView homeHeroArt=null!,activityHeroArt=null!;
    LinearLayout setupPage=null!,welcomeCard=null!,checkInIntroCard=null!,connectCard=null!,homePage=null!,messagesPage=null!,activityPage=null!,settingsPage=null!,navigation=null!,accountAccessProblem=null!;
    ScrollView contentScroll=null!;
    WorkspaceInsets? workspaceInsets;
    readonly Dictionary<string,Button> navigationButtons=[];
    string currentPage="home";
    int setupStep;
    LinearLayout setupProgressCard=null!;
    ProgressBar setupProgressBar=null!;
    TextView setupProgressText=null!,setupProgressCount=null!,usageChoiceStatus=null!;
    TextView[] setupMilestones=[];
    bool googleAuthorizedThisSession,onboardingObservationAttempted;
    static readonly Color Green=Color.ParseColor("#2F795F");
    static readonly Color Ink=Color.ParseColor("#183A33");
    static readonly Color Sage=Color.ParseColor("#EDF3EE");
    static readonly Color PageBackground=Color.ParseColor("#F4F6F3");
    static readonly Color Muted=Color.ParseColor("#62776E");
    static readonly Color Line=Color.ParseColor("#E0E7E1");
    static readonly Color Deep=Color.ParseColor("#173E35");
    static readonly Color Mint=Color.ParseColor("#D7EBDC");
    static readonly Color Amber=Color.ParseColor("#835321");
    static readonly Color Warm=Color.ParseColor("#FCF2E1");
    BackendState state=null!;
    bool busy,autoSetupResumed,autoCloseResumed;
    TaskCompletionSource<AuthorizationResult>? consent;
    ISharedPreferences Prefs=>GetSharedPreferences("ima_backend",FileCreationMode.Private)!;
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        try{state=JsonSerializer.Deserialize<BackendState>(Prefs.GetString("state","{}")!)??throw new InvalidOperationException();}
        catch{state=new BackendState{Pending="LOCAL_STATE_UNREADABLE",Status="STOPPED"};}
        // Navigation only: the persisted backend, connection, keystore and activity stores are unchanged.
        setupStep=state.Status=="READY"&&state.Title.Length==0&&state.Pending.Length==0?OnboardingRules.ResumeStep(state.OnboardingActivityChoice):2;
        var root=new FrameLayout(this);
        var shell=workspaceShell=new LinearLayout(this){Orientation=Orientation.Vertical};
        root.SetBackgroundColor(PageBackground);
        root.AddView(shell,new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.MatchParent));
        BuildUpdateSplash(root);
        if(NeedsUpdatePresentation)BeginUpdatePresentation();
        shell.SetBackgroundColor(PageBackground);
        // Android 15+ draws edge-to-edge. Keep the workspace above actual system/IME insets.
        if(Build.VERSION.SdkInt>=BuildVersionCodes.R)
        {
            Window!.SetDecorFitsSystemWindows(false);
            workspaceInsets=new WorkspaceInsets();
            root.SetOnApplyWindowInsetsListener(workspaceInsets);
        }
        Window!.SetSoftInputMode(SoftInput.AdjustResize);
        contentScroll=new ScrollView(this){FillViewport=true};
        var layout=new LinearLayout(this){Orientation=Orientation.Vertical};
        layout.SetPadding(Dp(16),Dp(12),Dp(16),Dp(20));
        contentScroll.AddView(layout);
        shell.AddView(contentScroll,new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,0,1f));
        SetContentView(root);
        if(Build.VERSION.SdkInt>=BuildVersionCodes.R)
        {
            int appearance=(int)(WindowInsetsControllerAppearance.LightStatusBars|WindowInsetsControllerAppearance.LightNavigationBars);
            Window.InsetsController?.SetSystemBarsAppearance(appearance,appearance);
            root.RequestApplyInsets();
        }
        // Compact, fixed brand bar and preview indicator from the approved v7 design.
        var header=new LinearLayout(this){Orientation=Orientation.Vertical};
        header.SetBackgroundColor(PageBackground);
        header.SetPadding(Dp(16),Dp(10),Dp(16),Dp(8));
        var brand=new LinearLayout(this){Orientation=Orientation.Horizontal};brand.SetGravity(GravityFlags.CenterVertical);
        var icon=new ImageView(this);icon.SetImageResource(Resources!.GetIdentifier("ima_icon","drawable",PackageName));
        brand.AddView(icon,new LinearLayout.LayoutParams(Dp(36),Dp(36)));
        var brandText=new LinearLayout(this){Orientation=Orientation.Vertical};brandText.SetPadding(Dp(9),0,Dp(6),0);
        var wordmark=Label(brandText,"In My Absence",19,true);wordmark.SetPadding(0,0,0,0);
        var tagline=Label(brandText,"Your choices, your peace of mind.",11);tagline.SetTextColor(Muted);tagline.SetPadding(0,0,0,0);
        brand.AddView(brandText,new LinearLayout.LayoutParams(0,ViewGroup.LayoutParams.WrapContent,1f));
        var previewTag=Badge("Preview",Warm,Amber);
        brand.AddView(previewTag);
        header.AddView(brand);
        shell.AddView(header,0);
        progress=Label(layout,"",14);progress.SetPadding(0,Dp(5),0,0);progress.Visibility=ViewStates.Gone;
        progress.TextChanged+=(_,_)=>RenderSetupProgress();

        accountAccessProblem=Card(layout);
        Label(accountAccessProblem,"Account access needs attention",18,true);
        Label(accountAccessProblem,"Check access to your Google account before continuing.",14);
        Add(accountAccessProblem,"checkAccount","Check account access",()=>Finish(false));
        accountAccessProblem.Visibility=ViewStates.Gone;

        // A fresh user receives a short guided explanation before Google asks for consent.
        // Incomplete or ambiguous provisioning resumes at the connection screen, not at the beginning.
        setupPage=Page(layout);
        welcomeCard=Card(setupPage);
        WizardStep(welcomeCard,1);
        Label(welcomeCard,"At your own pace.",28,true);
        Label(welcomeCard,"A private place for the things you would like to say, in your own time and on your own terms.",17);
        Label(welcomeCard,"In My Absence will warn you before any eligible message can be delivered. In this preview, nothing can be delivered.",15);
        Add(welcomeCard,"welcomeNext","Get started",()=>SetupStep(1));

        checkInIntroCard=Card(setupPage);
        WizardStep(checkInIntroCard,2);
        Label(checkInIntroCard,"Let your phone check in for you.",25,true);
        Label(checkInIntroCard,"When you unlock your phone, In My Absence can register qualifying activity automatically, without you needing to open the app.",16);
        Label(checkInIntroCard,"In Android’s Usage Access settings, select In My Absence and allow access. We only use qualifying unlock times, not your messages or what you do in other apps.",15);
        Label(checkInIntroCard,"Automatic check-ins are optional and cannot tell us who is using your phone. You can change your choice at any time.",14);
        usageChoiceStatus=MutedLabel(checkInIntroCard,"",14);
        Add(checkInIntroCard,"checkInNext","Enable automatic check-ins",ChooseAutomaticCheckIns);
        Add(checkInIntroCard,"checkInManual","I’ll check in manually",()=>ChooseCheckInMode(OnboardingRules.Manual));
        Add(checkInIntroCard,"checkInBack","Back",()=>SetupStep(0));

        connectCard=Card(setupPage);
        WizardStep(connectCard,3);
        Label(connectCard,"Your Google account",25,true);
        Label(connectCard,"In My Absence uses your Google account to store your messages and files, record check-ins and, when activated in a future version, send your messages. We’ll set everything up privately on your account now.",16);
        Add(connectCard,"start","Connect my Google account",()=>Confirm("Connect your Google account?","In My Absence will set up its own folder and service privately on your Google account. Google asks for permission to create the service, read and write its own files, send email, and run scheduled tasks. It may show two sets of permissions. Your messages and files will be encrypted. In this preview, only an explicit test can send emails to you; real delivery and scheduled tasks remain off.",StartSetup));
        Add(connectCard,"connectBack","Back",()=>SetupStep(1));

        setupProgressCard=Card(setupPage);
        Label(setupProgressCard,"Setting up In My Absence",25,true);
        Label(setupProgressCard,"In My Absence is being set up privately on your Google account.",15);
        setupProgressBar=new ProgressBar(this,null,global::Android.Resource.Attribute.ProgressBarStyleHorizontal){Max=4};
        setupProgressBar.ProgressTintList=global::Android.Content.Res.ColorStateList.ValueOf(Green);
        setupProgressBar.ProgressBackgroundTintList=global::Android.Content.Res.ColorStateList.ValueOf(Line);
        setupProgressCard.AddView(setupProgressBar,new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,Dp(12)));
        setupProgressCount=MutedLabel(setupProgressCard,"",12);
        setupProgressText=Label(setupProgressCard,"Connecting to Google…",15,true);
        setupMilestones=new[]{"Google account access","Create your personal service","Connect this phone","Prepare message storage and email access"}.Select(x=>MutedLabel(setupProgressCard,x,14)).ToArray();
        status=Label(setupProgressCard,"",15,true);
        Add(setupProgressCard,"startAgain","Connect my Google account",StartSetup);
        Add(setupProgressCard,"retrySetup","Resume connection",StartSetup);
        Add(setupProgressCard,"continue","Continue Google setup",OpenSetup);
        Add(setupProgressCard,"setupCheck","Check account setup",()=>Finish(false));
        Add(setupProgressCard,"settings","Open Google Apps Script settings",()=>StartActivity(new Intent(Intent.ActionView,global::Android.Net.Uri.Parse("https://script.google.com/home/usersettings"))));
        Add(setupProgressCard,"setupCopy","Copy redacted diagnostics",Copy);

        homePage=Page(layout);
        Heading(homePage,"","Good to see you.","Decide what to share, who receives it and when.");
        BuildHero(homePage,"manual",out homeHeadline,out homeActivity,out homeLast,out homeHeroArt);
        var schedule=Card(homePage);
        Label(schedule,"Your release schedule",18,true);
        scheduleSummary=MutedLabel(schedule,"Delivery is disabled in this preview.",13);
        DraftButton(schedule,"Release settings",()=>Navigate("settings"));
        var stats=new LinearLayout(this){Orientation=Orientation.Horizontal};
        var counts=new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent);counts.TopMargin=Dp(12);
        homePage.AddView(stats,counts);
        homeDraftSummary=Stat(stats,"Messages","ima_nav_mail");
        homeRecipientSummary=Stat(stats,"Recipients","ima_stat_people");
        var messageHeading=Label(homePage,"Your messages",20,true);messageHeading.SetPadding(0,Dp(20),0,Dp(4));
        homeDraftList=Card(homePage);homeDraftList.SetPadding(Dp(13),Dp(10),Dp(13),Dp(10));
        Add(homePage,"homeMessages","View all messages",()=>Navigate("messages"));
        var recent=Card(homePage);
        Label(recent,"Recent activity",18,true);
        recentActivity=MutedLabel(recent,"",13);
        Add(recent,"homeActivity","View check-ins",()=>Navigate("activity"));

        messagesPage=Page(layout);
        BuildDraftWorkspace();

        activityPage=Page(layout);
        Heading(activityPage,"","Check-ins","Manage your automatic and manual check-ins.");
        BuildHero(activityPage,"manualActivity",out activityHeadline,out activityHeroCopy,out activityLast,out activityHeroArt);
        var activityCard=Card(activityPage);
        Label(activityCard,"Activity",18,true);
        activityStatus=MutedLabel(activityCard,"",13);
        Add(activityCard,"refresh","Refresh activity status",()=>ActivityAction(async()=>{await Task.Run(()=>ActivityEngine.Scan(this,false));await ActivitySync.CaptureAndSchedule(this);}));
        var automatic=Card(activityPage);
        Label(automatic,"Automatic activity",18,true);
        Label(automatic,"Only qualifying phone unlock times are recorded in this preview. They do not identify who used the phone.",15);
        Add(automatic,"usage","Open Usage Access settings",()=>StartActivity(new Intent(global::Android.Provider.Settings.ActionUsageAccessSettings)));
        usageHelp=Label(automatic,"In Android's Usage Access settings, select In My Absence and allow access. You can use manual check-ins without it.",14);
        Add(automatic,"observe","Enable automatic activity preview",()=>Confirm("Enable automatic activity preview?","In My Absence will record qualifying unlock times on your Google account. Automatic check-ins may take a little while to register. They do not establish who used the phone, and no messages can be delivered.",()=>ActivityAction(()=>ActivitySync.StartObservation(this))));
        Add(automatic,"stop","Stop automatic activity preview",()=>ActivityAction(()=>ActivitySync.StopObservation(this)));
        Add(automatic,"discard","Discard pending preview activity",()=>Confirm("Discard the pending preview?","If confirmation was lost, this check-in may already have been recorded. This stops retrying it locally; it cannot retract a receipt.",()=>ActivityAction(()=>ActivitySync.Discard(this))));

        settingsPage=Page(layout);
        Heading(settingsPage,"","Settings","Your preferences.");
        BuildReleasePreferences(settingsPage);
        BuildWorkspaceSettings(settingsPage);
        BuildDeliverySettings(settingsPage);
        var privacy=Card(settingsPage);
        Label(privacy,"Privacy & control",18,true);
        Label(privacy,"In My Absence is set up on your own Google account. Test messages, attachments and release settings are encrypted on this phone and, after account setup, in its own folder on your Google account. Your own Google service can read them when it needs to send them; this is not end-to-end encryption. Real monitoring and delivery remain disabled.",15);
        var diagnostic=Card(settingsPage);
        Label(diagnostic,"Preview & support",18,true);
        simulationStatus=Label(diagnostic,"",15);
        Add(diagnostic,"arm","Start a simulated pending release",()=>Confirm("Start a simulation?","A qualifying preview check-in may cancel an inert marker. No email, real release or scheduled server task exists.",()=>ActivityAction(()=>ActivitySync.Arm(this))));
        Add(diagnostic,"verify","Check account access",()=>Finish(false));
        Add(diagnostic,"copy","Copy redacted diagnostics",Copy);
        MutedLabel(diagnostic,"Version "+AppVersion,12);

        var closeCard=Card(settingsPage);
        Label(closeCard,"Close your service",18,true);
        MutedLabel(closeCard,"Stop this service permanently and remove its Google access before uninstalling. Losing or uninstalling your phone alone does not close it.");
        Add(closeCard,"closeBegin","Disconnect and close service",BeginClose);
        BuildClosePage(layout);

        navigation=new LinearLayout(this){Orientation=Orientation.Horizontal};
        navigation.SetPadding(Dp(8),Dp(5),Dp(8),Dp(4));
        navigation.SetBackgroundColor(Color.White);
        foreach(var item in new[]{("home","Overview","ima_nav_home"),("messages","Messages","ima_nav_mail"),("activity","Check-ins","ima_nav_activity"),("settings","Settings","ima_nav_settings")})
        {
            var key=item.Item1;
            var b=new Button(this){Text=item.Item2,TextSize=11};b.SetAllCaps(false);Flat(b);
            b.SetMinHeight(Dp(54));b.SetMinWidth(0);b.SetPadding(Dp(2),Dp(5),Dp(2),Dp(4));
            b.SetCompoundDrawablesWithIntrinsicBounds(0,Resources!.GetIdentifier(item.Item3,"drawable",PackageName),0,0);
            b.CompoundDrawablePadding=Dp(3);
            var width=new LinearLayout.LayoutParams(0,ViewGroup.LayoutParams.WrapContent,1f);width.LeftMargin=Dp(2);width.RightMargin=Dp(2);
            navigation.AddView(b,width);navigationButtons[key]=b;
            b.Click+=(_,_)=>Navigate(key);
        }
        var divider=new View(this);divider.SetBackgroundColor(Line);
        shell.AddView(divider,new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,Dp(1)));
        shell.AddView(navigation,new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent));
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
        if(intent?.Data?.Scheme=="inmyabsence-setup"&&intent.Data.Host=="complete")
        {
            state.BrowserReturns++;deliveryResumeAttempted=false;try{Save();}catch{}
        }
    }
    protected override void OnResume()
    {
        base.OnResume();
        if(status is not null&&!busy)
        {
            Refresh();
            // Existing-account upgrades take precedence over the ordinary foreground scan.
            if(updateSplashActive){
                if(ServiceUpdateNeeded){UpdateIntegratedService(false);return;}
                if(state.DeliveryAwaitingConsent&&IntegratedDeploymentsReady){CheckDeliveryAccess(true);return;}
                FinishInstalledUpdate();return;
            }
            if(state.CloseRequested)
            {
                if(!autoCloseResumed&&!state.CloseCompleted&&!PermissionCheckRequired&&!state.CloseVersionPending)CloseService();
                return;
            }
            if(state.OnboardingActivityChoice==OnboardingRules.Requested&&state.Status=="READY"&&state.Title.Length==0&&state.Pending.Length==0)
            {
                if(ActivityEngine.HasAccess(this)){ChooseCheckInMode(OnboardingRules.Automatic);}
                else{setupStep=1;Refresh();}
            }
            if(state.Status=="SETUP_COMPLETE"&&!state.AwaitingSetup&&state.OnboardingActivityChoice==OnboardingRules.Automatic&&!onboardingObservationAttempted)
            {ActivityAction(StartChosenObservation);return;}
            if(state.CanRetryRejectedCreate()&&!autoSetupResumed){StartSetup();return;}
            if(state.AwaitingSetup&&state.DeploymentsVerified&&state.Pending.Length==0){
                if(!state.IntegratedOnboarding||!deliveryResumeAttempted){deliveryResumeAttempted=true;Finish(true);}
                return;
            }
            if(state.Status=="SETUP_COMPLETE"&&state.DeploymentsVerified&&!IntegratedDeploymentsReady&&
               (state.WorkspaceUpgradeRequested||state.DeliveryUpgradeRequested)&&!integratedUpgradeAttempted){
                UpdateIntegratedService(false);return;
            }
            if(state.DeliveryAwaitingConsent&&IntegratedDeploymentsReady&&!deliveryResumeAttempted){
                CheckDeliveryAccess(true);return;
            }
            if(state.PublicRevision>=1&&!state.BlockingDeliverySync)try{WorkspaceSync.Schedule(this);}catch{}
            if(state.BlockingDeliverySync)return;
            if(state.Status=="SETUP_COMPLETE")ActivityAction(async()=>{await Task.Run(()=>ActivityEngine.Scan(this,false));await ActivitySync.CaptureAndSchedule(this);});
        }
    }
    sealed class WorkspaceInsets:Java.Lang.Object,View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(View view,WindowInsets insets)
        {
            // Called only on API 30+. Include the keyboard while editing; the bottom tab bar stays visible.
            var safe=insets.GetInsets(WindowInsets.Type.SystemBars()|WindowInsets.Type.DisplayCutout()|WindowInsets.Type.Ime());
            view.SetPadding(safe.Left,safe.Top,safe.Right,safe.Bottom);
            return insets;
        }
    }
    int Dp(int x)=>(int)(x*Resources!.DisplayMetrics!.Density+0.5f);
    LinearLayout Page(LinearLayout parent)
    {
        var page=new LinearLayout(this){Orientation=Orientation.Vertical};
        parent.AddView(page,new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent));
        return page;
    }
    GradientDrawable Rounded(Color fill,Color stroke,int radius)
    {
        var bg=new GradientDrawable();bg.SetColor(fill);bg.SetCornerRadius(Dp(radius));bg.SetStroke(Dp(1),stroke);return bg;
    }
    void SetupStep(int step)
    {
        if(busy)return;
        // Never allow a wizard back step to conceal unresolved backend state.
        if(state.Title.Length>0||state.Pending.Length>0||state.AwaitingSetup||state.Status!="READY")step=2;
        setupStep=step;Refresh();contentScroll.ScrollTo(0,0);
    }
    void ChooseCheckInMode(string choice)
    {
        if(busy||state.CloseRequested||state.Title.Length>0||state.Pending.Length>0||state.Status!="READY")return;
        state.OnboardingActivityChoice=choice;Save();SetupStep(2);
    }
    void ChooseAutomaticCheckIns()
    {
        if(busy||state.CloseRequested)return;
        if(ActivityEngine.HasAccess(this)){ChooseCheckInMode(OnboardingRules.Automatic);return;}
        state.OnboardingActivityChoice=OnboardingRules.Requested;Save();Refresh();
        try{StartActivity(new Intent(global::Android.Provider.Settings.ActionUsageAccessSettings));}
        catch{usageChoiceStatus.Text="Open Usage Access in Android Settings, or choose manual check-ins.";}
    }
    async Task StartChosenObservation()
    {
        if(state.OnboardingActivityChoice!=OnboardingRules.Automatic||onboardingObservationAttempted||
           state.CloseRequested||state.Status!="SETUP_COMPLETE"||state.AwaitingSetup||state.Pending.Length>0)return;
        onboardingObservationAttempted=true;
        if(!ActivityEngine.HasAccess(this))
        {
            state.OnboardingActivityChoice=OnboardingRules.Manual;Save();
            progress.Text="Phone activity access is off. You can enable automatic check-ins under Check-ins.";return;
        }
        try
        {
            await ActivitySync.StartObservation(this);
            state.OnboardingActivityChoice=OnboardingRules.Activated;Save();
        }
        catch
        {
            // A failed optional observer must not invalidate verified Google setup.
            // Do not automatically restart after the user later stops it.
            state.OnboardingActivityChoice=OnboardingRules.Manual;Save();
            progress.Text="Automatic check-ins could not start. You can enable them under Check-ins.";return;
        }
        try{await Task.Run(()=>ActivityEngine.Scan(this,false));await ActivitySync.CaptureAndSchedule(this);}
        catch{progress.Text="Automatic check-ins are enabled. Check the activity status if needed.";}
    }
    void RenderSetupProgress()
    {
        RenderUpdateProgress();
        if(setupProgressCard is null||setupProgressText is null)return;
        bool shown=setupProgressCard.Visibility==ViewStates.Visible&&setupPage.Visibility==ViewStates.Visible;
        progress.Visibility=!shown&&!string.IsNullOrWhiteSpace(progress.Text)?ViewStates.Visible:ViewStates.Gone;
        if(!shown)return;
        bool connected=false;try{connected=Device.Read(this).Connected;}catch{}
        int completed=OnboardingRules.CompletedMilestones(googleAuthorizedThisSession||state.ScriptId.Length>0||state.DeploymentsVerified,state.DeploymentsVerified,connected,state.DeliveryAccessConfirmed&&!state.AwaitingSetup);
        setupProgressBar.Progress=completed;
        setupProgressCount.Text=completed+" of 4 completed";
        setupProgressText.Text=completed==4?"Setup complete.":string.IsNullOrWhiteSpace(progress.Text)?state.AwaitingSetup?"Continue with Google to finish setting up.":"Your setup progress is saved.":progress.Text;
        string[] labels=["Google account access","Create your personal service","Connect this phone","Prepare message storage and email access"];
        for(int i=0;i<setupMilestones.Length;i++)
        {
            setupMilestones[i].Text=(i<completed?"✓  ":i==completed?"•  ":"○  ")+labels[i];
            setupMilestones[i].SetTextColor(i<completed?Green:i==completed?Ink:Muted);
        }
    }
    void Navigate(string page)
    {
        if(busy||state.CloseRequested||state.Status!="SETUP_COMPLETE"||!navigationButtons.ContainsKey(page))return;
        currentPage=page;Refresh();contentScroll.ScrollTo(0,0);
    }
    void ShowPages()
    {
        bool complete=!state.CloseRequested&&state.Status=="SETUP_COMPLETE"&&state.Pending.Length==0&&!state.AwaitingSetup;
        closePage.Visibility=state.CloseRequested?ViewStates.Visible:ViewStates.Gone;
        setupPage.Visibility=complete||state.CloseRequested?ViewStates.Gone:ViewStates.Visible;
        navigation.Visibility=complete?ViewStates.Visible:ViewStates.Gone;
        if(!complete&&(state.Title.Length>0||state.Pending.Length>0||state.AwaitingSetup||state.Status!="READY"))setupStep=2;
        welcomeCard.Visibility=setupStep==0?ViewStates.Visible:ViewStates.Gone;
        checkInIntroCard.Visibility=setupStep==1?ViewStates.Visible:ViewStates.Gone;
        bool showProgress=setupStep==2&&!complete&&!state.CloseRequested&&(busy||state.Status!="READY"||state.Title.Length>0||state.Pending.Length>0||state.AwaitingSetup);
        connectCard.Visibility=setupStep==2&&!showProgress?ViewStates.Visible:ViewStates.Gone;
        setupProgressCard.Visibility=showProgress?ViewStates.Visible:ViewStates.Gone;
        RenderSetupProgress();
        homePage.Visibility=complete&&currentPage=="home"?ViewStates.Visible:ViewStates.Gone;
        messagesPage.Visibility=complete&&currentPage=="messages"?ViewStates.Visible:ViewStates.Gone;
        activityPage.Visibility=complete&&currentPage=="activity"?ViewStates.Visible:ViewStates.Gone;
        settingsPage.Visibility=complete&&currentPage=="settings"?ViewStates.Visible:ViewStates.Gone;
        foreach(var entry in navigationButtons)
        {
            bool selected=entry.Key==currentPage;
            entry.Value.Enabled=!busy;
            entry.Value.Selected=selected;
            entry.Value.SetTextColor(selected?Ink:Muted);
            entry.Value.Background=Rounded(selected?Mint:Color.White,selected?Mint:Color.White,10);
        }
    }
    LinearLayout Card(LinearLayout parent)
    {
        var c=new LinearLayout(this){Orientation=Orientation.Vertical};
        c.SetPadding(Dp(15),Dp(15),Dp(15),Dp(12));
        c.Background=Rounded(Color.White,Line,16);
        var lp=new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent);lp.TopMargin=Dp(12);parent.AddView(c,lp);return c;
    }
    // Presentation-only helpers. Use the existing activity and connection actions.
    void Flat(Button b){b.StateListAnimator=null;b.Elevation=0;}
    TextView Badge(string value,Color fill,Color ink)
    {
        var t=new TextView(this){Text=value,TextSize=11};t.SetTextColor(ink);
        t.SetTypeface(null,TypefaceStyle.Bold);t.SetPadding(Dp(9),Dp(5),Dp(9),Dp(5));
        t.Background=Rounded(fill,fill,20);return t;
    }
    TextView MutedLabel(LinearLayout parent,string value,int size=13)
    {
        var t=Label(parent,value,size);t.SetTextColor(Muted);return t;
    }
    void Heading(LinearLayout parent,string eyebrow,string title,string description)
    {
        if(!string.IsNullOrWhiteSpace(eyebrow)){var k=Label(parent,eyebrow,11,true);k.SetTextColor(Muted);k.SetPadding(0,0,0,Dp(3));}
        var h=Label(parent,title,29,true);h.SetPadding(0,0,0,Dp(4));
        MutedLabel(parent,description,13);
    }
    void WizardStep(LinearLayout parent,int step)
    {
        MutedLabel(parent,"Step "+step+" of 3  ·  Getting started",12);
        var track=new LinearLayout(this){Orientation=Orientation.Horizontal};
        for(int i=1;i<=3;i++){
            var part=new View(this);part.Background=Rounded(i<=step?Green:Line,i<=step?Green:Line,3);
            var p=new LinearLayout.LayoutParams(0,Dp(4),1f);p.RightMargin=Dp(4);track.AddView(part,p);
        }
        var lp=new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent);lp.BottomMargin=Dp(16);parent.AddView(track,lp);
    }
    void BuildHero(LinearLayout parent,string actionKey,out TextView headline,out TextView copy,out TextView last,out ImageView art)
    {
        var hero=Card(parent);hero.Background=Rounded(Deep,Deep,20);
        hero.SetPadding(Dp(17),Dp(17),Dp(17),Dp(13));
        var top=new LinearLayout(this){Orientation=Orientation.Horizontal};top.SetGravity(GravityFlags.CenterVertical);hero.AddView(top);
        var words=new LinearLayout(this){Orientation=Orientation.Vertical};
        top.AddView(words,new LinearLayout.LayoutParams(0,ViewGroup.LayoutParams.WrapContent,1f));
        headline=Label(words,"",25,true);headline.SetTextColor(Color.White);
        art=new ImageView(this);art.SetImageResource(Resources!.GetIdentifier("ima_hero_check","drawable",PackageName));
        var a=new LinearLayout.LayoutParams(Dp(68),Dp(68));a.LeftMargin=Dp(6);top.AddView(art,a);
        copy=Label(hero,"",13);copy.SetTextColor(Mint);
        Add(hero,actionKey,"✓   I'm here",()=>ActivityAction(()=>ActivitySync.Manual(this)));
        buttons[actionKey].SetTextColor(Deep);buttons[actionKey].Background=Rounded(Mint,Mint,10);
        last=Label(hero,"",12);last.SetTextColor(Mint);last.SetPadding(0,Dp(1),0,0);
    }
    TextView Stat(LinearLayout row,string label,string iconName)
    {
        var tile=new LinearLayout(this){Orientation=Orientation.Vertical};tile.SetPadding(Dp(12),Dp(11),Dp(12),Dp(9));tile.Background=Rounded(Color.White,Line,14);
        var p=new LinearLayout.LayoutParams(0,ViewGroup.LayoutParams.WrapContent,1f);p.RightMargin=Dp(row.ChildCount==0?8:0);row.AddView(tile,p);
        var pic=new ImageView(this);pic.SetImageResource(Resources!.GetIdentifier(iconName,"drawable",PackageName));pic.Background=Rounded(Sage,Sage,8);
        pic.SetPadding(Dp(7),Dp(7),Dp(7),Dp(7));tile.AddView(pic,new LinearLayout.LayoutParams(Dp(34),Dp(34)));
        var count=Label(tile,"—",25,true);count.SetPadding(0,Dp(6),0,0);MutedLabel(tile,label,12);
        tile.Click+=(_,_)=>Navigate("messages");return count;
    }
    async void ActivityAction(Func<Task> operation)
    {
        if(busy)return;busy=true;Refresh();
        try{await operation();}
        catch(ProbeFailure e){progress.Text="Preview needs attention: "+e.Message;}
        catch{progress.Text="The preview action could not be completed. Check the status before retrying.";}
        finally{busy=false;Refresh();}
    }
    TextView Label(LinearLayout parent,string value,int size,bool bold=false)
    {
        var t=new TextView(this){Text=value,TextSize=size};t.SetTextColor(Ink);
        if(bold)t.SetTypeface(null,TypefaceStyle.Bold);t.SetPadding(0,0,0,Dp(8));parent.AddView(t);return t;
    }
    void Add(LinearLayout parent,string key,string title,Action action)
    {
        var b=new Button(this){Text=title,TextSize=14};b.SetAllCaps(false);Flat(b);
        bool primary=key is "start" or "startAgain" or "continue" or "manual" or "manualActivity" or "observe" or "welcomeNext" or "checkInNext";
        b.SetTextColor(primary?Color.White:Ink);
        b.Background=Rounded(primary?Green:Sage,primary?Green:Line,10);
        b.SetMinHeight(Dp(46));b.SetPadding(Dp(10),Dp(9),Dp(10),Dp(9));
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
        if(updateSplashActive){RenderUpdateProgress();return;}
        if(state.CloseRequested){accountAccessProblem.Visibility=ViewStates.Gone;ShowPages();RefreshClose();return;}
        ConnectionResult d;
        try{d=Device.Read(this);}catch{d=new ConnectionResult{Status="LOCAL_RESULT_INVALID"};}
        // Show only an issue in the normal workspace, never a permanent
        // successful verification badge. Setup phase progress lives above the wizard.
        bool setupComplete=state.Status=="SETUP_COMPLETE"&&!state.AwaitingSetup&&state.Pending.Length==0;
        status.Text=busy||setupComplete||state.Status=="READY"?"":state.Status=="ACCOUNT_SCRIPT_API_DISABLED"?"Google requires a one-time setting. Open the settings below, enable Google Apps Script API, then return.":
            state.CanRetryRejectedCreate()?"Account access needs attention. You can resume when ready.":
            state.Pending.Length>0?"We could not confirm setup. Your progress is saved. Copy the diagnostics for support.":
            state.AwaitingSetup?(d.Connected&&!AccountPermissionFailure(state.DeliveryError)?"Finishing account setup. Your messages stay saved.":"Continue with Google to finish setup."):"Account access needs attention.";
        status.Visibility=string.IsNullOrWhiteSpace(status.Text)?ViewStates.Gone:ViewStates.Visible;
        accountAccessProblem.Visibility=setupComplete&&(!d.Connected||state.DeliveryAwaitingConsent&&AccountPermissionFailure(state.DeliveryError))?ViewStates.Visible:ViewStates.Gone;
        homeHeroArt.Visibility=activityHeroArt.Visibility=ViewStates.Gone;
        homeHeadline.Text=activityHeadline.Text=d.Connected?"Your check-in":"Check-in unavailable";
        foreach(var b in buttons.Values)b.Enabled=!busy;
        buttons["start"].Visibility=state.Title.Length==0&&state.Pending.Length==0?ViewStates.Visible:ViewStates.Gone;
        buttons["startAgain"].Visibility=!busy&&state.Title.Length==0&&state.Pending.Length==0?ViewStates.Visible:ViewStates.Gone;
        usageChoiceStatus.Text=state.OnboardingActivityChoice==OnboardingRules.Requested&&!ActivityEngine.HasAccess(this)?"Usage access has not been enabled yet. You can try again or continue manually.":ActivityEngine.HasAccess(this)?"Phone activity access is available. Choose automatic check-ins to use it.":"";
        usageChoiceStatus.Visibility=string.IsNullOrWhiteSpace(usageChoiceStatus.Text)?ViewStates.Gone:ViewStates.Visible;
        buttons["retrySetup"].Visibility=state.CanRetryRejectedCreate()?ViewStates.Visible:ViewStates.Gone;
        buttons["continue"].Visibility=state.AwaitingSetup&&state.DeploymentsVerified&&(!state.IntegratedOnboarding||!d.Connected||AccountPermissionFailure(state.DeliveryError))?ViewStates.Visible:ViewStates.Gone;
        buttons["setupCheck"].Visibility=state.AwaitingSetup&&state.IntegratedOnboarding&&d.Connected?ViewStates.Visible:ViewStates.Gone;
        buttons["verify"].Visibility=state.DeploymentsVerified&&!state.AwaitingSetup?ViewStates.Visible:ViewStates.Gone;
        buttons["settings"].Visibility=state.Status=="ACCOUNT_SCRIPT_API_DISABLED"?ViewStates.Visible:ViewStates.Gone;
        buttons["connectBack"].Visibility=state.Status=="READY"&&state.Title.Length==0&&state.Pending.Length==0?ViewStates.Visible:ViewStates.Gone;
        buttons["setupCopy"].Visibility=state.Status!="READY"||state.Pending.Length>0?ViewStates.Visible:ViewStates.Gone;
        buttons["closeBegin"].Enabled=!busy&&state.DeploymentsVerified&&state.Status=="SETUP_COMPLETE"&&KeyVault.IsDeviceKey(this);
        ShowPages();
        try
        {
            var o=ActivityEngine.Read(this);var p=ActivitySync.Read(this);bool access=ActivityEngine.HasAccess(this);
            string sync=p.PendingId.Length>0?(p.Halted?"Pending activity needs attention":"Activity waiting to synchronise"):"No activity waiting to synchronise";
            string automatic=o.Running?(access?(o.Gap?"Automatic activity: coverage needs attention":"Automatic activity on"):"Automatic activity: permission missing"):"Automatic activity off";
            homeActivity.Text=activityHeroCopy.Text=p.PendingId.Length>0?sync:
                d.Connected?"Tap I’m here whenever you want to check in.":"Check account access to record new check-ins.";
            if(d.Connected&&p.LastObserved>0&&p.PendingId.Length==0){homeHeadline.Text=activityHeadline.Text="Check-in recorded.";homeHeroArt.Visibility=activityHeroArt.Visibility=ViewStates.Visible;}
            if(p.PendingId.Length>0)homeHeadline.Text=activityHeadline.Text=p.Halted?"Check-in needs attention.":"Check-in waiting to sync.";
            homeLast.Text=activityLast.Text=p.LastObserved>0?"Last check-in  ·  "+ActivityEngine.Time(p.LastObserved):"No check-ins yet";

            recentActivity.Text=automatic+"\n"+sync+"\nLast recorded check-in: "+ActivityEngine.Time(p.LastObserved);
            activityStatus.Text=automatic+"\nLatest qualifying unlock: "+ActivityEngine.Time(o.LastCandidate)+
                "\nLast recorded check-in: "+ActivityEngine.Time(p.LastObserved)+"\n"+sync+
                (o.Gap?"\nActivity history has a gap. No activity is inferred.":"");
            simulationStatus.Text="Simulated release: "+p.Marker.Replace('_',' ').ToLowerInvariant()+". No real delivery.";
            buttons["manual"].Enabled=!busy&&d.Connected&&p.PendingId.Length==0;
            buttons["manualActivity"].Enabled=buttons["manual"].Enabled;
            buttons["observe"].Visibility=!o.Running&&access?ViewStates.Visible:ViewStates.Gone;
            buttons["usage"].Visibility=access?ViewStates.Gone:ViewStates.Visible;
            usageHelp.Visibility=access?ViewStates.Gone:ViewStates.Visible;
            buttons["stop"].Visibility=o.Running?ViewStates.Visible:ViewStates.Gone;
            buttons["arm"].Enabled=!busy&&d.Connected&&p.PendingId.Length==0;
            buttons["observe"].Enabled=!busy&&d.Connected;
            buttons["discard"].Visibility=p.PendingId.Length>0?ViewStates.Visible:ViewStates.Gone;
        }catch{homeHeroArt.Visibility=activityHeroArt.Visibility=ViewStates.Gone;homeActivity.Text=activityHeroCopy.Text=activityStatus.Text=recentActivity.Text="Local activity status needs attention.";homeHeadline.Text=activityHeadline.Text="Check-in status unavailable.";homeLast.Text=activityLast.Text="";simulationStatus.Text="Simulation status unavailable.";foreach(var k in new[]{"manual","manualActivity","observe","stop","arm","refresh","discard"})buttons[k].Enabled=false;}
        RefreshWorkspace();RefreshDelivery();
        foreach(var b in buttons.Values)b.Alpha=b.Enabled?1f:0.56f;
    }
    void OpenSetup()
    {
        if(state.CloseRequested||!state.DeploymentsVerified||!state.AwaitingSetup||!Transport.IsEndpoint(state.PrivateUrl,state.PrivateId))return;
        deliveryResumeAttempted=false;
        StartActivity(new Intent(Intent.ActionView,global::Android.Net.Uri.Parse(state.PrivateUrl)));
    }
    async void StartSetup()
    {
        bool retry=state.CanRetryRejectedCreate();
        if(busy||state.CloseRequested||(!retry&&(state.Title.Length>0||state.Pending.Length>0)))return;
        autoSetupResumed=true;busy=true;progress.Text="Connecting to Google…";Refresh();contentScroll.ScrollTo(0,0);bool open=false;
        try
        {
            string token=await Authorize();
            googleAuthorizedThisSession=true;RenderSetupProgress();
            if(retry)
            {
                progress.Text="Refreshing account access…";
                await ClearCachedToken(token);
                token=await Authorize();
            }
            // Existing enrolment secret is retained. No remote project exists for
            // this definite rejection, so renew its unused enrolment deadline.
            byte[] secret=KeyVault.ReadOrCreate(this,true);
            try
            {
                if(KeyVault.IsDeviceKey(this))throw new ProbeFailure("EXISTING_DEVICE_KEY");
                state.EnrolCommitment=Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Convert.ToBase64String(secret))));
                state.EnrolDeadline=DateTimeOffset.UtcNow.AddHours(2).ToUnixTimeMilliseconds();Save();
            }finally{CryptographicOperations.ZeroMemory(secret);}
            progress.Text="In My Absence is being set up privately on your Google account.";
            try{await new Provisioner(token,state,Save,s=>progress.Text=s,RefreshGoogleToken).Create();}
            catch(ProbeFailure e) when(!retry&&e.Message=="GOOGLE_HTTP_401"&&state.CanRetryRejectedCreate())
            {
                // One bounded automatic refresh, ONLY after a definitely rejected first POST.
                progress.Text="Refreshing account access…";
                await ClearCachedToken(token);
                token=await Authorize();
                progress.Text="In My Absence is being set up privately on your Google account.";
                await new Provisioner(token,state,Save,s=>progress.Text=s,RefreshGoogleToken).Create();
            }
            progress.Text="Google will ask you to review the remaining permissions.";open=true;
        }
        catch(ProbeFailure e)
        {
            bool safeRetry=state.CanRetryRejectedCreate();
            // Preserve the definite rejection even if the user cancels the
            // subsequent consent/cache-clear step. Never expose tokens.
            if(!safeRetry)state.Status=e.Message;
            progress.Text=safeRetry?"We could not complete your Google connection. Resume when ready.":
                state.Pending.Length==0?"Account access needs attention.":"Your setup progress is saved. Copy the diagnostics for support; do not uninstall.";
            try{Save();}catch{}
        }
        catch
        {
            bool safeRetry=state.CanRetryRejectedCreate();
            if(!safeRetry)state.Status="GOOGLE_OR_NETWORK_ERROR";
            progress.Text=safeRetry?"We could not refresh Google authorisation. Resume when ready.":"Your setup progress is saved. Copy the diagnostics for support.";
            try{Save();}catch{}
        }
        finally{busy=false;Refresh();}
        if(open)OpenSetup();
    }
    async void Finish(bool resume)
    {
        if(busy||state.CloseRequested||!state.DeploymentsVerified||state.Pending.Length>0)return;
        busy=true;Refresh();progress.Text=state.AwaitingSetup?"Finishing setup…":"Checking account access…";
        try
        {
            if(resume){state.ResumeChecks++;Save();}
            var d=await Device.Complete(this,state);
            for(int attempt=1;!d.Connected&&attempt<RecoveryRules.MaxImmediateAttempts&&RecoveryRules.CanWaitForSetup(d.Status);attempt++)
            {
                progress.Text="Just a moment…";
                await Task.Delay(RecoveryRules.DelayMs(attempt));
                d=await Device.Complete(this,state);
            }
            if(d.Connected){
                state.Status="SETUP_COMPLETE";Save();
                if(IntegratedDeploymentsReady&&(state.IntegratedOnboarding||state.DeliveryAwaitingConsent)){
                    try{await CheckIntegratedAccessCore();}
                    catch(Exception e){RecordDeliveryFailure(e);}
                }
                else{state.AwaitingSetup=false;Save();progress.Text="";}
                RenderSetupProgress();
                await StartChosenObservation();
                if(!state.AwaitingSetup&&state.DeliveryAccessConfirmed)RecordPresentedVersion();
            }
            else{progress.Text=state.AwaitingSetup?"Account access needs attention. If Google is asking for permission, continue there.":"Account access needs attention. Check your Google permissions.";}
        }
        catch{progress.Text="Account access could not be checked. Please check your connection.";}
        finally{busy=false;Refresh();}
    }
    void Copy()
    {
        var d=Device.Read(this);var json=JsonSerializer.Serialize(new {stage="IMA-PREVIEW-20",uiPage=currentPage,updateSplashShown,updateSplashCompleted,updateVersionConfirmed=!VersionChanged,setupStep,localDraftStorageReady,localDraftCount,state.Status,state.Pending,state.AuthSilent,state.AuthInteractive,state.AuthCacheClears,state.AuthCacheClearFailures,retryableCreate401=state.CanRetryRejectedCreate(),
            state.SetupUiRevision,state.OnboardingActivityChoice,state.DeploymentsVerified,state.AwaitingSetup,state.BrowserReturns,state.ResumeChecks,keyWrapped=KeyVault.Exists(this),
            deviceStatus=d.Status,d.Connected,d.EnrolmentAcknowledged,d.RuntimeVerified,d.StorageVerified,d.PrivateAnonymousDenied,d.NegativeTests,d.MasterReplaced,d.SuccessfulChecks,
            noManualPairing=true,realDeliveryEnabled=false,realMonitoringEnabled=false,
            workspace=RedactedWorkspace(),
            delivery=new{state.PrivateRevision,state.PublicRevision,state.DeliveryUpgradeRequested,state.DeliveryAwaitingConsent,state.DeliveryAccessConfirmed,state.DeliveryStorageAccessConfirmed,state.DeliveryError,state.IntegratedOnboarding,versionPending=state.DeliveryVersionPendingRole.Length>0||state.IntegratedVersionPendingRole.Length>0||state.StorageRepairVersionPendingRole.Length>0||state.ComposerVersionPendingRole.Length>0||state.PlainVersionPendingRole.Length>0,testStatus=deliveryReceipt?.GetProperty("testStatus").GetString()},
            closure=new {state.CloseRequested,state.CloseVersionPending,CloseTerminalVersionRecorded=state.CloseVersion>0,state.ClosePrepareStage,state.ClosePrepareVersionKind,state.ClosePrepareManifestMatches,state.ClosePrepareDescriptionMatches,state.ClosePrepareIdentityMatches,state.ClosePrepareEndpointMatches,state.ClosePrepareSourceVerified,state.ClosePrepareReadbacks,state.CloseArchiveTarget,state.CloseArchiveVersionKind,state.CloseArchiveManifestMatches,state.CloseArchiveDescriptionMatches,state.CloseArchiveIdentityMatches,state.CloseArchiveSourceVerified,state.CloseArchiveReadbacks,state.ClosePublicDeleteAcknowledged,state.ClosePrivateDeleteAcknowledged,state.CloseServerConfirmed,state.CloseRuntimeAttempted,state.CloseRuntimeRevoked,state.ClosePublicArchived,state.ClosePrivateArchived,state.CloseManagementAttempted,state.CloseManagementRevoked,state.ClosePermissionsOwnerConfirmed,state.CloseCompleted},
            observation=ActivityEngine.Read(this),usageAccess=ActivityEngine.HasAccess(this),
            preview=RedactedPreview(ActivitySync.Read(this))},new JsonSerializerOptions{WriteIndented=true});
        var clip=(global::Android.Content.ClipboardManager)GetSystemService(ClipboardService)!;
        clip.PrimaryClip=ClipData.NewPlainText("Redacted diagnostics",json);Toast.MakeText(this,"Diagnostics copied",ToastLength.Short)!.Show();
    }
    object RedactedWorkspace()
    {
        try{var w=WorkspaceSync.Read(this);return new{state.PublicRevision,state.WorkspaceUpgradeRequested,state.WorkspaceVersionPending,w.Enabled,w.Status,w.LastError,w.AckRevision,w.PendingBaseRevision,w.Attempts,w.LastReceipt,pending=w.PendingTag.Length>0};}
        catch{return new{Status="WORKSPACE_LOCAL_INVALID"};}
    }
    static object RedactedPreview(PreviewState p)=>new {p.Status,p.PendingObserved,p.PendingSource,p.LastObserved,p.LastReceipt,p.LastSource,p.Attempts,p.BackgroundRuns,p.Accepted,p.Cancellations,p.Marker,p.Halted,pending=p.PendingId.Length>0};
    // Binding names for Java getter/has methods can vary between Microsoft binding revisions.
    static object? Member(object result,string name)
    {
        var t=result.GetType();
        return t.GetProperty(name,BindingFlags.Instance|BindingFlags.Public)?.GetValue(result)
            ??t.GetMethod(name,Type.EmptyTypes)?.Invoke(result,null)
            ??t.GetMethod("Get"+name,Type.EmptyTypes)?.Invoke(result,null);
    }
    // Google Play services can retain an access token after server-side revocation.
    // Clear only the token returned to this app; never log, persist or expose it.
    async Task<string> RefreshGoogleToken(string token)
    {
        progress.Text="Refreshing account access…";
        await ClearCachedToken(token);
        return await Authorize();
    }
    async Task ClearCachedToken(string token)
    {
        try
        {
            var factory=typeof(ClearTokenRequest).GetMethods(BindingFlags.Public|BindingFlags.Static)
                .Single(m=>m.ReturnType==typeof(ClearTokenRequest.Builder)&&m.GetParameters().Length==0);
            var builder=(ClearTokenRequest.Builder)factory.Invoke(null,null)!;
            builder.SetToken(token);
            var listener=new VoidListener();
            var task=Identity.GetAuthorizationClient(this).ClearToken(builder.Build());
            task.AddOnSuccessListener(listener);task.AddOnFailureListener(listener);task.AddOnCanceledListener(listener);
            await listener.Result.Task;
            state.AuthCacheClears++;Save();
        }
        catch
        {
            state.AuthCacheClearFailures++;try{Save();}catch{}
            throw new ProbeFailure("GOOGLE_TOKEN_CACHE_CLEAR_FAILED");
        }
    }
    sealed class VoidListener:Java.Lang.Object,IOnSuccessListener,IOnFailureListener,IOnCanceledListener
    {
        public TaskCompletionSource<bool> Result {get;}=new();
        // Task<Void> succeeds with null, unlike the authorization result.
        public void OnSuccess(Java.Lang.Object? result)=>Result.TrySetResult(true);
        public void OnFailure(Java.Lang.Exception e)=>Result.TrySetException(new ProbeFailure("GOOGLE_TOKEN_CACHE_CLEAR_FAILED"));
        public void OnCanceled()=>Result.TrySetException(new ProbeFailure("GOOGLE_TOKEN_CACHE_CLEAR_CANCELLED"));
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
            progress.Text="Google needs your permission. Select your Google account.";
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
        if(requestCode==WarningContactRequest){HandleWarningContact(resultCode,data);return;}
        if(requestCode==ContactRequest||requestCode==AttachmentRequest){HandleEditorResult(requestCode,resultCode,data);return;}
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



