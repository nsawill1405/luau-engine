using LuauEngine.Runtime;

namespace LuauEngine.Editor.Tests;

// writes "<name>.<call>" into a shared log so tests can check call order; FailOn makes one call throw
internal sealed class RecordingGameSystem : IGameSystem
{
    private readonly string _name;
    private readonly List<string> _log;

    public RecordingGameSystem(string name, List<string> log)
    {
        _name = name;
        _log = log;
    }

    public string? FailOn { get; init; }

    public void Start(GameContext context)
    {
        Record("start");
    }

    public void FixedUpdate(GameContext context, double fixedDeltaSeconds)
    {
        Record("fixed");
    }

    public void Update(GameContext context, double deltaSeconds)
    {
        Record("update");
    }

    public void Stop(GameContext context)
    {
        Record("stop");
    }

    private void Record(string call)
    {
        _log.Add(_name + "." + call);
        if (call == FailOn)
        {
            throw new InvalidOperationException(_name + " failed in " + call);
        }
    }
}
