using LuauEngine.Gameplay;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class ScriptGameSystemLifecycleTests
{
    private const double FrameSeconds = 1.0 / 60.0;

    [Fact]
    public void StartRunsOnceAndUpdateAndFixedUpdateCountWithFrames()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("counter.luau", """
            local Counter = {}

            function Counter:start()
                log.info("start")
            end

            function Counter:update(dt)
                log.info("update")
            end

            function Counter:fixed_update(dt)
                log.info("fixed")
            end

            return Counter
            """);
        harness.AddEntity("Counter", scriptId);

        harness.Loop.Start();
        harness.TickFrames(4);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("start"));
        Assert.Equal(4, harness.CountLogs("update"));
        Assert.Equal(4, harness.CountLogs("fixed"));
    }

    [Fact]
    public void FramesWithoutFixedStepsStillCountUpdatesOnly()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("counter.luau", """
            local Counter = {}

            function Counter:update(dt)
                log.info("update")
            end

            function Counter:fixed_update(dt)
                log.info("fixed")
            end

            return Counter
            """);
        harness.AddEntity("Counter", scriptId);

        harness.Loop.Start();
        harness.TickFrames(2, 0.001);
        harness.Loop.Stop();

        Assert.Equal(2, harness.CountLogs("update"));
        Assert.Equal(0, harness.CountLogs("fixed"));
    }

    [Fact]
    public void EntitiesAddedMidRunStartOnTheNextFrame()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("late.luau", """
            local Late = {}

            function Late:start()
                log.info("started")
            end

            return Late
            """);
        harness.Loop.Start();
        harness.TickFrames(1);
        Assert.Equal(0, harness.CountLogs("started"));

        harness.AddEntity("Late", scriptId);
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("started"));
    }

    [Fact]
    public void MissingAssetIsLoggedOncePerEntity()
    {
        using ScriptTestHarness harness = new();
        harness.AddEntity("Broken", "not-a-guid");

        harness.Loop.Start();
        harness.TickFrames(3);
        harness.Loop.Stop();

        int errors = 0;
        foreach (ScriptLogEntry entry in harness.Logs)
        {
            if (entry.Level == ScriptLogLevel.Error)
            {
                errors++;
                Assert.Equal("Broken", entry.EntityName);
            }
        }

        Assert.Equal(1, errors);
    }

    [Fact]
    public void ScriptWithoutAssetDatabaseIsLoggedOnce()
    {
        EcsWorld world = new();
        InputState input = new();
        List<ScriptLogEntry> logs = new();
        Entity entity = world.CreateEntity();
        world.AddComponent(entity, new NameComponent("Lonely"));
        world.AddComponent(entity, new ScriptComponent { ScriptAssetId = "4b94df7d-2de5-4a7a-a890-16060d47ab89" });
        ScriptGameSystem system = new(assets: null, physics: null, audio: null, logs.Add);
        GameLoop loop = new(world, new IGameSystem[] { system }, input, InputMap.Default);

        loop.Start();
        for (int frame = 0; frame < 3; frame++)
        {
            loop.Tick(FrameSeconds);
        }

        loop.Stop();

        int errors = 0;
        foreach (ScriptLogEntry entry in logs)
        {
            if (entry.Level == ScriptLogLevel.Error)
            {
                errors++;
                Assert.Contains("no asset project", entry.Message);
                Assert.Equal("Lonely", entry.EntityName);
            }
        }

        Assert.Equal(1, errors);
    }

    [Fact]
    public void ErrorInOneScriptDoesNotStopOthersAndMessageHasAssetPathAndLine()
    {
        using ScriptTestHarness harness = new();
        string brokenId = harness.AddScript("broken.luau", """
            local Broken = {}

            function Broken:update(dt)
                local missing = nil
                return missing.value
            end

            return Broken
            """);
        string healthyId = harness.AddScript("healthy.luau", """
            local Healthy = {}

            function Healthy:update(dt)
                log.info("healthy")
            end

            return Healthy
            """);
        harness.AddEntity("Broken", brokenId);
        harness.AddEntity("Healthy", healthyId);

        harness.Loop.Start();
        harness.TickFrames(3);
        harness.Loop.Stop();

        ScriptLogEntry? error = null;
        foreach (ScriptLogEntry entry in harness.Logs)
        {
            if (entry.Level == ScriptLogLevel.Error)
            {
                error = entry;
            }
        }

        Assert.NotNull(error);
        Assert.Equal("assets/scripts/broken.luau", error.AssetPath);
        Assert.Equal("Broken", error.EntityName);
        Assert.Contains("assets/scripts/broken.luau:5", error.Message);
        Assert.Equal(3, harness.CountLogs("healthy"));
    }

    [Fact]
    public void RunawayScriptDisablesOnlyItsOwnInstance()
    {
        using ScriptTestHarness harness = new(callBudget: TimeSpan.FromMilliseconds(20));
        string runawayId = harness.AddScript("runaway.luau", """
            local Runaway = {}

            function Runaway:update(dt)
                while true do end
            end

            return Runaway
            """);
        string healthyId = harness.AddScript("healthy.luau", """
            local Healthy = {}

            function Healthy:update(dt)
                log.info("healthy")
            end

            return Healthy
            """);
        harness.AddEntity("Runaway", runawayId);
        harness.AddEntity("Healthy", healthyId);

        harness.Loop.Start();
        harness.TickFrames(2);
        harness.Loop.Stop();

        bool budgetError = false;
        foreach (ScriptLogEntry entry in harness.Logs)
        {
            if (entry.Level == ScriptLogLevel.Error && entry.Message.Contains("time budget"))
            {
                budgetError = true;
            }
        }

        Assert.True(budgetError);
        Assert.Equal(2, harness.CountLogs("healthy"));
    }

    [Fact]
    public void SceneDestroyCallsDestroyThenRemovesEntityAndItsChildren()
    {
        using ScriptTestHarness harness = new();
        string destroyerId = harness.AddScript("destroyer.luau", """
            local Destroyer = {}

            function Destroyer:start()
                log.info("destroyer start")
            end

            function Destroyer:update(dt)
                local victim = scene.find("Victim")
                if victim ~= nil then
                    scene.destroy(victim)
                end
            end

            return Destroyer
            """);
        string victimId = harness.AddScript("victim.luau", """
            local Victim = {}

            function Victim:destroy()
                log.info("victim destroy")
            end

            return Victim
            """);
        harness.AddEntity("Destroyer", destroyerId);
        Entity victim = harness.AddEntity("Victim", victimId);
        Entity child = harness.World.CreateEntity();
        harness.World.AddComponent(child, new NameComponent("VictimChild"));
        harness.World.AddComponent(child, new HierarchyComponent(victim));
        string childScriptId = harness.AddScript("child.luau", """
            local Child = {}

            function Child:destroy()
                log.info("child destroy")
            end

            return Child
            """);
        harness.World.AddComponent(child, new ScriptComponent { ScriptAssetId = childScriptId });

        harness.Loop.Start();
        harness.TickFrames(2);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("victim destroy"));
        Assert.Equal(1, harness.CountLogs("child destroy"));
        Assert.DoesNotContain(victim, harness.World.Entities);
        Assert.DoesNotContain(child, harness.World.Entities);
    }

    [Fact]
    public void DestroyedInstanceStopsReceivingUpdatesBeforeTheEntityIsGone()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("selfless.luau", """
            local Script = {}

            function Script:update(dt)
                log.info("update")
                scene.destroy(self.entity)
            end

            function Script:destroy()
                log.info("destroy")
            end

            return Script
            """);
        Entity entity = harness.AddEntity("Script", scriptId);

        harness.Loop.Start();
        harness.TickFrames(3);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("update"));
        Assert.Equal(1, harness.CountLogs("destroy"));
        Assert.DoesNotContain(entity, harness.World.Entities);
    }

    [Fact]
    public void StopCallsDestroyOnEveryLiveInstance()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("stopper.luau", """
            local Stopper = {}

            function Stopper:destroy()
                log.info("destroy " .. self.name)
            end

            return Stopper
            """);
        harness.AddEntity("First", scriptId);
        harness.AddEntity("Second", scriptId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("destroy First"));
        Assert.Equal(1, harness.CountLogs("destroy Second"));
    }

    [Fact]
    public void EntitiesRemovedDirectlyGetDestroyOnTheNextFrame()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("direct.luau", """
            local Direct = {}

            function Direct:destroy()
                log.info("destroy")
            end

            return Direct
            """);
        Entity entity = harness.AddEntity("Direct", scriptId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.World.DestroyEntity(entity);
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("destroy"));
    }
}
