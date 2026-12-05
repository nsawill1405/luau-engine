using System.ComponentModel;
using System.Diagnostics;

namespace LuauEngine.Editor.Core.Services;

internal static class MacOsEditorDiscovery
{
    private const int ProcessListTimeoutMilliseconds = 1500;

    public static void SanitizeChildEnvironment(ProcessStartInfo startInfo)
    {
        // when the editor starts from an Electron IDE terminal/host, ELECTRON_RUN_AS_NODE=1 and
        // VSCODE_* vars cause launched Electron IDEs (VS Code, Cursor, Devin) to exit silently
        List<string> keysToRemove = new();
        foreach (string key in startInfo.Environment.Keys)
        {
            bool isElectron = key.StartsWith("ELECTRON_", StringComparison.OrdinalIgnoreCase);
            bool isVsCode = key.StartsWith("VSCODE_", StringComparison.OrdinalIgnoreCase);
            if (isElectron || isVsCode)
            {
                keysToRemove.Add(key);
            }
        }

        foreach (string key in keysToRemove)
        {
            startInfo.Environment.Remove(key);
        }
    }

    public static List<ExternalEditorOption> OrderAutoCandidates()
    {
        HashSet<string> runningPaths = ReadRunningProcessPaths();
        List<ExternalEditorOption> running = new();
        List<ExternalEditorOption> withCli = new();
        List<ExternalEditorOption> installed = new();

        foreach (ExternalEditorOption editor in ExternalEditorCatalog.KnownCodeEditors)
        {
            if (!IsEditorInstalled(editor))
            {
                continue;
            }

            if (IsEditorRunning(editor, runningPaths))
            {
                running.Add(editor);
            }
            else if (editor.CliCommand is not null && IsCommandOnPath(editor.CliCommand))
            {
                withCli.Add(editor);
            }
            else
            {
                installed.Add(editor);
            }
        }

        List<ExternalEditorOption> ordered = new(running.Count + withCli.Count + installed.Count);
        ordered.AddRange(running);
        ordered.AddRange(withCli);
        ordered.AddRange(installed);
        return ordered;
    }

    public static bool IsEditorInstalled(ExternalEditorOption option)
    {
        if (option.MacAppName is not null && FindMacAppBundlePath(option.MacAppName) is not null)
        {
            return true;
        }

        return option.CliCommand is not null && IsCommandOnPath(option.CliCommand);
    }

    public static string? FindCliExecutablePath(ExternalEditorOption option)
    {
        if (option.MacAppName is not null && option.BundledCliRelativePath is not null)
        {
            string? bundle = FindMacAppBundlePath(option.MacAppName);
            if (bundle is not null)
            {
                string bundledCli = Path.Combine(bundle, option.BundledCliRelativePath);
                if (File.Exists(bundledCli))
                {
                    return bundledCli;
                }
            }
        }

        if (option.CliCommand is not null)
        {
            return FindCommandOnPath(option.CliCommand);
        }

        return null;
    }

    public static string? FindMacAppBundlePath(string appName)
    {
        string bundleName = appName.EndsWith(".app", StringComparison.OrdinalIgnoreCase)
            ? appName
            : appName + ".app";
        string systemPath = Path.Combine("/Applications", bundleName);
        if (Directory.Exists(systemPath))
        {
            return systemPath;
        }

        string homeDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(homeDirectory))
        {
            string userPath = Path.Combine(homeDirectory, "Applications", bundleName);
            if (Directory.Exists(userPath))
            {
                return userPath;
            }
        }

        return null;
    }

    public static ExternalEditorOption? MatchEditorOption(string value)
    {
        string trimmed = value.Trim();
        foreach (ExternalEditorOption option in ExternalEditorCatalog.KnownCodeEditors)
        {
            bool matchesId = string.Equals(option.Id, trimmed, StringComparison.OrdinalIgnoreCase);
            bool matchesName = string.Equals(option.DisplayName, trimmed, StringComparison.OrdinalIgnoreCase);
            bool matchesApp = option.MacAppName is not null &&
                string.Equals(option.MacAppName, trimmed, StringComparison.OrdinalIgnoreCase);
            bool matchesCli = option.CliCommand is not null &&
                string.Equals(option.CliCommand, trimmed, StringComparison.OrdinalIgnoreCase);
            if (matchesId || matchesName || matchesApp || matchesCli)
            {
                return option;
            }
        }

        return null;
    }

    public static string? ReadConfiguredEditorCommand()
    {
        string[] envNames = ["LUAU_ENGINE_EDITOR", "VISUAL", "EDITOR"];
        foreach (string envName in envNames)
        {
            string? value = Environment.GetEnvironmentVariable(envName);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private static bool IsCommandOnPath(string command)
    {
        return FindCommandOnPath(command) is not null;
    }

    private static string? FindCommandOnPath(string command)
    {
        string? pathValue = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathValue))
        {
            return null;
        }

        foreach (string directory in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = Path.Combine(directory, command);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static HashSet<string> ReadRunningProcessPaths()
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        ProcessStartInfo startInfo = new()
        {
            FileName = "/bin/ps",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("-eo");
        startInfo.ArgumentList.Add("comm=");

        try
        {
            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return names;
            }

            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(ProcessListTimeoutMilliseconds);
            foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                names.Add(line.Trim());
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or IOException)
        {
            return names;
        }

        return names;
    }

    private static bool IsEditorRunning(ExternalEditorOption editor, HashSet<string> runningProcessPaths)
    {
        if (editor.MacAppName is null)
        {
            return false;
        }

        string bundleMarker = "/" + editor.MacAppName + ".app/";
        foreach (string processPath in runningProcessPaths)
        {
            if (processPath.Contains(bundleMarker, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
