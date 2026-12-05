using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;

namespace LuauEngine.Editor.Tests;

internal static class HeadlessKeyboard
{
    public static void Press(TopLevel topLevel, KeyGesture gesture, PhysicalKey physicalKey)
    {
        RawInputModifiers modifiers = ToRawModifiers(gesture.KeyModifiers);
        topLevel.KeyPress(gesture.Key, modifiers, physicalKey, null);
        topLevel.KeyRelease(gesture.Key, modifiers, physicalKey, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static RawInputModifiers ToRawModifiers(KeyModifiers keyModifiers)
    {
        RawInputModifiers raw = RawInputModifiers.None;
        if (keyModifiers.HasFlag(KeyModifiers.Alt))
        {
            raw |= RawInputModifiers.Alt;
        }

        if (keyModifiers.HasFlag(KeyModifiers.Control))
        {
            raw |= RawInputModifiers.Control;
        }

        if (keyModifiers.HasFlag(KeyModifiers.Shift))
        {
            raw |= RawInputModifiers.Shift;
        }

        if (keyModifiers.HasFlag(KeyModifiers.Meta))
        {
            raw |= RawInputModifiers.Meta;
        }

        return raw;
    }
}
