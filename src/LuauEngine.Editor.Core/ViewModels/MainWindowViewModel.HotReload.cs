using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.Services;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    private AssetHotReloader? hotReloader;
    private readonly SynchronizationContext? uiContext = SynchronizationContext.Current;
    private int renderCacheGeneration;

    public int RenderCacheGeneration
    {
        get => renderCacheGeneration;
        private set => SetProperty(ref renderCacheGeneration, value);
    }

    public MaterialAssetEditorViewModel? SelectedMaterialEditor { get; private set; }

    public bool HasSelectedMaterialEditor => SelectedMaterialEditor is not null;

    public InputMapAssetEditorViewModel? SelectedInputMapEditor { get; private set; }

    public bool HasSelectedInputMapEditor => SelectedInputMapEditor is not null;

    public SpriteAnimationAssetEditorViewModel? SelectedSpriteAnimationEditor { get; private set; }

    public bool HasSelectedSpriteAnimationEditor => SelectedSpriteAnimationEditor is not null;

    public void HandleExternalAssetsChanged(IReadOnlyList<string> changedRelativePaths)
    {
        if (assetDatabase is null || changedRelativePaths.Count == 0)
        {
            return;
        }

        RefreshAssetDatabase(logResults: false);
        RenderCacheGeneration++;
        bool scriptsChanged = false;
        foreach (string relativePath in changedRelativePaths)
        {
            string extension = Path.GetExtension(relativePath);
            if (extension.Equals(".luau", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".prefab", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".wav", StringComparison.OrdinalIgnoreCase))
            {
                scriptsChanged = true;
            }

            if (extension.Equals(".luau", StringComparison.OrdinalIgnoreCase) && playSession is not null)
            {
                ReloadScriptAsset("assets/" + relativePath.Replace('\\', '/'));
            }

            if (extension.Equals(".inputmap", StringComparison.OrdinalIgnoreCase) && playSession is not null)
            {
                try
                {
                    playSession.ReloadInputMap();
                    LogInfo("Reloaded input map.");
                }
                catch (Exception exception) when (exception is InvalidOperationException or IOException)
                {
                    LogWarning("Input map reload failed: " + exception.Message);
                }
            }
        }

        if (scriptsChanged)
        {
            RebuildComponentEditors();
        }

        int count = changedRelativePaths.Count;
        LogInfo("Reloaded " + count + " changed asset" + (count == 1 ? "." : "s."));
    }

    private void ReloadScriptAsset(string normalizedRelativePath)
    {
        if (assetDatabase is null || playSession?.Scripts is null)
        {
            return;
        }

        if (!assetDatabase.TryGetId(normalizedRelativePath, out AssetId scriptId))
        {
            return;
        }

        playSession.Scripts.ReloadScript(scriptId);
    }

    private void StartHotReloader(string projectRoot)
    {
        StopHotReloader();
        string assetsRoot = Path.Combine(projectRoot, "assets");
        if (!HotReloadEnabled || !Directory.Exists(assetsRoot))
        {
            return;
        }

        hotReloader = new AssetHotReloader(assetsRoot);
        hotReloader.AssetsChanged += OnHotReloadAssetsChanged;
    }

    private void StopHotReloader()
    {
        if (hotReloader is null)
        {
            return;
        }

        hotReloader.AssetsChanged -= OnHotReloadAssetsChanged;
        hotReloader.Dispose();
        hotReloader = null;
    }

    private void OnHotReloadAssetsChanged(IReadOnlyList<string> changedPaths)
    {
        // the watcher fires on a threadpool thread; marshal onto the ui thread when one exists
        if (uiContext is null || SynchronizationContext.Current == uiContext)
        {
            HandleExternalAssetsChanged(changedPaths);
            return;
        }

        uiContext.Post(_ => HandleExternalAssetsChanged(changedPaths), null);
    }

    private void UpdateSelectedMaterialEditor()
    {
        MaterialAssetEditorViewModel? materialEditor = null;
        InputMapAssetEditorViewModel? inputMapEditor = null;
        SpriteAnimationAssetEditorViewModel? spriteAnimationEditor = null;
        AssetBrowserEntry? entry = SelectedAssetEntry;
        if (entry is not null && assetProjectRoot is not null && File.Exists(entry.FullPath))
        {
            Action onSaved = () =>
            {
                RefreshAssetDatabase(logResults: false);
                RenderCacheGeneration++;
            };
            if (entry.Kind == AssetEntryKind.Material)
            {
                materialEditor = MaterialAssetEditorViewModel.Load(entry.FullPath, entry.RelativePath, onSaved);
            }
            else if (entry.Kind == AssetEntryKind.InputMap)
            {
                inputMapEditor = InputMapAssetEditorViewModel.Load(entry.FullPath, entry.RelativePath, onSaved);
            }
            else if (entry.Kind == AssetEntryKind.SpriteAnimation)
            {
                spriteAnimationEditor = SpriteAnimationAssetEditorViewModel.Load(
                    entry.FullPath,
                    entry.RelativePath,
                    onSaved);
            }
        }

        SelectedMaterialEditor = materialEditor;
        SelectedInputMapEditor = inputMapEditor;
        SelectedSpriteAnimationEditor = spriteAnimationEditor;
        OnPropertyChanged(nameof(SelectedMaterialEditor));
        OnPropertyChanged(nameof(HasSelectedMaterialEditor));
        OnPropertyChanged(nameof(SelectedInputMapEditor));
        OnPropertyChanged(nameof(HasSelectedInputMapEditor));
        OnPropertyChanged(nameof(SelectedSpriteAnimationEditor));
        OnPropertyChanged(nameof(HasSelectedSpriteAnimationEditor));
    }
}
