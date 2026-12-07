namespace LoLFocusGuard.Models;

public enum QuickChatChannel
{
    Team,
    All
}

public sealed class QuickChatRule
{
    public string KeyName { get; set; } = "F9";
    public QuickChatChannel Channel { get; set; } = QuickChatChannel.Team;
    public string Message { get; set; } = string.Empty;
}
