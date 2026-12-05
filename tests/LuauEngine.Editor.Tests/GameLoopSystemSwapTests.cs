using LuauEngine.Runtime;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// system swaps between ticks: removal stops the system, insertion starts it in place, and the
// fixed-step order follows the new registration order immediately
public sealed class GameLoopSystemSwapTests
{
    [Fact]
    public void InsertAndRemoveKeepLifecycleAndOrder()
    {
        EcsWorld world = new();
        List<string> calls = new();
        RecordingSystem alpha = new("alpha", calls);
        RecordingSystem beta = new("beta", calls);
        InputState input = new();
        GameLoop loop = new(world, new IGameSystem[] { alpha }, input, InputMap.Default);
        loop.Start();

        loop.InsertSystem(1, beta);
        Assert.Contains("beta:start", calls);

        loop.Tick(1.0 / 60.0);
        int alphaFixed = calls.IndexOf("alpha:fixed");
        int betaFixed = calls.IndexOf("beta:fixed");
        Assert.True(alphaFixed >= 0 && betaFixed > alphaFixed, "inserted system steps after the existing ones");

        loop.RemoveSystem(alpha);
        Assert.Contains("alpha:stop", calls);

        calls.Clear();
        loop.Tick(1.0 / 60.0);
        Assert.DoesNotContain("alpha:fixed", calls);
        Assert.Contains("beta:fixed", calls);

        loop.Stop();
        Assert.Contains("beta:stop", calls);
    }

    [Fact]
    public void SwapsRejectBadArguments()
    {
        EcsWorld world = new();
        InputState input = new();
        RecordingSystem alpha = new("alpha", new List<string>());
        RecordingSystem outsider = new("outsider", new List<string>());
        GameLoop loop = new(world, new IGameSystem[] { alpha }, input, InputMap.Default);
        loop.Start();

        Assert.Throws<ArgumentException>(() => loop.RemoveSystem(outsider));
        Assert.Throws<ArgumentException>(() => loop.InsertSystem(1, alpha));
        Assert.Throws<ArgumentOutOfRangeException>(() => loop.InsertSystem(5, outsider));

        loop.Stop();
        Assert.Throws<InvalidOperationException>(() => loop.RemoveSystem(alpha));
    }

    private sealed class RecordingSystem : IGameSystem
    {
        private readonly string label;
        private readonly List<string> calls;

        public RecordingSystem(string label, List<string> calls)
        {
            this.label = label;
            this.calls = calls;
        }

        public void Start(GameContext context)
        {
            calls.Add(label + ":start");
        }

        public void FixedUpdate(GameContext context, double fixedDeltaSeconds)
        {
            calls.Add(label + ":fixed");
        }

        public void Update(GameContext context, double deltaSeconds)
        {
        }

        public void Stop(GameContext context)
        {
            calls.Add(label + ":stop");
        }
    }
}
