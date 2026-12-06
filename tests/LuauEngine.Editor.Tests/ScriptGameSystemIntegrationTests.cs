using LuauEngine.Assets;
using LuauEngine.Gameplay;
using LuauEngine.Physics;
using LuauEngine.Rendering;
using LuauEngine.RunScene;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class ScriptGameSystemIntegrationTests
{
    private const double FrameSeconds = 1.0 / 60.0;

    [Fact]
    public void PhysicsVelocityImpulseAndRaycastWork()
    {
        using ScriptTestHarness harness = new(withPhysics: true);
        string scriptId = harness.AddScript("physics_api.luau", """
            local Script = {}

            function Script:fixed_update(dt)
                if self.ran then
                    return
                end

                self.ran = true
                physics.set_velocity(self.entity, vector.create(2, 0, 0))
                local velocity = physics.velocity(self.entity)
                log.info("velocity " .. velocity.x)
                physics.impulse(self.entity, vector.create(4, 0, 0))
                local after = physics.velocity(self.entity)
                log.info("after impulse " .. after.x)
                local hit, point, normal, distance = physics.raycast(
                    vector.create(5, 5, 0), vector.create(0, -1, 0), 100)
                log.info("hit " .. tostring(hit ~= nil) .. " y " .. (point and point.y or -1))
                local miss = physics.raycast(vector.create(5, 5, 0), vector.create(0, 1, 0), 1)
                log.info("miss " .. tostring(miss))
            end

            return Script
            """);
        Entity mover = harness.AddEntity("Mover", scriptId, new Vector3(0.0, 5.0, 0.0));
        harness.World.AddComponent(mover, new RigidbodyComponent { UseGravity = false, LinearDamping = 0.0 });
        harness.World.AddComponent(mover, new SphereColliderComponent());
        Entity ground = harness.AddEntity("Ground", position: new Vector3(0.0, -0.5, 0.0));
        harness.World.AddComponent(ground, new BoxColliderComponent { Size = new Vector3(20.0, 1.0, 20.0) });

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("velocity 2"));
        Assert.Equal(1, harness.CountLogs("after impulse 6"));
        Assert.Equal(1, harness.CountLogs("hit true y 0"));
        Assert.Equal(1, harness.CountLogs("miss nil"));
    }

    [Fact]
    public void PhysicsWithoutAWorldIsAnError()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("no_physics.luau", """
            local Script = {}

            function Script:start()
                physics.velocity(self.entity)
            end

            return Script
            """);
        harness.AddEntity("Mover", scriptId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        ScriptLogEntry error = harness.Logs.Single(entry => entry.Level == ScriptLogLevel.Error);
        Assert.Contains("physics.velocity: no physics world is running", error.Message);
    }

    [Fact]
    public void ContactEventsReachBothEntityScripts()
    {
        using ScriptTestHarness harness = new(withPhysics: true);
        string scriptId = harness.AddScript("contact.luau", """
            local Script = {}

            function Script:on_contact_began(other)
                log.info(self.name .. " contact " .. other)
            end

            return Script
            """);
        Entity sphere = harness.AddEntity("Sphere", scriptId, new Vector3(0.0, 2.0, 0.0));
        harness.World.AddComponent(sphere, new RigidbodyComponent());
        harness.World.AddComponent(sphere, new SphereColliderComponent());
        Entity ground = harness.AddEntity("Ground", scriptId, new Vector3(0.0, -0.5, 0.0));
        harness.World.AddComponent(ground, new BoxColliderComponent { Size = new Vector3(20.0, 1.0, 20.0) });

        harness.Loop.Start();
        harness.TickFrames(180);
        harness.Loop.Stop();

        string sphereMessage = "Sphere contact " + ground.Id;
        string groundMessage = "Ground contact " + sphere.Id;
        Assert.True(
            harness.CountLogs(sphereMessage) >= 1,
            "Expected log '" + sphereMessage + "' in " + Dump(harness));
        Assert.True(
            harness.CountLogs(groundMessage) >= 1,
            "Expected log '" + groundMessage + "' in " + Dump(harness));
    }

    [Fact]
    public void AudioPlayReturnsAHandleAndSourcesPlayAndStop()
    {
        using ScriptTestHarness harness = new(withAudio: true);
        WriteToneWav(harness, "audio/beep.wav");
        harness.Assets.Refresh();
        bool found = harness.Assets.TryGetId("assets/audio/beep.wav", out AssetId clipId);
        Assert.True(found);
        string scriptId = harness.AddScript("audio_api.luau", """
            local Script = {}

            function Script:start()
                local handle = audio.play("CLIP_ID", nil, 0.7, 1.2)
                log.info("handle positive " .. tostring(handle > 0))
                log.info("playing " .. tostring(audio.is_playing(handle)))
                audio.set_volume(handle, 0.4)
                audio.set_pitch(handle, 0.9)
                audio.stop(handle)
                log.info("stopped " .. tostring(not audio.is_playing(handle)))
                audio.play_source(self.entity)
                audio.stop_source(self.entity)
            end

            return Script
            """.Replace("CLIP_ID", clipId.ToString()));
        Entity entity = harness.AddEntity("Sound", scriptId);
        harness.World.AddComponent(entity, new AudioSourceComponent { ClipAssetId = clipId.ToString() });

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("handle positive true"));
        Assert.Equal(1, harness.CountLogs("playing true"));
        Assert.Equal(1, harness.CountLogs("stopped true"));
        Assert.DoesNotContain(harness.Logs, entry => entry.Level == ScriptLogLevel.Error);
    }

    [Fact]
    public void AudioWithoutASystemIsAnError()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("no_audio.luau", """
            local Script = {}

            function Script:start()
                audio.play("anything")
            end

            return Script
            """);
        harness.AddEntity("Sound", scriptId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        ScriptLogEntry error = harness.Logs.Single(entry => entry.Level == ScriptLogLevel.Error);
        Assert.Contains("audio.play: no audio system is running", error.Message);
    }

    [Fact]
    public void StateIsSharedAcrossScripts()
    {
        using ScriptTestHarness harness = new();
        string writerId = harness.AddScript("writer.luau", """
            local Writer = {}

            function Writer:start()
                state.set("score", 41)
                state.set("label", "héllo")
                state.set("flag", true)
            end

            return Writer
            """);
        string readerId = harness.AddScript("reader.luau", """
            local Reader = {}

            function Reader:update(dt)
                local score = state.get("score") or 0
                state.set("score", score + 1)
                log.info("score " .. state.get("score") .. " " .. state.get("label") ..
                    " " .. tostring(state.get("flag")) .. " " .. tostring(state.get("missing")))
            end

            return Reader
            """);
        harness.AddEntity("AWriter", writerId);
        harness.AddEntity("ZReader", readerId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("score 42 héllo true nil"));
    }

    [Fact]
    public void RenderTintReachesTheExtractorOutput()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("tinter.luau", """
            local Script = {}

            function Script:start()
                render.set_color(self.entity, "#FF0000")
            end

            return Script
            """);
        Entity entity = harness.AddEntity("Tinted", scriptId);
        harness.World.AddComponent(entity, new MeshRendererComponent());

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        RenderFrameRequest request = SceneRenderExtractor.Extract(harness.World, null, null, 100, 100, false);
        RenderItem item = request.Items.Single();
        Assert.Equal(SceneRenderExtractor.DefaultBaseColor.X, item.BaseColor.X, precision: 4);
        Assert.Equal(0f, item.BaseColor.Y, precision: 4);
        Assert.Equal(0f, item.BaseColor.Z, precision: 4);
    }

    [Fact]
    public void RenderSetColorRejectsBadHex()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("bad_color.luau", """
            local Script = {}

            function Script:start()
                render.set_color(self.entity, "red")
            end

            return Script
            """);
        harness.AddEntity("Tinted", scriptId);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        ScriptLogEntry error = harness.Logs.Single(entry => entry.Level == ScriptLogLevel.Error);
        Assert.Contains("render.set_color: argument 2 must be a '#RRGGBB' color", error.Message);
    }

    [Fact]
    public void ColorTintIsRejectedInSavedScenes()
    {
        SceneDocument document = new();
        SceneObject sceneObject = document.CreateObject("Tinted");
        sceneObject.AddComponent(new ColorTintComponent());

        SceneSerializationException exception = Assert.Throws<SceneSerializationException>(
            () => SceneValidator.Validate(document));
        Assert.Contains("runtime-generated", exception.Message);
    }

    [Fact]
    public void TapBetweenFixedStepsIsSeenOnceInFixedUpdateAndOnceInUpdate()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("tapper.luau", """
            local Script = {}

            function Script:update(dt)
                if input.action_pressed("jump") then
                    log.info("frame edge")
                end
            end

            function Script:fixed_update(dt)
                if input.action_pressed("jump") then
                    log.info("fixed latch")
                end
            end

            return Script
            """);
        harness.AddEntity("Tapper", scriptId);

        harness.Loop.Start();
        harness.Input.KeyDown(LuauEngine.Runtime.Key.Space);
        harness.TickFrames(1, 0.010);
        harness.Input.KeyUp(LuauEngine.Runtime.Key.Space);
        harness.TickFrames(1, 0.010);
        harness.TickFrames(3);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("frame edge"));
        Assert.Equal(1, harness.CountLogs("fixed latch"));
    }

    [Fact]
    public void RunSceneMovesAnEntityAndReportsScriptLogs()
    {
        using TempAssetProject project = new();
        WriteMovementProject(project, broken: false);
        RunSceneOptions options = new(
            Path.Combine(project.AssetsPath, "scenes", "main.scene"),
            Frames: 60,
            FramesPerSecond: 60,
            ProjectRoot: null,
            InputScriptPath: Path.Combine(project.AssetsPath, "input.json"),
            OutputPath: null,
            Width: 64,
            Height: 64);

        RunSceneReport report = SceneRunner.Run(options);

        ObjectPosition player = report.Objects.Single(entry => entry.Name == "Player");
        Assert.True(player.Position.X > 1.0, "Player should have moved right, got " + player.Position.X);
        Assert.Empty(report.ScriptErrors);
        Assert.Contains(report.ScriptLogs, entry => entry.Message.Contains("player script running"));
    }

    [Fact]
    public void RunSceneReportsScriptErrorsWithoutFailingTheRun()
    {
        using TempAssetProject project = new();
        WriteMovementProject(project, broken: true);
        RunSceneOptions options = new(
            Path.Combine(project.AssetsPath, "scenes", "main.scene"),
            Frames: 10,
            FramesPerSecond: 60,
            ProjectRoot: null,
            InputScriptPath: null,
            OutputPath: null,
            Width: 64,
            Height: 64);

        RunSceneReport report = SceneRunner.Run(options);

        Assert.Empty(report.FailedSystems);
        ScriptLogMessage error = report.ScriptErrors.Single();
        Assert.Equal("assets/scripts/player_movement.luau", error.AssetPath);
        Assert.Equal("Player", error.EntityName);
        Assert.Contains("player_movement.luau", error.Message);
    }

    private static void WriteMovementProject(TempAssetProject project, bool broken)
    {
        string scriptSource = broken
            ? """
              local Player = {}

              function Player:start()
                  local missing = nil
                  return missing.value
              end

              return Player
              """
            : """
              local Player = { speed = 6 }

              function Player:start()
                  print("player script running")
              end

              function Player:update(dt)
                  local move = input.axis("move")
                  transform.translate(self.entity, vector.create(move.x, 0, move.y) * (self.speed * dt))
              end

              return Player
              """;
        project.WriteAsset("scripts/player_movement.luau", scriptSource.Replace("            ", ""));
        AssetDatabase database = new(project.RootPath);
        database.Refresh();
        bool found = database.TryGetId("assets/scripts/player_movement.luau", out AssetId scriptId);
        Assert.True(found);
        project.WriteAsset("scenes/main.scene", """
            {
              "formatVersion": 1,
              "objects": [
                {
                  "id": "a9811e93-9a84-4d0e-acbc-5e7ecdfbd5ab",
                  "parentId": null,
                  "name": "Player",
                  "components": [
                    {
                      "type": "transform",
                      "version": 1,
                      "data": {
                        "position": { "x": 0, "y": 1, "z": 0 },
                        "rotationDegrees": { "x": 0, "y": 0, "z": 0 },
                        "scale": { "x": 1, "y": 1, "z": 1 }
                      }
                    },
                    {
                      "type": "script",
                      "version": 1,
                      "data": {
                        "scriptAssetId": "SCRIPT_ID"
                      }
                    }
                  ]
                }
              ]
            }
            """.Replace("SCRIPT_ID", scriptId.ToString()));
        project.WriteAsset("input.json", """
            [
              { "frame": 0, "key": "D", "down": true },
              { "frame": 30, "key": "D", "down": false }
            ]
            """);
    }

    private static void WriteToneWav(ScriptTestHarness harness, string relativePath)
    {
        const int sampleRate = 8000;
        const int sampleCount = 80;
        byte[] samples = new byte[sampleCount * 2];
        for (int index = 0; index < sampleCount; index++)
        {
            short value = (short)(Math.Sin(index * 0.5) * 10000);
            byte[] bytes = BitConverter.GetBytes(value);
            samples[index * 2] = bytes[0];
            samples[(index * 2) + 1] = bytes[1];
        }

        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream);
        int blockAlign = 2;
        byte[] format = new byte[16];
        BitConverter.GetBytes((ushort)1).CopyTo(format, 0);
        BitConverter.GetBytes((ushort)1).CopyTo(format, 2);
        BitConverter.GetBytes(sampleRate).CopyTo(format, 4);
        BitConverter.GetBytes(sampleRate * blockAlign).CopyTo(format, 8);
        BitConverter.GetBytes((ushort)blockAlign).CopyTo(format, 12);
        BitConverter.GetBytes((ushort)16).CopyTo(format, 14);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(4 + 8 + format.Length + 8 + samples.Length);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        writer.Write(format.Length);
        writer.Write(format);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        writer.Write(samples.Length);
        writer.Write(samples);
        writer.Flush();
        harness.WriteAssetBytes(relativePath, stream.ToArray());
    }

    private static string Dump(ScriptTestHarness harness)
    {
        return string.Join(" | ", harness.Logs.Select(entry => entry.Message));
    }
}
