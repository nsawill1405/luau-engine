using Avalonia;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Views;

namespace LuauEngine.Editor.Headless;

public static class EditorWindowCapture
{
    private const int RecentConsoleMessageCount = 5;

    public static async Task<EditorSnapshot> CaptureAsync(
        string? scenePath,
        int width,
        int height,
        string outputPngPath,
        Action<MainWindowViewModel>? prepareViewModel = null,
        Action<MainWindowViewModel>? cleanupViewModel = null)
    {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPngPath);

        FixedPathSceneFileDialog sceneFileDialog = new(scenePath);
        MainWindowViewModel viewModel = new(sceneFileDialog);
        MainWindow window = new()
        {
            DataContext = viewModel,
            Width = width,
            Height = height
        };

        window.Show();
        try
        {
            if (scenePath is not null)
            {
                await viewModel.OpenSceneCommand.ExecuteAsync(null);
            }

            // lets a caller pick a selection or other editor state before the frame is taken
            prepareViewModel?.Invoke(viewModel);

            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using WriteableBitmap frame = window.CaptureRenderedFrame()
                ?? throw new InvalidOperationException("The headless editor window did not render a frame.");

            string? outputDirectory = Path.GetDirectoryName(outputPngPath);
            if (!string.IsNullOrEmpty(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            frame.Save(outputPngPath);
            PixelSize frameSize = frame.PixelSize;
            string windowTitle = window.Title ?? string.Empty;
            IReadOnlyList<string> recentMessages = ReadRecentConsoleMessages(viewModel);
            return new EditorSnapshot(
                outputPngPath,
                frameSize.Width,
                frameSize.Height,
                windowTitle,
                viewModel.EntityCount,
                recentMessages);
        }
        finally
        {
            // callers use this to stop play sessions or other state the capture started
            cleanupViewModel?.Invoke(viewModel);

            // detaching the view model skips the unsaved-changes prompt for this throwaway capture
            window.DataContext = null;
            window.Close();
        }
    }

    private static IReadOnlyList<string> ReadRecentConsoleMessages(MainWindowViewModel viewModel)
    {
        int entryCount = viewModel.ConsoleEntries.Count;
        int firstIndex = Math.Max(0, entryCount - RecentConsoleMessageCount);
        List<string> messages = new();
        for (int index = firstIndex; index < entryCount; index += 1)
        {
            EditorConsoleEntry entry = viewModel.ConsoleEntries[index];
            messages.Add(entry.Severity + ": " + entry.Message);
        }

        return messages;
    }
}
