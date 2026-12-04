using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.Services;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly EditorConsole console;
    private readonly List<AssetItem> allAssets;
    private string assetFilter = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectionCommand))]
    [NotifyCanExecuteChangedFor(nameof(DuplicateSelectionCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddScriptComponentCommand))]
    private SceneNode? selectedNode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayButtonText))]
    [NotifyPropertyChangedFor(nameof(CanPause))]
    [NotifyPropertyChangedFor(nameof(ModeText))]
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
    private bool isNewSceneConfirmationVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EntityCountText))]
    private int entityCount;

    public MainWindowViewModel()
    {
        console = new EditorConsole();
        RootNodes = new ObservableCollection<SceneNode>();
        FilteredAssets = new ObservableCollection<AssetItem>();
        allAssets = CreateStarterAssets();
        CreateStarterScene();
        SelectedNode = RootNodes[0];
        RefreshEntityCount();
        UpdateFilteredAssets();
        console.Info("Editor shell initialized.");
    }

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
        IsPlaying = !IsPlaying;

        if (IsPlaying)
        {
            StatusText = "Running scene";
            console.Info("Entered play mode.");
            return;
        }

        IsPaused = false;
        StatusText = "Ready";
        console.Info("Returned to edit mode.");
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
    private void NewScene()
    {
        IsNewSceneConfirmationVisible = true;
    }

    [RelayCommand]
    private void ConfirmNewScene()
    {
        IsNewSceneConfirmationVisible = false;
        RootNodes.Clear();
        CreateStarterScene();
        SelectedNode = RootNodes[0];
        RefreshEntityCount();
        LogWarning("Started a new placeholder scene. Scene saving is not implemented yet.");
    }

    [RelayCommand]
    private void CancelNewScene()
    {
        IsNewSceneConfirmationVisible = false;
    }

    [RelayCommand]
    private void SaveScene()
    {
        LogWarning("Scene saving is not implemented yet.");
    }

    [RelayCommand]
    private void OpenScene()
    {
        LogWarning("Scene loading is not implemented yet.");
    }

    [RelayCommand]
    private void Undo()
    {
        LogWarning("Undo is not implemented yet.");
    }

    [RelayCommand]
    private void Redo()
    {
        LogWarning("Redo is not implemented yet.");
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
}
