using LuauEngine.Editor.Core.Models;
using ModelContextProtocol;

namespace LuauEngine.Mcp.Scenes;

public static class ObjectKindNames
{
    public const string Allowed = "empty, camera, light, mesh, sprite";

    public static SceneNodeKind Parse(string kindName)
    {
        return kindName switch
        {
            "empty" => SceneNodeKind.Empty,
            "camera" => SceneNodeKind.Camera,
            "light" => SceneNodeKind.DirectionalLight,
            "mesh" => SceneNodeKind.Mesh,
            "sprite" => SceneNodeKind.Sprite,
            _ => throw new McpException("Unknown object kind '" + kindName + "'. Use one of: " + Allowed + ".")
        };
    }
}
