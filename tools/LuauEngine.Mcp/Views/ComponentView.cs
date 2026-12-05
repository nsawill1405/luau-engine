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
[JsonDerivedType(typeof(AudioSourceView), "audioSource")]
[JsonDerivedType(typeof(AudioListenerView), "audioListener")]
public abstract record ComponentView;
