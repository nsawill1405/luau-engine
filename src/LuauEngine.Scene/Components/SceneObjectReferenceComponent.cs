namespace LuauEngine.Scene;

public sealed class SceneObjectReferenceComponent : EngineComponent
{
    public SceneObjectReferenceComponent(SceneObjectId sceneObjectId)
    {
        SceneObjectId = sceneObjectId;
    }

    public SceneObjectId SceneObjectId { get; }

    public override EngineComponent Clone()
    {
        return new SceneObjectReferenceComponent(SceneObjectId);
    }
}
