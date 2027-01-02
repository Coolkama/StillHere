using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Android.Content;
using Android.Views;
using Android.Widget;
using InMyAbsence.Core;
using Task=System.Threading.Tasks.Task;

namespace InMyAbsence.AndroidApp;

public sealed partial class MainActivity
{
    TextView? deliveryStatusText;
    JsonElement? deliveryReceipt;
    bool deliveryResumeAttempted,integratedUpgradeAttempted;
    bool IntegratedDeploymentsReady=>state.PublicRevision==6&&state.PrivateRevision==3;
    void BuildDeliverySettings(LinearLayout parent)
    {
        var card=Card(parent);
        Label(card,"Delivery test",18,true);
        deliveryStatusText=MutedLabel(card,"Checking account access…",13);
        MutedLabel(card,"Send a warning, a reminder and one reviewed test message with its attachments to your own Google account. Live delivery remains off.",13);
        Add(card,"deliveryConnect","Finish account setup",()=>Confirm("Finish connecting your Google account?",
            "In My Absence will update the existing service on your Google account, including encrypted message storage and email. Google may ask you to review its permissions. No real delivery will be enabled.",RunDeliverySetup));
        Add(card,"deliveryConsent","Review Google permissions",RunDeliverySetup);
        Add(card,"deliveryCheck","Check account access",()=>CheckDeliveryAccess(false));
        Add(card,"deliveryTest","Send test emails to me",()=>Confirm("Send three test emails to your own account?",
            "This test sends a warning, a reminder, and the first reviewed message with attachments to your connected Google account only. None of the selected recipients will be contacted. The grace period is simulated. Use fictional content only.",RunDeliveryTest));
    }
    static bool AccountPermissionFailure(string code)=>code is "WAITING_FOR_OWNER_APPROVAL_OR_REFUSED" or "ENDPOINT_NOT_JSON" or
        "DELIVERY_MEDIA_HTTP_401" or "DELIVERY_MEDIA_HTTP_403" or "DELIVERY_FETCH_PERMISSION_OR_NETWORK";
    static string SafeDeliveryCode(Exception e)=>e is ProbeFailure p&&Regex.IsMatch(p.Message,@"\A[A-Z0-9_]{1,100}\z")?p.Message:"DELIVERY_NETWORK_OR_SERVICE_ERROR";
    void RefreshDelivery()
    {
        if(deliveryStatusText is null)return;
        try{
            var w=WorkspaceSync.Read(this);
            bool connected=IntegratedDeploymentsReady&&state.DeliveryAccessConfirmed&&!state.DeliveryAwaitingConsent;
            bool ready=w.Enabled&&w.AckRevision>0&&w.PendingTag.Length==0&&w.Status=="SYNCED";
            bool reviewed=LocalDraftStore.Read(this).Any(d=>d.Reviewed);
            buttons["deliveryConnect"].Visibility=!IntegratedDeploymentsReady?ViewStates.Visible:ViewStates.Gone;
            buttons["deliveryConnect"].Text=state.PublicRevision>=4?"Finish account update":"Finish account setup";
            buttons["deliveryConsent"].Visibility=IntegratedDeploymentsReady&&!connected&&AccountPermissionFailure(state.DeliveryError)?ViewStates.Visible:ViewStates.Gone;
            buttons["deliveryCheck"].Visibility=IntegratedDeploymentsReady?ViewStates.Visible:ViewStates.Gone;
            buttons["deliveryCheck"].Text=connected?"Check test result":"Check account access";
            buttons["deliveryTest"].Visibility=ViewStates.Visible;
            buttons["deliveryTest"].Enabled=!busy&&connected&&ready&&reviewed;
            foreach(var k in new[]{"deliveryConnect","deliveryConsent","deliveryCheck"})buttons[k].Enabled=!busy&&!state.CloseRequested;
            if(!IntegratedDeploymentsReady)deliveryStatusText.Text=state.PublicRevision>=4?"An account update needs to finish.":"Account setup needs to finish.";
            else if(!connected&&AccountPermissionFailure(state.DeliveryError))deliveryStatusText.Text="Google account access needs attention. Review the permissions if Google requests them.";
            else if(!connected&&state.DeliveryError.Length>0)deliveryStatusText.Text="We could not finish checking the message service. Your saved messages are safe. Check account access or copy the support diagnostics.";
            else if(!connected)deliveryStatusText.Text="Finishing account setup privately on your Google account.";
            else if(!ready)deliveryStatusText.Text="Waiting for the latest saved messages to synchronise.";
            else if(!reviewed)deliveryStatusText.Text="Review a complete fictional message first.";
            else if(deliveryReceipt is JsonElement j&&j.TryGetProperty("testStatus",out var t)){
                string test=t.GetString()??"";
                deliveryStatusText.Text=test=="TEST_SENT"?"The mail service accepted all three test emails. Check your inbox. No selected recipients were contacted.":
                    test=="OUTCOME_UNKNOWN"?"A test email outcome is uncertain. The service will not repeat it. Check your inbox.":
                    test=="PREFLIGHT_FAILED"?"The test could not start (mail quota or access). Nothing was sent.":"Ready to send test emails.";
            }
            else deliveryStatusText.Text="Ready to send test emails.";
        }catch{deliveryStatusText.Text="Delivery test needs attention. No real delivery is enabled.";}
    }
    void RunDeliverySetup()=>UpdateIntegratedService(true);
    async void UpdateIntegratedService(bool interactive)
    {
        if(busy||state.CloseRequested||state.Status!="SETUP_COMPLETE"||state.AwaitingSetup)return;
        bool open=false,completed=false;
        integratedUpgradeAttempted=true;busy=true;BeginUpdatePresentation();Refresh();
        try{
            if(updateSplashActive)await Task.Delay(50); // allow the progress screen to draw
            if(!IntegratedDeploymentsReady){
                state.DeliveryUpgradeRequested=true;state.DeliveryAwaitingConsent=true;
                state.DeliveryAccessConfirmed=false;state.DeliveryStorageAccessConfirmed=false;state.DeliveryError="";Save();
                await WorkspaceSync.WaitIdle();
                progress.Text="Updating In My Absence privately on your Google account…";
                string token=await Authorize();
                await new Provisioner(token,state,Save,s=>progress.Text=s,RefreshGoogleToken).UpgradeDelivery();
            }
            try{await CheckIntegratedAccessCore();completed=true;}
            catch(Exception e){
                RecordDeliveryFailure(e);
                open=interactive&&AccountPermissionFailure(state.DeliveryError);
            }
        }catch(Exception e){RecordDeliveryFailure(e);}
        finally{busy=false;EndUpdatePresentation(completed);Refresh();}
        if(open&&Transport.IsEndpoint(state.PrivateUrl,state.PrivateId)){
            deliveryResumeAttempted=false;
            progress.Text="If Google needs additional approval, please review its permissions.";
            StartActivity(new Intent(Intent.ActionView,global::Android.Net.Uri.Parse(state.PrivateUrl)));
        }
    }
    async Task<(int Revision,string Tag)> CurrentWorkspaceReceipt()
    {
        byte[] keyBytes=KeyVault.ReadOrCreate(this,false);
        try{
            string key=Convert.ToBase64String(keyBytes);
            var q=Device.Request(key,"workspaceStatus","{}");
            var j=Device.Verify(await Device.Post(state,q),q.nonce,key);
            WorkspaceSync.RequireReadyReceipt(j);
            if(j.GetProperty("status").GetString()!="WORKSPACE_STATUS"||j.GetProperty("workspaceProtocol").GetInt32()!=1)throw new ProbeFailure("WORKSPACE_STATUS_INVALID");
            return (j.GetProperty("workspaceRevision").GetInt32(),j.GetProperty("workspaceTag").GetString()??"");
        }finally{CryptographicOperations.ZeroMemory(keyBytes);}
    }
    bool IsWorkspaceCurrent()
    {
        var w=WorkspaceSync.Read(this);
        if(!w.Enabled||w.Status!="SYNCED"||w.AckRevision<1||w.PendingTag.Length>0)return false;
        byte[] keyBytes=KeyVault.ReadOrCreate(this,false),plain=LocalDraftStore.ExportWorkspace(this);
        try{return w.AckTag==WorkspaceCrypto.Tag(keyBytes,plain);}
        finally{CryptographicOperations.ZeroMemory(keyBytes);CryptographicOperations.ZeroMemory(plain);}
    }
    async Task<JsonElement> DeliveryRequest(bool sendTest)
    {
        if(state.CloseRequested||!IntegratedDeploymentsReady||!state.DeploymentsVerified||!KeyVault.IsDeviceKey(this)||
           !Transport.IsEndpoint(state.PublicUrl,state.PublicId))throw new ProbeFailure("DELIVERY_CONNECTION_REQUIRED");
        byte[] keyBytes=KeyVault.ReadOrCreate(this,false);
        byte[]? plain=null;
        try{
            string key=Convert.ToBase64String(keyBytes),payload="{}";
            var w=WorkspaceSync.Read(this);
            if(sendTest){
                if(!state.DeliveryAccessConfirmed||state.DeliveryAwaitingConsent)throw new ProbeFailure("DELIVERY_CONNECTION_REQUIRED");
                await WorkspaceSync.WaitIdle();w=WorkspaceSync.Read(this);plain=LocalDraftStore.ExportWorkspace(this);
                string tag=WorkspaceCrypto.Tag(keyBytes,plain);
                if(!w.Enabled||w.AckRevision<1||w.AckTag!=tag||w.PendingTag.Length>0)throw new ProbeFailure("WORKSPACE_SYNC_REQUIRED");
                payload=JsonSerializer.Serialize(new{confirm="SEND_TEST_TO_ACCOUNT_OWNER",tag});
            }
            var request=Device.Request(key,sendTest?"deliveryTest":"deliveryStatus",payload);
            var j=Device.Verify(await Device.Post(state,request),request.nonce,key);
            if(j.GetProperty("deliveryProtocol").GetInt32()!=2||j.GetProperty("realActivationAvailable").GetBoolean())
                throw new ProbeFailure("DELIVERY_STATUS_INVALID");
            if(j.GetProperty("status").GetString()=="DELIVERY_NOT_READY"&&!j.GetProperty("readVerified").GetBoolean()){
                string reason=j.GetProperty("reason").GetString()??"";
                throw new ProbeFailure(Regex.IsMatch(reason,@"\A(?:DELIVERY|WORKSPACE)_[A-Z0-9_]{1,80}\z")?reason:"DELIVERY_SERVICE_ERROR");
            }
            if(j.GetProperty("status").GetString()!="DELIVERY_STATUS"||!j.GetProperty("readVerified").GetBoolean()||
               j.GetProperty("workspaceRevision").GetInt32()!=w.AckRevision||j.GetProperty("workspaceTag").GetString()!=w.AckTag)
                throw new ProbeFailure("DELIVERY_STATUS_INVALID");
            return j;
        }finally{CryptographicOperations.ZeroMemory(keyBytes);if(plain is not null)CryptographicOperations.ZeroMemory(plain);}
    }
    async Task CheckIntegratedAccessCore()
    {
        if(state.CloseRequested||!IntegratedDeploymentsReady||!state.DeploymentsVerified||!KeyVault.IsDeviceKey(this))
            throw new ProbeFailure("DELIVERY_CONNECTION_REQUIRED");
        progress.Text="Checking account access…";
        // The signed metadata receipt proves the public endpoint can use Drive.
        // Enable normal encrypted writes independently of server media/decrypt.
        var remote=await Recovery.Run(()=>CurrentWorkspaceReceipt(),e=>Recovery.IsTransient(e)||e is ProbeFailure p&&RecoveryRules.CanWaitForSetup(p.Message));
        state.DeliveryStorageAccessConfirmed=true;Save();
        if(!WorkspaceSync.Read(this).Enabled)WorkspaceSync.Enable(this);
        var initial=WorkspaceSync.Read(this);
        bool reconcile=remote.Revision!=initial.AckRevision||remote.Tag!=initial.AckTag;
        for(int attempt=1;attempt<=RecoveryRules.MaxImmediateAttempts;attempt++){
            if(!reconcile&&await Task.Run(IsWorkspaceCurrent))break;
            progress.Text="Synchronising your saved messages…";
            await Task.Run(()=>WorkspaceSync.Flush(this,attempt==1));reconcile=false;
            if(await Task.Run(IsWorkspaceCurrent))break;
            var ws=WorkspaceSync.Read(this);
            if(ws.Status=="CONFLICT")throw new ProbeFailure("WORKSPACE_CONFLICT");
            if(attempt<RecoveryRules.MaxImmediateAttempts)await Task.Delay(RecoveryRules.DelayMs(attempt));
        }
        if(!await Task.Run(IsWorkspaceCurrent)){WorkspaceSync.Schedule(this);throw new ProbeFailure("WORKSPACE_SYNC_REQUIRED");}
        progress.Text=updateSplashActive?"Checking the updated service…":"Finishing account setup…";
        deliveryReceipt=await Recovery.Run(()=>DeliveryRequest(false),e=>Recovery.IsTransient(e)||e is ProbeFailure p&&p.Message=="DELIVERY_STATUS_INVALID");
        state.DeliveryAccessConfirmed=true;state.DeliveryAwaitingConsent=false;state.DeliveryError="";
        bool firstSetup=state.IntegratedOnboarding;
        if(firstSetup){state.AwaitingSetup=false;state.IntegratedOnboarding=false;}
        Save();WorkspaceSync.Schedule(this);await Task.Run(()=>ActivitySync.CaptureAndSchedule(this));progress.Text="";
        if(firstSetup)RecordPresentedVersion();
    }
    void RecordDeliveryFailure(Exception e)
    {
        state.DeliveryAccessConfirmed=false;state.DeliveryAwaitingConsent=true;state.DeliveryError=SafeDeliveryCode(e);Save();
        deliveryReceipt=null;
        progress.Text=AccountPermissionFailure(state.DeliveryError)?"Google account access needs attention. Review permissions if requested.":
            state.DeliveryError=="WORKSPACE_SYNC_REQUIRED"?"Your saved messages are safe. Waiting for synchronisation.":
            "We could not finish checking your message service. Your saved messages are safe.";
    }
    async void CheckDeliveryAccess(bool resume)
    {
        if(busy||state.CloseRequested||!IntegratedDeploymentsReady)return;
        busy=true;deliveryResumeAttempted=true;bool completed=false;
        if(state.DeliveryAwaitingConsent)BeginUpdatePresentation();
        Refresh();
        try{if(updateSplashActive)await Task.Delay(50);await CheckIntegratedAccessCore();completed=true;}
        catch(Exception e){RecordDeliveryFailure(e);}
        finally{busy=false;EndUpdatePresentation(completed);Refresh();}
    }
    async void RunDeliveryTest()
    {
        if(busy||state.CloseRequested||!state.DeliveryAccessConfirmed||state.DeliveryAwaitingConsent)return;
        busy=true;Refresh();
        try{
            if(!IsWorkspaceCurrent())throw new ProbeFailure("WORKSPACE_SYNC_REQUIRED");
            progress.Text="Sending the test emails to your own account…";
            deliveryReceipt=await DeliveryRequest(true);progress.Text="";
        }catch(ProbeFailure e){
            progress.Text=e.Message=="WORKSPACE_SYNC_REQUIRED"?"Synchronise the latest saved messages before running the test.":
                "The test result could not be confirmed. Check delivery status before trying again.";
        }catch{progress.Text="The test result could not be confirmed. Check delivery status before trying again.";}
        finally{busy=false;Refresh();}
    }
}
