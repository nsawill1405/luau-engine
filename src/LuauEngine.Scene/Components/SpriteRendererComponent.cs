namespace LuauEngine.Scene;

public sealed class SpriteRendererComponent : EngineComponent
{
    public string SpriteAssetId { get; set; } = string.Empty;

    public int SortingOrder { get; set; }

    public override EngineComponent Clone()
    {
        return new SpriteRendererComponent
        {
            SpriteAssetId = SpriteAssetId,
            SortingOrder = SortingOrder
        };
    }
}
