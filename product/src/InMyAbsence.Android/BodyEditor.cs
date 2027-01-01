using Android.Graphics;
using Android.Text;
using Android.Text.Style;
using Android.Views;
using Android.Widget;
using InMyAbsence.Core;

namespace InMyAbsence.AndroidApp;

public sealed partial class MainActivity
{
    void BuildBodyEditor(LinearLayout form,DraftContent? existing)
    {
        draftBody=DraftField(form,"Message",existing?.Body??"",true);
        var toolbar=new LinearLayout(this){Orientation=Orientation.Horizontal};
        toolbar.SetGravity(GravityFlags.CenterVertical);
        var toolbarLayout=new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent);toolbarLayout.BottomMargin=Dp(4);
        form.AddView(toolbar,form.ChildCount-1,toolbarLayout);
        void Tool(string title,string description,Action action)
        {
            var b=new Button(this){Text=title,TextSize=15,ContentDescription=description};
            b.SetAllCaps(false);Flat(b);b.SetTextColor(Ink);b.SetMinWidth(0);b.SetMinHeight(Dp(44));
            b.SetPadding(0,0,0,0);b.Background=Rounded(Sage,Line,7);
            var p=new LinearLayout.LayoutParams(0,Dp(44),1f);p.RightMargin=Dp(3);
            toolbar.AddView(b,p);b.Click+=(_,_)=>action();
        }
        Tool("B","Bold selected text",()=>ToggleMark("B"));
        Tool("I","Italic selected text",()=>ToggleMark("I"));
        Tool("U","Underline selected text",()=>ToggleMark("U"));
        Tool("•","Add bullet list markers",()=>InsertList(false));
        Tool("1.","Add numbered list markers",()=>InsertList(true));
        Tool("Link","Add a link to selected text",EditLink);
        Tool("Clear","Clear formatting from selected text",()=>ToggleMark("CLEAR"));
        draftBody.SetMinLines(8);
        ApplyBodyMarks(existing?.Formatting??[],0,0);
        MutedLabel(form,"Select text to format it, or type normally.",12);
    }

    List<BodyMark> ReadBodyMarks()
    {
        var result=new List<BodyMark>();
        var editable=draftBody.EditableText;
        if(editable is null)return result;
        var text=draftBody.Text??"";
        foreach(var span in editable.GetSpans(0,text.Length,Java.Lang.Class.FromType(typeof(CharacterStyle)))??[])
        {
            int a=editable.GetSpanStart(span),b=editable.GetSpanEnd(span);
            if(a<0||b<=a||b>text.Length)continue;
            if(span is StyleSpan st){
                if((st.Style&TypefaceStyle.Bold)!=0)result.Add(new("B",a,b-a));
                if((st.Style&TypefaceStyle.Italic)!=0)result.Add(new("I",a,b-a));
            }else if(span is UnderlineSpan)result.Add(new("U",a,b-a));
            else if(span is URLSpan url&&MessageFormatting.SafeLink(url.URL))result.Add(new("L",a,b-a,url.URL));
        }
        return MessageFormatting.Normalize(text,result)??[];
    }

    void ApplyBodyMarks(IEnumerable<BodyMark> marks,int a,int b)
    {
        var text=draftBody.Text??"";
        var span=new SpannableString(text);
        foreach(var m in MessageFormatting.Normalize(text,marks)??[])
        {
            Java.Lang.Object style=m.Kind switch{
                "B"=>new StyleSpan(TypefaceStyle.Bold),"I"=>new StyleSpan(TypefaceStyle.Italic),
                "U"=>new UnderlineSpan(),_=>new URLSpan(m.Url!)
            };
            span.SetSpan(style,m.Start,m.Start+m.Length,SpanTypes.ExclusiveExclusive);
        }
        draftBody.SetText(span,TextView.BufferType.Editable);
        draftBody.SetSelection(Math.Clamp(a,0,text.Length),Math.Clamp(b,0,text.Length));
    }

    (int Start,int End) BodySelection()
    {
        int a=draftBody.SelectionStart,b=draftBody.SelectionEnd;
        return (Math.Max(0,Math.Min(a,b)),Math.Max(0,Math.Max(a,b)));
    }
    void BodyHint(string message)=>Toast.MakeText(this,message,ToastLength.Short)!.Show();
    void ToggleMark(string kind,string? url=null)
    {
        if(!draftEditorOpen||state.CloseRequested)return;
        try{
            var (a,b)=BodySelection();if(a==b){BodyHint("Select the text you want to format.");return;}
            var old=ReadBodyMarks();
            bool remove=kind=="CLEAR"||kind!="L"&&old.Any(m=>m.Kind==kind&&m.Start<=a&&m.Start+m.Length>=b);
            var marks=new List<BodyMark>();
            foreach(var m in old){
                int end=m.Start+m.Length;
                if((kind!="CLEAR"&&kind!=m.Kind)||end<=a||m.Start>=b){marks.Add(m);continue;}
                if(m.Start<a)marks.Add(m with{Length=a-m.Start});
                if(end>b)marks.Add(m with{Start=b,Length=end-b});
            }
            if(!remove)marks.Add(new(kind,a,b-a,url));
            ApplyBodyMarks(marks,a,b);
        }catch(ArgumentException e){BodyHint(e.Message);}
        catch{BodyHint("The formatting could not be applied.");}
    }

    void EditLink()
    {
        var (a,b)=BodySelection();if(a==b){BodyHint("Select the text for your link.");return;}
        var field=new EditText(this){Hint="https://",InputType=InputTypes.ClassText|InputTypes.TextVariationUri};
        int generation=editorGeneration;
        new Android.App.AlertDialog.Builder(this)!.SetTitle("Add a link")!.SetView(field)!
            .SetNegativeButton("Cancel",(_,_)=>{})!.SetPositiveButton("Apply",(_,_)=>{
                if(generation!=editorGeneration||!draftEditorOpen)return;
                var url=field.Text?.Trim();
                if(!MessageFormatting.SafeLink(url)){BodyHint("Enter a valid http or https link.");return;}
                draftBody.SetSelection(a,b);ToggleMark("L",url);
            })!.Show();
    }

    void InsertList(bool numbered)
    {
        if(!draftEditorOpen||state.CloseRequested)return;
        try{
            var text=draftBody.Text??"";var (a,b)=BodySelection();
            // Insert plain bullet/number characters at each selected line start,
            // so list structure also survives plain-text mail fallback.
            int first=a==0?0:text.LastIndexOf('\n',a-1)+1;
            var positions=new List<int>{first};
            for(int k=first;k<b;k++)if(text[k]=='\n'&&k+1<b)positions.Add(k+1);
            var editable=draftBody.EditableText;if(editable is null)return;
            for(int i=positions.Count-1;i>=0;i--){
                string prefix=numbered?(i+1)+". ":"• ";
                using var chars=new Java.Lang.String(prefix);editable.Insert(positions[i],chars);
            }
            draftBody.SetSelection(Math.Min((draftBody.Text??"").Length,b+positions.Select((_,i)=>numbered?((i+1)+". ").Length:2).Sum()));
        }catch{BodyHint("The list could not be formatted.");}
    }
}
