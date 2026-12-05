using Avalonia.Threading;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Headless;
using LuauEngine.Editor.Views;

namespace LuauEngine.Editor.Tests;

internal static class HeadlessEditorWindow
{
    public static MainWindow Show(MainWindowViewModel viewModel, int width, int height)
    {
        MainWindow window = new()
        {
            DataContext = viewModel,
            Width = width,
            Height = height
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    // detaching the view model skips the unsaved-changes prompt so a dirty test window still closes
    public static void CloseDiscardingChanges(MainWindow window)
    {
        window.DataContext = null;
        window.Close();
    }

    public static MainWindowViewModel CreateViewModel()
    {
        FixedPathSceneFileDialog sceneFileDialog = new(null);
        return new MainWindowViewModel(sceneFileDialog);
    }
}
