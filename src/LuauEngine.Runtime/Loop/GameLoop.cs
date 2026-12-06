using LuauEngine.Scene;

namespace LuauEngine.Runtime;

// runs game systems in registration order: fixed steps first, then one Update per frame.
// a system that throws is disabled and reported through SystemFailed; the others keep running.
// the loop has no clock of its own, so the same frame times and input events always give the same result.
public sealed class GameLoop
{
    private readonly List<IGameSystem> _systems;
    private readonly HashSet<IGameSystem> _disabledSystems = new(ReferenceEqualityComparer.Instance);
    private readonly FixedTimestepLoop _fixedLoop;
    private readonly int _maxStepsPerFrame;
    private GameLoopState _state = GameLoopState.NotStarted;

    public GameLoop(
        EcsWorld world,
        IEnumerable<IGameSystem> systems,
        InputState input,
        InputMap inputMap,
        GameLoopOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(systems);
        GameLoopOptions resolvedOptions = options ?? GameLoopOptions.Default;
        resolvedOptions.Validate();

        _systems = new List<IGameSystem>();
        HashSet<IGameSystem> seen = new(ReferenceEqualityComparer.Instance);
        foreach (IGameSystem system in systems)
        {
            ArgumentNullException.ThrowIfNull(system, nameof(systems));
            if (!seen.Add(system))
            {
                throw new ArgumentException(
                    "Game system " + system.GetType().Name + " is registered twice.",
                    nameof(systems));
            }

            _systems.Add(system);
        }

        _fixedLoop = new FixedTimestepLoop(resolvedOptions.FixedDeltaSeconds);
        _maxStepsPerFrame = resolvedOptions.MaxStepsPerFrame;
        Context = new GameContext(world, input, inputMap, resolvedOptions.FixedDeltaSeconds);
    }

    public event Action<IGameSystem, Exception>? SystemFailed;

    public GameContext Context { get; }

    public IReadOnlyList<IGameSystem> Systems => _systems;

    // input maps stay immutable; swapping the instance between ticks keeps live rebinding deterministic
    public void SetInputMap(InputMap inputMap)
    {
        Context.SetInputMap(inputMap);
    }

    public bool IsRunning => _state == GameLoopState.Running;

    public bool IsEnabled(IGameSystem system)
    {
        return !_disabledSystems.Contains(system);
    }

    public void Start()
    {
        if (_state != GameLoopState.NotStarted)
        {
            throw new InvalidOperationException("A game loop can only be started once.");
        }

        _state = GameLoopState.Running;
        foreach (IGameSystem system in _systems)
        {
            Run(system, enabledSystem => enabledSystem.Start(Context));
        }
    }

    // returns how many fixed steps ran this frame
    public int Tick(double frameSeconds)
    {
        if (_state != GameLoopState.Running)
        {
            throw new InvalidOperationException("Tick needs a started game loop that has not been stopped.");
        }

        bool isValidFrame = double.IsFinite(frameSeconds) && frameSeconds >= 0.0;
        if (!isValidFrame)
        {
            throw new ArgumentOutOfRangeException(nameof(frameSeconds), "Frame time must be zero or positive.");
        }

        Context.Input.BeginFrame();
        GameTime previous = Context.Time;
        Context.Time = previous with
        {
            TotalSeconds = previous.TotalSeconds + frameSeconds,
            DeltaSeconds = frameSeconds,
            FrameNumber = previous.FrameNumber + 1
        };

        int steps = _fixedLoop.Advance(frameSeconds, RunFixedStep, _maxStepsPerFrame);
        foreach (IGameSystem system in _systems)
        {
            Run(system, enabledSystem => enabledSystem.Update(Context, frameSeconds));
        }

        Context.Input.EndFrame();
        return steps;
    }

    // system swaps are only valid between ticks: removal runs the system's Stop right away and
    // insertion runs its Start, so every system in the loop still sees Start then Stop exactly once
    public void RemoveSystem(IGameSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        ThrowIfNotRunning(nameof(RemoveSystem));
        if (!_systems.Remove(system))
        {
            throw new ArgumentException("The system is not registered in this loop.", nameof(system));
        }

        _disabledSystems.Remove(system);
        Run(system, enabledSystem => enabledSystem.Stop(Context));
    }

    public void InsertSystem(int index, IGameSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        ThrowIfNotRunning(nameof(InsertSystem));
        if (_systems.Contains(system))
        {
            throw new ArgumentException("The system is already registered in this loop.", nameof(system));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, _systems.Count);
        _systems.Insert(index, system);
        Run(system, enabledSystem => enabledSystem.Start(Context));
    }

    private void ThrowIfNotRunning(string operation)
    {
        if (_state != GameLoopState.Running)
        {
            throw new InvalidOperationException(operation + " needs a running game loop.");
        }
    }

    public void Stop()
    {
        if (_state != GameLoopState.Running)
        {
            throw new InvalidOperationException("Stop needs a running game loop.");
        }

        foreach (IGameSystem system in _systems)
        {
            Run(system, enabledSystem => enabledSystem.Stop(Context));
        }

        _state = GameLoopState.Stopped;
    }

    private void RunFixedStep(double fixedDeltaSeconds)
    {
        GameTime previous = Context.Time;
        Context.Time = previous with { FixedStepNumber = previous.FixedStepNumber + 1 };
        foreach (IGameSystem system in _systems)
        {
            Run(system, enabledSystem => enabledSystem.FixedUpdate(Context, fixedDeltaSeconds));
        }

        Context.Input.EndFixedStep();
    }

    // catching everything here is the isolation contract: the failure is reported, never hidden
    private void Run(IGameSystem system, Action<IGameSystem> call)
    {
        if (_disabledSystems.Contains(system))
        {
            return;
        }

        try
        {
            call(system);
        }
        catch (Exception exception)
        {
            _disabledSystems.Add(system);
            SystemFailed?.Invoke(system, exception);
        }
    }

    private enum GameLoopState
    {
        NotStarted,
        Running,
        Stopped
    }
}
