using System.Text.RegularExpressions;
using System.Text.Json.Serialization;

namespace InMyAbsence.Core;

// Offsets use UTF-16, like Android's text selection and JavaScript strings.
// Compatibility only: Preview 18 saved formatting metadata. New messages are plain text.
public sealed record BodyMark(string Kind,int Start,int Length,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? Url=null);

public static class MessageFormatting
{
    // Preserve previously stored link destinations during plain-text editing.
    public static string PlainText(DraftContent content)
    {
        var links=(Normalize(content.Body,content.Formatting)??[]).Where(m=>m.Kind=="L").OrderBy(m=>m.Start).Select(m=>m.Url).ToArray();
        return links.Length==0?content.Body:content.Body+"\n\nLinks:\n"+string.Join("\n",links);
    }
    public const int MaxMarks=128;
    public static bool SafeLink(string? url)=>url is not null&&url.Length<=512&&url.All(c=>c>=33&&c<=126)&&
        Regex.IsMatch(url,@"\Ahttps?://[A-Za-z0-9.-]+(?::[0-9]{1,5})?(?:[/?#][^\s<>""'\\]*)?\z",RegexOptions.IgnoreCase)&&
        Uri.TryCreate(url,UriKind.Absolute,out var u)&&!string.IsNullOrEmpty(u.Host)&&string.IsNullOrEmpty(u.UserInfo);
    static bool Boundary(string body,int p)=>p==0||p==body.Length||!char.IsLowSurrogate(body[p])||!char.IsHighSurrogate(body[p-1]);
    public static List<BodyMark>? Normalize(string body,IEnumerable<BodyMark>? source)
    {
        var marks=source?.ToList()??[];
        if(marks.Count==0)return null;
        if(marks.Count>MaxMarks)throw new ArgumentException("This message has too many formatting changes.");
        foreach(var m in marks)
        {
            if(m is null||m.Kind is not ("B" or "I" or "U" or "L")||m.Start<0||m.Length<=0||m.Start>body.Length-m.Length||
               !Boundary(body,m.Start)||!Boundary(body,m.Start+m.Length)||
               (m.Kind=="L"?!SafeLink(m.Url):m.Url is not null))
                throw new ArgumentException("A message formatting selection or link is invalid.");
        }
        var links=marks.Where(m=>m.Kind=="L").OrderBy(m=>m.Start).ToArray();
        if(links.Length>16||links.Zip(links.Skip(1)).Any(p=>p.First.Start+p.First.Length>p.Second.Start))
            throw new ArgumentException("Links cannot overlap.");
        return marks.Distinct().OrderBy(m=>m.Start).ThenBy(m=>m.Kind,StringComparer.Ordinal).ThenBy(m=>m.Length).ToList();
    }
}
