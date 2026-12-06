using LuauEngine.Assets;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class ScriptFieldsTests
{
    [Fact]
    public void ParserReadsAllTypesDefaultsAndIgnoresNonFieldComments()
    {
        IReadOnlyList<ScriptPropertyDefinition> definitions = ScriptPropertyParser.Parse("""
            -- Services
            -- @field speed: number = 2.5
            -- @field canJump: boolean = true
            -- @field tag: string = "enemy"
            -- @field spawnOffset: vector3 = 1, 2, 3
            -- @field forward: vector = vector.create(0, 1, 0)
            -- @field plainNumber: number
            -- @field plainFlag: bool
            -- @field plainText: string
            -- @field plainVector: vector3
            -- @field speed: number = 99
            -- not a field
            local x = 1
            """);

        Assert.Equal(9, definitions.Count);
        ScriptPropertyDefinition speed = definitions[0];
        Assert.Equal("speed", speed.Name);
        Assert.Equal(ScriptFieldKind.Number, speed.Kind);
        Assert.Equal(2.5, speed.DefaultValue.NumberValue);
        Assert.True(definitions[1].DefaultValue.BooleanValue);
        Assert.Equal("enemy", definitions[2].DefaultValue.StringValue);
        Assert.Equal(new Vector3(1, 2, 3), definitions[3].DefaultValue.VectorValue);
        Assert.Equal(new Vector3(0, 1, 0), definitions[4].DefaultValue.VectorValue);
        Assert.Equal(0.0, definitions[5].DefaultValue.NumberValue);
        Assert.False(definitions[6].DefaultValue.BooleanValue);
        Assert.Equal(string.Empty, definitions[7].DefaultValue.StringValue);
        Assert.Equal(Vector3.Zero, definitions[8].DefaultValue.VectorValue);
    }

    [Fact]
    public void SerializerRoundTripsScriptPropertiesAndOmitsThemWhenEmpty()
    {
        SceneDocument document = new();
        SceneObject sceneObject = document.CreateObject("Mover", null);
        sceneObject.AddComponent(new TransformComponent());
        var script = new ScriptComponent { ScriptAssetId = Guid.NewGuid().ToString("D") };
        script.Properties["speed"] = ScriptFieldValue.FromNumber(4.5);
        script.Properties["canJump"] = ScriptFieldValue.FromBoolean(true);
        script.Properties["tag"] = ScriptFieldValue.FromString("fast");
        script.Properties["offset"] = ScriptFieldValue.FromVector3(new Vector3(1, 2, 3));
        sceneObject.AddComponent(script);

        string json = SceneSerializer.Serialize(document);
        Assert.Contains("\"properties\"", json);
        Assert.Contains("\"type\": \"number\"", json);
        Assert.Contains("\"type\": \"vector3\"", json);

        SceneDocument loaded = SceneSerializer.Deserialize(json);
        ScriptComponent loadedScript = loaded.Objects[0].GetComponent<ScriptComponent>()!;
        Assert.Equal(4, loadedScript.Properties.Count);
        Assert.Equal(4.5, loadedScript.Properties["speed"].NumberValue);
        Assert.True(loadedScript.Properties["canJump"].BooleanValue);
        Assert.Equal("fast", loadedScript.Properties["tag"].StringValue);
        Assert.Equal(new Vector3(1, 2, 3), loadedScript.Properties["offset"].VectorValue);

        SceneDocument empty = new();
        SceneObject emptyObject = empty.CreateObject("Plain", null);
        emptyObject.AddComponent(new TransformComponent());
        emptyObject.AddComponent(new ScriptComponent { ScriptAssetId = Guid.NewGuid().ToString("D") });
        string emptyJson = SceneSerializer.Serialize(empty);
        Assert.DoesNotContain("\"properties\"", emptyJson);
        SceneDocument reloaded = SceneSerializer.Deserialize(emptyJson);
        Assert.Empty(reloaded.Objects[0].GetComponent<ScriptComponent>()!.Properties);
    }

    [Fact]
    public void SerializerRejectsUnknownEntryFieldAndUnknownType()
    {
        SceneDocument document = new();
        SceneObject sceneObject = document.CreateObject("Mover", null);
        sceneObject.AddComponent(new TransformComponent());
        var script = new ScriptComponent { ScriptAssetId = Guid.NewGuid().ToString("D") };
        script.Properties["speed"] = ScriptFieldValue.FromNumber(1.0);
        sceneObject.AddComponent(script);
        string validJson = SceneSerializer.Serialize(document);

        string unknownEntryField = validJson.Replace("\"type\": \"number\"", "\"bogus\": 1, \"type\": \"number\"");
        Assert.Throws<SceneSerializationException>(() => SceneSerializer.Deserialize(unknownEntryField));

        string unknownType = validJson.Replace("\"type\": \"number\"", "\"type\": \"table\"");
        Assert.Throws<SceneSerializationException>(() => SceneSerializer.Deserialize(unknownType));

        string wrongValueKind = validJson.Replace("\"value\": 1", "\"value\": \"one\"");
        Assert.Throws<SceneSerializationException>(() => SceneSerializer.Deserialize(wrongValueKind));
    }

    [Fact]
    public void ScriptFieldsApplyDefaultsAndPerInstanceOverridesAtRuntime()
    {
        using ScriptTestHarness harness = new();
        string scriptId = harness.AddScript("mover.luau", """
            -- @field speed: number = 2
            -- @field label: string = "default"
            local Script = {}

            function Script:start()
                log.info("start " .. tostring(self.speed) .. " " .. self.label)
            end

            function Script:update(dt)
                log.info("update " .. tostring(self.speed) .. " " .. self.label)
            end

            return Script
            """);

        Entity first = harness.AddEntity("First");
        harness.World.AddComponent(first, new ScriptComponent { ScriptAssetId = scriptId });
        Entity second = harness.AddEntity("Second");
        var overridden = new ScriptComponent { ScriptAssetId = scriptId };
        overridden.Properties["speed"] = ScriptFieldValue.FromNumber(10.0);
        overridden.Properties["label"] = ScriptFieldValue.FromString("fast");
        harness.World.AddComponent(second, overridden);

        harness.Loop.Start();
        harness.TickFrames(2);
        harness.Loop.Stop();

        Assert.Equal(1, harness.CountLogs("start 2 default"));
        Assert.Equal(1, harness.CountLogs("start 10 fast"));
        Assert.True(harness.CountLogs("update 2 default") >= 1);
        Assert.True(harness.CountLogs("update 10 fast") >= 1);
    }

    [Fact]
    public async Task InspectorExposesScriptFieldsWithUndoableEditing()
    {
        using TempAssetProject project = new();
        project.WriteAsset("scripts/mover.luau", """
            -- @field speed: number = 2
            -- @field tag: string = "default"
            -- @field canJump: boolean = true
            -- @field offset: vector3 = 1, 2, 3
            local Script = {}
            return Script
            """);
        var setupDatabase = new AssetDatabase(project.RootPath);
        setupDatabase.Refresh();
        Assert.True(setupDatabase.TryGetId("assets/scripts/mover.luau", out AssetId scriptId));

        SceneDocument scene = new();
        SceneObject mover = scene.CreateObject("Mover", null);
        mover.AddComponent(new TransformComponent());
        mover.AddComponent(new ScriptComponent { ScriptAssetId = scriptId.ToString() });
        string scenePath = Path.Combine(project.AssetsPath, "scenes", "main.scene");
        Directory.CreateDirectory(Path.GetDirectoryName(scenePath)!);
        File.WriteAllText(scenePath, SceneSerializer.Serialize(scene));

        FakeSceneFileDialog dialog = new() { OpenPath = scenePath };
        MainWindowViewModel viewModel = new(dialog);
        await viewModel.OpenSceneCommand.ExecuteAsync(null);
        InspectorTestScene.Select(viewModel, "Mover");

        ComponentEditorViewModel editor = viewModel.FindComponentEditor("Luau Script");
        ComponentFieldViewModel speed = editor.FindField("properties.speed");
        ComponentFieldViewModel tag = editor.FindField("properties.tag");
        ComponentFieldViewModel canJump = editor.FindField("properties.canJump");
        ComponentFieldViewModel offset = editor.FindField("properties.offset");
        Assert.Equal("2", speed.Text);
        Assert.Equal("default", tag.Text);
        Assert.True(canJump.IsChecked);

        speed.Text = "10";
        tag.Text = "fast";

        ScriptComponent component = viewModel.Document.Objects
            .First(obj => obj.Name == "Mover")
            .GetComponent<ScriptComponent>()!;
        Assert.Equal(10.0, component.Properties["speed"].NumberValue);
        Assert.Equal("fast", component.Properties["tag"].StringValue);
        Assert.False(component.Properties.ContainsKey("canJump"));

        viewModel.UndoCommand.Execute(null);
        viewModel.UndoCommand.Execute(null);
        ScriptComponent afterUndo = viewModel.Document.Objects
            .First(obj => obj.Name == "Mover")
            .GetComponent<ScriptComponent>()!;
        Assert.False(afterUndo.Properties.ContainsKey("speed"));

        viewModel.RedoCommand.Execute(null);
        viewModel.RedoCommand.Execute(null);
        ScriptComponent afterRedo = viewModel.Document.Objects
            .First(obj => obj.Name == "Mover")
            .GetComponent<ScriptComponent>()!;
        Assert.Equal(10.0, afterRedo.Properties["speed"].NumberValue);
        Assert.Equal("fast", afterRedo.Properties["tag"].StringValue);
    }
}
