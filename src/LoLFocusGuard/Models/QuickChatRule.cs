namespace LoLFocusGuard.Models;

public enum QuickChatChannel
{
    Team,
    All
}

public enum QuickChatSendMode
{
    Single,
    ToggleRepeat
}

public sealed class QuickChatRule
{
    public string KeyName { get; set; } = "F9";
    public HotkeyModifiers Modifiers { get; set; } = HotkeyModifiers.None;
    public int VirtualKey { get; set; } = 0x78; // VK_F9
    public QuickChatChannel Channel { get; set; } = QuickChatChannel.Team;
    public QuickChatSendMode SendMode { get; set; } = QuickChatSendMode.Single;
    public int RepeatIntervalMs { get; set; } = 500;
    public string Message { get; set; } = string.Empty;
}
