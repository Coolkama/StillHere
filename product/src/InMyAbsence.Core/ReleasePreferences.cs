namespace InMyAbsence.Core;

// Preparation only. Neither these settings nor a local review can activate a server release.
public sealed record ReleaseSchedule(int WarningDays=7,int GraceDays=3)
{
    public void Validate()
    {
        if(WarningDays is <1 or >365||GraceDays is <1 or >365)
            throw new ArgumentException("Choose between 1 and 365 days for both periods.");
    }
}
public sealed record ReleasePreferences(ReleaseSchedule Schedule,string WarningEmail="",string TimeZoneId="UTC",int ReviewAfterDays=0)
{
    public static ReleasePreferences Default=>new(new ReleaseSchedule());
    public void Validate()
    {
        if(Schedule is null)throw new ArgumentException("Choose a release schedule.");
        Schedule.Validate();
        if(WarningEmail is null||WarningEmail.Length>DraftRules.MaxEmail)
            throw new ArgumentException("Enter a valid warning email address.");
        if(WarningEmail.Length!=0)DraftRules.Normalize("Warning","",[new("",WarningEmail)]);
        if(ReviewAfterDays<0||ReviewAfterDays>3650)throw new ArgumentException("Choose 0 (off) or between 1 and 3,650 days for message reminders.");
        if(string.IsNullOrWhiteSpace(TimeZoneId)||TimeZoneId.Length>100)
            throw new ArgumentException("Choose a valid time zone.");
        try{TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);}
        catch{throw new ArgumentException("This time zone is not available on your phone.");}
    }
}
public static class ReleasePreparation
{
    public static ReleaseSchedule ScheduleFor(DraftContent content,ReleasePreferences preferences)
    {
        preferences.Validate();
        var schedule=content.CustomSchedule??preferences.Schedule;
        schedule.Validate();return schedule;
    }
    public static void ValidateReady(DraftContent content,ReleasePreferences preferences)
    {
        ScheduleFor(content,preferences);
        if(string.IsNullOrWhiteSpace(preferences.WarningEmail))throw new ArgumentException("Set a warning email in Settings before reviewing this message.");
        if(content.Recipients.Count==0||string.IsNullOrWhiteSpace(content.Subject)||string.IsNullOrWhiteSpace(content.Body))
            throw new ArgumentException("Add a recipient, subject and message before marking it ready.");
    }
    // No automatic sends: this is the date a message should next be reviewed locally.
    public static bool ReviewDue(LocalDraft draft,ReleasePreferences preferences,long now)
        =>preferences.ReviewAfterDays>0&&now>=ReviewDate(draft)&&now-ReviewDate(draft)>=preferences.ReviewAfterDays*86400000L;
    public static long ReviewDate(LocalDraft draft)=>Math.Max(draft.UpdatedAt,draft.LastReviewedAt??0);
    // A default schedule or warning destination change revokes local ready reviews.
    public static List<LocalDraft> ChangePreferences(IReadOnlyList<LocalDraft> drafts,ReleasePreferences old,ReleasePreferences next)
    {
        old.Validate();next.Validate();DraftRules.ValidateStore(drafts);
        bool shared=old.WarningEmail!=next.WarningEmail||old.TimeZoneId!=next.TimeZoneId;
        return drafts.Select(d=>d.Reviewed&&(shared||(d.Content.CustomSchedule is null&&old.Schedule!=next.Schedule))
            ?d with{Reviewed=false,Revision=checked(d.Revision+1),GroupConfirmed=d.Content.Recipients.Count>1?DraftRules.GroupAcknowledged(d):null}:d).ToList();
    }
}
