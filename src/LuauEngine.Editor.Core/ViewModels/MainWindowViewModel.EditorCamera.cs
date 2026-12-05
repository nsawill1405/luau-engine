using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    // goes up when the viewing camera moves or switches; kept apart from SceneVersion so it never dirties the scene
    [ObservableProperty]
    private int viewVersion;

    // false draws through the editor camera, true through the scene's first camera like the game would
    [ObservableProperty]
    private bool useSceneCamera;

    public EditorCamera EditorCamera { get; } = new();

    [RelayCommand]
    private void FrameSelection()
    {
        SceneObject? selectedObject = SelectedNode?.SceneObject;
        FramingSphere sphere;
        if (selectedObject is null)
        {
            sphere = SceneFraming.ForScene(Document);
        }
        else
        {
            sphere = SceneFraming.ForObject(Document, selectedObject);
        }

        EditorCamera.Frame(sphere.Center, sphere.Radius);
    }

    [RelayCommand]
    private void ToggleSceneCamera()
    {
        UseSceneCamera = !UseSceneCamera;
    }

    [RelayCommand]
    private void ResetEditorCamera()
    {
        EditorCamera.Reset();
    }

    partial void OnUseSceneCameraChanged(bool value)
    {
        AdvanceViewVersion();
    }

    private void OnEditorCameraChanged(object? sender, EventArgs e)
    {
        AdvanceViewVersion();
    }

    private void AdvanceViewVersion()
    {
        ViewVersion += 1;
    }
}
