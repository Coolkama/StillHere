namespace InMyAbsence.Core;

public static class ClosureRules
{
    // Retirement may propagate more slowly than an ordinary network retry.
    // 12 read attempts, with bounded delay and no repeated DELETE in the poll.
    public const int ArchiveReadAttempts=12;
    public static int ArchiveReadDelayMs(int completedAttempts)=>Math.Min(10000,1500+completedAttempts*1500);
    // After a signed terminal receipt, only the two recorded generations of the
    // exact public deployment (or the unchanged owner version) are eligible.
    // The caller must still verify the project, deployment ID, immutable files,
    // manifest, URL, access and execution identity. Description is only metadata.
    public static string ArchiveVersionKind(bool owner,int current,int privateVersion,int publicVersion,int closeVersion)
    {
        if(current<=0||privateVersion<=0||publicVersion<=0||closeVersion<=0)return "UNVERIFIED";
        if(owner)return current==privateVersion?"OWNER":"UNVERIFIED";
        if(current==closeVersion)return "TERMINAL";
        return current==publicVersion?"ORIGINAL_PUBLIC":"UNVERIFIED";
    }
    public static bool CanRecheckArchiveRead(string status)=>status is
        "DEPLOYMENT_CONFIG_MISMATCH" or "CLOSE_ARCHIVE_UNEXPECTED_VERSION" or
        "DEPLOYMENT_ID_MISMATCH" or "UNEXPECTED_ACCESS" or "ENDPOINT_MISMATCH";
}
