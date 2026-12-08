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
    private const string BetaUnlockSha256Hex = "407e689ef089f63bd7ae1c3b26d977b01009ced0421d385620c745e0e5a0f9a6";
    private const string DevUnlockSha256Hex = "6a0ed916c5787ccdce84bde0ad8b1cb66356936283fde48b6389e633ea531ec1";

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

        byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        byte[] actualHexBytes = Encoding.UTF8.GetBytes(Convert.ToHexString(hashBytes).ToLowerInvariant());

        if (CryptographicOperations.FixedTimeEquals(actualHexBytes, Encoding.UTF8.GetBytes(DevUnlockSha256Hex)))
        {
            unlockedChannel = AppChannel.Dev;
            SetChannel(AppChannel.Dev);
            return true;
        }

        if (CryptographicOperations.FixedTimeEquals(actualHexBytes, Encoding.UTF8.GetBytes(BetaUnlockSha256Hex)))
        {
            unlockedChannel = AppChannel.Beta;
            SetChannel(AppChannel.Beta);
            return true;
        }

        return false;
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
