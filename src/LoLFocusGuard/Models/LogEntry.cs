using System;

namespace LoLFocusGuard.Models;

public enum LogCategory
{
    Info,
    Block,
    Allow,
    Lcu,
    Aram,
    Spell,
    Chat,
    Warn
}

public sealed class LogEntry
{
    public DateTime Timestamp { get; }
    public LogCategory Category { get; }
    public string Message { get; }

    public string TimeText => Timestamp.ToString("HH:mm:ss.fff");

    public string Tag => Category switch
    {
        LogCategory.Block => "BLOCK",
        LogCategory.Allow => "ALLOW",
        LogCategory.Lcu => "LCU  ",
        LogCategory.Aram => "ARAM ",
        LogCategory.Spell => "SPELL",
        LogCategory.Chat => "CHAT ",
        LogCategory.Warn => "WARN ",
        _ => "INFO "
    };

    public LogEntry(LogCategory category, string message)
    {
        Timestamp = DateTime.Now;
        Category = category;
        Message = message;
    }
}
