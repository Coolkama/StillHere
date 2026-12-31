using System.Net.Mail;

namespace InMyAbsence.Core;

public sealed record DraftRecipient(string Name,string Email);
public sealed record DraftAttachment(Guid Id,string Name,byte[] Bytes);
public sealed record DraftContent(string Subject,string Body,List<DraftRecipient> Recipients,
    ReleaseSchedule? CustomSchedule=null,List<DraftAttachment>? Attachments=null);
public sealed record LocalDraft(Guid Id,int Revision,long CreatedAt,long UpdatedAt,DraftContent Content,bool Reviewed=false);

// Local preparation only. Reviewed is not activation or server release state.
public static class DraftRules
{
    public const int MaxAttachments=4,MaxAttachmentBytes=512*1024,MaxTotalAttachmentBytes=2*1024*1024;
    public const int MaxDrafts=20, MaxRecipients=12, MaxSubject=200, MaxBody=12_000, MaxName=100, MaxEmail=254;

    public static DraftContent Normalize(string subject,string body,IEnumerable<DraftRecipient> recipients,ReleaseSchedule? customSchedule=null,IEnumerable<DraftAttachment>? attachments=null)
    {
        if(subject is null||body is null||recipients is null)throw new ArgumentException("Draft fields are missing.");
        subject=subject.Trim();
        if(subject.Length>MaxSubject||subject.Contains('\r')||subject.Contains('\n'))
            throw new ArgumentException("Use a subject of up to 200 characters on one line.");
        if(body.Length>MaxBody)throw new ArgumentException("Use a message of up to 12,000 characters in this preview.");
        var list=new List<DraftRecipient>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var recipient in recipients)
        {
            if(recipient is null||recipient.Email is null||recipient.Name is null)
                throw new ArgumentException("Recipient details are missing.");
            string name=recipient.Name.Trim(),email=recipient.Email.Trim();
            if(name.Length==0&&email.Length==0)continue;
            if(name.Length>MaxName||name.Any(char.IsControl))throw new ArgumentException("Use a recipient name of up to 100 characters.");
            if(email.Length==0||email.Length>MaxEmail||email.Any(char.IsWhiteSpace)||email.Any(char.IsControl)||
                !MailAddress.TryCreate(email,out var address)||!string.Equals(address.Address,email,StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Enter a valid email address or remove the empty recipient.");
            if(!seen.Add(email))throw new ArgumentException("Each recipient must have a different email address within this message.");
            list.Add(new(name,email));
            if(list.Count>MaxRecipients)throw new ArgumentException("This preview supports up to 12 recipients per draft.");
        }
        if(subject.Length==0&&string.IsNullOrWhiteSpace(body)&&list.Count==0)
            throw new ArgumentException("Enter a subject, message or recipient before saving.");
        customSchedule?.Validate();
        var files=attachments?.ToList()??[];
        if(files.Count>MaxAttachments||files.Any(f=>f is null||f.Id==Guid.Empty||string.IsNullOrWhiteSpace(f.Name)||f.Name.Length>200||
            f.Name.Any(char.IsControl)||f.Name.Contains('/')||f.Name.Contains('\\')||f.Bytes is null||f.Bytes.Length==0||f.Bytes.Length>MaxAttachmentBytes)||
            files.Select(f=>f.Id).Distinct().Count()!=files.Count)
            throw new ArgumentException("Choose up to four files, each no larger than 512 KiB.");
        return new(subject,body,list,customSchedule,files);
    }
    public static void ValidateStore(IReadOnlyList<LocalDraft> records)
    {
        if(records is null||records.Count>MaxDrafts)throw new InvalidOperationException("Draft store needs attention.");
        var ids=new HashSet<Guid>();
        foreach(var record in records)
        {
            if(record is null||record.Id==Guid.Empty||record.Revision<1||record.CreatedAt<=0||record.UpdatedAt<=0||!ids.Add(record.Id)||record.Content is null)
                throw new InvalidOperationException("Draft store needs attention.");
            Normalize(record.Content.Subject,record.Content.Body,record.Content.Recipients,record.Content.CustomSchedule,record.Content.Attachments);
            if(record.Reviewed&&(record.Content.Recipients.Count==0||string.IsNullOrWhiteSpace(record.Content.Subject)||string.IsNullOrWhiteSpace(record.Content.Body)))
                throw new InvalidOperationException("A reviewed message is incomplete.");
        }
        if(records.Sum(r=>(long)(r.Content.Attachments?.Sum(f=>f.Bytes.Length)??0))>MaxTotalAttachmentBytes)
            throw new InvalidOperationException("The preview attachment storage limit of 2 MiB has been reached.");
    }
    public static List<LocalDraft> Save(IReadOnlyList<LocalDraft> records,Guid id,int expectedRevision,DraftContent content,long now,bool reviewed=false,ReleasePreferences? preferences=null)
    {
        ValidateStore(records);
        if(now<=0)throw new ArgumentException("Device time needs attention.");
        var normalized=Normalize(content.Subject,content.Body,content.Recipients,content.CustomSchedule,content.Attachments);
        if(reviewed)ReleasePreparation.ValidateReady(normalized,preferences??throw new ArgumentException("Review settings first."));
        var result=records.ToList();
        if(id==Guid.Empty)
        {
            if(expectedRevision!=0)throw new InvalidOperationException("Draft revision is invalid.");
            if(result.Count>=MaxDrafts)throw new InvalidOperationException("This preview supports up to 20 saved drafts.");
            result.Add(new(Guid.NewGuid(),1,now,now,normalized,reviewed));
        }
        else
        {
            int index=result.FindIndex(x=>x.Id==id);
            if(index<0||result[index].Revision!=expectedRevision||expectedRevision==int.MaxValue)
                throw new InvalidOperationException("This draft has changed. Close the editor and reopen the saved draft.");
            var old=result[index];
            result[index]=new(id,expectedRevision+1,old.CreatedAt,now,normalized,reviewed);
        }
        ValidateStore(result);return result;
    }
    public static List<LocalDraft> Delete(IReadOnlyList<LocalDraft> records,Guid id,int expectedRevision)
    {
        ValidateStore(records);
        var result=records.ToList();
        int index=result.FindIndex(x=>x.Id==id);
        if(index<0||result[index].Revision!=expectedRevision)
            throw new InvalidOperationException("This draft has changed. Reopen it before deleting.");
        result.RemoveAt(index);
        return result;
    }
}

