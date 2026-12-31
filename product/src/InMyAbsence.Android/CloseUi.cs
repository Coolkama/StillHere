using Android.Content;
using Android.Views;
using Android.Widget;
using InMyAbsence.Core;
using Task=System.Threading.Tasks.Task;

namespace InMyAbsence.AndroidApp;

public sealed partial class MainActivity
{
    LinearLayout closePage=null!;
    TextView closeHeading=null!,closeDetails=null!,closeNote=null!;
    bool ArchiveConfirmed=>state.ClosePublicArchived&&state.ClosePrivateArchived;
    bool PermissionConfirmed=>(state.CloseRuntimeRevoked&&state.CloseManagementRevoked)||state.ClosePermissionsOwnerConfirmed;
    bool PermissionCheckRequired=>state.CloseServerConfirmed&&ArchiveConfirmed&&state.CloseManagementAttempted&&!PermissionConfirmed;

    void BuildClosePage(LinearLayout parent)
    {
        closePage=Page(parent);
        closeHeading=Label(closePage,"Closing your service",28,true);
        var card=Card(closePage);
        closeDetails=Label(card,"",14);
        closeNote=MutedLabel(card,"",13);
        Add(card,"closeRetry","Continue closing service",()=>CloseService());
        Add(card,"closeGoogle","Review Google account access",()=>StartActivity(new Intent(Intent.ActionView,global::Android.Net.Uri.Parse("https://myaccount.google.com/connections"))));
        Add(card,"closeConfirmGoogle","I have removed the relevant Google connections",ConfirmGoogleRemoval);
        Add(card,"closeDeleteDrafts","Delete all local drafts",DeleteClosedDrafts);
        // Android owns the uninstall confirmation. No additional package deletion permission.
        Add(card,"closeUninstall","Open app info to uninstall",()=>StartActivity(new Intent(global::Android.Provider.Settings.ActionApplicationDetailsSettings,global::Android.Net.Uri.Parse("package:"+PackageName))));
        Add(card,"closeCopy","Copy redacted diagnostics",Copy);
        closePage.Visibility=ViewStates.Gone;
    }
    void BeginClose()
    {
        if(busy||state.CloseRequested||state.Status!="SETUP_COMPLETE"||!state.DeploymentsVerified||!KeyVault.IsDeviceKey(this))return;
        Confirm("Close your service permanently?",
            "This stops automatic activity and check-ins, cancels the simulated release, closes this service's two Google deployments and removes their Google authorisations. Google may ask you to confirm your account. This cannot be undone. Your local drafts and Google test folder are retained. Any encrypted Google workspace copy will remain in the folder; closing removes this service’s key, so it cannot be recovered by this app. Do not uninstall until closure is confirmed.",
            ()=>CloseService());
    }
    void RefreshClose()
    {
        closeHeading.Text=state.CloseCompleted?"Your service is closed.":PermissionCheckRequired?"Google access needs checking":"Closing your service";
        string check(bool done,string label)=> (done?"✓  ":"•  ")+label;
        closeDetails.Text=check(state.CloseRequested,"Check-ins disabled on this installation")+"\n"+
            check(state.CloseServerConfirmed,"Server closure and no scheduled tasks confirmed")+"\n"+
            check(state.ClosePublicArchived,"Public deployment retired")+"\n"+
            check(state.ClosePrivateArchived,"Owner-only deployment retired")+"\n"+
            check(state.CloseRuntimeRevoked,"Script runtime revocation acknowledged")+"\n"+
            check(state.CloseManagementRevoked,"Android Google grant revocation acknowledged")+
            (state.ClosePermissionsOwnerConfirmed?"\n✓  Google access checked by you":"")+
            (state.CloseCompleted?"\n✓  Local device credentials removed":"");
        closeNote.Text=state.CloseCompleted?
            "No real messages were ever enabled in this preview. Your local drafts can be removed here or by uninstalling. The inactive script project and Google test folder (including any encrypted workspace copy) remain in your Google account."
            :PermissionCheckRequired?
            "The service is closed and its deployments are retired, but Google did not confirm every revocation. Check your Google connections, remove only this app and its current preview script entry, then confirm below. Other projects are not changed."
            :state.CloseVersionPending?"We could not confirm the server update. Please keep this installation and copy the diagnostics for support."
            :"Please keep this installation until these checks finish. We automatically resume interrupted closure when you reopen the app. No real messages can be sent.";
        foreach(var key in new[]{"closeRetry","closeGoogle","closeConfirmGoogle","closeDeleteDrafts","closeUninstall","closeCopy"})
        {buttons[key].Enabled=!busy;buttons[key].Alpha=busy?0.56f:1f;}
        buttons["closeRetry"].Visibility=!state.CloseCompleted&&!PermissionCheckRequired&&!state.CloseVersionPending?ViewStates.Visible:ViewStates.Gone;
        buttons["closeGoogle"].Visibility=PermissionCheckRequired||state.CloseCompleted?ViewStates.Visible:ViewStates.Gone;
        buttons["closeConfirmGoogle"].Visibility=PermissionCheckRequired?ViewStates.Visible:ViewStates.Gone;
        buttons["closeDeleteDrafts"].Visibility=state.CloseCompleted?ViewStates.Visible:ViewStates.Gone;
        buttons["closeUninstall"].Visibility=state.CloseCompleted?ViewStates.Visible:ViewStates.Gone;
    }
    async void CloseService()
    {
        if(busy||state.CloseCompleted||state.CloseVersionPending)return;
        autoCloseResumed=true;busy=true;
        try
        {
            // Never permit normal operations again after explicit closure. Persist first.
            state.CloseRequested=true;Save();Refresh();contentScroll.ScrollTo(0,0);
            progress.Text="Stopping local check-ins…";
            await ActivitySync.FreezeForClose(this);
            await WorkspaceSync.FreezeForClose(this);
            if(!ArchiveConfirmed)
            {
                progress.Text="Confirming access to your own Google project…";
                string token=await Authorize();
                var api=new Provisioner(token,state,Save,s=>progress.Text=s,RefreshGoogleToken);
                if(!state.CloseServerConfirmed)
                {
                    progress.Text="Preparing the terminal preview deployment…";
                    await api.PrepareClose();
                    progress.Text="Closing service and checking scheduled tasks…";
                    await Recovery.Run(()=>Device.CloseOperation(this,state,false),
                        e=>Recovery.IsTransient(e)||e is ProbeFailure p&&RecoveryRules.CanWaitForCloseReceipt(p.Message),
                        ()=>progress.Text="Waiting for the server to confirm closure…");
                    state.CloseServerConfirmed=true;Save();
                }
                if(!state.CloseRuntimeAttempted)
                {
                    // Persist BEFORE a call that can revoke its own right to reply.
                    state.CloseRuntimeAttempted=true;Save();
                    progress.Text="Removing the script's runtime authorisation…";
                    try
                    {
                        await Device.CloseOperation(this,state,true);
                        state.CloseRuntimeRevoked=true;Save();
                    }
                    catch{state.CloseRuntimeRevoked=false;Save();}
                }
                progress.Text="Retiring the two verified deployments…";
                if(!state.ClosePublicArchived)await api.ArchiveForClose(false);
                if(!state.ClosePrivateArchived)await api.ArchiveForClose(true);
                await TryRevokeManagement(api.CurrentToken);
            }
            else if(!state.CloseManagementAttempted)
            {
                progress.Text="Confirming app authorisation for removal…";
                string token=await Authorize();
                await TryRevokeManagement(token);
            }
            if(PermissionConfirmed)FinishCloseLocal();
            else progress.Text="Service closed; Google account access needs your confirmation.";
        }
        catch(ProbeFailure e){state.Status=e.Message;try{Save();}catch{}progress.Text="Closure progress is saved. Please keep this installation."+(state.CloseVersionPending?" Copy the diagnostics for support.":" The app will resume the checks when reopened.");}
        catch{state.Status="CLOSE_INTERRUPTED";try{Save();}catch{}progress.Text="Closure progress is saved. Please keep this installation."+(state.CloseVersionPending?" Copy the diagnostics for support.":" The app will resume the checks when reopened.");}
        finally{busy=false;Refresh();}
    }
    async Task TryRevokeManagement(string token)
    {
        if(!ArchiveConfirmed||state.CloseManagementAttempted)return;
        state.CloseManagementAttempted=true;Save();
        progress.Text="Revoking this app's Google authorisation…";
        try{await Transport.RevokeManagement(token);state.CloseManagementRevoked=true;Save();}
        catch{state.CloseManagementRevoked=false;Save();}
        // Revocation acknowledgement is independent of the local cache. Avoid
        // leaving a stale management token for a later fresh installation.
        if(state.CloseManagementRevoked)
        {
            try{await ClearCachedToken(token);}
            catch{/* Documented as a separate cache-clear failure; revocation still acknowledged. */}
        }
    }
    void FinishCloseLocal()
    {
        if(!state.CloseServerConfirmed||!ArchiveConfirmed||!PermissionConfirmed)
            throw new ProbeFailure("CLOSE_NOT_CONFIRMED");
        // These operations are idempotent. Keep the terminal fence and recovery checkpoint.
        KeyVault.Remove(this);Device.ClearConnection(this);ActivityEngine.Reset(this);ActivitySync.ClearClosedHistory(this);WorkspaceSync.ClearClosed(this);
        state.DeploymentsVerified=false;state.Status="SERVICE_CLOSED";state.CloseCompleted=true;
        try{Save();}catch{state.CloseCompleted=false;throw;}
        progress.Text="Closure complete. You can now uninstall safely.";
    }
    void ConfirmGoogleRemoval()
    {
        if(!PermissionCheckRequired||busy)return;
        Confirm("Confirm Google access removed?",
            "Only confirm if you checked your Google account and removed any remaining access for In My Absence and this service's preview script. This confirmation is not an independent Google API receipt. The two deployments are already retired.",
            ()=>{
                try{state.ClosePermissionsOwnerConfirmed=true;Save();FinishCloseLocal();}
                catch{progress.Text="Local cleanup did not complete. Continue closing service to retry.";}
                Refresh();
            });
    }
    void DeleteClosedDrafts()
    {
        if(!state.CloseCompleted)return;
        Confirm("Delete all local drafts?","This permanently removes the encrypted draft store from this installation. No Google Drive files will be deleted.",()=>{
            try{LocalDraftStore.RemoveAll(this);localDraftCount=0;localDraftStorageReady=true;progress.Text="Local drafts removed.";}
            catch{progress.Text="Local draft removal was not confirmed. You may retry or uninstall.";}
            Refresh();
        });
    }
}

