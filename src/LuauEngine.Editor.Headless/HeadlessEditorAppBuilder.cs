using Avalonia;
using Avalonia.Headless;

namespace LuauEngine.Editor.Headless;

public static class HeadlessEditorAppBuilder
{
    public static AppBuilder BuildAvaloniaApp()
    {
        AvaloniaHeadlessPlatformOptions headlessOptions = new()
        {
            // real skia drawing is needed so captured frames contain pixels
            UseHeadlessDrawing = false
        };

        return AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(headlessOptions)
            .WithInterFont();
    }
}
