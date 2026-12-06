using Avalonia.Controls;
using LuauEngine.Editor.Core.Layout;

namespace LuauEngine.Editor.Views;

public partial class DockWorkspaceControl
{
    public void CloseAllFloatingWindows()
    {
        foreach (FloatingPanelWindow window in floatingWindows.Values.ToList())
        {
            window.SuppressRedock = true;
            window.Close();
        }

        floatingWindows.Clear();
    }

    private void SyncFloatingWindows()
    {
        if (viewModel is null)
        {
            return;
        }

        List<DockPanelId> floating = viewModel.DockLayout.FloatingPanels;
        foreach (DockPanelId panel in floating)
        {
            if (!floatingWindows.ContainsKey(panel))
            {
                FloatingPanelWindow window = new(viewModel, panel);
                window.DockBackRequested += OnFloatDockBack;
                window.ClosedByUser += OnFloatClosedByUser;
                floatingWindows[panel] = window;
                window.Show();
            }
        }

        foreach (KeyValuePair<DockPanelId, FloatingPanelWindow> pair in floatingWindows.ToList())
        {
            if (floating.Contains(pair.Key))
            {
                Control control = ControlForPanel(pair.Key);
                Place(control, pair.Value.PanelContentHost, pair.Value);
                continue;
            }

            pair.Value.SuppressRedock = true;
            pair.Value.Close();
            floatingWindows.Remove(pair.Key);
        }
    }

    private void OnFloatDockBack(object? sender, DockPanelId panel)
    {
        if (floatingWindows.Remove(panel, out FloatingPanelWindow? window))
        {
            window.SuppressRedock = true;
            window.Close();
        }

        viewModel?.DockFloatingPanel(panel);
    }

    private void OnFloatClosedByUser(object? sender, DockPanelId panel)
    {
        floatingWindows.Remove(panel);
        viewModel?.DockFloatingPanel(panel);
    }
}
