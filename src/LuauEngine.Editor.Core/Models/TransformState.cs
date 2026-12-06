using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Models;

public sealed class TransformState : ObservableObject
{
    private readonly TransformComponent component;

    public TransformState(TransformComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        this.component = component;
    }

    public event EventHandler<PropertyEditingEventArgs>? Editing;

    public event EventHandler? Edited;

    public double PositionX
    {
        get => component.Position.X;
        set => SetPosition(component.Position with { X = value });
    }

    public double PositionY
    {
        get => component.Position.Y;
        set => SetPosition(component.Position with { Y = value });
    }

    public double PositionZ
    {
        get => component.Position.Z;
        set => SetPosition(component.Position with { Z = value });
    }

    public double RotationX
    {
        get => component.RotationDegrees.X;
        set => SetRotation(component.RotationDegrees with { X = value });
    }

    public double RotationY
    {
        get => component.RotationDegrees.Y;
        set => SetRotation(component.RotationDegrees with { Y = value });
    }

    public double RotationZ
    {
        get => component.RotationDegrees.Z;
        set => SetRotation(component.RotationDegrees with { Z = value });
    }

    public double ScaleX
    {
        get => component.Scale.X;
        set => SetScale(component.Scale with { X = value });
    }

    public double ScaleY
    {
        get => component.Scale.Y;
        set => SetScale(component.Scale with { Y = value });
    }

    public double ScaleZ
    {
        get => component.Scale.Z;
        set => SetScale(component.Scale with { Z = value });
    }

    private void SetPosition(Vector3 position, [CallerMemberName] string propertyName = "")
    {
        if (component.Position == position)
        {
            return;
        }

        RaiseEditing(propertyName);
        component.Position = position;
        RaiseEdited(propertyName);
    }

    private void SetRotation(Vector3 rotationDegrees, [CallerMemberName] string propertyName = "")
    {
        if (component.RotationDegrees == rotationDegrees)
        {
            return;
        }

        RaiseEditing(propertyName);
        component.RotationDegrees = rotationDegrees;
        RaiseEdited(propertyName);
    }

    private void SetScale(Vector3 scale, [CallerMemberName] string propertyName = "")
    {
        if (component.Scale == scale)
        {
            return;
        }

        RaiseEditing(propertyName);
        component.Scale = scale;
        RaiseEdited(propertyName);
    }

    public void NotifyAxesChanged()
    {
        OnPropertyChanged(nameof(PositionX));
        OnPropertyChanged(nameof(PositionY));
        OnPropertyChanged(nameof(PositionZ));
        OnPropertyChanged(nameof(RotationX));
        OnPropertyChanged(nameof(RotationY));
        OnPropertyChanged(nameof(RotationZ));
        OnPropertyChanged(nameof(ScaleX));
        OnPropertyChanged(nameof(ScaleY));
        OnPropertyChanged(nameof(ScaleZ));
    }

    private void RaiseEditing(string propertyName)
    {
        PropertyEditingEventArgs args = new(propertyName);
        Editing?.Invoke(this, args);
    }

    private void RaiseEdited(string propertyName)
    {
        OnPropertyChanged(propertyName);
        Edited?.Invoke(this, EventArgs.Empty);
    }
}
