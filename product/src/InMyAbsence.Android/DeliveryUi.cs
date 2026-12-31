using System.Security.Cryptography;
using System.Text.Json;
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
    bool deliveryResumeAttempted;
    void BuildDeliverySettings(LinearLayout parent)
    {
        var card=Card(parent);
        Label(card,"Delivery test",18,true);
        deliveryStatusText=MutedLabel(card,"Connect message storage and review a fictional message first.",13);
        MutedLabel(card,"Test the connected service with a warning, a reminder and one stored message, including its attachments, sent only to your own Google account. Live delivery remains off.",13);
        Add(card,"deliveryConnect","Connect delivery testing",()=>Confirm("Finish connecting delivery testing?",
            "Google will ask for one additional permission so In My Absence can read its own encrypted file on Google Drive. The app only uses this access for the Google Drive API. No emails will be sent until you explicitly run a test.",RunDeliverySetup));
        Add(card,"deliveryConsent","Continue Google connection",RunDeliverySetup);
        Add(card,"deliveryCheck","Check delivery status",()=>CheckDeliveryAccess(false));
        Add(card,"deliveryTest","Send test emails to me",()=>Confirm("Send three test emails to your own account?",
            "The test sends one warning, one reminder, and the first reviewed test message with its attachments to your connected Google account only. None of the selected recipients will be contacted. The grace period is simulated. Use fictional content only.",RunDeliveryTest));
    }
    void RefreshDelivery()
    {
        if(deliveryStatusText is null)return;
        try{
            var w=WorkspaceSync.Read(this);
            bool connected=state.PublicRevision==2&&state.PrivateRevision==2&&state.DeliveryAccessConfirmed&&!state.DeliveryAwaitingConsent;
            bool ready=w.Enabled&&w.AckRevision>0;
            buttons["deliveryConnect"].Visibility=!state.DeliveryUpgradeRequested&&ready?ViewStates.Visible:ViewStates.Gone;
            buttons["deliveryConsent"].Visibility=state.DeliveryUpgradeRequested&&!connected?ViewStates.Visible:ViewStates.Gone;
            buttons["deliveryCheck"].Visibility=state.PublicRevision==2&&state.PrivateRevision==2?ViewStates.Visible:ViewStates.Gone;
            buttons["deliveryTest"].Visibility=connected?ViewStates.Visible:ViewStates.Gone;
            buttons["deliveryTest"].Enabled=!busy&&connected&&ready;
            foreach(var k in new[]{"deliveryConnect","deliveryConsent","deliveryCheck"})buttons[k].Enabled=!busy&&!state.CloseRequested;
            if(!ready)deliveryStatusText.Text="Connect message storage and synchronise a fictional message first.";
            else if(!connected)deliveryStatusText.Text=state.DeliveryUpgradeRequested?"Finish account access for the delivery test.":"Connect delivery testing when ready.";
            else if(deliveryReceipt is JsonElement j){
                string test=j.GetProperty("testStatus").GetString()??"";
                deliveryStatusText.Text=test=="TEST_SENT"?"The mail service accepted all three test emails. Check your inbox. No selected recipients were contacted.":
                    test=="OUTCOME_UNKNOWN"?"A test email outcome is uncertain. The service will not repeat it. Check your inbox.":
                    test=="PREFLIGHT_FAILED"?"The test could not start (mail quota or access). Nothing was sent.":
                    j.GetProperty("reviewedCount").GetInt32()==0?"Review and synchronise a complete fictional message first.":"Ready to test your stored message. Live delivery is off.";
            }
            else deliveryStatusText.Text="Delivery test connected. Live delivery is off.";
        }catch{deliveryStatusText.Text="Delivery test needs attention. No real delivery is enabled.";}
    }
    async void RunDeliverySetup()
    {
        if(busy||state.CloseRequested||state.Status!="SETUP_COMPLETE")return;
        bool open=false;
        busy=true;Refresh();
        try{
            var w=WorkspaceSync.Read(this);
            if(!w.Enabled||w.AckRevision<=0){progress.Text="Synchronise your test messages first.";return;}
            if(ActivitySync.Read(this).PendingId.Length>0){progress.Text="Wait for the pending check-in to synchronise first.";return;}
            state.DeliveryUpgradeRequested=true;state.DeliveryAwaitingConsent=true;Save();
            await WorkspaceSync.WaitIdle();
            if(state.PublicRevision!=2||state.PrivateRevision!=2){
                progress.Text="Connecting the delivery test to Google…";
                string token=await Authorize();
                await new Provisioner(token,state,Save,s=>progress.Text=s,RefreshGoogleToken).UpgradeDelivery();
            }
            open=true;progress.Text="Google will ask you to confirm access to your stored messages.";
        }catch{progress.Text="Delivery connection progress is saved. Your messages are unchanged. Continue the connection when ready.";}
        finally{busy=false;Refresh();}
        if(open&&Transport.IsEndpoint(state.PrivateUrl,state.PrivateId)){
            deliveryResumeAttempted=false;
            StartActivity(new Intent(Intent.ActionView,global::Android.Net.Uri.Parse(state.PrivateUrl)));
        }
    }
    async Task<JsonElement> DeliveryRequest(bool sendTest)
    {
        if(state.CloseRequested||state.PublicRevision!=2||state.PrivateRevision!=2||!state.DeploymentsVerified||!KeyVault.IsDeviceKey(this)||
           !Transport.IsEndpoint(state.PublicUrl,state.PublicId))throw new ProbeFailure("DELIVERY_CONNECTION_REQUIRED");
        byte[] keyBytes=KeyVault.ReadOrCreate(this,false);
        byte[]? plain=null;
        try{
            string key=Convert.ToBase64String(keyBytes),payload="{}";
            if(sendTest){
                if(!state.DeliveryAccessConfirmed||state.DeliveryAwaitingConsent)throw new ProbeFailure("DELIVERY_CONNECTION_REQUIRED");
                await WorkspaceSync.WaitIdle();
                var w=WorkspaceSync.Read(this);plain=LocalDraftStore.ExportWorkspace(this);
                string tag=WorkspaceCrypto.Tag(keyBytes,plain);
                if(!w.Enabled||w.AckRevision<1||w.AckTag!=tag)throw new ProbeFailure("WORKSPACE_SYNC_REQUIRED");
                payload=JsonSerializer.Serialize(new{confirm="SEND_TEST_TO_ACCOUNT_OWNER",tag});
            }
            var request=Device.Request(key,sendTest?"deliveryTest":"deliveryStatus",payload);
            var j=Device.Verify(await Device.Post(state,request),request.nonce,key);
            if(j.GetProperty("status").GetString()!="DELIVERY_STATUS"||j.GetProperty("deliveryProtocol").GetInt32()!=1||
               !j.GetProperty("readVerified").GetBoolean()||j.GetProperty("realActivationAvailable").GetBoolean())throw new ProbeFailure("DELIVERY_STATUS_INVALID");
            return j;
        }finally{CryptographicOperations.ZeroMemory(keyBytes);if(plain is not null)CryptographicOperations.ZeroMemory(plain);}
    }
    async void CheckDeliveryAccess(bool resume)
    {
        if(busy||state.CloseRequested||state.PublicRevision!=2||state.PrivateRevision!=2)return;
        busy=true;deliveryResumeAttempted=true;Refresh();
        try{
            progress.Text="Checking your message connection…";
            deliveryReceipt=await Recovery.Run(()=>DeliveryRequest(false),e=>Recovery.IsTransient(e)||e is ProbeFailure p&&RecoveryRules.CanWaitForSetup(p.Message));
            state.DeliveryAccessConfirmed=true;state.DeliveryAwaitingConsent=false;Save();
            if(!Device.Read(this).Connected)await Device.Complete(this,state);
            WorkspaceSync.Schedule(this);await ActivitySync.CaptureAndSchedule(this);
            progress.Text="";
        }catch{progress.Text="Message account access needs attention. Continue the Google connection when ready.";}
        finally{busy=false;Refresh();}
    }
    async void RunDeliveryTest()
    {
        if(busy||state.CloseRequested||!state.DeliveryAccessConfirmed||state.DeliveryAwaitingConsent)return;
        busy=true;Refresh();
        try{
            progress.Text="Sending the test emails to your own account…";
            deliveryReceipt=await DeliveryRequest(true);progress.Text="";
        }catch(ProbeFailure e){
            progress.Text=e.Message=="WORKSPACE_SYNC_REQUIRED"?"Synchronise the latest saved messages before running the test.":
                "The test result could not be confirmed. Check delivery status before trying again.";
        }catch{progress.Text="The test result could not be confirmed. Check delivery status before trying again.";}
        finally{busy=false;Refresh();}
    }
}
