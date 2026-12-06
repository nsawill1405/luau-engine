using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SceneNodeKindTests
{
    [Fact]
    public void ComponentAwareKindsCoverGameplayAndUiObjects()
    {
        Assert.Equal(SceneNodeKind.Tilemap, KindOf(new TilemapComponent()));
        Assert.Equal(SceneNodeKind.SpriteAnimator, KindOf(new SpriteAnimatorComponent()));
        Assert.Equal(SceneNodeKind.ParticleEmitter, KindOf(new ParticleEmitterComponent()));
        Assert.Equal(SceneNodeKind.AudioSource, KindOf(new AudioSourceComponent()));
        Assert.Equal(SceneNodeKind.NetworkPlayer, KindOf(new NetworkPlayerComponent()));
        Assert.Equal(SceneNodeKind.Script, KindOf(new ScriptComponent()));
        Assert.Equal(SceneNodeKind.Rigidbody, KindOf(new RigidbodyComponent()));
        Assert.Equal(SceneNodeKind.Collider, KindOf(new BoxColliderComponent()));
    }

    [Fact]
    public void LightIconsFollowTheLightKind()
    {
        Assert.Equal(SceneNodeKind.DirectionalLight, KindOf(new LightComponent { Kind = LightKind.Directional }));
        Assert.Equal(SceneNodeKind.PointLight, KindOf(new LightComponent { Kind = LightKind.Point }));
        Assert.Equal(SceneNodeKind.SpotLight, KindOf(new LightComponent { Kind = LightKind.Spot }));
    }

    private static SceneNodeKind KindOf(EngineComponent component)
    {
        SceneDocument document = new();
        SceneObject sceneObject = document.CreateObject("Icon Test");
        sceneObject.AddComponent(component);
        return SceneNodeKinds.FromObject(sceneObject);
    }
}
