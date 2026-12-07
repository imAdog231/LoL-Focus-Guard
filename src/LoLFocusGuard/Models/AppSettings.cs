namespace LoLFocusGuard.Models;

public sealed class AppSettings
{
    public bool FocusGuardEnabled { get; set; } = true;
    public bool AutoAcceptEnabled { get; set; } = false;
    public double AutoAcceptDelaySeconds { get; set; } = 1.0;
    public bool PostGameExemptionEnabled { get; set; } = true;
    public bool MinimizeToTrayOnClose { get; set; } = true;
}
