using System.Text.Json.Nodes;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class PhysicsComponentSerializationTests
{
    [Fact]
    public void RigidbodyRoundTripsEveryField()
    {
        RigidbodyComponent original = new()
        {
            BodyType = RigidbodyType.Kinematic,
            Mass = 4.5,
            LinearDamping = 0.2,
            AngularDamping = 0.4,
            UseGravity = false
        };

        RigidbodyComponent loaded = RoundTrip(original, new BoxColliderComponent());

        Assert.Equal(RigidbodyType.Kinematic, loaded.BodyType);
        Assert.Equal(4.5, loaded.Mass);
        Assert.Equal(0.2, loaded.LinearDamping);
        Assert.Equal(0.4, loaded.AngularDamping);
        Assert.False(loaded.UseGravity);
    }

    [Fact]
    public void FreezeRotationRoundTrips()
    {
        RigidbodyComponent original = new() { FreezeRotation = true };

        RigidbodyComponent loaded = RoundTrip(original, new BoxColliderComponent());

        Assert.True(loaded.FreezeRotation);
    }

    [Fact]
    public void MissingFreezeRotationLoadsAsFalseAndUnknownFieldsStillFail()
    {
        SceneDocument scene = new();
        SceneObject sceneObject = scene.CreateObject("Body");
        sceneObject.AddComponent(new BoxColliderComponent());
        sceneObject.AddComponent(new RigidbodyComponent());
        string json = SceneSerializer.Serialize(scene);
        JsonNode root = JsonNode.Parse(json)!;
        JsonObject rigidbodyData = FindComponentData(root, "rigidbody");
        Assert.False(rigidbodyData["freezeRotation"]!.GetValue<bool>());

        rigidbodyData.Remove("freezeRotation");
        string withoutField = root.ToJsonString();
        SceneDocument loaded = SceneSerializer.Deserialize(withoutField);
        Assert.False(loaded.Objects[0].GetComponent<RigidbodyComponent>()!.FreezeRotation);

        rigidbodyData["freezeRotations"] = true;
        string withUnknownField = root.ToJsonString();
        Assert.Throws<SceneSerializationException>(() => SceneSerializer.Deserialize(withUnknownField));
    }

    [Fact]
    public void BoxColliderRoundTripsEveryField()
    {
        BoxColliderComponent original = new()
        {
            Size = new Vector3(2.0, 3.0, 4.0),
            Center = new Vector3(0.5, -1.0, 0.0),
            IsTrigger = true,
            Layer = 7,
            CollidesWith = 0b1010u
        };

        BoxColliderComponent loaded = RoundTrip(original);

        Assert.Equal(new Vector3(2.0, 3.0, 4.0), loaded.Size);
        Assert.Equal(new Vector3(0.5, -1.0, 0.0), loaded.Center);
        Assert.True(loaded.IsTrigger);
        Assert.Equal(7, loaded.Layer);
        Assert.Equal(0b1010u, loaded.CollidesWith);
    }

    [Fact]
    public void SphereColliderRoundTripsEveryField()
    {
        SphereColliderComponent original = new()
        {
            Radius = 1.25,
            Center = new Vector3(0.0, 1.0, 0.0),
            Layer = 31,
            CollidesWith = 1u
        };

        SphereColliderComponent loaded = RoundTrip(original);

        Assert.Equal(1.25, loaded.Radius);
        Assert.Equal(new Vector3(0.0, 1.0, 0.0), loaded.Center);
        Assert.False(loaded.IsTrigger);
        Assert.Equal(31, loaded.Layer);
        Assert.Equal(1u, loaded.CollidesWith);
    }

    [Fact]
    public void CapsuleColliderRoundTripsEveryField()
    {
        CapsuleColliderComponent original = new()
        {
            Radius = 0.3,
            Length = 1.8,
            Center = new Vector3(0.0, 0.9, 0.0),
            IsTrigger = true,
            Layer = 2,
            CollidesWith = uint.MaxValue
        };

        CapsuleColliderComponent loaded = RoundTrip(original);

        Assert.Equal(0.3, loaded.Radius);
        Assert.Equal(1.8, loaded.Length);
        Assert.Equal(new Vector3(0.0, 0.9, 0.0), loaded.Center);
        Assert.True(loaded.IsTrigger);
        Assert.Equal(2, loaded.Layer);
        Assert.Equal(uint.MaxValue, loaded.CollidesWith);
    }

    [Fact]
    public void PhysicsComponentsUseTheirSceneTypeNames()
    {
        SceneDocument scene = new();
        SceneObject sceneObject = scene.CreateObject("Body");
        sceneObject.AddComponent(new SphereColliderComponent());
        sceneObject.AddComponent(new RigidbodyComponent());

        string json = SceneSerializer.Serialize(scene);

        Assert.Contains("\"type\": \"sphereCollider\"", json);
        Assert.Contains("\"type\": \"rigidbody\"", json);
        Assert.Contains("\"bodyType\": \"dynamic\"", json);
    }

    [Fact]
    public void ClonesCopyPhysicsFields()
    {
        CapsuleColliderComponent capsule = new() { Radius = 0.2, Length = 3.0, Layer = 4, IsTrigger = true };
        RigidbodyComponent rigidbody = new() { Mass = 9.0, UseGravity = false, FreezeRotation = true };

        CapsuleColliderComponent capsuleClone = Assert.IsType<CapsuleColliderComponent>(capsule.Clone());
        RigidbodyComponent rigidbodyClone = Assert.IsType<RigidbodyComponent>(rigidbody.Clone());

        Assert.NotSame(capsule, capsuleClone);
        Assert.Equal(3.0, capsuleClone.Length);
        Assert.Equal(4, capsuleClone.Layer);
        Assert.True(capsuleClone.IsTrigger);
        Assert.Equal(9.0, rigidbodyClone.Mass);
        Assert.False(rigidbodyClone.UseGravity);
        Assert.True(rigidbodyClone.FreezeRotation);
    }

    private static JsonObject FindComponentData(JsonNode root, string componentType)
    {
        foreach (JsonNode? component in root["objects"]![0]!["components"]!.AsArray())
        {
            if (component!["type"]!.GetValue<string>() == componentType)
            {
                return component["data"]!.AsObject();
            }
        }

        throw new InvalidOperationException("No " + componentType + " component in the scene JSON.");
    }

    private static T RoundTrip<T>(T component, EngineComponent? companion = null) where T : EngineComponent
    {
        SceneDocument scene = new();
        SceneObject sceneObject = scene.CreateObject("Physics Object");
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
