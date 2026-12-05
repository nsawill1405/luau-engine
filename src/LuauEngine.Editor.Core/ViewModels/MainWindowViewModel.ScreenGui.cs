using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    [ObservableProperty]
    private bool showScreenGuiPreview = true;

    public bool IsGuiElementSelected => SelectedNode?.SceneObject?.GetComponent<GuiElementComponent>() is not null;

    [RelayCommand]
    private void ToggleScreenGuiPreview()
    {
        ShowScreenGuiPreview = !ShowScreenGuiPreview;
        AdvanceViewVersion();
    }

    [RelayCommand(CanExecute = nameof(CanEditScene))]
    private void AddScreenGui()
    {
        SceneNode root = RootNodes[0];
        RecordHistory("Add ScreenGui");
        string name = MakeUniqueName(root.Children, "ScreenGui");
        SceneObject sceneObject = Document.CreateObject(name, parentId: null);
        sceneObject.AddComponent(new TransformComponent());
        sceneObject.AddComponent(new ScreenGuiComponent());

        SceneNode node = BuildNodeSubtree(sceneObject);
        root.Children.Add(node);
        SelectedNode = node;
        ApplyHierarchyFilter();
        RefreshEntityCount();
        RefreshDirtyState();
        LogInfo("Added ScreenGui '" + node.Name + "'.");
    }

    [RelayCommand(CanExecute = nameof(CanEditScene))]
    private void AddGuiElement(string presetName)
    {
        GuiElementKind kind = ParseGuiElementKind(presetName);
        RecordHistory("Add " + presetName);

        SceneNode parent = ResolveGuiParentNode();
        SceneObjectId? parentId = parent.SceneObject?.Id;
        string defaultName = DefaultGuiPresetName(kind);
        string uniqueName = MakeUniqueName(parent.Children, defaultName);

        SceneObject sceneObject = Document.CreateObject(uniqueName, parentId);
        sceneObject.AddComponent(new TransformComponent());
        sceneObject.AddComponent(CreateGuiPresetComponent(kind));

        SceneNode node = BuildNodeSubtree(sceneObject);
        parent.Children.Add(node);
        SelectedNode = node;
        ApplyHierarchyFilter();
        RefreshEntityCount();
        RefreshDirtyState();
        LogInfo("Added UI " + defaultName + " '" + node.Name + "'.");
    }

    [RelayCommand(CanExecute = nameof(CanEditSelectedGuiElement))]
    private void SetSelectedGuiAnchor(string anchorText)
    {
        if (SelectedNode?.SceneObject is null)
        {
            return;
        }

        GuiElementComponent? element = SelectedNode.SceneObject.GetComponent<GuiElementComponent>();
        if (element is null || !Enum.TryParse(anchorText, ignoreCase: true, out GuiAnchor anchor))
        {
            return;
        }

        if (element.Anchor == anchor)
        {
            return;
        }

        RecordHistory("Set UI Anchor");
        element.Anchor = anchor;
        RebuildComponentEditors();
        RefreshDirtyState();
        LogInfo("Anchored '" + SelectedNode.Name + "' to " + anchor + ".");
    }

    public void UpdateGuiElementLayout(SceneNode node, Vector2 position, Vector2 size, string dragKey)
    {
        if (!CanEditScene || node.SceneObject is null)
        {
            return;
        }

        GuiElementComponent? element = node.SceneObject.GetComponent<GuiElementComponent>();
        if (element is null)
        {
            return;
        }

        double roundedX = Math.Round(position.X, 1);
        double roundedY = Math.Round(position.Y, 1);
        double clampedW = Math.Max(4.0, Math.Round(size.X, 1));
        double clampedH = Math.Max(4.0, Math.Round(size.Y, 1));

        RecordHistory("Edit UI Layout", "gui:" + node.SceneObject.Id.Value + ":" + dragKey);
        element.Position = new Vector2(roundedX, roundedY);
        element.Size = new Vector2(clampedW, clampedH);
        RefreshDirtyState();
        if (ReferenceEquals(SelectedNode, node))
        {
            RebuildComponentEditors();
        }
    }

    private bool CanEditSelectedGuiElement()
    {
        return CanEditScene && IsGuiElementSelected;
    }

    private SceneNode ResolveGuiParentNode()
    {
        if (SelectedNode is { IsSceneRoot: false } selected)
        {
            bool isGuiContainer = selected.HasComponent<ScreenGuiComponent>()
                || selected.HasComponent<GuiElementComponent>();
            if (isGuiContainer)
            {
                return selected;
            }
        }

        SceneNode? existingScreenGui = FindFirstScreenGui(RootNodes[0]);
        if (existingScreenGui is not null)
        {
            return existingScreenGui;
        }

        SceneNode root = RootNodes[0];
        SceneObject created = Document.CreateObject(MakeUniqueName(root.Children, "ScreenGui"), parentId: null);
        created.AddComponent(new TransformComponent());
        created.AddComponent(new ScreenGuiComponent());
        SceneNode createdNode = BuildNodeSubtree(created);
        root.Children.Add(createdNode);
        return createdNode;
    }

    private static SceneNode? FindFirstScreenGui(SceneNode root)
    {
        foreach (SceneNode child in root.Children)
        {
            if (child.HasComponent<ScreenGuiComponent>())
            {
                return child;
            }

            SceneNode? nested = FindFirstScreenGui(child);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private static GuiElementKind ParseGuiElementKind(string? presetName)
    {
        return presetName switch
        {
            "TextLabel" => GuiElementKind.TextLabel,
            "TextButton" => GuiElementKind.TextButton,
            "ProgressBar" => GuiElementKind.ProgressBar,
            _ => GuiElementKind.Frame
        };
    }

    private static string DefaultGuiPresetName(GuiElementKind kind)
    {
        return kind switch
        {
            GuiElementKind.TextLabel => "TextLabel",
            GuiElementKind.TextButton => "TextButton",
            GuiElementKind.ProgressBar => "ProgressBar",
            _ => "Frame"
        };
    }

    private static GuiElementComponent CreateGuiPresetComponent(GuiElementKind kind)
    {
        return kind switch
        {
            GuiElementKind.TextLabel => new GuiElementComponent
            {
                Kind = GuiElementKind.TextLabel,
                Anchor = GuiAnchor.TopLeft,
                Position = new Vector2(24.0, 24.0),
                Size = new Vector2(240.0, 42.0),
                BackgroundColor = "#1E222B",
                BackgroundOpacity = 0.0,
                BorderThickness = 0.0,
                Text = "Label",
                TextColor = "#FFFFFF",
                FontSize = 24.0
            },
            GuiElementKind.TextButton => new GuiElementComponent
            {
                Kind = GuiElementKind.TextButton,
                Anchor = GuiAnchor.Center,
                Position = new Vector2(0.0, 0.0),
                Size = new Vector2(180.0, 48.0),
                BackgroundColor = "#0077FF",
                BackgroundOpacity = 1.0,
                BorderColor = "#4DA3FF",
                BorderThickness = 1.0,
                Text = "Button",
                TextColor = "#FFFFFF",
                FontSize = 20.0
            },
            GuiElementKind.ProgressBar => new GuiElementComponent
            {
                Kind = GuiElementKind.ProgressBar,
                Anchor = GuiAnchor.TopLeft,
                Position = new Vector2(24.0, 24.0),
                Size = new Vector2(240.0, 26.0),
                BackgroundColor = "#181C24",
                BackgroundOpacity = 0.92,
                BorderColor = "#3A4254",
                BorderThickness = 1.5,
                Text = "75%",
                TextColor = "#FFFFFF",
                FontSize = 15.0,
                Progress = 0.75,
                FillColor = "#2ECC71"
            },
            _ => new GuiElementComponent
            {
                Kind = GuiElementKind.Frame,
                Anchor = GuiAnchor.Center,
                Position = new Vector2(0.0, 0.0),
                Size = new Vector2(280.0, 160.0),
                BackgroundColor = "#1E222B",
                BackgroundOpacity = 0.88,
                BorderColor = "#3A4254",
                BorderThickness = 1.0,
                Text = string.Empty
            }
        };
    }
}
