using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.Services;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    private static readonly HashSet<string> CodeFileExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".luau",
        ".lua",
        ".shader",
        ".post",
        ".material",
        ".inputmap",
        ".tileset",
        ".spriteanim",
        ".json",
        ".txt",
        ".md",
        ".toml",
        ".yaml",
        ".yml"
    };

    private readonly IExternalEditorLauncher externalEditorLauncher;
    private ExternalEditorOption selectedExternalEditor = ExternalEditorCatalog.Auto;

    public ObservableCollection<ExternalEditorOption> AvailableExternalEditors { get; }

    public ExternalEditorOption SelectedExternalEditor
    {
        get => selectedExternalEditor;
        set
        {
            if (value is null || !SetProperty(ref selectedExternalEditor, value))
            {
                return;
            }

            externalEditorLauncher.SaveEditorId(value.Id);
            LogInfo("External script editor set to " + value.DisplayName + ".");
        }
    }

    private void InitializeExternalEditors()
    {
        AvailableExternalEditors.Clear();
        foreach (ExternalEditorOption option in externalEditorLauncher.GetAvailableEditors())
        {
            AvailableExternalEditors.Add(option);
        }

        string savedId = externalEditorLauncher.LoadSavedEditorId();
        ExternalEditorOption? matched = AvailableExternalEditors.FirstOrDefault(
            option => string.Equals(option.Id, savedId, StringComparison.OrdinalIgnoreCase));
        selectedExternalEditor = matched ?? ExternalEditorCatalog.Auto;
        OnPropertyChanged(nameof(SelectedExternalEditor));
    }

    [RelayCommand]
    private void OpenAssetInEditor(AssetItem? asset)
    {
        if (asset is null)
        {
            return;
        }

        if (assetProjectRoot is null)
        {
            LogWarning("Could not open " + asset.Name + ": there is no project open.");
            return;
        }

        string fullPath = Path.GetFullPath(Path.Combine(assetProjectRoot, asset.Path));
        OpenFilePath(fullPath, asset.Kind);
    }

    [RelayCommand]
    private void RevealAssetPathInFinder(string? relativeOrFullPath)
    {
        string? targetPath = ResolveAssetSystemPath(relativeOrFullPath);
        if (targetPath is null)
        {
            LogWarning("Could not reveal in Finder: there is no project open.");
            return;
        }

        if (!File.Exists(targetPath) && !Directory.Exists(targetPath))
        {
            LogWarning("Could not reveal '" + Path.GetFileName(targetPath) + "': the path no longer exists.");
            return;
        }

        ExternalEditorLaunchResult result = externalEditorLauncher.RevealInFileManager(targetPath);
        if (!result.Succeeded)
        {
            LogWarning("Could not reveal in Finder: " + (result.ErrorMessage ?? "unknown error"));
        }
    }

    internal void OpenFilePath(string fullPath, AssetType? assetKind)
    {
        if (!File.Exists(fullPath))
        {
            LogWarning("Could not open " + Path.GetFileName(fullPath) + ": the file no longer exists.");
            return;
        }

        if (assetKind == AssetType.Scene ||
            string.Equals(Path.GetExtension(fullPath), ".scene", StringComparison.OrdinalIgnoreCase))
        {
            RequestOpenScenePath(fullPath);
            return;
        }

        string fileName = Path.GetFileName(fullPath);
        if (IsCodeOrTextFile(fullPath, assetKind))
        {
            if (assetProjectRoot is not null)
            {
                LuauWorkspaceConfigurator.EnsureWorkspaceConfigured(assetProjectRoot, Document, assetDatabase);
            }

            ExternalEditorLaunchResult codeResult = externalEditorLauncher.OpenCodeFile(
                fullPath,
                assetProjectRoot,
                SelectedExternalEditor.Id);
            if (codeResult.Succeeded)
            {
                LogInfo("Opened " + fileName + " in " + codeResult.LaunchedWith + ".");
            }
            else
            {
                LogWarning("Could not open " + fileName + ": " + (codeResult.ErrorMessage ?? "no IDE available."));
            }

            return;
        }

        ExternalEditorLaunchResult defaultResult = externalEditorLauncher.OpenWithSystemDefault(fullPath);
        if (defaultResult.Succeeded)
        {
            LogInfo("Opened " + fileName + " with " + defaultResult.LaunchedWith + ".");
        }
        else
        {
            LogWarning("Could not open " + fileName + ": " + (defaultResult.ErrorMessage ?? "open failed."));
        }
    }

    private string? ResolveAssetSystemPath(string? relativeOrFullPath)
    {
        if (string.IsNullOrWhiteSpace(relativeOrFullPath))
        {
            return assetProjectRoot is null ? null : Path.Combine(assetProjectRoot, "assets");
        }

        if (Path.IsPathRooted(relativeOrFullPath))
        {
            return Path.GetFullPath(relativeOrFullPath);
        }

        if (assetProjectRoot is null)
        {
            return null;
        }

        return Path.GetFullPath(Path.Combine(assetProjectRoot, relativeOrFullPath));
    }

    private static bool IsCodeOrTextFile(string fullPath, AssetType? assetKind)
    {
        if (assetKind is AssetType.Script or AssetType.Shader or AssetType.PostEffect or AssetType.Material)
        {
            return true;
        }

        string extension = Path.GetExtension(fullPath);
        return CodeFileExtensions.Contains(extension);
    }
}
