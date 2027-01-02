namespace InMyAbsence.Core;

// Presentation only: never infer Google readiness from an app version marker.
public static class UpdatePresentationRules
{
    public static bool ExistingAccount(string status,bool awaitingSetup,bool closeRequested,bool deploymentsVerified,bool pending)
        =>status=="SETUP_COMPLETE"&&!awaitingSetup&&!closeRequested&&deploymentsVerified&&!pending;

    public static bool ShouldShow(bool existingAccount,bool versionChanged,bool serviceUpdateNeeded,bool accessCompletionPending)
        =>existingAccount&&(versionChanged||serviceUpdateNeeded||accessCompletionPending);
}
