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
            string[] arguments = desktop.Args ?? Array.Empty<string>();
            string? standaloneScene = StandaloneScenePath(arguments);
            if (standaloneScene is not null)
            {
                StartStandalonePlayer(desktop, standaloneScene);
            }
            else
            {
                MainWindow mainWindow = new();
                AvaloniaSceneFileDialog sceneFileDialog = new(mainWindow);
                MainWindowViewModel viewModel = new(
                    sceneFileDialog,
                    LuauEngine.Audio.AudioOutput.Default,
                    EditorSteam.StartPlatform,
                    loadSavedLayout: true,
                    loadEditorPreferences: true);
                mainWindow.DataContext = viewModel;
                desktop.MainWindow = mainWindow;
                viewModel.HandleLaunchArguments(arguments);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    // exported macOS apps pass --standalone <scene>; anything else boots the editor as usual
    private static string? StandaloneScenePath(IReadOnlyList<string> arguments)
    {
        for (int index = 0; index < arguments.Count - 1; index++)
        {
            if (string.Equals(arguments[index], "--standalone", StringComparison.OrdinalIgnoreCase))
            {
                return arguments[index + 1];
            }
        }

        return null;
    }

    private static void StartStandalonePlayer(
        IClassicDesktopStyleApplicationLifetime desktop,
        string scenePath)
    {
        StandalonePlayerWindow playerWindow = new();
        AvaloniaSceneFileDialog sceneFileDialog = new(playerWindow);
        MainWindowViewModel viewModel = new(
            sceneFileDialog,
            LuauEngine.Audio.AudioOutput.Default,
            EditorSteam.StartPlatform);
        playerWindow.DataContext = viewModel;
        playerWindow.Title = Path.GetFileNameWithoutExtension(scenePath);
        desktop.MainWindow = playerWindow;

        string fullScenePath = Path.GetFullPath(scenePath);
        if (!File.Exists(fullScenePath))
        {
            throw new InvalidOperationException("Standalone scene '" + fullScenePath + "' does not exist.");
        }

        viewModel.OpenScenePath(fullScenePath);
        viewModel.TogglePlayCommand.Execute(null);
    }
}
