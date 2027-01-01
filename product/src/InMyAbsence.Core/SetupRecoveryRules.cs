namespace InMyAbsence.Core;

// Only a definite rejection from the first project POST can be retried.
// A timeout, lost response, generic error, successful remote ID, or later write must
// retain its existing recovery fence. Do not infer absence from a missing ID alone.
public static class SetupRecoveryRules
{
    public const string NewTitlePrefix="In My Absence (Preview) - ";
    public static bool IsPreviewTitle(string title)
    {
        foreach(var prefix in new[]{"In-My-Absence-Preview-",NewTitlePrefix})
            if(title.StartsWith(prefix,StringComparison.Ordinal)&&title.Length==prefix.Length+12&&title[prefix.Length..].All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f'))return true;
        return false;
    }
    public static bool CanRetryRejectedCreate(string status,string pending,string title,bool remoteEvidence,bool closing)
    {
        return status=="GOOGLE_HTTP_401"&&pending=="CREATE_PROJECT"&&!remoteEvidence&&!closing&&IsPreviewTitle(title);
    }
}
