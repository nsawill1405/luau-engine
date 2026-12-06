using System.Text.Json.Serialization;

namespace LuauEngine.Mcp.Views;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(TransformView), "transform")]
[JsonDerivedType(typeof(CameraView), "camera")]
[JsonDerivedType(typeof(LightView), "light")]
[JsonDerivedType(typeof(MeshRendererView), "meshRenderer")]
[JsonDerivedType(typeof(SpriteRendererView), "spriteRenderer")]
[JsonDerivedType(typeof(ScriptView), "script")]
[JsonDerivedType(typeof(NetworkReplicationView), "networkReplication")]
[JsonDerivedType(typeof(RigidbodyView), "rigidbody")]
[JsonDerivedType(typeof(BoxColliderView), "boxCollider")]
[JsonDerivedType(typeof(SphereColliderView), "sphereCollider")]
[JsonDerivedType(typeof(CapsuleColliderView), "capsuleCollider")]
[JsonDerivedType(typeof(Rigidbody2DView), "rigidbody2d")]
[JsonDerivedType(typeof(BoxCollider2DView), "boxCollider2d")]
[JsonDerivedType(typeof(CircleCollider2DView), "circleCollider2d")]
[JsonDerivedType(typeof(AudioSourceView), "audioSource")]
[JsonDerivedType(typeof(AudioListenerView), "audioListener")]
[JsonDerivedType(typeof(ScreenGuiView), "screenGui")]
[JsonDerivedType(typeof(GuiElementView), "guiElement")]
[JsonDerivedType(typeof(ParticleEmitterView), "particleEmitter")]
[JsonDerivedType(typeof(TilemapView), "tilemap")]
[JsonDerivedType(typeof(SpriteAnimatorView), "spriteAnimator")]
public abstract record ComponentView;
