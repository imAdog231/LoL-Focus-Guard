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
    Stable,
    Friend
}

public static class AppChannelService
{
    private const string FriendUnlockSha256Hex = "4db03a277cfb9ef4c68b4c9780470eee479abacb5fd01b8a2c2b3cb955998e87";

    private sealed class ChannelConfigFile
    {
        public string? Channel { get; set; }
        public string? ManifestUrl { get; set; }
        public List<string>? EnabledFeatures { get; set; }
    }

    private static readonly object SyncLock = new();
    private static bool _initialized;
    private static AppChannel _currentChannel = AppChannel.Stable;
    private static bool _hasDedicatedFriendPackage;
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

    public static string ChannelName => CurrentChannel == AppChannel.Friend ? "friend" : "stable";

    public static bool IsFriendChannel => CurrentChannel == AppChannel.Friend;

    public static bool HasDedicatedFriendPackage
    {
        get
        {
            EnsureInitialized();
            return _hasDedicatedFriendPackage;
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
        return IsFriendChannel ? $"v{clean}-friend" : $"v{clean}";
    }

    public static string GetSettingsFileName() =>
        HasDedicatedFriendPackage ? "settings.friend.json" : "settings.json";

    public static string GetDefaultFriendInstallDir() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LoL-Focus-Guard-Friend");

    public static void ApplyPersistedChannel(string? persistedChannel)
    {
        EnsureInitialized();
        if (_hasDedicatedFriendPackage || string.IsNullOrWhiteSpace(persistedChannel))
            return;

        SetChannel(ParseChannel(persistedChannel));
    }

    public static bool VerifyFriendUnlockCode(string? rawInput)
    {
        string normalized = (rawInput ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalized))
            return false;

        byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        string actualHex = Convert.ToHexString(hashBytes).ToLowerInvariant();

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(actualHex),
            Encoding.UTF8.GetBytes(FriendUnlockSha256Hex));
    }

    public static bool TryUnlockFriendChannel(string? rawInput)
    {
        if (!VerifyFriendUnlockCode(rawInput))
            return false;

        SetChannel(AppChannel.Friend);
        return true;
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

    public static void Reload(string? baseDirectoryOverride = null)
    {
        lock (SyncLock)
        {
            string baseDir = string.IsNullOrWhiteSpace(baseDirectoryOverride)
                ? AppContext.BaseDirectory
                : baseDirectoryOverride;

            AppChannel resolved = ReadAssemblyChannel();
            bool dedicated = resolved == AppChannel.Friend;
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
                        if (!string.IsNullOrWhiteSpace(cfg.Channel))
                        {
                            resolved = ParseChannel(cfg.Channel);
                            if (resolved == AppChannel.Friend)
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

            _currentChannel = resolved;
            _hasDedicatedFriendPackage = dedicated;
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
                if (string.Equals(attr.Key, "AppChannel", StringComparison.OrdinalIgnoreCase))
                {
                    return ParseChannel(attr.Value);
                }
            }
        }
        catch
        {
            // Default to stable
        }

        return AppChannel.Stable;
    }

    private static AppChannel ParseChannel(string? raw)
    {
        return string.Equals(raw?.Trim(), "friend", StringComparison.OrdinalIgnoreCase)
            ? AppChannel.Friend
            : AppChannel.Stable;
    }
}
