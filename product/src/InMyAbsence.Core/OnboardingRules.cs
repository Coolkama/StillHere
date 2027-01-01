namespace InMyAbsence.Core;

// UI-only choice and sequential, evidence-based progress. No change to the
// signed connection checks, write fences or preview-only backend behaviour.
public static class OnboardingRules
{
    public const string Requested="USAGE_ACCESS_REQUESTED", Automatic="AUTOMATIC_SELECTED", Manual="MANUAL_SELECTED", Activated="AUTOMATIC_STARTED";
    public static int ResumeStep(string choice)=>choice switch { Requested=>1,Automatic or Manual or Activated=>2,_=>0 };
    public static int CompletedMilestones(bool google,bool deployments,bool connected,bool storageAndDelivery)
        =>!google?0:!deployments?1:!connected?2:!storageAndDelivery?3:4;
}
