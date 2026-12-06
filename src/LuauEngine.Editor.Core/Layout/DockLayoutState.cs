using System.Text.Json;
using System.Text.Json.Serialization;

namespace LuauEngine.Editor.Core.Layout;

public sealed class DockLayoutState
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() }
    };

    public DockLayoutNode Root { get; set; } = new DockPaneNode(DockPanelId.Viewport);

    public List<DockPanelId> FloatingPanels { get; set; } = new List<DockPanelId>();

    public List<DockPanelId> HiddenPanels { get; set; } = new List<DockPanelId>();

    public static DockLayoutState CreateDefault()
    {
        DockLayoutState state = new()
        {
            Root = new DockSplitNode(
                DockOrientation.Horizontal,
                new DockSplitNode(
                    DockOrientation.Vertical,
                    new DockPaneNode(DockPanelId.Viewport),
                    new DockPaneNode(DockPanelId.BottomDock),
                    0.72),
                new DockSplitNode(
                    DockOrientation.Vertical,
                    new DockPaneNode(DockPanelId.Explorer),
                    new DockPaneNode(DockPanelId.Properties),
                    0.42),
                0.74)
        };
        return state;
    }

    public static DockLayoutState CreateExplorerLeftPropertiesRight()
    {
        DockLayoutState state = new()
        {
            Root = new DockSplitNode(
                DockOrientation.Horizontal,
                new DockPaneNode(DockPanelId.Explorer),
                new DockSplitNode(
                    DockOrientation.Horizontal,
                    new DockSplitNode(
                        DockOrientation.Vertical,
                        new DockPaneNode(DockPanelId.Viewport),
                        new DockPaneNode(DockPanelId.BottomDock),
                        0.72),
                    new DockPaneNode(DockPanelId.Properties),
                    0.74),
                0.20)
        };
        return state;
    }

    public static DockLayoutState CreateSideBySideInspector()
    {
        DockLayoutState state = new()
        {
            Root = new DockSplitNode(
                DockOrientation.Horizontal,
                new DockSplitNode(
                    DockOrientation.Vertical,
                    new DockPaneNode(DockPanelId.Viewport),
                    new DockPaneNode(DockPanelId.BottomDock),
                    0.72),
                new DockSplitNode(
                    DockOrientation.Horizontal,
                    new DockPaneNode(DockPanelId.Explorer),
                    new DockPaneNode(DockPanelId.Properties),
                    0.50),
                0.60)
        };
        return state;
    }

    public void MovePanel(DockPanelId panel, DockPanelId targetPanel, DockDropZone zone)
    {
        DockPaneNode? targetPane = FindPane(targetPanel);
        if (targetPane is null)
        {
            return;
        }

        if (panel == targetPanel && targetPane.Panels.Count <= 1)
        {
            return;
        }

        if (zone == DockDropZone.Center)
        {
            if (targetPane.Panels.Contains(panel))
            {
                targetPane.ActivePanel = panel;
                return;
            }

            RemovePanel(panel);
            targetPane = FindPane(targetPanel);
            if (targetPane is null)
            {
                return;
            }

            targetPane.Panels.Add(panel);
            targetPane.ActivePanel = panel;
            Normalize();
            return;
        }

        RemovePanel(panel);
        targetPane = FindPane(targetPanel);
        if (targetPane is null)
        {
            return;
        }

        DockPaneNode newPane = new(panel);
        DockOrientation orientation = zone is DockDropZone.Left or DockDropZone.Right
            ? DockOrientation.Horizontal
            : DockOrientation.Vertical;
        bool newFirst = zone is DockDropZone.Left or DockDropZone.Top;
        DockSplitNode split = new(
            orientation,
            newFirst ? newPane : targetPane,
            newFirst ? targetPane : newPane,
            0.5);
        ReplaceNode(targetPane, split);
        Normalize();
    }

    public void MovePanelToRootEdge(DockPanelId panel, DockDropZone edge)
    {
        if (edge == DockDropZone.Center)
        {
            return;
        }

        RemovePanel(panel);
        DockPaneNode newPane = new(panel);
        DockLayoutNode existingRoot = Root;
        bool horizontal = edge is DockDropZone.Left or DockDropZone.Right;
        bool newFirst = edge is DockDropZone.Left or DockDropZone.Top;
        double ratio = newFirst ? 0.24 : 0.76;
        Root = new DockSplitNode(
            horizontal ? DockOrientation.Horizontal : DockOrientation.Vertical,
            newFirst ? newPane : existingRoot,
            newFirst ? existingRoot : newPane,
            ratio);
        Normalize();
    }

    public void FloatPanel(DockPanelId panel)
    {
        if (!DockPanelMetadata.CanFloat(panel) || FloatingPanels.Contains(panel))
        {
            return;
        }

        HiddenPanels.Remove(panel);
        RemovePanel(panel);
        if (!FloatingPanels.Contains(panel))
        {
            FloatingPanels.Add(panel);
        }

        Normalize();
    }

    public void DockFloatingPanel(
        DockPanelId panel,
        DockPanelId? targetPanel = null,
        DockDropZone zone = DockDropZone.Right)
    {
        if (!FloatingPanels.Remove(panel))
        {
            return;
        }

        DockPanelId target = targetPanel ?? DockPanelId.Viewport;
        if (FindPane(target) is null)
        {
            MovePanelToRootEdge(panel, DockDropZone.Right);
            return;
        }

        DockPaneNode? targetPane = FindPane(target);
        if (targetPane is null)
        {
            return;
        }

        if (zone == DockDropZone.Center)
        {
            targetPane.Panels.Add(panel);
            targetPane.ActivePanel = panel;
            Normalize();
            return;
        }

        DockPaneNode newPane = new(panel);
        DockOrientation orientation = zone is DockDropZone.Left or DockDropZone.Right
            ? DockOrientation.Horizontal
            : DockOrientation.Vertical;
        bool newFirst = zone is DockDropZone.Left or DockDropZone.Top;
        DockSplitNode split = new(
            orientation,
            newFirst ? newPane : targetPane,
            newFirst ? targetPane : newPane,
            0.5);
        ReplaceNode(targetPane, split);
        Normalize();
    }

    public void SetPanelVisible(DockPanelId panel, bool visible)
    {
        if (!visible)
        {
            if (!DockPanelMetadata.CanHide(panel) || HiddenPanels.Contains(panel))
            {
                return;
            }

            RemovePanel(panel);
            FloatingPanels.Remove(panel);
            HiddenPanels.Add(panel);
            Normalize();
            return;
        }

        if (!HiddenPanels.Remove(panel))
        {
            return;
        }

        DockDropZone edge = panel == DockPanelId.BottomDock ? DockDropZone.Bottom : DockDropZone.Right;
        if (FindPane(panel) is not null || FloatingPanels.Contains(panel))
        {
            return;
        }

        MovePanelToRootEdge(panel, edge);
    }

    public void TogglePanelVisible(DockPanelId panel)
    {
        SetPanelVisible(panel, HiddenPanels.Contains(panel));
    }

    public bool IsPanelHidden(DockPanelId panel)
    {
        return HiddenPanels.Contains(panel);
    }

    public void SetActiveTab(DockPanelId panel)
    {
        DockPaneNode? pane = FindPane(panel);
        if (pane is not null && pane.Panels.Contains(panel))
        {
            pane.ActivePanel = panel;
        }
    }

    public void UpdateSplitRatio(DockSplitNode split, double ratio)
    {
        split.Ratio = DockSplitNode.ClampRatio(ratio);
    }

    public void ResetToDefault()
    {
        DockLayoutState fresh = CreateDefault();
        Root = fresh.Root;
        FloatingPanels = fresh.FloatingPanels;
        HiddenPanels = fresh.HiddenPanels;
    }

    public void ApplyPreset(string presetName)
    {
        DockLayoutState fresh = presetName switch
        {
            "ExplorerLeft" => CreateExplorerLeftPropertiesRight(),
            "SideBySide" => CreateSideBySideInspector(),
            _ => CreateDefault()
        };
        Root = fresh.Root;
        FloatingPanels = fresh.FloatingPanels;
        HiddenPanels = fresh.HiddenPanels;
    }

    public string Serialize()
    {
        Normalize();
        return JsonSerializer.Serialize(this, SerializerOptions);
    }

    public static bool TryDeserialize(string json, out DockLayoutState state)
    {
        try
        {
            DockLayoutState? parsed = JsonSerializer.Deserialize<DockLayoutState>(json, SerializerOptions);
            if (parsed is null || !parsed.IsValid())
            {
                state = CreateDefault();
                return false;
            }

            parsed.Normalize();
            state = parsed;
            return true;
        }
        catch (JsonException)
        {
            state = CreateDefault();
            return false;
        }
    }

    public DockPaneNode? FindPane(DockPanelId panel)
    {
        return FindPaneIn(Root, panel);
    }

    public bool IsValid()
    {
        List<DockPanelId> seen = new List<DockPanelId>();
        CollectPanels(Root, seen);
        foreach (DockPanelId panel in FloatingPanels)
        {
            if (seen.Contains(panel))
            {
                return false;
            }

            seen.Add(panel);
        }

        foreach (DockPanelId panel in HiddenPanels)
        {
            if (seen.Contains(panel))
            {
                return false;
            }

            seen.Add(panel);
        }

        if (!seen.Contains(DockPanelId.Viewport) || HiddenPanels.Contains(DockPanelId.Viewport))
        {
            return false;
        }

        return seen.Count == seen.Distinct().Count() && FindPane(DockPanelId.Viewport) is not null;
    }

    // collapses empty panes and single-child splits, and repairs invalid active tabs
    public void Normalize()
    {
        Root = NormalizeNode(Root);
        foreach (DockPanelId panel in DockPanelMetadata.All)
        {
            DockPaneNode? pane = FindPane(panel);
            if (pane is not null && !pane.Panels.Contains(pane.ActivePanel))
            {
                pane.ActivePanel = pane.Panels[0];
            }
        }
    }

    private static DockLayoutNode NormalizeNode(DockLayoutNode node)
    {
        if (node is DockPaneNode pane)
        {
            return pane;
        }

        DockSplitNode split = (DockSplitNode)node;
        split.First = NormalizeNode(split.First);
        split.Second = NormalizeNode(split.Second);
        split.Ratio = DockSplitNode.ClampRatio(split.Ratio);

        bool firstEmpty = split.First is DockPaneNode firstPane && firstPane.Panels.Count == 0;
        bool secondEmpty = split.Second is DockPaneNode secondPane && secondPane.Panels.Count == 0;
        if (firstEmpty && secondEmpty)
        {
            return new DockPaneNode();
        }

        if (firstEmpty)
        {
            return split.Second;
        }

        if (secondEmpty)
        {
            return split.First;
        }

        return split;
    }

    private void RemovePanel(DockPanelId panel)
    {
        DockPaneNode? pane = FindPane(panel);
        pane?.Panels.Remove(panel);
        Normalize();
    }

    private void ReplaceNode(DockLayoutNode target, DockLayoutNode replacement)
    {
        if (ReferenceEquals(Root, target))
        {
            Root = replacement;
            return;
        }

        Root = ReplaceNodeIn(Root, target, replacement);
    }

    private static DockLayoutNode ReplaceNodeIn(DockLayoutNode node, DockLayoutNode target, DockLayoutNode replacement)
    {
        if (node is not DockSplitNode split)
        {
            return node;
        }

        if (ReferenceEquals(split.First, target))
        {
            split.First = replacement;
        }
        else
        {
            split.First = ReplaceNodeIn(split.First, target, replacement);
        }

        if (ReferenceEquals(split.Second, target))
        {
            split.Second = replacement;
        }
        else
        {
            split.Second = ReplaceNodeIn(split.Second, target, replacement);
        }

        return split;
    }

    private static DockPaneNode? FindPaneIn(DockLayoutNode node, DockPanelId panel)
    {
        if (node is DockPaneNode pane)
        {
            return pane.Panels.Contains(panel) ? pane : null;
        }

        DockSplitNode split = (DockSplitNode)node;
        return FindPaneIn(split.First, panel) ?? FindPaneIn(split.Second, panel);
    }

    private static void CollectPanels(DockLayoutNode node, List<DockPanelId> panels)
    {
        if (node is DockPaneNode pane)
        {
            panels.AddRange(pane.Panels);
            return;
        }

        DockSplitNode split = (DockSplitNode)node;
        CollectPanels(split.First, panels);
        CollectPanels(split.Second, panels);
    }
}
