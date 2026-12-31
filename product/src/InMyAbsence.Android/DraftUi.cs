using Android.Graphics;
using Android.Text;
using Android.Views;
using Android.Widget;
using InMyAbsence.Core;

namespace InMyAbsence.AndroidApp;

public sealed partial class MainActivity
{
    LinearLayout draftList=null!,draftEditor=null!;
    TextView homeDraftSummary=null!,draftError=null!,groupNotice=null!;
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
        var button=new Button(this){Text=title,TextSize=15};
        button.SetAllCaps(false);button.SetTextColor(primary?Color.White:Ink);
        button.Background=Rounded(primary?Green:Sage,primary?Green:Color.ParseColor("#D4E0D7"),11);
        button.SetMinHeight(Dp(48));button.SetPadding(Dp(10),Dp(8),Dp(10),Dp(8));
        var p=new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent);p.BottomMargin=Dp(8);
        parent.AddView(button,p);button.Click+=(_,_)=>action();
        return button;
    }

    void RenderDraftList(IReadOnlyList<LocalDraft>? supplied=null)
    {
        draftEditorOpen=false;editingDraft=null;recipientInputs.Clear();
        draftEditor.RemoveAllViews();draftEditor.Visibility=ViewStates.Gone;
        draftList.RemoveAllViews();draftList.Visibility=ViewStates.Visible;
        var heading=Card(draftList);
        Label(heading,"Your messages",25,true);
        Label(heading,"Use fictional test details. Drafts are encrypted on this phone only; nothing is uploaded or sent. Removing the app may lose these drafts.",14);
        try
        {
            var records=supplied??LocalDraftStore.Read(this);
            localDraftStorageReady=true;localDraftCount=records.Count;
            homeDraftSummary.Text=records.Count==0?"No saved drafts.":records.Count==1?"1 local draft.":records.Count+" local drafts.";
            if(records.Count==0)Label(heading,"No saved drafts yet.",15);
            var create=DraftButton(heading,"New draft",()=>OpenDraft(null),true);
            create.Enabled=records.Count<DraftRules.MaxDrafts;
            if(!create.Enabled)Label(heading,"The preview limit of 20 drafts has been reached.",14);
            foreach(var record in records.OrderByDescending(x=>x.UpdatedAt))
            {
                var card=Card(draftList);
                Label(card,string.IsNullOrWhiteSpace(record.Content.Subject)?"Untitled draft":record.Content.Subject,20,true);
                var count=record.Content.Recipients.Count;
                Label(card,count==0?"Draft · no recipients":count==1?"Individual draft · 1 recipient":"Group draft · "+count+" recipients",15);
                Label(card,"Saved "+ActivityEngine.Time(record.UpdatedAt),13);
                DraftButton(card,"Edit draft",()=>OpenDraft(record));
            }
        }
        catch
        {
            localDraftStorageReady=false;localDraftCount=0;
            homeDraftSummary.Text="Local draft storage needs attention.";
            Label(heading,"The saved drafts could not be read. No data has been reset or replaced. Keep this installation and report the problem.",15,true);
        }
    }

    EditText DraftField(LinearLayout parent,string label,string value,bool multiline=false,bool email=false)
    {
        var title=Label(parent,label,15,true);title.SetPadding(0,Dp(5),0,Dp(4));
        var field=new EditText(this){Text=value,TextSize=16,Hint=label};
        field.SetSingleLine(!multiline);
        field.InputType=email?InputTypes.ClassText|InputTypes.TextVariationEmailAddress:
            multiline?InputTypes.ClassText|InputTypes.TextFlagMultiLine|InputTypes.TextFlagCapSentences:InputTypes.ClassText|InputTypes.TextFlagCapSentences;
        field.SetTextColor(Ink);field.SetHintTextColor(Color.ParseColor("#607568"));
        field.SetPadding(Dp(13),Dp(10),Dp(13),Dp(10));
        field.SetMinHeight(Dp(48));
        if(multiline){field.SetMinLines(5);field.Gravity=GravityFlags.Top|GravityFlags.Start;}
        field.Background=Rounded(Color.White,Color.ParseColor("#B9CCC0"),9);
        var p=new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent);p.BottomMargin=Dp(10);
        parent.AddView(field,p);
        return field;
    }

    void OpenDraft(LocalDraft? existing)
    {
        if(!localDraftStorageReady)return;
        editingDraft=existing;draftEditorOpen=true;recipientInputs.Clear();
        draftEditor.RemoveAllViews();draftList.Visibility=ViewStates.Gone;draftEditor.Visibility=ViewStates.Visible;
        var form=Card(draftEditor);
        Label(form,existing is null?"New draft":"Edit draft",25,true);
        Label(form,"Local draft only · fictional test details · delivery disabled",14);
        draftSubject=DraftField(form,"Subject",existing?.Content.Subject??"");
        Label(form,"Recipients",19,true);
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
