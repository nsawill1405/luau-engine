namespace LuauEngine.Scene;

public sealed class GuiElementComponent : EngineComponent
{
    public const double DefaultWidth = 220.0;
    public const double DefaultHeight = 64.0;
    public const double DefaultFontSize = 24.0;
    public const double DefaultBackgroundOpacity = 0.85;
    public const double DefaultBorderThickness = 1.0;

    public GuiElementKind Kind { get; set; } = GuiElementKind.Frame;

    public GuiAnchor Anchor { get; set; } = GuiAnchor.TopLeft;

    public Vector2 Position { get; set; } = new(24.0, 24.0);

    public Vector2 Size { get; set; } = new(DefaultWidth, DefaultHeight);

    public bool Visible { get; set; } = true;

    public int ZIndex { get; set; }

    public string BackgroundColor { get; set; } = "#1E222B";

    public double BackgroundOpacity { get; set; } = DefaultBackgroundOpacity;

    public string BorderColor { get; set; } = "#3A4254";

    public double BorderThickness { get; set; } = DefaultBorderThickness;

    public string Text { get; set; } = string.Empty;

    public string TextColor { get; set; } = "#FFFFFF";

    public double FontSize { get; set; } = DefaultFontSize;

    public double Progress { get; set; } = 1.0;

    public string FillColor { get; set; } = "#2ECC71";

    public override EngineComponent Clone()
    {
        return new GuiElementComponent
        {
            Kind = Kind,
            Anchor = Anchor,
            Position = Position,
            Size = Size,
            Visible = Visible,
            ZIndex = ZIndex,
            BackgroundColor = BackgroundColor,
            BackgroundOpacity = BackgroundOpacity,
            BorderColor = BorderColor,
            BorderThickness = BorderThickness,
            Text = Text,
            TextColor = TextColor,
            FontSize = FontSize,
            Progress = Progress,
            FillColor = FillColor
        };
    }
}
