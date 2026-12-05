using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class Physics2DComponentValidationTests
{
    [Fact]
    public void RejectsTwo2DCollidersOnOneObject()
    {
        string message = ValidationMessage(new BoxCollider2DComponent(), new CircleCollider2DComponent());

        Assert.Contains("more than one 2D collider", message);
    }

    [Fact]
    public void RejectsRigidbody2DWithout2DCollider()
    {
        string message = ValidationMessage(new Rigidbody2DComponent());

        Assert.Contains("2D rigidbody but no 2D collider", message);
    }

    [Fact]
    public void RejectsA2DColliderNextToA3DCollider()
    {
        string message = ValidationMessage(new SphereColliderComponent(), new BoxCollider2DComponent());

        Assert.Contains("mixes 2D and 3D physics", message);
    }

    [Fact]
    public void RejectsA2DRigidbodyNextTo3DPhysics()
    {
        string message = ValidationMessage(
            new BoxColliderComponent(),
            new RigidbodyComponent(),
            new Rigidbody2DComponent(),
            new CircleCollider2DComponent());

        Assert.Contains("mixes 2D and 3D physics", message);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    public void RejectsBadDynamicMass(double mass)
    {
        string message = ValidationMessage(new Rigidbody2DComponent { Mass = mass }, new BoxCollider2DComponent());

        Assert.Contains("mass must be positive and finite", message);
    }

    [Fact]
    public void AllowsZeroMassOnKinematicAndAcceptsDefaults()
    {
        Rigidbody2DComponent kinematic = new() { BodyType = RigidbodyType.Kinematic, Mass = 0.0 };

        AssertValid(kinematic, new BoxCollider2DComponent());
        AssertValid(new Rigidbody2DComponent(), new CircleCollider2DComponent());
    }

    [Fact]
    public void RejectsNonFiniteGravityScaleAndBadDamping()
    {
        string gravity = ValidationMessage(
            new Rigidbody2DComponent { GravityScale = double.PositiveInfinity },
            new BoxCollider2DComponent());
        string damping = ValidationMessage(
            new Rigidbody2DComponent { LinearDamping = 1.5 },
            new BoxCollider2DComponent());

        Assert.Contains("gravity scale", gravity);
        Assert.Contains("2D linear damping 1.5", damping);
    }

    [Theory]
    [InlineData(0.0, 1.0)]
    [InlineData(1.0, -1.0)]
    [InlineData(double.NaN, 1.0)]
    public void RejectsBadBoxSize(double x, double y)
    {
        string message = ValidationMessage(new BoxCollider2DComponent { Size = new Vector2(x, y) });

        Assert.Contains("must be positive and finite", message);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(double.PositiveInfinity)]
    public void RejectsBadCircleRadius(double radius)
    {
        string message = ValidationMessage(new CircleCollider2DComponent { Radius = radius });

        Assert.Contains("2D circle radius", message);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(32)]
    public void RejectsLayerOutOfRange(int layer)
    {
        string message = ValidationMessage(new BoxCollider2DComponent { Layer = layer });

        Assert.Contains("between 0 and 31", message);
    }

    [Theory]
    [InlineData(-0.1, 0.0)]
    [InlineData(1.1, 0.0)]
    [InlineData(0.5, -0.1)]
    [InlineData(0.5, 2.0)]
    public void RejectsFrictionAndBouncinessOutsideUnitRange(double friction, double bounciness)
    {
        CircleCollider2DComponent circle = new() { Friction = friction, Bounciness = bounciness };

        string message = ValidationMessage(circle);

        Assert.Contains("must be between 0 and 1", message);
    }

    [Fact]
    public void RejectsNonFiniteOffset()
    {
        string message = ValidationMessage(new BoxCollider2DComponent { Offset = new Vector2(double.NaN, 0.0) });

        Assert.Contains("offset that is not finite", message);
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
        SceneObject sceneObject = scene.CreateObject("Physics 2D Object");
        foreach (EngineComponent component in components)
        {
            sceneObject.AddComponent(component);
        }

        return scene;
    }
}
