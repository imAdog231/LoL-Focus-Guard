using System;
using System.Collections.Generic;
using System.Linq;

namespace LoLFocusGuard.Services;

public static class FeatureFlagKeys
{
    public const string FriendEarlyAccess = "friend.early-access";
    public const string RandomQuotePool = "friend.random-quote-pool";
    public const string LobbyMultiSearch = "friend.lobby-multi-search";
}

public static class FeatureFlags
{
    private static readonly HashSet<string> StableDefaults = new(StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> FriendDefaults = new(StringComparer.OrdinalIgnoreCase)
    {
        FeatureFlagKeys.FriendEarlyAccess,
        FeatureFlagKeys.RandomQuotePool,
        FeatureFlagKeys.LobbyMultiSearch
    };

    private static readonly object SyncLock = new();
    private static HashSet<string> _remoteEnabled = new(StringComparer.OrdinalIgnoreCase);

    public static event Action? FlagsChanged;

    public static bool IsEnabled(string featureKey)
    {
        if (string.IsNullOrWhiteSpace(featureKey))
            return false;

        string key = featureKey.Trim();

        if (StableDefaults.Contains(key))
            return true;

        if (AppChannelService.IsFriendChannel && FriendDefaults.Contains(key))
            return true;

        if (AppChannelService.LocalEnabledFeatures.Any(f => string.Equals(f, key, StringComparison.OrdinalIgnoreCase)))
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
                    next.Add(raw.Trim());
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
        var combined = new HashSet<string>(StableDefaults, StringComparer.OrdinalIgnoreCase);

        if (AppChannelService.IsFriendChannel)
        {
            foreach (string flag in FriendDefaults)
                combined.Add(flag);
        }

        foreach (string flag in AppChannelService.LocalEnabledFeatures)
            combined.Add(flag);

        lock (SyncLock)
        {
            foreach (string flag in _remoteEnabled)
                combined.Add(flag);
        }

        return combined.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
