using LuauEngine.Scene;

namespace LuauEngine.Gameplay;

// the per-player template extracted from a scene document: every component of the template object
// except the marker itself, keyed by the scene object id so host and client register it identically
public sealed record NetworkPlayerTemplate(
    string SpawnKey,
    IReadOnlyList<EngineComponent> Components,
    Vector3 Position,
    Vector3 RotationDegrees)
{
    public static NetworkPlayerTemplate? Extract(SceneDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        foreach (SceneObject sceneObject in document.Objects)
        {
            if (!sceneObject.Components.Any(component => component is NetworkPlayerComponent))
            {
                continue;
            }

            List<EngineComponent> components = sceneObject.Components
                .Where(component => component is not NetworkPlayerComponent)
                .Select(component => component.Clone())
                .ToList();
            Vector3 position = Vector3.Zero;
            Vector3 rotation = Vector3.Zero;
            TransformComponent? transform = components.OfType<TransformComponent>().FirstOrDefault();
            if (transform is not null)
            {
                position = transform.Position;
                rotation = transform.RotationDegrees;
            }

            return new NetworkPlayerTemplate(sceneObject.Id.Value.ToString("N"), components, position, rotation);
        }

        return null;
    }
}
