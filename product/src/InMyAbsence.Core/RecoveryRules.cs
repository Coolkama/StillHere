namespace InMyAbsence.Core;

// Bounded automatic recovery is allowed only for transient failures and
// operations whose replay is safe. A definitive auth refusal is separate.
public static class RecoveryRules
{
    public const int MaxImmediateAttempts=3;
    public static bool TransientHttp(int code)=>code is 408 or 429 or 500 or 502 or 503 or 504;
    public static bool TransientStatus(string status)=>
        (status.StartsWith("GOOGLE_HTTP_",StringComparison.Ordinal)&&int.TryParse(status[12..],out int google)&&TransientHttp(google))||
        (status.StartsWith("TEMPORARY_HTTP_",StringComparison.Ordinal)&&int.TryParse(status[15..],out int web)&&TransientHttp(web));
    public static bool CanRepeatManagement(string method)=>method is "GET" or "PUT";
    public static bool CanWaitForSetup(string status)=>TransientStatus(status)||status is
        "WAITING_FOR_GOOGLE_OR_CONNECTION" or "WAITING_FOR_OWNER_APPROVAL_OR_REFUSED" or "ENDPOINT_NOT_JSON";
    public static bool CanWaitForCloseReceipt(string status)=>TransientStatus(status)||status is
        "WAITING_FOR_OWNER_APPROVAL_OR_REFUSED" or "ENDPOINT_NOT_JSON";
    public static int DelayMs(int completedAttempts)=>completedAttempts==1?1500:4000;
}
