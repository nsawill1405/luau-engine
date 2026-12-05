using System.ComponentModel;
using LuauEngine.Mcp.Scenes;
using LuauEngine.Mcp.Views;
using LuauEngine.Mcp.Workspace;
using LuauEngine.Scene;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace LuauEngine.Mcp.Tools;

[McpServerToolType]
public static class SceneComponentTools
{
    [McpServerTool(Name = "set_transform")]
    [Description(
        "Sets any of an object's Transform position, rotation in degrees, and scale. " +
        "Each value is [x, y, z]; omitted ones keep their value.")]
    public static SceneObjectView SetTransform(
        WorkspaceRoot root,
        [Description("Root-relative path of the .scene file.")] string path,
        [Description("Id of the object.")] string id,
        [Description("New position as [x, y, z].")] double[]? position = null,
        [Description("New rotation in degrees as [x, y, z].")] double[]? rotationDegrees = null,
        [Description("New scale as [x, y, z].")] double[]? scale = null)
    {
        string scenePath = root.ResolveScene(path);
        SceneDocument document = SceneFileStore.Load(scenePath);
        SceneObject sceneObject = SceneObjectLookup.Require(document, id);
        TransformComponent transform = sceneObject.GetComponent<TransformComponent>()
            ?? throw new McpException("Scene object '" + id + "' has no Transform.");

        if (position is not null)
        {
            transform.Position = VectorArgument.Parse("position", position);
        }

        if (rotationDegrees is not null)
        {
            transform.RotationDegrees = VectorArgument.Parse("rotationDegrees", rotationDegrees);
        }

        if (scale is not null)
        {
            transform.Scale = VectorArgument.Parse("scale", scale);
        }

        SceneFileStore.Save(scenePath, document);
        return SceneViewBuilder.BuildObject(sceneObject);
    }

    [McpServerTool(Name = "add_component")]
    [Description(
        "Adds a component with default values to an object. " +
        "Fails if the object already has that component type. " +
        "An object takes at most one collider, and a rigidbody needs a collider added first.")]
    public static SceneObjectView AddComponent(
        WorkspaceRoot root,
        [Description("Root-relative path of the .scene file.")] string path,
        [Description("Id of the object.")] string id,
        [Description("One of: " + ComponentTypeNames.Allowed + ".")] string type)
    {
        string scenePath = root.ResolveScene(path);
        EngineComponent component = ComponentTypeNames.Create(type);
        SceneDocument document = SceneFileStore.Load(scenePath);
        SceneObject sceneObject = SceneObjectLookup.Require(document, id);

        bool hasSameType = false;
        foreach (EngineComponent existing in sceneObject.Components)
        {
            if (existing.GetType() == component.GetType())
            {
                hasSameType = true;
            }
        }

        if (hasSameType)
        {
            throw new McpException("Scene object '" + sceneObject.Name + "' already has a " + type + " component.");
        }

        sceneObject.AddComponent(component);
        SceneFileStore.Save(scenePath, document);
        return SceneViewBuilder.BuildObject(sceneObject);
    }
}
