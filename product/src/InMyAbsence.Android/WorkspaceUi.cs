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
        Add(card,"workspaceEnable","Finish account setup",()=>Confirm("Finish connecting your Google account?","Encrypted copies of your messages and files will be stored in your own Google account.",RunDeliverySetup));
        Add(card,"workspaceSync","Synchronise now",()=>RunWorkspaceSync(false));
        var test=Card(parent);
        Label(test,"Test your release process",18,true);
        planTestStatus=MutedLabel(test,"Review a test message and synchronise it first.",13);
        MutedLabel(test,"Advance the stored messages through an example warning and grace period. Nothing is emailed or released.",13);
        Add(test,"scheduleStart","Start release test",()=>RunSchedulePreview("start"));
        Add(test,"scheduleWarn","Simulate warning",()=>RunSchedulePreview("warning"));
        Add(test,"scheduleGrace","Simulate end of grace period",()=>RunSchedulePreview("grace"));
        Add(test,"scheduleStatus","Check release test",()=>RunSchedulePreview("status"));
        // Individual backend timing tests remain in the automated suite, not normal setup.
        test.Visibility=ViewStates.Gone;
    }
    void RefreshWorkspace()
    {
        if(workspaceStatus is null)return;
        try{
            var s=WorkspaceSync.Read(this);
            workspaceStatus.Text=state.PublicRevision==0?
                state.WorkspaceUpgradeRequested?"Message storage setup is saved. Continue when connected.":"Messages are saved on this phone.":
                !s.Enabled?"Message storage will be enabled as part of account setup.":
                s.Status=="CONFLICT"?"Google copy has changed unexpectedly. Local messages are safe. Do not replace the copy blindly.":
                s.Status=="NEEDS_ATTENTION"?"Message storage needs attention. Your local messages remain saved.":
                s.Status=="SYNCED"?"Last confirmed copy: "+ActivityEngine.Time(s.LastReceipt)+". New edits wait for synchronisation.":
                "Messages saved on this phone; waiting for Google confirmation.";
            buttons["workspaceEnable"].Visibility=ViewStates.Gone;
            buttons["workspaceEnable"].Text="Finish account setup";
            buttons["workspaceSync"].Visibility=state.PublicRevision>=1&&s.Enabled&&s.Status!="SYNCED"&&!state.BlockingDeliverySync?ViewStates.Visible:ViewStates.Gone;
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
            if(!IntegratedDeploymentsReady){progress.Text="Finish account setup first.";return;}
            if(!WorkspaceSync.Read(this).Enabled)WorkspaceSync.Enable(this);
            progress.Text="Synchronising your saved messages…";
            await WorkspaceSync.Flush(this,true);
            WorkspaceSync.Schedule(this);
            if(state.DeliveryAwaitingConsent&&IsWorkspaceCurrent()){
                try{await CheckIntegratedAccessCore();}
                catch(Exception e){RecordDeliveryFailure(e);return;}
            }
            progress.Text="";
        }
        catch{progress.Text="Message storage could not finish connecting. Your saved messages are unchanged. Setup will resume when reopened.";}
        finally{busy=false;Refresh();}
    }
    async void RunSchedulePreview(string action)
    {
        if(busy||state.CloseRequested||state.PublicRevision<1)return;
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

