namespace LuauEngine.Scene;

public sealed class MeshRendererComponent : EngineComponent
{
    public string MeshAssetId { get; set; } = string.Empty;

    public string MaterialAssetId { get; set; } = string.Empty;

    public override EngineComponent Clone()
    {
        return new MeshRendererComponent
        {
            MeshAssetId = MeshAssetId,
            MaterialAssetId = MaterialAssetId
        };
    }
}
