using System.Text.Json.Serialization;

namespace LuauEngine.Editor.Core.Layout;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(DockSplitNode), "split")]
[JsonDerivedType(typeof(DockPaneNode), "pane")]
public abstract class DockLayoutNode
{
}

public sealed class DockSplitNode : DockLayoutNode
{
    public const double MinimumRatio = 0.12;
    public const double MaximumRatio = 0.88;

    public DockSplitNode()
    {
    }

    public DockSplitNode(DockOrientation orientation, DockLayoutNode first, DockLayoutNode second, double ratio)
    {
        Orientation = orientation;
        First = first;
        Second = second;
        Ratio = ClampRatio(ratio);
    }

    public DockOrientation Orientation { get; set; }

    public DockLayoutNode First { get; set; } = new DockPaneNode();

    public DockLayoutNode Second { get; set; } = new DockPaneNode();

    public double Ratio { get; set; } = 0.5;

    public static double ClampRatio(double ratio)
    {
        if (double.IsNaN(ratio) || double.IsInfinity(ratio))
        {
            return 0.5;
        }

        return Math.Clamp(ratio, MinimumRatio, MaximumRatio);
    }
}

public sealed class DockPaneNode : DockLayoutNode
{
    public DockPaneNode()
    {
    }

    public DockPaneNode(params DockPanelId[] panels)
    {
        Panels = new List<DockPanelId>(panels);
        ActivePanel = panels.Length > 0 ? panels[0] : DockPanelId.Viewport;
    }

    public List<DockPanelId> Panels { get; set; } = new List<DockPanelId>();

    public DockPanelId ActivePanel { get; set; }
}
