using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Views;
using EngineKey = LuauEngine.Runtime.Key;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class EditorPlayModeWindowTests
{
    [AvaloniaFact]
    public void KeyDownReachesThePlayInputOnlyWhilePlaying()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, 1280, 800);

        window.KeyPress(Key.D, RawInputModifiers.None, PhysicalKey.D, null);
        Dispatcher.UIThread.RunJobs();
        Assert.Null(viewModel.PlayInput);

        viewModel.TogglePlayCommand.Execute(null);
        Assert.True(viewModel.IsPlaying);

        window.KeyPress(Key.D, RawInputModifiers.None, PhysicalKey.D, null);
        Dispatcher.UIThread.RunJobs();
        Assert.NotNull(viewModel.PlayInput);
        Assert.True(viewModel.PlayInput!.IsDown(EngineKey.D));

        window.KeyRelease(Key.D, RawInputModifiers.None, PhysicalKey.D, null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(viewModel.PlayInput.IsDown(EngineKey.D));

        viewModel.TogglePlayCommand.Execute(null);
        window.Close();
    }

    [AvaloniaFact]
    public void HeadlessFrameRendersWhilePlayingWithoutCrashing()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, 1280, 800);

        viewModel.TogglePlayCommand.Execute(null);
        Assert.True(viewModel.IsPlaying);
        viewModel.AdvancePlay(1.0 / 60.0);

        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);

        viewModel.TogglePlayCommand.Execute(null);
        window.Close();
    }
}
