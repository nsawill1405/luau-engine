using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.Services;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    private const string UntitledSceneName = "Untitled";
    private const string SceneFileExtension = ".scene";
    private const string WindowTitlePrefix = "Luau Engine Editor — ";
    private const string DirtyMarker = " •";

    private string? scenePath;
    private string? pendingScenePath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    [NotifyPropertyChangedFor(nameof(SceneFileStatusText))]
    private bool isDirty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    [NotifyPropertyChangedFor(nameof(SceneFileStatusText))]
    private string sceneFileName = UntitledSceneName;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDiscardConfirmationVisible))]
    [NotifyPropertyChangedFor(nameof(DiscardButtonText))]
    private PendingSceneAction pendingSceneAction = PendingSceneAction.None;

    public bool IsDiscardConfirmationVisible => PendingSceneAction != PendingSceneAction.None;

    public string SceneFileStatusText => SceneFileName + DirtySuffix;

    public string WindowTitle => WindowTitlePrefix + SceneFileName + DirtySuffix;

    private string DirtySuffix => IsDirty ? DirtyMarker : string.Empty;

    [RelayCommand]
    private void NewScene()
    {
        if (IsDirty)
        {
            PendingSceneAction = PendingSceneAction.NewScene;
            return;
        }

        StartNewScene();
    }

    [RelayCommand]
    private async Task OpenSceneAsync()
    {
        if (IsDirty)
        {
            PendingSceneAction = PendingSceneAction.OpenScene;
            return;
        }

        await PickAndOpenSceneAsync();
    }

    [RelayCommand]
    private async Task ConfirmDiscardAsync()
    {
        PendingSceneAction confirmedAction = PendingSceneAction;
        string? targetScenePath = pendingScenePath;
        PendingSceneAction = PendingSceneAction.None;
        pendingScenePath = null;

        if (confirmedAction == PendingSceneAction.NewScene)
        {
            StartNewScene();
            return;
        }

        if (confirmedAction == PendingSceneAction.OpenScene)
        {
            await PickAndOpenSceneAsync();
            return;
        }

        if (confirmedAction == PendingSceneAction.OpenSpecificScene)
        {
            if (!string.IsNullOrWhiteSpace(targetScenePath))
            {
                OpenScenePath(targetScenePath);
            }

            return;
        }

        if (confirmedAction == PendingSceneAction.CloseWindow)
        {
            ConfirmClose();
        }
    }

    [RelayCommand]
    private void CancelDiscard()
    {
        PendingSceneAction = PendingSceneAction.None;
        pendingScenePath = null;
    }

    public void RequestOpenScenePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (IsDirty)
        {
            pendingScenePath = path;
            PendingSceneAction = PendingSceneAction.OpenSpecificScene;
            return;
        }

        OpenScenePath(path);
    }

    [RelayCommand(CanExecute = nameof(CanEditScene))]
    private async Task SaveSceneAsync()
    {
        if (scenePath is null)
        {
            await SaveSceneAsAsync();
            return;
        }

        WriteScene(scenePath);
    }

    [RelayCommand(CanExecute = nameof(CanEditScene))]
    private async Task SaveSceneAsAsync()
    {
        string suggestedName = SceneFileName;
        if (scenePath is null)
        {
            suggestedName = UntitledSceneName + SceneFileExtension;
        }

        string? path = await sceneFileDialog.PickSavePathAsync(suggestedName);
        if (path is null)
        {
            return;
        }

        WriteScene(path);
    }

    private void StartNewScene()
    {
        StopPlay();
        Document = StarterSceneFactory.Create();
        RebuildSceneNodes();
        SetScenePath(null);
        ResetHistory();
        LogInfo("Started a new scene.");
    }

    private async Task PickAndOpenSceneAsync()
    {
        string? path = await sceneFileDialog.PickOpenPathAsync();
        if (path is null)
        {
            return;
        }

        OpenScenePath(path);
    }

    // opens a scene file directly; a broken file logs an error and leaves the open scene alone
    public void OpenScenePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        SceneDocument? loadedDocument = TryReadScene(path);
        if (loadedDocument is null)
        {
            return;
        }

        StopPlay();

        string loadedJson = SceneSerializer.Serialize(loadedDocument);
        int addedTransformCount = AddMissingTransforms(loadedDocument);
        Document = loadedDocument;
        RebuildSceneNodes();
        SetScenePath(path);
        ResetHistory(loadedJson);
        LogInfo("Opened scene '" + path + "'.");
        if (addedTransformCount > 0)
        {
            LogInfo("Added a default Transform to " + addedTransformCount + " object(s) that had none.");
        }
    }

    private SceneDocument? TryReadScene(string path)
    {
        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                LogError("Could not open scene '" + path + "': the file is empty.");
                return null;
            }

            return SceneSerializer.Deserialize(json);
        }
        catch (SceneSerializationException exception)
        {
            LogError("Could not open scene '" + path + "': " + exception.Message);
        }
        catch (IOException exception)
        {
            LogError("Could not open scene '" + path + "': " + exception.Message);
        }
        catch (UnauthorizedAccessException exception)
        {
            LogError("Could not open scene '" + path + "': " + exception.Message);
        }

        return null;
    }

    private void WriteScene(string path)
    {
        string json = SceneSerializer.Serialize(Document);
        try
        {
            File.WriteAllText(path, json);
        }
        catch (IOException exception)
        {
            LogError("Could not save scene '" + path + "': " + exception.Message);
            return;
        }
        catch (UnauthorizedAccessException exception)
        {
            LogError("Could not save scene '" + path + "': " + exception.Message);
            return;
        }

        SetScenePath(path);
        MarkSaved(json);
        LogInfo("Saved scene '" + path + "'.");
    }

    private void SetScenePath(string? path)
    {
        scenePath = path;
        if (path is null)
        {
            SceneFileName = UntitledSceneName;
            return;
        }

        SceneFileName = Path.GetFileName(path);
        UpdateAssetProjectFromScenePath(path);
    }

    private static int AddMissingTransforms(SceneDocument document)
    {
        int addedCount = 0;
        foreach (SceneObject sceneObject in document.Objects)
        {
            if (sceneObject.GetComponent<TransformComponent>() is null)
            {
                sceneObject.AddComponent(new TransformComponent());
                addedCount += 1;
            }
        }

        return addedCount;
    }
}
