using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Input;

namespace LoLFocusGuard.Models;

[Flags]
public enum HotkeyModifiers : uint
{
    None = 0,
    Alt = 0x0001,
    Control = 0x0002,
    Shift = 0x0004,
    Win = 0x0008
}

public static class HotkeyHelper
{
    private static readonly Dictionary<string, uint> NameToVk = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Insert"] = 0x2D, ["Ins"] = 0x2D,
        ["Delete"] = 0x2E, ["Del"] = 0x2E,
        ["Home"] = 0x24,
        ["End"] = 0x23,
        ["PageUp"] = 0x21, ["PgUp"] = 0x21,
        ["PageDown"] = 0x22, ["PgDn"] = 0x22,
        ["Pause"] = 0x13, ["Break"] = 0x13,
        ["ScrollLock"] = 0x91, ["Scroll"] = 0x91,
        ["PrintScreen"] = 0x2C, ["PrtSc"] = 0x2C,
        ["Space"] = 0x20,
        ["Tab"] = 0x09,
        ["Backspace"] = 0x08, ["Back"] = 0x08,
        ["CapsLock"] = 0x14,
        ["Up"] = 0x26, ["Down"] = 0x28, ["Left"] = 0x25, ["Right"] = 0x27,
        ["~"] = 0xC0, ["`"] = 0xC0, ["Oem3"] = 0xC0, ["OemTilde"] = 0xC0,
        ["-"] = 0xBD, ["OemMinus"] = 0xBD,
        ["="] = 0xBB, ["OemPlus"] = 0xBB,
        ["["] = 0xDB, ["OemOpenBrackets"] = 0xDB,
        ["]"] = 0xDD, ["OemCloseBrackets"] = 0xDD,
        ["\\"] = 0xDC, ["OemPipe"] = 0xDC,
        [";"] = 0xBA, ["OemSemicolon"] = 0xBA,
        ["'"] = 0xDE, ["OemQuotes"] = 0xDE,
        [","] = 0xBC, ["OemComma"] = 0xBC,
        ["."] = 0xBE, ["OemPeriod"] = 0xBE,
        ["/"] = 0xBF, ["OemQuestion"] = 0xBF,
        ["NumPad*"] = 0x6A, ["Multiply"] = 0x6A,
        ["NumPad+"] = 0x6B, ["Add"] = 0x6B,
        ["NumPad-"] = 0x6D, ["Subtract"] = 0x6D,
        ["NumPad."] = 0x6E, ["Decimal"] = 0x6E,
        ["NumPad/"] = 0x6F, ["Divide"] = 0x6F
    };

    private static readonly Dictionary<uint, string> VkToName = new()
    {
        [0x2D] = "Insert",
        [0x2E] = "Delete",
        [0x24] = "Home",
        [0x23] = "End",
        [0x21] = "PageUp",
        [0x22] = "PageDown",
        [0x13] = "Pause",
        [0x91] = "ScrollLock",
        [0x2C] = "PrintScreen",
        [0x20] = "Space",
        [0x09] = "Tab",
        [0x08] = "Backspace",
        [0x14] = "CapsLock",
        [0x26] = "Up",
        [0x28] = "Down",
        [0x25] = "Left",
        [0x27] = "Right",
        [0xC0] = "~",
        [0xBD] = "-",
        [0xBB] = "=",
        [0xDB] = "[",
        [0xDD] = "]",
        [0xDC] = "\\",
        [0xBA] = ";",
        [0xDE] = "'",
        [0xBC] = ",",
        [0xBE] = ".",
        [0xBF] = "/",
        [0x6A] = "NumPad*",
        [0x6B] = "NumPad+",
        [0x6D] = "NumPad-",
        [0x6E] = "NumPad.",
        [0x6F] = "NumPad/"
    };

    static HotkeyHelper()
    {
        for (int i = 1; i <= 24; i++)
        {
            uint vk = (uint)(0x6F + i); // F1=0x70 .. F24=0x87
            string name = $"F{i}";
            NameToVk[name] = vk;
            VkToName[vk] = name;
        }

        for (int i = 0; i <= 9; i++)
        {
            uint numVk = (uint)(0x60 + i);
            string numName = $"NumPad{i}";
            NameToVk[numName] = numVk;
            VkToName[numVk] = numName;

            uint dVk = (uint)(0x30 + i);
            string dName = i.ToString();
            NameToVk[dName] = dVk;
            NameToVk[$"D{i}"] = dVk;
            VkToName[dVk] = dName;
        }

        for (char c = 'A'; c <= 'Z'; c++)
        {
            uint vk = (uint)c;
            string name = c.ToString();
            NameToVk[name] = vk;
            VkToName[vk] = name;
        }
    }

    public static bool IsModifierVirtualKey(uint vk)
    {
        return vk is 0x10 or 0x11 or 0x12 or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5 or 0x5B or 0x5C;
    }

    public static bool IsModifierKey(Key key)
    {
        return key is Key.LeftCtrl or Key.RightCtrl or
                      Key.LeftAlt or Key.RightAlt or
                      Key.LeftShift or Key.RightShift or
                      Key.LWin or Key.RWin;
    }

    public static bool IsForbiddenHotkey(HotkeyModifiers modifiers, uint vk)
    {
        if (vk == 0 || IsModifierVirtualKey(vk))
            return true;

        // Disallow standalone Enter or Esc
        if (modifiers == HotkeyModifiers.None && (vk == 0x0D || vk == 0x1B))
            return true;

        // Disallow Esc with any modifiers (Esc is cancel)
        if (vk == 0x1B)
            return true;

        // Disallow system-reserved combinations
        if (modifiers == HotkeyModifiers.Alt && (vk == 0x09 || vk == 0x73 || vk == 0x1B || vk == 0x20)) // Alt+Tab, Alt+F4, Alt+Esc, Alt+Space
            return true;

        if (modifiers == (HotkeyModifiers.Control | HotkeyModifiers.Alt) && vk == 0x2E) // Ctrl+Alt+Del
            return true;

        if (modifiers == (HotkeyModifiers.Control | HotkeyModifiers.Shift) && vk == 0x1B) // Ctrl+Shift+Esc
            return true;

        if (modifiers.HasFlag(HotkeyModifiers.Win) && (vk == 0x4C || vk == 0x44)) // Win+L, Win+D
            return true;

        return false;
    }

    public static string FormatHotkey(HotkeyModifiers modifiers, uint vk)
    {
        var sb = new StringBuilder();
        AppendModifiers(sb, modifiers);
        sb.Append(GetKeyDisplayName(vk));
        return sb.ToString();
    }

    public static string FormatModifierPreview(HotkeyModifiers modifiers)
    {
        if (modifiers == HotkeyModifiers.None) return string.Empty;
        var sb = new StringBuilder();
        if (modifiers.HasFlag(HotkeyModifiers.Control)) sb.Append("Ctrl + ");
        if (modifiers.HasFlag(HotkeyModifiers.Alt)) sb.Append("Alt + ");
        if (modifiers.HasFlag(HotkeyModifiers.Shift)) sb.Append("Shift + ");
        if (modifiers.HasFlag(HotkeyModifiers.Win)) sb.Append("Win + ");
        sb.Append("...");
        return sb.ToString();
    }

    private static void AppendModifiers(StringBuilder sb, HotkeyModifiers modifiers)
    {
        if (modifiers.HasFlag(HotkeyModifiers.Control)) sb.Append("Ctrl+");
        if (modifiers.HasFlag(HotkeyModifiers.Alt)) sb.Append("Alt+");
        if (modifiers.HasFlag(HotkeyModifiers.Shift)) sb.Append("Shift+");
        if (modifiers.HasFlag(HotkeyModifiers.Win)) sb.Append("Win+");
    }

    public static string GetKeyDisplayName(uint vk)
    {
        if (VkToName.TryGetValue(vk, out string? name))
            return name;

        try
        {
            Key wpfKey = KeyInterop.KeyFromVirtualKey((int)vk);
            if (wpfKey != Key.None)
                return wpfKey.ToString();
        }
        catch
        {
            // Fallback below
        }

        return $"VK_{vk:X2}";
    }

    public static bool TryParse(string? raw, out HotkeyModifiers modifiers, out uint vk, out string canonicalName)
    {
        modifiers = HotkeyModifiers.None;
        vk = 0;
        canonicalName = string.Empty;

        if (string.IsNullOrWhiteSpace(raw))
            return false;

        string trimmed = raw.Trim();
        if (string.Equals(trimmed, "None", StringComparison.OrdinalIgnoreCase))
            return false;

        string[] parts = trimmed.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return false;

        for (int i = 0; i < parts.Length - 1; i++)
        {
            string mod = parts[i];
            if (mod.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || mod.Equals("Control", StringComparison.OrdinalIgnoreCase))
                modifiers |= HotkeyModifiers.Control;
            else if (mod.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                modifiers |= HotkeyModifiers.Alt;
            else if (mod.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                modifiers |= HotkeyModifiers.Shift;
            else if (mod.Equals("Win", StringComparison.OrdinalIgnoreCase) || mod.Equals("Windows", StringComparison.OrdinalIgnoreCase))
                modifiers |= HotkeyModifiers.Win;
            else
                return false;
        }

        string keyPart = parts[^1];
        if (!NameToVk.TryGetValue(keyPart, out vk))
        {
            if (Enum.TryParse<Key>(keyPart, true, out Key parsedKey) && parsedKey != Key.None)
            {
                vk = (uint)KeyInterop.VirtualKeyFromKey(parsedKey);
            }
        }

        if (vk == 0 || IsForbiddenHotkey(modifiers, vk))
            return false;

        canonicalName = FormatHotkey(modifiers, vk);
        return true;
    }

    public static bool TryResolveRule(QuickChatRule? rule, out HotkeyModifiers modifiers, out uint vk, out string canonicalName)
    {
        modifiers = HotkeyModifiers.None;
        vk = 0;
        canonicalName = string.Empty;

        if (rule == null) return false;

        if (rule.VirtualKey > 0 && !IsForbiddenHotkey(rule.Modifiers, (uint)rule.VirtualKey))
        {
            modifiers = rule.Modifiers;
            vk = (uint)rule.VirtualKey;
            canonicalName = FormatHotkey(modifiers, vk);
            return true;
        }

        return TryParse(rule.KeyName, out modifiers, out vk, out canonicalName);
    }
}
