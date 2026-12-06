using LuauEngine.Gameplay;
using LuauEngine.Rendering;
using LuauEngine.Scene;
using Xunit;
using SceneVector3 = LuauEngine.Scene.Vector3;
using Vector3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Tests;

public sealed class ParticleTests
{
    [Fact]
    public void EmitterSerializesAndRoundTrips()
    {
        SceneDocument scene = new();
        scene.CreateObject("Fountain").AddComponent(new ParticleEmitterComponent
        {
            Enabled = false,
            EmissionRate = 7.5,
            Lifetime = 2.5,
            Speed = 4.5,
            SpreadDegrees = 60.0,
            StartSize = 0.5,
            EndSize = 0.1,
            StartColor = "#112233",
            EndColor = "#445566",
            Gravity = -5.0,
            MaxParticles = 100
        });

        string json = SceneSerializer.Serialize(scene);
        ParticleEmitterComponent loaded = SceneSerializer.Deserialize(json)
            .Objects[0].GetComponent<ParticleEmitterComponent>()!;

        Assert.Contains("\"type\": \"particleEmitter\"", json);
        Assert.False(loaded.Enabled);
        Assert.Equal(7.5, loaded.EmissionRate);
        Assert.Equal(2.5, loaded.Lifetime);
        Assert.Equal(4.5, loaded.Speed);
        Assert.Equal(60.0, loaded.SpreadDegrees);
        Assert.Equal(0.5, loaded.StartSize);
        Assert.Equal(0.1, loaded.EndSize);
        Assert.Equal("#112233", loaded.StartColor);
        Assert.Equal("#445566", loaded.EndColor);
        Assert.Equal(-5.0, loaded.Gravity);
        Assert.Equal(100, loaded.MaxParticles);
    }

    [Fact]
    public void EmitterDefaultsPassValidation()
    {
        SceneDocument scene = new();
        scene.CreateObject("Fountain").AddComponent(new ParticleEmitterComponent());

        SceneValidator.Validate(scene);
    }

    [Theory]
    [InlineData(-1.0, 1.2, 64, "#FFE066")]
    [InlineData(20.0, 0.0, 64, "#FFE066")]
    [InlineData(20.0, -2.0, 64, "#FFE066")]
    [InlineData(20.0, 1.2, 0, "#FFE066")]
    [InlineData(20.0, 1.2, 513, "#FFE066")]
    [InlineData(20.0, 1.2, 64, "red")]
    [InlineData(20.0, 1.2, 64, "#12345")]
    [InlineData(double.NaN, 1.2, 64, "#FFE066")]
    public void RejectsInvalidEmitterValues(double rate, double lifetime, int maxParticles, string color)
    {
        SceneDocument scene = new();
        scene.CreateObject("Fountain").AddComponent(new ParticleEmitterComponent
        {
            EmissionRate = rate,
            Lifetime = lifetime,
            MaxParticles = maxParticles,
            StartColor = color
        });

        Assert.Throws<SceneSerializationException>(() => SceneValidator.Validate(scene));
    }

    [Fact]
    public void EmitsDeterministicMovingSpritesOverTime()
    {
        SceneDocument document = new();
        SceneObject emitterObject = RenderTestScene.AddObject(document, "Fountain", SceneVector3.Zero);
        emitterObject.AddComponent(new ParticleEmitterComponent
        {
            EmissionRate = 20.0,
            Lifetime = 1.2,
            Speed = 3.0
        });

        RenderFrameRequest early = SceneRenderExtractor.Extract(
            document, null, null, 64, 64, false, elapsedSeconds: 0.25);
        RenderFrameRequest late = SceneRenderExtractor.Extract(
            document, null, null, 64, 64, false, elapsedSeconds: 1.0);
        RenderFrameRequest lateAgain = SceneRenderExtractor.Extract(
            document, null, null, 64, 64, false, elapsedSeconds: 1.0);

        Assert.True(early.Sprites.Count >= 3, "a quarter second at rate 20 spawns several, got " + early.Sprites.Count);
        Assert.True(late.Sprites.Count > early.Sprites.Count, "more accumulate over time");
        Assert.Equal(late.Sprites.Count, lateAgain.Sprites.Count);
        Vector3 first = late.Sprites[0].World.Translation;
        Vector3 firstAgain = lateAgain.Sprites[0].World.Translation;
        Assert.Equal(first, firstAgain);
        float earlyTravel = 0f;
        foreach (RenderSprite sprite in early.Sprites)
        {
            earlyTravel += sprite.World.Translation.Length();
        }

        float lateTravel = 0f;
        foreach (RenderSprite sprite in late.Sprites)
        {
            lateTravel += sprite.World.Translation.Length();
        }

        Assert.True(lateTravel > earlyTravel * 2,
            "particles fly outward as the clock advances: " + earlyTravel + " -> " + lateTravel);
    }

    [Fact]
    public void DisabledEmitterEmitsNothing()
    {
        SceneDocument document = new();
        SceneObject emitterObject = RenderTestScene.AddObject(document, "Fountain", SceneVector3.Zero);
        emitterObject.AddComponent(new ParticleEmitterComponent { Enabled = false });

        RenderFrameRequest request = SceneRenderExtractor.Extract(
            document, null, null, 64, 64, false, elapsedSeconds: 2.0);

        Assert.Empty(request.Sprites);
    }

    [Fact]
    public void ParticlesDrawVisiblePixelsOnGpu()
    {
        const int width = 320;
        const int height = 180;
        SceneDocument document = new();
        SceneObject emitterObject = RenderTestScene.AddObject(document, "Fountain", SceneVector3.Zero);
        emitterObject.AddComponent(new ParticleEmitterComponent
        {
            EmissionRate = 40.0,
            Lifetime = 1.5,
            Speed = 1.0,
            SpreadDegrees = 15.0,
            StartSize = 0.6,
            EndSize = 0.3,
            StartColor = "#FFE066",
            EndColor = "#FF5500",
            Gravity = 0.0
        });

        RenderFrameRequest request = SceneRenderExtractor.Extract(
            document, null, null, width, height, false, elapsedSeconds: 1.0);
        Assert.True(request.Sprites.Count >= 10, "expected a crowd of live particles, got " + request.Sprites.Count);
        using SceneRenderer renderer = new(width, height);

        RenderedFrame frame = renderer.Render(request);

        int brightPixels = 0;
        for (int index = 0; index < frame.RgbaPixels.Length; index += 4)
        {
            bool bright = frame.RgbaPixels[index] > 120 && frame.RgbaPixels[index + 1] > 80;
            if (bright)
            {
                brightPixels++;
            }
        }

        Assert.True(brightPixels > 40, "particles cover visible pixels, got " + brightPixels);
    }

    [Fact]
    public void LuauParticleApiMutatesTheEmitter()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("fountain.luau", """
            local Script = {}

            function Script:start()
                particles.set_rate(self.entity, 55)
            end

            function Script:update(dt)
                particles.set_enabled(self.entity, false)
            end

            return Script
            """);
        Entity entity = harness.AddEntity("Fountain");
        harness.World.AddComponent(entity, new ParticleEmitterComponent());
        harness.World.AddComponent(entity, new ScriptComponent { ScriptAssetId = scriptId });
        harness.Loop.Start();
        harness.TickFrames(2);

        ParticleEmitterComponent emitter = harness.World.GetComponent<ParticleEmitterComponent>(entity);
        Assert.Equal(55.0, emitter.EmissionRate);
        Assert.False(emitter.Enabled);
        harness.Loop.Stop();
    }

    [Fact]
    public void LuauParticleApiRejectsBadInput()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("bad.luau", """
            local Script = {}

            function Script:start()
                particles.set_rate(self.entity, -5)
            end

            return Script
            """);
        Entity entity = harness.AddEntity("Fountain");
        harness.World.AddComponent(entity, new ParticleEmitterComponent());
        harness.World.AddComponent(entity, new ScriptComponent { ScriptAssetId = scriptId });
        harness.Loop.Start();
        harness.TickFrames(2);

        ParticleEmitterComponent emitter = harness.World.GetComponent<ParticleEmitterComponent>(entity);
        Assert.Equal(20.0, emitter.EmissionRate);
        Assert.Contains(harness.Logs, entry => entry.Level == ScriptLogLevel.Error);
        harness.Loop.Stop();
    }
}
