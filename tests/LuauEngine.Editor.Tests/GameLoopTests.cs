using System.Globalization;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class GameLoopTests
{
    private const double Step = 1.0 / 60.0;

    [Fact]
    public void SystemsRunInRegistrationOrderWithFixedStepsBeforeUpdate()
    {
        List<string> log = new();
        GameLoop loop = CreateLoop(new RecordingGameSystem("a", log), new RecordingGameSystem("b", log));

        loop.Start();
        loop.Tick(Step);
        loop.Stop();

        string[] expected =
        {
            "a.start", "b.start",
            "a.fixed", "b.fixed",
            "a.update", "b.update",
            "a.stop", "b.stop"
        };
        Assert.Equal(expected, log);
    }

    [Fact]
    public void FixedStepCountFollowsFrameTimes()
    {
        GameLoop loop = CreateLoop();
        loop.Start();

        int first = loop.Tick(Step * 0.5);
        int second = loop.Tick(Step * 0.5);
        int third = loop.Tick(Step * 2.25);

        Assert.Equal(0, first);
        Assert.Equal(1, second);
        Assert.Equal(2, third);
        Assert.Equal(3, loop.Context.Time.FixedStepNumber);
        Assert.Equal(3, loop.Context.Time.FrameNumber);
        Assert.Equal(Step * 3.25, loop.Context.Time.TotalSeconds, 9);
    }

    [Fact]
    public void LongFrameIsClampedToMaxSteps()
    {
        GameLoop loop = CreateLoop(new GameLoopOptions(Step, MaxStepsPerFrame: 5));
        loop.Start();

        int steps = loop.Tick(1.0);
        int nextSteps = loop.Tick(Step);

        Assert.Equal(5, steps);
        Assert.Equal(1, nextSteps);
    }

    [Fact]
    public void SameFramesAndInputGiveTheSameResult()
    {
        List<string> first = RunScriptedLoop();
        List<string> second = RunScriptedLoop();

        Assert.Equal(first, second);
        Assert.Contains("jump@1", first);
    }

    [Fact]
    public void FailingSystemIsDisabledAndOthersKeepRunning()
    {
        List<string> log = new();
        RecordingGameSystem failing = new("bad", log) { FailOn = "fixed" };
        RecordingGameSystem healthy = new("good", log);
        GameLoop loop = CreateLoop(failing, healthy);
        List<string> failures = new();
        loop.SystemFailed += (system, exception) => failures.Add(exception.Message);

        loop.Start();
        loop.Tick(Step);
        loop.Tick(Step);
        loop.Stop();

        Assert.Equal(new[] { "bad failed in fixed" }, failures);
        Assert.False(loop.IsEnabled(failing));
        Assert.True(loop.IsEnabled(healthy));
        Assert.Equal(1, log.Count(entry => entry == "bad.fixed"));
        Assert.DoesNotContain("bad.update", log);
        Assert.DoesNotContain("bad.stop", log);
        Assert.Equal(2, log.Count(entry => entry == "good.update"));
        Assert.Contains("good.stop", log);
    }

    [Fact]
    public void TapBetweenFixedStepsReachesTheNextFixedStep()
    {
        JumpCounter counter = new();
        InputState input = new();
        GameLoop loop = new(new EcsWorld(), new IGameSystem[] { counter }, input, InputMap.Default);
        loop.Start();

        input.KeyDown(Key.Space);
        input.KeyUp(Key.Space);
        loop.Tick(Step * 0.5);
        loop.Tick(Step * 0.5);
        loop.Tick(Step);

        Assert.Equal(1, counter.Jumps);
    }

    [Fact]
    public void LoopLifecycleIsEnforced()
    {
        GameLoop loop = CreateLoop();

        Assert.Throws<InvalidOperationException>(() => loop.Tick(Step));
        loop.Start();
        Assert.Throws<InvalidOperationException>(() => loop.Start());
        Assert.Throws<ArgumentOutOfRangeException>(() => loop.Tick(-1.0));
        loop.Stop();
        Assert.Throws<InvalidOperationException>(() => loop.Tick(Step));
    }

    private static List<string> RunScriptedLoop()
    {
        JumpLogger logger = new();
        InputState input = new();
        GameLoop loop = new(new EcsWorld(), new IGameSystem[] { logger }, input, InputMap.Default);
        double[] frameTimes = { 0.010, 0.020, 0.005, 0.040, 0.016 };
        loop.Start();
        for (int frame = 0; frame < frameTimes.Length; frame++)
        {
            if (frame == 1)
            {
                input.KeyDown(Key.Space);
            }

            if (frame == 3)
            {
                input.KeyUp(Key.Space);
            }

            loop.Tick(frameTimes[frame]);
        }

        return logger.Log;
    }

    private static GameLoop CreateLoop(params IGameSystem[] systems)
    {
        return CreateLoop(GameLoopOptions.Default, systems);
    }

    private static GameLoop CreateLoop(GameLoopOptions options, params IGameSystem[] systems)
    {
        return new GameLoop(new EcsWorld(), systems, new InputState(), InputMap.Default, options);
    }

    private sealed class JumpCounter : IGameSystem
    {
        public int Jumps { get; private set; }

        public void FixedUpdate(GameContext context, double fixedDeltaSeconds)
        {
            if (context.InputMap.ActionPressedSinceLastFixedStep(context.Input, "jump"))
            {
                Jumps++;
            }
        }
    }

    private sealed class JumpLogger : IGameSystem
    {
        public List<string> Log { get; } = new();

        public void FixedUpdate(GameContext context, double fixedDeltaSeconds)
        {
            if (context.InputMap.ActionPressedSinceLastFixedStep(context.Input, "jump"))
            {
                Log.Add("jump@" + context.Time.FixedStepNumber);
            }

            Log.Add("step@" + context.Time.TotalSeconds.ToString("R", CultureInfo.InvariantCulture));
        }
    }
}
