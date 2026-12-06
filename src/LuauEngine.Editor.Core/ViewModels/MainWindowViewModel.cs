using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.Services;
using LuauEngine.Audio;
using LuauEngine.Networking.Steam;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly EditorConsole console;
    private readonly ISceneFileDialog sceneFileDialog;
    private readonly List<AssetItem> allAssets;
    private AssetDatabase? assetDatabase;
    private string? assetProjectRoot;
    private string assetFilter = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGuiElementSelected))]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectionCommand))]
    [NotifyCanExecuteChangedFor(nameof(DuplicateSelectionCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveSelectedAsPrefabCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddScriptComponentCommand))]
    [NotifyCanExecuteChangedFor(nameof(SetSelectedGuiAnchorCommand))]
    private SceneNode? selectedNode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayButtonText))]
    [NotifyPropertyChangedFor(nameof(CanPause))]
    [NotifyPropertyChangedFor(nameof(ModeText))]
    [NotifyPropertyChangedFor(nameof(CanEditScene))]
    [NotifyPropertyChangedFor(nameof(IsTilemapSelected))]
    [NotifyPropertyChangedFor(nameof(CanOpenAddComponentPicker))]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand))]
    [NotifyCanExecuteChangedFor(nameof(RedoCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveSceneCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveSceneAsCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveComponentCommand))]
    [NotifyCanExecuteChangedFor(nameof(ToggleAddComponentPickerCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddComponentCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddScreenGuiCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddGuiElementCommand))]
    [NotifyCanExecuteChangedFor(nameof(SetSelectedGuiAnchorCommand))]
    [NotifyCanExecuteChangedFor(nameof(UnparentSelectionCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveSelectionUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveSelectionDownCommand))]
    [NotifyCanExecuteChangedFor(nameof(InviteSteamFriendsCommand))]
    private bool isPlaying;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PauseButtonText))]
    [NotifyPropertyChangedFor(nameof(ModeText))]
    private bool isPaused;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSelectTool))]
    [NotifyPropertyChangedFor(nameof(IsMoveTool))]
    [NotifyPropertyChangedFor(nameof(IsRotateTool))]
    [NotifyPropertyChangedFor(nameof(IsScaleTool))]
    private string activeTool = "Select";

    public bool IsSelectTool => ActiveTool == "Select";

    public bool IsMoveTool => ActiveTool == "Move";

    public bool IsRotateTool => ActiveTool == "Rotate";

    public bool IsScaleTool => ActiveTool == "Scale";

    [ObservableProperty]
    private string statusText = "Ready";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EntityCountText))]
    private int entityCount;

    public MainWindowViewModel(
        ISceneFileDialog sceneFileDialog,
        AudioOutput playAudioOutput = AudioOutput.Silent,
        Func<SteamPlatform>? steamPlatformFactory = null,
        IExternalEditorLauncher? externalEditorLauncher = null,
        bool loadSavedLayout = false,
        string? dockLayoutPath = null,
        bool loadEditorPreferences = false,
        string? editorPreferencesPath = null)
    {
        ArgumentNullException.ThrowIfNull(sceneFileDialog);

        this.sceneFileDialog = sceneFileDialog;
        this.playAudioOutput = playAudioOutput;
        this.steamPlatformFactory = steamPlatformFactory;
        this.externalEditorLauncher = externalEditorLauncher ?? new MacOsExternalEditorLauncher();
        InitialiseEditorPreferences(loadEditorPreferences, editorPreferencesPath);
        InitializeDockLayout(loadSavedLayout, dockLayoutPath);
        console = new EditorConsole();
        RootNodes = new ObservableCollection<SceneNode>();
        FilteredAssets = new ObservableCollection<AssetItem>();
        AvailableExternalEditors = new ObservableCollection<ExternalEditorOption>();
        allAssets = new List<AssetItem>();
        InitializeExternalEditors();
        Document = StarterSceneFactory.Create();
        history = new SceneHistory();
        history.Changed += OnHistoryChanged;
        EditorCamera.Changed += OnEditorCameraChanged;
        savedSceneJson = SceneSerializer.Serialize(Document);
        RebuildSceneNodes();
        UpdateFilteredAssets();
        console.Info("Editor shell initialized.");
    }

    public SceneDocument Document { get; private set; }

    public ObservableCollection<SceneNode> RootNodes { get; }

    public ObservableCollection<AssetItem> FilteredAssets { get; }

    public ObservableCollection<EditorConsoleEntry> ConsoleEntries => console.Entries;

    public string ProjectName => "Untitled Project";

    public string PlayButtonText => IsPlaying ? "Stop" : "Play";

    public string PauseButtonText => IsPaused ? "Resume" : "Pause";

    public bool CanPause => IsPlaying;

    public string ModeText
    {
        get
        {
            if (!IsPlaying)
            {
                return "Edit mode";
            }

            if (IsPaused)
            {
                return "Paused";
            }

            return "Play mode";
        }
    }

    public string EntityCountText => EntityCount == 1 ? "1 entity" : EntityCount + " entities";

    public string AssetFilter
    {
        get => assetFilter;
        set
        {
            if (SetProperty(ref assetFilter, value))
            {
                UpdateFilteredAssets();
            }
        }
    }

    [RelayCommand]
    private void TogglePlay()
    {
        if (!IsPlaying)
        {
            TryStartPlay();
            return;
        }

        StopPlay();
    }

    [RelayCommand]
    private void TogglePause()
    {
        if (!IsPlaying)
        {
            return;
        }

        IsPaused = !IsPaused;
        StatusText = IsPaused ? "Scene paused" : "Running scene";
        console.Info(IsPaused ? "Scene paused." : "Scene resumed.");
    }

    [RelayCommand]
    private void SetTool(string tool)
    {
        ActiveTool = tool;
        StatusText = tool + " tool active";
    }

    [RelayCommand]
    private void ImportAsset()
    {
        LogWarning("Asset importing is not implemented yet.");
    }

    [RelayCommand]
    private void ClearConsole()
    {
        console.Clear();
    }

    internal void LogInfo(string message)
    {
        console.Info(message);
    }

    internal void LogWarning(string message)
    {
        console.Warning(message);
    }

    internal void LogError(string message)
    {
        console.Error(message);
    }
}
