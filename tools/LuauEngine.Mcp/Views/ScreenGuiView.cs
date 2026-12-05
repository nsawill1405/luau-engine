namespace LuauEngine.Mcp.Views;

public sealed record ScreenGuiView(
    bool Enabled,
    int DisplayOrder,
    double ReferenceWidth,
    double ReferenceHeight) : ComponentView;

public sealed record GuiElementView(
    string Kind,
    string Anchor,
    double[] Position,
    double[] Size,
    bool Visible,
    int ZIndex,
    string BackgroundColor,
    double BackgroundOpacity,
    string BorderColor,
    double BorderThickness,
    string Text,
    string TextColor,
    double FontSize,
    double Progress,
    string FillColor) : ComponentView;
