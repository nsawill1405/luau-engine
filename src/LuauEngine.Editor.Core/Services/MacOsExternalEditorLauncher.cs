using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace LuauEngine.Editor.Core.Services;

public sealed class MacOsExternalEditorLauncher : IExternalEditorLauncher
{
    private const int OpenExitTimeoutMilliseconds = 5000;
    private const string OpenCommand = "/usr/bin/open";

    private readonly string settingsFilePath;

    public MacOsExternalEditorLauncher(string? settingsFilePath = null)
    {
        this.settingsFilePath = settingsFilePath ?? DefaultSettingsPath();
    }

    public ExternalEditorLaunchResult OpenCodeFile(string fullPath, string? projectRoot, string preferredEditorId)
    {
        if (string.Equals(preferredEditorId, ExternalEditorCatalog.SystemDefaultId, StringComparison.OrdinalIgnoreCase))
        {
            return OpenWithTextOrSystemDefault(fullPath);
        }

        ExternalEditorOption? explicitChoice = ExternalEditorCatalog.FindById(preferredEditorId);
        if (explicitChoice is not null && explicitChoice.Id != ExternalEditorCatalog.AutoId)
        {
            return TryOpenInOption(explicitChoice, fullPath);
        }

        ExternalEditorLaunchResult? envResult = TryOpenFromEnvironment(fullPath);
        if (envResult is not null && envResult.Succeeded)
        {
            return envResult;
        }

        List<ExternalEditorOption> candidates = MacOsEditorDiscovery.OrderAutoCandidates();
        string? lastError = envResult?.ErrorMessage;
        foreach (ExternalEditorOption candidate in candidates)
        {
            ExternalEditorLaunchResult result = TryOpenInOption(candidate, fullPath);
            if (result.Succeeded)
            {
                return result;
            }

            lastError = result.ErrorMessage;
        }

        ExternalEditorLaunchResult fallback = OpenWithTextOrSystemDefault(fullPath);
        if (fallback.Succeeded)
        {
            return fallback;
        }

        return new ExternalEditorLaunchResult(
            false,
            "System Default",
            fallback.ErrorMessage ?? lastError ?? "No editor could open the file.");
    }

    public ExternalEditorLaunchResult OpenWithSystemDefault(string fullPath)
    {
        return RunOpen([fullPath], "default application");
    }

    public ExternalEditorLaunchResult RevealInFileManager(string fullPath)
    {
        return RunOpen(["-R", fullPath], "Finder");
    }

    public IReadOnlyList<ExternalEditorOption> GetAvailableEditors()
    {
        List<ExternalEditorOption> options = [ExternalEditorCatalog.Auto];
        foreach (ExternalEditorOption editor in ExternalEditorCatalog.KnownCodeEditors)
        {
            if (MacOsEditorDiscovery.IsEditorInstalled(editor))
            {
                options.Add(editor);
            }
        }

        options.Add(ExternalEditorCatalog.SystemDefault);
        return options;
    }

    public string LoadSavedEditorId()
    {
        if (!File.Exists(settingsFilePath))
        {
            return ExternalEditorCatalog.AutoId;
        }

        try
        {
            string json = File.ReadAllText(settingsFilePath);
            EditorSettings? settings = JsonSerializer.Deserialize<EditorSettings>(json);
            string? savedId = settings?.ExternalEditor;
            if (ExternalEditorCatalog.FindById(savedId) is not null)
            {
                return savedId!;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return ExternalEditorCatalog.AutoId;
        }

        return ExternalEditorCatalog.AutoId;
    }

    public void SaveEditorId(string editorId)
    {
        try
        {
            string? directory = Path.GetDirectoryName(settingsFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            EditorSettings settings = new() { ExternalEditor = editorId };
            string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(settingsFilePath, json);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // non-fatal: preference still stays active in memory for the current session
        }
    }

    private ExternalEditorLaunchResult OpenWithTextOrSystemDefault(string fullPath)
    {
        ExternalEditorLaunchResult textResult = RunOpen(["-t", fullPath], "default text editor");
        if (textResult.Succeeded)
        {
            return textResult;
        }

        return OpenWithSystemDefault(fullPath);
    }

    private ExternalEditorLaunchResult? TryOpenFromEnvironment(string fullPath)
    {
        string? configured = MacOsEditorDiscovery.ReadConfiguredEditorCommand();
        if (string.IsNullOrWhiteSpace(configured))
        {
            return null;
        }

        ExternalEditorOption? matched = MacOsEditorDiscovery.MatchEditorOption(configured);
        if (matched is not null)
        {
            return TryOpenInOption(matched, fullPath);
        }

        if (configured.EndsWith(".app", StringComparison.OrdinalIgnoreCase) || Directory.Exists(configured))
        {
            return RunOpen(["-a", configured, fullPath], Path.GetFileNameWithoutExtension(configured));
        }

        return RunDirectCommand(configured, fullPath);
    }

    private ExternalEditorLaunchResult TryOpenInOption(ExternalEditorOption option, string fullPath)
    {
        if (option.MacAppName is not null)
        {
            string? appBundle = MacOsEditorDiscovery.FindMacAppBundlePath(option.MacAppName);
            string targetApp = appBundle ?? option.MacAppName;
            ExternalEditorLaunchResult appResult = RunOpen(["-a", targetApp, fullPath], option.DisplayName);
            if (appResult.Succeeded || option.CliCommand is null)
            {
                return appResult;
            }
        }

        if (option.CliCommand is not null)
        {
            return RunDirectCommand(option.CliCommand, fullPath, option.DisplayName);
        }

        return new ExternalEditorLaunchResult(
            false,
            option.DisplayName,
            option.DisplayName + " is not installed.");
    }

    private static ExternalEditorLaunchResult RunOpen(IReadOnlyList<string> arguments, string label)
    {
        ProcessStartInfo startInfo = new()
        {
            FileName = File.Exists(OpenCommand) ? OpenCommand : "open",
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true
        };

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return new ExternalEditorLaunchResult(false, label, "Could not start macOS open.");
            }

            string stderr = process.StandardError.ReadToEnd().Trim();
            bool exited = process.WaitForExit(OpenExitTimeoutMilliseconds);
            if (exited && process.ExitCode != 0)
            {
                string message = string.IsNullOrWhiteSpace(stderr)
                    ? "open exited with code " + process.ExitCode + "."
                    : stderr;
                return new ExternalEditorLaunchResult(false, label, message);
            }

            return new ExternalEditorLaunchResult(true, label);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or IOException)
        {
            return new ExternalEditorLaunchResult(false, label, exception.Message);
        }
    }

    private static ExternalEditorLaunchResult RunDirectCommand(
        string command,
        string fullPath,
        string? displayLabel = null)
    {
        string label = displayLabel ?? command;
        ProcessStartInfo startInfo = new()
        {
            FileName = command,
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add(fullPath);

        try
        {
            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return new ExternalEditorLaunchResult(false, label, "Could not start " + command + ".");
            }

            return new ExternalEditorLaunchResult(true, label);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or IOException)
        {
            return new ExternalEditorLaunchResult(false, label, exception.Message);
        }
    }

    private static string DefaultSettingsPath()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, ".config", "luau-engine", "editor-settings.json");
    }

    private sealed class EditorSettings
    {
        public string? ExternalEditor { get; set; }
    }
}
