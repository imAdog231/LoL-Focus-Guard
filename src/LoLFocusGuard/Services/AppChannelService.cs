using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LoLFocusGuard.Services;

public enum AppChannel
{
    Stable = 0,
    Beta = 1,
    Dev = 2
}

public static class AppChannelService
{
    private const string UnlockHashSalt = "LoL-AFK2Ready::ChannelUnlock::v2::";
    private const string BetaUnlockSaltedSha256Hex = "da439d9155353848e3b8d24bfcf9b0da60aa1c2b1e967636d76fb5778ab02445";
    private const string DevUnlockSaltedSha256Hex = "28094966786271eb64f9c287d89d58c7808af628517a040d5f6a68e0f6cebde6";
    private static readonly byte[] DpapiEntropy = Encoding.UTF8.GetBytes("LoL-AFK2Ready::ChannelToken::DPAPI::v1");

    private sealed class ChannelConfigFile
    {
        public string? Channel { get; set; }
        public string? ManifestUrl { get; set; }
        public List<string>? EnabledFeatures { get; set; }
    }

    private static readonly object SyncLock = new();
    private static bool _initialized;
    private static AppChannel _currentChannel = AppChannel.Stable;
    private static AppChannel? _cliChannelOverride;
    private static bool _hasDedicatedChannelPackage;
    private static string? _manifestUrlOverride;
    private static IReadOnlyList<string> _localEnabledFeatures = Array.Empty<string>();

    public static event Action? ChannelChanged;

    public static AppChannel CurrentChannel
    {
        get
        {
            EnsureInitialized();
            return _currentChannel;
        }
    }

    public static string ChannelName => CurrentChannel switch
    {
        AppChannel.Dev => "dev",
        AppChannel.Beta => "beta",
        _ => "stable"
    };

    public static bool IsPreReleaseChannel => CurrentChannel != AppChannel.Stable;
    public static bool IsBetaChannel => CurrentChannel == AppChannel.Beta;
    public static bool IsDevChannel => CurrentChannel == AppChannel.Dev;

    public static bool HasCliOverride
    {
        get
        {
            EnsureInitialized();
            return _cliChannelOverride.HasValue;
        }
    }

    public static bool HasDedicatedChannelPackage
    {
        get
        {
            EnsureInitialized();
            return _hasDedicatedChannelPackage;
        }
    }

    public static string? ManifestUrlOverride
    {
        get
        {
            EnsureInitialized();
            return _manifestUrlOverride;
        }
    }

    public static IReadOnlyList<string> LocalEnabledFeatures
    {
        get
        {
            EnsureInitialized();
            return _localEnabledFeatures;
        }
    }

    public static string GetDisplayVersion(string baseVersion)
    {
        string clean = (baseVersion ?? "1.0.0").Trim().TrimStart('v', 'V');
        return CurrentChannel switch
        {
            AppChannel.Dev => $"v{clean}-dev",
            AppChannel.Beta => $"v{clean}-beta",
            _ => $"v{clean}"
        };
    }

    public static string GetSettingsFileName()
    {
        if (HasDedicatedChannelPackage || HasCliOverride)
        {
            return CurrentChannel switch
            {
                AppChannel.Dev => "settings.dev.json",
                AppChannel.Beta => "settings.beta.json",
                _ => "settings.json"
            };
        }

        return "settings.json";
    }

    public static string GetDefaultChannelInstallDir(AppChannel channel)
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return channel switch
        {
            AppChannel.Dev => Path.Combine(localAppData, "LoL-AFK2Ready-Dev"),
            AppChannel.Beta => Path.Combine(localAppData, "LoL-AFK2Ready-Beta"),
            _ => Path.Combine(localAppData, "LoL-Focus-Guard-Standard")
        };
    }

    public static void ApplyCommandLineOverride(string[]? args)
    {
        AppChannel? cli = null;
        if (args != null)
        {
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i] ?? string.Empty;
                if (arg.Equals("--channel", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    if (TryParseChannel(args[i + 1], out AppChannel parsed))
                    {
                        cli = parsed;
                    }
                    break;
                }
                if (arg.StartsWith("--channel=", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseChannel(arg["--channel=".Length..], out AppChannel parsed))
                    {
                        cli = parsed;
                    }
                    break;
                }
            }
        }

        lock (SyncLock)
        {
            _cliChannelOverride = cli;
            if (cli.HasValue)
            {
                EnsureInitialized();
                _currentChannel = cli.Value;
            }
        }
    }

    public static void ApplyPersistedChannel(string? persistedChannel)
    {
        EnsureInitialized();
        if (_cliChannelOverride.HasValue || _hasDedicatedChannelPackage || string.IsNullOrWhiteSpace(persistedChannel))
            return;

        if (TryParseChannel(persistedChannel, out AppChannel parsed))
        {
            SetChannel(parsed);
        }
    }

    public static bool TryUnlockChannel(string? rawInput, out AppChannel unlockedChannel)
    {
        unlockedChannel = AppChannel.Stable;
        string normalized = (rawInput ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalized))
            return false;

        byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(UnlockHashSalt + normalized));
        byte[] actualHexBytes = Encoding.UTF8.GetBytes(Convert.ToHexString(hashBytes).ToLowerInvariant());

        if (CryptographicOperations.FixedTimeEquals(actualHexBytes, Encoding.UTF8.GetBytes(DevUnlockSaltedSha256Hex)))
        {
            unlockedChannel = AppChannel.Dev;
            SetChannel(AppChannel.Dev);
            return true;
        }

        if (CryptographicOperations.FixedTimeEquals(actualHexBytes, Encoding.UTF8.GetBytes(BetaUnlockSaltedSha256Hex)))
        {
            unlockedChannel = AppChannel.Beta;
            SetChannel(AppChannel.Beta);
            return true;
        }

        return false;
    }

    public static string CreateProtectedChannelToken(AppChannel highestUnlockedTier, AppChannel activeChannel)
    {
        if (activeChannel > highestUnlockedTier)
            activeChannel = highestUnlockedTier;

        string payload = $"{ChannelToString(highestUnlockedTier)}|{ChannelToString(activeChannel)}|v1";
        byte[] plainBytes = Encoding.UTF8.GetBytes(payload);
        byte[] protectedBytes = ProtectedData.Protect(plainBytes, DpapiEntropy, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(protectedBytes);
    }

    public static bool TryVerifyProtectedChannelToken(string? token, out AppChannel highestUnlockedTier, out AppChannel activeChannel)
    {
        highestUnlockedTier = AppChannel.Stable;
        activeChannel = AppChannel.Stable;
        if (string.IsNullOrWhiteSpace(token))
            return false;

        try
        {
            byte[] protectedBytes = Convert.FromBase64String(token.Trim());
            byte[] plainBytes = ProtectedData.Unprotect(protectedBytes, DpapiEntropy, DataProtectionScope.CurrentUser);
            string payload = Encoding.UTF8.GetString(plainBytes);
            string[] parts = payload.Split('|');
            if (parts.Length != 3 || parts[2] != "v1")
                return false;

            if (!TryParseChannel(parts[0], out AppChannel tier) ||
                !TryParseChannel(parts[1], out AppChannel active))
                return false;

            if (active > tier)
                active = tier;

            highestUnlockedTier = tier;
            activeChannel = active;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void SetChannel(AppChannel channel)
    {
        bool changed;
        lock (SyncLock)
        {
            EnsureInitialized();
            changed = _currentChannel != channel;
            _currentChannel = channel;
            _initialized = true;
        }

        if (changed)
        {
            ChannelChanged?.Invoke();
        }
    }

    public static void Reload(string? baseDirectoryOverride = null, bool clearCliOverride = false)
    {
        lock (SyncLock)
        {
            if (clearCliOverride)
            {
                _cliChannelOverride = null;
            }

            string baseDir = string.IsNullOrWhiteSpace(baseDirectoryOverride)
                ? AppContext.BaseDirectory
                : baseDirectoryOverride;

            AppChannel resolved = ReadAssemblyChannel();
            bool dedicated = resolved != AppChannel.Stable;
            string? manifestOverride = null;
            IReadOnlyList<string> localFeatures = Array.Empty<string>();

            try
            {
                string configPath = Path.Combine(baseDir, "channel.json");
                if (File.Exists(configPath))
                {
                    string json = File.ReadAllText(configPath);
                    ChannelConfigFile? cfg = JsonSerializer.Deserialize<ChannelConfigFile>(
                        json,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (cfg != null)
                    {
                        if (!string.IsNullOrWhiteSpace(cfg.Channel) &&
                            TryParseChannel(cfg.Channel, out AppChannel fileChannel))
                        {
                            resolved = fileChannel;
                            if (resolved != AppChannel.Stable)
                            {
                                dedicated = true;
                            }
                        }

                        if (!string.IsNullOrWhiteSpace(cfg.ManifestUrl))
                        {
                            manifestOverride = cfg.ManifestUrl.Trim();
                        }

                        if (cfg.EnabledFeatures is { Count: > 0 })
                        {
                            localFeatures = cfg.EnabledFeatures
                                .Where(f => !string.IsNullOrWhiteSpace(f))
                                .Select(f => f.Trim())
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .ToArray();
                        }
                    }
                }
            }
            catch
            {
                // Ignore malformed channel.json and fall back to build-time channel
            }

            _currentChannel = _cliChannelOverride ?? resolved;
            _hasDedicatedChannelPackage = dedicated;
            _manifestUrlOverride = manifestOverride;
            _localEnabledFeatures = localFeatures;
            _initialized = true;
        }
    }

    private static void EnsureInitialized()
    {
        if (_initialized) return;
        Reload();
    }

    private static AppChannel ReadAssemblyChannel()
    {
        try
        {
            Assembly asm = typeof(AppChannelService).Assembly;
            foreach (AssemblyMetadataAttribute attr in asm.GetCustomAttributes<AssemblyMetadataAttribute>())
            {
                if (string.Equals(attr.Key, "AppChannel", StringComparison.OrdinalIgnoreCase) &&
                    TryParseChannel(attr.Value, out AppChannel ch))
                {
                    return ch;
                }
            }
        }
        catch
        {
            // Default to stable
        }

        return AppChannel.Stable;
    }

    public static AppChannel ParseChannelOrStable(string? raw) =>
        TryParseChannel(raw, out AppChannel ch) ? ch : AppChannel.Stable;

    public static AppChannel GetHighestTier(AppChannel a, AppChannel b) =>
        a >= b ? a : b;

    public static string ChannelToString(AppChannel channel) => channel switch
    {
        AppChannel.Dev => "dev",
        AppChannel.Beta => "beta",
        _ => "stable"
    };

    private static bool TryParseChannel(string? raw, out AppChannel channel)
    {
        string clean = (raw ?? string.Empty).Trim().ToLowerInvariant();
        switch (clean)
        {
            case "dev":
                channel = AppChannel.Dev;
                return true;
            case "beta":
            case "friend":
                channel = AppChannel.Beta;
                return true;
            case "stable":
                channel = AppChannel.Stable;
                return true;
            default:
                channel = AppChannel.Stable;
                return false;
        }
    }
}
