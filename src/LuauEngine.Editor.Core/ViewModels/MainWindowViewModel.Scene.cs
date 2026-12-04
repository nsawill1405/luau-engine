using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    [RelayCommand]
    private void AddNode(string kindText)
    {
        var parent = SelectedNode ?? RootNodes[0];
        if (!parent.IsSceneRoot && parent.Kind == SceneNodeKind.Script)
        {
            parent = FindParent(RootNodes[0], parent) ?? RootNodes[0];
        }

        var kind = ParseNodeKind(kindText);
        var node = CreateNode(DefaultName(kind), kind);
        parent.Children.Add(node);
        SelectedNode = node;
        RefreshEntityCount();
        LogInfo("Added " + node.KindText + " '" + node.Name + "'.");
    }

    [RelayCommand(CanExecute = nameof(CanModifySelection))]
    private void DeleteSelection()
    {
        if (SelectedNode is null)
        {
            return;
        }

        var node = SelectedNode;
        var parent = FindParent(RootNodes[0], node);
        if (parent is null)
        {
            return;
        }

        parent.Children.Remove(node);
        SelectedNode = parent;
        RefreshEntityCount();
        LogInfo("Deleted '" + node.Name + "'.");
    }

    [RelayCommand(CanExecute = nameof(CanModifySelection))]
    private void DuplicateSelection()
    {
        if (SelectedNode is null)
        {
            return;
        }

        var source = SelectedNode;
        var parent = FindParent(RootNodes[0], source);
        if (parent is null)
        {
            return;
        }

        var clone = source.Clone(MakeUniqueName(parent.Children, source.Name + " Copy"));
        var insertIndex = parent.Children.IndexOf(source) + 1;
        parent.Children.Insert(insertIndex, clone);
        SelectedNode = clone;
        RefreshEntityCount();
        LogInfo("Duplicated '" + source.Name + "'.");
    }

    [RelayCommand(CanExecute = nameof(CanModifySelection))]
    private void AddScriptComponent()
    {
        if (SelectedNode is null)
        {
            return;
        }

        SelectedNode.Components.Add(new SceneComponent("Luau Script", "Scripting"));
        LogInfo("Added Luau Script component to '" + SelectedNode.Name + "'.");
    }

    private bool CanModifySelection()
    {
        return SelectedNode is not null && !SelectedNode.IsSceneRoot;
    }

    private void CreateStarterScene()
    {
        var scene = new SceneNode("Main Scene", SceneNodeKind.SceneRoot);
        var camera = CreateNode("Main Camera", SceneNodeKind.Camera);
        camera.Transform.PositionY = 4.0;
        camera.Transform.PositionZ = -8.0;
        var light = CreateNode("Sun", SceneNodeKind.DirectionalLight);
        var player = CreateNode("Player", SceneNodeKind.Mesh);
        player.Transform.PositionY = 1.0;
        player.Components.Add(new SceneComponent("Luau Script", "Scripting"));
        var ground = CreateNode("Ground", SceneNodeKind.Mesh);
        ground.Transform.ScaleX = 12.0;
        ground.Transform.ScaleZ = 12.0;
        var hud = CreateNode("HUD", SceneNodeKind.Sprite);

        scene.Children.Add(camera);
        scene.Children.Add(light);
        scene.Children.Add(ground);
        scene.Children.Add(player);
        scene.Children.Add(hud);
        RootNodes.Add(scene);
    }

    private static SceneNode CreateNode(string name, SceneNodeKind kind)
    {
        var node = new SceneNode(name, kind);
        node.AddKindComponent();
        return node;
    }

    private static SceneNodeKind ParseNodeKind(string kindText)
    {
        return kindText switch
        {
            "Camera" => SceneNodeKind.Camera,
            "DirectionalLight" => SceneNodeKind.DirectionalLight,
            "Sprite" => SceneNodeKind.Sprite,
            "Mesh" => SceneNodeKind.Mesh,
            "Script" => SceneNodeKind.Script,
            _ => SceneNodeKind.Empty
        };
    }

    private static string DefaultName(SceneNodeKind kind)
    {
        return kind switch
        {
            SceneNodeKind.Camera => "Camera",
            SceneNodeKind.DirectionalLight => "Directional Light",
            SceneNodeKind.Sprite => "Sprite",
            SceneNodeKind.Mesh => "Mesh",
            SceneNodeKind.Script => "Script",
            _ => "Empty Entity"
        };
    }

    private static string MakeUniqueName(IEnumerable<SceneNode> siblings, string baseName)
    {
        var names = new HashSet<string>(siblings.Select(node => node.Name), StringComparer.OrdinalIgnoreCase);
        if (!names.Contains(baseName))
        {
            return baseName;
        }

        var suffix = 2;
        while (names.Contains(baseName + " " + suffix))
        {
            suffix += 1;
        }

        return baseName + " " + suffix;
    }

    private static SceneNode? FindParent(SceneNode root, SceneNode target)
    {
        foreach (var child in root.Children)
        {
            if (ReferenceEquals(child, target))
            {
                return root;
            }

            var parent = FindParent(child, target);
            if (parent is not null)
            {
                return parent;
            }
        }

        return null;
    }

    private void RefreshEntityCount()
    {
        EntityCount = CountChildren(RootNodes[0]);
    }

    private static int CountChildren(SceneNode node)
    {
        var count = 0;
        foreach (var child in node.Children)
        {
            count += 1 + CountChildren(child);
        }

        return count;
    }
}
