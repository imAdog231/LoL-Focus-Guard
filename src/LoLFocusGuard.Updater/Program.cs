using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Threading;

namespace LoLFocusGuard.Updater;

internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            Dictionary<string, string?> parsed = ParseArgs(args);

            string? sourceDir = parsed.GetValueOrDefault("source");
            string? targetDir = parsed.GetValueOrDefault("target");
            string? exeName = parsed.GetValueOrDefault("exe");
            string? zipPath = parsed.GetValueOrDefault("zip");
            bool noLaunch = parsed.ContainsKey("no-launch");

            int? parentPid = null;
            if (parsed.TryGetValue("pid", out string? pidRaw) && int.TryParse(pidRaw, out int pidValue) && pidValue > 0)
            {
                parentPid = pidValue;
            }

            if (string.IsNullOrWhiteSpace(targetDir) ||
                (string.IsNullOrWhiteSpace(zipPath) && string.IsNullOrWhiteSpace(sourceDir)))
            {
                return 2;
            }

            string fullTarget = Path.GetFullPath(targetDir)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (IsProtectedSystemDirectory(fullTarget))
            {
                return 5;
            }

            bool hasZip = !string.IsNullOrWhiteSpace(zipPath);
            string? fullZip = hasZip ? Path.GetFullPath(zipPath!) : null;
            string? fullSource = !string.IsNullOrWhiteSpace(sourceDir)
                ? Path.GetFullPath(sourceDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                : null;

            if (hasZip)
            {
                if (!File.Exists(fullZip!))
                {
                    return 3;
                }
            }
            else if (!Directory.Exists(fullSource!))
            {
                return 3;
            }
            else if (string.Equals(fullSource, fullTarget, StringComparison.OrdinalIgnoreCase))
            {
                return 4;
            }

            if (parentPid.HasValue)
            {
                WaitForParentExit(parentPid.Value);
            }

            Directory.CreateDirectory(fullTarget);

            if (hasZip)
            {
                ExtractZipWithRetry(fullZip!, fullTarget);
            }
            else
            {
                CopyDirectoryRecursive(fullSource!, fullTarget);
            }

            CleanupTempArtifacts(fullZip, fullSource);

            if (!noLaunch && !string.IsNullOrWhiteSpace(exeName))
            {
                string safeExeName = Path.GetFileName(exeName);
                string exePath = Path.Combine(fullTarget, safeExeName);
                if (File.Exists(exePath))
                {
                    Process.Start(new ProcessStartInfo(exePath)
                    {
                        UseShellExecute = true,
                        WorkingDirectory = fullTarget
                    });
                }
            }

            return 0;
        }
        catch
        {
            return 1;
        }
    }

    private static Dictionary<string, string?> ParseArgs(string[] args)
    {
        var map = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal))
                continue;

            string key = arg[2..];
            if (string.Equals(key, "no-launch", StringComparison.OrdinalIgnoreCase))
            {
                map[key] = "true";
                continue;
            }

            if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                map[key] = args[++i];
            }
            else
            {
                map[key] = null;
            }
        }
        return map;
    }

    internal static bool IsProtectedSystemDirectory(string fullPath)
    {
        string normalized = Path.GetFullPath(fullPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        Environment.SpecialFolder[] protectedFolders =
        {
            Environment.SpecialFolder.Windows,
            Environment.SpecialFolder.System,
            Environment.SpecialFolder.SystemX86,
            Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.ProgramFilesX86
        };

        foreach (Environment.SpecialFolder folder in protectedFolders)
        {
            string baseDir = Environment.GetFolderPath(folder);
            if (string.IsNullOrWhiteSpace(baseDir)) continue;

            string normBase = Path.GetFullPath(baseDir)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (string.Equals(normalized, normBase, StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith(normBase + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static void WaitForParentExit(int pid)
    {
        try
        {
            using Process proc = Process.GetProcessById(pid);
            if (!proc.HasExited)
            {
                proc.WaitForExit(15000);
            }
        }
        catch
        {
            // Process already exited
        }

        Thread.Sleep(300);
    }

    private static void ExtractZipWithRetry(string zipPath, string targetDir)
    {
        string fullTargetRoot = Path.GetFullPath(targetDir)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

        using ZipArchive archive = ZipFile.OpenRead(zipPath);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
                continue;

            string destFile = Path.GetFullPath(Path.Combine(targetDir, entry.FullName));
            if (!destFile.StartsWith(fullTargetRoot, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Blocked unsafe archive entry path: {entry.FullName}");
            }

            string? parent = Path.GetDirectoryName(destFile);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            const int maxAttempts = 6;
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    entry.ExtractToFile(destFile, overwrite: true);
                    break;
                }
                catch (IOException) when (attempt < maxAttempts)
                {
                    Thread.Sleep(400);
                }
                catch (UnauthorizedAccessException) when (attempt < maxAttempts)
                {
                    Thread.Sleep(400);
                }
            }
        }
    }

    private static void CopyDirectoryRecursive(string sourceDir, string targetDir)
    {
        foreach (string dirPath in Directory.GetDirectories(sourceDir, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(sourceDir, dirPath);
            Directory.CreateDirectory(Path.Combine(targetDir, rel));
        }

        foreach (string filePath in Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(sourceDir, filePath);
            string destFile = Path.Combine(targetDir, rel);
            string? destParent = Path.GetDirectoryName(destFile);
            if (!string.IsNullOrEmpty(destParent))
            {
                Directory.CreateDirectory(destParent);
            }

            CopyFileWithRetry(filePath, destFile);
        }
    }

    private static void CopyFileWithRetry(string sourceFile, string destFile)
    {
        const int maxAttempts = 6;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                File.Copy(sourceFile, destFile, overwrite: true);
                return;
            }
            catch (IOException) when (attempt < maxAttempts)
            {
                Thread.Sleep(400);
            }
            catch (UnauthorizedAccessException) when (attempt < maxAttempts)
            {
                Thread.Sleep(400);
            }
        }
    }

    private static void CleanupTempArtifacts(string? zipPath, string? stagedSource)
    {
        string tempRoot = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (!string.IsNullOrWhiteSpace(zipPath))
        {
            try
            {
                string fullZip = Path.GetFullPath(zipPath);
                if (fullZip.StartsWith(tempRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(fullZip))
                {
                    File.Delete(fullZip);
                }
            }
            catch
            {
                // Ignore cleanup failure
            }
        }

        if (!string.IsNullOrWhiteSpace(stagedSource))
        {
            try
            {
                if (stagedSource.StartsWith(tempRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                    Directory.Exists(stagedSource))
                {
                    Directory.Delete(stagedSource, recursive: true);
                }
            }
            catch
            {
                // Ignore cleanup failure
            }
        }
    }
}
