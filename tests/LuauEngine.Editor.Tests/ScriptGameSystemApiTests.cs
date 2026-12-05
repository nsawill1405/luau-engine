using LuauEngine.Gameplay;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class ScriptGameSystemApiTests
{
    private const double FrameSeconds = 1.0 / 60.0;

    [Fact]
    public void TransformRoundTripsPositionRotationScaleAndDirections()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("transform_api.luau", """
            local Script = {}

            function Script:start()
                transform.set_position(self.entity, vector.create(1, 2, 3))
                transform.set_rotation(self.entity, vector.create(0, 90, 0))
                transform.set_scale(self.entity, vector.create(2, 2, 2))
                local position = transform.get_position(self.entity)
                log.info("position " .. position.x .. "," .. position.y .. "," .. position.z)
                local rotation = transform.get_rotation(self.entity)
                log.info("rotation " .. rotation.x .. "," .. rotation.y .. "," .. rotation.z)
                local scale = transform.get_scale(self.entity)
                log.info("scale " .. scale.x)
                local forward = transform.forward(self.entity)
                local fx = math.floor(forward.x + 0.5)
                local fy = math.floor(forward.y + 0.5)
                local fz = math.floor(forward.z + 0.5)
                log.info("forward " .. fx .. "," .. fy .. "," .. fz)
                transform.translate(self.entity, vector.create(1, 0, 0))
                local moved = transform.get_position(self.entity)
                log.info("moved " .. moved.x)
                local right = transform.right(self.entity)
                log.info("right " .. math.floor(right.x + 0.5) .. "," .. math.floor(right.z + 0.5))
                local up = transform.up(self.entity)
                log.info("up " .. up.y)
            end

            return Script
            """);
        harness.AddEntity("Mover", scriptId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("position 1,2,3"));
        Assert.Equal(1, harness.CountLogs("rotation 0,90,0"));
        Assert.Equal(1, harness.CountLogs("scale 2"));
        // yaw 90 degrees turns +Z forward into +X
        Assert.Equal(1, harness.CountLogs("forward 1,0,0"));
        Assert.Equal(1, harness.CountLogs("moved 2"));
        Assert.Equal(1, harness.CountLogs("right 0,-1"));
        Assert.Equal(1, harness.CountLogs("up 1"));
    }

    [Fact]
    public void TransformTypeErrorNamesFunctionAndArgument()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("bad_transform.luau", """
            local Script = {}

            function Script:start()
                transform.set_position(self.entity, "wrong")
            end

            return Script
            """);
        harness.AddEntity("Mover", scriptId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        ScriptLogEntry error = SingleError(harness);
        Assert.Contains("transform.set_position: argument 2 must be a vector, got string", error.Message);
    }

    [Fact]
    public void TransformOnEntityWithoutTransformIsAnError()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("no_transform.luau", """
            local Script = {}

            function Script:start()
                local ghost = scene.find("Ghost")
                transform.get_position(ghost)
            end

            return Script
            """);
        harness.AddEntity("Mover", scriptId);
        Entity ghost = harness.World.CreateEntity();
        harness.World.AddComponent(ghost, new NameComponent("Ghost"));

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        ScriptLogEntry error = SingleError(harness);
        Assert.Contains("has no transform", error.Message);
    }

    [Fact]
    public void InputAxisActionAndKeyReadInputState()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("input_api.luau", """
            local Script = {}

            function Script:update(dt)
                local move = input.axis("move")
                log.info("axis " .. move.x .. "," .. move.y)
                log.info("down " .. tostring(input.action_down("jump")))
                log.info("pressed " .. tostring(input.action_pressed("jump")))
                log.info("key " .. tostring(input.key_down("Space")))
            end

            return Script
            """);
        harness.AddEntity("Reader", scriptId);

        harness.Loop.Start();
        harness.Input.KeyDown(LuauEngine.Runtime.Key.Space);
        harness.TickFrames(1);
        harness.Input.KeyUp(LuauEngine.Runtime.Key.Space);
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("down true"));
        Assert.Equal(1, harness.CountLogs("pressed true"));
        Assert.Equal(1, harness.CountLogs("key true"));
        Assert.Equal(1, harness.CountLogs("down false"));
    }

    [Fact]
    public void InputAxisReadsMovementKeys()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("axis_api.luau", """
            local Script = {}

            function Script:update(dt)
                local move = input.axis("move")
                log.info("axis " .. move.x .. "," .. move.y)
            end

            return Script
            """);
        harness.AddEntity("Reader", scriptId);

        harness.Loop.Start();
        harness.Input.KeyDown(LuauEngine.Runtime.Key.D);
        harness.TickFrames(1);
        harness.Input.KeyUp(LuauEngine.Runtime.Key.D);
        harness.Input.KeyDown(LuauEngine.Runtime.Key.W);
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("axis 1,0"));
        Assert.Equal(1, harness.CountLogs("axis 0,1"));
    }

    [Fact]
    public void UnknownKeyNameIsAnError()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("bad_key.luau", """
            local Script = {}

            function Script:start()
                input.key_down("NotAKey")
            end

            return Script
            """);
        harness.AddEntity("Reader", scriptId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        ScriptLogEntry error = SingleError(harness);
        Assert.Contains("input.key_down", error.Message);
        Assert.Contains("NotAKey", error.Message);
    }

    [Fact]
    public void UnknownAxisNameIsAnError()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("bad_axis.luau", """
            local Script = {}

            function Script:start()
                input.axis("fly")
            end

            return Script
            """);
        harness.AddEntity("Reader", scriptId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        ScriptLogEntry error = SingleError(harness);
        Assert.Contains("input.axis: unknown axis 'fly'", error.Message);
    }

    [Fact]
    public void TimeFunctionsReportFrameValues()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("time_api.luau", """
            local Script = {}

            function Script:update(dt)
                log.info("dt " .. time.delta() .. " fixed " .. time.fixed_delta() ..
                    " now " .. time.now() .. " frame " .. time.frame())
            end

            return Script
            """);
        harness.AddEntity("Clock", scriptId);

        harness.Loop.Start();
        harness.TickFrames(2);
        harness.Loop.Stop();

        string expected = "dt " + FrameSeconds + " fixed " + FrameSeconds + " now " + FrameSeconds + " frame 1";
        Assert.Equal(1, harness.CountLogs(expected));
    }

    [Fact]
    public void SceneFindNameExistsAndDestroyWork()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("scene_api.luau", """
            local Script = {}

            function Script:start()
                local target = scene.find("Target")
                log.info("found " .. tostring(target ~= nil))
                log.info("name " .. scene.name(target))
                log.info("exists " .. tostring(scene.exists(target)))
                scene.destroy(target)
                log.info("still there " .. tostring(scene.exists(target)))
            end

            return Script
            """);
        harness.AddEntity("Finder", scriptId);
        Entity target = harness.AddEntity("Target");

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("found true"));
        Assert.Equal(1, harness.CountLogs("name Target"));
        Assert.Equal(1, harness.CountLogs("exists true"));
        Assert.Equal(1, harness.CountLogs("still there true"));
        Assert.DoesNotContain(target, harness.World.Entities);
    }

    [Fact]
    public void SceneFindReturnsNilForUnknownNames()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("find_missing.luau", """
            local Script = {}

            function Script:start()
                log.info("missing " .. tostring(scene.find("Nobody")))
                log.info("nameless " .. tostring(scene.name(9999)))
            end

            return Script
            """);
        harness.AddEntity("Finder", scriptId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("missing nil"));
        Assert.Equal(1, harness.CountLogs("nameless nil"));
    }

    [Fact]
    public void SceneEntityArgumentRejectsNonIntegers()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("bad_entity.luau", """
            local Script = {}

            function Script:start()
                scene.exists(1.5)
            end

            return Script
            """);
        harness.AddEntity("Finder", scriptId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        ScriptLogEntry error = SingleError(harness);
        Assert.Contains("scene.exists: argument 1 must be a positive integer entity id", error.Message);
    }

    [Fact]
    public void LogLevelsReachTheSink()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("logger.luau", """
            local Script = {}

            function Script:start()
                log.info("info message")
                log.warn("warn message")
                log.error("error message")
                print("printed")
            end

            return Script
            """);
        harness.AddEntity("Logger", scriptId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(ScriptLogLevel.Info, LevelOf(harness, "info message"));
        Assert.Equal(ScriptLogLevel.Warning, LevelOf(harness, "warn message"));
        Assert.Equal(ScriptLogLevel.Error, LevelOf(harness, "error message"));
        Assert.Equal(ScriptLogLevel.Info, LevelOf(harness, "printed"));
        ScriptLogEntry printed = harness.Logs.Find(entry => entry.Message == "printed")!;
        Assert.Equal("assets/scripts/logger.luau", printed.AssetPath);
        Assert.Equal("Logger", printed.EntityName);
    }

    private static ScriptLogEntry SingleError(ScriptTestHarness harness)
    {
        ScriptLogEntry? error = null;
        int count = 0;
        foreach (ScriptLogEntry entry in harness.Logs)
        {
            if (entry.Level == ScriptLogLevel.Error)
            {
                error = entry;
                count++;
            }
        }

        Assert.Equal(1, count);
        return error!;
    }

    private static ScriptLogLevel? LevelOf(ScriptTestHarness harness, string message)
    {
        foreach (ScriptLogEntry entry in harness.Logs)
        {
            if (entry.Message == message)
            {
                return entry.Level;
            }
        }

        return null;
    }
}
