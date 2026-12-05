namespace LuauEngine.Runtime;

// the bindings every new game starts with: WASD or arrows to move, Space to jump, left mouse to fire
internal static class DefaultInputMap
{
    public const string Move = "move";
    public const string Jump = "jump";
    public const string Fire = "fire";
    public const string Interact = "interact";
    public const string Pause = "pause";

    public static InputMap Create()
    {
        List<InputAction> actions = new()
        {
            new InputAction(Jump, Keys(Key.Space)),
            new InputAction(Fire, new[] { InputBinding.FromMouseButton(MouseButton.Left) }),
            new InputAction(Interact, Keys(Key.E)),
            new InputAction(Pause, Keys(Key.Escape))
        };

        InputAxis move = new(
            Move,
            negativeX: Keys(Key.A, Key.Left),
            positiveX: Keys(Key.D, Key.Right),
            negativeY: Keys(Key.S, Key.Down),
            positiveY: Keys(Key.W, Key.Up));

        return new InputMap(actions, new[] { move });
    }

    private static InputBinding[] Keys(params Key[] keys)
    {
        InputBinding[] bindings = new InputBinding[keys.Length];
        for (int index = 0; index < keys.Length; index++)
        {
            bindings[index] = InputBinding.FromKey(keys[index]);
        }

        return bindings;
    }
}
