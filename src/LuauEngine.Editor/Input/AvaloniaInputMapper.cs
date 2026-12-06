using Avalonia.Input;
using MouseButton = LuauEngine.Runtime.MouseButton;
using AvaloniaKey = Avalonia.Input.Key;
using EngineKey = LuauEngine.Runtime.Key;

namespace LuauEngine.Editor.Input;

// translates Avalonia keyboard and pointer events into engine input; keys the engine doesn't track map to Unknown
public static class AvaloniaInputMapper
{
    private static readonly Dictionary<AvaloniaKey, EngineKey> KeyTable = new()
    {
        { AvaloniaKey.A, EngineKey.A },
        { AvaloniaKey.B, EngineKey.B },
        { AvaloniaKey.C, EngineKey.C },
        { AvaloniaKey.D, EngineKey.D },
        { AvaloniaKey.E, EngineKey.E },
        { AvaloniaKey.F, EngineKey.F },
        { AvaloniaKey.G, EngineKey.G },
        { AvaloniaKey.H, EngineKey.H },
        { AvaloniaKey.I, EngineKey.I },
        { AvaloniaKey.J, EngineKey.J },
        { AvaloniaKey.K, EngineKey.K },
        { AvaloniaKey.L, EngineKey.L },
        { AvaloniaKey.M, EngineKey.M },
        { AvaloniaKey.N, EngineKey.N },
        { AvaloniaKey.O, EngineKey.O },
        { AvaloniaKey.P, EngineKey.P },
        { AvaloniaKey.Q, EngineKey.Q },
        { AvaloniaKey.R, EngineKey.R },
        { AvaloniaKey.S, EngineKey.S },
        { AvaloniaKey.T, EngineKey.T },
        { AvaloniaKey.U, EngineKey.U },
        { AvaloniaKey.V, EngineKey.V },
        { AvaloniaKey.W, EngineKey.W },
        { AvaloniaKey.X, EngineKey.X },
        { AvaloniaKey.Y, EngineKey.Y },
        { AvaloniaKey.Z, EngineKey.Z },
        { AvaloniaKey.D0, EngineKey.Digit0 },
        { AvaloniaKey.D1, EngineKey.Digit1 },
        { AvaloniaKey.D2, EngineKey.Digit2 },
        { AvaloniaKey.D3, EngineKey.Digit3 },
        { AvaloniaKey.D4, EngineKey.Digit4 },
        { AvaloniaKey.D5, EngineKey.Digit5 },
        { AvaloniaKey.D6, EngineKey.Digit6 },
        { AvaloniaKey.D7, EngineKey.Digit7 },
        { AvaloniaKey.D8, EngineKey.Digit8 },
        { AvaloniaKey.D9, EngineKey.Digit9 },
        { AvaloniaKey.NumPad0, EngineKey.Digit0 },
        { AvaloniaKey.NumPad1, EngineKey.Digit1 },
        { AvaloniaKey.NumPad2, EngineKey.Digit2 },
        { AvaloniaKey.NumPad3, EngineKey.Digit3 },
        { AvaloniaKey.NumPad4, EngineKey.Digit4 },
        { AvaloniaKey.NumPad5, EngineKey.Digit5 },
        { AvaloniaKey.NumPad6, EngineKey.Digit6 },
        { AvaloniaKey.NumPad7, EngineKey.Digit7 },
        { AvaloniaKey.NumPad8, EngineKey.Digit8 },
        { AvaloniaKey.NumPad9, EngineKey.Digit9 },
        { AvaloniaKey.Up, EngineKey.Up },
        { AvaloniaKey.Down, EngineKey.Down },
        { AvaloniaKey.Left, EngineKey.Left },
        { AvaloniaKey.Right, EngineKey.Right },
        { AvaloniaKey.Space, EngineKey.Space },
        { AvaloniaKey.Enter, EngineKey.Enter },
        { AvaloniaKey.Escape, EngineKey.Escape },
        { AvaloniaKey.Tab, EngineKey.Tab },
        { AvaloniaKey.Back, EngineKey.Backspace },
        { AvaloniaKey.LeftShift, EngineKey.LeftShift },
        { AvaloniaKey.RightShift, EngineKey.RightShift },
        { AvaloniaKey.LeftCtrl, EngineKey.LeftControl },
        { AvaloniaKey.RightCtrl, EngineKey.RightControl },
        { AvaloniaKey.LeftAlt, EngineKey.LeftAlt },
        { AvaloniaKey.RightAlt, EngineKey.RightAlt },
        { AvaloniaKey.F1, EngineKey.F1 },
        { AvaloniaKey.F2, EngineKey.F2 },
        { AvaloniaKey.F3, EngineKey.F3 },
        { AvaloniaKey.F4, EngineKey.F4 },
        { AvaloniaKey.F5, EngineKey.F5 },
        { AvaloniaKey.F6, EngineKey.F6 },
        { AvaloniaKey.F7, EngineKey.F7 },
        { AvaloniaKey.F8, EngineKey.F8 },
        { AvaloniaKey.F9, EngineKey.F9 },
        { AvaloniaKey.F10, EngineKey.F10 },
        { AvaloniaKey.F11, EngineKey.F11 },
        { AvaloniaKey.F12, EngineKey.F12 }
    };

    public static EngineKey MapKey(AvaloniaKey key)
    {
        if (KeyTable.TryGetValue(key, out EngineKey engineKey))
        {
            return engineKey;
        }

        return EngineKey.Unknown;
    }

    // null for pointer updates that are not a left, right or middle button press or release
    public static PointerButtonChange? MapPointerUpdate(PointerUpdateKind kind)
    {
        switch (kind)
        {
            case PointerUpdateKind.LeftButtonPressed:
                return new PointerButtonChange(MouseButton.Left, IsDown: true);
            case PointerUpdateKind.LeftButtonReleased:
                return new PointerButtonChange(MouseButton.Left, IsDown: false);
            case PointerUpdateKind.RightButtonPressed:
                return new PointerButtonChange(MouseButton.Right, IsDown: true);
            case PointerUpdateKind.RightButtonReleased:
                return new PointerButtonChange(MouseButton.Right, IsDown: false);
            case PointerUpdateKind.MiddleButtonPressed:
                return new PointerButtonChange(MouseButton.Middle, IsDown: true);
            case PointerUpdateKind.MiddleButtonReleased:
                return new PointerButtonChange(MouseButton.Middle, IsDown: false);
            case PointerUpdateKind.XButton1Pressed:
                return new PointerButtonChange(MouseButton.Back, IsDown: true);
            case PointerUpdateKind.XButton1Released:
                return new PointerButtonChange(MouseButton.Back, IsDown: false);
            case PointerUpdateKind.XButton2Pressed:
                return new PointerButtonChange(MouseButton.Forward, IsDown: true);
            case PointerUpdateKind.XButton2Released:
                return new PointerButtonChange(MouseButton.Forward, IsDown: false);
            default:
                return null;
        }
    }
}
