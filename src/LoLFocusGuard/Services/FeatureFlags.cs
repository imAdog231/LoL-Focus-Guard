using System;
using System.Collections.Generic;
using System.Linq;

namespace LoLFocusGuard.Services;

public static class FeatureFlagKeys
{
    public const string BetaEarlyAccess = "beta.early-access";
    public const string RandomQuotePool = "beta.random-quote-pool";
    public const string LobbyMultiSearch = "beta.lobby-multi-search";
    public const string DevSandbox = "dev.sandbox";
    public const string ZhuyinTradSimpToggle = "dev.zhuyin-toggle";
    public const string QuickChatAutoSimplified = "dev.quickchat-auto-simplified";
}

public static class FeatureFlags
{
    private static readonly Dictionary<string, AppChannel> FlagMinimumChannel = new(StringComparer.OrdinalIgnoreCase)
    {
        [FeatureFlagKeys.BetaEarlyAccess] = AppChannel.Beta,
        [FeatureFlagKeys.RandomQuotePool] = AppChannel.Beta,
        [FeatureFlagKeys.LobbyMultiSearch] = AppChannel.Beta,
        [FeatureFlagKeys.DevSandbox] = AppChannel.Dev,
        [FeatureFlagKeys.ZhuyinTradSimpToggle] = AppChannel.Dev,
        [FeatureFlagKeys.QuickChatAutoSimplified] = AppChannel.Dev
    };

    private static readonly object SyncLock = new();
    private static HashSet<string> _remoteEnabled = new(StringComparer.OrdinalIgnoreCase);

    public static event Action? FlagsChanged;

    private static string NormalizeKey(string rawKey)
    {
        string trimmed = rawKey.Trim();
        if (trimmed.StartsWith("friend.", StringComparison.OrdinalIgnoreCase))
        {
            return "beta." + trimmed["friend.".Length..];
        }
        return trimmed;
    }

    public static bool IsEnabled(string featureKey)
    {
        if (string.IsNullOrWhiteSpace(featureKey))
            return false;

        string key = NormalizeKey(featureKey);

        if (FlagMinimumChannel.TryGetValue(key, out AppChannel minChannel) &&
            AppChannelService.CurrentChannel >= minChannel)
        {
            return true;
        }

        if (AppChannelService.LocalEnabledFeatures.Any(f => string.Equals(NormalizeKey(f), key, StringComparison.OrdinalIgnoreCase)))
            return true;

        lock (SyncLock)
        {
            return _remoteEnabled.Contains(key);
        }
    }

    public static void ApplyRemoteEnabledFeatures(IEnumerable<string>? remoteFeatures)
    {
        var next = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (remoteFeatures != null)
        {
            foreach (string raw in remoteFeatures)
            {
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    next.Add(NormalizeKey(raw));
                }
            }
        }

        bool changed;
        lock (SyncLock)
        {
            changed = !_remoteEnabled.SetEquals(next);
            if (changed)
            {
                _remoteEnabled = next;
            }
        }

        if (changed)
        {
            FlagsChanged?.Invoke();
        }
    }

    public static IReadOnlyList<string> GetActiveFlags()
    {
        var combined = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AppChannel current = AppChannelService.CurrentChannel;

        foreach ((string key, AppChannel minChannel) in FlagMinimumChannel)
        {
            if (current >= minChannel)
            {
                combined.Add(key);
            }
        }

        foreach (string flag in AppChannelService.LocalEnabledFeatures)
            combined.Add(NormalizeKey(flag));

        lock (SyncLock)
        {
            foreach (string flag in _remoteEnabled)
                combined.Add(flag);
        }

        return combined.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
