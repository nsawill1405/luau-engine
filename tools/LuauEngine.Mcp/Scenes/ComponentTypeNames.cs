using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;
using ModelContextProtocol;

namespace LuauEngine.Mcp.Scenes;

public static class ComponentTypeNames
{
    public const string Allowed =
        "camera, light, mesh, sprite, script, network_replication, " +
        "rigidbody, box_collider, sphere_collider, capsule_collider, audio_source, audio_listener";

    public static EngineComponent Create(string typeName)
    {
        return typeName switch
        {
            "camera" => CreateKindComponent(SceneNodeKind.Camera),
            "light" => CreateKindComponent(SceneNodeKind.DirectionalLight),
            "mesh" => CreateKindComponent(SceneNodeKind.Mesh),
            "sprite" => CreateKindComponent(SceneNodeKind.Sprite),
            "script" => new ScriptComponent(),
            "network_replication" => new NetworkReplicationComponent(),
            "rigidbody" => new RigidbodyComponent(),
            "box_collider" => new BoxColliderComponent(),
            "sphere_collider" => new SphereColliderComponent(),
            "capsule_collider" => new CapsuleColliderComponent(),
            "audio_source" => new AudioSourceComponent(),
            "audio_listener" => new AudioListenerComponent(),
            _ => throw new McpException("Unknown component type '" + typeName + "'. Use one of: " + Allowed + ".")
        };
    }

    private static EngineComponent CreateKindComponent(SceneNodeKind kind)
    {
        EngineComponent? component = SceneNodeKinds.CreateKindComponent(kind);
        if (component is null)
        {
            throw new InvalidOperationException("Scene node kind " + kind + " has no component.");
        }

        return component;
    }
}
