using Android.Views;
using Android.Widget;
using InMyAbsence.Core;
using Task=System.Threading.Tasks.Task;

namespace InMyAbsence.AndroidApp;

public sealed partial class MainActivity
{
    TextView? workspaceStatus,planTestStatus;
    bool resumedWorkspaceUpgrade;
    void BuildWorkspaceSettings(LinearLayout parent)
    {
        var card=Card(parent);
        Label(card,"Message storage",18,true);
        workspaceStatus=MutedLabel(card,"",13);
        MutedLabel(card,"Keep an encrypted copy of your test messages, selected files and release settings on your own Google account. Real delivery stays off.",13);
        Add(card,"workspaceEnable","Connect message storage",()=>Confirm("Connect message storage?","An encrypted copy of your saved test messages, attachments and settings will be stored in your existing Google account. The service can access the key; this is not end-to-end encryption. Keep this installation. Recovery after uninstall is not yet supported. No emails or scheduled tasks will be created.",()=>RunWorkspaceSync(true)));
        Add(card,"workspaceSync","Synchronise now",()=>RunWorkspaceSync(false));
        var test=Card(parent);
        Label(test,"Test your release process",18,true);
        planTestStatus=MutedLabel(test,"Review a test message and synchronise it first.",13);
        MutedLabel(test,"Advance the stored messages through an example warning and grace period. Nothing is emailed or released.",13);
        Add(test,"scheduleStart","Start release test",()=>RunSchedulePreview("start"));
        Add(test,"scheduleWarn","Simulate warning",()=>RunSchedulePreview("warning"));
        Add(test,"scheduleGrace","Simulate end of grace period",()=>RunSchedulePreview("grace"));
        Add(test,"scheduleStatus","Check release test",()=>RunSchedulePreview("status"));
    }
    void RefreshWorkspace()
    {
        if(workspaceStatus is null)return;
        try{
            var s=WorkspaceSync.Read(this);
            workspaceStatus.Text=state.PublicRevision==0?
                state.WorkspaceUpgradeRequested?"Message storage setup is saved. Continue when connected.":"Messages are saved on this phone.":
                !s.Enabled?"Message storage is ready to connect.":
                s.Status=="CONFLICT"?"Google copy has changed unexpectedly. Local messages are safe. Do not replace the copy blindly.":
                s.Status=="NEEDS_ATTENTION"?"Message storage needs attention. Your local messages remain saved.":
                s.Status=="SYNCED"?"Last confirmed copy: "+ActivityEngine.Time(s.LastReceipt)+". New edits wait for synchronisation.":
                "Messages saved on this phone; waiting for Google confirmation.";
            buttons["workspaceEnable"].Visibility=state.PublicRevision==0||!s.Enabled?ViewStates.Visible:ViewStates.Gone;
            buttons["workspaceEnable"].Text=state.WorkspaceUpgradeRequested?"Continue connecting message storage":"Connect message storage";
            buttons["workspaceSync"].Visibility=state.PublicRevision==1&&s.Enabled?ViewStates.Visible:ViewStates.Gone;
            foreach(var k in new[]{"workspaceEnable","workspaceSync","scheduleStart","scheduleWarn","scheduleGrace","scheduleStatus"})
                buttons[k].Enabled=!busy&&!state.CloseRequested&&(k.StartsWith("workspace")||(s.Enabled&&s.AckRevision>0));
        }catch{workspaceStatus.Text="Message storage needs attention.";}
    }
    async void RunWorkspaceSync(bool enable)
    {
        if(busy||state.CloseRequested||state.Status!="SETUP_COMPLETE"||!Device.Read(this).Connected)return;
        busy=true;Refresh();
        try
        {
            if(enable){state.WorkspaceUpgradeRequested=true;Save();}
            if(state.PublicRevision==0)
            {
                if(!state.WorkspaceUpgradeRequested)return;
                resumedWorkspaceUpgrade=true;
                progress.Text="Connecting message storage…";
                string token=await Authorize();
                var api=new Provisioner(token,state,Save,s=>progress.Text=s,RefreshGoogleToken);
                await api.UpgradeWorkspace();
            }
            if(!WorkspaceSync.Read(this).Enabled)WorkspaceSync.Enable(this);
            progress.Text="Synchronising your test messages…";
            await WorkspaceSync.Flush(this,true);
            WorkspaceSync.Schedule(this);
            progress.Text="";
        }
        catch{progress.Text="Message storage could not finish connecting. Your saved messages are unchanged. Setup will resume when reopened.";}
        finally{busy=false;Refresh();}
    }
    async void RunSchedulePreview(string action)
    {
        if(busy||state.CloseRequested||state.PublicRevision!=1)return;
        busy=true;Refresh();
        try{
            var j=await WorkspaceSync.TestSchedule(this,action);
            string phase=j.GetProperty("phase").GetString()??"";
            planTestStatus!.Text=phase=="NOT_STARTED"?"No active release test. A new check-in or saved change cancels it.":
                phase=="STARTED"?j.GetProperty("waiting").GetInt32()+" reviewed message(s) on hold. Simulate a warning next.":
                phase=="WARNING_SIMULATED"?j.GetProperty("grace").GetInt32()+" message(s) in the simulated grace period. No email sent.":
                phase=="GRACE_SIMULATED"?j.GetProperty("eligible").GetInt32()+" message(s) would be eligible in this test. Nothing delivered.":
                "Release test needs attention.";
        }
        catch(ProbeFailure e){planTestStatus!.Text=e.Message=="REVIEW_MESSAGE_FIRST"?"Review at least one complete test message.":e.Message=="WORKSPACE_SYNC_REQUIRED"?"Synchronise the latest changes first.":"The release test could not be confirmed. Start it again after checking storage.";}
        catch{planTestStatus!.Text="The release test could not be confirmed. No messages were sent.";}
        finally{busy=false;Refresh();}
    }
    void WorkspaceChanged()
    {
        try{
            if(WorkspaceSync.Read(this).Enabled){WorkspaceSync.Schedule(this,true);if(planTestStatus is not null)planTestStatus.Text="Saved changes need synchronising before a new release test.";}
        }catch{}
        RefreshWorkspace();
    }
}
