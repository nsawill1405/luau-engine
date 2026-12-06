using LuauEngine.Gameplay;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using Xunit;
using Vector2 = System.Numerics.Vector2;

namespace LuauEngine.Editor.Tests;

public sealed class ScriptGameSystemMouseApiTests
{
    [Fact]
    public void MousePositionDeltaWheelAndScreenSizeReachScripts()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("mouse_reader.luau", """
            local Script = {}

            function Script:update(dt)
                local x, y = input.mouse_position()
                local dx, dy = input.mouse_delta()
                local width, height = input.screen_size()
                log.info("position " .. x .. "," .. y)
                log.info("delta " .. dx .. "," .. dy)
                log.info("wheel " .. input.wheel())
                log.info("wheel x " .. input.wheel_x())
                local nx, ny = input.mouse_normalized_position()
                log.info("normalized ok " .. tostring(math.abs(nx - 0.1375) < 0.001 and math.abs(ny - 0.075) < 0.001))
                log.info("inside " .. tostring(input.mouse_in_viewport()))
                log.info("screen " .. width .. "," .. height)
            end

            return Script
            """);
        harness.AddEntity("Reader", scriptId);
        harness.Input.SetScreenSize(new Vector2(800f, 600f));

        harness.Loop.Start();
        harness.Input.MouseMove(new Vector2(100f, 50f));
        harness.Input.MouseMove(new Vector2(110f, 45f));
        harness.Input.MouseWheel2D(1.0, 2.0);
        harness.TickFrames(1);
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(2, harness.CountLogs("position 110,45"));
        Assert.Equal(1, harness.CountLogs("delta 10,-5"));
        Assert.Equal(1, harness.CountLogs("wheel 2"));
        Assert.Equal(1, harness.CountLogs("wheel x 1"));
        Assert.Equal(2, harness.CountLogs("normalized ok true"));
        Assert.Equal(2, harness.CountLogs("inside true"));
        Assert.Equal(1, harness.CountLogs("delta 0,0"));
        Assert.Equal(1, harness.CountLogs("wheel 0"));
        Assert.Equal(2, harness.CountLogs("screen 800,600"));
    }

    [Fact]
    public void MouseDownAndPressedFollowTheButtons()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("mouse_buttons.luau", """
            local Script = {}

            function Script:update(dt)
                log.info("left down " .. tostring(input.mouse_down("left")))
                log.info("left pressed " .. tostring(input.mouse_pressed("left")))
                log.info("right down " .. tostring(input.mouse_down("right")))
                log.info("middle down " .. tostring(input.mouse_down("middle")))
            end

            return Script
            """);
        harness.AddEntity("Reader", scriptId);

        harness.Loop.Start();
        harness.Input.MouseButtonDown(MouseButton.Left);
        harness.Input.MouseButtonDown(MouseButton.Middle);
        harness.TickFrames(1);
        harness.TickFrames(1);
        harness.Input.MouseButtonUp(MouseButton.Left);
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(2, harness.CountLogs("left down true"));
        Assert.Equal(1, harness.CountLogs("left down false"));
        Assert.Equal(1, harness.CountLogs("left pressed true"));
        Assert.Equal(2, harness.CountLogs("left pressed false"));
        Assert.Equal(3, harness.CountLogs("right down false"));
        Assert.Equal(3, harness.CountLogs("middle down true"));
    }

    [Fact]
    public void ClickBetweenFixedStepsIsSeenOnceInFixedUpdateAndOnceInUpdate()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("clicker.luau", """
            local Script = {}

            function Script:update(dt)
                if input.mouse_pressed("left") then
                    log.info("frame edge")
                end
            end

            function Script:fixed_update(dt)
                if input.mouse_pressed("left") then
                    log.info("fixed latch")
                end
            end

            return Script
            """);
        harness.AddEntity("Clicker", scriptId);

        harness.Loop.Start();
        // 10 ms frames: the click lands in a frame with no fixed step, the latch carries it to the next one
        harness.Input.MouseButtonDown(MouseButton.Left);
        harness.TickFrames(1, 0.010);
        harness.Input.MouseButtonUp(MouseButton.Left);
        harness.TickFrames(1, 0.010);
        harness.TickFrames(3);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("frame edge"));
        Assert.Equal(1, harness.CountLogs("fixed latch"));
    }

    [Fact]
    public void MouseRayUsesTheActiveCameraAndBackForwardButtonsWork()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("mouse_ray.luau", """
            local Script = {}

            function Script:start()
                local origin, direction = input.mouse_ray()
                log.info("ray forward " .. tostring(math.abs(direction.z - 1) < 0.001))
                log.info("ray near " .. tostring(origin.z > 0.05 and origin.z < 0.15))
                log.info("back down " .. tostring(input.mouse_down("back")))
                log.info("forward down " .. tostring(input.mouse_down("forward")))
            end

            return Script
            """);
        harness.AddEntity("Reader", scriptId);
        Entity camera = harness.AddEntity("Camera");
        harness.World.AddComponent(camera, new CameraComponent());
        harness.Input.SetScreenSize(new Vector2(800f, 600f));
        harness.Input.MouseMove(new Vector2(400f, 300f));
        harness.Input.MouseButtonDown(MouseButton.Back);
        harness.Input.MouseButtonDown(MouseButton.Forward);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("ray forward true"));
        Assert.Equal(1, harness.CountLogs("ray near true"));
        Assert.Equal(1, harness.CountLogs("back down true"));
        Assert.Equal(1, harness.CountLogs("forward down true"));
    }

    [Theory]
    [InlineData("mouse_down", "Left")]
    [InlineData("mouse_pressed", "LEFT")]
    [InlineData("mouse_pressed", "")]
    public void UnknownMouseButtonNameIsAnError(string functionName, string buttonName)
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("bad_button.luau",
            "local Script = {}\n" +
            "function Script:start()\n" +
            "    input." + functionName + "(\"" + buttonName + "\")\n" +
            "end\n" +
            "return Script\n");
        harness.AddEntity("Reader", scriptId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        ScriptLogEntry error = Assert.Single(harness.Logs, entry => entry.Level == ScriptLogLevel.Error);
        Assert.Contains("input." + functionName, error.Message);
        Assert.Contains("'" + buttonName + "'", error.Message);
        Assert.Contains("left, right, middle, back or forward", error.Message);
    }

    [Fact]
    public void LogEntriesCarryFrameAndFixedStepNumbers()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("frame_logger.luau", """
            local Script = {}

            function Script:start()
                log.info("started")
            end

            function Script:fixed_update(dt)
                log.info("fixed " .. time.frame())
            end

            function Script:update(dt)
                log.info("update " .. time.frame())
            end

            return Script
            """);
        harness.AddEntity("Logger", scriptId);

        harness.Loop.Start();
        harness.TickFrames(2, 1.0 / 30.0);
        harness.Loop.Stop();

        ScriptLogEntry started = Assert.Single(harness.Logs, entry => entry.Message == "started");
        Assert.Equal(0, started.Frame);
        Assert.Equal(0, started.FixedStep);

        // 30 fps frames run two 60 Hz fixed steps each
        ScriptLogEntry[] fixedLogs = harness.Logs.Where(entry => entry.Message.StartsWith("fixed")).ToArray();
        long[] fixedSteps = fixedLogs.Select(entry => entry.FixedStep).ToArray();
        long[] fixedFrames = fixedLogs.Select(entry => entry.Frame).ToArray();
        Assert.Equal(new long[] { 1, 2, 3, 4 }, fixedSteps);
        Assert.Equal(new long[] { 1, 1, 2, 2 }, fixedFrames);

        ScriptLogEntry secondUpdate = Assert.Single(harness.Logs, entry => entry.Message == "update 2");
        Assert.Equal(2, secondUpdate.Frame);
        Assert.Equal(4, secondUpdate.FixedStep);
    }
}
