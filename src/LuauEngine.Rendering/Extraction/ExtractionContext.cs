using LuauEngine.Scene;

namespace LuauEngine.Rendering;

internal sealed record ExtractionContext(
    SceneDocument Document,
    Dictionary<SceneObjectId, WorldPose> Poses,
    RenderAssetResolver Assets,
    List<string> Warnings)
{
    public void Warn(string objectName, string problem, string consequence)
    {
        Warnings.Add("'" + objectName + "' " + problem + "; " + consequence + ".");
    }
}
