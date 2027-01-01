using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Text;
using Android.Views;
using Android.Widget;
using InMyAbsence.Core;

namespace InMyAbsence.AndroidApp;

public sealed partial class MainActivity
{
    const int ContactRequest=432,AttachmentRequest=433,WarningContactRequest=434;
    bool warningContactPending;
    LinearLayout? contactTarget;
    int pickerGeneration;
    TextView? scheduleSummary,preferenceError;
    EditText? defaultWarning,defaultGrace,warningEmail,timeZone,reviewDays;
    static string ScheduleText(ReleaseSchedule s)=>"Warning after "+s.WarningDays+" days · "+s.GraceDays+" days to respond";
    EditText NumberField(LinearLayout parent,string label,int value)
    {
        var field=DraftField(parent,label,value.ToString());
        field.InputType=InputTypes.ClassNumber;return field;
    }
    static int ParseNumber(EditText field)
    {
        if(!int.TryParse(field.Text,out var number))throw new ArgumentException("Enter a whole number of days.");
        return number;
    }
    void BuildReleasePreferences(LinearLayout parent)
    {
        var card=Card(parent);
        Label(card,"Release settings",18,true);
        MutedLabel(card,"Plan when you would receive a warning and how much time you would have to respond. No schedule is active in this preview.");
        defaultWarning=NumberField(card,"Warning after (days)",releasePreferences.Schedule.WarningDays);
        defaultGrace=NumberField(card,"Grace period (days)",releasePreferences.Schedule.GraceDays);
        warningEmail=DraftField(card,"Warning email (test address)",releasePreferences.WarningEmail,email:true,chooseContact:PickWarningContact);
        timeZone=DraftField(card,"Time zone",releasePreferences.TimeZoneId);
        DraftButton(card,"Use phone's time zone",()=>timeZone.Text=TimeZoneInfo.Local.Id);
        Label(card,"Message reminders",17,true);
        MutedLabel(card,"Choose when to review older messages. This preview shows reminders in the app, not by email.");
        reviewDays=NumberField(card,"Review after (days; 0 = off)",releasePreferences.ReviewAfterDays);
        preferenceError=Label(card,"",13,true);preferenceError.SetTextColor(Amber);
        DraftButton(card,"Save settings",SaveReleasePreferences,true);
    }
    void SaveReleasePreferences()
    {
        if(state.CloseRequested||!localDraftStorageReady)return;
        if(draftEditorOpen){preferenceError!.Text="Save or cancel the open message before changing settings.";return;}
        try
        {
            var next=new ReleasePreferences(new(ParseNumber(defaultWarning!),ParseNumber(defaultGrace!)),
                warningEmail!.Text?.Trim()??"",timeZone!.Text?.Trim()??"",ParseNumber(reviewDays!));
            next.Validate();
            void SaveNext(){
                try{
                    var records=LocalDraftStore.SavePreferences(this,next);
                    RenderDraftList(records);WorkspaceChanged();preferenceError!.Text="";
                    Toast.MakeText(this,"Settings saved",ToastLength.Short)!.Show();
                }catch{preferenceError!.Text="Settings could not be saved. Existing data has not been deliberately reset.";}
            }
            if(next.Schedule!=releasePreferences.Schedule||next.WarningEmail!=releasePreferences.WarningEmail||next.TimeZoneId!=releasePreferences.TimeZoneId)
                Confirm("Save release settings?","Messages affected by your changes will need to be reviewed again. No delivery will be activated.",SaveNext);
            else SaveNext();
        }
        catch(ArgumentException e){preferenceError!.Text=e.Message;}
    }
    void UpdateReleaseSummary(IReadOnlyList<LocalDraft> records)
    {
        if(scheduleSummary is null)return;
        int ready=records.Count(d=>d.Reviewed);
        int due=records.Count(d=>ReleasePreparation.ReviewDue(d,releasePreferences,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
        scheduleSummary.Text=ScheduleText(releasePreferences.Schedule)+"\n"+ready+" reviewed message(s) · delivery off"+
            (due>0?"\n"+due+" message(s) to review":"");
    }
    void PickWarningContact()
    {
        if(warningContactPending||pickerPending||draftEditorOpen||state.CloseRequested)return;
        warningContactPending=true;
        try{
            using var intent=new Intent(Intent.ActionPick);intent.SetType("vnd.android.cursor.dir/email_v2");
            StartActivityForResult(intent,WarningContactRequest);
        }catch{warningContactPending=false;preferenceError!.Text="Contact selection is unavailable. Enter the email address instead.";}
    }
    void HandleWarningContact(Result resultCode,Intent? data)
    {
        if(!warningContactPending)return;warningContactPending=false;
        if(state.CloseRequested||draftEditorOpen||resultCode!=Result.Ok||data?.Data is not { } uri||uri.Scheme!="content")return;
        try{warningEmail!.Text=ReadContact(uri).Email;preferenceError!.Text="";}
        catch{preferenceError!.Text="The selected email could not be read. Enter it manually.";}
    }
    DraftRecipient ReadContact(global::Android.Net.Uri uri)
    {
        using var cursor=ContentResolver!.Query(uri,new[]{"display_name","data1"},null,null,null);
        if(cursor is null||!cursor.MoveToFirst())throw new InvalidOperationException();
        int nameIndex=cursor.GetColumnIndex("display_name"),emailIndex=cursor.GetColumnIndex("data1");
        if(emailIndex<0)throw new InvalidOperationException();
        return DraftRules.Normalize("Contact","",[new(nameIndex<0?"":cursor.GetString(nameIndex)??"",cursor.GetString(emailIndex)??"")]).Recipients.Single();
    }
    void PickContact(LinearLayout row)
    {
        if(pickerPending||warningContactPending||!draftEditorOpen||state.CloseRequested)return;
        pickerPending=true;pickerGeneration=editorGeneration;contactTarget=row;
        try{
            using var intent=new Intent(Intent.ActionPick);intent.SetType("vnd.android.cursor.dir/email_v2");
            StartActivityForResult(intent,ContactRequest);
        }catch{pickerPending=false;contactTarget=null;draftError.Text="Contact selection is unavailable. Enter the email address instead.";}
    }
    void PickAttachment()
    {
        if(pickerPending||warningContactPending||!draftEditorOpen||state.CloseRequested||editingAttachments.Count>=DraftRules.MaxAttachments)return;
        pickerPending=true;pickerGeneration=editorGeneration;
        try{
            using var intent=new Intent(Intent.ActionOpenDocument);intent.SetType("*/*");intent.AddCategory(Intent.CategoryOpenable);
            intent.AddFlags(ActivityFlags.GrantReadUriPermission);
            StartActivityForResult(intent,AttachmentRequest);
        }catch{pickerPending=false;draftError.Text="File selection is unavailable on this phone.";}
    }
    void RenderAttachments()
    {
        attachmentList.RemoveAllViews();
        foreach(var file in editingAttachments.ToArray()){
            Label(attachmentList,file.Name+" · "+Math.Max(1,(file.Bytes.Length+1023)/1024)+" KiB",13);
            DraftButton(attachmentList,"Remove file",()=>{editingAttachments.Remove(file);RenderAttachments();});
        }
        chooseAttachment.Enabled=editingAttachments.Count<DraftRules.MaxAttachments&&!pickerPending;
    }
    bool OwnsPicker(int generation)=>draftEditorOpen&&editorGeneration==generation&&!state.CloseRequested;
    async void HandleEditorResult(int requestCode,Result resultCode,Intent? data)
    {
        if(!pickerPending)return;
        int generation=pickerGeneration;
        var row=contactTarget;contactTarget=null;
        try{
            if(!OwnsPicker(generation)||resultCode!=Result.Ok||data?.Data is not { } uri||uri.Scheme!="content")return;
            if(requestCode==ContactRequest){
                var target=recipientInputs.FirstOrDefault(r=>ReferenceEquals(r.Row,row));
                if(target.Row is null)return;
                var selected=ReadContact(uri);
                target.Name.Text=selected.Name;target.Email.Text=selected.Email;draftError.Text="";
            }else{
                var file=await System.Threading.Tasks.Task.Run(()=>ReadSelectedFile(uri));
                if(!OwnsPicker(generation))return;
                if(editingAttachments.Count>=DraftRules.MaxAttachments)throw new ArgumentException("This message has four files already.");
                var otherBytes=LocalDraftStore.Read(this).Where(d=>d.Id!=(editingDraft?.Id??Guid.Empty))
                    .Sum(d=>d.Content.Attachments?.Sum(f=>(long)f.Bytes.Length)??0);
                if(otherBytes+editingAttachments.Sum(f=>(long)f.Bytes.Length)+file.Bytes.Length>DraftRules.MaxTotalAttachmentBytes)
                    throw new ArgumentException("The total attachment allowance across your saved messages is 10 MiB.");
                editingAttachments.Add(file);draftError.Text="";
            }
        }catch(ArgumentException e){if(OwnsPicker(generation))draftError.Text=e.Message;}
        catch{if(OwnsPicker(generation))draftError.Text=requestCode==ContactRequest?"The selected email could not be read. Enter it manually.":"The selected file could not be copied. Choose an accessible test file.";}
        finally{if(editorGeneration==generation){pickerPending=false;if(OwnsPicker(generation))RenderAttachments();}}
    }
    DraftAttachment ReadSelectedFile(global::Android.Net.Uri uri)
    {
        string name="Attachment";
        using(var cursor=ContentResolver!.Query(uri,new[]{"_display_name"},null,null,null)){
            if(cursor is not null&&cursor.MoveToFirst()){
                int index=cursor.GetColumnIndex("_display_name");if(index>=0)name=cursor.GetString(index)??name;
            }
        }
        name=new string(name.Where(c=>!char.IsControl(c)&&c!='/'&&c!='\\').Take(200).ToArray()).Trim();
        if(name.Length==0)name="Attachment";
        using var input=ContentResolver!.OpenInputStream(uri)??throw new InvalidOperationException();
        using var output=new MemoryStream();
        var buffer=new byte[8192];
        int count;
        while((count=input.Read(buffer,0,buffer.Length))>0){
            if(output.Length+count>DraftRules.MaxAttachmentBytes)throw new ArgumentException("Choose a file no larger than 10 MiB in this preview.");
            output.Write(buffer,0,count);
        }
        if(output.Length==0)throw new ArgumentException("Choose a file that is not empty.");
        return new(Guid.NewGuid(),name,output.ToArray());
    }
}

