using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Services;
using LuauEngine.Editor.Views;

namespace LuauEngine.Editor;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            MainWindow mainWindow = new();
            AvaloniaSceneFileDialog sceneFileDialog = new(mainWindow);
            MainWindowViewModel viewModel = new(
                sceneFileDialog,
                LuauEngine.Audio.AudioOutput.Default,
                EditorSteam.StartPlatform);
            mainWindow.DataContext = viewModel;
            desktop.MainWindow = mainWindow;
            viewModel.HandleLaunchArguments(desktop.Args ?? Array.Empty<string>());
        }

        base.OnFrameworkInitializationCompleted();
    }
}
