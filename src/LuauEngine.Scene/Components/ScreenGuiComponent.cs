namespace LuauEngine.Scene;

public sealed class ScreenGuiComponent : EngineComponent
{
    public const double DefaultReferenceWidth = 1280.0;
    public const double DefaultReferenceHeight = 720.0;

    public bool Enabled { get; set; } = true;

    public int DisplayOrder { get; set; }

    public double ReferenceWidth { get; set; } = DefaultReferenceWidth;

    public double ReferenceHeight { get; set; } = DefaultReferenceHeight;

    public override EngineComponent Clone()
    {
        return new ScreenGuiComponent
        {
            Enabled = Enabled,
            DisplayOrder = DisplayOrder,
            ReferenceWidth = ReferenceWidth,
            ReferenceHeight = ReferenceHeight
        };
    }
}
