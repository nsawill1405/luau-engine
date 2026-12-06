using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;

namespace LuauEngine.Editor.Views;

// right-click without drag opens a studio-style context menu at the cursor. object picks reuse the
// same viewport raycast as left-click selection, but empty space keeps the current selection.
public partial class ViewportPanel
{
    public ContextMenu? ActiveViewportContextMenu { get; private set; }

    private static MenuItem Item(string header, System.Windows.Input.ICommand command, object? parameter = null)
    {
        return new MenuItem
        {
            Header = header,
            Command = command,
            CommandParameter = parameter
        };
    }

    private void ShowViewportContextMenu(Point pressPoint)
    {
        if (viewModel is null || DataContext is not MainWindowViewModel commands)
        {
            return;
        }

        if (commands.CanEditScene)
        {
            SceneNode? hit = commands.PickNodeAt(pressPoint.X, pressPoint.Y, Bounds.Width, Bounds.Height);
            if (hit is not null && hit != commands.SelectedNode)
            {
                commands.SelectAt(pressPoint.X, pressPoint.Y, Bounds.Width, Bounds.Height);
            }
        }

        ContextMenu menu = new();
        if (commands.SelectedNode is { IsSceneRoot: false })
        {
            menu.Items.Add(Item("Focus Selected (F)", commands.FrameSelectionCommand));
            menu.Items.Add(Item("Duplicate", commands.DuplicateSelectionCommand));
            menu.Items.Add(Item("Delete", commands.DeleteSelectionCommand));
            menu.Items.Add(Item("Reset Transform", commands.ResetSelectedTransformCommand));
            menu.Items.Add(Item("Save as Prefab", commands.SaveSelectedAsPrefabCommand));
            menu.Items.Add(Item("Add Luau Script", commands.AddScriptComponentCommand));
            menu.Items.Add(new Separator());
        }

        MenuItem insertMenu = new() { Header = "Insert Object" };
        insertMenu.Items.Add(Item("Part (Mesh)", commands.AddNodeCommand, "Mesh"));
        insertMenu.Items.Add(Item("Sprite", commands.AddNodeCommand, "Sprite"));
        insertMenu.Items.Add(Item("Directional Light", commands.AddNodeCommand, "DirectionalLight"));
        insertMenu.Items.Add(Item("Camera", commands.AddNodeCommand, "Camera"));
        insertMenu.Items.Add(Item("Empty", commands.AddNodeCommand, "Empty"));
        insertMenu.Items.Add(new Separator());
        insertMenu.Items.Add(Item("ScreenGui", commands.AddScreenGuiCommand));
        insertMenu.Items.Add(Item("UI Frame", commands.AddGuiElementCommand, "Frame"));
        insertMenu.Items.Add(Item("UI TextLabel", commands.AddGuiElementCommand, "TextLabel"));
        insertMenu.Items.Add(Item("UI TextButton", commands.AddGuiElementCommand, "TextButton"));
        insertMenu.Items.Add(Item("UI ProgressBar", commands.AddGuiElementCommand, "ProgressBar"));
        menu.Items.Add(insertMenu);
        menu.Items.Add(new Separator());

        MenuItem toolMenu = new() { Header = "Tool" };
        toolMenu.Items.Add(Item("Select", commands.SetToolCommand, "Select"));
        toolMenu.Items.Add(Item("Move", commands.SetToolCommand, "Move"));
        toolMenu.Items.Add(Item("Rotate", commands.SetToolCommand, "Rotate"));
        toolMenu.Items.Add(Item("Scale", commands.SetToolCommand, "Scale"));
        menu.Items.Add(toolMenu);

        menu.Items.Add(Item("Toggle Local / World Space", commands.ToggleGizmoSpaceCommand));
        menu.Items.Add(Item("Toggle Snap", commands.ToggleSnapCommand));
        menu.Items.Add(Item("Toggle Scene Gizmos", commands.ToggleSceneGizmosCommand));
        menu.Items.Add(Item("Toggle Ground Grid", commands.ToggleOverlaysCommand));
        menu.Items.Add(Item("Toggle Scene Camera", commands.ToggleSceneCameraCommand));

        menu.Closed += OnViewportContextMenuClosed;
        menu.Placement = PlacementMode.Pointer;
        ActiveViewportContextMenu = menu;
        menu.Open(this);
    }

    private void OnViewportContextMenuClosed(object? sender, EventArgs e)
    {
        if (sender is ContextMenu menu)
        {
            menu.Closed -= OnViewportContextMenuClosed;
        }

        ActiveViewportContextMenu = null;
    }
}
