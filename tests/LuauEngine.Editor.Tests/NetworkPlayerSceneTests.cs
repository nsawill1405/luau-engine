using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class NetworkPlayerSceneTests
{
    [Fact]
    public void TwoPlayerTemplatesAreRejected()
    {
        SceneDocument document = new();
        SceneObject first = document.CreateObject("Player 2");
        first.AddComponent(new TransformComponent());
        first.AddComponent(new NetworkReplicationComponent());
        first.AddComponent(new NetworkPlayerComponent());
        SceneObject second = document.CreateObject("Player 3");
        second.AddComponent(new TransformComponent());
        second.AddComponent(new NetworkReplicationComponent());
        second.AddComponent(new NetworkPlayerComponent());

        SceneSerializationException exception = Assert.Throws<SceneSerializationException>(
            () => SceneValidator.Validate(document));
        Assert.Contains("At most one", exception.Message);
    }

    [Fact]
    public void PlayerTemplateRequiresReplication()
    {
        SceneDocument document = new();
        SceneObject template = document.CreateObject("Player 2");
        template.AddComponent(new TransformComponent());
        template.AddComponent(new NetworkPlayerComponent());

        SceneSerializationException exception = Assert.Throws<SceneSerializationException>(
            () => SceneValidator.Validate(document));
        Assert.Contains("NetworkReplicationComponent", exception.Message);
    }

    [Fact]
    public void PlayerTemplateRoundTripsThroughSerialization()
    {
        SceneDocument document = new();
        SceneObject template = document.CreateObject("Player 2");
        template.AddComponent(new TransformComponent());
        template.AddComponent(new NetworkReplicationComponent());
        template.AddComponent(new NetworkPlayerComponent());

        string json = SceneSerializer.Serialize(document);
        SceneDocument read = SceneSerializer.Deserialize(json);

        SceneObject readTemplate = read.Objects.Single();
        Assert.Contains(readTemplate.Components, component => component is NetworkPlayerComponent);
    }

    [Fact]
    public void PlayerTemplateNeverEntersThePlayWorld()
    {
        SceneDocument document = new();
        SceneObject normal = document.CreateObject("Player");
        normal.AddComponent(new TransformComponent());
        SceneObject template = document.CreateObject("Player 2");
        template.AddComponent(new TransformComponent());
        template.AddComponent(new NetworkReplicationComponent());
        template.AddComponent(new NetworkPlayerComponent());

        EcsWorld world = SceneWorldFactory.CreateWorld(document);

        int named = 0;
        foreach ((Entity _, NameComponent name) in world.Query<NameComponent>())
        {
            named++;
            Assert.NotEqual("Player 2", name.Value);
        }

        Assert.Equal(1, named);
    }

    [Fact]
    public void ScriptRunOnDefaultsToAuthorityWhenMissing()
    {
        SceneDocument document = new();
        SceneObject scripted = document.CreateObject("Scripted");
        scripted.AddComponent(new TransformComponent());
        scripted.AddComponent(new ScriptComponent { ScriptAssetId = "abc" });
        string json = SceneSerializer.Serialize(document);

        // dropping the field entirely must read back as authority
        string withoutRunOn = System.Text.RegularExpressions.Regex.Replace(
            json,
            @",\n\s+""runOn"": ""authority""",
            string.Empty);
        Assert.DoesNotContain("runOn", withoutRunOn);
        SceneDocument read = SceneSerializer.Deserialize(withoutRunOn);

        ScriptComponent script = read.Objects.Single().Components.OfType<ScriptComponent>().Single();
        Assert.Equal(ScriptRunOn.Authority, script.RunOn);
    }

    [Fact]
    public void ScriptRunOnEveryoneRoundTrips()
    {
        SceneDocument document = new();
        SceneObject scripted = document.CreateObject("Scripted");
        scripted.AddComponent(new TransformComponent());
        scripted.AddComponent(new ScriptComponent { ScriptAssetId = "abc", RunOn = ScriptRunOn.Everyone });

        SceneDocument read = SceneSerializer.Deserialize(SceneSerializer.Serialize(document));

        ScriptComponent script = read.Objects.Single().Components.OfType<ScriptComponent>().Single();
        Assert.Equal(ScriptRunOn.Everyone, script.RunOn);
    }

    [Fact]
    public void InspectorCatalogCoversEverySerializedComponentType()
    {
        // reflection guard: any component the serializer knows must also be describable and have catalog fields
        foreach (Type type in typeof(EngineComponent).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(EngineComponent).IsAssignableFrom(type)))
        {
            if (type == typeof(NameComponent) ||
                type == typeof(HierarchyComponent) ||
                type == typeof(ColorTintComponent) ||
                type == typeof(NetworkIdentityComponent) ||
                type == typeof(NetworkSpawnComponent) ||
                type == typeof(SceneObjectReferenceComponent))
            {
                continue;
            }

            EngineComponent instance = (EngineComponent)Activator.CreateInstance(type)!;
            SceneComponent described = SceneComponent.Describe(instance);
            Assert.False(string.IsNullOrEmpty(described.Name));
            IReadOnlyList<ComponentField> fields = ComponentFieldCatalog.For(instance);
            Assert.NotNull(fields);
        }
    }
}
