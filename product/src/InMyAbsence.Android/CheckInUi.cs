using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using InMyAbsence.Core;
using Task=System.Threading.Tasks.Task;

namespace InMyAbsence.AndroidApp;

public sealed partial class MainActivity
{
    const int HistoryPageSize=30;
    LinearLayout checkInList=null!;
    TextView automaticStatus=null!,usageHelp=null!;
    int historyOffset;
    ISharedPreferences? activityPreferences;
    ActivityPreferenceListener? activityListener;
    bool activityListening;

    void BuildCheckInHistory()
    {
        Heading(activityPage,"","Check-ins","Your confirmed check-ins, most recent first.");
        checkInList=Page(activityPage);
    }

    static string CheckInSource(string source)=>source switch {PreviewRules.Manual=>"Manual check-in",PreviewRules.Unlock=>"Automatic check-in",_=>"Check-in"};
    void RenderCheckInHistory(PreviewState p)
    {
        if(currentPage!="activity")return;
        checkInList.RemoveAllViews();
        if(p.PendingId.Length>0)
        {
            var pending=Card(checkInList);pending.Background=Rounded(Warm,Warm,12);
            Label(pending,p.Halted?"Check-in needs attention":"Waiting to synchronise",15,true).SetTextColor(Amber);
            MutedLabel(pending,CheckInSource(p.PendingSource)+" · "+ActivityEngine.Time(p.PendingObserved),13);
            MutedLabel(pending,"Not yet confirmed.",12);
        }
        var history=p.History;
        if(history.Count==0)
        {
            var empty=Card(checkInList);
            Label(empty,"No confirmed check-ins yet",16,true);
            MutedLabel(empty,"Your check-ins will appear here once confirmed.",13);
            return;
        }
        historyOffset=Math.Min(historyOffset,((history.Count-1)/HistoryPageSize)*HistoryPageSize);
        var page=history.Skip(historyOffset).Take(HistoryPageSize);
        foreach(var group in page.GroupBy(r=>DateTimeOffset.FromUnixTimeMilliseconds(r.ObservedAt).ToLocalTime().Date))
        {
            var day=MutedLabel(checkInList,group.Key.ToString("dddd, d MMMM yyyy"),13);
            day.SetPadding(Dp(3),Dp(16),0,0);
            var card=Card(checkInList);card.SetPadding(Dp(13),Dp(3),Dp(13),Dp(3));
            bool first=true;
            foreach(var entry in group)
            {
                if(!first){
                    var divider=new View(this);divider.SetBackgroundColor(Line);
                    card.AddView(divider,new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,Dp(1)));
                }
                first=false;
                var row=new LinearLayout(this){Orientation=Orientation.Horizontal};
                row.SetGravity(GravityFlags.CenterVertical);row.SetPadding(0,Dp(11),0,Dp(11));card.AddView(row);
                var pic=new ImageView(this);
                pic.SetImageResource(Resources!.GetIdentifier(entry.Source==PreviewRules.Manual?"ima_nav_activity":"ima_hero_check","drawable",PackageName));
                pic.Background=Rounded(Mint,Mint,10);pic.SetPadding(Dp(8),Dp(8),Dp(8),Dp(8));pic.ImportantForAccessibility=ImportantForAccessibility.No;
                row.AddView(pic,new LinearLayout.LayoutParams(Dp(40),Dp(40)));
                var text=new LinearLayout(this){Orientation=Orientation.Vertical};text.SetPadding(Dp(10),0,Dp(8),0);
                row.AddView(text,new LinearLayout.LayoutParams(0,ViewGroup.LayoutParams.WrapContent,1f));
                var title=Label(text,CheckInSource(entry.Source),15,true);title.SetPadding(0,0,0,0);
                var time=DateTimeOffset.FromUnixTimeMilliseconds(entry.ObservedAt).ToLocalTime().ToString("HH:mm:ss");
                var clock=new TextView(this){Text=time,TextSize=14};clock.SetTextColor(Muted);row.AddView(clock);
            }
        }
        if(historyOffset>0)DraftButton(checkInList,"Newer check-ins",()=>{historyOffset-=HistoryPageSize;RenderCheckInHistory(ActivitySync.Read(this));contentScroll.ScrollTo(0,0);});
        if(historyOffset+HistoryPageSize<history.Count)DraftButton(checkInList,"Older check-ins",()=>{historyOffset+=HistoryPageSize;RenderCheckInHistory(ActivitySync.Read(this));contentScroll.ScrollTo(0,0);});
        if(p.Accepted>history.Count)MutedLabel(checkInList,"Earlier check-ins are not available in this history.",12);
    }
    void BuildAutomaticActivitySettings()
    {
        var automatic=Card(settingsPage);
        Label(automatic,"Automatic check-ins",18,true);
        automaticStatus=MutedLabel(automatic,"",14);
        Label(automatic,"Qualifying phone unlocks can register a check-in. They do not establish who used the phone.",14);
        Label(automatic,"We recommend a screen lock, even if you only swipe to unlock. Without a lock screen, automatic unlock check-ins may not be available. You can still check in manually.",14);
        Add(automatic,"activityScreenLock","Open screen lock settings",OpenScreenLockSettings);
        Add(automatic,"usage","Open Usage Access settings",()=>StartActivity(new Intent(global::Android.Provider.Settings.ActionUsageAccessSettings)));
        usageHelp=Label(automatic,"In Android’s Usage Access settings, select In My Absence and allow access. Manual check-ins remain available without it.",14);
        Add(automatic,"observe","Enable automatic check-ins",()=>Confirm("Enable automatic check-ins?","In My Absence will record qualifying unlock times on your Google account. Automatic check-ins may take a little while to register. They do not establish who used the phone, and no messages can be delivered.",()=>ActivityAction(()=>ActivitySync.StartObservation(this))));
        Add(automatic,"stop","Stop automatic check-ins",()=>ActivityAction(()=>ActivitySync.StopObservation(this)));
        Add(automatic,"refresh","Refresh activity status",()=>ActivityAction(async()=>{await Task.Run(()=>ActivityEngine.Scan(this,false));await ActivitySync.CaptureAndSchedule(this);}));
    }

    // Refresh the visible list when the existing background worker persists
    // its signed receipt, without re-reading/decrypting the message workspace.
    sealed class ActivityPreferenceListener(MainActivity owner):Java.Lang.Object,ISharedPreferencesOnSharedPreferenceChangeListener
    {
        public void OnSharedPreferenceChanged(ISharedPreferences? sharedPreferences,string? key)
        {
            if(key!="state")return;
            owner.RunOnUiThread(()=>{
                if(!owner.activityListening||owner.busy||owner.updateSplashActive||owner.state.CloseRequested||
                   owner.state.Status!="SETUP_COMPLETE"||owner.state.AwaitingSetup)return;
                try{owner.RefreshActivityViews(Device.Read(owner));}
                catch{owner.RefreshActivityUnavailable();}
            });
        }
    }
    protected override void OnStart()
    {
        base.OnStart();
        activityPreferences=ActivitySync.Prefs(this);activityListener=new ActivityPreferenceListener(this);
        activityListening=true;activityPreferences.RegisterOnSharedPreferenceChangeListener(activityListener);
    }
    protected override void OnStop()
    {
        activityListening=false;
        if(activityListener is not null)activityPreferences?.UnregisterOnSharedPreferenceChangeListener(activityListener);
        activityListener=null;activityPreferences=null;
        base.OnStop();
    }

    void RefreshActivityViews(ConnectionResult d)
    {
        var o=ActivityEngine.Read(this);var p=ActivitySync.Read(this);bool access=ActivityEngine.HasAccess(this);
        string sync=p.Halted?"Check-in needs attention":"Check-in waiting to synchronise";
        string automatic=o.Running?(access?(o.Gap?"Coverage needs attention":"Enabled"):"Permission missing"):"Disabled";
        bool pending=p.PendingId.Length>0;
        homeHeadline.Text=pending?sync:d.Connected&&p.LastObserved>0?"Check-in recorded.":d.Connected?"Your check-in":"Check-in unavailable";
        homeHeroArt.Visibility=d.Connected&&p.LastObserved>0&&!pending?ViewStates.Visible:ViewStates.Gone;
        homeActivity.Text=pending?sync:d.Connected?"Tap I’m here whenever you want to check in.":"Check account access to record new check-ins.";
        homeLast.Text=p.LastObserved>0?"Last check-in  ·  "+ActivityEngine.Time(p.LastObserved):"No check-ins yet";
        automaticStatus.Text=automatic+(o.Running&&o.LastCandidate>0?"\nLatest qualifying unlock: "+ActivityEngine.Time(o.LastCandidate):"")+
            (o.Gap?"\nActivity history has a gap. No activity is inferred.":"");
        simulationStatus.Text="Simulated release: "+p.Marker.Replace('_',' ').ToLowerInvariant()+". No real delivery.";
        foreach(var k in new[]{"usage","stop","refresh","discard"})buttons[k].Enabled=!busy;
        buttons["manual"].Enabled=!busy&&d.Connected&&!pending;
        buttons["observe"].Visibility=!o.Running&&access?ViewStates.Visible:ViewStates.Gone;
        buttons["usage"].Visibility=access?ViewStates.Gone:ViewStates.Visible;
        usageHelp.Visibility=access?ViewStates.Gone:ViewStates.Visible;
        buttons["stop"].Visibility=o.Running?ViewStates.Visible:ViewStates.Gone;
        buttons["arm"].Enabled=!busy&&d.Connected&&!pending;
        buttons["observe"].Enabled=!busy&&d.Connected;
        buttons["discard"].Visibility=pending?ViewStates.Visible:ViewStates.Gone;
        foreach(var k in new[]{"manual","observe","stop","arm","refresh","discard","usage"})buttons[k].Alpha=buttons[k].Enabled?1f:0.56f;
        RenderCheckInHistory(p);
    }
    void RefreshActivityUnavailable()
    {
        homeHeroArt.Visibility=ViewStates.Gone;homeActivity.Text=automaticStatus.Text="Local activity status needs attention.";
        homeHeadline.Text="Check-in status unavailable.";homeLast.Text="";simulationStatus.Text="Simulation status unavailable.";
        foreach(var k in new[]{"manual","observe","stop","arm","refresh","discard"}){buttons[k].Enabled=false;buttons[k].Alpha=0.56f;}
        if(currentPage=="activity"){checkInList.RemoveAllViews();MutedLabel(checkInList,"Check-in history is unavailable. Your saved history has not been reset.");}
    }
}
