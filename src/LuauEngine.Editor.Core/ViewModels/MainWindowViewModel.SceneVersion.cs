using CommunityToolkit.Mvvm.ComponentModel;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    // goes up on every edit, undo, redo, new, open, save and asset refresh so views know to redraw the scene
    [ObservableProperty]
    private int sceneVersion;

    private void AdvanceSceneVersion()
    {
        SceneVersion += 1;
    }
}
