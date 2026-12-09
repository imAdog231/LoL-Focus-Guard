using System;
using System.Collections.Generic;
using System.Linq;

namespace LoLFocusGuard.Services;

public static class FeatureFlagKeys
{
    public const string BetaEarlyAccess = "beta.early-access";
    public const string RandomQuotePool = "beta.random-quote-pool";
    public const string LobbyMultiSearch = "beta.lobby-multi-search";
    public const string ZhuyinTradSimpToggle = "beta.zhuyin-toggle";
    public const string QuickChatAutoSimplified = "beta.quickchat-auto-simplified";
    public const string ChampSelectAutoChat = "beta.champselect-auto-chat";
    public const string PostGameHonorReport = "beta.postgame-honor-report";
    public const string AutoReportSimplifiedId = "beta.autoreport-simplified-id";
    public const string NiloongTheme = "beta.niloong-theme";
    public const string BathroomBreak = "core.bathroom-break";
    public const string DevSandbox = "dev.sandbox";
    public const string ChannelFeatureMatrix = "dev.channel-matrix";
    public const string AutoTransferLobbyOwner = "dev.auto-transfer-owner";
}

public sealed record FeatureMatrixEntry(
    string Key,
    string NameResourceKey,
    AppChannel MinimumChannel,
    string? ConditionResourceKey = null);

public static class FeatureFlags
{
    private static readonly Dictionary<string, AppChannel> FlagMinimumChannel = new(StringComparer.OrdinalIgnoreCase)
    {
        [FeatureFlagKeys.PostGameHonorReport] = AppChannel.Stable,
        [FeatureFlagKeys.LobbyMultiSearch] = AppChannel.Stable,
        [FeatureFlagKeys.ZhuyinTradSimpToggle] = AppChannel.Stable,
        [FeatureFlagKeys.QuickChatAutoSimplified] = AppChannel.Stable,
        [FeatureFlagKeys.BathroomBreak] = AppChannel.Stable,
        [FeatureFlagKeys.BetaEarlyAccess] = AppChannel.Beta,
        [FeatureFlagKeys.RandomQuotePool] = AppChannel.Beta,
        [FeatureFlagKeys.ChampSelectAutoChat] = AppChannel.Beta,
        [FeatureFlagKeys.AutoReportSimplifiedId] = AppChannel.Beta,
        [FeatureFlagKeys.NiloongTheme] = AppChannel.Beta,
        [FeatureFlagKeys.ChannelFeatureMatrix] = AppChannel.Beta,
        [FeatureFlagKeys.AutoTransferLobbyOwner] = AppChannel.Dev,
        [FeatureFlagKeys.DevSandbox] = AppChannel.Dev
    };

    private static readonly Dictionary<string, (string NameKey, string? ConditionKey)> FlagDisplayMetadata =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [FeatureFlagKeys.PostGameHonorReport] = ("Str_MatrixFeatHonorReport", null),
            [FeatureFlagKeys.LobbyMultiSearch] = ("Str_MatrixFeatMultiSearch", null),
            [FeatureFlagKeys.ZhuyinTradSimpToggle] = ("Str_MatrixFeatZhuyinToggle", "Str_MatrixCondChineseUi"),
            [FeatureFlagKeys.QuickChatAutoSimplified] = ("Str_MatrixFeatAutoSimp", "Str_MatrixCondChineseUi"),
            [FeatureFlagKeys.BathroomBreak] = ("Str_MatrixFeatBathroomBreak", null),
            [FeatureFlagKeys.BetaEarlyAccess] = ("Str_MatrixFeatBetaEarly", null),
            [FeatureFlagKeys.RandomQuotePool] = ("Str_MatrixFeatRandomPool", null),
            [FeatureFlagKeys.ChampSelectAutoChat] = ("Str_MatrixFeatChampSelectAutoChat", null),
            [FeatureFlagKeys.AutoReportSimplifiedId] = ("Str_MatrixFeatAutoReportSimpId", null),
            [FeatureFlagKeys.NiloongTheme] = ("Str_MatrixFeatNiloongTheme", null),
            [FeatureFlagKeys.ChannelFeatureMatrix] = ("Str_MatrixFeatChannelMatrix", null),
            [FeatureFlagKeys.AutoTransferLobbyOwner] = ("Str_MatrixFeatAutoTransferOwner", null),
            [FeatureFlagKeys.DevSandbox] = ("Str_MatrixFeatDevSandbox", null)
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
        if (trimmed.Equals("dev.zhuyin-toggle", StringComparison.OrdinalIgnoreCase))
        {
            return FeatureFlagKeys.ZhuyinTradSimpToggle;
        }
        if (trimmed.Equals("dev.quickchat-auto-simplified", StringComparison.OrdinalIgnoreCase))
        {
            return FeatureFlagKeys.QuickChatAutoSimplified;
        }
        return trimmed;
    }

    public static IReadOnlyList<FeatureMatrixEntry> GetFeatureMatrix()
    {
        return GetVisibleFeatureMatrix(AppChannel.Dev);
    }

    public static IReadOnlyList<FeatureMatrixEntry> GetVisibleFeatureMatrix(AppChannel maxChannel)
    {
        var entries = new List<FeatureMatrixEntry>
        {
            new("core.baseline", "Str_MatrixFeatCoreBaseline", AppChannel.Stable, null)
        };

        foreach ((string key, AppChannel minChannel) in FlagMinimumChannel)
        {
            if (minChannel > maxChannel)
                continue;

            if (FlagDisplayMetadata.TryGetValue(key, out var meta))
            {
                entries.Add(new FeatureMatrixEntry(key, meta.NameKey, minChannel, meta.ConditionKey));
            }
            else
            {
                entries.Add(new FeatureMatrixEntry(key, key, minChannel, null));
            }
        }

        return entries;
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
