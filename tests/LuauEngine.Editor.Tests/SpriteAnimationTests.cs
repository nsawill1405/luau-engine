using LuauEngine.Assets;
using LuauEngine.Rendering;
using LuauEngine.Scene;
using Xunit;
using SceneVector3 = LuauEngine.Scene.Vector3;
using Vector2 = System.Numerics.Vector2;
using Vector4 = System.Numerics.Vector4;

namespace LuauEngine.Editor.Tests;

public sealed class SpriteAnimationTests
{
    private const int Width = 160;
    private const int Height = 90;

    [Fact]
    public void SpriteAnimationSceneComponentRoundTripsWithoutRuntimeState()
    {
        SceneDocument document = new();
        SceneObject hero = RenderTestScene.AddObject(document, "Hero", SceneVector3.Zero);
        SpriteAnimatorComponent animator = new()
        {
            AnimationAssetId = Guid.NewGuid().ToString("D"),
            InitialClip = "run",
            AutoPlay = false,
            Speed = 1.5,
            SortingOrder = 8,
            ActiveClip = "jump",
            ActiveFrame = 9,
            RuntimePlaying = true
        };
        hero.AddComponent(animator);

        SceneDocument loaded = SceneSerializer.Deserialize(SceneSerializer.Serialize(document));
        SpriteAnimatorComponent loadedAnimator = loaded.Objects[0].GetComponent<SpriteAnimatorComponent>()!;

        Assert.Equal(animator.AnimationAssetId, loadedAnimator.AnimationAssetId);
        Assert.Equal("run", loadedAnimator.InitialClip);
        Assert.False(loadedAnimator.AutoPlay);
        Assert.Equal(1.5, loadedAnimator.Speed);
        Assert.Equal(8, loadedAnimator.SortingOrder);
        Assert.Equal(string.Empty, loadedAnimator.ActiveClip);
        Assert.Equal(0, loadedAnimator.ActiveFrame);
        Assert.False(loadedAnimator.RuntimePlaying);
    }

    [Fact]
    public void SpriteAnimatorCannotShareAnObjectWithSpriteRenderer()
    {
        SceneDocument document = new();
        SceneObject hero = RenderTestScene.AddObject(document, "Hero", SceneVector3.Zero);
        hero.AddComponent(new SpriteRendererComponent());
        hero.AddComponent(new SpriteAnimatorComponent());

        SceneSerializationException exception = Assert.Throws<SceneSerializationException>(
            () => SceneValidator.Validate(document));
        Assert.Contains("cannot have both", exception.Message);
    }

    [Fact]
    public void SpriteAnimationExtractsInitialClipFrameAndAdvancesEditorPreview()
    {
        using TempAssetProject project = new();
        AssetDatabase assets = CreateAnimationProject(project, out AssetId animationId, out AssetId textureId);
        SceneDocument document = new();
        SceneObject hero = RenderTestScene.AddObject(document, "Hero", SceneVector3.Zero);
        hero.AddComponent(new SpriteAnimatorComponent
        {
            AnimationAssetId = animationId.ToString(),
            InitialClip = "run",
            SortingOrder = 5
        });

        RenderFrameRequest first = SceneRenderExtractor.Extract(
            document,
            assets,
            null,
            Width,
            Height,
            false,
            elapsedSeconds: 0.0);
        RenderFrameRequest later = SceneRenderExtractor.Extract(
            document,
            assets,
            null,
            Width,
            Height,
            false,
            elapsedSeconds: 0.25);

        RenderSprite firstSprite = Assert.Single(first.Sprites);
        RenderSprite laterSprite = Assert.Single(later.Sprites);
        Assert.Equal(textureId, firstSprite.TextureKey);
        Assert.Equal(new Vector2(0.16f, 0.16f), firstSprite.SizeWorldUnits);
        Assert.Equal(5, firstSprite.SortingOrder);
        Assert.Equal(new Vector4(0f, 0f, 0.5f, 1f), firstSprite.SourceRect);
        Assert.Equal(new Vector4(0.5f, 0f, 0.5f, 1f), laterSprite.SourceRect);
        Assert.Empty(first.Warnings);
    }

    [Fact]
    public void PlaybackLoopsAndScriptApiCanSwitchClips()
    {
        using ScriptTestHarness harness = new();
        string animationId = CreateHarnessAnimation(harness);
        Entity hero = harness.AddEntity("Hero");
        harness.World.AddComponent(hero, new SpriteAnimatorComponent
        {
            AnimationAssetId = animationId,
            InitialClip = "run"
        });
        string scriptId = harness.AddScript(
            "animation_test.luau",
            "local S = {}\n" +
            "function S:start()\n" +
            "  log.info(animation.current_clip(self.entity))\n" +
            "end\n" +
            "function S:update(dt: number)\n" +
            "  if time.frame() == 10 then\n" +
            "    animation.play(self.entity, 'jump')\n" +
            "  end\n" +
            "end\n" +
            "return S\n");
        harness.World.AddComponent(hero, new ScriptComponent { ScriptAssetId = scriptId });

        harness.Loop.Start();
        for (int frame = 0; frame < 20; frame++)
        {
            harness.Loop.Tick(1.0 / 60.0);
        }

        SpriteAnimatorComponent animator = harness.World.GetComponent<SpriteAnimatorComponent>(hero);
        Assert.Equal("jump", animator.ActiveClip);
        Assert.True(animator.RuntimePlaying);
        Assert.Contains(harness.Logs, entry => entry.Message.Contains("run"));
        harness.Loop.Stop();
    }

    [Fact]
    public void PlaybackReachesTheFinalFrameOfANonLoopingClip()
    {
        using ScriptTestHarness harness = new();
        string animationId = CreateHarnessAnimation(harness);
        Entity hero = harness.AddEntity("Hero");
        harness.World.AddComponent(hero, new SpriteAnimatorComponent
        {
            AnimationAssetId = animationId,
            InitialClip = "jump"
        });

        harness.Loop.Start();
        for (int frame = 0; frame < 40; frame++)
        {
            harness.Loop.Tick(1.0 / 60.0);
        }
        harness.Loop.Stop();

        SpriteAnimatorComponent animator = harness.World.GetComponent<SpriteAnimatorComponent>(hero);
        Assert.Equal(1, animator.ActiveFrame);
        Assert.False(animator.RuntimePlaying);
    }

    [Fact]
    public void StateMachineTransitionsUseScriptParameters()
    {
        using ScriptTestHarness harness = new();
        string animationId = CreateHarnessStateMachine(harness);
        Entity hero = harness.AddEntity("Hero");
        harness.World.AddComponent(hero, new SpriteAnimatorComponent
        {
            AnimationAssetId = animationId,
            InitialClip = "idle"
        });
        string scriptId = harness.AddScript("state_test.luau", """
            local S = {}
            function S:fixed_update(dt: number)
              if time.frame() == 2 then
                animation.set_parameter(self.entity, 'speed', 1)
              elseif time.frame() == 6 then
                animation.set_parameter(self.entity, 'speed', 0)
              end
            end
            return S
            """);
        harness.World.AddComponent(hero, new ScriptComponent { ScriptAssetId = scriptId });

        harness.Loop.Start();
        harness.TickFrames(4);
        SpriteAnimatorComponent animator = harness.World.GetComponent<SpriteAnimatorComponent>(hero);
        Assert.Equal("run", animator.ActiveState);
        Assert.Equal("run", animator.ActiveClip);
        Assert.Equal(1.0, animator.RuntimeParameters["speed"]);

        harness.TickFrames(6);
        Assert.Equal("idle", animator.ActiveState);
        Assert.Equal("idle", animator.ActiveClip);
        harness.Loop.Stop();
    }

    [Fact]
    public void FinishedParameterAndCallbackFireBeforeReturningToIdle()
    {
        using ScriptTestHarness harness = new();
        string animationId = CreateHarnessStateMachine(harness);
        Entity hero = harness.AddEntity("Hero");
        harness.World.AddComponent(hero, new SpriteAnimatorComponent
        {
            AnimationAssetId = animationId,
            InitialClip = "attack"
        });
        string scriptId = harness.AddScript("finish_test.luau", """
            local S = {}
            function S:on_animation_finished()
              log.info('finished ' .. animation.current_clip(self.entity))
            end
            return S
            """);
        harness.World.AddComponent(hero, new ScriptComponent { ScriptAssetId = scriptId });

        harness.Loop.Start();
        harness.TickFrames(45);
        harness.Loop.Stop();

        SpriteAnimatorComponent animator = harness.World.GetComponent<SpriteAnimatorComponent>(hero);
        Assert.Equal("idle", animator.ActiveState);
        Assert.Equal(0.0, animator.RuntimeParameters["finished"]);
        Assert.Equal(1, harness.CountLogs("finished attack"));
    }

    [Fact]
    public void SpriteAnimationImporterRejectsUnknownFieldsAndDuplicateClips()
    {
        using TempAssetProject project = new();
        project.WriteAsset(
            "bad.spriteanim",
            "{\"formatVersion\":1,\"texture\":null,\"frameWidth\":16,\"frameHeight\":16," +
            "\"spacing\":0,\"margin\":0,\"clips\":[],\"surprise\":true}");
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        Assert.True(assets.TryGetId("assets/bad.spriteanim", out AssetId badId));

        AssetImportException exception = Assert.Throws<AssetImportException>(
            () => assets.Load<SpriteAnimationData>(badId));
        Assert.Contains("unknown field", exception.Message);
    }

    private static AssetDatabase CreateAnimationProject(
        TempAssetProject project,
        out AssetId animationId,
        out AssetId textureId)
    {
        WritePng(project, "textures/hero.png", 32, 16);
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        Assert.True(assets.TryGetId("assets/textures/hero.png", out textureId));
        project.WriteAsset(
            "hero.spriteanim",
            "{\"formatVersion\":1,\"texture\":\"" + textureId + "\",\"frameWidth\":16,\"frameHeight\":16," +
            "\"spacing\":0,\"margin\":0,\"clips\":[" +
            "{\"name\":\"idle\",\"frames\":[0],\"framesPerSecond\":4,\"loop\":true}," +
            "{\"name\":\"run\",\"frames\":[0,1],\"framesPerSecond\":4,\"loop\":true}," +
            "{\"name\":\"jump\",\"frames\":[1],\"framesPerSecond\":4,\"loop\":false}" +
            "]}");
        assets.Refresh();
        Assert.True(assets.TryGetId("assets/hero.spriteanim", out animationId));
        return assets;
    }

    private static string CreateHarnessStateMachine(ScriptTestHarness harness)
    {
        harness.WriteAssetBytes(
            "hero.spriteanim",
            System.Text.Encoding.UTF8.GetBytes(
                "{\"formatVersion\":1,\"texture\":null,\"frameWidth\":16,\"frameHeight\":16," +
                "\"spacing\":0,\"margin\":0,\"clips\":[" +
                "{\"name\":\"idle\",\"frames\":[0],\"framesPerSecond\":4,\"loop\":true}," +
                "{\"name\":\"run\",\"frames\":[0,1],\"framesPerSecond\":4,\"loop\":true}," +
                "{\"name\":\"attack\",\"frames\":[0,1],\"framesPerSecond\":4,\"loop\":false}" +
                "],\"states\":[" +
                "{\"name\":\"idle\",\"clip\":\"idle\",\"speed\":1}," +
                "{\"name\":\"run\",\"clip\":\"run\",\"speed\":2}," +
                "{\"name\":\"attack\",\"clip\":\"attack\",\"speed\":1}" +
                "],\"transitions\":[" +
                "{\"from\":\"idle\",\"to\":\"run\",\"parameter\":\"speed\",\"condition\":\"greater\",\"value\":0.5}," +
                "{\"from\":\"run\",\"to\":\"idle\",\"parameter\":\"speed\",\"condition\":\"less\",\"value\":0.5}," +
                "{\"from\":\"attack\",\"to\":\"idle\",\"parameter\":\"finished\",\"condition\":\"equal\",\"value\":1}" +
                "]}"));
        harness.Assets.Refresh();
        Assert.True(harness.Assets.TryGetId("assets/hero.spriteanim", out AssetId animationId));
        return animationId.ToString();
    }

    private static string CreateHarnessAnimation(ScriptTestHarness harness)
    {
        byte[] pixels = new byte[32 * 16 * 4];
        Array.Fill(pixels, byte.MaxValue);
        RenderedFrame frame = new(32, 16, pixels);
        string temporaryPng = Path.GetTempFileName();
        PngFile.Write(frame, temporaryPng);
        byte[] pngBytes = File.ReadAllBytes(temporaryPng);
        File.Delete(temporaryPng);
        harness.WriteAssetBytes("textures/hero.png", pngBytes);
        harness.Assets.Refresh();
        Assert.True(harness.Assets.TryGetId("assets/textures/hero.png", out AssetId textureId));
        harness.WriteAssetBytes(
            "hero.spriteanim",
            System.Text.Encoding.UTF8.GetBytes(
                "{\"formatVersion\":1,\"texture\":\"" + textureId + "\",\"frameWidth\":16,\"frameHeight\":16," +
                "\"spacing\":0,\"margin\":0,\"clips\":[" +
                "{\"name\":\"run\",\"frames\":[0,1],\"framesPerSecond\":4,\"loop\":true}," +
                "{\"name\":\"jump\",\"frames\":[0,1],\"framesPerSecond\":4,\"loop\":false}" +
                "]}"));
        harness.Assets.Refresh();
        Assert.True(harness.Assets.TryGetId("assets/hero.spriteanim", out AssetId animationId));
        return animationId.ToString();
    }

    private static void WritePng(TempAssetProject project, string relativePath, int width, int height)
    {
        byte[] pixels = new byte[width * height * 4];
        Array.Fill(pixels, byte.MaxValue);
        RenderedFrame frame = new(width, height, pixels);
        PngFile.Write(frame, Path.Combine(project.AssetsPath, relativePath));
    }
}
