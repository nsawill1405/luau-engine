namespace LuauEngine.Editor.Core.Layout;

public enum DockPanelId
{
    Viewport,
    Explorer,
    Properties,
    BottomDock
}

public static class DockPanelMetadata
{
    public static string Title(DockPanelId panel)
    {
        return panel switch
        {
            DockPanelId.Viewport => "Viewport",
            DockPanelId.Explorer => "Explorer",
            DockPanelId.Properties => "Properties",
            DockPanelId.BottomDock => "Output & Assets",
            _ => panel.ToString()
        };
    }

    // the viewport can never be hidden or floated so the user can never lose the scene
    public static bool CanHide(DockPanelId panel)
    {
        return panel != DockPanelId.Viewport;
    }

    public static bool CanFloat(DockPanelId panel)
    {
        return panel != DockPanelId.Viewport;
    }

    public static IReadOnlyList<DockPanelId> All { get; } = new[]
    {
        DockPanelId.Viewport,
        DockPanelId.Explorer,
        DockPanelId.Properties,
        DockPanelId.BottomDock
    };
}
