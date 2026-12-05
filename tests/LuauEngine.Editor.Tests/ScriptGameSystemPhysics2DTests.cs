using LuauEngine.Gameplay;
using LuauEngine.Physics.TwoD;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class ScriptGameSystemPhysics2DTests
{
    [Fact]
    public void VelocityImpulseRaycastAndOverlapsWork()
    {
        using Script2DTestHarness harness = new();
        string scriptId = harness.AddScript("physics2d_api.luau", """
            local Script = {}

            function Script:fixed_update(dt)
                if self.ran then
                    return
                end

                self.ran = true
                physics2d.set_velocity(self.entity, vector.create(2, 0, 99))
                local velocity = physics2d.velocity(self.entity)
                log.info("velocity " .. velocity.x .. "," .. velocity.y .. "," .. velocity.z)
                physics2d.impulse(self.entity, vector.create(4, 0, 0))
                local after = physics2d.velocity(self.entity)
                log.info("after impulse " .. after.x)
                local hit, point, normal, distance = physics2d.raycast(
                    vector.create(5, 5, 0), vector.create(0, -1, 0), 100)
                log.info("hit " .. tostring(hit ~= nil) .. " y " .. (point and point.y or -1))
                local box = physics2d.overlap_box(vector.create(0, 0, 0), vector.create(4, 4, 0))
                log.info("box hits " .. #box)
                local circle = physics2d.overlap_circle(vector.create(0, 0, 0), 2)
                log.info("circle hits " .. #circle)
            end

            return Script
            """);
        Entity mover = harness.AddEntity("Mover", scriptId, new Vector3(10.0, 5.0, 0.0));
        harness.World.AddComponent(mover, new Rigidbody2DComponent { GravityScale = 0.0, LinearDamping = 0.0 });
        harness.World.AddComponent(mover, new CircleCollider2DComponent());
        Entity ground = harness.AddEntity("Ground", position: new Vector3(0.0, -0.5, 0.0));
        harness.World.AddComponent(ground, new BoxCollider2DComponent { Size = new Vector2(40.0, 1.0) });

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("velocity 2,0,0"));
        Assert.Equal(1, harness.CountLogs("after impulse 6"));
        Assert.Equal(1, harness.CountLogs("hit true y 0"));
        Assert.Equal(1, harness.CountLogs("box hits 1"));
        Assert.Equal(1, harness.CountLogs("circle hits 1"));
    }

    [Fact]
    public void Physics2DWithoutAWorldIsAnError()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("no_physics2d.luau", """
            local Script = {}

            function Script:start()
                physics2d.velocity(self.entity)
            end

            return Script
            """);
        harness.AddEntity("Mover", scriptId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        ScriptLogEntry error = harness.Logs.Single(entry => entry.Level == ScriptLogLevel.Error);
        Assert.Contains("physics2d.velocity: no 2D physics world is running", error.Message);
    }

    [Fact]
    public void Contact2DEventsReachBothEntityScripts()
    {
        using Script2DTestHarness harness = new();
        string scriptId = harness.AddScript("contact2d.luau", """
            local Script = {}

            function Script:on_contact_began(other)
                log.info(self.name .. " contact " .. other)
            end

            return Script
            """);
        Entity ball = harness.AddEntity("Ball", scriptId, new Vector3(0.0, 2.0, 0.0));
        harness.World.AddComponent(ball, new Rigidbody2DComponent());
        harness.World.AddComponent(ball, new CircleCollider2DComponent());
        Entity ground = harness.AddEntity("Ground", scriptId, new Vector3(0.0, -0.5, 0.0));
        harness.World.AddComponent(ground, new BoxCollider2DComponent { Size = new Vector2(40.0, 1.0) });

        harness.Loop.Start();
        harness.TickFrames(180);
        harness.Loop.Stop();

        string ballMessage = "Ball contact " + ground.Id;
        string groundMessage = "Ground contact " + ball.Id;
        Assert.True(harness.CountLogs(ballMessage) >= 1, "missing '" + ballMessage + "'");
        Assert.True(harness.CountLogs(groundMessage) >= 1, "missing '" + groundMessage + "'");
    }

    private sealed class Script2DTestHarness : IDisposable
    {
        private readonly ScriptTestHarness inner;

        public Script2DTestHarness()
        {
            Physics2D = new PhysicsWorld2D();
            inner = new ScriptTestHarness(physics2D: Physics2D);
        }

        public PhysicsWorld2D Physics2D { get; }

        public EcsWorld World => inner.World;

        public LuauEngine.Runtime.GameLoop Loop => inner.Loop;

        public List<ScriptLogEntry> Logs => inner.Logs;

        public string AddScript(string fileName, string source)
        {
            return inner.AddScript(fileName, source);
        }

        public Entity AddEntity(string name, string? scriptAssetId = null, Vector3? position = null)
        {
            return inner.AddEntity(name, scriptAssetId, position);
        }

        public void TickFrames(int count)
        {
            inner.TickFrames(count);
        }

        public int CountLogs(string message)
        {
            return inner.CountLogs(message);
        }

        public void Dispose()
        {
            inner.Dispose();
        }
    }
}
