using LuauEngine.Runtime;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class RuntimePrimitiveTests
{
    [Fact]
    public void FixedTimestepLoopAccumulatesVariableFrameTimes()
    {
        var loop = new FixedTimestepLoop(0.5);
        var steps = 0;

        steps += loop.Advance(0.2, _ => { });
        steps += loop.Advance(0.4, _ => { });

        Assert.Equal(1, steps);
        Assert.Equal(0.1, loop.RemainingSeconds, precision: 6);
    }

    [Fact]
    public void FixedTimestepLoopDropsBacklogAtMaximumSteps()
    {
        var loop = new FixedTimestepLoop(0.1);
        var steps = 0;

        var executed = loop.Advance(1.0, _ => steps++, maximumSteps: 2);

        Assert.Equal(2, executed);
        Assert.Equal(2, steps);
        Assert.Equal(0.0, loop.RemainingSeconds);
    }

    [Fact]
    public void ProbeSimulationIntensityFollowsPhase()
    {
        var simulation = new ProbeSimulation();

        Assert.Equal(0.0, simulation.Intensity, precision: 6);

        simulation.FixedUpdate(0.5 / 0.18);

        Assert.Equal(1.0, simulation.Intensity, precision: 6);
    }
}
