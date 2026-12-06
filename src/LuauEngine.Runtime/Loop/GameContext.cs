using LuauEngine.Scene;

namespace LuauEngine.Runtime;

// everything a game system may read or change while the loop runs
public sealed class GameContext
{
    public GameContext(EcsWorld world, InputState input, InputMap inputMap, double fixedDeltaSeconds)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(inputMap);
        World = world;
        Input = input;
        InputMap = inputMap;
        Time = new GameTime(0.0, 0.0, fixedDeltaSeconds, 0, 0);
    }

    public EcsWorld World { get; }

    public InputState Input { get; }

    public InputMap InputMap { get; private set; }

    internal void SetInputMap(InputMap inputMap)
    {
        ArgumentNullException.ThrowIfNull(inputMap);
        InputMap = inputMap;
    }

    public GameTime Time { get; internal set; }
}
