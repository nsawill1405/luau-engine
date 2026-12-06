namespace LuauEngine.Runtime;

// one physical control: a keyboard key or a mouse button
public readonly record struct InputBinding
{
    private InputBinding(Key key, MouseButton? mouseButton)
    {
        Key = key;
        MouseButton = mouseButton;
    }

    public Key Key { get; }

    public MouseButton? MouseButton { get; }

    public static InputBinding FromKey(Key key)
    {
        if (key == Key.Unknown || !Enum.IsDefined(key))
        {
            throw new ArgumentOutOfRangeException(nameof(key), key, "Bindings need a known key.");
        }

        return new InputBinding(key, null);
    }

    public static InputBinding FromMouseButton(MouseButton button)
    {
        if (!Enum.IsDefined(button))
        {
            throw new ArgumentOutOfRangeException(nameof(button), button, "Unknown mouse button.");
        }

        return new InputBinding(Key.Unknown, button);
    }

    public bool IsDown(InputState input)
    {
        if (MouseButton is MouseButton button)
        {
            return input.IsDown(button);
        }

        return input.IsDown(Key);
    }

    public bool WasPressed(InputState input)
    {
        if (MouseButton is MouseButton button)
        {
            return input.WasPressed(button);
        }

        return input.WasPressed(Key);
    }

    public bool WasReleased(InputState input)
    {
        if (MouseButton is MouseButton button)
        {
            return input.WasReleased(button);
        }

        return input.WasReleased(Key);
    }

    public bool WasPressedSinceLastFixedStep(InputState input)
    {
        if (MouseButton is MouseButton button)
        {
            return input.WasPressedSinceLastFixedStep(button);
        }

        return input.WasPressedSinceLastFixedStep(Key);
    }

    public bool WasReleasedSinceLastFixedStep(InputState input)
    {
        if (MouseButton is MouseButton button)
        {
            return input.WasReleasedSinceLastFixedStep(button);
        }

        return input.WasReleasedSinceLastFixedStep(Key);
    }

    public override string ToString()
    {
        if (MouseButton is MouseButton button)
        {
            return "Mouse" + button;
        }

        return Key.ToString();
    }
}
