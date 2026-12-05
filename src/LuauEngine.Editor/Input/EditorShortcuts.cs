using Avalonia;
using Avalonia.Input;
using Avalonia.Input.Platform;

namespace LuauEngine.Editor.Input;

public sealed class EditorShortcuts
{
    public EditorShortcuts(KeyModifiers commandModifiers)
    {
        KeyModifiers commandShift = commandModifiers | KeyModifiers.Shift;
        CommandModifiers = commandModifiers;
        Undo = new[] { new KeyGesture(Key.Z, commandModifiers) };
        Redo = CreateRedoGestures(commandModifiers);
        NewScene = new KeyGesture(Key.N, commandModifiers);
        OpenScene = new KeyGesture(Key.O, commandModifiers);
        SaveScene = new KeyGesture(Key.S, commandModifiers);
        SaveSceneAs = new KeyGesture(Key.S, commandShift);
        Duplicate = new KeyGesture(Key.D, commandModifiers);
        Delete = new[] { new KeyGesture(Key.Delete), new KeyGesture(Key.Back) };
        MoveUp = new KeyGesture(Key.Up, KeyModifiers.Alt);
        MoveDown = new KeyGesture(Key.Down, KeyModifiers.Alt);
    }

    public KeyModifiers CommandModifiers { get; }

    public IReadOnlyList<KeyGesture> Undo { get; }

    public IReadOnlyList<KeyGesture> Redo { get; }

    public KeyGesture NewScene { get; }

    public KeyGesture OpenScene { get; }

    public KeyGesture SaveScene { get; }

    public KeyGesture SaveSceneAs { get; }

    public KeyGesture Duplicate { get; }

    public IReadOnlyList<KeyGesture> Delete { get; }

    public KeyGesture MoveUp { get; }

    public KeyGesture MoveDown { get; }

    public static EditorShortcuts ForCurrentPlatform()
    {
        Application application = Application.Current
            ?? throw new InvalidOperationException("Editor shortcuts need a running Avalonia application.");
        PlatformHotkeyConfiguration hotkeys = application.PlatformSettings?.HotkeyConfiguration
            ?? throw new InvalidOperationException("The platform did not provide a hotkey configuration.");

        return new EditorShortcuts(hotkeys.CommandModifiers);
    }

    // macOS apps redo with shift+cmd+z, everything else expects ctrl+y and also accepts ctrl+shift+z
    private static IReadOnlyList<KeyGesture> CreateRedoGestures(KeyModifiers commandModifiers)
    {
        KeyGesture shiftZ = new(Key.Z, commandModifiers | KeyModifiers.Shift);
        bool isMacStyle = commandModifiers.HasFlag(KeyModifiers.Meta);
        if (isMacStyle)
        {
            return new[] { shiftZ };
        }

        KeyGesture commandY = new(Key.Y, commandModifiers);
        return new[] { commandY, shiftZ };
    }
}
