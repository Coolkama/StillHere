namespace InMyAbsence.Core;

public static class SetupPresentationRules
{
    public const int CurrentRevision=1;
    // Immutable source verification must use the exact HTML originally deployed.
    public static string AssetName(int revision)=>revision switch
    {
        0=>"SetupLegacy.txt",
        1=>"Setup.txt",
        _=>throw new InvalidOperationException("UNKNOWN_SETUP_PRESENTATION")
    };
    public static bool LooksLikeSetupPage(string html)=>
        html.Contains("Setting up your private space",StringComparison.OrdinalIgnoreCase)||
        html.Contains("In My Absence is being set up privately",StringComparison.OrdinalIgnoreCase)||
        html.Contains("google.script.run.withSuccessHandler(show)",StringComparison.OrdinalIgnoreCase);
}
