using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using LuauEngine.Editor.Core.Layout;

namespace LuauEngine.Editor.Views;

public partial class DockWorkspaceControl
{
    private Control BuildPaneHost(DockPaneNode pane)
    {
        DockPanel layout = new();

        Border tabBar = new()
        {
            Background = PaneBarBrush,
            BorderBrush = PaneBorderBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Height = 24
        };

        DockPanel barContent = new();
        StackPanel tabStrip = new()
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Stretch
        };

        foreach (DockPanelId panel in pane.Panels)
        {
            tabStrip.Children.Add(BuildTabChip(pane, panel));
        }

        barContent.Children.Add(tabStrip);
        DockPanel.SetDock(tabStrip, Dock.Left);

        if (pane.Panels.Count > 0)
        {
            DockPanelId active = pane.ActivePanel;
            StackPanel actions = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            };

            if (DockPanelMetadata.CanFloat(active))
            {
                Button floatButton = BuildBarButton("↗", "Float in window");
                floatButton.Click += (_, _) => viewModel?.FloatDockPanel(active);
                actions.Children.Add(floatButton);
            }

            if (DockPanelMetadata.CanHide(active))
            {
                Button hideButton = BuildBarButton("×", "Hide panel");
                hideButton.Click += (_, _) => viewModel?.ToggleDockPanelVisible(active);
                actions.Children.Add(hideButton);
            }

            barContent.Children.Add(actions);
            DockPanel.SetDock(actions, Dock.Right);
        }

        tabBar.Child = barContent;
        tabBar.ContextMenu = BuildPaneContextMenu(pane);
        DockPanel.SetDock(tabBar, Dock.Top);
        layout.Children.Add(tabBar);

        ContentControl content = new();
        layout.Children.Add(content);

        Border host = new()
        {
            Child = layout,
            ClipToBounds = true
        };
        paneHosts.Add(new PaneHostEntry(pane, host, content));
        return host;
    }

    private Border BuildTabChip(DockPaneNode pane, DockPanelId panel)
    {
        bool active = pane.ActivePanel == panel;
        TextBlock label = new()
        {
            Text = DockPanelMetadata.Title(panel),
            FontSize = 11,
            Foreground = active ? ActiveTabTextBrush : InactiveTabTextBrush,
            VerticalAlignment = VerticalAlignment.Center
        };

        Border accent = new()
        {
            Height = 2,
            Background = active ? AccentBrush : Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        DockPanel chipLayout = new();
        DockPanel.SetDock(accent, Dock.Top);
        chipLayout.Children.Add(accent);
        chipLayout.Children.Add(label);

        Border chip = new()
        {
            Child = chipLayout,
            Padding = new Thickness(10, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Stretch,
            Background = Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.Hand)
        };

        chip.PointerPressed += (_, e) => OnTabPointerPressed(pane, panel, e);
        chip.ContextMenu = BuildPaneContextMenu(pane);
        return chip;
    }

    private static Button BuildBarButton(string glyph, string tip)
    {
        return new Button
        {
            Content = glyph,
            FontSize = 11,
            Padding = new Thickness(5, 0),
            MinHeight = 18,
            Margin = new Thickness(2, 0, 0, 0),
            Background = Brushes.Transparent,
            Foreground = new SolidColorBrush(Color.Parse("#8A91A0")),
            BorderThickness = new Thickness(0),
            [ToolTip.TipProperty] = tip
        };
    }

    private ContextMenu BuildPaneContextMenu(DockPaneNode pane)
    {
        DockPanelId active = pane.ActivePanel;
        ContextMenu menu = new();

        menu.Items.Add(BuildMenuItem("Dock Left", (_, _) => MoveActiveToEdge(pane, DockDropZone.Left)));
        menu.Items.Add(BuildMenuItem("Dock Right", (_, _) => MoveActiveToEdge(pane, DockDropZone.Right)));
        menu.Items.Add(BuildMenuItem("Dock Top", (_, _) => MoveActiveToEdge(pane, DockDropZone.Top)));
        menu.Items.Add(BuildMenuItem("Dock Bottom", (_, _) => MoveActiveToEdge(pane, DockDropZone.Bottom)));
        menu.Items.Add(new Separator());
        menu.Items.Add(BuildMenuItem(
            "Split Side-by-Side",
            (_, _) => viewModel?.ApplyLayoutPresetCommand.Execute("SideBySide")));
        menu.Items.Add(BuildMenuItem(
            "Explorer Left / Properties Right",
            (_, _) => viewModel?.ApplyLayoutPresetCommand.Execute("ExplorerLeft")));
        menu.Items.Add(new Separator());
        if (DockPanelMetadata.CanFloat(active))
        {
            menu.Items.Add(BuildMenuItem("Float in Window", (_, _) => viewModel?.FloatDockPanel(active)));
        }

        if (DockPanelMetadata.CanHide(active))
        {
            menu.Items.Add(BuildMenuItem("Hide Panel", (_, _) => viewModel?.ToggleDockPanelVisible(active)));
        }

        menu.Items.Add(new Separator());
        menu.Items.Add(BuildMenuItem("Reset Layout", (_, _) => viewModel?.ResetLayoutCommand.Execute(null)));
        return menu;
    }

    private void MoveActiveToEdge(DockPaneNode pane, DockDropZone edge)
    {
        viewModel?.MoveDockPanelToEdge(pane.ActivePanel, edge);
    }

    private static MenuItem BuildMenuItem(string header, EventHandler<Avalonia.Interactivity.RoutedEventArgs> onClick)
    {
        MenuItem item = new() { Header = header };
        item.Click += onClick;
        return item;
    }
}
