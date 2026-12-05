using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class Physics2DComponentSerializationTests
{
    [Fact]
    public void Rigidbody2DRoundTripsEveryField()
    {
        Rigidbody2DComponent original = new()
        {
            BodyType = RigidbodyType.Kinematic,
            Mass = 3.5,
            GravityScale = -0.5,
            LinearDamping = 0.25
        };

        Rigidbody2DComponent loaded = RoundTrip(original, new CircleCollider2DComponent());

        Assert.Equal(RigidbodyType.Kinematic, loaded.BodyType);
        Assert.Equal(3.5, loaded.Mass);
        Assert.Equal(-0.5, loaded.GravityScale);
        Assert.Equal(0.25, loaded.LinearDamping);
    }

    [Fact]
    public void BoxCollider2DRoundTripsEveryField()
    {
        BoxCollider2DComponent original = new()
        {
            Size = new Vector2(2.0, 0.5),
            Offset = new Vector2(0.25, -1.0),
            IsTrigger = true,
            Layer = 9,
            CollidesWith = 0b110u,
            Friction = 0.8,
            Bounciness = 0.3
        };

        BoxCollider2DComponent loaded = RoundTrip(original);

        Assert.Equal(new Vector2(2.0, 0.5), loaded.Size);
        Assert.Equal(new Vector2(0.25, -1.0), loaded.Offset);
        Assert.True(loaded.IsTrigger);
        Assert.Equal(9, loaded.Layer);
        Assert.Equal(0b110u, loaded.CollidesWith);
        Assert.Equal(0.8, loaded.Friction);
        Assert.Equal(0.3, loaded.Bounciness);
    }

    [Fact]
    public void CircleCollider2DRoundTripsEveryField()
    {
        CircleCollider2DComponent original = new()
        {
            Radius = 0.75,
            Offset = new Vector2(0.0, 0.5),
            Layer = 31,
            CollidesWith = 1u,
            Friction = 0.0,
            Bounciness = 1.0
        };

        CircleCollider2DComponent loaded = RoundTrip(original);

        Assert.Equal(0.75, loaded.Radius);
        Assert.Equal(new Vector2(0.0, 0.5), loaded.Offset);
        Assert.Equal(31, loaded.Layer);
        Assert.Equal(1u, loaded.CollidesWith);
        Assert.Equal(0.0, loaded.Friction);
        Assert.Equal(1.0, loaded.Bounciness);
    }

    [Fact]
    public void WritesTypeNamesAndVector2AsXYObject()
    {
        SceneDocument scene = new();
        SceneObject sceneObject = scene.CreateObject("Player");
        sceneObject.AddComponent(new BoxCollider2DComponent { Offset = new Vector2(1.5, -2.0) });
        sceneObject.AddComponent(new Rigidbody2DComponent());
        SceneObject coin = scene.CreateObject("Coin");
        coin.AddComponent(new CircleCollider2DComponent());

        string json = SceneSerializer.Serialize(scene);
        string compact = json.Replace(" ", "", StringComparison.Ordinal).Replace("\n", "", StringComparison.Ordinal);

        Assert.Contains("\"type\": \"boxCollider2d\"", json);
        Assert.Contains("\"type\": \"rigidbody2d\"", json);
        Assert.Contains("\"type\": \"circleCollider2d\"", json);
        Assert.Contains("\"offset\":{\"x\":1.5,\"y\":-2}", compact);
        Assert.Contains("\"size\":{\"x\":1,\"y\":1}", compact);
    }

    [Fact]
    public void DeserializerRejectsUnknown2DField()
    {
        SceneDocument scene = new();
        scene.CreateObject("Ground").AddComponent(new BoxCollider2DComponent());
        string valid = SceneSerializer.Serialize(scene);
        string json = valid.Replace("\"bounciness\"", "\"springiness\"", StringComparison.Ordinal);

        Assert.Throws<SceneSerializationException>(() => SceneSerializer.Deserialize(json));
    }

    [Fact]
    public void ClonesCopy2DFields()
    {
        CircleCollider2DComponent circle = new() { Radius = 2.0, Friction = 0.1, Offset = new Vector2(1.0, 2.0) };
        Rigidbody2DComponent rigidbody = new() { GravityScale = 3.0 };

        CircleCollider2DComponent circleClone = Assert.IsType<CircleCollider2DComponent>(circle.Clone());
        Rigidbody2DComponent rigidbodyClone = Assert.IsType<Rigidbody2DComponent>(rigidbody.Clone());

        Assert.NotSame(circle, circleClone);
        Assert.Equal(2.0, circleClone.Radius);
        Assert.Equal(0.1, circleClone.Friction);
        Assert.Equal(new Vector2(1.0, 2.0), circleClone.Offset);
        Assert.Equal(3.0, rigidbodyClone.GravityScale);
    }

    private static T RoundTrip<T>(T component, EngineComponent? companion = null) where T : EngineComponent
    {
        SceneDocument scene = new();
        SceneObject sceneObject = scene.CreateObject("Physics 2D Object");
        sceneObject.AddComponent(component);
        if (companion != null)
        {
            sceneObject.AddComponent(companion);
        }

        string json = SceneSerializer.Serialize(scene);
        SceneDocument loaded = SceneSerializer.Deserialize(json);
        return loaded.Objects[0].GetComponent<T>()!;
    }
}
