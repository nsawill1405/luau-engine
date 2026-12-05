using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class PhysicsComponentValidationTests
{
    [Fact]
    public void RejectsTwoCollidersOnOneObject()
    {
        string message = ValidationMessage(new BoxColliderComponent(), new SphereColliderComponent());

        Assert.Contains("more than one collider", message);
    }

    [Fact]
    public void RejectsRigidbodyWithoutCollider()
    {
        string message = ValidationMessage(new RigidbodyComponent());

        Assert.Contains("rigidbody but no collider", message);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void RejectsBadDynamicMass(double mass)
    {
        string message = ValidationMessage(new RigidbodyComponent { Mass = mass }, new BoxColliderComponent());

        Assert.Contains("mass must be positive and finite", message);
    }

    [Fact]
    public void AllowsZeroMassOnKinematicBody()
    {
        RigidbodyComponent rigidbody = new() { BodyType = RigidbodyType.Kinematic, Mass = 0.0 };

        AssertValid(rigidbody, new BoxColliderComponent());
    }

    [Theory]
    [InlineData(0.0, 1.0, 1.0)]
    [InlineData(1.0, -2.0, 1.0)]
    [InlineData(1.0, 1.0, double.NaN)]
    public void RejectsBadBoxSize(double x, double y, double z)
    {
        BoxColliderComponent box = new() { Size = new Vector3(x, y, z) };

        Assert.Contains("box size", ValidationMessage(box));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(double.PositiveInfinity)]
    public void RejectsBadSphereRadius(double radius)
    {
        Assert.Contains("sphere radius", ValidationMessage(new SphereColliderComponent { Radius = radius }));
    }

    [Fact]
    public void RejectsBadCapsuleRadiusAndLength()
    {
        string radiusMessage = ValidationMessage(new CapsuleColliderComponent { Radius = -0.5 });
        string lengthMessage = ValidationMessage(new CapsuleColliderComponent { Length = 0.0 });

        Assert.Contains("capsule radius", radiusMessage);
        Assert.Contains("capsule length", lengthMessage);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(32)]
    public void RejectsLayerOutsideRange(int layer)
    {
        string message = ValidationMessage(new SphereColliderComponent { Layer = layer });

        Assert.Contains("between 0 and 31", message);
    }

    [Theory]
    [InlineData(-0.1, 0.0)]
    [InlineData(0.0, 1.5)]
    [InlineData(double.NaN, 0.0)]
    public void RejectsDampingOutsideZeroToOne(double linear, double angular)
    {
        RigidbodyComponent rigidbody = new() { LinearDamping = linear, AngularDamping = angular };

        string message = ValidationMessage(rigidbody, new SphereColliderComponent());

        Assert.Contains("must be between 0 and 1", message);
    }

    [Fact]
    public void DeserializerRejectsUnknownColliderField()
    {
        SceneDocument scene = new();
        SceneObject sceneObject = scene.CreateObject("Ground");
        sceneObject.AddComponent(new BoxColliderComponent());
        string valid = SceneSerializer.Serialize(scene);
        string json = valid.Replace("\"isTrigger\"", "\"isGhost\"", StringComparison.Ordinal);

        Assert.Throws<SceneSerializationException>(() => SceneSerializer.Deserialize(json));
    }

    private static string ValidationMessage(params EngineComponent[] components)
    {
        SceneDocument scene = BuildScene(components);
        SceneSerializationException exception = Assert.Throws<SceneSerializationException>(
            () => SceneValidator.Validate(scene));
        return exception.Message;
    }

    private static void AssertValid(params EngineComponent[] components)
    {
        SceneDocument scene = BuildScene(components);
        SceneValidator.Validate(scene);
    }

    private static SceneDocument BuildScene(EngineComponent[] components)
    {
        SceneDocument scene = new();
        SceneObject sceneObject = scene.CreateObject("Physics Object");
        foreach (EngineComponent component in components)
        {
            sceneObject.AddComponent(component);
        }

        return scene;
    }
}
