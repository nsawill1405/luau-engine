using LuauEngine.Assets;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class PrefabTests
{
    [Fact]
    public void ExtractSubtreeClonesHierarchyWithFreshRoot()
    {
        SceneDocument source = new();
        SceneObject turret = source.CreateObject("Turret", null);
        turret.AddComponent(new TransformComponent());
        SceneObject barrel = source.CreateObject("Barrel", turret.Id);
        barrel.AddComponent(new TransformComponent());
        SceneObject other = source.CreateObject("Other", null);
        other.AddComponent(new TransformComponent());

        SceneDocument prefab = PrefabUtility.ExtractSubtree(source, turret.Id);

        Assert.Equal(2, prefab.Objects.Count);
        SceneObject prefabRoot = prefab.Objects[0];
        Assert.Equal("Turret", prefabRoot.Name);
        Assert.Null(prefabRoot.ParentId);
        Assert.NotSame(turret, prefabRoot);
        SceneObject prefabChild = prefab.Objects[1];
        Assert.Equal("Barrel", prefabChild.Name);
        Assert.Equal(prefabRoot.Id, prefabChild.ParentId);
    }

    [Fact]
    public void InstantiateIntoDocumentPreservesHierarchyAndMintsFreshIds()
    {
        SceneDocument prefab = new();
        SceneObject root = prefab.CreateObject("Root", null);
        root.AddComponent(new TransformComponent());
        SceneObject child = prefab.CreateObject("Child", root.Id);
        child.AddComponent(new TransformComponent());

        SceneDocument target = new();
        SceneObject existing = target.CreateObject("Existing", null);
        existing.AddComponent(new TransformComponent());

        SceneObjectId firstRootId = PrefabUtility.InstantiateIntoDocument(target, prefab);
        SceneObjectId secondRootId = PrefabUtility.InstantiateIntoDocument(
            target, prefab, positionOverride: new Vector3(3, 0, 0));

        Assert.NotEqual(firstRootId, secondRootId);
        Assert.Equal(5, target.Objects.Count);
        var ids = new HashSet<SceneObjectId>();
        foreach (SceneObject sceneObject in target.Objects)
        {
            Assert.True(ids.Add(sceneObject.Id));
        }

        SceneObject secondRoot = target.FindObject(secondRootId)!;
        Assert.Null(secondRoot.ParentId);
        TransformComponent transform = secondRoot.GetComponent<TransformComponent>()!;
        Assert.Equal(3f, transform.Position.X);
        Assert.Single(target.GetChildren(secondRootId));
    }

    [Fact]
    public void AssetDatabaseDiscoversAndLoadsPrefabData()
    {
        using TempAssetProject project = new();
        SceneDocument prefab = new();
        SceneObject root = prefab.CreateObject("Enemy", null);
        root.AddComponent(new TransformComponent());
        project.WriteAsset("prefabs/enemy.prefab", SceneSerializer.Serialize(prefab));

        var database = new AssetDatabase(project.RootPath);
        database.Refresh();

        Assert.True(database.TryGetId("assets/prefabs/enemy.prefab", out AssetId id));
        Assert.True(database.TryGetRecord(id, out AssetRecord record));
        Assert.Equal(AssetType.Prefab, record.Type);
        PrefabData data = database.Load<PrefabData>(id);
        Assert.Single(data.Document.Objects);
        Assert.Equal("Enemy", data.Document.Objects[0].Name);
    }

    [Fact]
    public void SceneSpawnInstantiatesPrefabRunsScriptsAndDestroys()
    {
        using ScriptTestHarness harness = new();
        string enemyScriptId = harness.AddScript("enemy.luau", """
            local Script = {}

            function Script:start()
                local position = transform.get_position(self.entity)
                log.info("enemy start " .. position.x)
            end

            function Script:update(dt)
                log.info("enemy update")
            end

            return Script
            """);
        WriteEnemyPrefab(harness, enemyScriptId);
        harness.AddScript("spawner.luau", """
            local Script = {}

            function Script:start()
                local position = vector.create(5, 0, 0)
                local rotation = vector.create(0, 90, 0)
                self.enemyId = scene.spawn("assets/prefabs/enemy.prefab", position, rotation)
                log.info("spawned " .. tostring(type(self.enemyId) == "number"))
            end

            function Script:update(dt)
                self.frames = (self.frames or 0) + 1
                if self.frames == 3 then
                    scene.destroy(self.enemyId)
                end
            end

            return Script
            """);
        harness.Assets.Refresh();
        Entity spawner = harness.AddEntity("Spawner");
        harness.World.AddComponent(spawner, new ScriptComponent { ScriptAssetId = GetScriptId(harness, "spawner") });

        int entitiesBefore = harness.World.Entities.Count;
        harness.Loop.Start();
        harness.TickFrames(2);

        Assert.Equal(1, harness.CountLogs("spawned true"));
        Assert.Equal(1, harness.CountLogs("enemy start 5"));
        Assert.True(harness.CountLogs("enemy update") >= 1);
        Assert.Equal(entitiesBefore + 2, harness.World.Entities.Count);

        harness.TickFrames(3);
        Assert.Equal(entitiesBefore, harness.World.Entities.Count);
        int updatesAfterDestroy = harness.CountLogs("enemy update");
        harness.TickFrames(2);
        Assert.Equal(updatesAfterDestroy, harness.CountLogs("enemy update"));
        harness.Loop.Stop();
    }

    [Fact]
    public void SceneSpawnRejectsMissingOrWrongAssetWithoutCrashing()
    {
        using ScriptTestHarness harness = new();
        harness.AddScript("audio_asset.luau", "return {}\n");
        harness.AddScript("bad_spawner.luau", """
            local Script = {}

            function Script:update(dt)
                local okMissing, missingError = pcall(scene.spawn, "assets/prefabs/nope.prefab")
                log.info("missing " .. tostring(missingError))
                local okWrongType, wrongTypeError = pcall(scene.spawn, "assets/scripts/audio_asset.luau")
                log.info("wrongType " .. tostring(wrongTypeError))
                log.info("still alive")
            end

            return Script
            """);
        harness.Assets.Refresh();
        Entity spawner = harness.AddEntity("BadSpawner");
        var badScript = new ScriptComponent { ScriptAssetId = GetScriptId(harness, "bad_spawner") };
        harness.World.AddComponent(spawner, badScript);

        harness.Loop.Start();
        harness.TickFrames(1);
        harness.Loop.Stop();

        Assert.Contains(harness.Logs, entry => entry.Message.Contains("was not found"));
        Assert.Contains(harness.Logs, entry => entry.Message.Contains("is not a prefab"));
    }

    [Fact]
    public async Task EditorSavesAndInstantiatesPrefabWithUndoRedo()
    {
        using TempAssetProject project = new();
        SceneDocument scene = new();
        SceneObject sceneRoot = scene.CreateObject("Scene", null);
        sceneRoot.AddComponent(new TransformComponent());
        string scenePath = Path.Combine(project.AssetsPath, "scenes", "main.scene");
        Directory.CreateDirectory(Path.GetDirectoryName(scenePath)!);
        File.WriteAllText(scenePath, SceneSerializer.Serialize(scene));
        FakeSceneFileDialog dialog = new() { OpenPath = scenePath };
        MainWindowViewModel viewModel = new(dialog);
        await viewModel.OpenSceneCommand.ExecuteAsync(null);

        viewModel.AddNodeCommand.Execute("Empty");
        string selectedName = viewModel.SelectedNode!.Name;
        int countBefore = viewModel.Document.Objects.Count;

        viewModel.SaveSelectedAsPrefabCommand.Execute(null);

        string prefabDirectory = Path.Combine(project.AssetsPath, "prefabs");
        Assert.True(Directory.Exists(prefabDirectory));
        string[] written = Directory.GetFiles(prefabDirectory, "*.prefab");
        Assert.Single(written);
        Assert.Contains(viewModel.FilteredAssets, asset => asset.AssetType == "Prefab");

        viewModel.InstantiatePrefabAsset("assets/prefabs/" + Path.GetFileName(written[0]));

        Assert.Equal(countBefore + 1, viewModel.Document.Objects.Count);
        Assert.Equal(selectedName, viewModel.SelectedNode!.Name);

        viewModel.UndoCommand.Execute(null);
        Assert.Equal(countBefore, viewModel.Document.Objects.Count);

        viewModel.RedoCommand.Execute(null);
        Assert.Equal(countBefore + 1, viewModel.Document.Objects.Count);
    }

    private static void WriteEnemyPrefab(ScriptTestHarness harness, string enemyScriptId)
    {
        SceneDocument prefab = new();
        SceneObject root = prefab.CreateObject("Enemy", null);
        root.AddComponent(new TransformComponent());
        root.AddComponent(new ScriptComponent { ScriptAssetId = enemyScriptId });
        SceneObject child = prefab.CreateObject("Aura", root.Id);
        child.AddComponent(new TransformComponent());
        harness.WriteAssetBytes(
            "prefabs/enemy.prefab",
            System.Text.Encoding.UTF8.GetBytes(SceneSerializer.Serialize(prefab)));
    }

    private static string GetScriptId(ScriptTestHarness harness, string fileName)
    {
        bool found = harness.Assets.TryGetId("assets/scripts/" + fileName + ".luau", out AssetId id);
        return found ? id.ToString() : throw new InvalidOperationException("Script asset missing.");
    }

}
