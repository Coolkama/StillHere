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
    EditText draftSubject=null!,draftBody=null!;
    LinearLayout recipientContainer=null!;
    Button addRecipientButton=null!;
    readonly List<(LinearLayout Row,EditText Name,EditText Email)> recipientInputs=[];
    bool draftEditorOpen,localDraftStorageReady;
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
        draftEditorOpen=false;editingDraft=null;recipientInputs.Clear();
        draftEditor.RemoveAllViews();draftEditor.Visibility=ViewStates.Gone;
        draftList.RemoveAllViews();draftList.Visibility=ViewStates.Visible;
        Heading(draftList,"Your workspace","Messages","Write to an individual or a group, and choose what to share.");
        try
        {
            var records=supplied??LocalDraftStore.Read(this);
            localDraftStorageReady=true;localDraftCount=records.Count;
            UpdateHomeDrafts(records);
            var create=DraftButton(draftList,"＋  New message",()=>OpenDraft(null),true);
            create.Enabled=records.Count<DraftRules.MaxDrafts;
            if(!create.Enabled)MutedLabel(draftList,"The preview limit of 20 drafts has been reached.",12);
            var filter=Badge("All drafts  ·  "+records.Count,Mint,Ink);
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
            var note=Label(notice,"Drafts are encrypted on this phone. Nothing is uploaded or sent. Removing the app may lose these drafts.",12);note.SetTextColor(Amber);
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
        row.AddView(Badge("Draft",Sage,Muted));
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
            var saved=MutedLabel(card,"Saved "+ActivityEngine.Time(record.UpdatedAt),12);saved.SetPadding(0,Dp(8),0,Dp(7));
            DraftButton(card,"Edit draft",()=>OpenDraft(record));
        }
    }

    EditText DraftField(LinearLayout parent,string label,string value,bool multiline=false,bool email=false)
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
        parent.AddView(field,p);
        return field;
    }

    void OpenDraft(LocalDraft? existing)
    {
        if(!localDraftStorageReady)return;
        editingDraft=existing;draftEditorOpen=true;recipientInputs.Clear();
        draftEditor.RemoveAllViews();draftList.Visibility=ViewStates.Gone;draftEditor.Visibility=ViewStates.Visible;
        Heading(draftEditor,"Your messages",existing is null?"New message":"Edit message","Your draft stays on this phone.");
        var form=Card(draftEditor);
        var notice=Label(form,"Fictional test details only · delivery disabled",12,true);notice.SetTextColor(Amber);
        draftSubject=DraftField(form,"Subject",existing?.Content.Subject??"");
        Label(form,"Recipients",18,true);
        recipientContainer=Page(form);
        groupNotice=Label(form,"",14);
        addRecipientButton=DraftButton(form,"Add another recipient",()=>AddRecipientRow("",""));
        foreach(var recipient in existing?.Content.Recipients??[])
            AddRecipientRow(recipient.Name,recipient.Email);
        if(recipientInputs.Count==0)AddRecipientRow("","");
        UpdateRecipientControls();
        draftBody=DraftField(form,"Message",existing?.Content.Body??"",true);
        draftError=Label(form,"",14,true);draftError.SetTextColor(Color.ParseColor("#8A442D"));
        DraftButton(form,"Save draft",SaveEditedDraft,true);
        DraftButton(form,"Cancel",()=>Confirm("Discard unsaved edits?","Only changes saved to the local draft will be retained.",()=>{RenderDraftList();contentScroll.ScrollTo(0,0);}));
        if(existing is not null)
            DraftButton(form,"Delete draft",()=>Confirm("Delete this draft?","The saved local draft will be removed from the active list. No Google files or messages will be changed.",()=>DeleteDraft(existing)));
        contentScroll.ScrollTo(0,0);
    }

    void AddRecipientRow(string name,string email)
    {
        if(recipientInputs.Count>=DraftRules.MaxRecipients)return;
        var row=Page(recipientContainer);
        var n=DraftField(row,"Name (optional)",name);
        var e=DraftField(row,"Email address",email,email:true);
        recipientInputs.Add((row,n,e));
        DraftButton(row,"Remove recipient",()=>{
            recipientInputs.RemoveAll(x=>ReferenceEquals(x.Row,row));
            recipientContainer.RemoveView(row);UpdateRecipientControls();
        });
        UpdateRecipientControls();
    }

    void UpdateRecipientControls()
    {
        addRecipientButton.Enabled=recipientInputs.Count<DraftRules.MaxRecipients;
        addRecipientButton.Text=recipientInputs.Count==0?"Add recipient":"Add another recipient";
        groupNotice.Text=recipientInputs.Count>1?"A shared group would use visible To addresses. Everyone in the group could see the other recipients.":"An individual draft is for one recipient. You can also save an unfinished draft without a recipient.";
    }
    void SaveEditedDraft()
    {
        if(!draftEditorOpen||!localDraftStorageReady)return;
        try
        {
            var values=recipientInputs.Select(x=>new DraftRecipient(x.Name.Text??"",x.Email.Text??""));
            var content=DraftRules.Normalize(draftSubject.Text??"",draftBody.Text??"",values);
            var records=LocalDraftStore.Save(this,editingDraft?.Id??Guid.Empty,editingDraft?.Revision??0,content);
            RenderDraftList(records);contentScroll.ScrollTo(0,0);
            Toast.MakeText(this,"Draft saved on this phone",ToastLength.Short)!.Show();
        }
        catch(ArgumentException e){draftError.Text=e.Message;}
        catch(InvalidOperationException e){draftError.Text=e.Message;}
        catch{draftError.Text="The draft could not be saved. Keep this installation; no draft has been deliberately reset.";}
    }
    void DeleteDraft(LocalDraft record)
    {
        try
        {
            var records=LocalDraftStore.Delete(this,record.Id,record.Revision);
            RenderDraftList(records);contentScroll.ScrollTo(0,0);
            Toast.MakeText(this,"Draft removed",ToastLength.Short)!.Show();
        }
        catch{draftError.Text="The draft could not be removed. Reopen it before retrying.";}
    }
}
