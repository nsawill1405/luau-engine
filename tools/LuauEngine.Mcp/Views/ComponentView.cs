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
public abstract record ComponentView;
