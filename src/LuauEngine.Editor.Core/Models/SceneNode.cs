using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Models;

public partial class SceneNode : ObservableObject
{
    public const string SceneRootName = "Main Scene";

    private readonly SceneObject? sceneObject;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OwnerText))]
    [NotifyPropertyChangedFor(nameof(OwnerBadgeText))]
    [NotifyPropertyChangedFor(nameof(HasOwner))]
    private int? ownerPeerId;

    [ObservableProperty]
    private bool isFilterVisible = true;

    public SceneNode(SceneObject sceneObject)
    {
        ArgumentNullException.ThrowIfNull(sceneObject);

        TransformComponent transform = sceneObject.GetComponent<TransformComponent>()
            ?? throw new InvalidOperationException(
                $"Scene object '{sceneObject.Name}' needs a TransformComponent to be shown in the editor.");

        this.sceneObject = sceneObject;
        Transform = new TransformState(transform);
        Transform.Editing += OnTransformEditing;
        Transform.Edited += OnTransformEdited;
        Children = new ObservableCollection<SceneNode>();
        Components = new ObservableCollection<SceneComponent>();
        foreach (EngineComponent component in sceneObject.Components)
        {
            Components.Add(SceneComponent.Describe(component));
        }
    }

    private SceneNode()
    {
        TransformComponent detachedTransform = new();
        Transform = new TransformState(detachedTransform);
        Children = new ObservableCollection<SceneNode>();
        Components = new ObservableCollection<SceneComponent>
        {
            SceneComponent.Describe(detachedTransform)
        };
    }

    public event EventHandler<SceneNodeEditingEventArgs>? Editing;

    public event EventHandler? Edited;

    public SceneObject? SceneObject => sceneObject;

    public string Name
    {
        get
        {
            if (sceneObject is null)
            {
                return SceneRootName;
            }

            return sceneObject.Name;
        }
        set => Rename(value);
    }

    public SceneNodeKind Kind
    {
        get
        {
            if (sceneObject is null)
            {
                return SceneNodeKind.SceneRoot;
            }

            return SceneNodeKinds.FromObject(sceneObject);
        }
    }

    public TransformState Transform { get; }

    public ObservableCollection<SceneNode> Children { get; }

    public ObservableCollection<SceneComponent> Components { get; }

    public bool IsSceneRoot => sceneObject is null;

    public string OwnerText => OwnerPeerId.HasValue ? $"Player {OwnerPeerId.Value}" : "Unassigned";

    public string OwnerBadgeText => OwnerPeerId.HasValue ? $"P{OwnerPeerId.Value}" : string.Empty;

    public bool HasOwner => OwnerPeerId.HasValue;

    public string KindText => SceneNodeKinds.DisplayText(Kind);

    public static SceneNode CreateSceneRoot()
    {
        return new SceneNode();
    }

    public SceneObject RequireSceneObject()
    {
        if (sceneObject is null)
        {
            throw new InvalidOperationException("The scene root node has no scene object.");
        }

        return sceneObject;
    }

    public bool HasComponent<T>() where T : EngineComponent
    {
        if (sceneObject is null)
        {
            return false;
        }

        return sceneObject.GetComponent<T>() is not null;
    }

    public void AddComponent(EngineComponent component)
    {
        SceneObject target = RequireSceneObject();
        target.AddComponent(component);
        Components.Add(SceneComponent.Describe(component));
        OnPropertyChanged(nameof(Kind));
        OnPropertyChanged(nameof(KindText));
    }

    public void RemoveComponent(SceneComponent sceneComponent)
    {
        ArgumentNullException.ThrowIfNull(sceneComponent);
        SceneObject target = RequireSceneObject();
        if (!target.RemoveComponent(sceneComponent.Component))
        {
            throw new InvalidOperationException(
                $"Scene object '{target.Name}' does not have component {sceneComponent.Name}.");
        }

        Components.Remove(sceneComponent);
        OnPropertyChanged(nameof(Kind));
        OnPropertyChanged(nameof(KindText));
    }

    private void Rename(string newName)
    {
        if (sceneObject is null)
        {
            throw new InvalidOperationException("The scene root node cannot be renamed.");
        }

        bool isBlank = string.IsNullOrWhiteSpace(newName);
        if (isBlank)
        {
            // raising without a change makes a two-way TextBox read the old name back
            OnPropertyChanged(nameof(Name));
            return;
        }

        if (sceneObject.Name == newName)
        {
            return;
        }

        SceneNodeEditingEventArgs editingArgs = new(SceneNodeEditKind.Rename, nameof(Name));
        Editing?.Invoke(this, editingArgs);
        sceneObject.Name = newName;
        OnPropertyChanged(nameof(Name));
        Edited?.Invoke(this, EventArgs.Empty);
    }

    private void OnTransformEditing(object? sender, PropertyEditingEventArgs e)
    {
        SceneNodeEditingEventArgs editingArgs = new(SceneNodeEditKind.Transform, e.PropertyName);
        Editing?.Invoke(this, editingArgs);
    }

    private void OnTransformEdited(object? sender, EventArgs e)
    {
        Edited?.Invoke(this, EventArgs.Empty);
    }
}
