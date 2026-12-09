using System;
using System.Runtime.InteropServices;

namespace LoLFocusGuard.Services;

public static class ChineseConverter
{
    private const uint LCMAP_SIMPLIFIED_CHINESE = 0x02000000;
    private const uint LCMAP_TRADITIONAL_CHINESE = 0x04000000;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int LCMapStringEx(
        string lpLocaleName,
        uint dwMapFlags,
        string lpSrcStr,
        int cchSrc,
        [Out] char[]? lpDestStr,
        int cchDest,
        IntPtr lpVersionInformation,
        IntPtr lpReserved,
        IntPtr sortHandle);

    /// <summary>
    /// Converts Traditional Chinese text to Simplified Chinese locally using Windows NLS LCMapStringEx.
    /// </summary>
    public static string ToSimplified(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return input ?? string.Empty;

        int required = LCMapStringEx(
            "zh-CN",
            LCMAP_SIMPLIFIED_CHINESE,
            input,
            input.Length,
            null,
            0,
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero);

        if (required <= 0)
            return input;

        char[] buffer = new char[required];
        int written = LCMapStringEx(
            "zh-CN",
            LCMAP_SIMPLIFIED_CHINESE,
            input,
            input.Length,
            buffer,
            buffer.Length,
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero);

        return written > 0 ? new string(buffer, 0, written) : input;
    }

    /// <summary>
    /// Converts Simplified Chinese text to Traditional Chinese locally using Windows NLS LCMapStringEx.
    /// </summary>
    public static string ToTraditional(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return input ?? string.Empty;

        int required = LCMapStringEx(
            "zh-TW",
            LCMAP_TRADITIONAL_CHINESE,
            input,
            input.Length,
            null,
            0,
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero);

        if (required <= 0)
            return input;

        char[] buffer = new char[required];
        int written = LCMapStringEx(
            "zh-TW",
            LCMAP_TRADITIONAL_CHINESE,
            input,
            input.Length,
            buffer,
            buffer.Length,
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero);

        return written > 0 ? new string(buffer, 0, written) : input;
    }

    /// <summary>
    /// Returns true if the input contains at least one unambiguous Simplified Chinese character
    /// (excluding shared/Traditional characters and non-CJK characters).
    /// </summary>
    public static bool ContainsSimplifiedChinese(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return false;

        foreach (char c in input)
        {
            if (c < '\u4E00' || c > '\u9FFF')
                continue;

            string single = c.ToString();
            string trad = ToTraditional(single);
            if (trad.Length == 1 && trad[0] != c && ToSimplified(trad) == single)
                return true;
        }

        return false;
    }
}
