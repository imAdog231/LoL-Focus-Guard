using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace LoLFocusGuard.Services;

public static class AutoLaunchService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupRunValueName = "LoLFocusGuard";
    private const string WatcherRunValueName = "LoLFocusGuardWatcher";
    private const string StartupTaskName = "LoL Focus Guard";
    private const string WatcherTaskName = "LoL Focus Guard Watcher";

    public static bool IsStartWithWindowsRegistered(bool isAdminMode)
    {
        return HasRegistryValue(StartupRunValueName) || HasScheduledTask(StartupTaskName);
    }

    public static bool IsAutoLaunchWithLolRegistered(bool isAdminMode)
    {
        return HasRegistryValue(WatcherRunValueName) || HasScheduledTask(WatcherTaskName);
    }

    public static bool ApplyStartWithWindows(bool enabled, bool isAdminMode, out string? error)
    {
        error = null;
        try
        {
            if (!enabled)
            {
                DeleteRegistryValue(StartupRunValueName);
                DeleteScheduledTask(StartupTaskName);
                return true;
            }

            string? exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath))
            {
                error = "Unable to resolve current executable path.";
                return false;
            }

            if (isAdminMode)
            {
                DeleteRegistryValue(StartupRunValueName);
                string args = $"/create /tn \"{StartupTaskName}\" /tr \"\\\"{exePath}\\\" --minimized\" /sc onlogon /rl highest /f";
                if (!RunSchtasks(args, out string? schErr))
                {
                    error = schErr ?? "schtasks /create failed.";
                    return false;
                }
            }
            else
            {
                DeleteScheduledTask(StartupTaskName);
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                    ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
                key?.SetValue(StartupRunValueName, $"\"{exePath}\" --minimized", RegistryValueKind.String);
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static bool ApplyAutoLaunchWithLol(bool enabled, bool isAdminMode, out string? error)
    {
        error = null;
        try
        {
            if (!enabled)
            {
                DeleteRegistryValue(WatcherRunValueName);
                DeleteScheduledTask(WatcherTaskName);
                return true;
            }

            string? exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath))
            {
                error = "Unable to resolve current executable path.";
                return false;
            }

            if (isAdminMode)
            {
                DeleteRegistryValue(WatcherRunValueName);
                string args = $"/create /tn \"{WatcherTaskName}\" /tr \"\\\"{exePath}\\\" --watch-lol\" /sc onlogon /rl highest /f";
                if (!RunSchtasks(args, out string? schErr))
                {
                    error = schErr ?? "schtasks /create failed.";
                    return false;
                }
            }
            else
            {
                DeleteScheduledTask(WatcherTaskName);
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                    ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
                key?.SetValue(WatcherRunValueName, $"\"{exePath}\" --watch-lol", RegistryValueKind.String);
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static bool HasRegistryValue(string valueName)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return key?.GetValue(valueName) != null;
        }
        catch
        {
            return false;
        }
    }

    private static bool HasScheduledTask(string taskName)
    {
        return RunSchtasks($"/query /tn \"{taskName}\"", out _);
    }

    private static void DeleteRegistryValue(string valueName)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            key?.DeleteValue(valueName, throwOnMissingValue: false);
        }
        catch
        {
            // Ignore registry cleanup errors
        }
    }

    private static void DeleteScheduledTask(string taskName)
    {
        RunSchtasks($"/delete /tn \"{taskName}\" /f", out _);
    }

    private static bool RunSchtasks(string arguments, out string? error)
    {
        error = null;
        try
        {
            using Process proc = new();
            proc.StartInfo = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            proc.Start();
            string stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit(5000);
            if (proc.ExitCode != 0 && !string.IsNullOrWhiteSpace(stderr))
            {
                error = stderr.Trim();
            }
            return proc.ExitCode == 0;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
