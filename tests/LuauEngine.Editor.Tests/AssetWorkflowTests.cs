using LuauEngine.Assets;
using LuauEngine.Gameplay;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Rendering;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class AssetWorkflowTests
{
    [Fact]
    public void BuiltInMeshesResolveAllFivePrimitives()
    {
        foreach ((string id, string _) in BuiltInMeshes.PrimitiveIds)
        {
            bool resolved = BuiltInMeshes.TryResolve(id, out object key, out MeshData mesh);
            Assert.True(resolved, id + " did not resolve");
            Assert.NotNull(key);
            Assert.True(mesh.Positions.Length > 0);
            Assert.True(mesh.Indices.Length > 0);
            Assert.Equal(mesh.Positions.Length, mesh.Normals.Length);
        }

        Assert.True(BuiltInMeshes.TryResolve("BUILTIN:SPHERE", out _, out _));
        Assert.False(BuiltInMeshes.TryResolve("not-a-mesh", out _, out _));
        Assert.False(BuiltInMeshes.TryResolve(null, out _, out _));
    }

    [Fact]
    public void ExtractorRendersBuiltInSphereWithoutWarnings()
    {
        SceneDocument document = new();
        SceneObject sceneObject = document.CreateObject("Ball", null);
        sceneObject.AddComponent(new TransformComponent());
        sceneObject.AddComponent(new MeshRendererComponent { MeshAssetId = "builtin:sphere" });

        RenderFrameRequest request = SceneRenderExtractor.Extract(document, null, null, 64, 64, drawGrid: false);

        Assert.DoesNotContain(request.Warnings, warning => warning.Contains("Ball"));
        Assert.Single(request.Items);
    }

    [Fact]
    public async Task ImportAssetFilesCopiesDisambiguatesAndRefreshes()
    {
        using TempAssetProject project = new();
        SceneDocument scene = new();
        scene.CreateObject("Root", null).AddComponent(new TransformComponent());
        string scenePath = Path.Combine(project.AssetsPath, "scenes", "main.scene");
        Directory.CreateDirectory(Path.GetDirectoryName(scenePath)!);
        File.WriteAllText(scenePath, SceneSerializer.Serialize(scene));
        FakeSceneFileDialog dialog = new() { OpenPath = scenePath };
        MainWindowViewModel viewModel = new(dialog);
        await viewModel.OpenSceneCommand.ExecuteAsync(null);

        string sourceDirectory = Path.Combine(project.RootPath, "incoming");
        Directory.CreateDirectory(sourceDirectory);
        string firstSource = Path.Combine(sourceDirectory, "rock.obj");
        File.WriteAllText(firstSource, "v 0 0 0\n");
        string secondSource = Path.Combine(sourceDirectory, "rock2.obj");
        File.WriteAllText(secondSource, "v 1 1 1\n");
        // same file name from a second directory exercises collision handling
        string otherDirectory = Path.Combine(project.RootPath, "incoming2");
        Directory.CreateDirectory(otherDirectory);
        string collisionSource = Path.Combine(otherDirectory, "rock.obj");
        File.WriteAllText(collisionSource, "v 2 2 2\n");

        viewModel.ImportAssetFiles(new[] { firstSource, collisionSource, secondSource });

        string assetsRoot = Path.Combine(project.AssetsPath);
        Assert.True(File.Exists(Path.Combine(assetsRoot, "rock.obj")));
        Assert.True(File.Exists(Path.Combine(assetsRoot, "rock_1.obj")));
        Assert.True(File.Exists(Path.Combine(assetsRoot, "rock2.obj")));
        Assert.Contains(viewModel.FilteredAssets, asset => asset.Name == "rock");
        Assert.Contains(viewModel.FilteredAssets, asset => asset.Name == "rock_1");
    }

    [Fact]
    public async Task DroppedScriptMaterialAndPrefabApplyWithUndoRedo()
    {
        using TempAssetProject project = new();
        project.WriteAsset("scripts/mover.luau", "return {}\n");
        SceneDocument prefab = new();
        prefab.CreateObject("PrefabRoot", null).AddComponent(new TransformComponent());
        project.WriteAsset("prefabs/thing.prefab", SceneSerializer.Serialize(prefab));
        var setupDatabase = new AssetDatabase(project.RootPath);
        setupDatabase.Refresh();
        Assert.True(setupDatabase.TryGetId("assets/scripts/mover.luau", out AssetId scriptId));

        SceneDocument scene = new();
        SceneObject target = scene.CreateObject("Target", null);
        target.AddComponent(new TransformComponent());
        string scenePath = Path.Combine(project.AssetsPath, "scenes", "main.scene");
        Directory.CreateDirectory(Path.GetDirectoryName(scenePath)!);
        File.WriteAllText(scenePath, SceneSerializer.Serialize(scene));
        FakeSceneFileDialog dialog = new() { OpenPath = scenePath };
        MainWindowViewModel viewModel = new(dialog);
        await viewModel.OpenSceneCommand.ExecuteAsync(null);
        SceneNode targetNode = viewModel.RootNodes[0].Children.First(child => child.Name == "Target");

        AssetBrowserEntry scriptEntry = MakeEntry(
            project, "assets/scripts/mover.luau", AssetEntryKind.Script, scriptId);
        viewModel.ApplyDroppedAssetToNode(targetNode, scriptEntry);

        SceneObject targetObject = viewModel.Document.Objects.First(obj => obj.Name == "Target");
        ScriptComponent script = targetObject.GetComponent<ScriptComponent>()!;
        Assert.NotNull(script);
        Assert.Equal(scriptId.ToString(), script.ScriptAssetId);

        int countBeforePrefab = viewModel.Document.Objects.Count;
        string prefabPath = Path.Combine(project.AssetsPath, "prefabs", "thing.prefab");
        AssetBrowserEntry prefabEntry = new(
            "thing", "thing", "assets/prefabs/thing.prefab", prefabPath, false,
            AssetEntryKind.Prefab, "Prefab", "PREFAB", string.Empty);
        viewModel.ApplyDroppedAssetToNode(targetNode, prefabEntry);

        Assert.Equal(countBeforePrefab + 1, viewModel.Document.Objects.Count);
        SceneObject spawned = viewModel.Document.Objects.First(obj => obj.Name == "PrefabRoot");
        Assert.Equal(targetObject.Id, spawned.ParentId);

        viewModel.UndoCommand.Execute(null);
        Assert.Equal(countBeforePrefab, viewModel.Document.Objects.Count);
        viewModel.RedoCommand.Execute(null);
        Assert.Equal(countBeforePrefab + 1, viewModel.Document.Objects.Count);
    }

    [Fact]
    public void MaterialAssetEditorLoadsValidatesAndSaves()
    {
        using TempAssetProject project = new();
        string materialPath = project.WriteAsset("materials/metal.material", """
            {
              "formatVersion": 1,
              "baseColor": "#ff8800",
              "baseTexture": null,
              "roughness": 0.25,
              "metallic": 0.9
            }
            """);
        bool saved = false;
        MaterialAssetEditorViewModel? editor = MaterialAssetEditorViewModel.Load(
            materialPath, "assets/materials/metal.material", () => saved = true);

        Assert.NotNull(editor);
        Assert.Equal("#ff8800", editor.BaseColor);
        Assert.Equal("0.25", editor.RoughnessText);
        Assert.False(editor.HasValidationError);

        editor.RoughnessText = "5";
        editor.SaveCommand.Execute(null);
        Assert.True(editor.HasValidationError);
        Assert.False(saved);

        editor.RoughnessText = "0.7";
        editor.BaseColor = "#112233";
        editor.SaveCommand.Execute(null);
        Assert.False(editor.HasValidationError);
        Assert.True(saved);

        var database = new AssetDatabase(project.RootPath);
        database.Refresh();
        Assert.True(database.TryGetId("assets/materials/metal.material", out AssetId id));
        MaterialData data = database.Load<MaterialData>(id);
        Assert.Equal("#112233", data.BaseColor);
        Assert.Equal(0.7, data.Roughness);
        Assert.Equal(0.9, data.Metallic);
    }

    [Fact]
    public void ReloadScriptSwapsRunningCodeAndSurvivesSyntaxErrors()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("hot.luau", """
            local Script = {}

            function Script:update(dt)
                log.info("version one")
            end

            return Script
            """);
        Entity entity = harness.AddEntity("Hot");
        harness.World.AddComponent(entity, new ScriptComponent { ScriptAssetId = scriptId });
        harness.Loop.Start();
        harness.TickFrames(2);
        Assert.True(harness.CountLogs("version one") >= 1);

        harness.WriteAssetBytes("scripts/hot.luau", System.Text.Encoding.UTF8.GetBytes("""
            local Script = {}

            function Script:update(dt)
                log.info("version two")
            end

            return Script
            """));
        harness.Assets.Refresh();
        Assert.True(AssetId.TryParse(scriptId, out AssetId id));
        harness.System.ReloadScript(id);
        harness.TickFrames(2);

        Assert.True(harness.CountLogs("version two") >= 1);
        Assert.Contains(harness.Logs, entry => entry.Message.Contains("Hot-reloaded script"));

        harness.WriteAssetBytes("scripts/hot.luau", System.Text.Encoding.UTF8.GetBytes("this is not valid luau !!!"));
        harness.Assets.Refresh();
        harness.System.ReloadScript(id);
        harness.TickFrames(2);

        Assert.True(harness.CountLogs("version two") >= 2);
        Assert.Contains(harness.Logs, entry => entry.Level == ScriptLogLevel.Error);
        harness.Loop.Stop();
    }

    private static AssetBrowserEntry MakeEntry(
        TempAssetProject project,
        string relativePath,
        AssetEntryKind kind,
        AssetId id)
    {
        string fullPath = Path.Combine(project.RootPath, relativePath);
        string name = Path.GetFileNameWithoutExtension(relativePath);
        var assetItem = new AssetItem(id, AssetType.Script, name, kind.ToString(), relativePath);
        return new AssetBrowserEntry(
            name, name, relativePath, fullPath, false, kind, kind.ToString(), "X", string.Empty, assetItem);
    }
}
