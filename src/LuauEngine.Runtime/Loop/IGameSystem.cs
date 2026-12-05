namespace LuauEngine.Runtime;

// one piece of game behaviour driven by GameLoop; override only the calls the system needs
public interface IGameSystem
{
    void Start(GameContext context)
    {
    }

    void FixedUpdate(GameContext context, double fixedDeltaSeconds)
    {
    }

    void Update(GameContext context, double deltaSeconds)
    {
    }

    void Stop(GameContext context)
    {
    }
}
