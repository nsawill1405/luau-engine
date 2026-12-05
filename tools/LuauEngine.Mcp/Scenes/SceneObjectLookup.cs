using LuauEngine.Scene;
using ModelContextProtocol;

namespace LuauEngine.Mcp.Scenes;

public static class SceneObjectLookup
{
    public static SceneObjectId ParseId(string idText)
    {
        bool isGuid = Guid.TryParse(idText, out Guid value);
        if (!isGuid || value == Guid.Empty)
        {
            throw new McpException("'" + idText + "' is not a scene object id.");
        }

        return new SceneObjectId(value);
    }

    public static SceneObject Require(SceneDocument document, string idText)
    {
        SceneObjectId id = ParseId(idText);
        SceneObject? sceneObject = document.FindObject(id);
        if (sceneObject is null)
        {
            throw new McpException("Scene object '" + idText + "' was not found.");
        }

        return sceneObject;
    }
}
