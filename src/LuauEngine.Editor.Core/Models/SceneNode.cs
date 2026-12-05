using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace LuauEngine.Editor.Core.Models;

public partial class SceneNode : ObservableObject
{
    [ObservableProperty]
    private string name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OwnerText))]
    [NotifyPropertyChangedFor(nameof(OwnerBadgeText))]
    [NotifyPropertyChangedFor(nameof(HasOwner))]
    private int? ownerPeerId;

    public SceneNode(string name, SceneNodeKind kind)
    {
        Id = Guid.NewGuid();
        this.name = name;
        Kind = kind;
        Transform = new TransformState();
        Children = new ObservableCollection<SceneNode>();
        Components = new ObservableCollection<SceneComponent>
        {
            new SceneComponent("Transform", "Core")
        };
    }

    public Guid Id { get; }

    public SceneNodeKind Kind { get; }

    public TransformState Transform { get; }

    public ObservableCollection<SceneNode> Children { get; }

    public ObservableCollection<SceneComponent> Components { get; }

    public bool IsSceneRoot => Kind == SceneNodeKind.SceneRoot;

    public string OwnerText => OwnerPeerId.HasValue ? $"Player {OwnerPeerId.Value}" : "Unassigned";

    public string OwnerBadgeText => OwnerPeerId.HasValue ? $"P{OwnerPeerId.Value}" : string.Empty;

    public bool HasOwner => OwnerPeerId.HasValue;

    public string KindText => Kind switch
    {
        SceneNodeKind.SceneRoot => "Scene",
        SceneNodeKind.Empty => "Empty",
        SceneNodeKind.Camera => "Camera",
        SceneNodeKind.DirectionalLight => "Light",
        SceneNodeKind.Sprite => "Sprite",
        SceneNodeKind.Mesh => "Mesh",
        SceneNodeKind.Script => "Script",
        _ => "Unknown"
    };

    public void AddKindComponent()
    {
        if (Kind == SceneNodeKind.SceneRoot || Kind == SceneNodeKind.Empty)
        {
            return;
        }

        Components.Add(new SceneComponent(KindText, "Object"));
    }

    public SceneNode Clone(string cloneName)
    {
        var clone = new SceneNode(cloneName, Kind);
        clone.Transform.PositionX = Transform.PositionX;
        clone.Transform.PositionY = Transform.PositionY;
        clone.Transform.PositionZ = Transform.PositionZ;
        clone.Transform.RotationX = Transform.RotationX;
        clone.Transform.RotationY = Transform.RotationY;
        clone.Transform.RotationZ = Transform.RotationZ;
        clone.Transform.ScaleX = Transform.ScaleX;
        clone.Transform.ScaleY = Transform.ScaleY;
        clone.Transform.ScaleZ = Transform.ScaleZ;

        foreach (var component in Components)
        {
            if (component.Name != "Transform")
            {
                clone.Components.Add(new SceneComponent(component.Name, component.Category));
            }
        }

        foreach (var child in Children)
        {
            clone.Children.Add(child.Clone(child.Name));
        }

        return clone;
    }
}
