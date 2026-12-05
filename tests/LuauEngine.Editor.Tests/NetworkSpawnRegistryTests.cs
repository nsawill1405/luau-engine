using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class NetworkSpawnRegistryTests
{
    [Fact]
    public void RegisterRejectsNullEmptyAndWhitespaceKeys()
    {
        var registry = new NetworkSpawnRegistry();

        Assert.Throws<ArgumentException>(() => registry.Register(null!, CreateTemplateComponents()));
        Assert.Throws<ArgumentException>(() => registry.Register(string.Empty, CreateTemplateComponents()));
        Assert.Throws<ArgumentException>(() => registry.Register("   ", CreateTemplateComponents()));
    }

    [Fact]
    public void RegisterRejectsKeysOverMaximumUtf8Length()
    {
        var registry = new NetworkSpawnRegistry();
        var spawnKey = new string('a', TransformReplicationMessages.MaxSpawnKeyBytes + 1);

        Assert.Throws<ArgumentException>(() => registry.Register(spawnKey, CreateTemplateComponents()));
    }

    [Fact]
    public void RegisterRejectsDuplicateKeys()
    {
        var registry = new NetworkSpawnRegistry();
        registry.Register("avatar", CreateTemplateComponents());

        Assert.Throws<ArgumentException>(() => registry.Register("avatar", CreateTemplateComponents()));
    }

    [Fact]
    public void RegisterRejectsDuplicateComponentTypes()
    {
        var registry = new NetworkSpawnRegistry();
        var components = new EngineComponent[]
        {
            new TransformComponent(),
            new TransformComponent(),
            new NetworkReplicationComponent()
        };

        Assert.Throws<ArgumentException>(() => registry.Register("avatar", components));
    }

    [Fact]
    public void RegisterRejectsRuntimeGeneratedComponents()
    {
        AssertInvalidTemplate(new NetworkIdentityComponent(new NetworkEntityId(1)));
        AssertInvalidTemplate(new NetworkSpawnComponent("avatar"));
        AssertInvalidTemplate(new SceneObjectReferenceComponent(SceneObjectId.New()));
        AssertInvalidTemplate(new HierarchyComponent(new Entity(1)));
    }

    [Fact]
    public void RegisterRejectsTemplateWithoutTransform()
    {
        var registry = new NetworkSpawnRegistry();
        var components = new EngineComponent[] { new NetworkReplicationComponent() };

        Assert.Throws<ArgumentException>(() => registry.Register("avatar", components));
    }

    [Fact]
    public void RegisterRejectsTemplateWithoutTransformReplication()
    {
        var registry = new NetworkSpawnRegistry();
        var components = new EngineComponent[] { new TransformComponent() };

        Assert.Throws<ArgumentException>(() => registry.Register("avatar", components));
    }

    [Fact]
    public void RegisterRejectsTemplateWithTransformReplicationDisabled()
    {
        var registry = new NetworkSpawnRegistry();
        var components = new EngineComponent[]
        {
            new TransformComponent(),
            new NetworkReplicationComponent { ReplicateTransform = false }
        };

        Assert.Throws<ArgumentException>(() => registry.Register("avatar", components));
    }

    [Fact]
    public void InstantiateClonesTemplateComponents()
    {
        var registry = new NetworkSpawnRegistry();
        registry.Register("avatar", CreateTemplateComponents());
        var world = new EcsWorld();

        var first = registry.Instantiate(world, "avatar");
        var second = registry.Instantiate(world, "avatar");
        var firstTransform = world.GetComponent<TransformComponent>(first);
        firstTransform.Position = new Vector3(4.0, 5.0, 6.0);
        var secondTransform = world.GetComponent<TransformComponent>(second);

        Assert.NotSame(firstTransform, secondTransform);
        Assert.Equal(Vector3.Zero, secondTransform.Position);
        Assert.Equal("avatar", world.GetComponent<NetworkSpawnComponent>(first).SpawnKey);
        Assert.False(world.TryGetComponent(first, out NetworkIdentityComponent? _));
    }

    [Fact]
    public void InstantiateUnknownKeyThrowsNetworkReplicationException()
    {
        var registry = new NetworkSpawnRegistry();
        var world = new EcsWorld();

        Assert.Throws<NetworkReplicationException>(() => registry.Instantiate(world, "missing"));
    }

    [Fact]
    public void ContainsReportsRegisteredKeys()
    {
        var registry = new NetworkSpawnRegistry();
        registry.Register("avatar", CreateTemplateComponents());

        Assert.True(registry.Contains("avatar"));
        Assert.False(registry.Contains("missing"));
    }

    private static void AssertInvalidTemplate(EngineComponent runtimeComponent)
    {
        var registry = new NetworkSpawnRegistry();
        var components = new EngineComponent[]
        {
            new TransformComponent(),
            new NetworkReplicationComponent(),
            runtimeComponent
        };

        Assert.Throws<ArgumentException>(() => registry.Register("avatar", components));
    }

    private static EngineComponent[] CreateTemplateComponents()
    {
        return new EngineComponent[]
        {
            new TransformComponent(),
            new NetworkReplicationComponent()
        };
    }
}
