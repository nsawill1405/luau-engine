using Avalonia.Controls;
using LuauEngine.Editor.Core.Layout;

namespace LuauEngine.Editor.Views;

public partial class DockWorkspaceControl
{
    private void DetachAllPanels()
    {
        foreach (KeyValuePair<Control, ContentControl> pair in panelPlacement)
        {
            if (ReferenceEquals(pair.Value.Content, pair.Key))
            {
                pair.Value.Content = null;
            }

            panelRoots.Remove(pair.Key);
        }

        panelPlacement.Clear();
    }

    private void Place(Control control, ContentControl host, object root)
    {
        panelPlacement[control] = host;
        bool sameRoot = panelRoots.TryGetValue(control, out object? currentRoot) && ReferenceEquals(currentRoot, root);
        panelRoots[control] = root;

        if (ReferenceEquals(host.Content, control))
        {
            return;
        }

        // cross-root reparenting mid-pass corrupts layout invalidation, so the insert
        // waits one dispatcher turn; same-root moves are safe to apply immediately
        if (sameRoot)
        {
            host.Content = control;
            return;
        }

        int generation = rebuildGeneration;
        Avalonia.Threading.Dispatcher.UIThread.Post(
            () =>
            {
                if (generation == rebuildGeneration
                    && panelPlacement.TryGetValue(control, out ContentControl? currentHost)
                    && ReferenceEquals(currentHost, host))
                {
                    host.Content = control;
                }
            },
            Avalonia.Threading.DispatcherPriority.Background);
    }

    private Control ControlForPanel(DockPanelId panel)
    {
        return panel switch
        {
            DockPanelId.Viewport => viewportPanel,
            DockPanelId.Explorer => hierarchyPanel,
            DockPanelId.Properties => inspectorPanel,
            DockPanelId.BottomDock => bottomDock,
            _ => throw new ArgumentOutOfRangeException(nameof(panel))
        };
    }

    private void PlaceDockedPanels()
    {
        if (viewModel is null)
        {
            return;
        }

        foreach (PaneHostEntry entry in paneHosts)
        {
            DockPanelId active = entry.Pane.ActivePanel;
            if (!entry.Pane.Panels.Contains(active))
            {
                continue;
            }

            Control control = ControlForPanel(active);
            Place(control, entry.Content, this);
        }
    }
}
