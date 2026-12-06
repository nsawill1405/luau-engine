using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Layout;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    private bool persistDockLayout;
    private DockLayoutStore dockLayoutStore = new();

    public event EventHandler? DockLayoutChanged;

    public DockLayoutState DockLayout { get; private set; } = DockLayoutState.CreateDefault();

    public bool IsExplorerVisible => !DockLayout.IsPanelHidden(DockPanelId.Explorer);

    public bool IsPropertiesVisible => !DockLayout.IsPanelHidden(DockPanelId.Properties);

    public bool IsBottomDockVisible => !DockLayout.IsPanelHidden(DockPanelId.BottomDock);

    private void InitializeDockLayout(bool loadSavedLayout, string? dockLayoutPath)
    {
        dockLayoutStore = new DockLayoutStore(dockLayoutPath);
        persistDockLayout = loadSavedLayout;
        DockLayoutState? loaded = loadSavedLayout ? dockLayoutStore.Load() : null;
        DockLayout = loaded ?? DockLayoutState.CreateDefault();
    }

    public void MoveDockPanel(DockPanelId panel, DockPanelId targetPanel, DockDropZone zone)
    {
        DockLayout.MovePanel(panel, targetPanel, zone);
        OnDockLayoutMutated();
    }

    public void MoveDockPanelToEdge(DockPanelId panel, DockDropZone edge)
    {
        DockLayout.MovePanelToRootEdge(panel, edge);
        OnDockLayoutMutated();
    }

    public void FloatDockPanel(DockPanelId panel)
    {
        DockLayout.FloatPanel(panel);
        OnDockLayoutMutated();
    }

    public void DockFloatingPanel(
        DockPanelId panel,
        DockPanelId? targetPanel = null,
        DockDropZone zone = DockDropZone.Right)
    {
        DockLayout.DockFloatingPanel(panel, targetPanel, zone);
        OnDockLayoutMutated();
    }

    public void ActivateDockTab(DockPanelId panel)
    {
        DockLayout.SetActiveTab(panel);
        OnDockLayoutMutated(saveLayout: false);
    }

    public void UpdateSplitRatio(DockSplitNode split, double ratio)
    {
        DockLayout.UpdateSplitRatio(split, ratio);
        OnDockLayoutMutated(rebuildNotNeeded: true);
    }

    public void ToggleDockPanelVisible(DockPanelId panel)
    {
        DockLayout.TogglePanelVisible(panel);
        OnDockLayoutMutated();
    }

    [RelayCommand]
    private void TogglePanelVisible(string panelName)
    {
        if (!TryParsePanel(panelName, out DockPanelId panel))
        {
            return;
        }

        DockLayout.TogglePanelVisible(panel);
        OnDockLayoutMutated();
    }

    [RelayCommand]
    private void ResetLayout()
    {
        DockLayout.ResetToDefault();
        OnDockLayoutMutated();
    }

    [RelayCommand]
    private void ApplyLayoutPreset(string presetName)
    {
        DockLayout.ApplyPreset(presetName);
        OnDockLayoutMutated();
    }

    [RelayCommand]
    private void FloatPanel(string panelName)
    {
        if (!TryParsePanel(panelName, out DockPanelId panel))
        {
            return;
        }

        FloatDockPanel(panel);
    }

    private void OnDockLayoutMutated(bool rebuildNotNeeded = false, bool saveLayout = true)
    {
        OnPropertyChanged(nameof(IsExplorerVisible));
        OnPropertyChanged(nameof(IsPropertiesVisible));
        OnPropertyChanged(nameof(IsBottomDockVisible));
        if (!rebuildNotNeeded)
        {
            DockLayoutChanged?.Invoke(this, EventArgs.Empty);
        }

        if (saveLayout && persistDockLayout)
        {
            dockLayoutStore.Save(DockLayout);
        }
    }

    private static bool TryParsePanel(string panelName, out DockPanelId panel)
    {
        return Enum.TryParse(panelName, ignoreCase: true, out panel) && Enum.IsDefined(panel);
    }
}
