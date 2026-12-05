using LuauEngine.Scene;

namespace LuauEngine.Rendering;

// Entities is sorted by id, which for a world built from a document is the document order
internal sealed record ExtractionContext(
    EcsWorld World,
    IReadOnlyList<Entity> Entities,
    Dictionary<Entity, WorldPose> Poses,
    RenderAssetResolver Assets,
    List<string> Warnings)
{
    public string NameOf(Entity entity)
    {
        return EntityNames.Of(World, entity);
    }

    public void Warn(string objectName, string problem, string consequence)
    {
        Warnings.Add("'" + objectName + "' " + problem + "; " + consequence + ".");
    }
}
