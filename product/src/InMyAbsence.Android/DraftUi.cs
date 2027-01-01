using Android.Graphics;
using Android.Text;
using Android.Views;
using Android.Widget;
using InMyAbsence.Core;

namespace InMyAbsence.AndroidApp;

public sealed partial class MainActivity
{
    LinearLayout draftList=null!,draftEditor=null!,homeDraftList=null!,draftResults=null!;
    TextView homeDraftSummary=null!,homeRecipientSummary=null!,draftError=null!,groupNotice=null!;
    CheckBox? groupConsent;
    EditText draftSubject=null!,draftBody=null!;
    LinearLayout recipientContainer=null!;
    Button addRecipientButton=null!;
    readonly List<(LinearLayout Row,EditText Name,EditText Email)> recipientInputs=[];
    bool draftEditorOpen,localDraftStorageReady;
    ReleasePreferences releasePreferences=ReleasePreferences.Default;
    readonly List<DraftAttachment> editingAttachments=[];
    LinearLayout attachmentList=null!,customScheduleFields=null!;
    CheckBox customSchedule=null!;
    EditText messageWarning=null!,messageGrace=null!;
    Button chooseAttachment=null!;
    int editorGeneration;
    bool pickerPending;
    int localDraftCount;
    LocalDraft? editingDraft;

    void BuildDraftWorkspace()
    {
        draftList=Page(messagesPage);
        draftEditor=Page(messagesPage);
        draftEditor.Visibility=ViewStates.Gone;
        RenderDraftList();
    }

    Button DraftButton(LinearLayout parent,string title,Action action,bool primary=false)
    {
        var button=new Button(this){Text=title,TextSize=14};
        button.SetAllCaps(false);Flat(button);button.SetTextColor(primary?Color.White:Ink);
        button.Background=Rounded(primary?Green:Sage,primary?Green:Line,10);
        button.SetMinHeight(Dp(46));button.SetPadding(Dp(10),Dp(8),Dp(10),Dp(8));
        var p=new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent);p.BottomMargin=Dp(8);
        parent.AddView(button,p);button.Click+=(_,_)=>action();
        return button;
    }

    void RenderDraftList(IReadOnlyList<LocalDraft>? supplied=null)
    {
        draftEditorOpen=false;editingDraft=null;groupConsent=null;recipientInputs.Clear();editingAttachments.Clear();editorGeneration++;pickerPending=false;
        draftEditor.RemoveAllViews();draftEditor.Visibility=ViewStates.Gone;
        draftList.RemoveAllViews();draftList.Visibility=ViewStates.Visible;
        Heading(draftList,"","Messages","Write to an individual or a group, and choose what to share.");
        try
        {
            var records=supplied??LocalDraftStore.Read(this);
            releasePreferences=LocalDraftStore.Preferences(this);
            localDraftStorageReady=true;localDraftCount=records.Count;
            UpdateHomeDrafts(records);
            UpdateReleaseSummary(records);
            var create=DraftButton(draftList,"＋  New message",()=>OpenDraft(null),true);
            create.Enabled=records.Count<DraftRules.MaxDrafts;
            if(!create.Enabled)MutedLabel(draftList,"The preview limit of 20 drafts has been reached.",12);
            var filter=Badge("All messages  ·  "+records.Count+"  ·  "+records.Count(x=>x.Reviewed)+" reviewed",Mint,Ink);
            var filterWidth=new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent,ViewGroup.LayoutParams.WrapContent);filterWidth.BottomMargin=Dp(6);
            draftList.AddView(filter,filterWidth);
            var search=new EditText(this){Hint="Search messages",TextSize=14};
            search.SetSingleLine(true);search.SetTextColor(Ink);search.SetHintTextColor(Muted);
            search.SetPadding(Dp(12),Dp(10),Dp(12),Dp(10));search.SetMinHeight(Dp(46));search.Background=Rounded(Color.White,Line,10);
            draftList.AddView(search,new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent));
            draftResults=Page(draftList);
            RenderDraftResults(records,"");
            search.TextChanged+=(_,_)=>RenderDraftResults(records,search.Text??"");
            var notice=Card(draftList);notice.Background=Rounded(Warm,Warm,12);
            var noticeLabel=Label(notice,"Fictional test details only",13,true);noticeLabel.SetTextColor(Amber);
            var note=Label(notice,"Messages and selected files are encrypted on this phone. If message storage is connected, saved changes synchronise to your Google account. Nothing is delivered. Keep this installation.",12);note.SetTextColor(Amber);
        }
        catch
        {
            localDraftStorageReady=false;localDraftCount=0;
            homeDraftSummary.Text=homeRecipientSummary.Text="—";
            homeDraftList.RemoveAllViews();MutedLabel(homeDraftList,"Local draft storage needs attention.");
            var error=Card(draftList);Label(error,"The saved drafts could not be read. No data has been reset or replaced. Keep this installation and report the problem.",14,true);
        }
    }
    string DraftTitle(LocalDraft record)=>string.IsNullOrWhiteSpace(record.Content.Subject)?"Untitled draft":record.Content.Subject;
    string DraftRecipients(LocalDraft record)
    {
        int n=record.Content.Recipients.Count;
        return n==0?"No recipients":n==1?"Individual · 1 recipient":"Group · "+n+" recipients";
    }
    void UpdateHomeDrafts(IReadOnlyList<LocalDraft> records)
    {
        homeDraftSummary.Text=records.Count.ToString();
        homeRecipientSummary.Text=records.SelectMany(x=>x.Content.Recipients).Select(x=>x.Email).Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString();
        homeDraftList.RemoveAllViews();
        if(records.Count==0)MutedLabel(homeDraftList,"No saved drafts yet.");
        foreach(var record in records.OrderByDescending(x=>x.UpdatedAt).Take(3))
        {
            MessageIdentity(homeDraftList,record);
            var line=new View(this);line.SetBackgroundColor(Line);
            var p=new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,Dp(1));p.TopMargin=Dp(4);p.BottomMargin=Dp(8);homeDraftList.AddView(line,p);
        }
    }
    void MessageIdentity(LinearLayout parent,LocalDraft record)
    {
        var row=new LinearLayout(this){Orientation=Orientation.Horizontal};row.SetGravity(GravityFlags.CenterVertical);
        var avatar=new ImageView(this);avatar.SetImageResource(Resources!.GetIdentifier(record.Content.Recipients.Count>1?"ima_stat_people":"ima_nav_mail","drawable",PackageName));
        avatar.SetPadding(Dp(9),Dp(9),Dp(9),Dp(9));avatar.Background=Rounded(Mint,Mint,12);
        row.AddView(avatar,new LinearLayout.LayoutParams(Dp(42),Dp(42)));
        var summary=new LinearLayout(this){Orientation=Orientation.Vertical};summary.SetPadding(Dp(10),0,Dp(8),0);
        var title=Label(summary,DraftTitle(record),16,true);title.SetMaxLines(2);title.SetPadding(0,0,0,Dp(2));
        var who=MutedLabel(summary,DraftRecipients(record),12);who.SetPadding(0,0,0,0);
        row.AddView(summary,new LinearLayout.LayoutParams(0,ViewGroup.LayoutParams.WrapContent,1f));
        row.AddView(Badge(record.Reviewed?"Reviewed":"Draft",record.Reviewed?Mint:Sage,record.Reviewed?Ink:Muted));
        parent.AddView(row);
    }
    void RenderDraftResults(IReadOnlyList<LocalDraft> records,string query)
    {
        draftResults.RemoveAllViews();
        var filtered=records.Where(x=>string.IsNullOrWhiteSpace(query)||
            DraftTitle(x).Contains(query,StringComparison.OrdinalIgnoreCase)||
            x.Content.Recipients.Any(y=>y.Name.Contains(query,StringComparison.OrdinalIgnoreCase)||y.Email.Contains(query,StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(x=>x.UpdatedAt).ToList();
        if(filtered.Count==0){var empty=Card(draftResults);MutedLabel(empty,records.Count==0?"No saved drafts yet.":"No matching drafts.");}
        foreach(var record in filtered)
        {
            var card=Card(draftResults);
            MessageIdentity(card,record);
            var body=record.Content.Body;
            if(!string.IsNullOrWhiteSpace(body)){
                var excerpt=MutedLabel(card,body.Length>180?body[..180]+"…":body,13);excerpt.SetMaxLines(3);excerpt.SetPadding(0,Dp(10),0,Dp(6));
            }
            var schedule=ReleasePreparation.ScheduleFor(record.Content,releasePreferences);
            MutedLabel(card,ScheduleText(schedule)+(record.Content.CustomSchedule is null?" · Default":" · Custom"),12);
            if(record.Content.Attachments?.Count>0)MutedLabel(card,record.Content.Attachments.Count+" attachment(s)",12);
            if(ReleasePreparation.ReviewDue(record,releasePreferences,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()))
                Label(card,"Time to review this message",12,true).SetTextColor(Amber);
            var saved=MutedLabel(card,(record.Reviewed?"Reviewed "+ActivityEngine.Time(ReleasePreparation.ReviewDate(record)):"Saved "+ActivityEngine.Time(record.UpdatedAt)),12);saved.SetPadding(0,Dp(8),0,Dp(7));
            DraftButton(card,"View or edit",()=>OpenDraft(record));
            DraftButton(card,record.Reviewed?"Confirm still up to date":"Confirm message",()=>ConfirmSavedDraft(record));
        }
    }

    EditText DraftField(LinearLayout parent,string label,string value,bool multiline=false,bool email=false,Action? chooseContact=null)
    {
        var title=Label(parent,label,13,true);title.SetPadding(0,Dp(5),0,Dp(4));
        var field=new EditText(this){Text=value,TextSize=15,Hint=label};
        field.SetSingleLine(!multiline);
        field.InputType=email?InputTypes.ClassText|InputTypes.TextVariationEmailAddress:
            multiline?InputTypes.ClassText|InputTypes.TextFlagMultiLine|InputTypes.TextFlagCapSentences:InputTypes.ClassText|InputTypes.TextFlagCapSentences;
        field.SetTextColor(Ink);field.SetHintTextColor(Muted);
        field.SetPadding(Dp(13),Dp(10),Dp(13),Dp(10));
        field.SetMinHeight(Dp(48));
        if(multiline){field.SetMinLines(5);field.Gravity=GravityFlags.Top|GravityFlags.Start;}
        field.Background=Rounded(Color.White,Line,9);
        var p=new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent);p.BottomMargin=Dp(10);
        if(email&&chooseContact is not null){
            var addressRow=new LinearLayout(this){Orientation=Orientation.Horizontal};addressRow.SetGravity(GravityFlags.CenterVertical);
            addressRow.AddView(field,new LinearLayout.LayoutParams(0,ViewGroup.LayoutParams.WrapContent,1f));
            var contact=new ImageButton(this){ContentDescription="Choose email address from contacts"};
            contact.SetImageResource(Resources!.GetIdentifier("ima_contact","drawable",PackageName));
            contact.SetPadding(Dp(12),Dp(12),Dp(12),Dp(12));contact.Background=Rounded(Sage,Line,9);
            var cp=new LinearLayout.LayoutParams(Dp(48),Dp(48));cp.LeftMargin=Dp(6);
            addressRow.AddView(contact,cp);contact.Click+=(_,_)=>chooseContact();
            parent.AddView(addressRow,p);
        }else parent.AddView(field,p);
        return field;
    }

    void OpenDraft(LocalDraft? existing)
    {
        if(!localDraftStorageReady)return;
        editingDraft=existing;draftEditorOpen=true;groupConsent=null;recipientInputs.Clear();editingAttachments.Clear();editorGeneration++;pickerPending=false;
        editingAttachments.AddRange(existing?.Content.Attachments??[]);
        draftEditor.RemoveAllViews();draftList.Visibility=ViewStates.Gone;draftEditor.Visibility=ViewStates.Visible;
        Heading(draftEditor,"Your messages",existing is null?"New message":"Edit message","Saved messages synchronise privately to your Google account.");
        var form=Card(draftEditor);
        var notice=Label(form,"Fictional test details only · delivery disabled",12,true);notice.SetTextColor(Amber);
        Label(form,"To",18,true);
        recipientContainer=Page(form);
        groupNotice=Label(form,"",14);
        groupConsent=new CheckBox(this){Text="I understand that everyone in this group will see the other email addresses."};
        groupConsent.SetTextColor(Ink);form.AddView(groupConsent);
        addRecipientButton=DraftButton(form,"Add another recipient",()=>AddRecipientRow("",""));
        foreach(var recipient in existing?.Content.Recipients??[])
            AddRecipientRow(recipient.Name,recipient.Email);
        if(recipientInputs.Count==0)AddRecipientRow("","");
        UpdateRecipientControls();
        groupConsent.Checked=existing is not null&&existing.Content.Recipients.Count>1&&DraftRules.GroupAcknowledged(existing);
        draftSubject=DraftField(form,"Subject",existing?.Content.Subject??"");
        draftBody=DraftField(form,"Message",existing is null?"":MessageFormatting.PlainText(existing.Content),true);
        draftBody.SetMinLines(8);
        Label(form,"Attachments",18,true);
        attachmentList=Page(form);
        chooseAttachment=DraftButton(form,"Choose a file",PickAttachment);
        MutedLabel(form,"Test files only · up to 4 files per message, 10 MiB per file and across all saved messages.",12);
        RenderAttachments();
        Label(form,"Release schedule",18,true);
        MutedLabel(form,"Your default: "+ScheduleText(releasePreferences.Schedule),13);
        customSchedule=new CheckBox(this){Text="Choose a different schedule for this message",Checked=existing?.Content.CustomSchedule is not null};
        customSchedule.SetTextColor(Ink);form.AddView(customSchedule);
        customScheduleFields=Page(form);
        var schedule=existing?.Content.CustomSchedule??releasePreferences.Schedule;
        messageWarning=NumberField(customScheduleFields,"Warning after (days)",schedule.WarningDays);
        messageGrace=NumberField(customScheduleFields,"Grace period (days)",schedule.GraceDays);
        customScheduleFields.Visibility=customSchedule.Checked?ViewStates.Visible:ViewStates.Gone;
        customSchedule.CheckedChange+=(_,_)=>customScheduleFields.Visibility=customSchedule.Checked?ViewStates.Visible:ViewStates.Gone;
        draftError=Label(form,"",14,true);draftError.SetTextColor(Color.ParseColor("#8A442D"));
        DraftButton(form,"Save as draft",()=>SaveEditedDraft(false),true);
        DraftButton(form,"Save and confirm",()=>SaveEditedDraft(true));
        DraftButton(form,"Cancel",()=>Confirm("Discard unsaved edits?","Only changes saved to the local draft will be retained.",()=>{RenderDraftList();contentScroll.ScrollTo(0,0);}));
        if(existing is not null)
            DraftButton(form,"Delete draft",()=>Confirm("Delete this draft?","The saved local draft will be removed from the active list. If message storage is connected, the encrypted Google copy will be updated. No emails will be sent.",()=>DeleteDraft(existing)));
        contentScroll.ScrollTo(0,0);
    }

    void AddRecipientRow(string name,string email)
    {
        if(recipientInputs.Count>=DraftRules.MaxRecipients)return;
        var row=Page(recipientContainer);
        var n=DraftField(row,"Name (optional)",name);
        var e=DraftField(row,"Email address",email,email:true,chooseContact:()=>PickContact(row));
        recipientInputs.Add((row,n,e));
        if(groupConsent is not null)groupConsent.Checked=false;
        n.TextChanged+=(_,_)=>{if(groupConsent is not null)groupConsent.Checked=false;};
        e.TextChanged+=(_,_)=>{if(groupConsent is not null)groupConsent.Checked=false;};
        DraftButton(row,"Remove recipient",()=>{
            recipientInputs.RemoveAll(x=>ReferenceEquals(x.Row,row));
            recipientContainer.RemoveView(row);if(groupConsent is not null)groupConsent.Checked=false;UpdateRecipientControls();
        });
        UpdateRecipientControls();
    }

    void UpdateRecipientControls()
    {
        addRecipientButton.Enabled=recipientInputs.Count<DraftRules.MaxRecipients;
        addRecipientButton.Text=recipientInputs.Count==0?"Add recipient":"Add another recipient";
        groupNotice.Text=recipientInputs.Count>1?"A shared message uses visible To addresses.":"";
        groupNotice.Visibility=recipientInputs.Count>1?ViewStates.Visible:ViewStates.Gone;
        if(groupConsent is not null)groupConsent.Visibility=recipientInputs.Count>1?ViewStates.Visible:ViewStates.Gone;
    }
    DraftContent EditorContent()
    {
        var values=recipientInputs.Select(x=>new DraftRecipient(x.Name.Text??"",x.Email.Text??""));
        ReleaseSchedule? schedule=customSchedule.Checked?new ReleaseSchedule(ParseNumber(messageWarning),ParseNumber(messageGrace)):null;
        return DraftRules.Normalize(draftSubject.Text??"",draftBody.Text??"",values,schedule,editingAttachments);
    }
    void SaveEditedDraft(bool review)
    {
        if(!draftEditorOpen||!localDraftStorageReady||pickerPending||state.CloseRequested)return;
        try
        {
            var content=EditorContent();
            bool group=groupConsent?.Checked==true;
            if(state.PublicRevision<5&&(
               content.Attachments?.Any(f=>f.Bytes.Length>512*1024)==true||
               LocalDraftStore.Read(this).Where(d=>d.Id!=(editingDraft?.Id??Guid.Empty)).Sum(d=>d.Content.Attachments?.Sum(f=>(long)f.Bytes.Length)??0)+
               (content.Attachments?.Sum(f=>(long)f.Bytes.Length)??0)>2*1024*1024))
                throw new ArgumentException("Wait for your account update before saving larger files.");
            if(!review){PersistEditedDraft(content,false,null,group);return;}
            var prefs=LocalDraftStore.Preferences(this);
            ReleasePreparation.ValidateReady(content,prefs);
            if(content.Recipients.Count>1&&!group)throw new ArgumentException("Confirm shared recipient address visibility above first.");
            var generation=editorGeneration;
            Confirm("Confirm your message","Are you happy for this message to be sent when your release conditions are met? Nothing will be sent now.",()=>{
                if(generation==editorGeneration&&draftEditorOpen&&!state.CloseRequested)
                    PersistEditedDraft(content,true,prefs,group);
            });
        }
        catch(ArgumentException e){draftError.Text=e.Message;}
        catch(InvalidOperationException e){draftError.Text=e.Message;}
        catch{draftError.Text="The draft could not be saved. Keep this installation; no draft has been deliberately reset.";}
    }
    void PersistEditedDraft(DraftContent content,bool reviewed,ReleasePreferences? prefs,bool group)
    {
        try
        {
            var records=LocalDraftStore.Save(this,editingDraft?.Id??Guid.Empty,editingDraft?.Revision??0,content,reviewed,prefs,group);
            RenderDraftList(records);WorkspaceChanged();contentScroll.ScrollTo(0,0);
            Toast.MakeText(this,reviewed?"Message reviewed · delivery off":"Draft saved on this phone",ToastLength.Short)!.Show();
        }
        catch(ArgumentException e){draftError.Text=e.Message;}
        catch(InvalidOperationException e){draftError.Text=e.Message;}
        catch{draftError.Text="The message could not be saved. Your existing data has not been deliberately reset.";}
    }
    void ConfirmSavedDraft(LocalDraft record)
    {
        if(busy||state.CloseRequested||draftEditorOpen||pickerPending)return;
        try{
            var prefs=LocalDraftStore.Preferences(this);
            ReleasePreparation.ValidateReady(record.Content,prefs);
            if(!DraftRules.GroupAcknowledged(record)){
                Toast.MakeText(this,"Open the message and confirm the shared recipient addresses first.",ToastLength.Long)!.Show();return;
            }
            Confirm("Confirm your message","Are you still happy for this message to be sent when your release conditions are met? Nothing will be sent now.",()=>{
                if(state.CloseRequested||draftEditorOpen)return;
                try{
                    var records=LocalDraftStore.ConfirmReview(this,record.Id,record.Revision,prefs);
                    RenderDraftList(records);WorkspaceChanged();
                    Toast.MakeText(this,"Message confirmed",ToastLength.Short)!.Show();
                }catch(Exception){Toast.MakeText(this,"The message or settings have changed. Please check them and try again.",ToastLength.Long)!.Show();}
            });
        }catch(ArgumentException e){Toast.MakeText(this,e.Message,ToastLength.Long)!.Show();}
        catch{Toast.MakeText(this,"The saved message could not be checked.",ToastLength.Long)!.Show();}
    }
    void DeleteDraft(LocalDraft record)
    {
        try
        {
            var records=LocalDraftStore.Delete(this,record.Id,record.Revision);
            RenderDraftList(records);WorkspaceChanged();contentScroll.ScrollTo(0,0);
            Toast.MakeText(this,"Draft removed",ToastLength.Short)!.Show();
        }
        catch{draftError.Text="The draft could not be removed. Reopen it before retrying.";}
    }
}


